<p align="center"><a href="README.md">English</a> · Windows 10/11 · .NET Framework 4.8+ · <a href="LICENSE">MIT</a></p>

![Folder Prefix 把北京、上海两个文件夹里的 001.jpg 复制到一起，副本分别叫北京_001.jpg 和上海_001.jpg。](https://raw.githubusercontent.com/leecheukyin1993-sketch/folder-prefix/main/docs/how-it-works-zh.jpg)

<p align="center"><a href="https://github.com/leecheukyin1993-sketch/folder-prefix/releases/download/v1.0.0/FolderPrefix-v1.0.0-windows.zip"><img src="https://raw.githubusercontent.com/leecheukyin1993-sketch/folder-prefix/main/docs/download-zh.png?v=2" width="304" alt="下载 Windows 免安装版 ZIP"></a></p>
<p align="center"><a href="https://github.com/leecheukyin1993-sketch/folder-prefix/releases/tag/v1.0.0">v1.0.0 版本说明</a> · <a href="https://github.com/leecheukyin1993-sketch/folder-prefix/releases/download/v1.0.0/SHA256SUMS.txt">SHA-256</a> · <a href="https://github.com/leecheukyin1993-sketch/folder-prefix/actions/workflows/checks.yml"><img src="https://github.com/leecheukyin1993-sketch/folder-prefix/actions/workflows/checks.yml/badge.svg?branch=main" alt="Windows checks"></a></p>

**地名取自文件夹名。** 把包含「北京」和「上海」的总文件夹拖进窗口，选「上一级」。预览里，两张 `001.jpg` 分别变成 `北京_001.jpg` 和 `上海_001.jpg`。确认后才复制，原图留在原处。

已有文件不会被覆盖。桌面版和命令行均逐字节校验副本，支持导出 CSV 或 JSON 清单。

## 实际操作演示 · 上一级仍然重名怎么办？

把压缩包里的 `sample` 拖进窗口。东区和西区都有一个 `Pump-01`，只取「上一级」时会重名。选择「上两级」就能带上区域名。

| 原相对路径 | 汇总后的文件名 |
| --- | --- |
| `East\Pump-01\Inspection.txt` | `East_Pump-01_Inspection.txt` |
| `West\Pump-01\Inspection.txt` | `West_Pump-01_Inspection.txt` |

![样本实测，3 个可复制、2 个重名，改用上两级后 5 个均复制成功](https://raw.githubusercontent.com/leecheukyin1993-sketch/folder-prefix/main/docs/folder-prefix-demo-zh.gif)

[查看静态截图](docs/demo-zh.png) · 演示省略了确认弹窗，实际复制前请核对输出目录。

## 用附带样本试一次


1. 下载 [FolderPrefix-v1.0.0-windows.zip](https://github.com/leecheukyin1993-sketch/folder-prefix/releases/download/v1.0.0/FolderPrefix-v1.0.0-windows.zip)，完整解压到可写入的本地文件夹。源码压缩包不含程序。
2. 双击 **FolderPrefix.exe**。初始界面有 7 条演示数据，不会写入文件。把解压包内的 **sample** 文件夹拖到窗口中，换成实际的 5 个样本文件。
3. 第一次使用时，默认「上一级」显示 3 个可复制、2 个重名。选择「上两级」，现在 5 个都可以复制。
4. 核对名称和输出路径，点击「开始复制」并确认。默认在旁边新建 `sample - Folder Prefix`。
5. 完成后查看输出目录。需要留档时，在更改规则前点击「导出清单」，另选源目录和输出目录以外的位置。使用新文件名。保存精确文件名首选 JSON。

桌面程序可以单独运行。无需安装、管理员权限、登录或联网。当前版本未进行代码签名。请核对来源，将 PowerShell 命令 `Get-FileHash .\FolderPrefix-v1.0.0-windows.zip` 的结果与发布的 SHA-256 比较，也可以自行从源码构建。

## 规则与常见疑问

- **上一级**取直接父目录。**上两级**最多取两层，按由外向内排列。**全部**从选中的源文件夹下面第一层开始。直接放在源目录里的文件使用源目录名。
- 默认命名为 `目录名_原文件名.扩展名`。选「后缀」得到 `原文件名_目录名.扩展名`。附加文字位于目录名前，最多 80 个字符。分隔符支持空白、空格或最多 12 个合法字符。程序以最后一个点区分扩展名。
- **扩展名筛选决定复制范围**。例如填写 `jpg, png, pdf`，忽略大小写。留空包括无扩展名文件。右侧搜索和「需注意」只筛选界面显示。
- **跳过整组**会跳过所有争用同一名称的原件。**自动编号**先为自然名称留位置，再按源相对路径排序，从 ` (2)` 开始编号。文件和目录都不会被覆盖。重复使用自动编号可能生成更多副本。
- 快捷键包括 Ctrl+O 选源目录、Ctrl+F 查找、Ctrl+S 导出、F5 重扫、Esc 取消。修改规则沿用当前扫描结果。外部新增或改动源文件后，请按 F5。
- 如果取消，已经完成的副本会保留。对新目录执行复制，核对清单后再决定如何使用结果。没有自动删除或全局撤销功能。

## 命令行

可选的 `fp.exe` 能独立运行。下面的 PowerShell 命令在解压目录中执行。默认仅预览，带 `--apply` 才复制。显式指定 `--report` 时，即使仅预览也会写出新清单。

```powershell
.\fp.exe .\sample .\Collected --depth 2
.\fp.exe .\sample .\Collected --depth 2 --apply --report .\copied.json
.\fp.exe .\sample .\Other --ext txt --number --suffix --sep "-" --report .\plan.csv
```

| 参数 | 含义 |
| --- | --- |
| `--depth 1\|2\|all` | 一级、两级或全部，默认一级 |
| `--sep TEXT`、`--extra TEXT` | 分隔符及附加文字 |
| `--suffix` | 将目录名放在原文件名后、扩展名前 |
| `--ext jpg,png` | 只包含指定扩展名 |
| `--number` | 自动编号 |
| `--report FILE` | 在源与输出之外的已有目录中写出新的 CSV 或 JSON |
| `--apply` | 复制本次扫描中的待复制项 |
| `--quiet`、`--lang zh`、`--lang en` | 只显示汇总、指定中文或英文 |
| `--help`、`--version` | 单独调用，查看帮助或版本 |

退出码 **0** 完成，**1** 操作错误，**2** 参数错误，**3** 存在跳过、重名或失败项，**4** 已取消。被扩展名过滤不算失败。清单保存失败不会回滚已经完成的复制。每次调用命令行都会重新扫描。

## 数据与边界

- 每次选一个可信的本地普通文件夹。支持本地固定磁盘和可移动磁盘，本次在 NTFS 上验证。源和输出不能相同或互相包含。不支持盘符根目录、UNC、网络映射盘、设备路径和重解析点。
- 跳过隐藏项、系统项、点开头的项目、离线和加密文件、重解析点、`Thumbs.db`、`desktop.ini`。跳过一个目录记一项，不统计内部文件。普通快捷方式文件按文件复制。不会复制空目录结构。
- 选中的源和输出路径最多 239 个 UTF-16 代码单元，递归子目录最多 247 个，单个名字最多 255 个，文件完整路径最多 259 个。重名判断不区分大小写。
- 复制前核对文件大小及最后修改时间。复制时锁定原文件进行读取，在输出目录生成临时副本，逐字节比对主数据流后再提交。没有对整棵目录树拍快照，请勿在执行期间更换目录。磁盘空间预检按主数据流大小估算。
- 使用 [Windows 复制接口](https://learn.microsoft.com/windows/win32/api/winbase/nf-winbase-copyfileexw)。额外元数据和命名流能否保留取决于文件系统，运行时没有逐一校验。强制终止、磁盘错误或断电可能遗留 `.fp*.tmp` 文件。
- CSV 带 UTF-8 BOM。对于可能被电子表格当成公式的字段，会在引号内添加制表符。JSON 保留原始名称。清单含预览或结果中的项目，不含被扩展名筛除的文件。对外分享前检查文件名与错误详情。

## 编译与验证

Windows PowerShell 5.1、.NET Framework 4.8 及以上。无须安装 Visual Studio 或还原 NuGet 包。

```powershell
.\build.ps1
.\build.ps1 -Test
.\build.ps1 -Stress -DesktopTest
.\package.ps1
```

编译输出位于 `bin`。打包命令写入新的 `dist`，并逐个核对压缩包内的文件。[测试说明](docs/TESTING.md) · [发布步骤](docs/RELEASING.md) · [版本记录](CHANGELOG.md)。

需求参考 [PowerToys #8484](https://github.com/microsoft/PowerToys/issues/8484)。这是独立工具。

## 反馈使用场景

[提交问题或建议](https://github.com/leecheukyin1993-sketch/folder-prefix/issues/new/choose)。欢迎用虚构的文件夹名写出原路径和想要的文件名。请勿上传原始业务资料或未经脱敏的清单。
