// SPDX-License-Identifier: MPL-2.0
using System.Diagnostics;
using System.Globalization;
namespace GridMonitor;

// Best-effort lower bound: only readable clients present in both samples.
// Never claim this is a complete device-wide hardware busy counter.
sealed class IntelTelemetry {
    Dictionary<string,long> previous=new();
    long last;
    string? adapter;
    public double? Poll(string pci,string proc="/proc"){
        var now=Stopwatch.GetTimestamp();
        var current=new Dictionary<string,long>();
        if(adapter!=pci){previous.Clear();last=0;adapter=pci;}
        string[] processes;
        try{processes=Directory.GetDirectories(proc);}catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
        foreach(var pid in processes.Where(p=>int.TryParse(Path.GetFileName(p),out _))){
            string[] files;
            try{files=Directory.GetFiles(Path.Combine(pid,"fdinfo"));}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
            foreach(var file in files){
                string[] lines;
                try{lines=File.ReadAllLines(file);}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
                var fields=new Dictionary<string,string>();
                foreach(var line in lines){int i=line.IndexOf(':');if(i>0)fields[line[..i]]=line[(i+1)..].Trim();}
                if(fields.GetValueOrDefault("drm-pdev")!=pci||!fields.TryGetValue("drm-client-id",out var id))continue;
                if(fields.GetValueOrDefault("drm-driver") is not ("i915" or "xe"))continue;
                foreach(var pair in fields.Where(p=>p.Key.StartsWith("drm-engine-"))){
                    var parts=pair.Value.Split(' ',StringSplitOptions.RemoveEmptyEntries);
                    if(parts.Length!=2||parts[1]!="ns"||!long.TryParse(parts[0],NumberStyles.None,CultureInfo.InvariantCulture,out long n))continue;
                    var key=id+"/"+pair.Key;
                    current[key]=Math.Max(current.GetValueOrDefault(key),n);
                }
            }
        }
        var totals=new Dictionary<string,double>();double elapsed=last==0?0:Stopwatch.GetElapsedTime(last,now).TotalSeconds*1e9;
        if(elapsed>0&&elapsed<10)foreach(var pair in current){
            if(!previous.TryGetValue(pair.Key,out long old)||pair.Value<old)continue;
            string engine=pair.Key[(pair.Key.IndexOf('/')+1)..];
            totals[engine]=totals.GetValueOrDefault(engine)+(pair.Value-old);
        }
        previous=current;last=now;
        return totals.Count==0?null:Math.Clamp(totals.Values.Max()/elapsed*100,0,100);
    }
}
