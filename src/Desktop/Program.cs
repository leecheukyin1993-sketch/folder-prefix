using System;
using System.IO;
using System.Reflection;
using System.Windows;

namespace FolderPrefix
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                var app = new Application();
                string folder = null;
                foreach (string arg in args)
                {
                    if (arg == "--en") Text.Chinese = false;
                    else if (arg == "--zh") Text.Chinese = true;
                    else if (folder == null) folder = arg;
                    else throw new ArgumentException(Text.T("请一次传入一个文件夹。", "Open one source folder at a time."));
                }
                var window = new MainWindow();
                if (folder != null)
                {
                    string path = Path.GetFullPath(folder);
                    window.Loaded += (s,e) => window.UseSource(path);
                }
                return app.Run(window);
            }
            catch (Exception e)
            {
                MessageBox.Show(e.GetBaseException().Message, "Folder Prefix", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }
}
