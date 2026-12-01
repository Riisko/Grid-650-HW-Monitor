# Grid Monitor — v0.3.1 community preview

A lightweight Windows x64 hardware monitor with AMD Radeon telemetry, Grid 650 ARRAY serial output and Stream Deck System Vitals integration. Originally tested on a Ryzen 9 5900X and Radeon RX 7900 XTX (v0.2).
No code from the supplied OHM binaries is included or executed. No custom kernel driver, telemetry or paid dependency. GPU access uses existing AMD display driver through AMD ADLX. This is a source preview, not a compiled or Windows-tested release.

## Build
1. Install .NET 10 SDK from https://dotnet.microsoft.com/download/dotnet/10.0 and Visual Studio Build Tools with Desktop development with C++ (MSVC and Windows SDK). Both are available free subject to their respective terms.
2. Download AMD's ADLX SDK from https://github.com/GPUOpen-LibrariesAndSDKs/ADLX (Code > Download ZIP). Extract so `sdk\ADLX\SDK\Include\IPerformanceMonitoring.h` exists; alternatively pass the extracted root with `-AdlxSdk`.
3. Open **x64 Native Tools Command Prompt for VS**, cd into this folder, run `powershell -NoProfile -File .\build.ps1`. If your execution policy prevents scripts, review the script and use an allowed local script invocation under your policy. No Defender exclusions required.
4. Open `publish\GridMonitor.exe`. Keep all published files together. To test CPU/RAM/disks/HTTP without C++ or ADLX, run `build.ps1 -CoreOnly` from PowerShell; GPU readings will be unavailable.

## First run
Stop OHM completely first (including tray) to free port 8085 and the keyboard COM port. Check GPU status and compare readings with Task Manager/Adrenalin. The GPU backend automatically selects one AMD adapter, preferring discrete GPUs and then greater reported VRAM capacity. It reads the adapter name and total VRAM directly through ADLX. Missing or zero capacity produces an unavailable percentage, never an assumed capacity. CPU model is read from Windows. Other AMD models and multi-adapter systems have not yet been hardware-tested; NVIDIA and Intel GPU telemetry are not implemented. CPU frequency is an OS-reported average, not instantaneous effective clock. Disk activity is aggregate physical disk busy time; disk usage is filesystem capacity used. Disk performance counters use English counter names and may be unavailable on non-English Windows.

Open http://127.0.0.1:8085/api/stats and http://127.0.0.1:8085/data.json in your browser. The latter is a reconstructed OHM-compatible tree with stable IDs for the lifetime of the process, min/max since launch and sensor names. System Vitals was validated with aliases in v0.1; v0.2 retains the same JSON structure. If it requires aliases, use the settings button, edit `Aliases` in JSON (e.g. `"gpu_temp": "SD_GPU_TEMP_LHW"` using the name your plugin expects), save, exit via tray and restart. HTTP is IPv4 loopback only, GET only. `/api/cpu`, `/api/gpu_temp` etc. return individual values. Unavailable readings are null in the native API and '-' in OHM output.

Select the ARRAY COM port, choose Hardware or Clock or Text and press Apply. Serial is disabled by default; 115200 baud, 8N1 ASCII, no newline. Hardware packet uses 13 documented fields, integer values with no fixed width; CPU temperature/power/voltage are zero placeholders ONLY on the wire, and required metrics must be available before transmission. CPU clock also uses zero if unavailable. If the keyboard behaves incorrectly, switch Off and report the packet displayed in the status bar. Clock defaults to documented format; optional milliseconds variant is inferred from old EXE strings, not confirmed. Text is uppercase, max 11 ASCII characters, conservative supported range; clock sync every minute, no Spotify.

Close/minimize hides to tray; right-click tray > Exit or use the Exit button to quit. Launching another current instance requests window restoration. Shutdown cleanup runs off the UI thread, with a five-second timeout and process exit fallback. Apply persists configuration in `%LOCALAPPDATA%\GridMonitor\settings.json`. Start with Windows is opt-in. Aliases can be edited live using the Aliases dialog; HTTP port can be edited in settings JSON while the app is stopped. Do not edit settings while pressing Apply, as Apply overwrites the file.

## Tests
From PowerShell in publish directory: `Start-Process .\GridMonitor.exe -ArgumentList '--self-test' -Wait`; inspect `self-test.txt`. Smoke test covers packet strings and presence of computer node. v0.3.1 Windows compile and hardware validation remain outstanding; v0.2 was validated on the original test system. If compilation fails, send the full error output. No binary is included in this archive.

References: AMD official ADLX sample https://gpuopen.com/manuals/adlx/programming-with-adlx/adlx-samples/cplus-samples/performance-monitoring/perfgpumetrics/ ; user-provided ARRAY serial manual and old OHM configuration. AMD SDK is obtained separately under its own license.

## License and contributing

Project source is licensed under [MPL-2.0](LICENSE). See [CONTRIBUTING.md](CONTRIBUTING.md) and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Automated Windows packages

The release workflow defaults to AMD ADLX commit `32b5a740d42295c5dfe9026b9f52683da0f3af91` (September 2026, ADLX 2.0 series). No repository variable is required. To use a different tested revision, set the repository Actions variable `ADLX_REF` (Settings > Secrets and variables > Actions > Variables), or supply the manual workflow input. The default revision has not yet been validated by a successful Grid Monitor build. The build downloads that revision from AMD's official repository, builds the full x64 application, runs the existing self-test, and uploads a portable ZIP and SHA-256 checksum as an Actions artifact. No hardware is available on the runner; this is a build/smoke test only.

After merging the workflow, use Actions > Windows release > Run workflow for a test build. Once validated, push a version tag (`git tag v0.3.1` and `git push origin v0.3.1`, if that tag does not already exist). A successful tag build creates a **draft** GitHub release. Review its assets, AMD redistribution terms and required third-party notices before publishing. The ZIP is unsigned. Keep the entire extracted directory together. Standard public-repository runners require no paid subscription.
