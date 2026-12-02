param([switch]$CoreOnly,[string]$AdlxSdk = "$PSScriptRoot\..\sdk\ADLX")
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..").Path
$out = Join-Path $root 'desktop-out'
& dotnet publish (Join-Path $root 'src/GridMonitor.csproj') -c Release -r win-x64 --self-contained true -o $out
if ($LASTEXITCODE -ne 0) { throw "Desktop publish failed (exit $LASTEXITCODE)" }
if ($CoreOnly) { Remove-Item (Join-Path $out 'GridAdlx.dll') -ErrorAction SilentlyContinue }
else { & "$PSScriptRoot\build-adlx.ps1" -AdlxSdk $AdlxSdk -OutputDirectory $out }
Write-Host "Build complete: $out\GridMonitor.exe"
