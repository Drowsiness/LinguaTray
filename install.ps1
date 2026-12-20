$ErrorActionPreference = 'Stop'

$source = Join-Path $PSScriptRoot 'app'
$target = Join-Path $env:LOCALAPPDATA 'Programs\LinguaTray'
$exe = Join-Path $target 'LinguaTray.exe'

if (-not (Test-Path -LiteralPath (Join-Path $source 'LinguaTray.exe'))) {
    throw 'Missing app\LinguaTray.exe. Run this script from the extracted release folder.'
}

New-Item -ItemType Directory -Path $target -Force | Out-Null
Copy-Item -Path (Join-Path $source '*') -Destination $target -Recurse -Force

$startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs'
$shortcutName = ([char]0x7B80).ToString() + [char]0x8BD1 + '.lnk'
$shortcutPath = Join-Path $startMenu $shortcutName
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $exe
$shortcut.WorkingDirectory = $target
$shortcut.Description = 'LinguaTray Chinese English Translator'
$shortcut.Save()

Start-Process -FilePath $exe -ArgumentList '--show'
Write-Host "LinguaTray installed to $target"
