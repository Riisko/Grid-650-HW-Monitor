// SPDX-License-Identifier: MPL-2.0
using System.Runtime.InteropServices;
using Microsoft.Win32;
namespace GridMonitor;

sealed class InstanceGuard:IDisposable {
    readonly FileStream stream;
    readonly string signal;
    InstanceGuard(FileStream stream,string signal){this.stream=stream;this.signal=signal;}
    public static InstanceGuard? Acquire(){
        var dir=Path.GetDirectoryName(Settings.PathName)!;Directory.CreateDirectory(dir);
        var signal=Path.Combine(dir,"activate.request");
        FileStream? stream=null;
        try{
            stream=new FileStream(Path.Combine(dir,"desktop.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.ReadWrite);
            stream.Lock(0,1);
        }catch(IOException){stream?.Dispose();try{File.WriteAllText(signal,"show");}catch(IOException){}return null;}
        try{File.Delete(signal);}catch(IOException){}
        return new InstanceGuard(stream,signal);
    }
    public bool TakeActivation(){try{if(!File.Exists(signal))return false;File.Delete(signal);return true;}catch(IOException){return false;}}
    public void Dispose(){stream.Dispose();}
}
static class StartupRegistration {
    static string DesktopPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"autostart","gridmonitor.desktop");
    public static void Set(bool enabled){
        var exe=Environment.ProcessPath??throw new InvalidOperationException("Executable path unavailable");
        if(Path.GetFileNameWithoutExtension(exe).Equals("dotnet",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Use a published executable for autostart");
        if(OperatingSystem.IsWindows()){
            using var k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if(enabled)k.SetValue("GridMonitor",$"\"{exe}\" --autostart");else k.DeleteValue("GridMonitor",false);
        }else if(OperatingSystem.IsLinux()){
            if(!enabled){File.Delete(DesktopPath);return;}
            if(exe.Contains('\n')||exe.Contains('\r'))throw new InvalidOperationException("Invalid executable path");
            Directory.CreateDirectory(Path.GetDirectoryName(DesktopPath)!);
            var escaped=exe.Replace("\\","\\\\").Replace("\"","\\\"").Replace("`","\\`").Replace("$","\\$").Replace("%","%%");
            // Desktop entry string escaping is applied before Exec quoting.
            escaped=escaped.Replace("\\","\\\\");
            File.WriteAllText(DesktopPath,"[Desktop Entry]\nType=Application\nName=Grid Monitor\nExec=\""+escaped+"\" --autostart\nTerminal=false\n");
        }
    }
}
