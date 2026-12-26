# Run against the compiled console app. All fixtures stay under a fresh Work subfolder.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Exe,
    [Parameter(Mandatory)][string]$Work
)
$ErrorActionPreference = 'Stop'
if (![IO.File]::Exists($Exe) -or ![IO.Directory]::Exists($Work)) {
    throw 'Pass an existing executable and an existing work directory.'
}

function Assert-Fixture([bool]$Condition, [string]$Reason) {
    if (!$Condition) { throw "CLI check failed: $Reason" }
}

function Invoke-FolderPrefixCheck([int]$Expected, [string[]]$Arguments) {
    # Windows PowerShell can surface expected stderr as non-terminating errors.
    $ErrorActionPreference = 'Continue'
    $output = & $Exe @Arguments 2>&1
    $code = $LASTEXITCODE
    if ($code -ne $Expected) {
        throw "Expected exit $Expected, got $code for $Arguments. Output: $output"
    }
    return ($output -join [Environment]::NewLine)
}

$root = [IO.Path]::Combine($Work, 'cli-' + [Guid]::NewGuid().ToString('N').Substring(0, 10))
$src = "$root\Camera Roll"
$out = "$root\Camera Roll 2"
$files = @{
    '工程,归档\A\Bay\IMG.JPG'     = [byte[]](0, 1, 128, 255)
    '工程,归档\B\Bay\img.jpg'     = [byte[]](7, 8, 9)
    '工程,归档\C\Bay\img (2).jpg' = [byte[]]@()
    'info.txt'                   = [byte[]](65, 66)
}
foreach ($item in $files.GetEnumerator()) {
    $path = "$src\$($item.Key)"
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
    [IO.File]::WriteAllBytes($path, $item.Value)
}

function Assert-SameContent([string]$Relative, [string]$Actual) {
    Assert-Fixture ($files.ContainsKey($Relative)) "Unrecognized manifest entry: $Relative"
    $expected = [Convert]::ToBase64String($files[$Relative])
    Assert-Fixture ([Convert]::ToBase64String([IO.File]::ReadAllBytes($Actual)) -ceq $expected) "Bytes differ: $Actual"
}

# The default preview must not create the output, even on a partial result.
$preview = Invoke-FolderPrefixCheck 3 @($src, $out, '--lang', 'en')
Assert-Fixture ($preview -match '\[Conflict\]' -and $preview -match '\[Ready\]') 'Expected preview statuses'
Assert-Fixture (!(Test-Path -LiteralPath $out)) 'Unexpected writes during preview'
$null = Invoke-FolderPrefixCheck 0 @($src, $out, '--depth', '2', '--ext', 'jpg', '--report', "$root\plan.json")
$rows = Get-Content -LiteralPath "$root\plan.json" -Encoding UTF8 -Raw | ConvertFrom-Json
Assert-Fixture ($rows.Count -eq 3 -and $rows[0].target -ceq 'A_Bay_IMG.JPG') 'Depth and extension filter'
Assert-Fixture ($rows[0].status -eq 'Ready' -and !(Test-Path -LiteralPath $out)) 'Report-only preview'

# Reject unsafe inputs and existing reports before copying anything.
$null = Invoke-FolderPrefixCheck 2 @($src, "$src\nested", '--apply')
$null = Invoke-FolderPrefixCheck 2 @($src, $out, '--sep', ':', '--apply')
$null = Invoke-FolderPrefixCheck 1 @($src, $out, '--report', "$root\plan.json", '--apply')
Assert-Fixture (!(Test-Path -LiteralPath "$src\nested") -and !(Test-Path -LiteralPath $out)) 'Invalid request created output'

# Neither member of a case-insensitive collision may win by enumeration order.
$null = Invoke-FolderPrefixCheck 3 @($src, "$root\skip", '--apply', '--report', "$root\skip.json")
$rows = Get-Content -LiteralPath "$root\skip.json" -Encoding UTF8 -Raw | ConvertFrom-Json
Assert-Fixture (@($rows | Where-Object { $_.status -eq 'Conflict' }).Count -eq 2) 'Conflict group size'
Assert-Fixture (!(Test-Path -LiteralPath "$root\skip\Bay_img.jpg")) 'Conflict group was copied'
Assert-SameContent 'info.txt' "$root\skip\Camera Roll_info.txt"

# The existing name and the natural "(2)" must both survive automatic numbering.
[void][IO.Directory]::CreateDirectory($out)
[IO.File]::WriteAllText("$out\Bay_IMG.jpg", 'keep')
$null = Invoke-FolderPrefixCheck 0 @($src, $out, '--lang', 'en', '--number', '--ext', '.JpG', '--apply', '--report', "$root\map.csv")
$csv = @(Import-Csv -LiteralPath "$root\map.csv" -Encoding UTF8)
Assert-Fixture ($csv.Count -eq 3 -and $csv[0].'Target filename' -ceq 'Bay_IMG (3).JPG') 'Reserve natural names'
Assert-Fixture ([IO.File]::ReadAllText("$out\Bay_IMG.jpg") -ceq 'keep') 'Existing file overwritten'
Assert-Fixture ([IO.Directory]::GetFileSystemEntries($out).Length -eq 4) 'Unexpected output count'
foreach ($row in $csv) {
    Assert-Fixture ($row.Status -eq 'Copied') 'CSV status'
    Assert-SameContent $row.'Relative source' "$out\$($row.'Target filename')"
}

$null = Invoke-FolderPrefixCheck 0 @($src, "$root\all", '--depth', 'all', '--suffix', '--sep', '+', '--extra', 'Site', '--apply')
Assert-SameContent '工程,归档\A\Bay\IMG.JPG' "$root\all\IMG+Site+工程,归档+A+Bay.JPG"
foreach ($relative in $files.Keys) { Assert-SameContent $relative "$src\$relative" }
Assert-Fixture ([IO.Directory]::GetFiles($src, '*', [IO.SearchOption]::AllDirectories).Length -eq $files.Count) 'Source tree changed'
Write-Host 'PASS CLI: preview, manifests, validation, conflicts, numbering, byte integrity'
