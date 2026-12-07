# Building Grid Monitor

The Avalonia desktop is the only supported application. Source code is in `src/`. The legacy WinForms project remains in Git history.

## Windows x64

Install the .NET 10 SDK and Visual Studio Build Tools with the C++ desktop workload (MSVC and Windows SDK). Obtain the AMD ADLX SDK from its [official repository](https://github.com/GPUOpen-LibrariesAndSDKs/ADLX); extract it into sdk/ADLX or supply -AdlxSdk. CI defaults to commit 32b5a740d42295c5dfe9026b9f52683da0f3af91 unless ADLX_REF is set. Open an x64 Native Tools Command Prompt, then from the repository root:

```powershell
powershell -NoProfile -File scripts/build.ps1
.\desktop-out\GridMonitor.exe
```

Use -CoreOnly to skip ADLX when testing without the C++ SDK. NVIDIA telemetry requires the installed NVIDIA driver and nvidia-smi; Intel Windows GPU telemetry is not implemented. To compile only the native bridge, run scripts/build-adlx.ps1 with the optional -AdlxSdk and -OutputDirectory parameters. The bridge is independent of the .NET project.

Optional Windows CPU sensors require the current signed PawnIO driver from https://pawnio.eu/ (install separately; restart Grid Monitor). The managed LibreHardwareMonitor dependency is restored by NuGet. No driver is downloaded or installed by the build. Basic telemetry remains available without PawnIO.

## Linux x64

Install .NET 10 SDK for local compilation and standard desktop libraries (libX11, libXrandr, libXi, libXcursor, libICE, libSM and fontconfig). Run from the repository root:

```bash
bash scripts/build.sh
./desktop-out/GridMonitor
```

No AMD SDK is needed. Use a graphical session supported by Avalonia (X11 or XWayland). Tray support requires a StatusNotifier host and gdbus; GNOME may require an AppIndicator extension. Serial device permissions depend on the distribution (often dialout on Debian/Ubuntu). Do not run as root. On Linux, disk activity is not yet implemented; read-only/duplicate mounts may report misleading disk usage.

## Smoke tests

In the desktop-out directory run GridMonitor.exe --self-test (Windows, use Start-Process with -Wait) or ./GridMonitor --self-test (Linux). Check self-test.txt. Tests cover VRAM calculation, serial protocol, aliases and JSON tree. --probe prints a headless snapshot. Tests are intentionally available in the shipped application for diagnostics.

## CI and release

Cross-platform build (build.yml) builds and tests both platforms and uploads preview packages. Cross-platform release (release.yml) builds both platforms, optionally signs Windows, computes SHA-256 checksums and attaches assets to GitHub Releases. Create a version tag **after merging this cleanup**; earlier tags have the old project layout and must use their historical workflow. Do not move published tags. See [code signing policy](CODE-SIGNING.md). Hardware, desktop and serial testing remain manual.

The project version is set in src/GridMonitor.csproj and overridden by release tags in CI; the GUI reads the assembly informational version. A build does not by itself constitute a published release.

## Hardware and settings

See the [README](../README.md) for supported metrics, HTTP and ARRAY configuration. CPU temperature, power and voltage remain zero placeholders on the ARRAY wire. Intel utilisation estimates only cover readable clients and can be unavailable. No settings schema, metric IDs, serial protocol or HTTP endpoints were changed by the cleanup.
