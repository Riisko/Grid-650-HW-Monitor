// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Globalization;
using System.IO.Ports;
namespace GridMonitor;
record Reading(string Key,string Hardware,string Group,string Name,string Unit,double? Value);
record Sample(DateTimeOffset Timestamp, Reading[] Readings, string GpuStatus) {
    public double? Get(string key)=>Readings.FirstOrDefault(x=>x.Key==key)?.Value;
}
sealed class MonitorCore : IDisposable {
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [StructLayout(LayoutKind.Sequential)] struct Memory { public uint Size,Load; public ulong Total,Available,PageTotal,PageAvailable,VirtualTotal,VirtualAvailable,Extended; }
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool GlobalMemoryStatusEx(ref Memory m);
    [DllImport("powrprof.dll")] static extern uint CallNtPowerInformation(int level, IntPtr input,uint inputSize,[Out] byte[] output,uint outputSize);
    [DllImport("GridAdlx.dll",CallingConvention=CallingConvention.Cdecl)] static extern int gm_init();
    [DllImport("GridAdlx.dll",CallingConvention=CallingConvention.Cdecl)] static extern int gm_read([Out] double[] values,int count);
    [DllImport("GridAdlx.dll",CallingConvention=CallingConvention.Cdecl)] static extern void gm_close();
    [DllImport("GridAdlx.dll",CallingConvention=CallingConvention.Cdecl)] static extern int gm_info([Out] byte[] name,int capacity,out double memoryMB);
    static string CpuName(){try{return (Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString",null) as string)?.Trim() is string n && n.Length>0?n:"CPU";}catch{return "CPU";}}
    readonly string cpu=CpuName(); string gpu="AMD GPU"; double totalVramMB=double.NaN;
    internal static double? VramPercent(double used,double total)=>double.IsFinite(used)&&used>=0&&double.IsFinite(total)&&total>0?100*used/total:null;
    long lastIdle,lastTotal; bool cpuPrimed, gpuReady; DateTime retry; string gpuStatus="Not initialized";
    PerformanceCounter? diskCounter;
    readonly PawnCpuSensors pawnCpu=new();
    readonly double? configuredMemoryRate=MemorySpeed.Windows();
    public Sample Poll(){
        var r=new List<Reading>();
        void Add(string key,string hw,string group,string name,string unit,double? val)=>r.Add(new(key,hw,group,name,unit,val is double d && double.IsFinite(d)?d:null));
        double? load=null;
        if(GetSystemTimes(out var idle,out var kernel,out var user)) { long total=kernel+user; if(cpuPrimed && total>lastTotal) load=Math.Clamp(100d*(1d-(idle-lastIdle)/(double)(total-lastTotal)),0,100); lastIdle=idle;lastTotal=total;cpuPrimed=true; }
        Add("cpu",cpu,"Load","CPU Total","%",load);
        double? clock=null; try { var b=new byte[Environment.ProcessorCount*24]; if(CallNtPowerInformation(11,IntPtr.Zero,0,b,(uint)b.Length)==0) clock=Enumerable.Range(0,Environment.ProcessorCount).Average(i=>(double)BitConverter.ToUInt32(b,i*24+8)); } catch { }
        Add("cpu_clock",cpu,"Clocks","CPU Clock","MHz",clock);
        var native=pawnCpu.Poll();
        var extra=native.temperature.HasValue&&native.power.HasValue&&native.ramClock.HasValue?(temperature:(double?)null,power:(double?)null,ramClock:(double?)null):WindowsCpuSensors.Read();
        Add("cpu_temp",cpu,"Temperatures",native.temperature.HasValue?"CPU Temperature (PawnIO)":"CPU Temperature (HWiNFO)","°C",native.temperature??extra.temperature);
        Add("cpu_power",cpu,"Powers",native.power.HasValue?"CPU Package Power (PawnIO)":"CPU Package Power (HWiNFO)","W",native.power??extra.power);
        Add("ram_speed","Generic Memory","Clocks","Configured Memory Speed","MT/s",configuredMemoryRate);
        Add("ram_clock","Generic Memory","Clocks",native.ramClock.HasValue?"Memory Clock (PawnIO)":"Memory Clock (HWiNFO)","MHz",native.ramClock??extra.ramClock);
        var m=new Memory{Size=(uint)Marshal.SizeOf<Memory>()}; bool ok=GlobalMemoryStatusEx(ref m)&&m.Total>0;
        Add("ram","Generic Memory","Load","Memory","%",ok?100d*(m.Total-m.Available)/m.Total:null);
        Add("ram_used","Generic Memory","Data","Used Memory","GB",ok?(m.Total-m.Available)/1073741824d:null);
        Add("ram_total","Generic Memory","Data","Total Memory","GB",ok?m.Total/1073741824d:null);
        foreach(var drive in DriveInfo.GetDrives().Where(x=>x.DriveType==DriveType.Fixed).OrderBy(x=>x.Name)) { try { if(!drive.IsReady||drive.TotalSize==0)continue; string letter=drive.Name[..1]; Add("disk_"+letter,drive.Name,"Load","Used Space","%",100d*(drive.TotalSize-drive.TotalFreeSpace)/drive.TotalSize); }catch(IOException){}catch(UnauthorizedAccessException){} }
        double? activity=null; try { if(diskCounter==null) {diskCounter=new PerformanceCounter("PhysicalDisk","% Idle Time","_Total",true);diskCounter.NextValue();} else activity=Math.Clamp(100d-diskCounter.NextValue(),0,100); } catch {diskCounter?.Dispose();diskCounter=null;}
        Add("disk_activity","Physical disks","Load","Disk Activity","%",activity);
        var v=Enumerable.Repeat(double.NaN,8).ToArray();
        try { if(!gpuReady && DateTime.UtcNow>=retry) { retry=DateTime.UtcNow.AddSeconds(15); int code=gm_init();gpuReady=code==0;gpuStatus=gpuReady?"ADLX connected":$"ADLX initialization error {code}";
                gpu="AMD GPU";totalVramMB=double.NaN;
                if(gpuReady){var name=new byte[512];if(gm_info(name,name.Length,out var mb)==0){int end=Array.IndexOf(name,(byte)0);string model=System.Text.Encoding.UTF8.GetString(name,0,end<0?name.Length:end).Trim();if(model.Length>0)gpu=model;totalVramMB=mb;}} }
            if(gpuReady){int code=gm_read(v,v.Length);if(code!=0){gpuStatus=$"ADLX read error {code}";gpuReady=false;gm_close();Array.Fill(v,double.NaN);}}
        }catch(Exception e) when(e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException){gpuStatus=e.GetType().Name+": build GridAdlx.dll";gpuReady=false;gpu="AMD GPU";totalVramMB=double.NaN;retry=DateTime.UtcNow.AddSeconds(15);}
        Add("gpu",gpu,"Load","GPU Utilization","%",v[0]); Add("gpu_temp",gpu,"Temperatures","GPU Temperature","°C",v[1]); Add("gpu_hotspot",gpu,"Temperatures","GPU Hotspot","°C",v[2]);
        Add("vram",gpu,"Load","GPU Memory","%",VramPercent(v[3],totalVramMB)); Add("vram_used",gpu,"Data","GPU Memory Used","GB",v[3]/1024); Add("vram_total",gpu,"Data","GPU Memory Total","GB",totalVramMB/1024);
        Add("gpu_clock",gpu,"Clocks","GPU Clock","MHz",v[4]); Add("gpu_power",gpu,"Powers",double.IsFinite(v[5])?"GPU Power":"GPU Power (Board)","W",double.IsFinite(v[5])?v[5]:v[7]); Add("gpu_fan",gpu,"Fans","GPU Fan","RPM",v[6]); Add("gpu_board_power",gpu,"Powers","GPU Board Power","W",v[7]); Add("gpu_chip_power",gpu,"Powers","GPU Chip Power","W",v[5]);
        return new(DateTimeOffset.Now,r.ToArray(),gpuStatus);
    }
    public void Dispose(){pawnCpu.Dispose();diskCounter?.Dispose();try{gm_close();}catch(Exception e) when(e is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException){}}
}
static class ArrayProtocol {
    static string N(double? v)=>Math.Round(v??0,MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture);
    public static string Clock(DateTime t,bool legacy)=>"t"+t.ToString(legacy?"yyyy,MM,dd,HH,mm,ss,fff,":"yyyy,MM,dd,HH,mm,ss,",CultureInfo.InvariantCulture)+"m";
    public static string Text(string t)=>"c"+new string(t.ToUpperInvariant().Where(c=>c>=32&&c<=95).Take(11).ToArray())+"w";
    public static string Hardware(Sample s,bool fahrenheit){var temp=s.Get("gpu_temp");return "h"+string.Join(",",new[]{N(s.Get("cpu")),"0","0","0",N(s.Get("ram")),N(s.Get("gpu")),N(temp),N(temp*1.8+32),N(s.Get("vram")),fahrenheit?"1":"0","0",N(s.Get("cpu_clock")),N(s.Get("gpu_clock"))})+"e";}
}
