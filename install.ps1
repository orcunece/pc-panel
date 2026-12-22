# Builds PC Panel from this folder and installs it for the current user.
# No administrator rights. Run again after "git pull" to update; settings are kept.
param(
    # Install without starting the panel.
    [switch]$NoStart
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
if (-not (Test-Path 'HKCU:\Software\FinalWire\AIDA64\SensorValues' -ErrorAction SilentlyContinue)) {
    Write-Host 'AIDA64 shares no values: the temperature of the processor and the fan are left out. See "Set up AIDA64" in README.md.' -ForegroundColor Yellow
}
if (-not $NoStart) { Start-Process -FilePath $exe }
