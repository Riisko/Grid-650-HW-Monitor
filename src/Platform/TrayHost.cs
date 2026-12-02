// SPDX-License-Identifier: MPL-2.0
using System.Diagnostics;
namespace GridMonitor;

static class TrayHost {
    public static bool Available(){
        if(OperatingSystem.IsWindows())return true;
        if(!OperatingSystem.IsLinux())return false;
        // A GNOME extension can provide the same StatusNotifier host as KDE.
        // Query the actual session bus rather than guessing from XDG_CURRENT_DESKTOP.
        try{
            using var p=new Process{StartInfo=new ProcessStartInfo("gdbus"){
                UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true}};
            foreach(var a in new[]{"call","--session","--dest","org.kde.StatusNotifierWatcher","--object-path","/StatusNotifierWatcher","--method","org.freedesktop.DBus.Properties.Get","org.kde.StatusNotifierWatcher","IsStatusNotifierHostRegistered"})p.StartInfo.ArgumentList.Add(a);
            if(!p.Start())return false;
            var output=p.StandardOutput.ReadToEndAsync();var errors=p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(800)){try{p.Kill();}catch{}return false;}
            return p.ExitCode==0&&output.IsCompletedSuccessfully&&output.Result.Contains("true",StringComparison.Ordinal);
        }catch(Exception e) when(e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException){Log.Write("Tray host check: "+e.Message);return false;}
    }
}
