# Grid Monitor 0.4.0-alpha.6 — Avalonia preview

Experimental shared Windows/Linux desktop UI. The legacy WinForms project remains available and is not replaced on main. Do not run both applications simultaneously: they use the same local settings, HTTP port and serial device.

## Windows
Use the Windows x64 artifact from the Avalonia cross-platform preview Actions workflow. Extract all files and launch GridMonitor.exe. AMD ADLX is preferred on Windows; NVIDIA telemetry falls back to nvidia-smi if installed. Windows Intel telemetry is not implemented yet. Alternatively, in an x64 Visual Studio developer prompt, build the existing native bridge with the root build.ps1, then publish the desktop project:

```powershell
dotnet publish crossplatform/GridMonitor.Desktop.csproj -c Release -r win-x64 --self-contained true -o desktop-out
Copy-Item publish/GridAdlx.dll desktop-out/
```

## Linux
Download the Linux x64 tar.gz from the same workflow, extract to a directory, and run ./GridMonitor from a desktop session (X11 or XWayland as supported by Avalonia). Standard native desktop dependencies must be installed, including libX11, libXrandr, libXi, libXcursor, libICE, libSM and fontconfig. No AMD SDK is needed. The installed GPU driver must expose DRM/sysfs readings or NVIDIA nvidia-smi. Serial port permissions are distro-specific; on Debian/Ubuntu the dialout group is commonly used (log out and back in after a membership change). Do not run the app as root to bypass permissions.

Local build: dotnet publish crossplatform/GridMonitor.Desktop.csproj -c Release -r linux-x64 --self-contained true -o desktop-out

Use ./GridMonitor --probe for a headless snapshot of sensor data, or --self-test for the shared smoke test (writes self-test.txt).

## Features and limits
- Shared Avalonia dashboard, detailed current/min/max sensors, aliases, appearance, serial settings and diagnostics.
- Same Windows ADLX backend, serial protocol and loopback HTTP JSON endpoints as the legacy app.
- Linux reads CPU and RAM from procfs, frequency and k10temp/coretemp CPU temperature from sysfs, mounted disk space via .NET, and AMDGPU metrics via DRM/hwmon. GPU selection uses the largest reported VRAM; its PCI device ID is displayed, not a marketing name. Linux disk activity is not yet implemented; CPU power and voltage remain unavailable. Linux CPU temperature is displayed and published over HTTP; the existing ARRAY packet still uses zero CPU temperature/power/voltage placeholders.
- Tray and startup settings are available in alpha.4. Windows and Linux attempt tray integration; Linux checks the session StatusNotifier host via gdbus before hiding the window. GNOME requires a compatible AppIndicator extension. Startup uses HKCU Run on Windows or XDG autostart on Linux. Apply after moving the executable. Start minimised applies to autostart launches. A per-user file lock prevents concurrent Avalonia instances, and a second launch requests restoration. Older WinForms and pre-alpha.4 builds do not participate in this lock; close them first. Window-position restoration remains pending.
- Hardware mode now requires CPU/RAM only; unavailable GPU fields are zero placeholders on the ARRAY wire, not actual readings. Linux Intel DRM detection and clock telemetry are supported where exposed; integrated GPU dedicated VRAM, utilisation and temperature may be unavailable. NVIDIA uses nvidia-smi on both platforms if installed and accessible. AMD remains supported. GPU selection is automatic; no manual selection yet.
- HTTP port changes take effect after restart. The server is loopback-only.

## Acceptance checks before merging
Both CI packages compile and pass smoke tests; launch both UI builds on actual machines; verify correct readings and GPU capacity, compare HTTP JSON and aliases with the stable Windows build, test serial clock and hardware modes, test disconnect/reconnect, theme and resizing, and confirm clean exit and Defender behavior. CI does not validate physical GPUs, keyboards or the graphical UI. Public binary redistribution requires third-party license review.

## Intel telemetry (alpha.3)
Intel DRM devices without a native busy counter use a best-effort estimate from readable `/proc/*/fdinfo` engine counters. It measures the busiest observed engine over consecutive samples; inaccessible or short-lived clients are omitted, so it is not a device-wide utilisation measurement. The GPU status and dashboard label identify the estimate. No elevated privileges or perf security changes are required. If no comparable counters are readable the result remains unavailable. Unsupported dashboard tiles are hidden unless Show unavailable sensors is checked. Comet Lake PCI ID 8086:9b41 is identified as Intel UHD Graphics.

## Lifecycle validation (alpha.4)
Enable tray and startup options in ARRAY / settings and press Apply. Test minimise, close, tray Open and Exit, second launch, logout/login and Linux SIGTERM. HTTP retries every 15 seconds after a failed bind and Diagnostics displays the error. These features require real desktop testing; hosted CI cannot verify tray availability. Linux filesystem filtering is still pending.

## Alpha.5 desktop refresh
Sidebar navigation, responsive two-column overview at wider sizes, compact hardware cards and grouped settings. Linux uses a PNG tray glyph and queries the session bus with gdbus instead of filtering by desktop name. A registered host does not guarantee that the panel actually displays the icon; launching a second instance restores the window. If no host is found the app stays accessible through normal window controls. Install/enable a compatible AppIndicator extension only if needed. No new managed dependencies. Tray and layout need physical desktop testing.

## Alpha.6 settings layout
Settings now shares the overview responsive card arrangement: two columns at window widths of 980 logical pixels or more, one column below. Keyboard display and Desktop & startup occupy the first row; Local integrations and Sensor aliases occupy the second. Apply, Exit and feedback remain visible in a fixed bottom bar. Tray and monitoring behavior are unchanged. Test resizing and saving settings on both desktop platforms.

## Official release packages
Use the [Releases page](https://github.com/Riisko/Grid-650-HW-Monitor/releases) for versioned Windows and Linux packages and SHA256SUMS.txt. The Cross-platform release workflow builds both Avalonia targets from an existing version tag and attaches the assets to that release, creating a draft if needed. Preview builds remain available through Actions. See the [Code signing policy](../docs/CODE-SIGNING.md) for signing status and maintainer setup.
