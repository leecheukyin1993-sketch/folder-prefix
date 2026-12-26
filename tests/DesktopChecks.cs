using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FolderPrefix
{
    // Runs against the same controls and XAML as the release executable.
    internal static class DesktopChecks
    {
        private static MainWindow window;
        private static string output;
        private static int assertions;

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                output = args[0];
                Text.Chinese = true;
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                window = new MainWindow { Left = -4000, Top = 20, ShowInTaskbar = false, ShowActivated = false,
                    WindowStartupLocation = WindowStartupLocation.Manual };
                window.Loaded += async (s,e) => {
                    try
                    {
                        await Run();
                        Console.WriteLine("PASS desktop: {0} checks", assertions);
                        window.Close();
                        app.Shutdown(0);
                    }
                    catch (Exception error)
                    {
                        Console.Error.WriteLine(error);
                        app.Shutdown(1);
                    }
                };
                window.Show();
                return app.Run();
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }

        private static async Task Run()
        {
            await Task.Delay(180);
            window.Width = 1150;
            window.Height = 838;
            Check(window.Current.Rows.Count == 7 && window.Current.Problems == 2, "demo");
            Check(!Find<Button>("Go").IsEnabled && !Find<Button>("Export").IsEnabled, "demo locked");
            await Snapshot("zh");
            Find<RadioButton>("L2").IsChecked = true;
            await Idle();
            Check(window.Current.Pending == 7, "two levels");
            Click("Language");
            Check(!Text.Chinese && Find<RadioButton>("L2").IsChecked == true, "switch language");
            Check(window.Current.Rows[0].Target == "East_Site 1_IMG_001.jpg", "English example");
            await Snapshot("en");
            window.Width = 890; window.Height = 570;
            await Snapshot("small");
            window.Width = 1150; window.Height = 838;
            Click("Language");
            Find<RadioButton>("L1").IsChecked = true;
            string dir = Path.Combine(output, "gui-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string root = Path.Combine(dir, "现场照片");
            foreach (string relative in new[] { @"东区\1号泵站\IMG_001.jpg", @"东区\2号泵站\IMG_002.jpg", @"西区\1号泵站\IMG_001.jpg", @"西区\1号泵站\说明.pdf" })
            {
                string path = Path.Combine(root, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, relative);
            }
            var data = new DataObject(DataFormats.FileDrop, new[] { root });
            Check(MainWindow.DroppedFolder(data) == root, "single folder drop");
            Check(MainWindow.DroppedFolder(new DataObject(DataFormats.FileDrop, new[] { root, dir })) == null, "multiple rejected");
            Check(MainWindow.DroppedFolder(new DataObject(DataFormats.FileDrop, new[] { @"\\invalid.example\not-local" })) == null, "UNC rejected");
            Check(MainWindow.DroppedFolder(new DataObject(DataFormats.Text, "file")) == null, "not a file drop");
            window.UseSource(MainWindow.DroppedFolder(data));
            await Idle();
            Check(window.Current.Pending == 2 && window.Current.Problems == 2, "real preview");
            Check(!Directory.Exists(window.Current.Destination), "no writes during preview");
            Find<RadioButton>("ShowIssue").IsChecked = true;
            Check(Find<DataGrid>("Rows").Items.Count == 2, "attention filter");
            Find<RadioButton>("ShowAll").IsChecked = true;
            Find<TextBox>("Output").Text = Path.Combine(root,"nested");
            await Idle();
            Check(window.Current == null && !Find<Button>("Go").IsEnabled, "invalid output blocked");
            Click("DefaultPath");
            Find<TextBox>("Extensions").Text = ".jpg";
            Find<RadioButton>("Number").IsChecked = true;
            await Idle();
            Check(window.Current.Pending == 3 && window.Current.Filtered == 1, "extension filter");
            Find<TextBox>("Query").Text = "IMG_002";
            Check(Find<DataGrid>("Rows").Items.Count == 1 && window.Current.Pending == 3, "search view");
            Click("ClearSearch");
            Check(Find<DataGrid>("Rows").Items.Count == 3, "reset search");
            Find<TextBox>("Separator").Text = ":";
            Check(!Find<Button>("Go").IsEnabled, "changes disarm old plan");
            await Idle();
            Check(window.Current == null, "invalid separator");
            Find<TextBox>("Separator").Text = "_";
            await Idle();
            Check(window.Current != null && Find<Button>("Go").IsEnabled, "valid separator");
            await window.CopyAsync();
            Check(window.Current.Copied == 3 && Directory.GetFiles(window.Current.Destination).Length == 3, "copy count");
            foreach (var r in window.Current.Rows)
                Check(File.ReadAllText(Path.Combine(window.Current.Destination,r.Target)) == r.Relative, "copy content");
            Check(Find<Button>("Export").IsEnabled, "export available");
            Click("Refresh");
            await Idle();
            Check(window.Current.Rows.All(x=>x.State==Kind.Numbered), "rescan sees existing targets");
            Find<RadioButton>("Skip").IsChecked = true;
            await Idle();
            Check(!Find<Button>("Go").IsEnabled && window.Current.Pending == 0, "no copyable rows");
        }

        private static async Task Idle()
        {
            var watch = Stopwatch.StartNew();
            do
            {
                if (watch.Elapsed.TotalSeconds > 15) throw new TimeoutException("UI did not settle.");
                await Task.Delay(50);
            } while (window.Working);
        }

        private static T Find<T>(string name) where T : FrameworkElement { return window.Find<T>(name); }
        private static void Click(string name)
        {
            var button = Find<Button>(name);
            Check(button.IsEnabled, name + " enabled");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        private static void Check(bool test, string message)
        {
            if (!test) throw new Exception(message);
            assertions++;
        }

        private static async Task Snapshot(string name)
        {
            await Task.Delay(180);
            window.UpdateLayout();
            FrameworkElement view = (FrameworkElement)window.Content;
            Check(view.ActualWidth > 750 && Find<DataGrid>("Rows").ActualHeight > 110, "layout " + name);
            var image = new RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,PixelFormats.Pbgra32);
            image.Render(view);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var stream = File.Create(Path.Combine(output, "demo-" + name + ".png"))) encoder.Save(stream);
        }
    }
}
