// SPDX-License-Identifier: MPL-2.0
using System.Buffers.Binary;
using System.Runtime.InteropServices;
namespace GridMonitor;

static class MemorySpeed {
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern uint GetSystemFirmwareTable(uint provider,uint id,[Out] byte[]? buffer,uint size);
    public static double? Windows(){
        try {
            const uint rsmb=0x52534D42;
            uint n=GetSystemFirmwareTable(rsmb,0,null,0);
            if(n<8||n>16*1024*1024)return null;
            var bytes=new byte[(int)n];
            if(GetSystemFirmwareTable(rsmb,0,bytes,n)!=n)return null;
            uint length=BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4,4));
            if(length>n-8)return null;
            return Parse(bytes.AsSpan(8,(int)length));
        }catch{return null;}
    }
    public static double? Linux(string sys){
        try{return Parse(File.ReadAllBytes(Path.Combine(sys,"firmware/dmi/tables/DMI")));}catch{return null;}
    }
    // SMBIOS type 17 configured transfer rate, not DIMM rated speed or live clock.
    // Mixed configured rates or an unknown populated DIMM are not a single reliable rate.
    internal static double? Parse(ReadOnlySpan<byte> table){
        double? rate=null;
        int pos=0;
        while(pos+4<=table.Length){
            int type=table[pos],len=table[pos+1];
            if(len<4||pos+len>table.Length)return null;
            var s=table.Slice(pos,len);
            if(type==127)break;
            if(type==17&&len>=14){
                ushort size=BinaryPrimitives.ReadUInt16LittleEndian(s.Slice(12,2));
                if(size!=0){
                    if(len<34)return null;
                    uint speed=BinaryPrimitives.ReadUInt16LittleEndian(s.Slice(32,2));
                    if(speed==65535){if(len<92)return null;speed=BinaryPrimitives.ReadUInt32LittleEndian(s.Slice(88,4));}
                    if(speed==0||speed>100000||rate.HasValue&&rate.Value!=speed)return null;
                    rate=speed;
                }
            }
            int next=pos+len;
            while(next+1<table.Length&&(table[next]!=0||table[next+1]!=0))next++;
            if(next+1>=table.Length)return null;
            pos=next+2;
        }
        return rate;
    }
}
