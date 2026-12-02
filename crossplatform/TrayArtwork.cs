// SPDX-License-Identifier: MPL-2.0
namespace GridMonitor;
static class TrayArtwork {
    public static byte[] Icon(){
        if(!OperatingSystem.IsWindows())return Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAAzElEQVR4nGNgGAUjHTBiE3QIzf5PC8sOrJ6KYR+KAK0sxucQJnpYiA/AHUAv36PbNeAhwEKqBsUWeTj7fs1Dih0w4CFAkgNgvof5HDk06OIAZMupBYh2ALpvqRUKJIUAtX3PwIAjFxDrq/s1DzHU4tOLzQNUyQWURAPWECA3qNFzCTGA4hBAT4ykOn5oFUS4ACW5Y3AmQlIBVUIAW3OJVmBQtYgGV6OUFIDuSHKjcHBGATZAarQQGyJEhQA5aYJYPUQ5gJz4pWe2pggAAO1rSnblRQUXAAAAAElFTkSuQmCC");
        // Uncompressed 32-bit ICO, with a transparent background and monitor glyph.
        using var stream=new MemoryStream();using var w=new BinaryWriter(stream);
        const int size=32,maskBytes=128,imageBytes=40+size*size*4+maskBytes;
        w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)1);
        w.Write((byte)size);w.Write((byte)size);w.Write((byte)0);w.Write((byte)0);
        w.Write((ushort)1);w.Write((ushort)32);w.Write(imageBytes);w.Write(22);
        w.Write(40);w.Write(size);w.Write(size*2);w.Write((ushort)1);w.Write((ushort)32);w.Write(0);w.Write(size*size*4);w.Write(0);w.Write(0);w.Write(0);w.Write(0);
        for(int y=size-1;y>=0;y--)for(int x=0;x<size;x++){
            bool screen=x>=2&&x<=29&&y>=4&&y<=24;
            bool line=screen&&((x>=6&&x<=11&&y==16)||(x>=11&&x<=15&&y==27-x)||(x>=15&&x<=19&&y==x-3)||(x>=19&&x<=25&&y==16));
            bool stand=(x>=14&&x<=17&&y>=25&&y<=27)||(x>=9&&x<=22&&y>=28&&y<=29);
            w.Write(line?0xff61d98aU:screen||stand?0xff40556bU:0U);
        }
        for(int i=0;i<maskBytes;i++)w.Write((byte)0);
        return stream.ToArray();
    }
}
