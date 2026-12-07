# Changelog

## 0.4.5 — CPU and memory telemetry
- Configured RAM transfer rate from SMBIOS on Windows and readable Linux firmware tables.
- Optional Windows HWiNFO gadget registry integration for CPU temperature, package power and memory clock.
- Linux package power from readable RAPL energy counters; dashboard and API integration.
- Optional signed PawnIO driver installed separately, using LibreHardwareMonitorLib 0.9.6 for CPU telemetry. HWiNFO remains a fallback.
- No automatic driver installation or ARRAY packet changes.

## 0.4.0 — Cross-platform release
- Avalonia is the sole desktop UI for Windows and Linux; retire legacy WinForms project.
- Responsive overview/settings, supported-only sensors, multi-vendor telemetry, tray and startup.
- Consolidate source under src/, split native ADLX and desktop builds, use shared Windows/Linux CI.
- Versioned portable releases with checksums and optional SignPath integration (approval pending).
- Preserve settings, HTTP and ARRAY protocol; cleanup CI validation pending.

## 0.3.1 — Community preview
- Discover AMD GPU model and VRAM capacity through ADLX; prefer discrete adapters, then larger capacity.
- Read CPU model from Windows; dynamic dashboard titles.
- Retain existing sensor keys, aliases, serial packet and HTTP structure.
- MPL-2.0 source notices and repository documentation.
- Windows compilation and hardware validation pending.

## 0.3.0
- Grouped dashboard, themes, status dots, diagnostics and detailed sensors.

## 0.2.0
- Tray lifecycle fixes, board power fallback, alias editor, min/max and logging.

## 0.1.0
- Initial Windows and AMD metrics, ARRAY serial and HTTP interface.
