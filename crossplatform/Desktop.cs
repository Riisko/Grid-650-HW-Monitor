// SPDX-License-Identifier: MPL-2.0
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
using System.IO.Ports;
using System.Runtime.InteropServices;
namespace GridMonitor;

static class DesktopProgram {
    [STAThread] public static void Main(string[] args){
        if(args.Contains("--self-test")){Tests.Run();return;}
        if(args.Contains("--probe")){using var linux=OperatingSystem.IsLinux()?new LinuxMonitor():null;using var windows=OperatingSystem.IsWindows()?new MonitorCore():null;Sample Poll()=>linux?.Poll()??windows!.Poll();Poll();Thread.Sleep(1100);Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(Poll()));return;}
        using var guard=InstanceGuard.Acquire();if(guard==null)return;
        DesktopApp.Guard=guard;DesktopApp.Autostart=args.Contains("--autostart");
        using var term=OperatingSystem.IsLinux()?PosixSignalRegistration.Create(PosixSignal.SIGTERM,c=>{c.Cancel=true;Dispatcher.UIThread.Post(()=>DesktopApp.Window?.Exit());}):null;
        AppBuilder.Configure<DesktopApp>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }
}
sealed class DesktopApp:Application {
    internal static InstanceGuard? Guard;
    internal static bool Autostart;
    internal static DashboardWindow? Window;
    public override void Initialize(){Styles.Add(new FluentTheme());var cfg=Settings.Load();RequestedThemeVariant=cfg.Theme switch{"Dark"=>ThemeVariant.Dark,"Light"=>ThemeVariant.Light,_=>ThemeVariant.Default};}
    public override void OnFrameworkInitializationCompleted(){if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)desktop.MainWindow=Window=new DashboardWindow();base.OnFrameworkInitializationCompleted();}
}
sealed class DashboardWindow:Window {
    readonly Settings cfg=Settings.Load();
    readonly CheckBox minimizeTray=new(){Content="Minimise to tray"},closeTray=new(){Content="Close to tray"},autoStart=new(){Content="Start with operating system"},startHidden=new(){Content="Start minimised"};
    readonly DispatcherTimer activation=new(){Interval=TimeSpan.FromMilliseconds(500)};
    TrayIcon? tray;
    bool forceExit,opened;
    string httpError="";
    DateTime nextHttpRetry;
    readonly Published published=new();
    readonly VendorGpu alternateGpu=new();
    readonly LinuxMonitor? linux=OperatingSystem.IsLinux()?new():null;
    readonly MonitorCore? windows=OperatingSystem.IsWindows()?new():null;
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    readonly StackPanel cards=new(){Spacing=12}, details=new(){Spacing=4};
    readonly TextBlock gpuStatus=new(),httpStatus=new(),serialStatus=new(),diagnostics=new(),error=new();
    readonly TextBox port=new(),custom=new(),aliases=new(){AcceptsReturn=true,MinHeight=160},httpPort=new();
    readonly ComboBox mode=new(){ItemsSource=new[]{"Off","Hardware","Clock","Text"}},theme=new(){ItemsSource=new[]{"System","Light","Dark"}};
    readonly CheckBox fahrenheit=new(){Content="Fahrenheit"},legacy=new(){Content="Legacy clock milliseconds"},showUnavailable=new(){Content="Show unavailable sensors"};
    readonly Dictionary<string,(TextBlock value,ProgressBar? bar,StackPanel panel)> tiles=new();
    readonly Dictionary<Grid,List<string>> tileGroups=new();
    readonly TextBlock cpuTitle=new(),gpuTitle=new(),ramCapacity=new(),vramCapacity=new();
    readonly StackPanel disks=new(){Spacing=8};
    SerialPort? serial; WebApplication? web; DateTime retry,lastClock,lastTick=DateTime.UtcNow;
    Task? pending,startup; bool busy,exiting,allowClose; string lastPacket="";
    static TextBlock Text(string text,double size=14)=>new(){Text=text,FontSize=size,TextWrapping=TextWrapping.Wrap};
    static Button Button(string name,Action action){var b=new Button{Content=name};b.Click+=(_,_)=>action();return b;}
    static StackPanel Row(params Control[] controls){var p=new StackPanel{Orientation=Orientation.Horizontal,Spacing=10};foreach(var c in controls)p.Children.Add(c);return p;}
    static Border Panel(Control child)=>new(){BorderBrush=Brushes.Gray,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),Padding=new Thickness(12),Child=child};
    static ScrollViewer Scroll(Control child)=>new(){Content=child,VerticalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled};
    public DashboardWindow(){
        Title="Grid Monitor 0.4.0-alpha.4";Width=Math.Max(680,cfg.WindowWidth);Height=Math.Max(480,cfg.WindowHeight);MinWidth=650;MinHeight=450;
        port.Text=cfg.Port;custom.Text=cfg.Text;mode.SelectedItem=cfg.Mode;theme.SelectedItem=cfg.Theme;fahrenheit.IsChecked=cfg.Fahrenheit;legacy.IsChecked=cfg.LegacyClock;httpPort.Text=cfg.HttpPort.ToString();showUnavailable.IsChecked=cfg.ShowUnavailable;
        minimizeTray.IsChecked=cfg.MinimizeToTray;closeTray.IsChecked=cfg.CloseToTray;autoStart.IsChecked=cfg.StartWithWindows;startHidden.IsChecked=cfg.StartMinimized;
        aliases.Text=string.Join(Environment.NewLine,cfg.Aliases.OrderBy(x=>x.Key).Select(x=>x.Key+"="+x.Value));
        AddSection(cpuTitle,"CPU",new[]{("cpu","CPU utilisation","%",true),("cpu_clock","CPU frequency","MHz",false),("cpu_temp","CPU temperature","°C",false)});
        AddSection(Text("System memory",18),"System memory",new[]{("ram","RAM utilisation","%",true)},ramCapacity);
        AddSection(gpuTitle,"GPU",new[]{("gpu","GPU utilisation","%",true),("vram","VRAM utilisation","%",true),("gpu_temp","GPU temperature","°C",false),("gpu_hotspot","Hotspot","°C",false),("gpu_power","GPU power","W",false),("gpu_clock","GPU clock","MHz",false),("gpu_fan","Fan speed","RPM",false)},vramCapacity);
        AddSection(Text("Storage",18),"Storage",new[]{("disk_activity","Disk activity","%",true)},disks);
        var settings=new StackPanel{Spacing=8,Margin=new Thickness(12)};
        foreach(var c in new Control[]{Text("Serial port (COM6 or /dev/ttyACM0)"),port,Button("List serial ports",()=>error.Text=string.Join(", ",SerialPort.GetPortNames())),Text("Display mode"),mode,Text("Custom text"),custom,legacy,fahrenheit,Text("HTTP port (restart to change)"),httpPort,Text("Appearance"),theme,Text("Background operation"),minimizeTray,closeTray,autoStart,startHidden,Button("Exit Grid Monitor",Exit),Text("Sensor aliases (key=name, one per line)"),aliases,Row(Button("Apply settings",Apply),Button("Sync clock",SyncClock)),error})settings.Children.Add(c);
        var detailPage=new StackPanel{Spacing=8,Margin=new Thickness(12)};detailPage.Children.Add(Row(showUnavailable,Button("Reset min/max",published.ResetRanges)));detailPage.Children.Add(details);
        var tabs=new TabControl{ItemsSource=new[]{new TabItem{Header="Dashboard",Content=Scroll(cards)},new TabItem{Header="Detailed sensors",Content=Scroll(detailPage)},new TabItem{Header="ARRAY / settings",Content=Scroll(settings)},new TabItem{Header="Diagnostics",Content=Scroll(diagnostics)}}};
        var footer=Row(gpuStatus,httpStatus,serialStatus);footer.Margin=new Thickness(10);
        var root=new DockPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);root.Children.Add(tabs);Content=root;
        cards.Margin=new Thickness(12);diagnostics.Margin=new Thickness(12);Closing+=OnClosing;
        ConfigureTray();
        activation.Tick+=(_,_)=>{if(DesktopApp.Guard?.TakeActivation()==true)Restore();};activation.Start();
        PropertyChanged+=(_,e)=>{if(e.Property==WindowStateProperty&&WindowState==WindowState.Minimized&&cfg.MinimizeToTray&&tray!=null)Hide();};
        Opened+=async(_,_)=>{if(opened)return;opened=true;if(DesktopApp.Autostart&&cfg.StartMinimized){if(tray!=null&&cfg.MinimizeToTray)Hide();else WindowState=WindowState.Minimized;}startup=StartWeb();await startup;if(!exiting){timer.Start();await Tick();}};
        timer.Tick+=async(_,_)=>await Tick();
    }
    void ConfigureTray(){
        try{
            // GNOME without an indicator extension may not expose a tray. Keep window accessible there.
            var desktop=Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP")??"";
            if(OperatingSystem.IsLinux()&&!desktop.Contains("KDE",StringComparison.OrdinalIgnoreCase)&&!desktop.Contains("XFCE",StringComparison.OrdinalIgnoreCase)&&!desktop.Contains("Cinnamon",StringComparison.OrdinalIgnoreCase)){return;}
            using var iconStream=new MemoryStream(Convert.FromBase64String(TrayArtwork.Png));
            var menu=new NativeMenu();var open=new NativeMenuItem("Open Grid Monitor");open.Click+=(_,_)=>Restore();var exit=new NativeMenuItem("Exit");exit.Click+=(_,_)=>Exit();menu.Items.Add(open);menu.Items.Add(exit);
            tray=new TrayIcon{Icon=new WindowIcon(iconStream),ToolTipText="Grid Monitor",Menu=menu,IsVisible=true};tray.Clicked+=(_,_)=>Restore();
            if(Application.Current!=null)TrayIcon.SetIcons(Application.Current,new TrayIcons{tray});
        }catch(Exception e){tray?.Dispose();tray=null;Log.Write("Tray unavailable: "+e.Message);}
    }
    void Restore(){if(exiting)return;Show();WindowState=WindowState.Normal;Activate();}
    public void Exit(){if(exiting)return;forceExit=true;Close();}
    void AddSection(TextBlock title,string name,(string key,string label,string unit,bool bar)[] defs,Control? extra=null){
        title.Text=name;title.FontSize=18;title.FontWeight=FontWeight.SemiBold;
        var section=new StackPanel{Spacing=10};section.Children.Add(title);
        var grid=new Grid{ColumnDefinitions=new ColumnDefinitions("*,*")};tileGroups[grid]=new();
        for(int i=0;i<defs.Length;i++){if(i%2==0)grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));var d=defs[i];var tile=new StackPanel{Spacing=4,Margin=new Thickness(4)};tile.Children.Add(Text(d.label));var val=Text("Unavailable",23);tile.Children.Add(val);ProgressBar? bar=d.bar?new ProgressBar{Minimum=0,Maximum=100,Height=7}:null;if(bar!=null)tile.Children.Add(bar);tiles[d.key]=(val,bar,tile);tileGroups[grid].Add(d.key);Grid.SetRow(tile,i/2);Grid.SetColumn(tile,i%2);grid.Children.Add(tile);}
        section.Children.Add(grid);if(extra!=null)section.Children.Add(extra);cards.Children.Add(Panel(section));
    }
    async Task StartWeb(){nextHttpRetry=DateTime.UtcNow.AddSeconds(15);try{web=await WebServer.Start(published,cfg.HttpPort);httpError="";Status(httpStatus,"HTTP :"+cfg.HttpPort,true);}catch(Exception e){httpError=e.Message;Status(httpStatus,"HTTP unavailable",false);Log.Write(e.ToString());}}
    static void Status(TextBlock t,string message,bool? ok){t.Text="● "+message;t.Foreground=ok==true?Brushes.ForestGreen:ok==false?Brushes.IndianRed:Brushes.Gray;}
    void Apply(){try{if(!int.TryParse(httpPort.Text,out int p)||p<1024||p>65535)throw new Exception("HTTP port must be 1024–65535");var names=new Dictionary<string,string>();foreach(var line in (aliases.Text??"").Split('\n',StringSplitOptions.RemoveEmptyEntries)){var a=line.Split('=',2);if(a.Length!=2||string.IsNullOrWhiteSpace(a[0]))throw new Exception("Aliases must use key=name");names[a[0].Trim()]=a[1].Trim();}cfg.Port=port.Text?.Trim()??"";cfg.Mode=mode.SelectedItem as string??"Off";cfg.Text=custom.Text??"";cfg.Fahrenheit=fahrenheit.IsChecked==true;cfg.LegacyClock=legacy.IsChecked==true;cfg.HttpPort=p;cfg.Theme=theme.SelectedItem as string??"System";cfg.Aliases=names;cfg.ShowUnavailable=showUnavailable.IsChecked==true;cfg.MinimizeToTray=minimizeTray.IsChecked==true;cfg.CloseToTray=closeTray.IsChecked==true;cfg.StartMinimized=startHidden.IsChecked==true;StartupRegistration.Set(autoStart.IsChecked==true);cfg.StartWithWindows=autoStart.IsChecked==true;cfg.Save();Application.Current!.RequestedThemeVariant=cfg.Theme switch{"Dark"=>ThemeVariant.Dark,"Light"=>ThemeVariant.Light,_=>ThemeVariant.Default};CloseSerial();retry=lastClock=DateTime.MinValue;error.Text="Saved. Restart for HTTP port changes."+(tray==null?" Tray unavailable on this desktop; normal minimise/close will be used.":"");}catch(Exception e){error.Text=e.Message;}}
    void CloseSerial(){try{serial?.Dispose();}catch{}serial=null;}
    bool Connect(){if(serial?.IsOpen==true)return true;if(string.IsNullOrWhiteSpace(cfg.Port)||DateTime.UtcNow<retry)return false;retry=DateTime.UtcNow.AddSeconds(5);try{CloseSerial();serial=new SerialPort(cfg.Port,115200,Parity.None,8,StopBits.One){WriteTimeout=250,ReadTimeout=250,Handshake=Handshake.None};serial.Open();lastClock=DateTime.MinValue;return true;}catch(Exception e){Log.Write(e.Message);CloseSerial();return false;}}
    void Send(string packet){try{serial!.Write(packet);lastPacket=packet;}catch(Exception e){Log.Write(e.Message);CloseSerial();}}
    void SyncClock(){if(!exiting&&Connect()){Send(ArrayProtocol.Clock(DateTime.Now,cfg.LegacyClock));lastClock=DateTime.Now;}}
    void SendSample(Sample s){if(cfg.Mode=="Off"){CloseSerial();return;}if(!Connect())return;switch(cfg.Mode){case "Clock":if(DateTime.Now-lastClock>=TimeSpan.FromMinutes(1)||DateTime.Now<lastClock)SyncClock();break;case "Text":Send(ArrayProtocol.Text(cfg.Text));break;case "Hardware":if(new[]{"cpu","ram"}.All(k=>s.Get(k).HasValue))Send(ArrayProtocol.Hardware(s,cfg.Fahrenheit));break;}}
    Sample Poll(){
        if(linux!=null)return linux.Poll();
        var sample=windows!.Poll();
        if(sample.Get("gpu").HasValue)return sample;
        var alternate=alternateGpu.PollWindowsNvidia();
        if(alternate==null)return sample with {GpuStatus="GPU telemetry unavailable",Readings=sample.Readings.Select(r=>r.Hardware=="GPU"||r.Hardware=="AMD GPU"?r with {Hardware="GPU"}:r).ToArray()};
        var keys=alternate.Readings.Select(r=>r.Key).ToHashSet();
        return sample with {GpuStatus=alternate.GpuStatus,Readings=sample.Readings.Where(r=>!keys.Contains(r.Key)).Concat(alternate.Readings).ToArray()};
    }
    async Task Tick(){if(busy||exiting)return;busy=true;try{if(web==null&&DateTime.UtcNow>=nextHttpRetry){startup=StartWeb();await startup;if(exiting)return;}var now=DateTime.UtcNow;if(now-lastTick>TimeSpan.FromSeconds(10)){CloseSerial();retry=lastClock=DateTime.MinValue;}lastTick=now;var task=Task.Run(Poll);pending=task;var s=await task;if(exiting)return;published.Update(s,cfg.Aliases);Update(s);SendSample(s);Status(gpuStatus,s.GpuStatus,s.GpuStatus.Contains("estimate")||s.GpuStatus.Contains("partial")?null:s.Get("gpu").HasValue);Status(serialStatus,cfg.Mode=="Off"?"ARRAY disabled":serial?.IsOpen==true?"ARRAY "+cfg.Port:"ARRAY disconnected",cfg.Mode=="Off"?null:serial?.IsOpen==true);diagnostics.Text=$"Last sample: {s.Timestamp:O}\n{s.GpuStatus}\nLast serial packet: {lastPacket}\nSettings: {Settings.PathName}\nHTTP: {(httpError.Length==0?httpStatus.Text:httpError)}\nTray: {(tray==null?"Unavailable":"Enabled")}";}catch(Exception e){diagnostics.Text=e.ToString();Log.Write(e.ToString());}finally{busy=false;}}
    void Update(Sample s){
        cpuTitle.Text=s.Readings.FirstOrDefault(r=>r.Key=="cpu")?.Hardware??"CPU";gpuTitle.Text=s.Readings.FirstOrDefault(r=>r.Key=="gpu")?.Hardware??"GPU";
        string F(double? x,string unit)=>x is double d?$"{d:0.0} {unit}":"Unavailable";
        foreach(var (key,tile) in tiles){var r=s.Readings.FirstOrDefault(r=>r.Key==key);tile.value.Text=key=="gpu_fan"&&r?.Value==null&&s.Get("gpu_fan_percent") is double fan?F(fan,"%"):F(r?.Value,r?.Unit??"");if(tile.bar!=null)tile.bar.Value=Math.Clamp(r?.Value??0,0,100);tile.panel.IsVisible=showUnavailable.IsChecked==true||r?.Value.HasValue==true||(key=="gpu_fan"&&s.Get("gpu_fan_percent").HasValue);}
        foreach(var (grid,keys) in tileGroups){
            int i=0;foreach(var key in keys){var tile=tiles[key].panel;if(!tile.IsVisible)continue;Grid.SetRow(tile,i/2);Grid.SetColumn(tile,i%2);i++;}
        }
        tiles["gpu"].value.Text=s.GpuStatus.Contains("estimate")&&s.Get("gpu") is double est?$"{est:0.0} % (estimate)":tiles["gpu"].value.Text;
        string Capacity(string used,string total)=>s.Get(used) is double u&&s.Get(total) is double t?$"{u:0.0} / {t:0.0} GB":"Capacity unavailable";
        ramCapacity.Text=Capacity("ram_used","ram_total");vramCapacity.Text=Capacity("vram_used","vram_total");vramCapacity.IsVisible=showUnavailable.IsChecked==true||s.Get("vram_total").HasValue;
        disks.Children.Clear();foreach(var r in s.Readings.Where(r=>r.Key.StartsWith("disk_")&&r.Key!="disk_activity")){disks.Children.Add(Text(r.Hardware+"  "+F(r.Value,r.Unit)));disks.Children.Add(new ProgressBar{Minimum=0,Maximum=100,Value=Math.Clamp(r.Value??0,0,100),Height=7});}
        details.Children.Clear();details.Children.Add(Text("Sensor   |   Current   |   Minimum   |   Maximum",15));foreach(var r in s.Readings.Where(r=>showUnavailable.IsChecked==true||(r.Value.HasValue&&!(r.Key=="gpu_board_power"&&s.Get("gpu_chip_power")==null)))){var range=published.Range(r.Key);details.Children.Add(Text($"{cfg.Aliases.GetValueOrDefault(r.Key,r.Name)} ({r.Hardware})  |  {F(r.Value,r.Unit)}  |  {F(range.min,r.Unit)}  |  {F(range.max,r.Unit)}"));}
    }
    async void OnClosing(object? sender,WindowClosingEventArgs e){if(allowClose)return;e.Cancel=true;if(exiting)return;if(!forceExit&&cfg.CloseToTray&&tray!=null){Hide();return;}exiting=true;timer.Stop();activation.Stop();tray?.Dispose();tray=null;try{cfg.WindowWidth=(int)Width;cfg.WindowHeight=(int)Height;cfg.Save();}catch(Exception x){Log.Write(x.Message);}var cleanup=Task.Run(async()=>{if(startup!=null)await startup;if(pending!=null)await pending;CloseSerial();linux?.Dispose();windows?.Dispose();if(web!=null){await web.StopAsync(TimeSpan.FromSeconds(2));await web.DisposeAsync();}});if(await Task.WhenAny(cleanup,Task.Delay(5000))!=cleanup){Environment.Exit(0);return;}try{await cleanup;}catch(Exception x){Log.Write(x.Message);}allowClose=true;Close();}
}
