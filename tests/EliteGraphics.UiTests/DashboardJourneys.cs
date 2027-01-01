using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using EliteGraphics.App;
using EliteGraphics.App.Cockpit;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

/// <summary>The dashboard over generated files and pretend ports.</summary>
internal sealed partial class Journeys
{
    DashTile Dash(string name)=>(DashTile)Get<Button>("Dash"+name).Content;
    void OpenDash(){if(!Shown("FlightDetails"))Click("FlightStrip");}

    void DashboardEmpty()
    {
        cockpit=new(){Panels=0,VJoy=new(VJoyState.NotInstalled,0,0)};Open();
        assert(Text("FlightAction").StartsWith("Dashboard"),"The way to the dashboard is named on every screen");
        Keyboard.Focus(Get<Button>("FlightStrip"));Click("FlightStrip");
        assert(Shown("FlightDetails")&&!Shown("GraphicsModule")&&!Shown("StripGraphics")&&!Shown("StripCockpit"),"The dashboard opens from the line, and the line does not repeat it");
        assert(Dash("Graphics") is {Title:"VR Balanced r002",Problem:""}&&Dash("Cockpit") is {Title:"No applied profile",Line:"PZ55 not checked yet. Switches off.",Problem:""}&&Dash("Performance").Title=="No runs with these settings","Nothing is made up while there is nothing to show");
        assert(cockpit.Looks==0&&cockpit.Sent.IsEmpty,"The dashboard does not look for a panel by itself");Shoot("dashboard-empty");
        ((UIElement)Keyboard.FocusedElement).MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));var stops=new List<string>();
        for(var i=0;i<4;i++){stops.Add(((FrameworkElement)Keyboard.FocusedElement).Name);((UIElement)Keyboard.FocusedElement).MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));}
        assert(stops.SequenceEqual(["StartChoice","DashGraphics","DashCockpit","DashPerformance"]),"Tab reaches the startup choice and the three tiles in the order they are drawn: "+string.Join(", ",stops));
        Keyboard.Focus(Get<Button>("DashCockpit"));Shoot("dashboard-focus");Strike(Key.Escape);assert(!Shown("FlightDetails")&&Shown("GraphicsModule")&&Keyboard.FocusedElement==Get<Button>("FlightStrip"),"Escape goes back where the pilot was and keeps the keyboard");
        Click("HomeButton");assert(Shown("FlightDetails"),"The app name opens it too");
        foreach(var (tile,place) in new[]{("DashCockpit","Cockpit"),("DashPerformance","Performance"),("DashGraphics","Graphics")})
        {
            OpenDash();Press(Get<Button>(tile));
            assert(Shown(place+"Module")&&!Shown("FlightDetails")&&Keyboard.FocusedElement==Get<RadioButton>(place+"Nav")&&JsonIO.Load<LocalSettings>(Path.Combine(root,"settings.json")).LastModule==place,$"The {place} tile opens {place}, and the app remembers it");
        }
        Nav("PerformanceNav");OpenDash();Click("FlightStrip");assert(Shown("PerformanceModule"),"Close returns to the module that was open");
        Nav("CockpitNav");Until(()=>Says("DevicePresence")=="Not connected"&&cockpit.Looks>0);Until(()=>Get<CockpitFlight?>("flight")?.Now.PanelsLookedAt!=null);Nav("GraphicsNav");OpenDash();
        assert(Dash("Cockpit").Line.StartsWith("PZ55 not connected at "),"An older answer about the panel carries its time: "+Dash("Cockpit").Line);
        Call("ConnectCockpit");UiTests.Pump();Call("RenderCockpitFlight");assert(Dash("Cockpit").Line.StartsWith("PZ55 not checked yet."),"A new flight does not borrow the last answer");Close();
    }
    void DashboardStart()
    {
        var file=Path.Combine(root,"settings.json");LocalSettings Kept()=>JsonIO.Load<LocalSettings>(file);
        void Alter(Action<System.Text.Json.Nodes.JsonObject> change){var json=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!.AsObject();change(json);File.WriteAllText(file,json.ToJsonString());}
        void Toggle(){var box=Get<CheckBox>("StartChoice");Tick(box);}
        cockpit=new();Alter(x=>{x.Remove("LastModule");x.Remove("OpenLastSection");});Open();
        assert(Shown("FlightDetails")&&Get<CheckBox>("StartChoice").IsChecked==true&&Kept().LastModule==null,"With no last section the app starts on the dashboard and does not invent one");Shoot("dashboard-first");
        Strike(Key.Escape);assert(Shown("GraphicsModule")&&Kept().LastModule=="Graphics","Closing the first dashboard leads to Graphics");Close();
        Alter(x=>{x["LastModule"]="Performance";x.Remove("OpenLastSection");});Open();assert(Shown("PerformanceModule")&&!Shown("FlightDetails"),"Settings from an earlier version open the last section as before");
        Select("VR Quality");Nav("GraphicsNav");Edit("HMD image quality","1.35");Nav("CockpitNav");OpenDash();var before=GameFingerprint;Keyboard.Focus(Get<CheckBox>("StartChoice"));Shoot("dashboard-choice");Toggle();
        assert(!Kept().OpenLastSection&&Shown("FlightDetails")&&Kept().LastModule=="Cockpit","The choice is saved at once, stays on the dashboard and keeps the last section");
        assert(Setting("HMD image quality").Input=="1.35"&&Shown("UnsavedMark")&&GameFingerprint==before&&cockpit.Sent.IsEmpty,"The choice touches no draft, game file or output");
        Press(Get<Button>("DashPerformance"));Close();Open();assert(Shown("FlightDetails")&&Get<CheckBox>("StartChoice").IsChecked==false&&Text("CockpitSummary").EndsWith("Switches off")&&cockpit.Sent.IsEmpty,"Unticked, the next start is the dashboard, with the switches off");
        Click("FlightStrip");assert(Shown("PerformanceModule"),"Close still leads to the section that was open last");OpenDash();Toggle();assert(Kept() is {OpenLastSection:true,LastModule:"Performance"},"The dashboard never becomes the last section");
        Close();Open();assert(Shown("PerformanceModule")&&!Shown("FlightDetails"),"Ticked, the next start is the last section");Close();
        Alter(x=>x["LastModule"]="Retired");Open();assert(Shown("FlightDetails"),"A section this version does not know leads to the dashboard");Close();
    }
    /// <summary>A keyboard flight needs no vJoy, so a vJoy that hangs must not take Stop away from it. Nor may a window that is stuck.</summary>
    void KeepStop()
    {
        OpenCockpit();var fake=cockpit!;fake.Heard["Key_F5+Key_LeftControl+Key_LeftShift"]="NightVisionToggle";MakeProfile("Keys only");Assign("PITOT_HEAT","night vision","Night vision");Until(()=>Says("DevicePresence")=="Connected");
        Tap("FlightButton");Press(Step<Button>("ApplyButton"));Stage("Check in Elite");Tick(UiTests.Visuals<CheckBox>(Step<ItemsControl>("CheckRows")).Single());fake.Fly();TurnOn();fake.Move("BEACON",Position.On);
        int Downs()=>fake.Sent.Count(x=>x.StartsWith("down"));
        assert(Until(()=>Text("CockpitSummary").EndsWith("Switches on")),"A keyboard flight runs: "+Text("CockpitSummary"));fake.Move("PITOT_HEAT",Position.On);assert(Until(()=>Downs()==1),"It presses its key");
        // The window is stuck for longer than two seconds, and a switch moves meanwhile.
        Until(()=>false,0.5);var moved=Task.Run(()=>{Thread.Sleep(2600);fake.Move("PITOT_HEAT",Position.Off);});Thread.Sleep(3200);moved.Wait();assert(Downs()==1,"Nothing is pressed while the window cannot take Stop");
        assert(Until(()=>Text("CockpitSummary").EndsWith("Switches on"))&&!Until(()=>Downs()!=1,0.5),"The move is not made up for later");
        fake.Move("PITOT_HEAT",Position.On);fake.Move("PITOT_HEAT",Position.On);Until(()=>false,0.5);fake.Move("PITOT_HEAT",Position.Off);assert(Until(()=>Downs()==2),"A new flip works again");
        // A dialog in front takes the clicks, so Stop is out of reach there too.
        var seen="";var late=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};late.Tick+=(_,_)=>{late.Stop();Shoot("flight-window-busy");seen=Tells("UseQuestion")+" "+Text("CockpitSummary");window.OwnedWindows.OfType<Window>().Last().DialogResult=false;};
        Until(()=>false,0.3);late.Start();var behind=Task.Run(()=>{Thread.Sleep(2500);fake.Move("PITOT_HEAT",Position.On);});Call("ConfirmCockpit","Synthetic question","A dialog in front.","Go on");behind.Wait();
        assert(Downs()==2,"Nothing is pressed behind a dialog");assert(seen.StartsWith("The switches are waiting."),"The page behind it says that it waits: "+seen);assert(Until(()=>Text("CockpitSummary").EndsWith("Switches on"))&&!Until(()=>Downs()!=2,0.5),"It goes on after the dialog without making up for the move");
        fake.Move("PITOT_HEAT",Position.Off);Until(()=>false,0.3);fake.Move("PITOT_HEAT",Position.On);Until(()=>Downs()==3,2);
        fake.VJoyAnswering.Reset();var began=DateTime.UtcNow;Nav("GraphicsNav");Nav("CockpitNav");assert((DateTime.UtcNow-began).TotalSeconds<2&&Get<object?>("askedVJoy")!=null,"Cockpit opens while vJoy hangs");
        began=DateTime.UtcNow;Click("StopSwitchesButton");assert(Until(()=>Text("CockpitSummary").EndsWith("Switches stopped"))&&(DateTime.UtcNow-began).TotalSeconds<2,"Stop works while vJoy hangs");
        var all=Downs();fake.Move("PITOT_HEAT",Position.Off);Until(()=>false,0.2);fake.Move("PITOT_HEAT",Position.On);assert(!Until(()=>Downs()!=all,1),"Nothing is pressed after it");fake.VJoyAnswering.Set();assert(Until(()=>Get<object?>("askedVJoy")==null),"The answer is taken when it comes");Close();
    }
    void DashboardFacts()
    {
        const string name="Дальняя разведка: туманности, кольца и посадки, HMD 1.4";
        SeedRuns();var known=store.Fork(name,"VR",Files("1.4",4,2,3),Definitions,"4.0.0-test","Synthetic");Open();var before=GameFingerprint;OpenDash();
        assert(Dash("Performance") is {Title:"7,710 MiB peak GPU memory"} latest&&latest.Line.StartsWith("Orbital approach"),"The latest run with these files is shown, with what was measured");
        assert(!Get<ItemsControl>("DetailsRuns").Items.OfType<DashRun>().Any(x=>x.Headline.Contains("FPS")),"No frame rate is made up for a headset run");
        Click("FlightStrip");Select("VR Quality");Edit("HMD image quality","1.35");OpenDash();
        assert(Dash("Graphics").Problem=="Unsaved changes in VR Quality are not included."&&Dash("Graphics").Title=="VR Balanced r002","A draft is named beside the preset Elite reads");
        Press(Get<Button>("DashGraphics"));assert(Setting("HMD image quality").Input=="1.35"&&Shown("UnsavedMark"),"The draft is still there after the dashboard");
        Edit("HMD image quality","1.2");
        OpenDash();Write(store.Files(known.Id));Refresh();assert(Dash("Graphics").Title==name+" r001","A change in the game files shows while the dashboard is open");Shoot("dashboard-names");
        Call("DiscardPreset_Click",window,new RoutedEventArgs());Select("VR Balanced");Write(store.Files(quality.Id));Refresh();foreach(var run in benchmarks.List().Where(x=>x.RevisionId==quality.Id))File.Delete(Path.Combine(benchmarks.Folder(run.Id),"gpu.csv"));
        OpenDash();assert(Get<ItemsControl>("DetailsRuns").Items.OfType<DashRun>().Any(x=>x.Headline=="10,240 MiB"),"The dashboard reads no samples of its own");
        Write(store.Files(balanced.Id));Refresh();
        Call("ToggleRecording");UiTests.Pump();assert(Dash("Performance") is {Title:"Recording"} now&&now.Line.StartsWith("VR Balanced"),"A running capture is shown");
        Press(Get<Button>("DashPerformance"));assert(Get<GpuRecorder?>("recorder")!=null&&Shown("PerformanceModule"),"Opening Performance does not stop the capture");
        OpenDash();Call("ToggleRecording");UiTests.Pump();assert(Dash("Performance").Title!="Recording","The end of a capture shows at once");
        assert(GameFingerprint==before,"The dashboard writes no game file");running=true;Refresh();assert(Text("DetailsGame").StartsWith("Elite is running and may still use older settings."),"Files are not taken for what Elite uses");Close();
    }
    void DashboardFlight()
    {
        SeedRuns();OpenCockpit();var fake=cockpit!;fake.Heard["JOY 2"]="ToggleCargoScoop";fake.Heard["Key_F5+Key_LeftControl+Key_LeftShift"]="NightVisionToggle";
        MakeProfile("Exploration");Assign("COWL","cargo scoop","Cargo scoop","Joystick button");Assign("PITOT_HEAT","night vision","Night vision");Until(()=>Says("DevicePresence")=="Connected");
        Tap("FlightButton");Press(Step<Button>("ApplyButton"));Press(Step<Button>("WriteButton"));ChooseInElite("Synthetic Console");Stage("Check in Elite");
        foreach(var _ in Enumerable.Range(0,2))Tick(UiTests.Visuals<CheckBox>(Step<ItemsControl>("CheckRows")).First(x=>x.IsChecked!=true));
        OpenDash();assert(Dash("Cockpit") is {Title:"Exploration",Problem:""} calm&&calm.Line.StartsWith("PZ55 connected at ")&&calm.Line.EndsWith(". Switches off.")&&Get<ItemsControl>("DetailsCockpit").Items.OfType<SettingFact>().Select(x=>x.Label).SequenceEqual(["PITOT HEAT","COWL"]),"The applied profile says what each switch does");
        var looks=fake.Looks;Until(()=>false,3.5);assert(fake.Looks==looks,"The dashboard over Cockpit starts no look for the panel");
        Click("FlightStrip");TurnOn();OpenDash();
        assert(Until(()=>Dash("Cockpit").Line.EndsWith("Switches starting."))&&Dash("Cockpit").Problem.StartsWith("Nothing is sent now. ")&&Shown("StopSwitchesButton"),"Starting is not called on: "+Dash("Cockpit").Problem);
        fake.Fly();fake.Move("COWL",Position.Off);assert(Until(()=>Dash("Cockpit").Line.EndsWith("Switches on."))&&Dash("Cockpit").Problem=="","The tile follows the switches while it is open");assert(Text("FlightGame")=="Elite is running","The dashboard line agrees with its tile");Shoot("dashboard");
        fake.Focused=false;assert(Until(()=>Dash("Cockpit").Line.EndsWith("Switches waiting."))&&Dash("Cockpit").Problem=="Nothing is sent now. Waiting for Elite to be in front.","On but paused says so: "+Dash("Cockpit").Problem);Shoot("dashboard-waiting");
        Press(Get<Button>("DashCockpit"));assert(Shown("CockpitModule")&&fake.Sent.IsEmpty&&Shown("StopSwitchesButton"),"Opening Cockpit neither sends nor stops");
        SelectControl("NAV");Press(UiTests.Visuals<Button>(Flight).First(x=>x.Content as string=="‹  Back"));SelectControl("NAV");Tap("RestMain");Find("ship lights");Tap("ActionResults","Ship lights");OpenDash();
        assert(!UiTests.Visuals<TextBlock>(Get<Border>("FlightDetails")).Any(x=>x.IsVisible&&x.Text.Contains("No unsaved changes"))&&Shown("CockpitMark"),"A Cockpit draft is never denied");
        fake.Focused=true;Until(()=>Dash("Cockpit").Line.EndsWith("Switches on."));fake.Sticks=true;fake.Move("COWL",Position.On);
        assert(Until(()=>Dash("Cockpit").Problem.StartsWith("JOY 2 may still be down."))&&Dash("Cockpit").Line.EndsWith("Switches off.")&&Shown("StopSwitchesButton"),"A button that may still be down is named here too: "+Dash("Cockpit"));
        Write(Files("0.7",1,2,3));Refresh();assert(Dash("Graphics") is {Title:"No matching preset"}&&Dash("Performance").Title=="No runs with these settings","Files nobody saved are called that");Shoot("dashboard-recovery");
        assert(!Get<Button>("PathsButton").IsEnabled,"Paths wait while a button may be down");Call("ConnectCockpit");UiTests.Pump();assert(Shown("StopSwitchesButton")&&Dash("Cockpit").Problem.StartsWith("JOY 2 may still be down."),"No new flight hides what the old one left down");
        Answer("ConfirmCockpit",check:_=>Answer("KeepAsItIs","closing-stuck",x=>assert(x.Title=="Something may still be down","The question names what is wrong")));window.Close();UiTests.Pump();assert(window.IsVisible&&Shown("StopSwitchesButton"),"Closing asks while a button may be down");
        fake.Sticks=false;Click("StopSwitchesButton");assert(Until(()=>!Shown("StopSwitchesButton"))&&Until(()=>Dash("Cockpit").Line.EndsWith("Switches stopped.")),"Letting go from the dashboard works");assert(Get<Button>("PathsButton").IsEnabled,"Paths open again once everything is up");
        Press(Get<Button>("DashCockpit"));Tap("FlightButton");Stage("Turn the switches on");TurnOn();fake.Move("BEACON",Position.On);Until(()=>Text("CockpitSummary").EndsWith("Switches on"));OpenDash();fake.Mapper="SPAD.neXt";
        assert(Until(()=>Dash("Cockpit").Problem.StartsWith("Another mapper started.")),"A conflict that stopped the switches is explained");
        fake.Mapper=null;fake.OtherElite=true;Press(Get<Button>("DashCockpit"));TurnOn();OpenDash();assert(Until(()=>Dash("Cockpit").Problem=="Nothing is sent now. Another copy of Elite is running, not the one in Paths."),"Another copy of Elite is not called closed: "+Dash("Cockpit").Problem);
        fake.OtherElite=false;fake.Move("BEACON",Position.Off);assert(Until(()=>Dash("Cockpit").Line.EndsWith("Switches on.")),"Ready again");
        // A short hang, which the flight survives.
        fake.Answering.Reset();assert(Until(()=>Get<CockpitFlight>("flight").Now.Stalled,4),"A hang is noticed");Call("RenderCockpitFlight");assert(Text("StatusText").StartsWith("Cockpit is not answering."),"The status bar says so");fake.Answering.Set();
        assert(Until(()=>Dash("Cockpit").Line.EndsWith("Switches on."),8)&&!Text("StatusText").Contains("No new key"),"After a short hang nothing still says that no key is sent: "+Text("StatusText"));
        fake.Answering.Reset();
        assert(Until(()=>Dash("Cockpit").Line.EndsWith("Not answering."),8)&&Dash("Cockpit").Problem.StartsWith("A driver or Windows is holding the console up.")&&Shown("StopSwitchesButton"),"A hanging driver is not called on: "+Dash("Cockpit"));Shoot("dashboard-not-answering");
        Click("FlightStrip");assert(Tells("UseQuestion")=="Cockpit is not answering.","The flight page says the same");assert(!Step<ItemsControl>("StageList").Items.OfType<StageCard>().Last().Done,"A step that does not answer is not shown as done");Shoot("flight-not-answering");fake.Answering.Set();
        assert(Until(()=>!Text("CockpitSummary").EndsWith("Not answering"),8),"It goes on by itself when the driver answers");assert(!Text("StatusText").Contains("No new key"),"The status bar drops the stall as well: "+Text("StatusText"));if(Shown("StopSwitchesButton"))Click("StopSwitchesButton");Until(()=>!Shown("StopSwitchesButton"));
        // A driver that hangs while the switches are being turned on leaves the window alone, and Stop can cancel it.
        fake.Answering.Reset();var began=DateTime.UtcNow;Press(Step<Button>("UseButton"));assert((DateTime.UtcNow-began).TotalSeconds<1.5&&Until(()=>Shown("StopSwitchesButton"),1)&&!Get<Button>("PathsButton").IsEnabled,"Stop is there as soon as turning on begins");
        assert(Until(()=>Text("CockpitSummary").EndsWith("Not answering"),8),"A start that hangs is not called off: "+Text("CockpitSummary"));var downs=fake.Sent.Count;Click("StopSwitchesButton");fake.Answering.Set();fake.Move("BEACON",Position.On);fake.Move("COWL",Position.On);
        assert(Until(()=>!Shown("StopSwitchesButton"),8)&&!Until(()=>FlightWords.IsLive(Get<CockpitFlight>("flight").Now)||fake.Sent.Count!=downs,1.5),"A stopped start neither arms nor presses when the driver comes back");
        // A look at the panel that hangs is in the way of turning on, and the pilot is told.
        var idle=Get<CockpitFlight>("flight");fake.Answering.Reset();var look=System.Threading.Tasks.Task.Run(idle.Refresh);Until(()=>false,0.3);Press(Step<Button>("UseButton"));
        assert(Until(()=>Tells("UseQuestion")=="The switches are still off.",3)&&Tells("UseText").Contains("Try again in a moment.")&&Tells("GateNote")==""&&!Shown("StopSwitchesButton")&&!FlightWords.IsLive(idle.Now),"A start that could not begin says so beside its button, and nothing there says ready: "+Tells("UseText")+" "+Tells("GateNote"));
        Until(()=>false,2.5);assert(Tells("UseQuestion")=="The switches are still off.","It says so for as long as the driver is busy");Shoot("flight-not-begun");
        fake.Answering.Set();Until(()=>look.IsCompleted);assert(Until(()=>Tells("UseQuestion")!="The switches are still off.",4)&&Tells("GateNote")=="Everything is ready.","The reason goes when the driver is back: "+Tells("UseQuestion")+" "+Tells("GateNote"));
        Press(Step<Button>("UseButton"));assert(Until(()=>Shown("StopSwitchesButton"),3),"Trying again works");Close();
    }
    /// <summary>A flight that hangs keeps its last answer about Elite while Windows already knows better. The setup page must not argue with the line above.</summary>
    void SetupInFlight()
    {
        OpenCockpit();var fake=cockpit!;MakeProfile("Keys only");Assign("PITOT_HEAT","night vision","Night vision");Until(()=>Says("DevicePresence")=="Connected");
        Tap("FlightButton");Press(Step<Button>("ApplyButton"));Stage("Check in Elite");Tick(UiTests.Visuals<CheckBox>(Step<ItemsControl>("CheckRows")).Single());TurnOn();Until(()=>Shown("StopSwitchesButton"));
        // A newer save wants one more button in Elite while the older one waits for Elite to start.
        Press(UiTests.Visuals<Button>(Flight).First(x=>x.Content as string=="‹  Back"));Assign("COWL","cargo scoop","Cargo scoop","Joystick button");Tap("FlightButton");Stage("Set up in Elite");
        fake.Answering.Reset();Until(()=>Get<CockpitFlight>("flight").Now.Stalled,4);running=true;Nav("CockpitNav");
        assert(Text("FlightGame")=="Elite is closed"&&Tells("SetupWarning")=="Stop the switches before you change the copy."&&!Step<Button>("WriteButton").IsEnabled,"While the switches are on, setup waits and does not argue: "+Text("FlightGame")+" / "+Tells("SetupWarning"));Shoot("flight-setup-live");
        fake.Answering.Set();Click("StopSwitchesButton");assert(Until(()=>!Shown("StopSwitchesButton")&&Text("FlightGame")=="Elite is running"&&Tells("SetupWarning").StartsWith("Close Elite first"),4)&&!Step<Button>("WriteButton").IsEnabled,"When they are off, both take the same fresh answer: "+Text("FlightGame")+" / "+Tells("SetupWarning"));
        running=false;assert(Until(()=>Text("FlightGame")=="Elite is closed"&&Step<Button>("WriteButton").IsEnabled),"And both follow when Elite closes");Close();
    }
}
