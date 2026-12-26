using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace FolderPrefix
{
    internal static class Paths
    {
        internal const int MaxFolder = 239; // Leaves room for an exclusive staging file.
        private static readonly char[] Invalid = Path.GetInvalidFileNameChars();
        private static readonly Regex Device = new Regex(
            @"^(?:CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(?:COM|LPT)[0-9¹²³]) *(?:\.|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static bool InvalidPart(string value)
        {
            return value.IndexOfAny(Invalid) >= 0;
        }

        internal static bool SafeName(string name)
        {
            return name.Length > 0 && name.Length <= 255 && !InvalidPart(name) &&
                !name.EndsWith(" ", StringComparison.Ordinal) && !name.EndsWith(".", StringComparison.Ordinal)
                && !Device.IsMatch(name);
        }

        internal static string Clean(string input)
        {
            if (String.IsNullOrWhiteSpace(input))
                throw new ArgumentException(Text.T("请先选择文件夹。", "Choose a folder first."));
            string s = input.Replace('/', '\\');
            if (s.Length > 1 && s.StartsWith("\"", StringComparison.Ordinal) && s.EndsWith("\"", StringComparison.Ordinal))
                s = s.Substring(1, s.Length - 2);
            if (!Regex.IsMatch(s, @"^[a-zA-Z]:\\"))
                throw new ArgumentException(Text.T("请选择本地磁盘的完整路径。", "Use an absolute path on a local drive."));
            s = s.TrimEnd('\\');
            if (s.Length <= 2)
                throw new ArgumentException(Text.T("请选择磁盘内的文件夹，不支持磁盘根目录。", "Select a folder, not a drive root."));
            foreach (string part in s.Substring(3).Split('\\'))
                if (!SafeName(part))
                    throw new ArgumentException(Text.T("路径含无效名称。", "Invalid path component: ") + part);
            return Path.GetFullPath(s);
        }

        internal static bool Inside(string parent, string child)
        {
            return String.Equals(parent, child, StringComparison.OrdinalIgnoreCase) ||
                child.StartsWith(parent.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool Overlap(string a, string b) { return Inside(a, b) || Inside(b, a); }

        internal static void Separate(string root, string destination)
        {
            if (Overlap(root, destination))
                throw new ArgumentException(Text.T("源和输出必须是独立文件夹，不能相同或互相包含。",
                    "Source and output must be separate. Neither may contain the other."));
        }

        internal static bool Ignored(FileSystemInfo item)
        {
            const FileAttributes unsafeFlags = FileAttributes.ReparsePoint | FileAttributes.System |
                FileAttributes.Hidden | FileAttributes.Offline | FileAttributes.Encrypted;
            return (item.Attributes & unsafeFlags) != 0 ||
                item.Name.StartsWith(".", StringComparison.Ordinal) ||
                item.Name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase) ||
                item.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase);
        }

        internal static void CheckDirectory(string path)
        {
            FileAttributes a = File.GetAttributes(path);
            if ((a & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != FileAttributes.Directory)
                throw new IOException(Text.T("需要普通目录，不能使用链接或重解析点。", "Not a regular directory or contains a link: ") + path);
        }

        // Walk components before resolving the directory handle. This also rules out
        // a junction in an ancestor and resolves short-name aliases for overlap checks.
        internal static string Folder(string input, bool mustExist)
        {
            string s = Clean(input);
            if (s.Length > MaxFolder)
                throw new PathTooLongException(Text.T("所选目录路径最多 239 个字符。", "Selected paths must be at most 239 characters."));
            string existing = s.Substring(0, 3);
            var drive = new DriveInfo(existing);
            if (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable)
                throw new ArgumentException(Text.T("仅支持本地磁盘或移动磁盘。", "Choose a local fixed or removable drive."));
            foreach (string part in s.Substring(3).Split('\\'))
            {
                string next = Path.Combine(existing, part);
                try { CheckDirectory(next); }
                catch (FileNotFoundException) { if (mustExist) throw; break; }
                catch (DirectoryNotFoundException) { if (mustExist) throw; break; }
                existing = next;
            }
            using (var handle = OpenDirectory(existing, false))
            {
                string actual = FinalPath(handle).TrimEnd('\\');
                string result = actual + "\\" + s.Substring(existing.Length).TrimStart('\\');
                result = result.TrimEnd('\\');
                if (result.Length > MaxFolder) throw new PathTooLongException();
                // A substituted drive could hide a reparse point or a different volume.
                if (!String.Equals(s.Substring(0, 2), result.Substring(0, 2), StringComparison.OrdinalIgnoreCase))
                    throw new IOException(Text.T("请使用真实磁盘路径。", "Use the physical drive path."));
                return Clean(result);
            }
        }

        internal static string Destination(string root, string input)
        {
            string dest = Folder(input, false);
            Separate(root, dest);
            return dest;
        }

        internal static string Suggest(string source)
        {
            string normal = Clean(source);
            return normal + " - Folder Prefix";
        }

        internal static void SameLocation(string expected, string current)
        {
            if (!String.Equals(expected, current, StringComparison.OrdinalIgnoreCase))
                throw new IOException(Text.T("路径已改变，请重新预览。", "A path changed. Preview again."));
        }

        internal static SafeFileHandle OpenDirectory(string path, bool pin)
        {
            const uint backupSemantics = 0x02000000, openReparsePoint = 0x00200000;
            var h = CreateFileW(path, 0, pin ? 3u : 7u, IntPtr.Zero, 3,
                backupSemantics | openReparsePoint, IntPtr.Zero);
            if (h.IsInvalid)
            {
                int code = Marshal.GetLastWin32Error();
                h.Dispose();
                throw new Win32Exception(code, new Win32Exception(code).Message + " " + path);
            }
            return h;
        }

        internal static string FinalPath(SafeFileHandle handle)
        {
            var buffer = new StringBuilder(1024);
            uint n = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Capacity, 0);
            if (n == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
            if (n >= buffer.Capacity) throw new PathTooLongException();
            string path = buffer.ToString();
            if (!path.StartsWith(@"\\?\", StringComparison.Ordinal) || path[5] != ':')
                throw new IOException(Text.T("仅支持本地磁盘路径。", "Local drive paths only."));
            return path.Substring(4);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
        private static extern SafeFileHandle CreateFileW(string name, uint access, uint share,
            IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
        private static extern uint GetFinalPathNameByHandleW(SafeFileHandle h, StringBuilder path,
            uint length, uint flags);
    }
}
