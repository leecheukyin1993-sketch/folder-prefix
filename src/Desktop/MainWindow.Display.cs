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
    internal sealed partial class MainWindow
    {
        private void UpdateControls()
        {
            bool sample = source == null;
            if (!sample)
            {
                Block("SourceName").Text = Path.GetFileName(source);
                Block("SourcePath").Text = source;
                ButtonOf("Source").ToolTip = source + "\n" + T("点击更换文件夹", "Click to choose another folder");
            }
            Find<StackPanel>("Settings").IsEnabled = !Locked;
            ButtonOf("Language").IsEnabled = !Locked;
            ButtonOf("Browse").IsEnabled = ButtonOf("DefaultPath").IsEnabled = Box("Output").IsEnabled = !sample;
            Box("Output").ToolTip = Box("Output").Text;
            ShowPart("SampleTag", sample);
            ShowPart("OutputGhost", Box("Output").Text.Length == 0);
            ShowPart("ExtGhost", Box("Extensions").Text.Length == 0);
            ButtonOf("Refresh").IsEnabled = !sample && !Locked;
            ButtonOf("Export").IsEnabled = !sample && !Working && plan != null && plan.Rows.Count > 0;
            ButtonOf("Go").IsEnabled = !sample && !Working && plan != null && (finished ? Directory.Exists(plan.Destination) : plan.Pending > 0);
            ButtonOf("Go").Content = finished ? T("打开输出目录", "Open output") : T("开始复制", "Copy files");
            Block("Heading").Text = finished ? T("复制结果", "Results") : T("文件预览", "Preview");
            ShowPart("Cancel", active != null);
            ButtonOf("Cancel").IsEnabled = active != null && !active.IsCancellationRequested;
            ShowPart("Bar", Locked || (active != null && inventory == null && source != null));
            Find<ProgressBar>("Bar").IsIndeterminate = !copying;
            if (plan == null)
            {
                Radio("ShowAll").Content = T("全部", "All");
                Radio("ShowIssue").Content = T("需注意", "Attention");
                Block("DetailTitle").Text = "";
                Block("DetailText").Text = "";
            }
            ShowPart("QueryGhost", Box("Query").Text.Length == 0);
            ShowPart("ClearSearch", Box("Query").Text.Length != 0);
        }

        private void Status(string title, string text, Brush color)
        {
            var line = Block("Summary");
            line.Text = title;
            line.ToolTip = title;
            line.Foreground = color;
            Block("Message").Text = text;
            Block("Message").ToolTip = text;
        }

        private void Display(Plan result)
        {
            plan = result;
            UpdateControls();
            if (result == null)
            {
                Table.ItemsSource = null;
                Block("Empty").Text = viewError;
                Status(T("无法生成预览", "Preview unavailable"), viewError, Warning);
                return;
            }
            int attention = result.Problems;
            Radio("ShowAll").Content = T("全部 ", "All ") + result.Rows.Count.ToString("N0");
            Radio("ShowIssue").Content = T("需注意 ", "Attention ") + attention.ToString("N0");
            Table.ItemsSource = result.Rows;
            if (attention == 0 && Checked("ShowIssue")) Radio("ShowAll").IsChecked = true;
            Filter();
            if (source == null)
            {
                Status(T("选择源文件夹开始整理", "Choose a folder to get started"),
                    T("当前是可交互示例。只复制文件，原件不变，已有文件不会被覆盖。", "Interactive demo. Originals stay in place. Existing files are never overwritten."), Green);
                return;
            }
            string skipped = attention > 0 ? T("　需注意 ", "   Attention: ") + attention.ToString("N0") : "";
            string filtered = result.Filtered > 0 ? T("　已筛除 ", "   Filtered: ") + result.Filtered.ToString("N0") : "";
            if (finished)
            {
                int failed = result.Rows.Count(x => x.State == Kind.Failed);
                int stopped = result.Rows.Count(x => x.State == Kind.Cancelled);
                string info = T("已复制并校验 ", "Copied and verified: ") + result.Copied.ToString("N0");
                if (failed > 0) info += T("　失败 ", "   Failed: ") + failed.ToString("N0");
                if (stopped > 0) info += T("　已取消 ", "   Cancelled: ") + stopped.ToString("N0");
                int rest = attention - failed - stopped;
                if (rest > 0) info += T("　跳过 ", "   Skipped: ") + rest.ToString("N0");
                Status(info + filtered, result.Destination, attention > 0 ? Warning : Green);
            }
            else
            {
                string text = T("待复制 ", "Ready: ") + result.Pending.ToString("N0") + "  ·  " + Text.Size(result.Bytes) + skipped + filtered;
                string note = result.Pending > 0 ?
                    T("只复制待复制的文件并逐字节校验。搜索仅筛选列表，不改变复制范围。", "Copies are byte-checked. Search affects the view only, not the copy list.") :
                    T("没有可复制的文件，请检查筛选条件和重名处理方式。", "Nothing to copy. Check the filter and conflict rule.");
                Status(text, note, result.Pending > 0 ? Green : Warning);
            }
        }

        private void Filter()
        {
            string query = Box("Query").Text.Trim();
            ShowPart("QueryGhost", Box("Query").Text.Length == 0);
            ShowPart("ClearSearch", Box("Query").Text.Length != 0);
            if (plan == null || Table.ItemsSource == null) return;
            bool issues = Checked("ShowIssue");
            var view = CollectionViewSource.GetDefaultView(Table.ItemsSource);
            view.Filter = obj => {
                var row = (Row)obj;
                return (!issues || row.Attention) && (query.Length == 0 ||
                    row.Relative.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    row.Target.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
            };
            string message = plan.Rows.Count == 0 ?
                T("没有匹配的文件，请检查文件夹或扩展名。", "No matching files. Check the folder or extensions.") :
                T("当前筛选没有结果。", "No matches for this view.");
            Block("Empty").Text = view.IsEmpty ? message : "";
            Table.SelectedIndex = -1;
            Detail();
        }

        private void Detail()
        {
            var row = Table.SelectedItem as Row;
            string title = "", note = "";
            if (row != null)
            {
                title = row.Relative + (row.Target.Length == 0 ? "" : "   →   " + row.Target);
                note = row.Note.Length == 0 ? row.Label + "   ·   " + (source == null ? T("示例", "Demo") : Text.Size(row.File.Size)) : row.Note;
            }
            else if (plan != null)
            {
                if (Box("Query").Text.Length != 0 || Checked("ShowIssue"))
                {
                    title = T("当前显示 ", "Showing ") + Table.Items.Count.ToString("N0") + " / " + plan.Rows.Count.ToString("N0");
                    note = T("搜索和「需注意」只改变显示范围。点击任意一行查看详情。", "View filters do not limit the copy. Select a row for details.");
                }
                else if (plan.Rows.Any(x => x.State == Kind.Conflict))
                {
                    title = T("重名文件将整组跳过", "Name conflicts skip the whole group");
                    note = T("可取上两级目录名，或开启自动编号。已有文件始终保留。", "Try Last two or Auto-number. Existing files are kept.");
                }
                else if (plan.Problems != 0)
                {
                    title = T("部分项目需要注意", "Some items need attention");
                    note = T("选择「需注意」，再点击相应行查看原因。", "Choose Attention, then select a row to see why.");
                }
                else
                {
                    title = finished ? T("复制结果可导出", "Results ready for export") :
                        T("保留原文件名和扩展名", "Original name and extension kept");
                    note = finished ? T("更改规则前可导出清单。按 F5 重新读取源文件夹。", "Export your list before changing rules. F5 rescans the source.") :
                        T("源目录内的直属文件使用源目录名。隐藏项、链接和离线文件会跳过。", "Top-level files use the source name. Hidden items, links and offline files are skipped.");
                }
            }
            Block("DetailTitle").Text = title;
            Block("DetailTitle").ToolTip = title;
            Block("DetailText").Text = note;
            Block("DetailText").ToolTip = note;
        }

        private async void ActionButton()
        {
            if (Working || plan == null || source == null) return;
            if (finished)
            {
                try
                {
                    Paths.SameLocation(plan.Destination, Paths.Folder(plan.Destination, true));
                    string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                    Process.Start(new ProcessStartInfo(explorer, "\"" + plan.Destination + "\"") { UseShellExecute = false });
                }
                catch (Exception e) { Alert(e.Message); }
                return;
            }
            if (plan.Pending == 0) return;
            string summary = String.Format(CultureInfo.CurrentCulture,
                T("将复制 {0:N0} 个文件（{1}），跳过 {2:N0} 项，筛除 {3:N0} 个。\n\n输出到\n{4}\n\n搜索不限制复制范围。保留原件，不覆盖已有文件。\n确定继续？",
                  "Copy {0:N0} files ({1}), skip {2:N0} items and exclude {3:N0} by extension.\n\nDestination\n{4}\n\nSearch does not restrict the copy. Originals and existing files stay intact.\nContinue?"),
                plan.Pending, Text.Size(plan.Bytes), plan.Problems, plan.Filtered, plan.Destination);
            if (Confirm(summary)) await CopyAsync();
        }

        internal async Task CopyAsync()
        {
            if (Working || finished || plan == null || source == null || plan.Pending == 0) return;
            var request = new CancellationTokenSource();
            var captured = plan;
            copying = true;
            active = request;
            UpdateControls();
            Find<ProgressBar>("Bar").Value = 0;
            Status(T("正在复制并校验…", "Copying and verifying…"), captured.Destination, Green);
            var progress = new Progress<ProgressInfo>(value => {
                if (active != request || request.IsCancellationRequested) return;
                Find<ProgressBar>("Bar").Value = value.Fraction;
                Status(T("复制并校验  ", "Copying and verifying  ") + value.Current.ToString("N0") + " / " + value.Total.ToString("N0"),
                    value.Name, Green);
            });
            try
            {
                var result = await Task.Run(() => Transfer.Run(captured, request.Token, ((IProgress<ProgressInfo>)progress).Report));
                inventory = null;
                finished = true;
                plan = result;
            }
            catch (Exception e)
            {
                plan = null;
                inventory = null;
                viewError = T("未完成，请检查输出目录后重新扫描。", "Not completed. Check output and rescan. ") + e.Message;
            }
            finally
            {
                copying = false;
                active = null;
                request.Dispose();
                Display(plan);
                if (closing) Close();
            }
        }

        private async void Export()
        {
            if (Working || plan == null || source == null) return;
            // Prefer a sibling of the output so the report is easy to find and
            // won't become a file to include in the next source scan.
            string location = Path.GetDirectoryName(plan.Destination);
            if (!Directory.Exists(location)) location = Path.GetDirectoryName(plan.Root);
            var dialog = new SaveFileDialog {
                InitialDirectory = location.Length > 3 ? location : "",
                RestoreDirectory = true,
                Title = T("导出完整清单（请选择源和输出目录之外的位置）", "Export full list outside source and output"),
                Filter = "CSV (*.csv)|*.csv|JSON (*.json)|*.json",
                DefaultExt = ".csv",
                OverwritePrompt = false,
                FileName = "FolderPrefix-" + (finished ? "result-" : "plan-") + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)
            };
            if (dialog.ShowDialog(this) != true) return;
            var captured = plan;
            string path = dialog.FileName;
            exporting = true;
            UpdateControls();
            try
            {
                await Task.Run(() => Report.Write(captured, path));
                Status(T("已导出完整清单", "Full list exported"), path, Green);
            }
            catch (Exception e) { Alert(e.Message); }
            finally { exporting = false; UpdateControls(); }
        }

        private void Alert(string text)
        {
            MessageBox.Show(this, text, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private bool Confirm(string text)
        {
            return MessageBox.Show(this, text, Title, MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        private void Help()
        {
            string zh = "1. 选择或拖入一个本地文件夹。默认在旁边新建独立输出目录。源与输出不能相同或互相包含。\n\n" +
                "2. 上一级只取直接父目录，上两级按外到内排列，全部从源目录下的第一层开始。直属文件使用源目录名。后缀模式把目录名放在扩展名之前。\n\n" +
                "3. 扩展名留空表示全部，或填写 jpg, png 等。相同名称默认整组跳过，自动编号从 (2) 开始。搜索只影响显示。\n\n" +
                "4. 复制时逐字节校验主要内容。取消只停止后续操作，已完成的副本保留。导出完整清单请另选目录，JSON 保留原始名称。\n\n" +
                "跳过链接、隐藏项、以点开头的项目、加密及离线文件。请选择可信的普通本地目录。\n\n" +
                "Ctrl+O 选择源目录    Ctrl+F 搜索    Ctrl+S 导出\nF5 重新扫描    Esc 取消";
            string en = "1. Choose or drop a local folder. The default output is a new sibling. Source and output must be separate.\n\n" +
                "2. Parent uses the nearest folder. Last two goes outer to inner. All uses the path below the source. Top-level files use the source name. Suffix goes before the extension.\n\n" +
                "3. Leave extensions blank for all types or enter jpg, png. Conflicts skip the whole group by default. Auto-number starts at (2). Search affects the view only.\n\n" +
                "4. The main file stream is byte-checked. Cancel keeps finished copies. Save the full list elsewhere. Use JSON for exact names.\n\n" +
                "Use trusted local folders. Links, hidden and dot items, encrypted and offline files are skipped.\n\n" +
                "Ctrl+O Source    Ctrl+F Find    Ctrl+S Export\nF5 Rescan    Esc Cancel";
            MessageBox.Show(this, T(zh, en), "Folder Prefix  " + Text.Version, MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
