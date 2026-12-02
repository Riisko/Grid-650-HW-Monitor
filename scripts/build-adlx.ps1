param([string]$AdlxSdk = "$PSScriptRoot\..\sdk\ADLX", [string]$OutputDirectory = "$PSScriptRoot\..\desktop-out")
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..").Path
$AdlxSdk = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($AdlxSdk)
$OutputDirectory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
Push-Location $root
try {
    if (-not (Get-Command cl.exe -ErrorAction SilentlyContinue)) { throw 'Run this script in an x64 Native Tools Command Prompt for Visual Studio (C++ workload).' }
    if (-not (Test-Path "$AdlxSdk\SDK\Include\IPerformanceMonitoring.h")) { throw 'Download AMD ADLX SDK from its official GitHub repository and extract to sdk\ADLX, or pass -AdlxSdk.' }
    if ($env:VSCMD_ARG_TGT_ARCH -ne "x64") { throw "Open x64 Native Tools Command Prompt for Visual Studio (not x86), then run this script again." }
    $AdlxSdk = (Resolve-Path $AdlxSdk).Path
    New-Item -ItemType Directory -Force native\obj | Out-Null
    Push-Location native\obj
    try {
        & cl.exe /nologo /TP /std:c++17 /EHsc /O2 /MT /LD /DUNICODE /D_UNICODE "/I$AdlxSdk" "$root\native\bridge.cpp" "$AdlxSdk\SDK\ADLXHelper\Windows\Cpp\ADLXHelper.cpp" "$AdlxSdk\SDK\Platform\Windows\WinAPIs.c" /link /MACHINE:X64 /OUT:GridAdlx.dll
        if ($LASTEXITCODE -ne 0) { throw "ADLX bridge build failed (exit $LASTEXITCODE)" }
    } finally { Pop-Location }
    New-Item -ItemType Directory -Force $OutputDirectory | Out-Null
    Copy-Item native\obj\GridAdlx.dll (Join-Path $OutputDirectory 'GridAdlx.dll') -Force
} finally { Pop-Location }
