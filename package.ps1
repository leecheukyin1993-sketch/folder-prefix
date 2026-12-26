# Assemble the portable bundle and a source-only ZIP without using files from the test trees.
[CmdletBinding()]
param(
    [string]$Bin,
    [string]$OutputRoot
)
$ErrorActionPreference = 'Stop'
if (!$Bin) { $Bin = Join-Path $PSScriptRoot 'bin' }
if (!$OutputRoot) { $OutputRoot = Join-Path $PSScriptRoot 'dist' }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$Bin = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Bin)
$OutputRoot = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputRoot)

$version = [Diagnostics.FileVersionInfo]::GetVersionInfo("$Bin\FolderPrefix.exe").FileVersion
$cliVersion = [Diagnostics.FileVersionInfo]::GetVersionInfo("$Bin\fp.exe").FileVersion
if (!$version -or $cliVersion -ne $version -or $version -notmatch '^\d+\.\d+\.\d+\.0$') {
    throw 'Build both executables from the same version first.'
}
$prefix = "FolderPrefix-v$($version -replace '\.0$','')"
$portable = "$prefix-windows"
$bundle = "$OutputRoot\$portable"
$binaryZip = "$OutputRoot\$portable.zip"
$sourceZip = "$OutputRoot\$prefix-source.zip"
$sums = "$OutputRoot\SHA256SUMS.txt"
foreach ($item in @($bundle,$binaryZip,$sourceZip,$sums)) {
    if (Test-Path -LiteralPath $item) { throw "Refusing to replace $item. Use a fresh -OutputRoot." }
}

# Explicit inclusion list: no repository metadata, environment files or local artifacts.
$sample = @(
    'sample/East/Pump-01/Inspection.txt','sample/East/Pump-02/Inspection.txt',
    'sample/East/Pump-02/Measurements.csv','sample/West/Pump-01/Inspection.txt','sample/Overview.txt'
)
$shared = @('LICENSE','START-HERE.txt') + $sample
$sources = $shared + @(
    'README.md','README.zh-CN.md','CHANGELOG.md','CONTRIBUTING.md','SECURITY.md',
    'build.ps1','package.ps1','tools/Icon.ps1','docs/demo-en.png','docs/demo-zh.png',
    'docs/TESTING.md','docs/RELEASING.md','docs/RELEASE-v1.0.0.md',
    '.editorconfig','.gitignore','.gitattributes','.github/workflows/checks.yml',
    '.github/ISSUE_TEMPLATE/bug.md','.github/ISSUE_TEMPLATE/idea.md',
    'src/Version.cs','src/app.manifest','src/Core/Model.cs','src/Core/Paths.cs','src/Core/Planner.cs',
    'src/Core/Report.cs','src/Core/Transfer.cs','src/Cli/Program.cs','src/Desktop/FolderPicker.cs',
    'src/Desktop/MainWindow.cs','src/Desktop/MainWindow.Display.cs','src/Desktop/Program.cs',
    'src/Desktop/View.xaml','tests/CoreChecks.cs','tests/DesktopChecks.cs','tests/cli.ps1','tests/junctions.ps1'
)
foreach ($file in $sources) {
    if (![IO.File]::Exists("$PSScriptRoot\$file")) { throw "Missing source file: $file" }
}

function Write-VerifiedArchive([string]$Base, [string]$Name, [string[]]$Entries, [string]$ZipFile) {
    $zip = [IO.Compression.ZipFile]::Open($ZipFile, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($entry in $Entries) {
            $path = Join-Path $Base $entry
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $path, "$Name/$entry", [IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $zip.Dispose() }
    $check = [IO.Compression.ZipFile]::OpenRead($ZipFile)
    try {
        if ($check.Entries.Count -ne $Entries.Count) { throw 'Incorrect archive entry count.' }
        foreach ($entry in $Entries) {
            $stream = $check.GetEntry("$Name/$entry").Open()
            try {
                $actual = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
                $wanted = (Get-FileHash -LiteralPath (Join-Path $Base $entry) -Algorithm SHA256).Hash
                if ($actual -ne $wanted) { throw "Archive mismatch: $entry" }
            } finally { $stream.Dispose() }
        }
    } finally { $check.Dispose() }
    Write-Host ("Verified {0} entries in {1}" -f $Entries.Count,$ZipFile)
}

[void][IO.Directory]::CreateDirectory($bundle)
foreach ($file in $shared) {
    $dest = Join-Path $bundle $file
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
    [IO.File]::Copy((Join-Path $PSScriptRoot $file), $dest, $false)
}
$programs = @('FolderPrefix.exe','fp.exe')
foreach ($file in $programs) {
    [IO.File]::Copy("$Bin\$file","$bundle\$file",$false)
}
Write-VerifiedArchive -Base $bundle -Name $portable -Entries ($programs+$shared) -ZipFile $binaryZip
Write-VerifiedArchive -Base $PSScriptRoot -Name $prefix -Entries $sources -ZipFile $sourceZip
$hashes = foreach ($item in @("$portable.zip","$prefix-source.zip","$portable/FolderPrefix.exe","$portable/fp.exe")) {
    $hash = (Get-FileHash -LiteralPath "$OutputRoot\$item" -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $item"
}
[IO.File]::WriteAllLines($sums, [string[]]$hashes, [Text.Encoding]::ASCII)
Write-Host "Wrote $sums"
