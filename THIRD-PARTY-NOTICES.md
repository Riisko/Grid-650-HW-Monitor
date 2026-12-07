# Third-party components

- [AMD ADLX SDK](https://github.com/GPUOpen-LibrariesAndSDKs/ADLX): obtained separately for native bridge builds; subject to AMD's accompanying license. The SDK is not included in this repository. Review its terms and include applicable notices before distributing compiled binaries.
- [.NET](https://github.com/dotnet/runtime), [ASP.NET Core](https://github.com/dotnet/aspnetcore), and [System.IO.Ports / System.Diagnostics.PerformanceCounter](https://github.com/dotnet/runtime): Microsoft open-source components, generally MIT licensed. NuGet and runtime files are restored during builds; preserve their supplied notices in binary distributions.
- [Avalonia UI](https://github.com/AvaloniaUI/Avalonia), MIT licensed; preserve supplied notices and review transitive dependencies.
- [LibreHardwareMonitorLib 0.9.6](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/v0.9.6), MPL-2.0; used for CPU monitoring, with upstream license and notices to be retained. [PawnIO](https://pawnio.eu/) is a separately installed third-party kernel driver; no driver installer is redistributed by Grid Monitor. LibreHardwareMonitor includes separately licensed components; consult its upstream notices and the licenses for its bundled PawnIO modules before distributing binaries.
- Open Hardware Monitor is referenced for HTTP compatibility only; its original binaries are not bundled. The Grid 650 ARRAY protocol is implemented from the keyboard documentation.

This source notice is not a complete binary redistribution audit.
