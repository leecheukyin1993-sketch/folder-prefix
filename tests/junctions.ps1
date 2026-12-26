# This test only creates junctions inside a new disposable NTFS test directory.
param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][string]$Work)
$ErrorActionPreference = 'Stop'
if ([IO.DriveInfo]::new([IO.Path]::GetPathRoot($Work)).DriveFormat -ne 'NTFS') {
    Write-Host 'SKIP junction tests: NTFS required.'
    return
}
$dir = Join-Path $Work ('links-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
$src = "$dir\source"
$other = "$dir\other"
[void][IO.Directory]::CreateDirectory($src)
[void][IO.Directory]::CreateDirectory($other)
[IO.File]::WriteAllText("$src\a.txt", 'ordinary')
[IO.File]::WriteAllText("$other\private.txt", 'not included')
[void](New-Item -ItemType Junction -Path "$src\jump" -Target $other)
[void](New-Item -ItemType Junction -Path "$dir\alias" -Target $src)

function Invoke-LinkCase([int]$Code, [string]$InputPath, [string]$OutputPath) {
    $ErrorActionPreference = 'Continue'
    $log = & $Exe $InputPath $OutputPath --apply --quiet 2>&1
    if ($LASTEXITCODE -ne $Code) { throw "Unexpected junction exit $LASTEXITCODE (expected $Code): $log" }
}

Invoke-LinkCase 3 $src "$dir\output"
Invoke-LinkCase 1 "$dir\alias" "$dir\no-output"
Invoke-LinkCase 1 $src "$dir\alias\inside"
Invoke-LinkCase 1 $src "$src\jump"
if ([IO.Directory]::GetFiles("$dir\output").Length -ne 1 -or
    ![IO.File]::Exists("$dir\output\source_a.txt") -or
    [IO.Directory]::Exists("$src\inside") -or [IO.Directory]::Exists("$dir\no-output") -or
    [IO.Directory]::GetFiles($other).Length -ne 1) { throw 'A junction was followed.' }
Write-Host 'PASS junctions: source, descendant and output links'
