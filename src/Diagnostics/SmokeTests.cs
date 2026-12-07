// SPDX-License-Identifier: MPL-2.0
namespace GridMonitor;
static class Tests {
    public static void Run(){TelemetryTests();if(MonitorCore.VramPercent(4096,8192)!=50||MonitorCore.VramPercent(8192,16384)!=50||MonitorCore.VramPercent(4096,24576) is not double p||Math.Abs(p-100d/6)>0.00001||MonitorCore.VramPercent(4096,0)!=null||MonitorCore.VramPercent(4096,double.NaN)!=null)throw new Exception("VRAM calculation failed");var readings=new[]{new Reading("cpu","x","x","x","%",24),new Reading("ram","x","x","x","%",43),new Reading("gpu","x","x","x","%",67),new Reading("gpu_temp","x","x","x","C",62),new Reading("vram","x","x","x","%",34),new Reading("cpu_clock","x","x","x","MHz",4450),new Reading("gpu_clock","x","x","x","MHz",2450)};var s=new Sample(DateTimeOffset.Now,readings,"test");void Eq(string a,string b){if(a!=b)throw new Exception($"Expected {b}, got {a}");}Eq(ArrayProtocol.Hardware(s,false),"h24,0,0,0,43,67,62,144,34,0,0,4450,2450e");Eq(ArrayProtocol.Clock(new DateTime(2026,11,30,18,10,5),false),"t2026,11,30,18,10,05,m");Eq(ArrayProtocol.Text("hello world!"),"cHELLO WORLDw");var pub=new Published();pub.Update(s,new());if(pub.Tree().Children.Length!=1)throw new Exception("Tree missing computer");pub.Update(s,new(){{"gpu","GPU Utilization"}});if(!pub.Tree().Children[0].Children.SelectMany(h=>h.Children).SelectMany(g=>g.Children).Any(n=>n.Text=="GPU Utilization"))throw new Exception("Alias missing");if(pub.Range("gpu").min!=67)throw new Exception("Range missing");pub.ResetRanges();if(pub.Range("gpu").min!=null)throw new Exception("Range reset failed");File.WriteAllText("self-test.txt","PASS: VRAM calculation, serial packets and JSON tree smoke test");}
    static void TelemetryTests(){
        var table=new byte[36];table[0]=17;table[1]=34;table[12]=1;table[32]=0x10;table[33]=0x0e;
        if(MemorySpeed.Parse(table)!=3600)throw new Exception("SMBIOS configured speed failed");
        table[32]=0;table[33]=0;if(MemorySpeed.Parse(table)!=null)throw new Exception("Unknown speed accepted");
        if(MemorySpeed.Parse(new byte[]{17,34,0,0})!=null)throw new Exception("Truncated SMBIOS accepted");
        if(LinuxCpuPower.Watts(1000000,3000000,10000000,1)!=2||LinuxCpuPower.Watts(9000000,1000000,10000000,1)!=2||LinuxCpuPower.Watts(1,2,100,0)!=null)throw new Exception("Energy delta failed");
        if(WindowsCpuSensors.ParseValue("42,5")!=42.5||WindowsCpuSensors.ParseValue("NaN")!=null)throw new Exception("Sensor parser failed");
    }
}
