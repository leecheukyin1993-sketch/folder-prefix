using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;

namespace FolderPrefix
{
    internal static class Text
    {
        internal const string Version = "1.0.0";
        internal static bool Chinese = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
        internal static string T(string zh, string en) { return Chinese ? zh : en; }

        internal static string Size(long value)
        {
            double size = value;
            string[] units = { "B", "KB", "MB", "GB", "TB", "PB", "EB" };
            int i = 0;
            while (size >= 1024 && i < units.Length - 1) { size /= 1024; i++; }
            return size.ToString(i == 0 ? "0" : "0.#", CultureInfo.InvariantCulture) + " " + units[i];
        }

        internal static bool Expected(Exception e)
        {
            return e is IOException || e is Win32Exception || e is ArgumentException ||
                e is UnauthorizedAccessException || e is NotSupportedException ||
                e is System.Security.SecurityException;
        }
    }

    // An immutable naming rule shared by preview and execution. Zero levels means all.
    internal sealed class Rule
    {
        internal readonly int Levels;
        internal readonly string Separator, Extra;
        internal readonly bool Suffix, Number;
        private readonly HashSet<string> extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal Rule(int levels, string separator, string extra, bool suffix, bool number, string filter)
        {
            if (levels < 0 || levels > 2)
                throw new ArgumentException(Text.T("目录层级只能是 1、2 或全部。", "Use 1, 2 or all levels."));
            if (separator == null || extra == null || separator.Length > 12 || extra.Length > 80 ||
                Paths.InvalidPart(separator) || Paths.InvalidPart(extra))
                throw new ArgumentException(Text.T("分隔符或附加文字包含无效字符，或长度过长。", "Check separator and extra text for invalid characters or excessive length."));
            Levels = levels;
            Separator = separator;
            Extra = extra.Trim();
            Suffix = suffix;
            Number = number;
            foreach (string raw in filter.Split(new[] { ',', ';', ' ', '，', '；', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string ext = raw.StartsWith("*.", StringComparison.Ordinal) ? raw.Substring(2) :
                    raw.StartsWith(".", StringComparison.Ordinal) ? raw.Substring(1) : raw;
                if (Paths.InvalidPart(ext) || ext.Length == 0 || ext.Contains("."))
                    throw new ArgumentException(Text.T("扩展名示例：jpg, png, pdf。", "Use extensions such as jpg, png, pdf."));
                extensions.Add("." + ext);
            }
            if (!String.IsNullOrWhiteSpace(filter) && extensions.Count == 0)
                throw new ArgumentException(Text.T("请填写有效的扩展名。", "Enter valid extensions."));
        }

        internal bool Matches(string relative)
        {
            return extensions.Count == 0 || extensions.Contains(Path.GetExtension(relative));
        }

        internal string Name(string rootName, string relative)
        {
            string[] parts = relative.Split('\\');
            int count = parts.Length - 1;
            int take = Levels == 0 ? count : Math.Min(count, Levels);
            string stem = Path.GetFileNameWithoutExtension(parts[count]);
            string ext = Path.GetExtension(parts[count]);
            var tokens = new List<string>();
            if (Suffix) tokens.Add(stem);
            if (Extra.Length != 0) tokens.Add(Extra);
            if (count == 0) tokens.Add(rootName);
            else tokens.AddRange(parts.Skip(count - take).Take(take));
            if (!Suffix) tokens.Add(stem);
            return String.Join(Separator, tokens) + ext;
        }
    }

    internal sealed class Entry
    {
        internal readonly string Relative, Note;
        internal readonly long Size, Modified;
        internal Entry(string relative, long size, long modified, string note = "")
        {
            Relative = relative; Size = size; Modified = modified; Note = note;
        }
    }

    internal enum Kind { Ready, Numbered, Conflict, Skipped, Copied, Failed, Cancelled }

    internal sealed class Row
    {
        internal readonly Entry File;
        internal Kind State;
        internal string Note;
        public string Target { get; internal set; }
        public string Relative { get { return File.Relative; } }
        public string SourceName { get { return Path.GetFileName(Relative); } }
        public string Parent { get { return Path.GetDirectoryName(Relative); } }
        public string Hint { get { return Note.Length == 0 ? Relative : Note; } }
        public bool CanCopy { get { return State == Kind.Ready || State == Kind.Numbered; } }
        public bool Attention { get { return !CanCopy && State != Kind.Copied; } }
        public string Code { get { return State.ToString(); } }
        public string Label
        {
            get
            {
                switch (State)
                {
                    case Kind.Ready: return Text.T("可复制", "Ready");
                    case Kind.Numbered: return Text.T("已编号", "Numbered");
                    case Kind.Conflict: return Text.T("重名", "Conflict");
                    case Kind.Skipped: return Text.T("跳过", "Skipped");
                    case Kind.Copied: return Text.T("已复制", "Copied");
                    case Kind.Failed: return Text.T("失败", "Failed");
                    default: return Text.T("已取消", "Cancelled");
                }
            }
        }
        internal Row(Entry file, string target, Kind kind, string note)
        {
            File = file; Target = target; State = kind; Note = note;
        }
        internal Row Clone() { return new Row(File, Target, State, Note); }
    }

    internal sealed class Inventory
    {
        internal readonly string Root;
        internal readonly List<Entry> Entries;
        internal Inventory(string root, List<Entry> entries) { Root = root; Entries = entries; }
    }

    internal sealed class Plan
    {
        internal readonly string Root, Destination;
        internal readonly List<Row> Rows;
        internal readonly int Filtered;
        internal int Pending { get { return Rows.Count(r => r.CanCopy); } }
        internal int Copied { get { return Rows.Count(r => r.State == Kind.Copied); } }
        internal int Problems { get { return Rows.Count(r => r.Attention); } }
        internal long Bytes { get { return Rows.Where(r => r.CanCopy).Sum(r => r.File.Size); } }
        internal Plan(string root, string destination, List<Row> rows, int filtered)
        {
            Root = root; Destination = destination; Rows = rows; Filtered = filtered;
        }
    }

    internal sealed class ProgressInfo
    {
        internal readonly int Current, Total;
        internal readonly string Name;
        internal readonly double Fraction;
        internal ProgressInfo(int current, int total, string name, double fraction)
        {
            Current = current; Total = total; Name = name; Fraction = fraction;
        }
    }
}
