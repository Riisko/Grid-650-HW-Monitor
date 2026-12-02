// SPDX-License-Identifier: MPL-2.0
using System.Reflection;
namespace GridMonitor;
static class AppVersion {
    public static string Display { get; } =
        (typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(AppVersion).Assembly.GetName().Version?.ToString() ?? "unknown").Split('+')[0];
}
