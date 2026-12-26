# Folder Prefix 1.0.0

Copy nested files into a flat directory, keeping the folder names you choose. The originals remain where they are.

**For Windows users:** download **FolderPrefix-v1.0.0-windows.zip**, extract it and open **FolderPrefix.exe**. Try the included sample folder. Choosing **Last two** resolves both same-name items in the initial example. The separate **fp.exe** is for command-line use.

- English and Simplified Chinese desktop interface.
- Preview every proposed name. Add a prefix or suffix, filter extensions and skip or number conflicts.
- Byte-check the main file contents before committing each copy. Save results to CSV or JSON.

Windows 10/11 with .NET Framework 4.8 or later. Unsigned binaries. SHA-256 checksums are provided. This release targets ordinary local folders, with conservative path limits. Reparse points, hidden items and offline files are skipped. Cancelling leaves completed files in place.

## 简体中文

下载 **FolderPrefix-v1.0.0-windows.zip** 并解压，双击 **FolderPrefix.exe**。拖入附带的 sample 文件夹，切换到「上两级」，5 个样本文件即可全部复制。原件不动，已有文件不覆盖。可导出 CSV 或 JSON 清单。命令行工具为 **fp.exe**。

适用于 Windows 10/11 和 .NET Framework 4.8 及以上版本。未经代码签名，附 SHA-256 校验值。仅用于普通本地目录，存在路径长度限制。取消后保留已完成的副本。
