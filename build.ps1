param([switch]$CoreOnly,[string]$AdlxSdk = "$PSScriptRoot\sdk\ADLX")
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
function Check-Exit($step) { if ($LASTEXITCODE -ne 0) { throw "$step failed (exit $LASTEXITCODE)" } }
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Install the .NET 10 SDK first.' }
if (-not $CoreOnly) {
    if (-not (Get-Command cl.exe -ErrorAction SilentlyContinue)) { throw 'Run this script in an x64 Native Tools Command Prompt for Visual Studio (C++ workload).' }
    if (-not (Test-Path "$AdlxSdk\SDK\Include\IPerformanceMonitoring.h")) { throw 'Download AMD ADLX SDK from its official GitHub repository and extract to sdk\ADLX, or pass -AdlxSdk.' }
    if ($env:VSCMD_ARG_TGT_ARCH -ne "x64") { throw "Open x64 Native Tools Command Prompt for Visual Studio (not x86), then run this script again." }
    $AdlxSdk = (Resolve-Path $AdlxSdk).Path
    New-Item -ItemType Directory -Force native\obj | Out-Null
    Push-Location native\obj
    try {
        & cl.exe /nologo /TP /std:c++17 /EHsc /O2 /MT /LD /DUNICODE /D_UNICODE "/I$AdlxSdk" "$PSScriptRoot\native\bridge.cpp" "$AdlxSdk\SDK\ADLXHelper\Windows\Cpp\ADLXHelper.cpp" "$AdlxSdk\SDK\Platform\Windows\WinAPIs.c" /link /MACHINE:X64 /OUT:GridAdlx.dll
        Check-Exit 'ADLX bridge build'
    } finally { Pop-Location }
}
& dotnet publish GridMonitor.csproj -c Release -r win-x64 --self-contained true -o publish
Check-Exit 'C# publish'
if (-not $CoreOnly) { Copy-Item native\obj\GridAdlx.dll publish\GridAdlx.dll -Force }
else { Remove-Item publish\GridAdlx.dll -ErrorAction SilentlyContinue }
Write-Host 'Build complete: publish\GridMonitor.exe'
