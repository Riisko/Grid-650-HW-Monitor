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
    bool trayHostAvailable;
    readonly TextBlock trayInfo=new();
    readonly Grid overviewGrid=new(){ColumnDefinitions=new ColumnDefinitions("*,*"),ColumnSpacing=12,RowSpacing=12};
    readonly Grid settingsGrid=new(){ColumnSpacing=12,RowSpacing=12};
    readonly List<Border> settingsSections=new();
    readonly List<Border> sections=new();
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
    static Border Panel(Control child)=>new(){BorderBrush=new SolidColorBrush(Color.FromArgb(65,128,140,155)),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(16),Child=child};
    static ScrollViewer Scroll(Control child)=>new(){Content=child,VerticalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled};
    public DashboardWindow(){
        Title="Grid Monitor "+AppVersion.Display;Width=Math.Max(680,cfg.WindowWidth);Height=Math.Max(480,cfg.WindowHeight);MinWidth=650;MinHeight=450;FontSize=13;
        port.Text=cfg.Port;custom.Text=cfg.Text;mode.SelectedItem=cfg.Mode;theme.SelectedItem=cfg.Theme;fahrenheit.IsChecked=cfg.Fahrenheit;legacy.IsChecked=cfg.LegacyClock;httpPort.Text=cfg.HttpPort.ToString();showUnavailable.IsChecked=cfg.ShowUnavailable;
        minimizeTray.IsChecked=cfg.MinimizeToTray;closeTray.IsChecked=cfg.CloseToTray;autoStart.IsChecked=cfg.StartWithWindows;startHidden.IsChecked=cfg.StartMinimized;
        aliases.Text=string.Join(Environment.NewLine,cfg.Aliases.OrderBy(x=>x.Key).Select(x=>x.Key+"="+x.Value));
        AddSection(cpuTitle,"CPU",new[]{("cpu","CPU utilisation","%",true),("cpu_clock","CPU frequency","MHz",false),("cpu_temp","CPU temperature","°C",false),("cpu_power","CPU package power","W",false)});
        AddSection(Text("System memory",18),"System memory",new[]{("ram","RAM utilisation","%",true),("ram_speed","Configured RAM speed","MT/s",false),("ram_clock","RAM clock","MHz",false)},ramCapacity);
        AddSection(gpuTitle,"GPU",new[]{("gpu","GPU utilisation","%",true),("vram","VRAM utilisation","%",true),("gpu_temp","GPU temperature","°C",false),("gpu_hotspot","Hotspot","°C",false),("gpu_power","GPU power","W",false),("gpu_clock","GPU clock","MHz",false),("gpu_fan","Fan speed","RPM",false)},vramCapacity);
        AddSection(Text("Storage",18),"Storage",new[]{("disk_activity","Disk activity","%",true)},disks);
        var settings=new StackPanel{Spacing=12,Margin=new Thickness(16)};
        var settingsTitle=Text("Settings",24);settingsTitle.FontWeight=FontWeight.SemiBold;settings.Children.Add(settingsTitle);
        var settingsLead=Text("Configure your keyboard, integrations and desktop preferences.",12);settingsLead.Opacity=.65;settings.Children.Add(settingsLead);settings.Children.Add(settingsGrid);
        void SettingsGroup(string title,string description,params Control[] controls){var group=new StackPanel{Spacing=8};var heading=Text(title,17);heading.FontWeight=FontWeight.SemiBold;group.Children.Add(heading);group.Children.Add(new TextBlock{Text=description,Opacity=.65,TextWrapping=TextWrapping.Wrap});foreach(var c in controls)group.Children.Add(c);var card=Panel(group);card.VerticalAlignment=VerticalAlignment.Top;settingsSections.Add(card);settingsGrid.Children.Add(card);}
        SettingsGroup("Keyboard display","Grid 650 ARRAY · 115200 baud · local serial connection",Text("Serial port"),port,Button("List serial ports",()=>error.Text=string.Join(", ",SerialPort.GetPortNames())),Text("Display mode"),mode,Text("Custom text"),custom,legacy,fahrenheit,Button("Sync clock",SyncClock));
        SettingsGroup("Desktop & startup","Choose what happens when you close or minimise the window.",minimizeTray,closeTray,autoStart,startHidden,trayInfo,Text("Appearance"),theme);
        SettingsGroup("Local integrations","Read-only HTTP API for System Vitals and other clients.",Text("HTTP port (restart to change)"),httpPort);
        SettingsGroup("Sensor aliases","Published sensor names for Stream Deck and other clients.",Text("One key=name pair per line"),aliases);
        port.HorizontalAlignment=HorizontalAlignment.Stretch;custom.HorizontalAlignment=HorizontalAlignment.Stretch;httpPort.MaxWidth=160;httpPort.HorizontalAlignment=HorizontalAlignment.Left;httpPort.Width=120;
        mode.HorizontalAlignment=HorizontalAlignment.Stretch;theme.HorizontalAlignment=HorizontalAlignment.Stretch;
        var settingsPage=new DockPanel();
        var actionBar=new StackPanel{Spacing=6,Margin=new Thickness(16,10)};
        error.TextWrapping=TextWrapping.Wrap;error.FontSize=12;
        actionBar.Children.Add(error);actionBar.Children.Add(Row(Button("Apply settings",Apply),Button("Exit Grid Monitor",Exit)));
        var actionBorder=new Border{BorderBrush=new SolidColorBrush(Color.FromArgb(65,128,140,155)),BorderThickness=new Thickness(0,1,0,0),Child=actionBar};
        DockPanel.SetDock(actionBorder,Dock.Bottom);settingsPage.Children.Add(actionBorder);settingsPage.Children.Add(Scroll(settings));
        var detailPage=new StackPanel{Spacing=8,Margin=new Thickness(12)};detailPage.Children.Add(Row(showUnavailable,Button("Reset min/max",published.ResetRanges)));detailPage.Children.Add(details);
        var nav=new StackPanel{Spacing=6,Margin=new Thickness(12)};
        var workspace=new ContentControl();
        var pages=new Control[]{Scroll(cards),Scroll(detailPage),settingsPage,Scroll(diagnostics)};
        var navNames=new[]{"Overview","Sensors","Settings","Diagnostics"};
        var buttons=new List<Button>();
        var brand=Text("GRID",24);brand.FontWeight=FontWeight.Bold;nav.Children.Add(brand);var subtitle=Text("MONITOR  /  "+AppVersion.Display,11);subtitle.Opacity=.65;nav.Children.Add(subtitle);
        nav.Children.Add(new Border{Height=12});
        for(int i=0;i<pages.Length;i++){int index=i;var button=Button(navNames[i],()=>{workspace.Content=pages[index];for(int j=0;j<buttons.Count;j++){buttons[j].Opacity=j==index?1:.7;buttons[j].FontWeight=j==index?FontWeight.SemiBold:FontWeight.Normal;}});button.HorizontalAlignment=HorizontalAlignment.Stretch;button.HorizontalContentAlignment=HorizontalAlignment.Left;button.Padding=new Thickness(12,9);buttons.Add(button);nav.Children.Add(button);}
        workspace.Content=pages[0];buttons[0].FontWeight=FontWeight.SemiBold;
        var shell=new Grid{ColumnDefinitions=new ColumnDefinitions("158,*")};var rail=new Border{BorderBrush=new SolidColorBrush(Color.FromArgb(65,128,140,155)),BorderThickness=new Thickness(0,0,1,0),Child=nav};shell.Children.Add(rail);Grid.SetColumn(workspace,1);shell.Children.Add(workspace);
        var heading=Text("System overview",24);heading.FontWeight=FontWeight.SemiBold;var lead=Text("Live hardware readings  ·  1 second refresh",12);lead.Opacity=.65;cards.Children.Add(heading);cards.Children.Add(lead);cards.Children.Add(overviewGrid);
        SizeChanged+=(_,_)=>ArrangeSections();ArrangeSections();
        var footer=Row(gpuStatus,httpStatus,serialStatus);footer.Margin=new Thickness(10);
        var root=new DockPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);root.Children.Add(shell);Content=root;
        cards.Margin=new Thickness(16);diagnostics.Margin=new Thickness(12);Closing+=OnClosing;
        ConfigureTray();
        UpdateTrayOptions();
        activation.Tick+=(_,_)=>{if(DesktopApp.Guard?.TakeActivation()==true)Restore();};activation.Start();
        PropertyChanged+=(_,e)=>{if(e.Property==WindowStateProperty&&WindowState==WindowState.Minimized&&cfg.MinimizeToTray&&CanHide())Hide();};
        Opened+=async(_,_)=>{if(opened)return;opened=true;if(DesktopApp.Autostart&&cfg.StartMinimized){if(cfg.MinimizeToTray&&CanHide())Hide();else WindowState=WindowState.Minimized;}startup=StartWeb();await startup;if(!exiting){timer.Start();await Tick();}};
        timer.Tick+=async(_,_)=>await Tick();
    }
    void ConfigureTray(){
        try{
            trayHostAvailable=TrayHost.Available();
            using var iconStream=new MemoryStream(TrayArtwork.Icon());
            var menu=new NativeMenu();var open=new NativeMenuItem("Open Grid Monitor");open.Click+=(_,_)=>Restore();var exit=new NativeMenuItem("Exit");exit.Click+=(_,_)=>Exit();menu.Items.Add(open);menu.Items.Add(exit);
            tray=new TrayIcon{Icon=new WindowIcon(iconStream),ToolTipText="Grid Monitor",Menu=menu,IsVisible=true};tray.Clicked+=(_,_)=>Restore();
            if(Application.Current!=null)TrayIcon.SetIcons(Application.Current,new TrayIcons{tray});
        }catch(Exception e){tray?.Dispose();tray=null;Log.Write("Tray unavailable: "+e.Message);}
    }
    bool CanHide()=>tray!=null&&TrayHost.Available();
    void UpdateTrayOptions(){trayHostAvailable=tray!=null&&TrayHost.Available();trayInfo.Text=trayHostAvailable?"System tray host detected. Relaunch the app to restore a hidden window.":"No system tray host detected. Normal minimise and close will be used. On GNOME, enable an AppIndicator extension.";trayInfo.Opacity=.7;}
    void ArrangeSections(){
        bool wide=Bounds.Width>=980;
        ArrangeCards(overviewGrid,sections,wide);
        ArrangeCards(settingsGrid,settingsSections,wide);
    }
    static void ArrangeCards(Grid grid,List<Border> cards,bool wide){
        int columns=wide?2:1;
        grid.ColumnDefinitions=new ColumnDefinitions(wide?"*,*":"*");
        grid.RowDefinitions.Clear();
        for(int i=0;i<(cards.Count+columns-1)/columns;i++)grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for(int i=0;i<cards.Count;i++){Grid.SetRow(cards[i],i/columns);Grid.SetColumn(cards[i],i%columns);}
    }
    void Restore(){if(exiting)return;Show();WindowState=WindowState.Normal;Activate();}
    public void Exit(){if(exiting)return;forceExit=true;Close();}
    void AddSection(TextBlock title,string name,(string key,string label,string unit,bool bar)[] defs,Control? extra=null){
        title.Text=name;title.FontSize=16;title.FontWeight=FontWeight.SemiBold;
        var section=new StackPanel{Spacing=10};section.Children.Add(title);
        var grid=new Grid{ColumnDefinitions=new ColumnDefinitions("*,*")};tileGroups[grid]=new();
        for(int i=0;i<defs.Length;i++){if(i%2==0)grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));var d=defs[i];var tile=new StackPanel{Spacing=4,Margin=new Thickness(4)};var metricLabel=Text(d.label,12);metricLabel.Opacity=.7;tile.Children.Add(metricLabel);var val=Text("Unavailable",25);val.FontWeight=FontWeight.SemiBold;tile.Children.Add(val);ProgressBar? bar=d.bar?new ProgressBar{Minimum=0,Maximum=100,Height=7}:null;if(bar!=null)tile.Children.Add(bar);tiles[d.key]=(val,bar,tile);tileGroups[grid].Add(d.key);Grid.SetRow(tile,i/2);Grid.SetColumn(tile,i%2);grid.Children.Add(tile);}
        section.Children.Add(grid);if(extra!=null)section.Children.Add(extra);var card=Panel(section);sections.Add(card);overviewGrid.Children.Add(card);
    }
    async Task StartWeb(){nextHttpRetry=DateTime.UtcNow.AddSeconds(15);try{web=await WebServer.Start(published,cfg.HttpPort);httpError="";Status(httpStatus,"HTTP :"+cfg.HttpPort,true);}catch(Exception e){httpError=e.Message;Status(httpStatus,"HTTP unavailable",false);Log.Write(e.ToString());}}
    static void Status(TextBlock t,string message,bool? ok){t.Text="● "+message;t.Foreground=ok==true?Brushes.ForestGreen:ok==false?Brushes.IndianRed:Brushes.Gray;}
    void Apply(){try{if(!int.TryParse(httpPort.Text,out int p)||p<1024||p>65535)throw new Exception("HTTP port must be 1024–65535");var names=new Dictionary<string,string>();foreach(var line in (aliases.Text??"").Split('\n',StringSplitOptions.RemoveEmptyEntries)){var a=line.Split('=',2);if(a.Length!=2||string.IsNullOrWhiteSpace(a[0]))throw new Exception("Aliases must use key=name");names[a[0].Trim()]=a[1].Trim();}cfg.Port=port.Text?.Trim()??"";cfg.Mode=mode.SelectedItem as string??"Off";cfg.Text=custom.Text??"";cfg.Fahrenheit=fahrenheit.IsChecked==true;cfg.LegacyClock=legacy.IsChecked==true;cfg.HttpPort=p;cfg.Theme=theme.SelectedItem as string??"System";cfg.Aliases=names;cfg.ShowUnavailable=showUnavailable.IsChecked==true;cfg.MinimizeToTray=minimizeTray.IsChecked==true;cfg.CloseToTray=closeTray.IsChecked==true;cfg.StartMinimized=startHidden.IsChecked==true;StartupRegistration.Set(autoStart.IsChecked==true);cfg.StartWithWindows=autoStart.IsChecked==true;cfg.Save();Application.Current!.RequestedThemeVariant=cfg.Theme switch{"Dark"=>ThemeVariant.Dark,"Light"=>ThemeVariant.Light,_=>ThemeVariant.Default};CloseSerial();retry=lastClock=DateTime.MinValue;UpdateTrayOptions();error.Text="Saved. Restart for HTTP port changes."+(!trayHostAvailable?" Tray unavailable on this desktop; normal minimise/close will be used.":"");}catch(Exception e){error.Text=e.Message;}}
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
    async Task Tick(){if(busy||exiting)return;busy=true;try{if(web==null&&DateTime.UtcNow>=nextHttpRetry){startup=StartWeb();await startup;if(exiting)return;}var now=DateTime.UtcNow;if(now-lastTick>TimeSpan.FromSeconds(10)){CloseSerial();retry=lastClock=DateTime.MinValue;}lastTick=now;var task=Task.Run(Poll);pending=task;var s=await task;if(exiting)return;published.Update(s,cfg.Aliases);Update(s);SendSample(s);Status(gpuStatus,s.GpuStatus,s.GpuStatus.Contains("estimate")||s.GpuStatus.Contains("partial")?null:s.Get("gpu").HasValue);Status(serialStatus,cfg.Mode=="Off"?"ARRAY disabled":serial?.IsOpen==true?"ARRAY "+cfg.Port:"ARRAY disconnected",cfg.Mode=="Off"?null:serial?.IsOpen==true);diagnostics.Text=$"Last sample: {s.Timestamp:O}\n{s.GpuStatus}\nLast serial packet: {lastPacket}\nSettings: {Settings.PathName}\nHTTP: {(httpError.Length==0?httpStatus.Text:httpError)}\nTray: {(trayHostAvailable?"Host detected":"No registered host")}";}catch(Exception e){diagnostics.Text=e.ToString();Log.Write(e.ToString());}finally{busy=false;}}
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
    async void OnClosing(object? sender,WindowClosingEventArgs e){if(allowClose)return;e.Cancel=true;if(exiting)return;if(!forceExit&&cfg.CloseToTray&&CanHide()){Hide();return;}exiting=true;timer.Stop();activation.Stop();tray?.Dispose();tray=null;try{cfg.WindowWidth=(int)Width;cfg.WindowHeight=(int)Height;cfg.Save();}catch(Exception x){Log.Write(x.Message);}var cleanup=Task.Run(async()=>{if(startup!=null)await startup;if(pending!=null)await pending;CloseSerial();linux?.Dispose();windows?.Dispose();if(web!=null){await web.StopAsync(TimeSpan.FromSeconds(2));await web.DisposeAsync();}});if(await Task.WhenAny(cleanup,Task.Delay(5000))!=cleanup){Environment.Exit(0);return;}try{await cleanup;}catch(Exception x){Log.Write(x.Message);}allowClose=true;Close();}
}
