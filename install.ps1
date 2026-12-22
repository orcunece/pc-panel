# Builds PC Panel from this folder and installs it for the current user.
# No administrator rights. Run again after "git pull" to update; settings are kept.
param(
    # Install without starting the panel.
    [switch]$NoStart,
    # Also build and install the sensor service. Asks for administrator rights.
    [switch]$Sensors
)
$ErrorActionPreference = 'Stop'

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
$sdks = if ($dotnet) { & dotnet --list-sdks } else { @() }
$newest = ($sdks | ForEach-Object { [int]($_ -split '\.')[0] } | Measure-Object -Maximum).Maximum
if (-not $newest -or $newest -lt 10) {
    Write-Host 'The .NET 10 SDK is missing. Install it, open a new PowerShell window and run this script again:' -ForegroundColor Yellow
    Write-Host '    winget install Microsoft.DotNet.SDK.10'
    exit 1
}

$base = Join-Path $env:LOCALAPPDATA 'PcPanel'
$app = Join-Path $base 'app'
$exe = Join-Path $app 'PcPanel.exe'
$build = Join-Path ([IO.Path]::GetTempPath()) ('PcPanel-build-' + [Guid]::NewGuid().ToString('N'))
$project = Join-Path (Join-Path (Join-Path $PSScriptRoot 'src') 'PcPanel') 'PcPanel.csproj'

try {
    Write-Host 'Building ...'
    & dotnet publish $project -c Release -o $build --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "The build failed (exit code $LASTEXITCODE). Nothing was changed." }

    # The old version runs until the new one is ready.
    Get-Process PcPanel -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Stop-Process
    Start-Sleep -Seconds 1
    New-Item -ItemType Directory -Force -Path $app | Out-Null
    Copy-Item -Path (Join-Path $build '*') -Destination $app -Recurse -Force
}
finally {
    if (Test-Path $build) { Remove-Item $build -Recurse -Force }
}

Write-Host "Installed in $app" -ForegroundColor Green
# The files wait in folders of this user until an administrator agrees. When that is somebody else, this user
# could still change them and would get the rights of the system.
$administrator = (& whoami.exe /groups /fo csv /nh) -match 'S-1-5-32-544'
if ($Sensors -and -not $administrator) {
    Write-Host 'The sensor service was not installed: sign in with an account that is an administrator of this PC and run install.ps1 -Sensors there.' -ForegroundColor Yellow
}
elseif ($Sensors) {
    $built = Join-Path ([IO.Path]::GetTempPath()) ('PcPanel-sensors-' + [Guid]::NewGuid().ToString('N'))
    try {
        & dotnet publish (Join-Path $PSScriptRoot 'src\PcPanel.Sensors\PcPanel.Sensors.csproj') -c Release -o $built --nologo -v quiet
        if ($LASTEXITCODE -ne 0) { throw "The build of the sensor service failed (exit code $LASTEXITCODE)." }
        $script = Join-Path $PSScriptRoot 'sensors.ps1'
        $run = Start-Process powershell.exe -Verb RunAs -Wait -PassThru -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$script`" -From `"$built`""
        if ($run.ExitCode -ne 0) { Write-Host 'The sensor service was not installed. Run sensors.ps1 as administrator to see why.' -ForegroundColor Yellow }
        else { Write-Host 'The sensor service is installed.' -ForegroundColor Green }
    }
    finally { if (Test-Path $built) { Remove-Item $built -Recurse -Force } }
}
elseif (-not (Get-Service PcPanelSensors -ErrorAction SilentlyContinue) -and -not (Test-Path 'HKCU:\Software\FinalWire\AIDA64\SensorValues' -ErrorAction SilentlyContinue)) {
    Write-Host 'The temperature of the processor and the fan are left out. See "Sensor service" in README.md.' -ForegroundColor Yellow
}
if (-not $NoStart) { Start-Process -FilePath $exe }
