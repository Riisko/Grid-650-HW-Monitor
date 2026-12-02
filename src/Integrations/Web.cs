// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using System.Globalization;
using System.Text.Json.Serialization;
namespace GridMonitor;
record Node([property:JsonPropertyName("id")] int Id,string Text,Node[] Children,string Min="",string Value="",string Max="",string ImageURL="images/transparent.png");
sealed class Published {
    readonly object gate=new(); Sample sample=new(DateTimeOffset.Now,[],"Starting"); Node tree=new(0,"Sensor",[]); readonly Dictionary<string,(double min,double max)> ranges=new(); readonly Dictionary<string,int> ids=new();
    public void Update(Sample s,Dictionary<string,string> aliases){lock(gate){sample=s;int Id(string key){if(!ids.TryGetValue(key,out int id))ids[key]=id=ids.Count+1;return id;} string F(double? x,string unit)=>x.HasValue?x.Value.ToString("0.0",CultureInfo.InvariantCulture)+" "+unit:"-";
        Node Leaf(Reading r){if(r.Value is double v){if(ranges.TryGetValue(r.Key,out var old))ranges[r.Key]=(Math.Min(v,old.min),Math.Max(v,old.max));else ranges[r.Key]=(v,v);} var has=ranges.TryGetValue(r.Key,out var range); return new(Id("leaf/"+r.Key),aliases.GetValueOrDefault(r.Key,r.Name),[],F(has?range.min:null,r.Unit),F(r.Value,r.Unit),F(has?range.max:null,r.Unit));}
        tree=new(0,"Sensor",[new(Id("computer"),Environment.MachineName,s.Readings.GroupBy(r=>r.Hardware).Select(h=>new Node(Id("hw/"+h.Key),h.Key,h.GroupBy(r=>r.Group).Select(g=>new Node(Id("group/"+h.Key+"/"+g.Key),g.Key,g.Select(Leaf).ToArray())).ToArray())).ToArray())]); }}
    public void ResetRanges(){lock(gate)ranges.Clear();} public (double? min,double? max) Range(string key){lock(gate)return ranges.TryGetValue(key,out var r)?(r.min,r.max):(null,null);}
    public Sample Snapshot(){lock(gate)return sample;} public Node Tree(){lock(gate)return tree;}
}
static class WebServer {
    public static async Task<WebApplication> Start(Published data,int port){var b=WebApplication.CreateSlimBuilder();b.WebHost.ConfigureKestrel(o=>o.Listen(System.Net.IPAddress.Loopback,port));var app=b.Build();var json=new System.Text.Json.JsonSerializerOptions{PropertyNamingPolicy=null};
        app.MapGet("/data.json",()=>Results.Json(data.Tree(),json));
        app.MapGet("/api/stats",()=>{var s=data.Snapshot();return Results.Json(new {timestamp=s.Timestamp,gpu_status=s.GpuStatus,metrics=s.Readings.ToDictionary(r=>r.Key,r=>r.Value)});});
        app.MapGet("/api/{key}",(string key)=>{var r=data.Snapshot().Readings.FirstOrDefault(r=>r.Key.Equals(key,StringComparison.OrdinalIgnoreCase));return r==null?Results.NotFound():Results.Json(new {value=r.Value,unit=r.Unit});});
        app.MapGet("/images/transparent.png",()=>Results.File(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNgYAAAAAMAASsJTYQAAAAASUVORK5CYII="),"image/png"));
        app.MapGet("/",()=>Results.Text("Grid Monitor: /data.json | /api/stats"));await app.StartAsync();return app;
    }
}
