# Testing Folder Prefix

## Reproduce

From a short, local NTFS checkout on Windows, run these commands in Windows PowerShell 5.1.

```powershell
.\build.ps1 -Test
.\build.ps1 -Stress -DesktopTest
```

The second command includes the first suite, a 12,350-file stress workload and WPF control tests. The desktop tests need an interactive Windows desktop. Build and test artifacts stay under `bin` unless you select an absolute `-OutDir`. Use a fresh output root for release checks. The stress run creates more than 24,000 small files, including independent copies. Test fixtures include long and read-only files and NTFS junctions pointing at other fixtures in the same test tree. No personal folders are required.

| Check | Scope |
| --- | --- |
| `CoreChecks.cs` | Naming, path isolation, filters, reserved names, dotted parents, exact bytes, zero-length files, NTFS streams, missing, locked or changed sources, cancellation during copy and comparison, a late conflict, CSV quoting and JSON names |
| `cli.ps1` | Launches the compiled console program and checks output, manifests, error codes, original content and no-write previews |
| `junctions.ps1` | Skips nested junctions, rejects root and output aliases on NTFS |
| `DesktopChecks.cs` | Creates the actual WPF view off-screen, switches languages, renders screenshots, validates the drop payload, filters, changes rules, copies and rescans. It calls the copy action after the point where a user would confirm. |
| `package.ps1` | Verifies every source and portable ZIP entry against the corresponding file by SHA-256 |

## Reference run

Local Windows 11 25H2, x64, NTFS, .NET Framework 4.8.1. The [workload described in the PowerToys discussion](https://github.com/microsoft/PowerToys/issues/8484#issuecomment-1003847257) inspired a synthetic set of 95 themes with the same 130 icon names in every directory. The fixture generates distinct small SVG contents. It checks all source and destination files against the generator, all JSON mappings and the CSV row count.

One development run took 19 ms to scan, 12 ms to plan and 15.29 s to copy and byte-check 12,350 files. This is an observation on small local samples, not a speed guarantee for real photos, removable disks or other systems. The test prints its own timing. A separate in-memory test allocates 12,350 different names for one large collision group.

## Desktop smoke checklist

1. Extract the portable ZIP in a fresh user-writable directory. Launch FolderPrefix.exe. The sample screen must not allow copying. Switch languages.
2. Drop or choose `sample`. First run shows 3 ready and 2 conflicts. Last two shows 5 ready. Type `txt` into the extension filter to leave 4. Clear the filter.
3. Put a search term in the preview. The total copy count must stay at 5. Cancel the confirmation. There should be no output. Confirm a second time, then inspect the five copies.
4. Export CSV and JSON outside the two folders. Try reusing the same filename. The existing report must survive.
5. Rescan without changing the rule. No existing name may be overwritten. Try auto-numbering and check the visible candidate names.
6. On a larger disposable set, cancel while copying. Completed files remain valid, no unfinished file is committed. Repeat using the window close button. Leave the stop dialog open until copying finishes, then choose Yes. The app should exit normally.

The local native-process test also exercised folder pickers, cancellation of the save dialog, both confirmation choices and both shutdown timings. The repository's WPF tests do not drive the physical mouse, Windows Explorer or a screen reader. Physical drag-and-drop, other Windows versions, different DPI monitors and non-NTFS media require separate manual checks.
