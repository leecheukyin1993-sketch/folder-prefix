# Windows PowerShell 5.1 or PowerShell 7 on Windows. No restore, SDK or network required.
[CmdletBinding()]
param(
    [string]$OutDir,
    [switch]$Test,
    [switch]$Stress,
    [switch]$DesktopTest
)
$ErrorActionPreference = 'Stop'
if (!$OutDir) { $OutDir = Join-Path $PSScriptRoot 'bin' }
$base = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path "$base\csc.exe")) { $base = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
$csc = "$base\csc.exe"
if (!(Test-Path $csc)) { throw 'This build needs Windows with .NET Framework 4.8.' }
$OutDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
[void][IO.Directory]::CreateDirectory($OutDir)
$src = "$PSScriptRoot\src"
$common = @("$src\Version.cs") + @(Get-ChildItem -LiteralPath "$src\Core" -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { $_.FullName })
$ui = @(Get-ChildItem -LiteralPath "$src\Desktop" -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { $_.FullName })
$flags = @('/nologo','/warn:4','/warnaserror+','/target:exe','/platform:anycpu','/optimize+','/codepage:65001',
    '/r:System.Web.Extensions.dll',"/win32manifest:$src\app.manifest")
$wpf = @("/r:$base\WPF\PresentationFramework.dll","/r:$base\WPF\PresentationCore.dll","/r:$base\WPF\WindowsBase.dll",
    '/r:System.Xaml.dll',"/resource:$src\Desktop\View.xaml,View.xaml")
& "$PSScriptRoot\tools\Icon.ps1" -Path "$OutDir\FolderPrefix.ico"
& $csc @flags /target:winexe "/out:$OutDir\FolderPrefix.exe" "/win32icon:$OutDir\FolderPrefix.ico" @wpf @common @ui
if ($LASTEXITCODE -ne 0) { throw 'Desktop compilation failed.' }
& $csc @flags "/out:$OutDir\fp.exe" "/win32icon:$OutDir\FolderPrefix.ico" @common "$src\Cli\Program.cs"
if ($LASTEXITCODE -ne 0) { throw 'CLI compilation failed.' }
Write-Host "Built FolderPrefix.exe and fp.exe in $OutDir"

if ($Test -or $Stress -or $DesktopTest) {
    $work = "$OutDir\test-work"
    [void][IO.Directory]::CreateDirectory($work)
    & $csc @flags "/out:$OutDir\CoreChecks.exe" @common "$PSScriptRoot\tests\CoreChecks.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    $suite = if ($Stress) { 'stress' } else { 'normal' }
    & "$OutDir\CoreChecks.exe" $work $suite
    if ($LASTEXITCODE -ne 0) { throw 'Core checks failed.' }
    & "$PSScriptRoot\tests\cli.ps1" -Exe "$OutDir\fp.exe" -Work $work
    & "$PSScriptRoot\tests\junctions.ps1" -Exe "$OutDir\fp.exe" -Work $work
    if ($DesktopTest) {
        & $csc @flags "/out:$OutDir\DesktopChecks.exe" /main:FolderPrefix.DesktopChecks @wpf @common @ui "$PSScriptRoot\tests\DesktopChecks.cs"
        if ($LASTEXITCODE -ne 0) { throw 'Desktop test compilation failed.' }
        & "$OutDir\DesktopChecks.exe" $work
        if ($LASTEXITCODE -ne 0) { throw 'Desktop checks failed.' }
    }
    exit 0
}
