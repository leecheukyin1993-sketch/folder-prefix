# Contributing

Start with a small folder tree using invented names. For a bug, show the chosen rules, the actual preview and the expected output. Do not post confidential paths or files.

## Build locally

Use Windows PowerShell 5.1 and .NET Framework 4.8 or later. Build from a short local path such as `C:\dev\FolderPrefix` on NTFS. Run `.\build.ps1 -Test`. Add `-DesktopTest` for changes to the desktop view. See the [test guide](docs/TESTING.md).

## Design boundaries

- `src/Core` owns naming, planning, transfer and manifests. Both entry points use the same logic.
- Keep preview free of filesystem writes unless a user explicitly requests a report.
- Never edit, move or delete source files. Never overwrite or silently renumber an already previewed destination.
- Add a failing test for the exact regression. Keep English and Simplified Chinese text aligned.
- Target the Windows .NET Framework C# 5 compiler. Keep the build offline and avoid third-party dependencies.
- Do not commit generated binaries, real manifests, paths from your machine or personal screenshots. The documentation screenshots use embedded demonstration records only.

If a proposed feature changes copy-only behavior, please discuss the workflow first.
