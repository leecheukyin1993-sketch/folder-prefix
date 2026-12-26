using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace FolderPrefix
{
    internal sealed partial class MainWindow : Window
    {
        private Grid layout;
        private readonly DispatcherTimer debounce = new DispatcherTimer();
        private string source;
        private Inventory inventory;
        private Plan plan;
        private CancellationTokenSource active;
        private bool changing, finished, copying, exporting, closing;
        private string viewError = "";
        private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(75, 96, 107));
        private static readonly Brush Warning = new SolidColorBrush(Color.FromRgb(157, 62, 17));
        private static readonly Brush Green = new SolidColorBrush(Color.FromRgb(0, 103, 87));

        private static string T(string zh, string en) { return Text.T(zh, en); }
        internal TElement Find<TElement>(string name) where TElement : FrameworkElement
        {
            return (TElement)layout.FindName(name);
        }
        internal Plan Current { get { return plan; } }
        internal bool Working { get { return active != null || debounce.IsEnabled || exporting; } }
        private bool Locked { get { return copying || exporting; } }
        private TextBox Box(string id) { return Find<TextBox>(id); }
        private TextBlock Block(string id) { return Find<TextBlock>(id); }
        private Button ButtonOf(string id) { return Find<Button>(id); }
        private RadioButton Radio(string id) { return Find<RadioButton>(id); }
        private DataGrid Table { get { return Find<DataGrid>("Rows"); } }
        private bool Checked(string id) { return Radio(id).IsChecked == true; }
        private void ShowPart(string id, bool visible)
        {
            Find<FrameworkElement>(id).Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }

        internal MainWindow()
        {
            Title = "Folder Prefix";
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI, Microsoft YaHei");
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var area = SystemParameters.WorkArea;
            Width = Math.Min(1150, area.Width);
            Height = Math.Min(838, area.Height);
            MinWidth = Math.Min(890, area.Width);
            MinHeight = Math.Min(570, area.Height);
            AllowDrop = true;
            debounce.Interval = TimeSpan.FromMilliseconds(230);
            debounce.Tick += (s,e) => { debounce.Stop(); Preview(); };
            RenderView();
            Preview();
            PreviewKeyDown += Shortcuts;
            PreviewDragOver += OnDrag;
            PreviewDragLeave += (s,e) => ShowPart("DragCue", false);
            PreviewDrop += (s,e) => {
                ShowPart("DragCue", false);
                e.Handled = true;
                if (Locked) return;
                string folder = DroppedFolder(e.Data);
                if (folder != null) UseSource(folder);
                else Alert(T("请一次拖入一个普通文件夹。", "Drop one regular folder at a time."));
            };
            Closing += (s,e) => {
                if (copying)
                {
                    e.Cancel = true;
                    if (!closing && Confirm(T("停止复制并退出？已复制的文件会保留。",
                        "Cancel and exit? Completed copies will be kept.")))
                    {
                        // The modal dialog pumps Dispatcher messages. CopyAsync can
                        // finish and dispose the request while the prompt is open.
                        closing = true;
                        if (copying && active != null) active.Cancel();
                        else e.Cancel = false;
                    }
                }
                else if (exporting) e.Cancel = true;
                else { closing = true; StopPreview(); }
            };
        }

        private void RenderView()
        {
            changing = true;
            string[] fields = { "Output", "Separator", "Extra", "Extensions", "Query" };
            string[] toggles = { "L1", "L2", "LAll", "Prefix", "Suffix", "Skip", "Number", "ShowAll", "ShowIssue" };
            bool restore = layout != null;
            string[] saved = restore ? fields.Select(f => Box(f).Text).ToArray() : null;
            string[] checks = restore ? toggles.Where(Checked).ToArray() : null;

            // Only load our own embedded, static markup. User file names are bound as plain text.
            using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("View.xaml")))
            {
                string xaml = Regex.Replace(reader.ReadToEnd(), @"\[\[([^|\]]+)\|([^\]]+)\]\]",
                    m => T(m.Groups[1].Value, m.Groups[2].Value));
                layout = (Grid)XamlReader.Parse(xaml);
                Content = layout;
            }
            if (restore)
            {
                for (int i = 0; i < fields.Length; i++) Box(fields[i]).Text = saved[i];
                foreach (string id in checks) Radio(id).IsChecked = true;
            }

            ButtonOf("Source").Click += (s,e) => Browse(true);
            ButtonOf("Browse").Click += (s,e) => Browse(false);
            ButtonOf("DefaultPath").Click += (s,e) => { if (source != null) Box("Output").Text = Paths.Suggest(source); };
            ButtonOf("Help").Click += (s,e) => Help();
            ButtonOf("Language").Click += (s,e) => {
                if (Locked) return;
                StopPreview();
                Text.Chinese = !Text.Chinese;
                RenderView();
                if (finished && plan != null) Display(plan); else { inventory = null; Preview(); }
            };
            ButtonOf("Refresh").Click += (s,e) => Rescan();
            ButtonOf("Export").Click += (s,e) => Export();
            ButtonOf("Go").Click += (s,e) => ActionButton();
            ButtonOf("Cancel").Click += (s,e) => Cancel();
            ButtonOf("ClearSearch").Click += (s,e) => { Box("Query").Clear(); Box("Query").Focus(); };
            foreach (string id in fields.Where(x => x != "Query"))
                Box(id).TextChanged += (s,e) => Change();
            foreach (string id in toggles.Where(x => !x.StartsWith("Show", StringComparison.Ordinal)))
                Radio(id).Checked += (s,e) => Change();

            Box("Query").TextChanged += (s,e) => { if (!changing) Filter(); };
            Radio("ShowAll").Checked += (s,e) => { if (!changing) Filter(); };
            Radio("ShowIssue").Checked += (s,e) => { if (!changing) Filter(); };
            Table.SelectionChanged += (s,e) => Detail();
            changing = false;
            UpdateControls();
        }

        internal static string DroppedFolder(IDataObject data)
        {
            try
            {
                if (!data.GetDataPresent(DataFormats.FileDrop)) return null;
                string[] items = data.GetData(DataFormats.FileDrop) as string[];
                // Paths from the shell are untrusted. Parse first. Folder and drive
                // checks run in Planner.Scan off the UI thread, never on drag-over.
                return items != null && items.Length == 1 ? Paths.Clean(items[0]) : null;
            }
            catch (Exception) { return null; }
        }

        private void OnDrag(object sender, DragEventArgs e)
        {
            bool valid;
            try { valid = !Locked && e.Data.GetDataPresent(DataFormats.FileDrop); }
            catch (Exception) { valid = false; }
            e.Effects = valid ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
            ShowPart("DragCue", valid);
        }

        private void Shortcuts(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && active != null) { Cancel(); e.Handled = true; return; }
            if (Locked) return;
            if (e.Key == Key.F5) { Rescan(); e.Handled = true; }
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            switch (e.Key)
            {
                case Key.O: Browse(true); break;
                case Key.S: if (ButtonOf("Export").IsEnabled) Export(); break;
                case Key.F: Box("Query").Focus(); Box("Query").SelectAll(); break;
                default: return;
            }
            e.Handled = true;
        }

        private void Browse(bool isSource)
        {
            try
            {
                string selected = FolderPicker.Select(this, isSource ?
                    T("选择源文件夹", "Choose a source folder") : T("选择输出文件夹", "Choose an output folder"));
                if (selected == null) return;
                if (isSource) UseSource(selected); else Box("Output").Text = selected;
            }
            catch (Exception e) { Alert(e.Message); }
        }

        internal void UseSource(string selected)
        {
            if (Locked) return;
            string normal;
            try { normal = Paths.Clean(selected); }
            catch (Exception e) { Alert(e.Message); return; }
            StopPreview();
            changing = true;
            source = normal;
            Box("Output").Text = Paths.Suggest(source);
            Box("Query").Clear();
            Radio("ShowAll").IsChecked = true;
            changing = false;
            Rescan();
        }

        private void Change()
        {
            if (changing || Locked) return;
            StopPreview();
            plan = null;
            finished = false;
            Table.ItemsSource = null;
            viewError = "";
            debounce.Start();
            UpdateControls();
            Block("Empty").Text = T("正在刷新预览…", "Updating preview…");
            Status(T("正在刷新预览…", "Updating preview…"), "", Muted);
        }

        private void StopPreview()
        {
            debounce.Stop();
            if (!Locked && active != null) { active.Cancel(); active = null; }
        }

        private void Cancel()
        {
            if (active == null) return;
            active.Cancel();
            ButtonOf("Cancel").IsEnabled = false;
            Status(T("正在停止…", "Stopping…"), T("已完成的副本会保留。", "Completed copies are kept."), Muted);
        }

        private void Rescan()
        {
            if (source == null || Locked) return;
            StopPreview();
            inventory = null;
            Preview();
        }

        private Rule ReadRule()
        {
            return new Rule(Checked("L1") ? 1 : Checked("L2") ? 2 : 0,
                Box("Separator").Text, Box("Extra").Text, Checked("Suffix"), Checked("Number"), Box("Extensions").Text);
        }

        private Plan Example(Rule rule)
        {
            var demo = new Inventory(T("现场照片", "Site photos"), new List<Entry>());
            string[] items = Text.Chinese ?
                new[] { @"东区\1号泵站\IMG_001.jpg", @"东区\1号泵站\IMG_002.jpg", @"东区\2号泵站\IMG_001.jpg", @"东区\2号泵站\记录.pdf", @"西区\1号泵站\IMG_001.jpg", @"西区\3号泵站\IMG_001.jpg", @"西区\3号泵站\数据.xlsx" } :
                new[] { @"East\Site 1\IMG_001.jpg", @"East\Site 1\IMG_002.jpg", @"East\Site 2\IMG_001.jpg", @"East\Site 2\Notes.pdf", @"West\Site 1\IMG_001.jpg", @"West\Site 3\IMG_001.jpg", @"West\Site 3\Data.xlsx" };
            foreach (string item in items) demo.Entries.Add(new Entry(item, 0, 0));
            return Planner.Build(demo, "", rule, new string[0], CancellationToken.None);
        }

        private async void Preview()
        {
            if (Locked || closing) return;
            StopPreview();
            finished = false;
            viewError = "";
            plan = null;
            var request = new CancellationTokenSource();
            active = request;
            Table.ItemsSource = null;
            Block("Empty").Text = T("正在读取目录…", "Reading folders…");
            UpdateControls();
            Status(T("正在扫描文件夹…", "Scanning folders…"), "", Muted);
            try
            {
                Rule rule = ReadRule();
                if (source == null) { plan = Example(rule); return; }
                string root = source;
                string output = String.IsNullOrWhiteSpace(Box("Output").Text) ? Paths.Suggest(root) : Box("Output").Text;
                var cached = inventory;
                var progress = new Progress<int>(count => {
                    if (active == request && !request.IsCancellationRequested)
                        Status(T("已扫描 ", "Scanned ") + count.ToString("N0") + T(" 项", " items"), root, Muted);
                });
                var next = await Task.Run(() => {
                    if (cached == null)
                        cached = Planner.Scan(root, request.Token, ((IProgress<int>)progress).Report);
                    return Planner.Preview(cached, output, rule, request.Token);
                });
                request.Token.ThrowIfCancellationRequested();
                if (active == request) { inventory = cached; plan = next; }
            }
            catch (OperationCanceledException)
            {
                if (active == request) viewError = T("扫描已取消，点击「重新扫描」继续。", "Scan cancelled. Select Rescan to try again.");
            }
            catch (Exception e) { if (active == request) viewError = e.Message; }
            finally
            {
                if (active == request)
                {
                    active = null;
                    Display(plan);
                }
                request.Dispose();
            }
        }
    }
}
