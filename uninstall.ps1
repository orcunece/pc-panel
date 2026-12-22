# Removes PC Panel for the current user. Settings stay unless -RemoveSettings is given.
param(
    [switch]$RemoveSettings
)
$ErrorActionPreference = 'Stop'

$base = Join-Path $env:LOCALAPPDATA 'PcPanel'
$app = Join-Path $base 'app'
$exe = Join-Path $app 'PcPanel.exe'

Get-Process PcPanel -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Stop-Process
Start-Sleep -Seconds 1
Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name PcPanel -ErrorAction SilentlyContinue
if (Test-Path $app) { Remove-Item $app -Recurse -Force }
if ($RemoveSettings) {
    foreach ($name in 'settings.json', 'settings.json.damaged', 'settings.json.new', 'energy.json', 'energy.json.new', 'panel.log', 'panel.log.old') {
        $file = Join-Path $base $name
        if (Test-Path $file) { Remove-Item $file -Force }
    }
}
if ((Test-Path $base) -and -not (Get-ChildItem $base -Force)) { Remove-Item $base }
Write-Host 'PC Panel is removed.' -ForegroundColor Green
if (Get-Service PcPanelSensors -ErrorAction SilentlyContinue) { Write-Host 'The sensor service is still there. To remove it, run as administrator: sensors.ps1 -Remove' -ForegroundColor Yellow }
