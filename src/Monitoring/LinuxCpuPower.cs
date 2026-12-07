// SPDX-License-Identifier: MPL-2.0
using System.Diagnostics;
using System.Globalization;
namespace GridMonitor;

sealed class LinuxCpuPower {
    readonly Dictionary<string,(double energy,long tick)> previous=new();
    static double? Number(string path){
        try{return double.TryParse(File.ReadAllText(path).Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n)&&n>=0?n:null;}
        catch{return null;}
    }
    static string? Read(string path){try{return File.ReadAllText(path).Trim();}catch{return null;}}
    static string[] Dirs(string p){try{return Directory.GetDirectories(p);}catch{return [];}}
    internal static double? Watts(double previous,double current,double max,double seconds){
        if(!double.IsFinite(previous)||!double.IsFinite(current)||!double.IsFinite(max)||!double.IsFinite(seconds)||seconds<=0||seconds>30||max<=0||previous<0||current<0||previous>=max||current>=max)return null;
        double delta=current>=previous?current-previous:max-previous+current;
        double watts=delta/1_000_000/seconds;
        return watts<=2000?watts:null;
    }
    public double? Poll(string sys){
        var root=Path.Combine(sys,"class/powercap");
        // Class entries may be flat or nested under a controller. Resolve symlinks to deduplicate.
        var candidates=Dirs(root).SelectMany(p=>new[]{p}.Concat(Dirs(p))).ToArray();
        var seen=new HashSet<string>();var next=new Dictionary<string,(double energy,long tick)>();
        double total=0;int packages=0,valid=0;
        long now=Stopwatch.GetTimestamp();
        foreach(var p in candidates){
            string? name=Read(Path.Combine(p,"name"));
            if(name==null||!name.StartsWith("package-",StringComparison.OrdinalIgnoreCase))continue;
            string id;
            try{id=new DirectoryInfo(p).ResolveLinkTarget(true)?.FullName??Path.GetFullPath(p);}catch{continue;}
            if(!seen.Add(id))continue;
            packages++;
            if(Number(Path.Combine(p,"energy_uj")) is not double energy||Number(Path.Combine(p,"max_energy_range_uj")) is not double max)continue;
            next[id]=(energy,now);
            if(previous.TryGetValue(id,out var old)&&Watts(old.energy,energy,max,(now-old.tick)/(double)Stopwatch.Frequency) is double w){total+=w;valid++;}
        }
        previous.Clear();foreach(var pair in next)previous[pair.Key]=pair.Value;
        return packages>0&&valid==packages?total:null;
    }
}
