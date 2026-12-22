# Installs or removes the sensor service of PC Panel: processor temperature, fan and all disks without
# AIDA64. Needs PowerShell as administrator. "install.ps1 -Sensors" builds the service and calls this script.
param(
    # Folder with the built service.
    [string]$From = (Join-Path $PSScriptRoot 'out\sensors'),
    [switch]$Remove
)
$ErrorActionPreference = 'Stop'

$name = 'PcPanelSensors'
$folder = Join-Path $env:ProgramFiles 'PC Panel\Sensors'
$exe = Join-Path $folder 'PcPanel.Sensors.exe'

$me = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Open PowerShell as administrator and run this script again.' }

# Before anything is stopped.
if (-not $Remove -and -not (Test-Path (Join-Path $From 'PcPanel.Sensors.exe'))) { throw "No built service in $From. Nothing was changed." }

$service = Get-Service $name -ErrorAction SilentlyContinue
if ($service -and $service.Status -ne 'Stopped') {
    Stop-Service $name
    $service.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(20))
    Start-Sleep -Seconds 1
}

if ($Remove) {
    if ($service) { & sc.exe delete $name | Out-Null; if ($LASTEXITCODE -ne 0) { throw "The service was not removed (sc.exe: $LASTEXITCODE)." } }
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
    $parent = Split-Path $folder
    if ((Test-Path $parent) -and -not (Get-ChildItem $parent -Force)) { Remove-Item $parent }
    Write-Host 'The sensor service is removed. PawnIO stays: other programs may use it.' -ForegroundColor Green
    exit 0
}

# Program Files, so that only an administrator can change what runs with the rights of the system.
if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
New-Item -ItemType Directory -Force -Path $folder | Out-Null
Copy-Item -Path (Join-Path $From '*') -Destination $folder -Recurse

if (-not $service) {
    New-Service -Name $name -BinaryPathName "`"$exe`"" -DisplayName 'PC Panel sensors' -StartupType Automatic `
        -Description 'Reads temperatures and fans for PC Panel. Only while a panel runs; takes no commands.' | Out-Null
}
# After an error: again after 5 s, 1 minute and 10 minutes.
& sc.exe failure $name reset= 86400 actions= restart/5000/restart/60000/restart/600000 | Out-Null
if ($LASTEXITCODE -ne 0) { throw "The restart rule was not set (sc.exe: $LASTEXITCODE)." }
Start-Service $name
Start-Sleep -Seconds 2
$service = Get-Service $name
if ($service.Status -ne 'Running') { throw "The service does not run. See Event Viewer, Windows Logs, Application, source $name." }

$pawn = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO' -ErrorAction SilentlyContinue
if ($pawn) { Write-Host "The sensor service runs, PawnIO $($pawn.DisplayVersion)." -ForegroundColor Green }
else {
    Write-Host 'The sensor service runs, but PawnIO is missing: only disks have a temperature. Install it and restart the service:' -ForegroundColor Yellow
    Write-Host '    winget install namazso.PawnIO'
    Write-Host "    Restart-Service $name"
}
