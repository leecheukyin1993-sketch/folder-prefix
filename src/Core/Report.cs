using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace FolderPrefix
{
    internal static class Report
    {
        internal static string Validate(Plan plan, string file)
        {
            string clean = Paths.Clean(file);
            string ext = Path.GetExtension(clean).ToLowerInvariant();
            if (ext != ".csv" && ext != ".json")
                throw new ArgumentException(Text.T("清单扩展名应为 .csv 或 .json。", "Choose .csv or .json for the manifest."));
            string parent = Paths.Folder(Path.GetDirectoryName(clean), true);
            string result = Path.Combine(parent, Path.GetFileName(clean));
            if (result.Length >= 260) throw new PathTooLongException();
            if (Paths.Overlap(plan.Root, result) || Paths.Overlap(plan.Destination, result))
                throw new IOException(Text.T("请把清单保存在源目录和输出目录之外。", "Save the manifest outside source and output."));
            if (File.Exists(result) || Directory.Exists(result))
                throw new IOException(Text.T("已有同名清单，请换一个名称。", "Manifest already exists. Choose a different name."));
            return result;
        }

        internal static void Write(Plan plan, string file)
        {
            string result = Validate(plan, file);
            string parent = Path.GetDirectoryName(result);
            bool json = result.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
            string tmp = Transfer.StageName(parent);
            using (var folder = Paths.OpenDirectory(parent, true))
            {
                Paths.SameLocation(parent, Paths.FinalPath(folder));
                bool created = false;
                try
                {
                    using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        created = true;
                        using (var writer = new StreamWriter(stream, new UTF8Encoding(!json)))
                        {
                            if (json) WriteJson(plan, writer); else WriteCsv(plan, writer);
                        }
                    }
                    File.Move(tmp, result);
                    created = false;
                }
                finally { if (created) File.Delete(tmp); }
            }
        }

        internal static string Cell(string data)
        {
            string start = data.TrimStart();
            if (start.Length > 0 && "=+-@＝＋－＠".IndexOf(start[0]) >= 0)
                data = "\t" + data;
            return "\"" + data.Replace("\"", "\"\"") + "\"";
        }

        private static string Message(Plan plan, Row row)
        {
            // Keep absolute source and output prefixes out of typical system errors.
            return row.Note.Replace(plan.Root, "[source]").Replace(plan.Destination, "[output]");
        }

        internal static void WriteCsv(Plan plan, TextWriter writer)
        {
            writer.NewLine = "\r\n";
            writer.WriteLine(Text.T("源相对路径,目标文件名,状态,字节,说明",
                "Relative source,Target filename,Status,Bytes,Note"));
            foreach (Row row in plan.Rows)
                writer.WriteLine(String.Join(",", new[] { row.Relative, row.Target, row.Label,
                    row.File.Size.ToString(System.Globalization.CultureInfo.InvariantCulture), Message(plan, row) }
                    .Select(Cell)));
        }

        internal static void WriteJson(Plan plan, TextWriter writer)
        {
            var serializer = new JavaScriptSerializer();
            writer.WriteLine("[");
            bool first = true;
            foreach (Row row in plan.Rows)
            {
                if (!first) writer.WriteLine(",");
                first = false;
                writer.Write(serializer.Serialize(new {
                    source = row.Relative, target = row.Target, status = row.Code,
                    bytes = row.File.Size, note = Message(plan, row)
                }));
            }
            writer.WriteLine();
            writer.WriteLine("]");
        }
    }
}
