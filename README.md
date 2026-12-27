<p align="center"><a href="README.zh-CN.md">简体中文</a> · Windows 10/11 · .NET Framework 4.8+ · <a href="LICENSE">MIT</a></p>

![Folder Prefix copies 001.jpg from the Beijing and Shanghai folders into one folder as Beijing_001.jpg and Shanghai_001.jpg.](https://raw.githubusercontent.com/leecheukyin1993-sketch/folder-prefix/main/docs/how-it-works-en.jpg)

<p align="center"><a href="https://github.com/leecheukyin1993-sketch/folder-prefix/releases/download/v1.0.0/FolderPrefix-v1.0.0-windows.zip"><img src="https://raw.githubusercontent.com/leecheukyin1993-sketch/folder-prefix/main/docs/download-en.png?v=2" width="304" alt="Download for Windows (portable ZIP)"></a></p>
<p align="center"><a href="https://github.com/leecheukyin1993-sketch/folder-prefix/releases/tag/v1.0.0">v1.0.0 release notes</a> · <a href="https://github.com/leecheukyin1993-sketch/folder-prefix/releases/download/v1.0.0/SHA256SUMS.txt">SHA-256</a> · <a href="https://github.com/leecheukyin1993-sketch/folder-prefix/actions/workflows/checks.yml"><img src="https://github.com/leecheukyin1993-sketch/folder-prefix/actions/workflows/checks.yml/badge.svg?branch=main" alt="Windows checks"></a></p>

**The city names come from the folders.** Drop the folder containing `Beijing` and `Shanghai` into the app. Choose **Parent** to preview `Beijing_001.jpg` and `Shanghai_001.jpg`. Confirm to copy both photos. The originals stay in place.

Existing files are never overwritten. Both the desktop app and CLI verify each copy byte for byte and can export a CSV or JSON list.

## Live demo · What if the parent folders have the same name?

Drop the included `sample` folder into the window. Both regions have a `Pump-01` folder. **Parent** gives the same name twice. Choose **Last two** to include the region.

| Source inside `sample` | Copy in the output folder |
| --- | --- |
| `East\Pump-01\Inspection.txt` | `East_Pump-01_Inspection.txt` |
| `West\Pump-01\Inspection.txt` | `West_Pump-01_Inspection.txt` |

![Sample run with 3 ready and 2 conflicts, then 5 files copied using Last two](https://raw.githubusercontent.com/leecheukyin1993-sketch/folder-prefix/main/docs/folder-prefix-demo.gif)

[Static preview](docs/demo-en.png) · The demo skips the confirmation dialog. Check the destination before confirming.

## Try it in a minute


1. Download [FolderPrefix-v1.0.0-windows.zip](https://github.com/leecheukyin1993-sketch/folder-prefix/releases/download/v1.0.0/FolderPrefix-v1.0.0-windows.zip) and extract it into a writable local directory. The source ZIP contains no executables.
2. Open **FolderPrefix.exe**. The first screen shows seven example entries. Drop the included **sample** folder onto the window to try it with five real files.
3. On the first run, **Parent** gives 3 ready files and 2 conflicts. Switch to **Last two**. Now all 5 should be ready.
4. Check the output path, then click **Copy files** and confirm. The default destination is a sibling named `sample - Folder Prefix`.
5. Select **Export list** before changing the rules. Save the manifest outside both folders using a new name. Use JSON for exact paths.

The desktop executable also runs by itself. No installer, administrator rights, account or network service is required. The binaries are unsigned. Check the release source and compare `Get-FileHash .\FolderPrefix-v1.0.0-windows.zip` against the published SHA-256, or build from source.

## Naming rules

- **Parent** uses the immediate parent. **Last two** takes up to two subfolders in outer-to-inner order. **All** includes the full path below the chosen source. A direct child always uses the source folder name.
- The default prefix is `Folder_filename.ext`. **Suffix** gives `filename_Folder.ext`. Extra text goes before the folder names. The separator may be empty, a space, or up to 12 valid characters. Only the final extension is treated as an extension.
- **Extensions** selects what to copy, for example `jpg, png, pdf`. Matching ignores case. Leave blank for all files, including extensionless files. **Search and Attention only change the view.**
- **Skip group** leaves every member of an ambiguous name out. **Auto-number** assigns names in stable relative-path order, starting at ` (2)` before the extension. It reserves all natural names first. Existing files and directories are never replaced. Rerunning Auto-number can create more copies.
- Press **Ctrl+O** to choose the source, **Ctrl+F** to search, **Ctrl+S** to export, **F5** to rescan and **Esc** to cancel. Rules reuse the last scan. Rescan after changing source contents.

## Command line

`fp.exe` is an independent console program. In PowerShell, from the extracted folder, preview first. Only `--apply` requests file copies. An explicit `--report` writes a new manifest even during preview.

```powershell
.\fp.exe .\sample .\Collected --depth 2
.\fp.exe .\sample .\Collected --depth 2 --apply --report .\copied.json
.\fp.exe .\sample .\Other --ext txt --number --suffix --sep "-" --report .\plan.csv
```

| Option | Effect |
| --- | --- |
| `--depth 1\|2\|all` | Parent (default), last two, or all levels |
| `--sep TEXT`, `--extra TEXT` | Separator (default underscore) and fixed text (up to 80 characters) |
| `--suffix` | Folder names after the file stem |
| `--ext jpg,png` | Allow selected final extensions |
| `--number` | Number conflicts instead of skipping the group |
| `--report FILE` | New .csv or .json outside both folders, in an existing parent directory |
| `--apply` | Perform the copy for the current scan |
| `--quiet`, `--lang en`, `--lang zh` | Summary only, or select a language |
| `--help`, `--version` | Use either alone |

Exit codes: **0** complete, **1** operational error, **2** invalid input, **3** some entries skipped, conflicting or failed, **4** cancelled. A filter exclusion is not an error. A report failure after copying does not undo copies. Each CLI invocation rescans. A previous manifest is not an executable plan.

## Boundaries and data handling

- Use one **trusted local folder** on a fixed or removable Windows drive. Source and output must be separate, with neither inside the other. Use literal, ordinary directory paths. No drive roots, UNC, device paths, mapped network drives or reparse points. The tested filesystem is NTFS.
- Dot-prefixed, hidden, system, offline, encrypted and reparse entries, plus `Thumbs.db` and `desktop.ini`, are skipped. A skipped directory is one entry, not a count of all its descendants. Ordinary shortcut files are copied like other files. Empty directories are not recreated.
- Selected directory paths are limited to 239 UTF-16 units, nested source folders to 247, individual names to 255, and complete file paths to 259. Shorten the output path or reduce the number of levels if needed. Name comparison is ordinal and case-insensitive.
- Each file is locked for reading. Its size and modification time are checked against the scan. A temporary copy in the destination is compared byte-for-byte with the source's primary stream, then renamed without replacement. This is not a snapshot of the entire tree. Do not change the directory structure while a job is running.
- Cancellation keeps completed copies. A forced termination, disk error or power loss can leave a `.fp*.tmp` file. The free-space check uses primary stream sizes only. Copying uses the [Windows copy API](https://learn.microsoft.com/windows/win32/api/winbase/nf-winbase-copyfileexw). Metadata and named streams depend on filesystem support and are not independently verified at runtime.
- CSV is UTF-8 with BOM. Potential spreadsheet formula prefixes are guarded with a tab inside a quoted cell. JSON preserves names without that guard. Reports include each planned or skipped row, not files excluded by extension. Review file names and error text before sharing. See [security notes](SECURITY.md).

## Build and test

Use a Windows checkout with .NET Framework 4.8 or later and Windows PowerShell 5.1. No NuGet, Visual Studio or .NET SDK restore is needed.

```powershell
.\build.ps1
.\build.ps1 -Test
.\build.ps1 -Stress -DesktopTest
.\package.ps1
```

Builds go to `bin`. The last command creates archives and hashes in a fresh `dist`. See [tests and limits](docs/TESTING.md), [release instructions](docs/RELEASING.md), [changelog](CHANGELOG.md) and [contributing](CONTRIBUTING.md).

Inspired by real batch-renaming workflows in [PowerToys #8484](https://github.com/microsoft/PowerToys/issues/8484). Folder Prefix is an independent project.

## Share a workflow

[Report a problem or suggest a naming rule](https://github.com/leecheukyin1993-sketch/folder-prefix/issues/new/choose). A made-up source path and your preferred output name are enough. Please omit private filenames and unredacted reports.
