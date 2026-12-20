$ErrorActionPreference = 'Stop'

$target = Join-Path $env:LOCALAPPDATA 'Programs\LinguaTray'
$expected = [System.IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Programs\LinguaTray'))
$shortcutName = ([char]0x7B80).ToString() + [char]0x8BD1 + '.lnk'
$shortcutPath = Join-Path (Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs') $shortcutName
$runKeyPath = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'

if (Test-Path -LiteralPath $target) {
    $resolved = (Resolve-Path -LiteralPath $target).Path
    if ($resolved -ne $expected) {
        throw "Install directory does not match the expected path: $resolved"
    }

    $running = Get-Process -Name 'LinguaTray' -ErrorAction SilentlyContinue
    if ($running) {
        throw 'Exit LinguaTray from the tray menu before running the uninstall script.'
    }

    Remove-Item -LiteralPath $resolved -Recurse -Force
}

Remove-ItemProperty -Path $runKeyPath -Name 'LinguaTray' -ErrorAction SilentlyContinue

if (Test-Path -LiteralPath $shortcutPath) {
    Remove-Item -LiteralPath $shortcutPath -Force
}

Write-Host 'LinguaTray and its Start Menu shortcut were removed. User settings and API keys remain in LocalAppData\LinguaTray.'
