// SPDX-License-Identifier: MPL-2.0
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
namespace GridMonitor;

sealed class VendorGpu {
    readonly IntelTelemetry intel=new();
    string? nvidiaName;
    DateTime nextNvidia;
    double?[]? nv;
    static string? Read(string p){try{return File.ReadAllText(p).Trim();}catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}}
    static double? Num(string? s)=>double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out var x)&&double.IsFinite(x)&&x>=0?x:null;
    static double? N(string p)=>Num(Read(p));
    static string[] Dirs(string p,string pattern="*"){try{return Directory.GetDirectories(p,pattern);}catch(IOException){return [];}catch(UnauthorizedAccessException){return [];}}
    static double? First(params double?[] a)=>a.FirstOrDefault(x=>x.HasValue);
    void ReadNvidia(){
        if(DateTime.UtcNow<nextNvidia)return;nextNvidia=DateTime.UtcNow.AddSeconds(3);nv=null;nvidiaName=null;
        try{
            using var p=new Process{StartInfo=new ProcessStartInfo("nvidia-smi","--query-gpu=name,utilization.gpu,temperature.gpu,memory.used,memory.total,clocks.gr,power.draw,fan.speed --format=csv,noheader,nounits"){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true}};
            if(!p.Start())return;
            var output=p.StandardOutput.ReadToEndAsync();var err=p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(1500)){try{p.Kill();}catch{}return;}
            if(p.ExitCode!=0||!output.IsCompletedSuccessfully)return;
            var rows=output.Result.Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Split(',').Select(s=>s.Trim()).ToArray()).Where(a=>a.Length==8).OrderByDescending(a=>Num(a[4])??0).ToArray();
            if(rows.Length==0)return;nvidiaName=rows[0][0];nv=rows[0].Skip(1).Select(Num).ToArray();
        }catch(Exception e) when(e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException){}
    }
    static Sample Result(string name,string status,double? busy,double? temp,double? hot,double? used,double? total,double? clock,double? power,double? fan,double? board=null,double? chip=null,double? fanPercent=null){
        var r=new List<Reading>();
        void Add(string k,string g,string n,string unit,double? v)=>r.Add(new(k,name,g,n,unit,v is double x&&double.IsFinite(x)?x:null));
        Add("gpu","Load","GPU Utilization","%",busy);Add("gpu_temp","Temperatures","GPU Temperature","°C",temp);Add("gpu_hotspot","Temperatures","GPU Hotspot","°C",hot);
        Add("vram","Load","GPU Memory","%",used is double u&&total is double t?MonitorCore.VramPercent(u,t):null);
        Add("vram_used","Data","GPU Memory Used","GB",used/1024);Add("vram_total","Data","GPU Memory Total","GB",total/1024);
        Add("gpu_clock","Clocks","GPU Clock","MHz",clock);Add("gpu_power","Powers","GPU Power","W",power);Add("gpu_fan","Fans","GPU Fan","RPM",fan);Add("gpu_board_power","Powers","GPU Board Power","W",board);Add("gpu_chip_power","Powers","GPU Chip Power","W",chip);
        if(fanPercent.HasValue)Add("gpu_fan_percent","Load","GPU Fan Speed","%",fanPercent);
        return new(DateTimeOffset.Now,r.ToArray(),status);
    }
    Sample Nvidia()=>Result(nvidiaName??"NVIDIA GPU","NVIDIA SMI connected",nv![0],nv[1],null,nv[2],nv[3],nv[4],nv[5],null,fanPercent:nv[6]);
    public Sample PollLinux(string sys="/sys"){
        var cards=Dirs(Path.Combine(sys,"class/drm"),"card*").Where(p=>Regex.IsMatch(Path.GetFileName(p),@"^card\d+$")).Select(p=>(card:p,dev:Path.Combine(p,"device"))).Where(x=>Read(Path.Combine(x.dev,"vendor")) is "0x1002" or "0x8086" or "0x10de").OrderByDescending(x=>N(Path.Combine(x.dev,"mem_info_vram_total"))??0).ToArray();
        // Prefer a supported discrete AMD adapter, then NVIDIA, then Intel or remaining DRM device.
        var amd=cards.FirstOrDefault(x=>Read(Path.Combine(x.dev,"vendor"))=="0x1002"&&(N(Path.Combine(x.dev,"mem_info_vram_total"))??0)>0);
        if(amd.dev==null&&cards.Any(x=>Read(Path.Combine(x.dev,"vendor"))=="0x10de")){ReadNvidia();if(nv!=null)return Nvidia();}
        var selected=amd.dev!=null?amd:cards.FirstOrDefault();
        if(selected.dev==null)return Result("GPU","GPU not detected",null,null,null,null,null,null,null,null);
        var (card,dev)=selected;var vendor=Read(Path.Combine(dev,"vendor"));var id=Read(Path.Combine(dev,"device"))??"";
        var name=(vendor=="0x8086"?"Intel GPU":vendor=="0x1002"?"AMD GPU":"NVIDIA GPU")+" "+id;
        var hw=Dirs(Path.Combine(dev,"hwmon")).FirstOrDefault();
        double? D(string n)=>N(Path.Combine(dev,n));double? H(string n)=>hw==null?null:N(Path.Combine(hw,n));
        var busy=D("gpu_busy_percent"); bool estimated=false;var clock=H("freq1_input")/1000000;
        if(vendor=="0x8086"){
            if(id.Equals("0x9b41",StringComparison.OrdinalIgnoreCase))name="Intel UHD Graphics (Comet Lake)";
            if(!busy.HasValue){
                try{var pci=Path.GetFileName(Directory.ResolveLinkTarget(dev,true)?.FullName??"");if(!string.IsNullOrEmpty(pci)){busy=intel.Poll(pci);estimated=busy.HasValue;}}catch(IOException){}catch(UnauthorizedAccessException){}
            }
            clock=First(N(Path.Combine(card,"gt_act_freq_mhz")),N(Path.Combine(card,"gt_cur_freq_mhz")),N(Path.Combine(dev,"gt_act_freq_mhz")),N(Path.Combine(dev,"gt_cur_freq_mhz")),N(Path.Combine(card,"gt/gt0/rps_act_freq_mhz")),N(Path.Combine(dev,"tile0/gt0/freq0/act_freq")),clock);
        }
        var used=D("mem_info_vram_used")/1048576;var total=D("mem_info_vram_total")/1048576;
        var temp=H("temp1_input")/1000;var hot=vendor=="0x1002"?H("temp2_input")/1000:null;var power=First(H("power1_average"),H("power1_input"))/1000000;var fan=H("fan1_input");
        var available=new[]{busy,clock,temp,total,power}.Any(x=>x.HasValue);
        return Result(name,estimated?"Intel GPU: readable-client utilisation estimate":available?(busy.HasValue?"GPU connected":"GPU detected (partial telemetry)"):"GPU detected (telemetry unavailable)",busy,temp,hot,used,total,clock,power,fan);
    }
    public Sample? PollWindowsNvidia(){ReadNvidia();return nv!=null?Nvidia():null;}
}
