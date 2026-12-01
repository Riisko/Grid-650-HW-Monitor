// SPDX-License-Identifier: MPL-2.0
using System.Globalization;
using System.Text.RegularExpressions;
namespace GridMonitor;

sealed class LinuxMonitor : IDisposable {
    readonly string proc, sys;
    long previousTotal, previousIdle;
    bool primed;
    string? adapter;
    public LinuxMonitor(string proc="/proc", string sys="/sys"){this.proc=proc;this.sys=sys;}
    static string? Read(string p){try{return File.ReadAllText(p).Trim();}catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}}
    static double? Number(string p)=>double.TryParse(Read(p),NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n)?n:null;
    static string[] Dirs(string p,string pattern="*"){try{return Directory.GetDirectories(p,pattern);}catch(IOException){return [];}catch(UnauthorizedAccessException){return [];}}
    static string[] Words(string s)=>s.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
    string CpuName()=>Read(Path.Combine(proc,"cpuinfo"))?.Split('\n').FirstOrDefault(s=>s.StartsWith("model name"))?.Split(':',2).Last().Trim()??"CPU";
    string? FindGpu()=>Dirs(Path.Combine(sys,"class/drm"),"card*").Where(p=>Regex.IsMatch(Path.GetFileName(p),@"^card\d+$")).Select(p=>Path.Combine(p,"device")).Where(p=>Read(Path.Combine(p,"vendor"))=="0x1002"&&File.Exists(Path.Combine(p,"gpu_busy_percent"))).OrderByDescending(p=>Number(Path.Combine(p,"mem_info_vram_total"))??0).ThenBy(p=>p).FirstOrDefault();
    public Sample Poll(){
        var readings=new List<Reading>();
        void Add(string k,string h,string g,string n,string u,double? v)=>readings.Add(new(k,h,g,n,u,v is double x&&double.IsFinite(x)?x:null));
        var cpu=CpuName(); double? load=null;
        var line=Read(Path.Combine(proc,"stat"))?.Split('\n').FirstOrDefault();
        if(line!=null){var a=Words(line).Skip(1).Take(8).Select(x=>long.TryParse(x,out var v)?v:0).ToArray();if(a.Length>=4){long total=a.Sum(),idle=a[3]+(a.Length>4?a[4]:0);if(primed&&total>previousTotal&&idle>=previousIdle)load=Math.Clamp(100d*(1-(idle-previousIdle)/(double)(total-previousTotal)),0,100);previousTotal=total;previousIdle=idle;primed=true;}}
        Add("cpu",cpu,"Load","CPU Total","%",load);
        var clocks=Dirs(Path.Combine(sys,"devices/system/cpu"),"cpu*").Select(p=>Number(Path.Combine(p,"cpufreq/scaling_cur_freq"))).OfType<double>().ToArray();
        Add("cpu_clock",cpu,"Clocks","CPU Clock","MHz",clocks.Length>0?clocks.Average()/1000:null);
        var hw=Dirs(Path.Combine(sys,"class/hwmon")).FirstOrDefault(p=>Read(Path.Combine(p,"name"))=="k10temp");
        Add("cpu_temp",cpu,"Temperatures","CPU Temperature","°C",hw==null?null:Number(Path.Combine(hw,"temp1_input"))/1000);
        var mem=new Dictionary<string,double>();
        foreach(var l in (Read(Path.Combine(proc,"meminfo"))??"").Split('\n')){var w=Words(l);if(w.Length>=2&&double.TryParse(w[1],NumberStyles.Float,CultureInfo.InvariantCulture,out var x))mem[w[0].TrimEnd(':')]=x;}
        double? totalRam=mem.TryGetValue("MemTotal",out var mt)&&mt>0?mt:null;
        double? used=totalRam.HasValue&&mem.TryGetValue("MemAvailable",out var ma)?Math.Clamp(totalRam.Value-ma,0,totalRam.Value):null;
        Add("ram","Generic Memory","Load","Memory","%",used/totalRam*100);Add("ram_used","Generic Memory","Data","Used Memory","GB",used/1048576);Add("ram_total","Generic Memory","Data","Total Memory","GB",totalRam/1048576);
        foreach(var d in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed).OrderBy(d=>d.Name)){try{if(!d.IsReady||d.TotalSize<=0)continue;Add("disk_"+d.Name,d.Name,"Load","Used Space","%",100d*(d.TotalSize-d.TotalFreeSpace)/d.TotalSize);}catch(IOException){}catch(UnauthorizedAccessException){}}
        Add("disk_activity","Physical disks","Load","Disk Activity","%",null);
        adapter=FindGpu();var gpu=adapter==null?"AMD GPU": "AMD GPU "+(Read(Path.Combine(adapter,"device"))??Path.GetFileName(Path.GetDirectoryName(adapter)));
        string? sensor=adapter==null?null:Dirs(Path.Combine(adapter,"hwmon")).FirstOrDefault(p=>Read(Path.Combine(p,"name"))=="amdgpu");
        double? Dev(string name)=>adapter==null?null:Number(Path.Combine(adapter,name));
        double? Hw(string name)=>sensor==null?null:Number(Path.Combine(sensor,name));
        var vram=Dev("mem_info_vram_used");var cap=Dev("mem_info_vram_total");var busy=Dev("gpu_busy_percent");var power=Hw("power1_average")/1000000;
        Add("gpu",gpu,"Load","GPU Utilization","%",busy);Add("gpu_temp",gpu,"Temperatures","GPU Temperature","°C",Hw("temp1_input")/1000);Add("gpu_hotspot",gpu,"Temperatures","GPU Hotspot","°C",Hw("temp2_input")/1000);
        Add("vram",gpu,"Load","GPU Memory","%",vram is double u&&cap is double c?MonitorCore.VramPercent(u,c):null);Add("vram_used",gpu,"Data","GPU Memory Used","GB",vram/1073741824);Add("vram_total",gpu,"Data","GPU Memory Total","GB",cap/1073741824);
        Add("gpu_clock",gpu,"Clocks","GPU Clock","MHz",Hw("freq1_input")/1000000);Add("gpu_power",gpu,"Powers","GPU Power (SoC)","W",power);Add("gpu_fan",gpu,"Fans","GPU Fan","RPM",Hw("fan1_input"));Add("gpu_board_power",gpu,"Powers","GPU Board Power","W",null);Add("gpu_chip_power",gpu,"Powers","GPU Chip Power","W",null);
        return new(DateTimeOffset.Now,readings.ToArray(),busy.HasValue?"AMDGPU connected":"AMDGPU unavailable");
    }
    public void Dispose(){}
}
