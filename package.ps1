param([Parameter(Mandatory=$true)][ValidatePattern('^Kinetik(?:Stats|Calendar|Clock|Dock|Feeds|Focus|Hub|Notes|Screen|Weather)?$')][string]$App, [ValidatePattern('^[A-Za-z0-9._-]+\.zip$')][string]$ArchiveName = '')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (-not $ArchiveName) { $ArchiveName = $App + '.zip' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Get-Sha256([string]$Path) {
    $stream = [IO.File]::OpenRead($Path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '') }
    finally { $stream.Dispose(); $sha.Dispose() }
}
$stage = Join-Path $PSScriptRoot ('.package-' + [Guid]::NewGuid().ToString('N'))
$candidate = Join-Path $PSScriptRoot ($App + '.candidate.zip')
$archive = Join-Path $PSScriptRoot $ArchiveName
try {
    New-Item -ItemType Directory -Path $stage | Out-Null
    foreach ($name in @(($App + '.exe'), 'README.md', 'README.zh-CN.md', 'LICENSE')) {
        if (-not (Test-Path -LiteralPath $name -PathType Leaf)) {
            if ($name -eq 'README.zh-CN.md') { continue } # optional, for builds without the Chinese documentation
            throw "Missing package input: $name"
        }
        Copy-Item -LiteralPath $name -Destination $stage
    }
    $notesFiles = @('RELEASE_NOTES_2026-10-16.md', 'RELEASE_NOTES_3.2.0-zhcn.1.md')
    if ($App -eq 'KinetikDock') {
        $notesFiles += @('RELEASE_NOTES_2026-10-17.md', 'PERFORMANCE_1.2.md', 'FEATURE_AND_OPTIMISATION_PLAN.md')
        if (Test-Path -LiteralPath 'screenshots') { Copy-Item -LiteralPath 'screenshots' -Destination $stage -Recurse }
    }
    foreach ($notes in $notesFiles) {
        if (Test-Path -LiteralPath $notes) { Copy-Item -LiteralPath $notes -Destination $stage }
    }
    if ($App -in @('Kinetik', 'KinetikStats', 'KinetikScreen')) {
        if (-not (Test-Path -LiteralPath 'lib\LibreHardwareMonitorLib.dll')) { throw 'Missing sensor library' }
        New-Item -ItemType Directory -Path (Join-Path $stage 'lib') | Out-Null
        Get-ChildItem -LiteralPath 'lib' -Filter '*.dll' | Copy-Item -Destination (Join-Path $stage 'lib')
    }
    $files = [ordered]@{}
    Get-ChildItem -LiteralPath $stage -Recurse -File | Sort-Object FullName | ForEach-Object {
        $relative = $_.FullName.Substring($stage.Length + 1).Replace('\', '/')
        $files[$relative] = Get-Sha256 $_.FullName
    }
    $info = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $stage ($App + '.exe')))
    $version = if ($info.ProductVersion) { $info.ProductVersion } else { $info.FileVersion }
    $manifest = [ordered]@{ app = $App; version = $version; files = $files }
    $manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $stage 'release-manifest.json') -Encoding UTF8
    $sumText = (($files.GetEnumerator() | ForEach-Object { $_.Value + '  ' + $_.Key }) -join "`n") + "`n"
    [IO.File]::WriteAllText((Join-Path $stage 'SHA256SUMS'), $sumText, [Text.Encoding]::ASCII)
    if (Test-Path -LiteralPath $candidate) { Remove-Item -LiteralPath $candidate -Force }
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, $candidate)
    $zip = [IO.Compression.ZipFile]::OpenRead($candidate)
    try {
        foreach ($file in $files.GetEnumerator()) {
            $entry = @($zip.Entries | Where-Object { $_.FullName.Replace('\', '/') -eq $file.Key })
            if ($entry.Count -ne 1) { throw "Missing or duplicate package entry: $($file.Key)" }
            $stream = $entry[0].Open(); $hash = [Security.Cryptography.SHA256]::Create()
            try { $actual = [BitConverter]::ToString($hash.ComputeHash($stream)).Replace('-', '') } finally { $stream.Dispose(); $hash.Dispose() }
            if ($actual -ne $file.Value) { throw "Package checksum mismatch: $($file.Key)" }
        }
    } finally { $zip.Dispose() }
    if (Test-Path -LiteralPath $archive) {
        $old = Join-Path $PSScriptRoot '..\Old Versions\releases'
        New-Item -ItemType Directory -Path $old -Force | Out-Null
        Copy-Item -LiteralPath $archive -Destination (Join-Path $old ($App + '-' + [Guid]::NewGuid().ToString('N') + '.zip'))
    }
    Move-Item -LiteralPath $candidate -Destination $archive -Force
    $zipHash = Get-Sha256 $archive
    [IO.File]::WriteAllText($archive + '.sha256', $zipHash + '  ' + $ArchiveName + "`n", [Text.Encoding]::ASCII)
    Copy-Item -LiteralPath (Join-Path $stage 'release-manifest.json') -Destination 'release-manifest.json' -Force
    Write-Host "Verified $archive ($version)"
    Write-Host ('SHA-256 of `' + $App + '.exe`: `' + $files[($App + '.exe')] + '`')
} finally {
    $rootPath = [IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\') + '\'
    if (-not [IO.Path]::GetFullPath($stage).StartsWith($rootPath, [StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe staging path' }
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    if (Test-Path -LiteralPath $candidate) { Remove-Item -LiteralPath $candidate -Force }
}
