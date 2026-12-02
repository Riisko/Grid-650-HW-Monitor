#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
dotnet publish "$root/src/GridMonitor.csproj" -c Release -r linux-x64 --self-contained true -o "$root/desktop-out"
echo "Build complete: $root/desktop-out/GridMonitor"
