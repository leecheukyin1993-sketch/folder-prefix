using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace FolderPrefix
{
    // Shell's native folder picker, so a path may be typed or pasted in the address bar.
    internal static class FolderPicker
    {
        internal static string Select(Window owner, string title)
        {
            var dialog = (IOpenDialog)Activator.CreateInstance(Type.GetTypeFromCLSID(
                new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")));
            IShellItem item = null;
            try
            {
                uint options;
                dialog.GetOptions(out options);
                const uint folders = 0x20, filesystem = 0x40, noRecent = 0x02000000, noChdir = 8;
                dialog.SetOptions(options | folders | filesystem | noRecent | noChdir);
                dialog.SetTitle(title);
                int hr = dialog.Show(new WindowInteropHelper(owner).Handle);
                if (hr == unchecked((int)0x800704C7)) return null;
                Marshal.ThrowExceptionForHR(hr);
                dialog.GetResult(out item);
                string path;
                item.GetDisplayName(0x80058000, out path);
                return path;
            }
            finally
            {
                if (item != null) Marshal.FinalReleaseComObject(item);
                Marshal.FinalReleaseComObject(dialog);
            }
        }

        [ComImport, Guid("d57c7288-d4ad-4768-be02-9d969532d960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IOpenDialog
        {
            [PreserveSig] int Show(IntPtr owner);
            void SetFileTypes(uint count, IntPtr types);
            void SetFileTypeIndex(uint index);
            void GetFileTypeIndex(out uint index);
            void Advise(IntPtr events, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem folder);
            void SetFolder(IShellItem folder);
            void GetFolder(out IShellItem folder);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string value);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string value);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string value);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string value);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string value);
            void GetResult(out IShellItem item);
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr context, ref Guid handler, ref Guid iid, out IntPtr result);
            void GetParent(out IShellItem item);
            void GetDisplayName(uint type, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        }
    }
}
