using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

namespace FolderPrefix
{
    internal static class CoreChecks
    {
        private static string work;
        private static int passed;
        private static readonly CancellationToken None = CancellationToken.None;
        private static readonly Rule Default = new Rule(1, "_", "", false, false, "");
        private static readonly Rule Number = new Rule(1, "_", "", false, true, "");
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception("Failed: " + message);
            passed++;
        }
        private static void Reject(Action action, string message)
        {
            try { action(); }
            catch (Exception e)
            {
                if (!Text.Expected(e) && !(e is OperationCanceledException)) throw;
                passed++;
                return;
            }
            throw new Exception("Should have rejected: " + message);
        }
        private static string Dir(string relative)
        {
            return Directory.CreateDirectory(Path.Combine(work, relative)).FullName;
        }
        private static string Put(string relative, string value)
        {
            string path = Path.Combine(work, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, value);
            return path;
        }
        private static Plan Make(string folder, string output, Rule rule)
        {
            return Planner.Preview(Planner.Scan(Path.Combine(work, folder), None, null),
                Path.Combine(work, output), rule, None);
        }
        private static int Main(string[] args)
        {
            try
            {
                Text.Chinese = false;
                work = Directory.CreateDirectory(Path.Combine(args[0], "core-" + Guid.NewGuid().ToString("N").Substring(0,8))).FullName;
                Console.WriteLine("Test tree: " + work);
                Rules();
                PathsAndFiles();
                Changes();
                Interruptions();
                Manifests();
                LongName();
                StreamIntegrity();
                ManyConflicts();
                if (args.Length > 1 && args[1] == "stress") Stress();
                Console.WriteLine("PASS core: {0} checks", passed);
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }

        private static void Rules()
        {
            Check(Default.Name("Site", @"A\B\x.jpg") == "B_x.jpg", "one level");
            Check(Default.Name("Site", "x") == "Site_x", "direct child");
            var two = new Rule(2," - ","P5",true,false,"JPG，png;.gif,*.bmp");
            Check(two.Name("Site", @"A\B\C\x.tar.gz") == "x.tar - P5 - B - C.gz", "suffix with compound extension");
            Check(two.Name("Site", @"中\照片") == "照片 - P5 - 中", "one level below source");
            Check(two.Matches("X.JpG") && two.Matches("X.GIF") && two.Matches("X.png") && two.Matches("x.bmp") &&
                !two.Matches("a.jpg.exe") && !two.Matches("a"), "extension filter");
            var all = new Rule(0,"","",false,false,"");
            Check(all.Name("Site", @"A\B\C\7") == "ABC7", "all, empty separator");
            Check(new Rule(1," ","",false,false,"").Name("Site", @"A\2.txt") == "A 2.txt", "space separator");
            foreach (string s in new[] { @"\", "/", "..\\", "\\\\server", ":", "a\n", "*", "|", "?", "\u0000" })
            {
                Reject(() => new Rule(1,s,"",false,false,""), "invalid separator");
                Reject(() => new Rule(1,"_",s,false,false,""), "invalid text");
            }
            foreach (string s in new[] { "*.tar.gz", "*", "?", "；", ".", "<a>" })
                Reject(() => new Rule(1,"_","",false,false,s), "bad filter");
            Reject(() => new Rule(3,"_","",false,false,""), "bad depth");
            foreach (string name in new[] { "CON.txt", "com¹", "Nul", "LPT2.tar.gz", "xyz.", "abc ", "..", "AUX .pdf", "a:b", @"a\b", "CONOUT$", new string('x',256) })
                Check(!Paths.SafeName(name), "unsafe " + name);
            foreach (var s in new[] { @"C:\", @"C:\foo\..\a", @"X:relative", @"\\host\folder", @"\\?\C:\z", @"\temp", "a:b", "D:\\dir.\\x", @"C:\folder\con.jpg", "C:\\foo " })
                Reject(() => Paths.Clean(s), "invalid path " + s);
            Check(Paths.Clean("\"C:/a folder/\"") == @"C:\a folder", "pasted path");
            Check(Paths.Overlap(@"D:\TEST", @"D:\test\dir"), "nested case");
            Check(!Paths.Overlap(@"D:\test", @"D:\test2"), "boundary");
        }

        private static void PathsAndFiles()
        {
            string src = Dir("A"), dest = Path.Combine(work, "A2");
            Put(@"A\sub\01.txt", "中文 hello");
            Put(@"A\sub\z", "");
            Put(@"A\d1\2026.12\README", "a");
            Put(@"A\d2\2026.12\README", "b");
            Put(@"A\💼\详细,记录.pdf", "x");
            Put(@"A\info.json", "[]");
            string hidden = Put(@"A\h.txt", "hidden");
            File.SetAttributes(hidden, FileAttributes.Hidden);
            Put(@"A\.env", "skip");
            Put(@"A\.git\settings", "ignore");
            Put(@"A\Thumbs.db", "thumb");
            var source = Planner.Scan(src, None, null);
            Reject(() => Planner.Scan(Path.Combine(src, ".git"),None,null), "dot source root");
            Check(source.Entries.Count == 10, "scan counts directory skip once");
            Check(!source.Entries.Any(e=>e.Relative.Contains("settings")), "dot directory not descended");
            Check(source.Entries.Count(e=>e.Note.Length>0) == 4, "hidden entries");
            Check(source.Entries.Any(e=>e.Relative.Contains("💼")), "surrogate pair");
            Reject(() => Planner.Preview(source, src, Default, None), "same root");
            Reject(() => Planner.Preview(source, work, Default, None), "ancestor");
            Reject(() => Planner.Preview(source, src + @"\inner\dir", Default, None), "descendant");
            Reject(() => Planner.Preview(source, hidden, Default, None), "file as folder");
            Reject(() => Planner.Scan(dest, None, null), "missing source");
            var skip = Planner.Preview(source, dest, Default, None);
            Check(skip.Pending == 4 && skip.Problems == 6, "both duplicate members skipped");
            var auto = Planner.Preview(source, dest, Number, None);
            Check(auto.Pending == 6 && !Directory.Exists(dest), "no output side effects");
            Check(auto.Rows.Any(x=>x.Target=="2026.12_README (2)"), "extensionless name with dotted parent");
            var result = Transfer.Run(auto, None, null);
            Check(auto.Pending == 6 && result.Copied == 6, "preview stays immutable");
            Check(Directory.GetFiles(dest).Length == 6, "no temporary items");
            foreach (var row in result.Rows.Where(x=>x.State==Kind.Copied))
                Check(File.ReadAllBytes(Path.Combine(src,row.Relative)).SequenceEqual(File.ReadAllBytes(Path.Combine(dest,row.Target))), "exact content");
            Check(new FileInfo(Path.Combine(dest,"sub_z")).Length == 0, "empty file");
            var replay = Transfer.Run(auto, None, null);
            Check(replay.Copied == 0 && replay.Rows.Count(x=>x.State==Kind.Failed)==6, "replay cannot overwrite");
            Check(Make("A","A2",Default).Pending==0, "rescan protects existing");
            Check(Make("A","A2",Number).Pending==6, "rescan with numbering");
            var none = Make("A","empty-out",new Rule(1,"_","",false,false,"gif"));
            Check(none.Filtered==6 && none.Pending==0, "all extensions excluded");
            Transfer.Run(none, None, null);
            Check(!Directory.Exists(none.Destination), "zero matches no output");
            Dir("empty");
            Check(Make("empty","new-output",Default).Rows.Count==0, "empty folder");
            var restricted = new Rule(1, "_", new string('x',80),false,false,"");
            var longInput = new Inventory(src,new List<Entry>{new Entry("folder\\" + new string('x',185),0,0)});
            Check(Planner.Build(longInput,dest,restricted,new string[0],None).Problems==1, "invalid generated length");
        }

        private static void Changes()
        {
            string original = Put(@"before\changed.txt", "before");
            Put(@"before\moved.txt", "moved");
            string locked = Put(@"before\locked.txt","locked");
            Put(@"before\taken.txt","different");
            Put(@"before\dir.txt","also different");
            Put(@"before\ok.txt","correct");
            var plan = Make("before","after",Default);
            File.AppendAllText(original," edit");
            File.Move(Path.Combine(work,@"before\moved.txt"), Path.Combine(work,@"before\gone.txt"));
            string occupant = Put(@"after\before_taken.txt","keep");
            Dir(@"after\before_dir.txt");
            Plan done;
            using (var stream = new FileStream(locked,FileMode.Open,FileAccess.Read,FileShare.None))
                done = Transfer.Run(plan, None, null);
            Check(done.Copied == 1 && done.Problems == 5, "changed, missing, locked, file and directory races");
            Check(File.ReadAllText(occupant)=="keep", "existing bytes");
            Check(File.ReadAllText(Path.Combine(work,@"after\before_ok.txt")) == "correct", "continue on individual failure");
            Check(Directory.GetFileSystemEntries(plan.Destination).Length == 3,"no debris on failures");
            var c = new CancellationTokenSource();
            c.Cancel();
            Reject(() => Planner.Scan(plan.Root,c.Token,null), "cancel scan");
            var cancelled = Make("before","cancelled",Default);
            Check(Transfer.Run(cancelled,c.Token,null).Rows.All(r=>r.State==Kind.Cancelled) &&
                !Directory.Exists(cancelled.Destination), "pre-cancelled transfer");
            var during = new CancellationTokenSource();
            Check(Transfer.Run(cancelled,during.Token,x=>during.Cancel()).Rows.All(r=>r.State==Kind.Cancelled), "cancel on first progress");
            Check(Directory.GetFiles(cancelled.Destination).Length == 0,"cancel before write");
            var blocked = Make("before", "later-file", Default);
            Put("later-file","keep");
            Reject(() => Transfer.Run(blocked,None,null), "output became a file");
        }

        private static void Interruptions()
        {
            string file = Put(@"interrupt\test.bin", new string('x', 1024*1024));
            File.SetAttributes(file, FileAttributes.ReadOnly);
            var plan = Make("interrupt","interrupted-out",Default);
            var row = plan.Rows.Single();
            Directory.CreateDirectory(plan.Destination);
            var c = new CancellationTokenSource();
            var a = new byte[32768]; var b = new byte[a.Length];

            Reject(() => Transfer.CopyOne(plan,row,a,b,c.Token,progress => {
                if (progress > 0.66 && progress < 0.99) c.Cancel();
            }), "cancel part-way through verification");
            Check(c.IsCancellationRequested && Directory.GetFileSystemEntries(plan.Destination).Length == 0,
                "cancelled read-only staged file removed");
            var nativeStop = new CancellationTokenSource();
            Reject(() => Transfer.CopyOne(plan,row,a,b,nativeStop.Token,value => nativeStop.Cancel()),
                "stop at native progress callback");
            Check(nativeStop.IsCancellationRequested && Directory.GetFileSystemEntries(plan.Destination).Length == 0,
                "native copy cancellation did not leave a partial file");
            string final = Path.Combine(plan.Destination,row.Target);
            bool injected = false;
            Reject(() => Transfer.CopyOne(plan,row,a,b,None,progress=>{
                if (!injected && progress>0.66)
                {
                    File.WriteAllText(final,"another process");
                    injected=true;
                }
            }), "last-moment conflict");
            Check(injected && File.ReadAllText(final)=="another process","concurrent file protected");
            Check(Directory.GetFileSystemEntries(plan.Destination).Length==1,"failed commit cleaned up stage");
            Check(File.GetAttributes(file).HasFlag(FileAttributes.ReadOnly) && new FileInfo(file).Length==1024*1024,"original is intact");
            var huge = new Row(new Entry("test.bin",Int64.MaxValue,0),"test.bin",Kind.Ready,"");
            var noSpace = new Plan(plan.Root,Path.Combine(work,"no-space"),new List<Row>{huge},0);
            Reject(() => Transfer.Run(noSpace,None,null), "insufficient free space");
            Check(!Directory.Exists(noSpace.Destination),"no output on insufficient space");
        }

        private static void Manifests()
        {
            Put(@"report\=cmd,xyz\+name.txt", "data");
            var plan = Make("report", "out.csv\\sub", Default);
            Reject(() => Report.Write(plan,Path.Combine(work,"out.csv")), "report masks destination");
            Reject(() => Report.Write(plan,Path.Combine(plan.Root,"map.csv")), "write in source");
            Reject(() => Report.Write(plan,Path.Combine(work,"report.doc")), "unsupported report");
            Check(!File.Exists(Path.Combine(work,"out.csv")), "invalid report side effect");
            string csv = Path.Combine(work,"map.csv"), json = Path.Combine(work,"map.json");
            Report.Write(plan,csv);
            Report.Write(plan,json);
            Check(File.ReadAllBytes(csv).Take(3).SequenceEqual(new byte[]{239,187,191}), "CSV BOM");
            Check(File.ReadAllText(csv).Contains("\"\t=cmd,xyz\\+name.txt\"") && File.ReadAllText(csv).Contains("\r\n"),"formula and comma");
            foreach (char c in "=+-@＝＋－＠")
                Check(Report.Cell(" " + c + "foo").StartsWith("\"\t",StringComparison.Ordinal),"guard " + c);
            Check(Report.Cell("a\"b") == "\"a\"\"b\"","quote escape");
            var parsed = new JavaScriptSerializer().Deserialize<Dictionary<string,object>[]>(File.ReadAllText(json));
            Check((string)parsed[0]["source"] == @"=cmd,xyz\+name.txt", "JSON exact");
            Reject(() => Report.Write(plan,csv), "existing report");
            Dir(plan.Destination);
            Reject(() => Report.Write(plan,Path.Combine(plan.Destination,"map.csv")), "write in output");
        }

        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true, ExactSpelling=true)]
        private static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr attrs,uint mode,uint flags,IntPtr template);
        private static void LongName()
        {
            string root = Dir("long");
            string path = Path.Combine(root, new string('x', 268 - root.Length));
            using (var h = CreateFileW(@"\\?\"+path,0x40000000,0,IntPtr.Zero,1,0x80,IntPtr.Zero))
                Check(!h.IsInvalid,"create long leaf");
            Put(@"long\normal.txt","keep");
            var plan = Make("long","long-out",Default);
            Check(plan.Pending == 1 && plan.Problems == 1, "overlong leaf keeps siblings");
            Check(Transfer.Run(plan,None,null).Copied == 1,"short sibling succeeds");
        }

        private static void StreamIntegrity()
        {
            var dir = Dir("stream");
            var path = Put(@"stream\info.txt", "text");
            var named = new DriveInfo(Path.GetPathRoot(dir)).DriveFormat == "NTFS";
            var payload = new byte[] {0,9,5,0,251,3};
            if (named)
                using (var h=CreateFileW(path+":test-stream",0x40000000,0,IntPtr.Zero,1,0x80,IntPtr.Zero))
                using (var stream = new FileStream(h,FileAccess.Write))
                    stream.Write(payload,0,payload.Length);
            File.SetAttributes(path, FileAttributes.ReadOnly);
            var result = Transfer.Run(Make("stream","stream-out",Default), None, null);
            Check(result.Copied == 1, "read-only source");
            string copied = Path.Combine(result.Destination,"stream_info.txt");
            Check((File.GetAttributes(copied)&FileAttributes.ReadOnly)!=0, "read-only preserved");
            Check(File.GetLastWriteTimeUtc(path)==File.GetLastWriteTimeUtc(copied), "last write preserved");
            if (named)
            {
                using (var h=CreateFileW(copied+":test-stream",0x80000000,1,IntPtr.Zero,3,0x80,IntPtr.Zero))
                using (var stream = new FileStream(h,FileAccess.Read))
                {
                    byte[] bytes = new byte[6];
                    Check(stream.Read(bytes,0,6)==6 && bytes.SequenceEqual(payload), "NTFS additional stream");
                }
                Console.WriteLine("PASS NTFS named stream retained");
            }
            string blob = Path.Combine(dir,"larger.bin");
            var bytes2 = new byte[2*1024*1024+13];
            new Random(5678).NextBytes(bytes2);
            File.WriteAllBytes(blob,bytes2);
            var large = Transfer.Run(Make("stream","stream-next",Default),None,null);
            Check(large.Copied==2 && File.ReadAllBytes(Path.Combine(large.Destination,"stream_larger.bin")).SequenceEqual(bytes2), "multi-buffer verification");
            using (var input = new MemoryStream(new byte[] {1,2,3,4}))
                Reject(() => Transfer.Verify(input,path,new byte[3],new byte[3],None,x=>{}), "size match but byte mismatch");
            using (var input = new MemoryStream(bytes2))
            {
                var c = new CancellationTokenSource();
                Reject(() => Transfer.Verify(input,blob,new byte[64],new byte[64],c.Token,x=>c.Cancel()), "cancel in verification");
                Check(c.IsCancellationRequested && input.Position == 64, "cancel at next chunk");
            }
        }

        private static void ManyConflicts()
        {
            var rows = new List<Entry>();
            for (int i=0;i<12350;i++) rows.Add(new Entry(i+@"\album\same.jpg",0,0));
            var sw = Stopwatch.StartNew();
            var plan = Planner.Build(new Inventory("letters", rows),"out",Number,new[]{"album_same.jpg"},None);
            Check(plan.Pending == rows.Count && plan.Rows.Select(r=>r.Target).Distinct(StringComparer.OrdinalIgnoreCase).Count()==rows.Count,"large duplicate group");
            Check(plan.Rows.Last().Target=="album_same (12351).jpg","large group last");
            Console.WriteLine("PASS 12,350-way collision allocation: {0} ms",sw.ElapsedMilliseconds);
        }

        private static void Stress()
        {
            var watch = Stopwatch.StartNew();
            string input = Dir("themes");
            const int count = 95*130;
            for(int theme=0;theme<95;theme++)
            {
                string folder=Dir("themes\\Theme-" + theme.ToString("D2"));
                for(int icon=0;icon<130;icon++)
                {
                    string name = "icon-" + icon.ToString("D3") + ".svg";
                    File.WriteAllText(Path.Combine(folder,name),Svg(theme,icon));
                }
            }
            long create = watch.ElapsedMilliseconds; watch.Restart();
            var scan=Planner.Scan(input,None,null);
            long scanMs = watch.ElapsedMilliseconds; watch.Restart();
            var plan=Planner.Preview(scan,Path.Combine(work,"flat"),new Rule(1,"_","",false,false,"svg"),None);
            long preview = watch.ElapsedMilliseconds; watch.Restart();
            Check(plan.Pending==count && plan.Problems==0,"all planned");
            var result=Transfer.Run(plan,None,null);
            long copy = watch.ElapsedMilliseconds; watch.Restart();
            Check(result.Copied==count && Directory.GetFiles(result.Destination).Length==count, "all copied");
            string json=Path.Combine(work,"stress.json");
            Report.Write(result,json);
            Report.Write(result,Path.Combine(work,"stress.csv"));
            var data = new JavaScriptSerializer { MaxJsonLength = 16*1024*1024 }.Deserialize<Dictionary<string,object>[]>(File.ReadAllText(json));
            Check(data.Length==count, "all reported");
            for(int i=0;i<count;i++)
            {
                string relative = "Theme-" + (i/130).ToString("D2") + "\\icon-" + (i%130).ToString("D3") + ".svg";
                string target = relative.Replace('\\','_');
                if ((string)data[i]["source"]!=relative || (string)data[i]["target"]!=target || (string)data[i]["status"]!="Copied" ||
                    result.Rows[i].Target!=plan.Rows[i].Target || File.ReadAllText(Path.Combine(input,relative))!=Svg(i/130,i%130) ||
                    File.ReadAllText(Path.Combine(result.Destination,target))!=Svg(i/130,i%130))
                    throw new Exception("Stress mismatch at " + relative);
            }
            Check(File.ReadLines(Path.Combine(work,"stress.csv")).Count()==count+1,"CSV length");
            Console.WriteLine("PASS stress: 95 x 130 = 12,350. Fixture {0} ms, scan {1} ms, plan {2} ms, copy+byte-check {3} ms, manifest+independent verification {4} ms",create,scanMs,preview,copy,watch.ElapsedMilliseconds);
        }
        private static string Svg(int theme,int icon)
        {
            return "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"20\" height=\"20\"><title>" + theme + "-" + icon +
                "</title><circle cx=\"10\" cy=\"10\" r=\"8\" fill=\"#" + (theme*130+icon).ToString("X6",CultureInfo.InvariantCulture) + "\"/></svg>";
        }
    }
}
