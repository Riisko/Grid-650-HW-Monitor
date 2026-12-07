// SPDX-License-Identifier: MPL-2.0
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32;
namespace GridMonitor;

sealed class PawnCpuSensors : IDisposable {
    Computer? computer;
    DateTime retry;
    bool primed;
    public string Status {get;private set;}="Not initialized";
    public (double? temperature,double? power,double? ramClock) Poll(){
        if(!OperatingSystem.IsWindows())return (null,null,null);
        try {
            if(computer==null){
                if(DateTime.UtcNow<retry)return (null,null,null);
                retry=DateTime.UtcNow.AddSeconds(30);
                using var driver=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");
                if(driver==null){Status="PawnIO not installed";return (null,null,null);}
                computer=new Computer{IsCpuEnabled=true};
                computer.Open();
                primed=false;
            }
            var packages=computer.Hardware.Where(h=>h.HardwareType==HardwareType.Cpu).ToArray();
            foreach(var h in packages)h.Update();
            double? Pick(IHardware h,SensorType type,double min,double max,params string[] names){
                foreach(var name in names){
                    var matches=h.Sensors.Where(s=>s.SensorType==type&&s.Name.Equals(name,StringComparison.OrdinalIgnoreCase)&&s.Value.HasValue).ToArray();
                    if(matches.Length==1&&matches[0].Value is float v&&float.IsFinite(v)&&v>=min&&v<=max)return v;
                }
                return null;
            }
            var temps=packages.Select(h=>Pick(h,SensorType.Temperature,1,150,"Core (Tdie)","Core (Tctl/Tdie)","CPU Package")).ToArray();
            var powers=packages.Select(h=>Pick(h,SensorType.Power,0.01,2000,"Package","CPU Package")).ToArray();
            var clocks=packages.Select(h=>Pick(h,SensorType.Clock,1,50000,"Memory Clock","DRAM Clock","MCLK")).OfType<double>().Distinct().ToArray();
            double? temp=temps.Length>0&&temps.All(v=>v.HasValue)?temps.Max():null;
            double? power=primed&&powers.Length>0&&powers.All(v=>v.HasValue)?powers.Sum():null;
            primed=true;
            Status=temp.HasValue||power.HasValue?"PawnIO CPU telemetry available":"PawnIO CPU sensors unavailable (check installation and permissions)";
            return (temp,power,clocks.Length==1?clocks[0]:null);
        }catch(Exception e){
            Status="PawnIO: "+e.GetType().Name;
            Log.Write(Status+": "+e.Message);
            Dispose();
            retry=DateTime.UtcNow.AddSeconds(30);
            return (null,null,null);
        }
    }
    public void Dispose(){try{computer?.Close();}catch{}computer=null;primed=false;}
}
