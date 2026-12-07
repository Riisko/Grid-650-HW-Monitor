# Grid Monitor

[![License: MPL-2.0](https://img.shields.io/badge/license-MPL--2.0-blue.svg)](LICENSE)
[![Desktop builds](https://github.com/Riisko/Grid-650-HW-Monitor/actions/workflows/build.yml/badge.svg)](https://github.com/Riisko/Grid-650-HW-Monitor/actions/workflows/build.yml)

A lightweight Windows and Linux hardware monitor with Grid 650 ARRAY keyboard support and a local HTTP API compatible with Stream Deck System Vitals. No additional kernel drivers or cloud service required.

**Avalonia desktop for Windows and Linux.** The alpha.6 desktop was tested by the maintainer on Windows and Bazzite Linux; the 0.4.0 cleanup is pending CI validation.

## Screenshots

Grid Monitor v0.4.0-alpha.6 running on Windows with a Ryzen 9 5900X and Radeon RX 7900 XTX.

### System overview

![Grid Monitor overview with CPU, memory, GPU and storage readings](docs/screenshots/overview.png)

<details>
<summary>Detailed sensors and settings</summary>

### Detailed sensors

![Detailed sensor readings with current, minimum and maximum values](docs/screenshots/sensors.png)

### Settings

![Responsive settings for ARRAY, startup, HTTP and sensor aliases](docs/screenshots/settings.png)

</details>

## Features

- Responsive overview and settings, detailed sensors with minimum/maximum values, light/dark/system appearance.
- CPU load and clock, RAM usage, disk capacity, GPU utilisation, temperature, clock, power, fan and VRAM where the installed driver exposes them.
- ARRAY hardware statistics, clock synchronisation and custom text over serial (115200 baud).
- Read-only local HTTP API, configurable sensor aliases and connection indicators.
- Tray operation, optional startup at login and single-instance activation.

## Hardware support

| Backend | Windows | Linux |
| --- | --- | --- |
| AMD Radeon | ADLX with existing AMD display driver | AMDGPU sysfs/hwmon |
| NVIDIA | nvidia-smi, if available | nvidia-smi, if available |
| Intel graphics | Not implemented | DRM discovery and clock; best-effort readable-client utilisation estimate |
| CPU temperature | Optional HWiNFO gadget integration | coretemp/k10temp where exposed |
| CPU package power | Optional HWiNFO gadget integration | Readable RAPL energy counters |
| RAM configured transfer rate | SMBIOS firmware | SMBIOS when readable |
| RAM live clock | Optional HWiNFO gadget integration | Not implemented |
| Disk activity | Windows counters | Not implemented |

AMD monitoring was tested on Ryzen 9 5900X / Radeon RX 7900 XTX; the Linux UI, CPU temperature and Intel GPU clock were tested on Bazzite with an i7-10610U. NVIDIA and other configurations still need hardware validation. Integrated graphics may not report dedicated VRAM, fan or temperature. Missing readings remain unavailable in the API, rather than fabricated. Some Linux mounts may report misleading capacity (image-based distributions); filesystem filtering remains pending.

## Download and run

Use [Releases](https://github.com/Riisko/Grid-650-HW-Monitor/releases) for published packages when available, or [Avalonia desktop builds](https://github.com/Riisko/Grid-650-HW-Monitor/actions/workflows/build.yml) for CI preview artifacts. Select a successful run and download the Windows x64 or Linux x64 artifact. The Actions artifact is an outer archive containing the actual application package. GitHub's automatic source archives are not executables. The Cross-platform release workflow attaches both desktop packages and SHA-256 checksums to versioned GitHub releases.

- **Windows:** extract the entire application ZIP and launch `GridMonitor.exe`. No .NET SDK or compiler needed for self-contained builds.
- **Linux:** extract the application tar.gz and run `./GridMonitor` in a desktop session. Native desktop libraries are required; see the [desktop guide](docs/BUILDING.md).

Exit older Grid Monitor or OHM instances before starting a new build to free the serial port and HTTP port. Back up your existing settings before testing previews.

## CPU temperature, power and RAM speed

Windows reads configured RAM speed directly from SMBIOS firmware (MT/s, not a live clock). For live CPU temperature, package power and RAM clock, optionally run [HWiNFO](https://www.hwinfo.com/) separately in sensors mode, enable its Gadget feature and report CPU (Tctl/Tdie) or CPU Package, CPU Package Power and Memory Clock in Gadget. Use English sensor labels and Celsius. Grid Monitor reads the current user's gadget registry values; it installs no driver and does not bundle HWiNFO. Check HWiNFO licensing for your use. Registry values can be stale if HWiNFO remains running but stops updating; verify against its Sensors window. Linux package power requires readable package RAPL counters, and configured RAM speed requires readable SMBIOS tables. No privilege changes are performed. Unsupported readings remain unavailable. New API keys are cpu_temp, cpu_power, ram_speed (MT/s) and ram_clock (MHz); the ARRAY packet is unchanged.

## Configuration

Open **Settings** to select a serial port (e.g. COM6 or /dev/ttyACM0), display mode and sensor aliases. Press Apply settings. Serial output is off by default. Missing hardware fields are zero placeholders only in the ARRAY packet; CPU temperature, power and voltage fields are still placeholders on the keyboard.

Enable startup or tray options under Desktop & startup. Linux tray support needs a compatible StatusNotifier host (GNOME may require an AppIndicator extension) and gdbus. On Debian/Ubuntu, serial access may require membership of the device's dialout group. Do not run as root. Apply again after moving the executable so the startup path is updated.

To uninstall, disable startup in Settings, apply, exit the application and remove its extracted directory. Optionally remove its local configuration and logs. Settings live under the per-user LocalApplicationData GridMonitor directory (typically %LOCALAPPDATA% on Windows and ~/.local/share on Linux).

## HTTP / Stream Deck

Default port: 8085, IPv4 loopback only. No external telemetry.

| Endpoint | Description |
| --- | --- |
| http://127.0.0.1:8085/data.json | OHM-compatible sensor tree |
| http://127.0.0.1:8085/api/stats | All readings |
| http://127.0.0.1:8085/api/cpu | Individual reading |

In Settings > Sensor aliases, enter key=name pairs, using the exact names your plugin expects (for example gpu_temp=SD_GPU_TEMP_LHW). HTTP port changes require restart. The server retries a failed bind and Diagnostics displays errors.

## Build from source

See [cross-platform build instructions](docs/BUILDING.md) for .NET 10, AMD ADLX and the platform-specific prerequisites. The sole desktop project is `src/GridMonitor.csproj`. Use `scripts/build.ps1` on Windows or `bash scripts/build.sh` on Linux. Native ADLX compilation is handled separately by `scripts/build-adlx.ps1`.

CI builds and smoke-tests Windows and Linux packages. Hosted runners cannot validate physical GPUs, keyboards or tray behavior. See [Actions](https://github.com/Riisko/Grid-650-HW-Monitor/actions).

## Code signing policy

Current Windows builds are unsigned. Windows may display SmartScreen reputation warnings for downloaded binaries. A warning is not evidence that a file is safe or malicious. Do not disable Defender or SmartScreen. Download only from this repository, verify release checksums when supplied, and check Windows Security protection history for actual malware detections. Report suspected false positives through [Microsoft's file submission portal](https://www.microsoft.com/en-us/wdsi/filesubmission).

Trusted signing is being evaluated; no signing provider or certificate is currently configured. See the [proposed code signing policy and SignPath onboarding guide](docs/CODE-SIGNING.md) and [Microsoft's signing guidance](https://learn.microsoft.com/windows/apps/package-and-deploy/code-signing-options).

## License and contributing

[MPL-2.0](LICENSE) · [Contributing](CONTRIBUTING.md) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Changelog](CHANGELOG.md)

Third-party components retain their own licenses. Binary redistribution terms and notices must be reviewed before public distribution. No original Open Hardware Monitor binaries are bundled.
