// SPDX-License-Identifier: MPL-2.0
using System.Globalization;
using System.Text.RegularExpressions;
namespace GridMonitor;

sealed class LinuxMonitor : IDisposable {
    readonly string proc, sys;
    readonly VendorGpu gpuBackend=new();
    readonly LinuxCpuPower cpuPower=new();
    readonly double? memoryRate;
    long previousTotal, previousIdle;
    bool primed;
    public LinuxMonitor(string proc="/proc", string sys="/sys"){this.proc=proc;this.sys=sys;memoryRate=MemorySpeed.Linux(sys);}
    static string? Read(string p){try{return File.ReadAllText(p).Trim();}catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}}
    static double? Number(string p)=>double.TryParse(Read(p),NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n)?n:null;
    static string[] Dirs(string p,string pattern="*"){try{return Directory.GetDirectories(p,pattern);}catch(IOException){return [];}catch(UnauthorizedAccessException){return [];}}
    static string[] Words(string s)=>s.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
    string CpuName()=>Read(Path.Combine(proc,"cpuinfo"))?.Split('\n').FirstOrDefault(s=>s.StartsWith("model name"))?.Split(':',2).Last().Trim()??"CPU";
    public Sample Poll(){
        var readings=new List<Reading>();
        void Add(string k,string h,string g,string n,string u,double? v)=>readings.Add(new(k,h,g,n,u,v is double x&&double.IsFinite(x)?x:null));
        var cpu=CpuName(); double? load=null;
        var line=Read(Path.Combine(proc,"stat"))?.Split('\n').FirstOrDefault();
        if(line!=null){var a=Words(line).Skip(1).Take(8).Select(x=>long.TryParse(x,out var v)?v:0).ToArray();if(a.Length>=4){long total=a.Sum(),idle=a[3]+(a.Length>4?a[4]:0);if(primed&&total>previousTotal&&idle>=previousIdle)load=Math.Clamp(100d*(1-(idle-previousIdle)/(double)(total-previousTotal)),0,100);previousTotal=total;previousIdle=idle;primed=true;}}
        Add("cpu",cpu,"Load","CPU Total","%",load);
        var clocks=Dirs(Path.Combine(sys,"devices/system/cpu"),"cpu*").Select(p=>Number(Path.Combine(p,"cpufreq/scaling_cur_freq"))).OfType<double>().ToArray();
        Add("cpu_clock",cpu,"Clocks","CPU Clock","MHz",clocks.Length>0?clocks.Average()/1000:null);
        var hw=Dirs(Path.Combine(sys,"class/hwmon")).Where(p=>Read(Path.Combine(p,"name")) is "k10temp" or "coretemp" or "zenpower").ToArray();
        var temps=hw.SelectMany(p=>Directory.GetFiles(p,"temp*_input")).Select(p=>(path:p,label:Read(p.Replace("_input","_label"))??"")).ToArray();
        var preferred=temps.Where(t=>t.label.StartsWith("Package id")||t.label=="Tdie").ToArray();
        if(preferred.Length==0)preferred=temps;
        Add("cpu_temp",cpu,"Temperatures","CPU Temperature","°C",preferred.Select(t=>Number(t.path)/1000).Where(t=>t.HasValue).DefaultIfEmpty(null).Max());
        Add("cpu_power",cpu,"Powers","CPU Package Power (RAPL)","W",cpuPower.Poll(sys));
        Add("ram_speed","Generic Memory","Clocks","Configured Memory Speed","MT/s",memoryRate);
        Add("ram_clock","Generic Memory","Clocks","Memory Clock","MHz",null);
        var mem=new Dictionary<string,double>();
        foreach(var l in (Read(Path.Combine(proc,"meminfo"))??"").Split('\n')){var w=Words(l);if(w.Length>=2&&double.TryParse(w[1],NumberStyles.Float,CultureInfo.InvariantCulture,out var x))mem[w[0].TrimEnd(':')]=x;}
        double? totalRam=mem.TryGetValue("MemTotal",out var mt)&&mt>0?mt:null;
        double? used=totalRam.HasValue&&mem.TryGetValue("MemAvailable",out var ma)?Math.Clamp(totalRam.Value-ma,0,totalRam.Value):null;
        Add("ram","Generic Memory","Load","Memory","%",used/totalRam*100);Add("ram_used","Generic Memory","Data","Used Memory","GB",used/1048576);Add("ram_total","Generic Memory","Data","Total Memory","GB",totalRam/1048576);
        foreach(var d in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed).OrderBy(d=>d.Name)){try{if(!d.IsReady||d.TotalSize<=0)continue;Add("disk_"+d.Name,d.Name,"Load","Used Space","%",100d*(d.TotalSize-d.TotalFreeSpace)/d.TotalSize);}catch(IOException){}catch(UnauthorizedAccessException){}}
        Add("disk_activity","Physical disks","Load","Disk Activity","%",null);
        var gpu=gpuBackend.PollLinux(sys);
        readings.AddRange(gpu.Readings);
        return new(DateTimeOffset.Now,readings.ToArray(),gpu.GpuStatus);
    }
    public void Dispose(){}
}
