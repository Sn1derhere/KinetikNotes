param(
    [switch]$SkipTests,
    [switch]$SkipSelfTest,
    [switch]$SkipInstaller
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Set-Location $root

function Get-Sha256([string]$Path) {
    $stream = [IO.File]::OpenRead($Path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-', '').ToLowerInvariant() }
    finally { $stream.Dispose(); $sha.Dispose() }
}

function Find-DotNet {
    $candidates = @()
    if ($env:DOTNET_EXE) { $candidates += $env:DOTNET_EXE }
    if ($env:DOTNET_ROOT) { $candidates += (Join-Path $env:DOTNET_ROOT 'dotnet.exe') }
    $candidates += (Join-Path $HOME '.dotnet\dotnet.exe')
    $cmd = Get-Command dotnet.exe -ErrorAction SilentlyContinue
    if ($cmd) { $candidates += $cmd.Source }
    foreach ($c in ($candidates | Select-Object -Unique)) {
        if (-not (Test-Path -LiteralPath $c -PathType Leaf)) { continue }
        $sdks = & $c --list-sdks 2>$null
        if ($LASTEXITCODE -eq 0 -and ($sdks -match '^10\.')) { return $c }
    }
    throw 'No .NET 10 SDK found. Install it from https://dotnet.microsoft.com/download/dotnet/10.0 or set DOTNET_EXE.'
}

function Find-Iscc {
    $candidates = @()
    if ($env:ISCC_EXE) { $candidates += $env:ISCC_EXE }
    if (${env:ProgramFiles(x86)}) { $candidates += (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe') }
    if ($env:ProgramFiles) { $candidates += (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe') }
    if ($env:LOCALAPPDATA) { $candidates += (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe') }
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { $candidates += $cmd.Source }
    foreach ($c in ($candidates | Select-Object -Unique)) {
        if (Test-Path -LiteralPath $c -PathType Leaf) { return $c }
    }
    throw 'Inno Setup 6 (ISCC.exe) not found. Install it from https://jrsoftware.org/isdl.php, set ISCC_EXE, or pass -SkipInstaller.'
}

function Invoke-Exe([string]$Exe, [string[]]$Arguments, [int]$TimeoutMs = 240000) {
    $quoted = @()
    foreach ($a in $Arguments) { if ($a -match '\s') { $quoted += ('"' + $a + '"') } else { $quoted += $a } }
    $p = Start-Process -FilePath $Exe -ArgumentList $quoted -PassThru
    if (-not $p.WaitForExit($TimeoutMs)) {
        try { $p.Kill() } catch { }
        throw "Timed out after $TimeoutMs ms: $Exe $($Arguments -join ' ')"
    }
    return $p.ExitCode
}

[xml]$proj = Get-Content -LiteralPath (Join-Path $root 'KinetikNotes.csproj') -Raw -Encoding UTF8
$version = [string]$proj.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
$fileVersion = [string]$proj.SelectSingleNode('/Project/PropertyGroup/FileVersion').InnerText
if (-not $version -or -not $fileVersion) { throw 'Version and FileVersion must be set in KinetikNotes.csproj' }
$appSource = Get-Content -LiteralPath (Join-Path $root 'src\App\App.xaml.cs') -Raw -Encoding UTF8
if ($appSource -notmatch ('Version\s*=\s*"' + [Regex]::Escape($version) + '"')) { throw "App.Version does not match the project version $version" }

$archiveName = "KinetikNotes-$version-win-x64-portable.zip"
$setupName = "KinetikNotes-$version-win-x64-setup.exe"
$dist = Join-Path $root 'dist'
$dotnet = Find-DotNet
$env:DOTNET_ROOT = Split-Path -Parent $dotnet
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
Write-Host "Building Kinetik Notes $version with $dotnet"

if (Test-Path -LiteralPath $dist) { Remove-Item -LiteralPath $dist -Recurse -Force }
New-Item -ItemType Directory -Path $dist | Out-Null
foreach ($name in @('KinetikNotes.exe', $archiveName, ($archiveName + '.sha256'), 'KinetikNotes.candidate.zip', 'KinetikNotes.zip', 'KinetikNotes.zip.sha256', 'release-manifest.json')) {
    $path = Join-Path $root $name
    if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Force }
}

if (-not $SkipTests) {
    Write-Host '== Core and localization tests =='
    & $dotnet run --project (Join-Path $root 'tests\Core.Tests') -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Core tests failed' }
}

Write-Host '== Publish single-file Windows x64 application =='
& $dotnet publish (Join-Path $root 'KinetikNotes.csproj') -c Release -p:PublishSingleFile=true -p:DebugType=none -o $root
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }
$exe = Join-Path $root 'KinetikNotes.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Published KinetikNotes.exe is missing' }
$info = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
Write-Host ("Published {0} ({1:N1} MB; product {2}, file {3})" -f $exe, ((Get-Item -LiteralPath $exe).Length / 1MB), $info.ProductVersion, $info.FileVersion)
if ($info.ProductVersion -ne $version) { throw "Published ProductVersion '$($info.ProductVersion)' does not match '$version'" }

if (-not $SkipSelfTest) {
    Write-Host '== Self-test: English start, live switch, Chinese start and restart persistence =='
    $scratch = Join-Path $env:TEMP ('kinetik-release-selftest-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $scratch | Out-Null
    try {
        $code = Invoke-Exe $exe @('--self-test', $scratch, 'en-US') 240000
        $log = Join-Path $scratch 'selftest.log'
        if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log | Select-Object -Last 8 | ForEach-Object { Write-Host $_ } }
        if ($code -ne 0) { throw "Self-test failed (exit $code). See $log" }
        $code = Invoke-Exe $exe @('--self-test', $scratch, '--resume') 120000
        if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log | Select-Object -Last 8 | ForEach-Object { Write-Host $_ } }
        if ($code -ne 0) { throw "Restart self-test failed (exit $code). See $log" }
    } finally {
        if (-not $env:KEEP_SELFTEST) { Remove-Item -LiteralPath $scratch -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

Write-Host '== Portable package (package.ps1) =='
& (Join-Path $root 'package.ps1') -App KinetikNotes -ArchiveName $archiveName
Set-Location $root
Move-Item -LiteralPath (Join-Path $root $archiveName) -Destination (Join-Path $dist $archiveName) -Force
Move-Item -LiteralPath (Join-Path $root ($archiveName + '.sha256')) -Destination (Join-Path $dist ($archiveName + '.sha256')) -Force
Copy-Item -LiteralPath (Join-Path $root 'release-manifest.json') -Destination (Join-Path $dist 'release-manifest.json') -Force

if (-not $SkipInstaller) {
    Write-Host '== Windows installer (Inno Setup) =='
    $iscc = Find-Iscc
    $base = [IO.Path]::GetFileNameWithoutExtension($setupName)
    & $iscc "/DAppVersion=$version" "/DAppFileVersion=$fileVersion" "/DOutputDir=$dist" "/DOutputBaseFilename=$base" (Join-Path $root 'installer\KinetikNotes.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compile failed' }
    if (-not (Test-Path -LiteralPath (Join-Path $dist $setupName) -PathType Leaf)) { throw 'Installer output is missing' }
}

Write-Host '== SHA-256 checksums =='
$artifacts = @($archiveName, $setupName) | Where-Object { Test-Path -LiteralPath (Join-Path $dist $_) -PathType Leaf }
$sums = @()
foreach ($name in $artifacts) {
    $hash = Get-Sha256 (Join-Path $dist $name)
    $line = $hash + '  ' + $name
    [IO.File]::WriteAllText((Join-Path $dist ($name + '.sha256')), $line + "`n", [Text.Encoding]::ASCII)
    $sums += $line
    Write-Host $line
}
[IO.File]::WriteAllText((Join-Path $dist 'SHA256SUMS.txt'), ($sums -join "`n") + "`n", [Text.Encoding]::ASCII)
Write-Host ''
Write-Host 'Release artifacts:'
Get-ChildItem -LiteralPath $dist -File | Sort-Object Name | ForEach-Object { Write-Host ('  {0}  ({1:N0} bytes)' -f $_.Name, $_.Length) }
