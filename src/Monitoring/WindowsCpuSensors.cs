// SPDX-License-Identifier: MPL-2.0
using System.Diagnostics;
using System.Globalization;
using Microsoft.Win32;
namespace GridMonitor;

// Optional read-only interoperability with a separately installed HWiNFO sensor session.
// No driver installation, shared-memory mapping or elevation performed by Grid Monitor.
static class WindowsCpuSensors {
    internal static double? ParseValue(string? raw){
        if(string.IsNullOrWhiteSpace(raw))return null;
        return double.TryParse(raw.Trim().Replace(',','.'),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var v)&&double.IsFinite(v)?v:null;
    }
    public static (double? temperature,double? power,double? ramClock) Read(){
        try {
            using var self=Process.GetCurrentProcess();
            int session=self.SessionId;
            bool running=false;
            foreach(string name in new[]{"HWiNFO64","HWiNFO32"}) {
                var processes=Process.GetProcessesByName(name);
                try{running|=processes.Any(p=>p.SessionId==session);}
                finally{foreach(var p in processes)p.Dispose();}
            }
            if(!running)return (null,null,null);
            using var key=Registry.CurrentUser.OpenSubKey(@"SOFTWARE\HWiNFO64\VSB");
            if(key==null)return (null,null,null);
            var values=new Dictionary<string,List<double>>(StringComparer.OrdinalIgnoreCase);
            foreach(string name in key.GetValueNames()){
                if(!name.StartsWith("Label",StringComparison.OrdinalIgnoreCase)||!int.TryParse(name.AsSpan(5),out int index)||index<0)continue;
                string suffix=name[5..];
                if(key.GetValue(name) is not string label)continue;
                var raw=Convert.ToString(key.GetValue("ValueRaw"+suffix),CultureInfo.InvariantCulture);
                if(ParseValue(raw) is not double v)continue;
                // Validate the unit using the formatted companion value; never interpret Fahrenheit as Celsius.
                string formatted=Convert.ToString(key.GetValue("Value"+suffix),CultureInfo.InvariantCulture)??"";
                string unit=formatted.TrimEnd();
                bool temp=unit.EndsWith("°C",StringComparison.OrdinalIgnoreCase);
                bool power=unit.EndsWith(" W",StringComparison.OrdinalIgnoreCase);
                bool clock=unit.EndsWith(" MHz",StringComparison.OrdinalIgnoreCase);
                if((temp&&v>=-40&&v<=150)||(power&&v>=0&&v<=2000)||(clock&&v>0&&v<=50000)){
                    string k=label.Trim()+"|"+(temp?"C":power?"W":"MHz");
                    if(!values.TryGetValue(k,out var list))values[k]=list=new();
                    list.Add(v);
                }
            }
            double? Pick(string unit,params string[] labels){
                foreach(var label in labels)if(values.TryGetValue(label+"|"+unit,out var list)&&list.Count==1)return list[0];
                return null;
            }
            return (Pick("C","CPU (Tctl/Tdie)","CPU (Tdie)","CPU Package","CPU Die (average)"),
                    Pick("W","CPU Package Power","CPU Package Power (SMU)"),
                    Pick("MHz","Memory Clock"));
        }catch{return (null,null,null);}
    }
}
