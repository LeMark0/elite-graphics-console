using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using EliteGraphics.App.Cockpit;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App;

public sealed record SettingFact(string Label, string Value);

public partial class MainWindow
{
    enum ConsoleModule { Graphics, Cockpit, Performance }
    ConsoleModule module;
    bool detailsOpen;
    bool justApplied;
    readonly DispatcherTimer gameWatch=new(){Interval=TimeSpan.FromSeconds(3)};

    static Visibility Show(bool visible)=>visible?Visibility.Visible:Visibility.Collapsed;
    Brush Tone(string key)=>(Brush)FindResource(key);

    /// <summary>For the screen only. While the switches are live, the flight answers, so its page and the line above cannot differ.</summary>
    bool? ReadGameRunning()
    {
        if(flight?.Now is {} now&&FlightWords.IsLive(now)&&now.Gates.FirstOrDefault(x=>x.Gate==Gate.Game) is {} seen)return seen.Ok||seen.Subject is {Length:>0};
        try{return gameRunning();}
        catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception){return null;}
    }
    void WatchGame()
    {
        // The game writes its files while it runs, so both a start and an exit need a fresh read.
        gameWatch.Tick+=(_,_)=>{if(ReadGameRunning()!=gameIsRunning)RefreshLive();if(flight?.Now.Stalled!=saidStalled&&flight!=null){CockpitModule.ShowNow();RenderCockpitFlight();}LookForPanel();};
        gameWatch.Start();windowBeat.Tick+=(_,_)=>{if(!closed&&IsWindowEnabled(handle))flight?.WindowAnswers();};
        PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape&&detailsOpen){CloseDashboard();e.Handled=true;}};
    }

    void OpenModule(ConsoleModule target)
    {
        module=target;detailsOpen=false;ClearOutcome();RenderShell();RenderHeader();Remember();
    }
    /// <summary>The dashboard is not a section, so looking at it never replaces the last one.</summary>
    void Remember()
    {
        if(settings.LastModule==module.ToString())return;
        settings.LastModule=module.ToString();SaveSettings();
    }
    void OpenAtStart()
    {
        // Close on the dashboard leads to the last section, or to Graphics when there is none yet.
        var known=Enum.TryParse<ConsoleModule>(settings.LastModule,out var last)&&Enum.IsDefined(last);module=known?last:ConsoleModule.Graphics;ShowGameFiles();
        if(known&&settings.OpenLastSection)OpenModule(module);else{detailsOpen=true;RenderShell();RenderHeader();}
    }
    void RenderShell()
    {
        GraphicsModule.Visibility=Show(!detailsOpen&&module==ConsoleModule.Graphics);
        CockpitModule.Visibility=Show(!detailsOpen&&module==ConsoleModule.Cockpit);
        PerformanceModule.Visibility=Show(!detailsOpen&&module==ConsoleModule.Performance);
        FlightDetails.Visibility=Show(detailsOpen);
        GraphicsNav.IsChecked=!detailsOpen&&module==ConsoleModule.Graphics;
        CockpitNav.IsChecked=!detailsOpen&&module==ConsoleModule.Cockpit;
        PerformanceNav.IsChecked=!detailsOpen&&module==ConsoleModule.Performance;
        FlightAction.Text=detailsOpen?"Close  ×":"Dashboard  ›";StripGraphics.Visibility=StripCockpit.Visibility=Show(!detailsOpen);DetailsGame.Visibility=Show(detailsOpen);
        if(detailsOpen)RenderDetails();
        if(PerformanceModule.IsVisible)RenderRunComparison();
        // Hidden pages are not redrawn, so this one catches up as it comes back.
        if(CockpitModule.IsVisible)CockpitModule.ShowNow();
    }
    void GraphicsNav_Click(object sender,RoutedEventArgs e)=>Guard(()=>OpenModule(ConsoleModule.Graphics));
    void CockpitNav_Click(object sender,RoutedEventArgs e)=>Guard(()=>{OpenModule(ConsoleModule.Cockpit);ReadCockpitSources();LookForPanel();});
    void PerformanceNav_Click(object sender,RoutedEventArgs e)=>Guard(()=>OpenModule(ConsoleModule.Performance));

    string GameState=>gameIsRunning switch{true=>"Elite is running",false=>"Elite is closed",null=>"Elite status unknown"};
    string UnsavedOwner=>currentWorkspace?"Current game settings":selected?.Name??"";

    (string Name,string Revision,string Note) DescribeNextFlight(bool draftApplied)
    {
        if(checkedGameFiles==null)return("Game files could not be read","","");
        if(BestMatch() is ProfileRevision match)
        {
            var older=heads.All(x=>x.Id!=match.Id);
            var same=matches.Select(IdentityOf).Distinct().Count()-1;
            return(match.Name,$"  r{match.Number:000}",older?"   older version":same>0?$"   +{same} with the same files":"");
        }
        return draftApplied?(UnsavedOwner,"","   unsaved changes applied"):("No matching preset","","");
    }
    void RenderFlight(bool dirty,bool draftApplied)
    {
        var (name,revision,note)=DescribeNextFlight(draftApplied);
        FlightGame.Text=GameState;FlightGame.Foreground=Tone(gameIsRunning==false?"TextMuted":"Attention");
        FlightName.Text=name;FlightName.Foreground=Tone(matches.Count>0||draftApplied?"Text":"Attention");FlightRevision.Text=revision;
        FlightNote.Text=recoveryNeeded?"   Interrupted apply. Restore previous files.":note;
        FlightSummary.Text=checkedGameFiles==null?checkedGameError:justApplied?"GRAPHICS   Just updated":"GRAPHICS   "+string.Join("  ·  ",ShortSettings());
        FlightSummary.Foreground=Tone(justApplied?"Cool":"TextMuted");
        var pending=(dirty&&!draftApplied?1:0)+CockpitModule.UnsavedCount;
        FlightUnsaved.Text=pending>0&&!detailsOpen?$"{pending} unsaved not included":"";
        RenderCockpitFlight();
        UnsavedMark.Visibility=Show(dirty);
        System.Windows.Automation.AutomationProperties.SetName(GraphicsNav,dirty?"Graphics, unsaved changes":"Graphics");
        System.Windows.Automation.AutomationProperties.SetName(FlightStrip,$"Next flight. {GameState}. {name}{revision}{FlightNote.Text}. Cockpit: {CockpitDevice.Text}{CockpitName.Text}{CockpitNote.Text}, {CockpitSummary.Text}. {FlightUnsaved.Text} {(detailsOpen?"Close dashboard":"Open dashboard")}");
        if(detailsOpen)RenderDetails();
    }

    FlightState saidState;bool saidStalled,saidStanding;string flightSaid="";
    /// <summary>The status bar keeps the last message. What the flight said there goes as soon as it stops being true.</summary>
    void SayFlight(FlightSnapshot now)
    {
        var changed=now.State!=saidState;var standing=now.Stalled||now.Held.Count>0;
        var say=now.Stalled?"Cockpit is not answering. No new key or button is sent.":now.Held.Count>0?FlightWords.StillDown(now):!changed&&!saidStanding?null:now.State switch
        {
            FlightState.Starting=>"The switches wait for Elite. Nothing is sent yet.",
            FlightState.Stopped when now.Cause!=StopCause.User=>"The switches stopped. "+FlightWords.Stopped(now.Cause),
            _=>null
        };
        if(say!=null)StatusText.Text=flightSaid=say;
        else if((changed||saidStanding)&&StatusText.Text==flightSaid)StatusText.Text="";
        saidState=now.State;saidStalled=now.Stalled;saidStanding=standing;
    }
    void RenderCockpitFlight()
    {
        var name=CockpitModule.AppliedName;var count=CockpitModule.UnsavedCount;
        var now=flight?.Now??new FlightSnapshot();SayFlight(now);CockpitSummary.Text="COCKPIT   "+FlightWords.Short(now);CockpitSummary.Foreground=Tone(now.State==FlightState.On?now.Ready?"Cool":"Attention":now.Stalled||now.Held.Count>0||now.State==FlightState.Stopping||now.State==FlightState.Stopped&&now.Cause!=StopCause.User?"Attention":"TextMuted");
        StopSwitchesButton.Visibility=Show(FlightWords.IsLive(now));windowBeat.IsEnabled=FlightWords.IsLive(now);PathsButton.IsEnabled=!FlightWords.IsLive(now);PathsButton.ToolTip=FlightWords.IsLive(now)?PathsWait:null;StopSwitchesButton.Content=now.Held.Count>0&&!now.Stalled?"Let go again":"Stop switches";
        CockpitDevice.Text=CockpitModule.Device.Name+"  ";CockpitName.Text=name??"No applied profile";CockpitName.Foreground=Tone(name==null?"TextMuted":"Text");
        CockpitNote.Text=CockpitModule.AppliedIsOlder?"   older version":"";
        if(detailsOpen)RenderCockpitTile();
        CockpitMark.Visibility=Show(count>0);CockpitMarkText.Text=count==1?"Unsaved":$"{count} unsaved";
        System.Windows.Automation.AutomationProperties.SetName(CockpitNav,count==0?"Cockpit":count==1?"Cockpit, 1 unsaved change":$"Cockpit, {count} unsaved changes");
    }

    IEnumerable<string> ShortSettings()
    {
        var facts=KeySettings().ToDictionary(x=>x.Label,x=>x.Value);
        yield return facts["Display mode"];
        if(facts["Display mode"]!="Flat")yield return "HMD "+facts["HMD image quality"];
        yield return facts["Anti-aliasing"];
        yield return "Planets "+facts["Planet texture size"];
    }
    IReadOnlyList<SettingFact> KeySettings()
    {
        if(checkedGameFiles==null)return [];
        string Read(Func<FileSet,string> read){try{var value=read(checkedGameFiles);return value.Length==0?"Unknown":value;}catch(Exception ex) when(ex is System.IO.InvalidDataException or KeyNotFoundException or InvalidOperationException){return "Unknown";}}
        string Quality(string field)=>Read(files=>GraphicsModel.Quality(files,field) is {Length:>0} raw?SettingsInventory.FormatValue(field,raw):"");
        string Texture(string feature)=>Read(files=>GraphicsModel.Texture(files,installedDefinitions,feature).Value is var value&&int.TryParse(value,out _)?value+" px":value);
        return
        [
            new("HMD image quality",Quality("HMDRenderTargetMultiplier")),new("Supersampling",Quality("SSAAMultiplier")),new("Anti-aliasing",Quality("AAMode")),
            new("Planet texture size",Texture("Planets")),new("Galaxy background texture size",Texture("GalaxyBackground")),
            new("Display mode",Read(files=>GraphicsModel.General(files,"StereoscopicMode") switch{""=>"","0"=>"Flat","3"=>"VR",var other=>$"Headset mode {other}"}))
        ];
    }
    /// <summary>Elite keeps its bindings beside the graphics folder set in Paths.</summary>
    string BindingsFolder=>System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.TrimEndingDirectorySeparator(settings.Paths.Graphics))??"","Bindings");
    CockpitFlight? flight;CockpitPorts ports=CockpitPorts.None;bool lookingForPanel,closed;int flightChanged;
    void StartCockpit()
    {
        var store=new CockpitStore(dataFolder);ports=cockpitPorts(settings.Paths.Game);
        CockpitModule.Start(store,new CockpitSources(ReadBindings,()=>lastVJoy,ReadMap,ports.Input),new CockpitHost(Prompt,ConfirmCockpit,text=>StatusText.Text=text,RenderHeader,file=>OpenFolder(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(System.IO.Path.Combine(dataFolder,"cockpit",file)))!)));
        cockpitStore=store;ConnectCockpit();
        // The last chance to let go of a key or button when the app goes down by itself.
        AppDomain.CurrentDomain.ProcessExit+=(_,_)=>flight?.Dispose();AppDomain.CurrentDomain.UnhandledException+=(_,_)=>flight?.Dispose();
    }
    CockpitStore? cockpitStore;
    GateState? flightSawGame;bool flightWasLive;
    /// <summary>The flight notices Elite starting or closing before the three second check does. Both then say the same.</summary>
    void AgreeOnGame()
    {
        var sees=flight?.Now.Gates.FirstOrDefault(x=>x.Gate==Gate.Game);
        var over=flightWasLive&&!FlightIsLive;flightWasLive=FlightIsLive;if(sees==flightSawGame&&!over)return;
        flightSawGame=sees;if(ReadGameRunning()!=gameIsRunning)RefreshLive();
        // From here on Windows answers again, and the setup page with it.
        if(over)CockpitModule.Flight.Reread();
    }
    /// <summary>The setup page asks Windows itself. If it learns something newer, the line above follows before the next frame.</summary>
    bool GameRunningForSetup()
    {
        try{return GameRunning();}
        finally{if(Dispatcher.CheckAccess())Dispatcher.BeginInvoke(()=>{if(!closed&&ReadGameRunning()!=gameIsRunning)RefreshLive();});}
    }
    const string PathsWait="Stop the switches before you change the paths.";
    bool FlightIsLive=>flight is {} current&&FlightWords.IsLive(current.Now);
    /// <summary>Closing ends the retries, so the pilot decides while something may still be down.</summary>
    bool LetGoBeforeClosing()
    {
        if(flight is not {} current||!FlightIsLive)return true;
        current.Stop();RenderCockpitFlight();if(!FlightIsLive)return true;
        return ConfirmCockpit("Something may still be down",(current.Now.Held.Count>0?string.Join(", ",current.Now.Held)+" may still be down. The console keeps trying to let go while it is open.":"The console is still letting go.")+" After closing, press and release it yourself.","Close anyway");
    }
    void ConnectCockpit()
    {
        if(cockpitStore==null)return;
        // A flight that still lets go keeps its place, so what may be down stays on screen.
        if(FlightIsLive)return;
        if(flight!=null){flight.Changed-=FlightChanged;flight.Dispose();}ports=cockpitPorts(settings.Paths.Game);lastVJoy=notChecked;flight=new CockpitFlight(ports,cockpitStore,ReadBindings);flight.Changed+=FlightChanged;
        CockpitModule.Connect(new CockpitLink(flight,new BindingsSetup(dataFolder,BindingsFolder,GameRunningForSetup,ReadBindings,ReadMap)));AskVJoy();LookForPanel();
    }
    ControlMap ReadMap(string? preset)=>new BindingsReader(BindingsFolder,settings.Paths.Game).ReadMap(preset);
    BindingsSnapshot ReadBindings()=>new BindingsReader(BindingsFolder,settings.Paths.Game).Read();
    static readonly VJoyInfo notChecked=new(VJoyState.NotChecked,0,0);
    VJoyInfo lastVJoy=notChecked;IJoystickPort? askedVJoy;
    /// <summary>The driver is asked away from the screen thread, one question at a time. The editor shows the last answer.</summary>
    void AskVJoy()
    {
        var port=ports.Joystick;if(closed||askedVJoy==port)return;
        askedVJoy=port;
        Task.Run(()=>{VJoyInfo? found=null;try{found=port.Find();}catch(Exception){}Dispatcher.BeginInvoke(()=>{if(closed||askedVJoy!=port)return;askedVJoy=null;if(port!=ports.Joystick||found is not {} answer||answer==lastVJoy)return;lastVJoy=answer;CockpitModule.ReadSources();});});
    }
    void ReadCockpitSources(){CockpitModule.ReadSources();AskVJoy();}
    /// <summary>Tells the flight that Stop can be pressed here. At input priority it says so only when a click would get through as well, and a dialog in front means it would not.</summary>
    [System.Runtime.InteropServices.DllImport("user32.dll")] [return:System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)] static extern bool IsWindowEnabled(nint window);
    readonly DispatcherTimer windowBeat=new(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(250)};
    /// <summary>Checks for the panel away from the screen thread. It opens nothing.</summary>
    void LookForPanel()
    {
        if(flight is not {} current||lookingForPanel||detailsOpen||module!=ConsoleModule.Cockpit)return;
        lookingForPanel=true;Task.Run(()=>{try{current.Refresh();}finally{Dispatcher.BeginInvoke(()=>lookingForPanel=false);}});
    }
    /// <summary>The flight can change many times a second. The screen takes only the latest state.</summary>
    void FlightChanged()
    {
        if(Interlocked.Exchange(ref flightChanged,1)==1)return;
        Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>{Volatile.Write(ref flightChanged,0);if(closed)return;AgreeOnGame();CockpitModule.ShowNow();RenderCockpitFlight();});
    }
    void StopSwitches_Click(object sender,RoutedEventArgs e){if(flight==null)return;flight.Stop();var now=flight.Now;RenderCockpitFlight();CockpitModule.ShowNow();StatusText.Text=now.Held.Count>0?FlightWords.StillDown(now):now.State==FlightState.Stopping?"No new key or button is sent. The console is still letting go.":"Switches stopped. Nothing more is sent.";}
    bool ConfirmCockpit(string title,string text,string verb)
    {
        var window=Dialog(title,560,260);window.SizeToContent=SizeToContent.Height;window.MinHeight=0;var panel=new StackPanel{Margin=new Thickness(24)};window.Content=panel;
        panel.Children.Add(new TextBlock{Text=text,FontSize=14,Margin=new Thickness(0,0,0,18)});
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};panel.Children.Add(actions);
        actions.Children.Add(new Button{Name="KeepAsItIs",Content="Cancel",IsCancel=true,IsDefault=true});
        var go=new Button{Name="ConfirmCockpit",Content=verb};go.Click+=(_,_)=>window.DialogResult=true;actions.Children.Add(go);
        return window.ShowDialog()==true;
    }
    bool ConfirmCockpitLeave()=>CockpitModule.UnsavedCount==0||ConfirmCockpit("Unsaved Cockpit changes",(CockpitModule.UnsavedCount==1?"1 change is":$"{CockpitModule.UnsavedCount} changes are")+" not saved. Closing now discards "+(CockpitModule.UnsavedCount==1?"it.":"them."),"Discard and close");
}
