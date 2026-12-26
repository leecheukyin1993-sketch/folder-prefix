using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace FolderPrefix
{
    internal static class ConsoleApp
    {
        private static void Usage()
        {
            Console.WriteLine("Folder Prefix " + Text.Version);
            Console.WriteLine(Text.T("用法：fp.exe 源目录 输出目录 [选项] （默认只预览）",
                "Usage: fp.exe SOURCE OUTPUT [options]  (preview by default)"));
            Console.WriteLine(@"  --depth 1|2|all      " + Text.T("取几层目录名，默认 1", "Parent levels, default 1"));
            Console.WriteLine(@"  --sep TEXT           " + Text.T("分隔符，默认 _", "Separator, default _"));
            Console.WriteLine(@"  --extra TEXT         " + Text.T("额外的固定文字", "Extra text before the folder names"));
            Console.WriteLine(@"  --suffix             " + Text.T("目录名放在文件名之后", "Put folder names after the file stem"));
            Console.WriteLine(@"  --ext jpg,png        " + Text.T("仅处理指定扩展名", "Only these extensions"));
            Console.WriteLine(@"  --number             " + Text.T("自动编号，默认跳过重名组", "Number conflicts instead of skipping groups"));
            Console.WriteLine(@"  --report FILE        " + Text.T("另存 CSV / JSON 清单，不覆盖", "New CSV or JSON manifest outside both folders"));
            Console.WriteLine(@"  --apply              " + Text.T("执行复制，绝不覆盖", "Copy now, never overwrite"));
            Console.WriteLine(@"  --quiet              " + Text.T("只显示汇总", "Summary only"));
            Console.WriteLine(@"  --lang zh|en         " + Text.T("语言", "Language"));
        }

        private static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            if (args.Length == 1 && args[0] == "--version") { Console.WriteLine(Text.Version); return 0; }
            if (args.Length == 1 && (args[0] == "--help" || args[0] == "-h")) { Usage(); return 0; }
            if (args.Length < 2) { Usage(); return 2; }

            using (var stop = new CancellationTokenSource())
            {
                Console.CancelKeyPress += (s, e) => { e.Cancel = true; stop.Cancel(); };
                try
                {
                    return Run(args, stop.Token);
                }
                catch (OperationCanceledException) { return 4; }
                catch (Exception e)
                {
                    Console.Error.WriteLine(Text.T("未完成：", "Not completed: ") + e.Message);
                    return e is ArgumentException ? 2 : 1;
                }
            }
        }

        private static int Run(string[] args, CancellationToken token)
        {
            int levels = 1;
            string sep = "_", extra = "", ext = "", report = null;
            bool apply = false, number = false, suffix = false, quiet = false;
            var options = new HashSet<string>();
            for (int i = 2; i < args.Length; i++)
            {
                string key = args[i];
                if (!options.Add(key)) throw new ArgumentException("Repeated option: " + key);
                switch (key)
                {
                    case "--apply": apply = true; break;
                    case "--suffix": suffix = true; break;
                    case "--number": number = true; break;
                    case "--quiet": quiet = true; break;
                    case "--depth":
                        string d = Value(args, ref i);
                        if (d != "1" && d != "2" && d != "all") throw new ArgumentException("--depth 1|2|all");
                        levels = d == "all" ? 0 : Int32.Parse(d);
                        break;
                    case "--sep": sep = Value(args, ref i); break;
                    case "--extra": extra = Value(args, ref i); break;
                    case "--ext": ext = Value(args, ref i); break;
                    case "--report": report = Value(args, ref i); break;
                    case "--lang":
                        string lang = Value(args, ref i);
                        if (lang != "zh" && lang != "en") throw new ArgumentException("--lang zh|en");
                        Text.Chinese = lang == "zh";
                        break;
                    default: throw new ArgumentException("Unknown option: " + key);
                }
            }
            var rule = new Rule(levels, sep, extra, suffix, number, ext);
            var source = Planner.Scan(Absolute(args[0]), token, null);
            var plan = Planner.Preview(source, Absolute(args[1]), rule, token);
            if (report != null) report = Report.Validate(plan, Absolute(report));
            if (apply) plan = Transfer.Run(plan, token, null);
            if (!quiet)
            {
                foreach (var r in plan.Rows)
                    Console.WriteLine("[{0}] {1} -> {2}{3}", r.Code, r.Relative, r.Target, r.Note.Length == 0 ? "" : " | " + r.Note);
            }
            Console.WriteLine(Text.T("待复制 {0} | 已复制 {1} | 需注意 {2} | 筛除 {3}",
                "Ready {0} | Copied {1} | Attention {2} | Filtered {3}"),
                plan.Pending, plan.Copied, plan.Problems, plan.Filtered);
            if (report != null) Report.Write(plan, report);
            if (plan.Rows.Any(x => x.State == Kind.Cancelled)) return 4;
            return plan.Problems == 0 ? 0 : 3;
        }

        private static string Absolute(string s)
        {
            if (String.IsNullOrWhiteSpace(s) || s.StartsWith("--", StringComparison.Ordinal) ||
                s.EndsWith(" ", StringComparison.Ordinal))
                throw new ArgumentException("Invalid path: " + s);
            return Path.IsPathRooted(s) ? Paths.Clean(s) : Paths.Clean(Path.GetFullPath(s));
        }

        private static string Value(string[] args, ref int i)
        {
            if (++i == args.Length || args[i].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException("Missing option value: " + args[i - 1]);
            return args[i];
        }
    }
}
