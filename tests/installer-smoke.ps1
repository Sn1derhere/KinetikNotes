param(
    [Parameter(Mandatory=$true)][string]$InstallerPath,
    [string]$ExpectedVersion = '3.2.0-zhcn.1',
    [string]$Language = 'chinesesimplified',
    [switch]$Keep
)
# Installs the Kinetik Notes setup silently into a temporary per-user folder, checks the installed files,
# runs the installed copy's own self-test, then uninstalls and checks that files, shortcuts and registry entries are gone.
$ErrorActionPreference = 'Stop'
$installer = (Resolve-Path -LiteralPath $InstallerPath).Path
$id = [Guid]::NewGuid().ToString('N').Substring(0, 10)
$installDir = Join-Path $env:TEMP ('kn-install-smoke-' + $id)
$installLog = Join-Path $env:TEMP ('kn-install-smoke-' + $id + '.log')
$scratch = Join-Path $env:TEMP ('kn-install-selftest-' + $id)
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{4D5BE5CC-1A2A-47D7-810E-C5AA680F6003}_is1'
$startMenuDir = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Kinetik Notes'
$desktopShortcut = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Kinetik Notes.lnk'

function Assert([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "Installer smoke test failed: $Message" }
    Write-Host "ok   $Message"
}

function Invoke-Setup([string]$Exe, [string[]]$Arguments, [int]$TimeoutMs = 180000) {
    $p = Start-Process -FilePath $Exe -ArgumentList $Arguments -PassThru
    if (-not $p.WaitForExit($TimeoutMs)) { try { $p.Kill() } catch { }; throw "Timed out: $Exe" }
    return $p.ExitCode
}

try {
    New-Item -ItemType Directory -Path $installDir -Force | Out-Null
    $args = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER', ('/DIR="' + $installDir + '"'), ('/LOG="' + $installLog + '"'), ('/LANG=' + $Language))
    $code = Invoke-Setup $installer $args
    Assert ($code -eq 0) "installer exited with code $code"
    Assert (Test-Path -LiteralPath (Join-Path $installDir 'KinetikNotes.exe')) 'KinetikNotes.exe is installed'
    Assert (Test-Path -LiteralPath (Join-Path $installDir 'README.zh-CN.md')) 'README.zh-CN.md is installed'
    Assert (Test-Path -LiteralPath (Join-Path $installDir 'README.md')) 'README.md is installed'
    Assert (Test-Path -LiteralPath (Join-Path $installDir 'LICENSE')) 'LICENSE is installed'
    $uninstaller = Join-Path $installDir 'unins000.exe'
    Assert (Test-Path -LiteralPath $uninstaller) 'uninstaller is present'
    $info = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $installDir 'KinetikNotes.exe'))
    Assert ($info.ProductVersion -eq $ExpectedVersion) "installed ProductVersion is $($info.ProductVersion)"
    Assert (Test-Path -LiteralPath $uninstallKey) 'uninstall registry entry exists'
    $reg = Get-ItemProperty -LiteralPath $uninstallKey
    Assert ($reg.DisplayVersion -eq $ExpectedVersion) "uninstall entry version is $($reg.DisplayVersion)"
    Assert (Test-Path -LiteralPath (Join-Path $startMenuDir 'Kinetik Notes.lnk')) 'Start Menu shortcut exists'
    Assert (-not (Test-Path -LiteralPath $desktopShortcut)) 'optional desktop shortcut is not created by default'
    if (Test-Path -LiteralPath $installLog) {
        $langLine = Get-Content -LiteralPath $installLog | Where-Object { $_ -match 'language|Language' } | Select-Object -First 3
        foreach ($l in $langLine) { Write-Host "     $l" }
    }

    # Launch the installed copy against scratch data (so any running Kinetik Notes window is left alone).
    New-Item -ItemType Directory -Path $scratch -Force | Out-Null
    $exe = Join-Path $installDir 'KinetikNotes.exe'
    $code = Invoke-Setup $exe @('--self-test', ('"' + $scratch + '"'), 'en-US') 240000
    $log = Join-Path $scratch 'selftest.log'
    Assert ($code -eq 0 -and (Test-Path -LiteralPath $log) -and (Select-String -LiteralPath $log -SimpleMatch 'PASS' -Quiet)) 'installed copy passes its full self-test'
    $code = Invoke-Setup $exe @('--self-test', ('"' + $scratch + '"'), '--resume') 120000
    Assert ($code -eq 0 -and (Select-String -LiteralPath $log -SimpleMatch 'PASS restart' -Quiet)) 'installed copy keeps Chinese after restart'

    $code = Invoke-Setup $uninstaller @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART')
    Assert ($code -eq 0) "uninstaller exited with code $code"
    $deadline = (Get-Date).AddSeconds(30)
    while ((Get-Date) -lt $deadline -and ((Test-Path -LiteralPath (Join-Path $installDir 'KinetikNotes.exe')) -or (Test-Path -LiteralPath $uninstallKey))) { Start-Sleep -Milliseconds 300 }
    Assert (-not (Test-Path -LiteralPath (Join-Path $installDir 'KinetikNotes.exe'))) 'installed executable was removed'
    Assert (-not (Test-Path -LiteralPath $uninstallKey)) 'uninstall registry entry was removed'
    Assert (-not (Test-Path -LiteralPath (Join-Path $startMenuDir 'Kinetik Notes.lnk'))) 'Start Menu shortcut was removed'
    Write-Host 'PASS installer smoke test'
} finally {
    if (-not $Keep) {
        foreach ($path in @($scratch, $installDir)) {
            if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force -ErrorAction SilentlyContinue }
        }
        if (Test-Path -LiteralPath $installLog) { Remove-Item -LiteralPath $installLog -Force -ErrorAction SilentlyContinue }
    }
}
