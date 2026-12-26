using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace FolderPrefix
{
    internal static class Planner
    {
        private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

        internal static Inventory Scan(string input, CancellationToken cancel, Action<int> progress)
        {
            string root = Paths.Folder(input, true);
            if (Paths.Ignored(new DirectoryInfo(root)))
                throw new ArgumentException(Text.T("请选择普通、可用且未隐藏的源目录。", "Select an ordinary, non-hidden, available source folder."));
            var entries = new List<Entry>();
            var pending = new Stack<string>();
            pending.Push(root);
            var clock = Stopwatch.StartNew();
            while (pending.Count > 0)
            {
                cancel.ThrowIfCancellationRequested();
                string directory = pending.Pop();
                FileSystemInfo[] children;
                try
                {
                    Paths.CheckDirectory(directory);
                    children = new DirectoryInfo(directory).GetFileSystemInfos();
                }
                catch (Exception e)
                {
                    if (!Text.Expected(e) || directory == root) throw;
                    entries.Add(new Entry(directory.Substring(root.Length + 1), 0, 0, e.Message));
                    continue;
                }
                foreach (FileSystemInfo child in children)
                {
                    cancel.ThrowIfCancellationRequested();
                    string path = Path.Combine(directory, child.Name);
                    string relative = path.Substring(root.Length + 1);
                    try
                    {
                        if (!Paths.SafeName(child.Name) || path.Length >= 260 ||
                            (child is DirectoryInfo && path.Length > 247))
                            entries.Add(new Entry(relative, 0, 0, Text.T("路径过长或名称无效。", "Path too long or unsupported name.")));
                        else if (Paths.Ignored(child))
                            entries.Add(new Entry(relative, 0, 0, Text.T("隐藏项、链接、系统、加密或离线项目。", "Hidden, link, system, encrypted or offline item.")));
                        else if (child is DirectoryInfo)
                            pending.Push(path);
                        else
                            entries.Add(new Entry(relative, ((FileInfo)child).Length, child.LastWriteTimeUtc.Ticks));
                    }
                    catch (Exception e)
                    {
                        if (!Text.Expected(e)) throw;
                        entries.Add(new Entry(relative, 0, 0, e.Message));
                    }
                    if (progress != null && clock.ElapsedMilliseconds > 125)
                    {
                        progress(entries.Count);
                        clock.Restart();
                    }
                }
            }
            entries.Sort((a,b) => {
                int c = Names.Compare(a.Relative, b.Relative);
                return c == 0 ? StringComparer.Ordinal.Compare(a.Relative,b.Relative) : c;
            });
            return new Inventory(root, entries);
        }

        internal static Plan Preview(Inventory source, string output, Rule rule, CancellationToken cancel)
        {
            string dest = Paths.Destination(source.Root, output);
            var existing = new HashSet<string>(Names);
            if (Directory.Exists(dest))
            {
                foreach (string item in Directory.EnumerateFileSystemEntries(dest))
                {
                    cancel.ThrowIfCancellationRequested();
                    existing.Add(Path.GetFileName(item));
                }
            }
            return Build(source, dest, rule, existing, cancel);
        }

        internal static Plan Build(Inventory source, string dest, Rule rule, IEnumerable<string> existing, CancellationToken cancel)
        {
            var occupied = new HashSet<string>(existing, Names);
            var reserved = new HashSet<string>(Names);
            var repeated = new HashSet<string>(Names);
            var rows = new List<Row>();
            int filtered = 0;
            string rootName = Path.GetFileName(source.Root);
            foreach (var entry in source.Entries)
            {
                cancel.ThrowIfCancellationRequested();
                if (entry.Note.Length != 0)
                {
                    rows.Add(new Row(entry, "", Kind.Skipped, entry.Note));
                    continue;
                }
                if (!rule.Matches(entry.Relative)) { filtered++; continue; }
                string target = rule.Name(rootName, entry.Relative);
                if (!Paths.SafeName(target) || dest.Length + 1 + target.Length >= 260)
                {
                    rows.Add(new Row(entry, target, Kind.Skipped,
                        Text.T("名称无效或输出路径太长。请缩短目录或前缀。", "Invalid name or output path too long. Shorten the folder or prefix.")));
                    continue;
                }
                if (!reserved.Add(target)) repeated.Add(target);
                rows.Add(new Row(entry, target, Kind.Ready, ""));
            }
            // Reserve every natural name before allocating numbers. A real "file (2)"
            // must not be displaced by an earlier collision for "file".
            var next = new Dictionary<string,int>(Names);
            foreach (var row in rows)
            {
                cancel.ThrowIfCancellationRequested();
                if (!row.CanCopy) continue;
                bool taken = occupied.Contains(row.Target);
                if (!rule.Number && (taken || repeated.Contains(row.Target)))
                {
                    row.State = Kind.Conflict;
                    row.Note = taken ? Text.T("输出位置已有同名项目。", "Name already exists at the destination.") :
                        Text.T("多个原件将使用同一名称，已跳过整组。", "Multiple sources share this name. The entire group is skipped.");
                    continue;
                }
                if (taken)
                {
                    int n;
                    if (!next.TryGetValue(row.Target, out n)) n = 2;
                    string ext = Path.GetExtension(row.Relative);
                    string stem = row.Target.Substring(0, row.Target.Length - ext.Length);
                    string candidate;
                    do
                    {
                        cancel.ThrowIfCancellationRequested();
                        candidate = stem + " (" + (n++).ToString(System.Globalization.CultureInfo.InvariantCulture) + ")" + ext;
                    } while (occupied.Contains(candidate) || reserved.Contains(candidate));
                    next[row.Target] = n;
                    row.Target = candidate;
                    if (!Paths.SafeName(candidate) || dest.Length + 1 + candidate.Length >= 260)
                    {
                        row.State = Kind.Skipped;
                        row.Note = Text.T("编号后路径过长。", "Numbered path is too long.");
                        continue;
                    }
                    row.State = Kind.Numbered;
                }
                occupied.Add(row.Target);
            }
            return new Plan(source.Root, dest, rows, filtered);
        }
    }
}
