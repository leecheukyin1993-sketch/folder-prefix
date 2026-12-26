using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace FolderPrefix
{
    internal static class Transfer
    {
        private const uint FailIfExists = 1, CopySymlink = 0x800;
        private const int ErrorRequestAborted = 1235, ErrorOperationAborted = 995;
        private delegate uint NativeProgress(long size, long total, long streamSize, long streamTotal,
            uint streamNumber, uint reason, IntPtr source, IntPtr target, IntPtr data);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool CopyFileExW(string from, string to, NativeProgress progress,
            IntPtr data, IntPtr cancel, uint flags);

        [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int memcmp(byte[] first, byte[] second, UIntPtr length);

        internal static string StageName(string directory)
        {
            return Path.Combine(directory, ".fp" + Guid.NewGuid().ToString("N").Substring(0, 12) + ".tmp");
        }

        // The preview stays immutable, including while the desktop is displaying it.
        internal static Plan Run(Plan plan, CancellationToken token, Action<ProgressInfo> report)
        {
            var rows = plan.Rows.Select(r => r.Clone()).ToList();
            var result = new Plan(plan.Root, plan.Destination, rows, plan.Filtered);
            int total = plan.Pending;
            if (total == 0) return result;
            if (token.IsCancellationRequested)
            {
                foreach (var row in rows.Where(r => r.CanCopy)) row.State = Kind.Cancelled;
                return result;
            }

            Paths.SameLocation(plan.Root, Paths.Folder(plan.Root, true));
            Paths.SameLocation(plan.Destination, Paths.Destination(plan.Root, plan.Destination));
            var disk = new DriveInfo(Path.GetPathRoot(plan.Destination));
            if (disk.AvailableFreeSpace < plan.Bytes)
                throw new IOException(Text.T("目标磁盘可用空间不足。请释放空间或更换输出目录。",
                    "Not enough free space. Free up space or select another output folder."));
            Directory.CreateDirectory(plan.Destination);
            Paths.SameLocation(plan.Destination, Paths.Folder(plan.Destination, true));
            using (var origin = Paths.OpenDirectory(plan.Root, true))
            using (var destination = Paths.OpenDirectory(plan.Destination, true))
            {
                Paths.SameLocation(plan.Root, Paths.FinalPath(origin));
                Paths.SameLocation(plan.Destination, Paths.FinalPath(destination));
                int count = 0;
                var clock = Stopwatch.StartNew();
                var left = new byte[256 * 1024];
                var right = new byte[left.Length];
                foreach (Row row in rows)
                {
                    if (!row.CanCopy) continue;
                    if (token.IsCancellationRequested) { row.State = Kind.Cancelled; continue; }
                    try
                    {
                        Action<double> emit = x => {
                            if (report != null && (clock.ElapsedMilliseconds >= 100 || (count == 0 && x == 0)))
                            {
                                report(new ProgressInfo(count + 1, total, row.Relative, (count + x) / total));
                                clock.Restart();
                            }
                        };
                        emit(0);
                        CopyOne(plan, row, left, right, token, emit);
                        row.State = Kind.Copied;
                    }
                    catch (OperationCanceledException) { row.State = Kind.Cancelled; }
                    catch (Exception e)
                    {
                        if (!Text.Expected(e)) throw;
                        row.State = Kind.Failed;
                        row.Note = e.Message;
                    }
                    count++;
                }
            }
            return result;
        }

        internal static void CopyOne(Plan plan, Row row, byte[] left, byte[] right,
            CancellationToken token, Action<double> progress)
        {
            token.ThrowIfCancellationRequested();
            string from = Path.Combine(plan.Root, row.Relative);
            if (!Paths.SafeName(row.Target) || !Paths.Inside(plan.Root, Path.GetFullPath(from)))
                throw new IOException(Text.T("文件路径无效。", "Invalid file path."));
            string final = Path.Combine(plan.Destination, row.Target);
            if (File.Exists(final) || Directory.Exists(final))
                throw new IOException(Text.T("预览后目标已被占用。", "Destination occupied since preview."));

            string parent = Path.GetDirectoryName(from);
            while (!String.Equals(parent, plan.Root, StringComparison.OrdinalIgnoreCase))
            {
                if (parent == null || Paths.Ignored(new DirectoryInfo(parent)))
                    throw new IOException(Text.T("上级目录属性已改变。", "Parent folder changed since preview."));
                parent = Path.GetDirectoryName(parent);
            }
            var original = new FileInfo(from);
            if (!original.Exists || Paths.Ignored(original))
                throw new IOException(Text.T("原件已移除或其属性已改变。", "Source is missing or no longer eligible."));
            using (var source = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan))
            {
                Paths.SameLocation(from, Paths.FinalPath(source.SafeFileHandle));
                original.Refresh();
                if (source.Length != row.File.Size || original.LastWriteTimeUtc.Ticks != row.File.Modified)
                    throw new IOException(Text.T("预览后原件大小或修改时间已变，请重新预览。", "Source size or modification time changed. Preview again."));

                string stage = StageName(plan.Destination);
                bool owned = false;
                try
                {
                    // CopyFileEx preserves NTFS streams (including Zone.Identifier).
                    // Do not enable ALLOW_DECRYPTED_DESTINATION or replace an existing file.
                    NativeProgress callback = (size, total, a, b, c, d, e, f, g) => {
                        if (token.IsCancellationRequested) return 1u; // PROGRESS_CANCEL
                        if (size > 0) progress(0.65 * total / size);
                        return 0u;
                    };
                    if (!CopyFileExW(from, stage, callback, IntPtr.Zero, IntPtr.Zero, FailIfExists | CopySymlink))
                    {
                        int error = Marshal.GetLastWin32Error();
                        if (token.IsCancellationRequested && (error == ErrorRequestAborted || error == ErrorOperationAborted))
                            throw new OperationCanceledException(token);
                        throw new Win32Exception(error);
                    }
                    owned = true;
                    token.ThrowIfCancellationRequested();
                    if ((File.GetAttributes(stage) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException(Text.T("临时副本是链接，已拦截。", "Staging file is a link."));
                    Verify(source, stage, left, right, token, progress);
                    token.ThrowIfCancellationRequested();
                    // Same-directory rename is the commit. No overwrite even if the
                    // final name was taken during the copy or the comparison.
                    File.Move(stage, final);
                    owned = false;
                }
                finally
                {
                    if (owned && File.Exists(stage))
                    {
                        var attrs = File.GetAttributes(stage);
                        if ((attrs & FileAttributes.ReparsePoint) == 0 && (attrs & FileAttributes.ReadOnly) != 0)
                            File.SetAttributes(stage, attrs & ~FileAttributes.ReadOnly);
                        File.Delete(stage);
                    }
                }
            }
        }

        internal static void Verify(Stream source, string path, byte[] a, byte[] b, CancellationToken token, Action<double> progress)
        {
            const string mismatch = "Byte verification failed.";
            using (var target = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan))
            {
                long length = source.Length;
                if (length != target.Length) throw new IOException(Text.T("副本长度不一致。", mismatch));
                long remaining = length;
                while (remaining > 0)
                {
                    token.ThrowIfCancellationRequested();
                    int n = (int)Math.Min(remaining, a.Length);
                    Fill(source, a, n);
                    Fill(target, b, n);
                    if (memcmp(a, b, (UIntPtr)(uint)n) != 0)
                        throw new IOException(Text.T("副本内容校验失败。", mismatch));
                    remaining -= n;
                    progress(1.0 - 0.35 * remaining / length);
                }
            }
        }

        private static void Fill(Stream stream, byte[] buffer, int length)
        {
            int offset = 0;
            while (offset < length)
            {
                int n = stream.Read(buffer, offset, length - offset);
                if (n == 0) throw new EndOfStreamException();
                offset += n;
            }
        }
    }
}
