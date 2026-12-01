// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace GridMonitor;

// Native WinForms dashboard. Only presentation changes; published sensor keys stay intact.
sealed class Dashboard : UserControl {
    readonly TableLayoutPanel layout=new(){Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,Padding=new Padding(12)};
    readonly Dictionary<string,MetricTile> tiles=new(); readonly FlowLayoutPanel disks=new(){AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false};
    GroupBox? cpuGroup,gpuGroup;
    readonly Label ramDetail=new(){AutoSize=true}, vramDetail=new(){AutoSize=true};
    readonly bool dark; readonly Color surface,ink,muted,track;
    public Dashboard(bool dark){this.dark=dark;surface=dark?Color.FromArgb(42,46,54):SystemColors.Window;ink=dark?Color.White:SystemColors.WindowText;muted=dark?Color.FromArgb(180,188,200):SystemColors.GrayText;track=dark?Color.FromArgb(62,68,78):Color.FromArgb(222,227,233);BackColor=dark?Color.FromArgb(30,33,39):SystemColors.Control;ForeColor=ink;AutoScroll=true;layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(layout);
        var cpu=Section("CPU");cpuGroup=(GroupBox)cpu.Parent!;AddTiles(cpu,[("cpu","CPU utilisation","%",true),("cpu_clock","CPU frequency","GHz",false)]);
        var ram=Section("System memory");AddTiles(ram,[("ram","RAM utilisation","%",true)]);ramDetail.ForeColor=muted;ram.Controls.Add(ramDetail);ramDetail.BringToFront();
        var gpu=Section("AMD GPU");gpuGroup=(GroupBox)gpu.Parent!;AddTiles(gpu,[("gpu","GPU utilisation","%",true),("vram","VRAM utilisation","%",true),("gpu_temp","GPU temperature","°C",false),("gpu_hotspot","Hotspot temperature","°C",false),("gpu_power","GPU power","W",false),("gpu_clock","GPU clock","MHz",false),("gpu_fan","Fan speed","RPM",false)]);vramDetail.ForeColor=muted;gpu.Controls.Add(vramDetail);vramDetail.BringToFront();
        var storage=Section("Storage");AddTiles(storage,[("disk_activity","Disk activity","%",true)]);storage.Controls.Add(disks);disks.BringToFront();
        Resize+=(_,_)=>FitWidth();HandleCreated+=(_,_)=>FitWidth();
    }
    void FitWidth(){int w=Math.Max(320,ClientSize.Width-SystemInformation.VerticalScrollBarWidth-30);foreach(GroupBox group in layout.Controls){group.Width=w;var content=(FlowLayoutPanel)group.Controls[0];content.Width=w-32;foreach(Control child in content.Controls)if(child is TableLayoutPanel||child==disks)child.Width=w-40;}ResizeDisks();}
    void ResizeDisks(){foreach(Control c in disks.Controls)c.Width=Math.Max(100,ClientSize.Width-SystemInformation.VerticalScrollBarWidth-90);}
    FlowLayoutPanel Section(string name){var group=new GroupBox{Text=name,ForeColor=ink,BackColor=surface,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Top,Padding=new Padding(12),Margin=new Padding(0,0,0,10)};var content=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,FlowDirection=FlowDirection.TopDown,WrapContents=false};group.Controls.Add(content);layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.Controls.Add(group,0,layout.RowCount++);return content;}
    void AddTiles(FlowLayoutPanel parent,(string key,string name,string unit,bool bar)[] defs){var grid=new TableLayoutPanel{AutoSize=false,ColumnCount=2,RowCount=(defs.Length+1)/2,Margin=new Padding(0),Width=600,Height=((defs.Length+1)/2)*82};grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));for(int j=0;j<grid.RowCount;j++)grid.RowStyles.Add(new RowStyle(SizeType.Absolute,82));for(int i=0;i<defs.Length;i++){var d=defs[i];var tile=NewTile(d.name,d.unit,d.bar);tiles[d.key]=tile;grid.Controls.Add(tile,i%2,i/2);}parent.Controls.Add(grid);}
    MetricTile NewTile(string name,string unit,bool bar)=>new(name,unit,bar,ink,muted,track){Dock=DockStyle.Fill,Margin=new Padding(6),MinimumSize=new Size(130,bar?67:52)};
    public void UpdateSample(Sample s){if(cpuGroup!=null)cpuGroup.Text=s.Readings.FirstOrDefault(r=>r.Key=="cpu")?.Hardware??"CPU";if(gpuGroup!=null)gpuGroup.Text=s.Readings.FirstOrDefault(r=>r.Key=="gpu")?.Hardware??"AMD GPU";foreach(var pair in tiles){var v=s.Get(pair.Key);if(pair.Key=="cpu_clock")v/=1000;pair.Value.SetValue(v);}
        string Capacity(string used,string total)=>s.Get(used) is double u&&s.Get(total) is double t?$"{u:0.0} / {t:0.0} GB":"Capacity unavailable";ramDetail.Text=Capacity("ram_used","ram_total");vramDetail.Text="VRAM: "+Capacity("vram_used","vram_total");
        var drives=s.Readings.Where(r=>r.Key.StartsWith("disk_")&&r.Key!="disk_activity").ToArray();var keys=drives.Select(r=>r.Key).ToHashSet();foreach(var k in tiles.Keys.Where(k=>k.StartsWith("disk_")&&k!="disk_activity"&&!keys.Contains(k)).ToArray()){var tile=tiles[k];disks.Controls.Remove(tile);tile.Dispose();tiles.Remove(k);}foreach(var r in drives){if(!tiles.TryGetValue(r.Key,out var tile)){tile=NewTile(r.Hardware,"%",true);tile.Dock=DockStyle.None;tile.Width=Math.Max(100,ClientSize.Width-SystemInformation.VerticalScrollBarWidth-90);tiles[r.Key]=tile;disks.Controls.Add(tile);}tile.SetValue(r.Value);}ResizeDisks();
    }
}
sealed class MetricTile:Control {
    readonly string name,unit;readonly bool bar;readonly Color ink,muted,track;double? value;
    public MetricTile(string name,string unit,bool bar,Color ink,Color muted,Color track){this.name=name;this.unit=unit;this.bar=bar;this.ink=ink;this.muted=muted;this.track=track;DoubleBuffered=true;Height=bar?67:52;AccessibleName=name;}
    public void SetValue(double? v){if(value==v)return;value=v;AccessibleDescription=v.HasValue?$"{v:0.##} {unit}":"Unavailable";Invalidate();}
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;using var big=new Font(Font.FontFamily,15,FontStyle.Bold);TextRenderer.DrawText(g,name,Font,new Rectangle(0,0,Width,20),muted,TextFormatFlags.EndEllipsis);string text=value is double v?$"{v.ToString(unit=="GHz"?"0.00":"0.#")} {unit}":"Unavailable";TextRenderer.DrawText(g,text,big,new Rectangle(0,20,Width,30),ink,TextFormatFlags.EndEllipsis);if(bar){var rect=new Rectangle(2,54,Math.Max(1,Width-4),7);using var bg=new SolidBrush(track);g.FillRectangle(bg,rect);if(value is double d){using var fill=new SolidBrush(Color.FromArgb(99,155,213));g.FillRectangle(fill,rect.X,rect.Y,(int)(rect.Width*Math.Clamp(d,0,100)/100),rect.Height);}}}
}
sealed class StatusDot:Control {
    string message="Starting";Color dot=Color.Gray;
    public StatusDot(){AutoSize=false;Height=25;Width=210;DoubleBuffered=true;}
    public void SetStatus(string text,Color color){if(message==text&&dot==color)return;message=text;dot=color;AccessibleName=text;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;using var b=new SolidBrush(dot);e.Graphics.FillEllipse(b,3,8,9,9);TextRenderer.DrawText(e.Graphics,message,Font,new Rectangle(17,0,Width-17,Height),ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);}
}
