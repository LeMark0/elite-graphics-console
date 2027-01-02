using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using EliteGraphics.App.Cockpit;
using EliteGraphics.Core.Cockpit;

/// <summary>Cockpit journeys over generated bindings. No panel, joystick, key or game is involved.</summary>
internal sealed partial class Journeys
{
    FakeCockpit? cockpit;
    string Options=>Path.GetDirectoryName(graphics)!;
    CockpitView Cockpit=>Get<CockpitView>("CockpitModule");
    static string Slot(string tag,string device,string key,string inner="")=>$"<{tag} Device=\"{device}\" Key=\"{key}\">{inner}</{tag}>";
    static string Bind(string id,string primary="",string secondary="",bool? toggle=null)=>$"<{id}>"+(primary==""?Slot("Primary","{NoDevice}",""):primary)+(secondary==""?Slot("Secondary","{NoDevice}",""):secondary)+(toggle is {} on?$"<ToggleOn Value=\"{(on?1:0)}\" />":"")+$"</{id}>";
    static string Keyed(string tag,string key,params string[] held)=>Slot(tag,"Keyboard",key,string.Concat(held.Select(x=>$"<Modifier Device=\"Keyboard\" Key=\"{x}\" />")));
    const string Chord="Ctrl+Shift+F5";
    void WriteBindings()
    {
        var folder=Path.Combine(Options,"Bindings");Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,"StartPreset.4.start"),"Synthetic\nSynthetic\nSynthetic\nSynthetic");
        File.WriteAllText(Path.Combine(folder,"Synthetic.4.2.binds"),"<?xml version=\"1.0\" encoding=\"UTF-8\" ?><Root PresetName=\"Synthetic\" MajorVersion=\"4\" MinorVersion=\"2\"><KeyboardLayout>en-US</KeyboardLayout>"+
            Bind("LandingGearToggle",Keyed("Primary","Key_L"))+Bind("NightVisionToggle",Keyed("Primary","Key_N"),Keyed("Secondary","Key_F5","Key_LeftControl","Key_LeftShift"))+Bind("ToggleCargoScoop",Keyed("Primary","Key_Home"),toggle:true)+
            Bind("ShipSpotLightToggle",Keyed("Primary","Key_Insert"))+Bind("ToggleFlightAssist",Keyed("Primary","Key_Z"),toggle:true)+Bind("DeployHardpointToggle",Keyed("Primary","Key_U"))+Bind("ToggleButtonUpInput",Keyed("Primary","Key_Delete"),toggle:true)+
            Bind("GalaxyMapOpen",Slot("Primary","vJoy","Joy_1"))+Bind("SystemMapOpen")+Bind("DeployHeatSink",Keyed("Primary","Key_V"))+Bind("FireChaffLauncher")+Bind("HumanoidJumpButton",Keyed("Primary","Key_Space"))+Bind("HumanoidToggleNightVisionButton")+Bind("AnUnlistedNewControl")+
            string.Concat(Enumerable.Range(1,70).Select(i=>Bind("SyntheticShipCommand"+i)))+"<PitchAxisRaw><Binding Device=\"{NoDevice}\" Key=\"\" /><Inverted Value=\"0\" /></PitchAxisRaw></Root>",Encoding.UTF8);
    }
    void OpenCockpit(bool bound=true)
    {
        if(bound)WriteBindings();
        cockpit??=new();Open();Nav("CockpitNav");
    }
    // The module keeps its named parts to itself, so journeys find them the way a pilot does: by what is on screen.
    T Part<T>(string name) where T:FrameworkElement=>(T)Cockpit.FindName(name);
    string Says(string name)=>new System.Windows.Documents.TextRange(Part<TextBlock>(name).ContentStart,Part<TextBlock>(name).ContentEnd).Text;
    bool Sees(string name)=>Part<FrameworkElement>(name).IsVisible;
    static void Press(ButtonBase button){((IInvokeProvider?)UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)??throw new InvalidOperationException("Not a button")).Invoke();UiTests.Pump();UiTests.Pump();}
    void Tap(string name)=>Press(Part<Button>(name));
    void Tap(string holder,string text)=>Press(UiTests.Visuals<Button>(Part<FrameworkElement>(holder)).First(x=>x.IsVisible&&(AutomationProperties.GetName(x).StartsWith(text)||x.Content as string==text)));
    /// <summary>As with the mouse.</summary>
    void SelectControl(string id){PickKey.ByPointer=true;var key=Part<PanelDrawing>("Panel").Keys[id];((ISelectionItemProvider)UIElementAutomationPeer.CreatePeerForElement(key).GetPattern(PatternInterface.SelectionItem)).Select();key.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));UiTests.Pump();}
    void Find(string text){Part<TextBox>("ActionSearch").Text=text;UiTests.Pump();}
    IReadOnlyList<ActionRow> Found=>Part<ItemsControl>("ActionTiles").Items.OfType<ActionRow>().Concat(Part<ItemsControl>("ActionList").Items.OfType<ActionRow>()).ToArray();
    CockpitStore Saved=>new(root);
    CockpitProfile SavedProfile(string name)=>Saved.Profiles("pz55").Single(x=>x.Name==name);

    /// <summary>A key on the focused element, through WPF's own input.</summary>
    void Strike(Key key)
    {
        var target=(UIElement)Keyboard.FocusedElement;
        foreach(var press in new[]{Keyboard.PreviewKeyDownEvent,Keyboard.KeyDownEvent,Keyboard.KeyUpEvent})
        {
            var args=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(window)!,Environment.TickCount,key){RoutedEvent=press};target.RaiseEvent(args);
            if(args.Handled&&press==Keyboard.PreviewKeyDownEvent)break;
        }
        UiTests.Pump();UiTests.Pump();
    }
    void MakeProfile(string name)
    {
        Answer("Save",check:dialog=>UiTests.Visuals<TextBox>(dialog).Single().Text=name);Tap(Part<FrameworkElement>("NoProfile").IsVisible?"FirstProfileButton":"NewProfileButton");UiTests.Pump();
    }
    void CockpitAssign()
    {
        OpenCockpit();var gameBefore=Directory.GetFiles(Options,"*",SearchOption.AllDirectories).ToDictionary(x=>x,x=>Convert.ToHexString(File.ReadAllBytes(x)));
        assert(Shown("CockpitModule")&&!Shown("GraphicsModule")&&Says("NoProfileTitle")=="This panel has no profile yet."&&!Sees("Story"),"Cockpit opens without a panel or a profile");
        assert(Text("CockpitName")=="No applied profile"&&Text("CockpitSummary").Contains("Switches off"),"Next flight does not invent a Cockpit profile");Shoot("cockpit-empty");
        MakeProfile("Exploration");
        assert(Says("Title")=="PZ55 / Exploration"&&Saved.Profiles("pz55").Count==1&&Part<PanelDrawing>("Panel").Keys.Count==19,"A first profile is created and shows all 19 positions of the panel");
        SelectControl("COWL");assert(Says("SentenceText")=="COWL does nothing yet."&&Sees("RestMain")&&!Sees("QuestionSide"),"Selecting a switch says what it does and asks nothing");Shoot("cockpit-cowl-empty");

        Tap("RestMain");assert(Sees("WhatStep")&&Keyboard.FocusedElement==Part<TextBox>("ActionSearch")&&Found.Count is >8 and <60&&Found.Take(7).All(x=>x.Action.State!=null)&&Says("ActionNote").Contains("Synthetic"),"Assigning asks one question first, with the actions of the active preset");Shoot("cockpit-what");
        Find("scoop");assert(Found.Single().Action.Id=="ToggleCargoScoop","Search finds an action by part of its name");
        Find("ToggleCargoScoop");assert(Found.Single().Action.Id=="ToggleCargoScoop","Search finds an action by Elite’s own ID");
        Find("AnUnlisted");assert(Found.Single().Action.InBindings,"A command only this preset knows can still be found");
        Find("jump");assert(Found.Count==0,"On foot actions are not offered to a ship panel");
        Find("synthetic");assert(Found.Count==60&&Says("ActionNote").StartsWith("60 of 70 shown."),"A long result says how much is shown");Find("scoop");Cockpit.ReadSources();UiTests.Pump();assert(Part<TextBox>("ActionSearch").Text=="scoop"&&Found.Count==1,"Coming back to the window keeps a typed search");Find("zzz");assert(Found.Count==0&&Says("ActionNote").StartsWith("No action matches"),"An empty search explains itself");
        Find("cargo scoop");Strike(Key.Down);assert(Keyboard.FocusedElement is Button {DataContext:ActionRow {Title:"Cargo scoop"}},"Down moves from the search to the first action");Strike(Key.Return);
        assert(Sees("HowStep")&&Says("SentenceText")=="COWL up deploys the cargo scoop. Down retracts it."&&Says("DraftNote").Contains("Saved: nothing"),"Choosing moves on and the sentence says what will happen");
        var facts=Part<ItemsControl>("HowFacts").Items.OfType<FactRow>().ToArray();
        assert(facts[0].Value=="Only when needed","An action Elite reports is matched to the ship");
        assert(Part<PanelDrawing>("Panel").Keys["COWL"] is {Unsaved:true,Assigned:true}&&Text("CockpitMarkText")=="Unsaved","The draft is marked on the switch and on the tab");Shoot("cockpit-how");
        Tap("HowFacts","Change: Presses");Shoot("cockpit-when");Tap("ModeList","On every flip");
        assert(Sees("HowStep")&&Says("SentenceText")=="Each flip of COWL presses Cargo scoop once.","A side question returns to where it was asked");
        Tap("HowFacts","Change: Presses");Tap("ModeList","Only when needed");
        Tap("HowFacts","Change: Sent as");assert(Part<ItemsControl>("RouteList").Items.OfType<ChoiceCard>().Count(x=>x.Chosen)==1,"Exactly one way of sending is chosen");Shoot("cockpit-sent");
        Tap("RouteList","Joystick button");facts=Part<ItemsControl>("HowFacts").Items.OfType<FactRow>().ToArray();
        assert(facts[1].Value=="JOY 2 · vJoy 1","The suggested button skips one Elite already uses: "+facts[1].Value);

        Tap("TryButton");assert(Sees("TryStep")&&Says("PracticeShipText")=="Retracted"&&(string)Part<Button>("PracticeDone").Content=="Skip practice","Practice starts on its own ship and can be skipped");Shoot("cockpit-try");
        Tap("PracticeSwitch");assert(Says("PracticeShipText")=="Deployed"&&Says("PracticeText").StartsWith("Pressed once."),"Up deploys on the practice ship");
        Tap("PracticeSwitch");assert(Says("PracticeShipText")=="Retracted"&&(string)Part<Button>("PracticeDone").Content=="Continue","Down retracts, and both ways have been seen");Shoot("cockpit-tried");
        Tap("PracticeChange");Tap("PracticeSwitch");assert(Says("PracticeText")=="Already deployed. Nothing was pressed.","A switch that catches up with the ship presses nothing");
        Tap("PracticeReport");assert(Says("PracticeShipText")=="No report","A missing report is not shown as retracted");Tap("PracticeSwitch");assert(Says("PracticeText").StartsWith("The ship has not reported."),"Nothing is pressed without a report");Shoot("cockpit-no-report");
        assert(SavedProfile("Exploration").Assignments.Count==0,"Practice saves nothing");
        Tap("PracticeDone");assert(Sees("KeepStep")&&AutomationProperties.GetName(Part<Button>("SaveButton"))=="Save to Exploration","The last question names the profile");Shoot("cockpit-keep");
        Tap("SaveButton");assert(!Sees("QuestionSide")&&Says("SavedText").StartsWith("Saved. Before: nothing.")&&SavedProfile("Exploration").Assignments["COWL"] is {ActionId:"ToggleCargoScoop",Route:RouteKind.Joystick,Mode:PressMode.WhenNeeded},"Saving writes this switch to the local profile");Shoot("cockpit-saved");
        assert(!Shown("CockpitMark")&&Text("CockpitName")=="No applied profile","Saving does not apply");

        SelectControl("PITOT_HEAT");Tap("RestMain");Find("ночное");Tap("ActionResults","Night vision");
        assert(Part<ItemsControl>("HowFacts").Items.OfType<FactRow>().ElementAt(1).Value=="Key "+Chord,"A chord Elite already has is suggested first");Shoot("cockpit-night-vision");
        Tap("TryButton");Tap("PracticeSwitch");assert(Says("PracticeShipText")=="On","Night vision follows the switch in practice");Tap("PracticeDone");Tap("SaveButton");
        assert(SavedProfile("Exploration").Assignments.Count==2&&SavedProfile("Exploration").Assignments["COWL"].ActionId=="ToggleCargoScoop","The second switch leaves the first alone");
        Close();Open();assert(Shown("CockpitModule")&&Says("Title")=="PZ55 / Exploration","The app reopens on Cockpit with its profile");SelectControl("COWL");
        assert(Says("SentenceText")=="COWL up deploys the cargo scoop. Down retracts it."&&Says("SavedText").Contains("JOY 2"),"The saved switch is back with the same button after a restart");
        assert(Directory.GetFiles(Options,"*",SearchOption.AllDirectories).ToDictionary(x=>x,x=>Convert.ToHexString(File.ReadAllBytes(x))).OrderBy(x=>x.Key).SequenceEqual(gameBefore.OrderBy(x=>x.Key)),"Assigning, practising and saving write no game file");Close();
    }
    void CockpitDrafts()
    {
        OpenCockpit();MakeProfile("Exploration");
        void Put(string control,string search,string action){SelectControl(control);Tap("RestMain");Find(search);Tap("ActionResults",action);}
        Put("COWL","cargo scoop","Cargo scoop");Put("PANEL","ship lights","Ship lights");
        assert(Text("CockpitMarkText")=="2 unsaved"&&Text("FlightUnsaved")=="2 unsaved not included","Two switches keep two drafts");
        SelectControl("COWL");assert(Sees("HowStep")&&Says("SentenceText").StartsWith("COWL up deploys"),"Coming back to a switch returns to the same question");
        Nav("PerformanceNav");Nav("GraphicsNav");Nav("CockpitNav");assert(Sees("HowStep")&&Text("CockpitMarkText")=="2 unsaved","Changing module keeps both drafts");Shoot("cockpit-two-drafts");
        Tap("TryButton");Tap("PracticeDone");Tap("KeepStep","Reset this change");
        assert(Says("SentenceText")=="COWL does nothing yet."&&Part<PanelDrawing>("Panel").Keys["PANEL"].Unsaved&&!Part<PanelDrawing>("Panel").Keys["COWL"].Unsaved,"Reset drops this switch only");
        SelectControl("PANEL");Tap("TryButton");Tap("PracticeDone");Tap("SaveButton");
        SelectControl("NAV");Tap("RestMain");Find("ship lights");assert(Found.Single().Note=="On PANEL","A used action says where it is");Tap("ActionResults","Ship lights");
        assert(Sees("MoveStep")&&Says("MoveText")=="Ship lights is on PANEL. PANEL will do nothing.","Taking an action from another switch asks first");Shoot("cockpit-move");
        Tap("MoveButton");SelectControl("PANEL");assert(Says("SavedText").StartsWith("Its action moves to NAV"),"The other switch says its action is about to move");
        SelectControl("NAV");Tap("BackButton");Tap("BackButton");assert(!Sees("QuestionSide")&&AutomationProperties.GetName(Part<Button>("RestMain"))=="Continue"&&Says("DraftNote").StartsWith("Not saved yet"),"Going back keeps the answers");
        Tap("RestMain");Tap("SaveButton");assert(SavedProfile("Exploration").Assignments is {Count:1} moved&&moved.ContainsKey("NAV"),"Saving a move changes both switches together");

        SelectControl("NAV");Tap("ClearButton");assert(Says("SentenceText")=="NAV will do nothing."&&Part<ItemsControl>("KeepFacts").Items.OfType<FactRow>().Single() is {Value:"Nothing",Was:", was Ship lights"},"Clear shows what goes before it goes");Shoot("cockpit-clear");
        Tap("BackButton");assert(Says("SentenceText").StartsWith("NAV up"),"Leaving Clear keeps the switch");
        Tap("ClearButton");Tap("SaveButton");assert(SavedProfile("Exploration").Assignments.Count==0,"Clear is saved like any other change");

        Put("GEAR","landing gear","Landing gear");assert(Says("SentenceText").StartsWith("GEAR down ")&&Part<ItemsControl>("ExampleList").Items.OfType<ExampleRow>().First().Where=="Up","The gear lever is deployed when it is down");Shoot("cockpit-gear");
        Put("IGNITION.START","galaxy map","Galaxy map");assert(Says("SentenceText").StartsWith("Turning to IGNITION START presses"),"A selector position presses when you turn to it");Tap("HowFacts","Change: Presses");
        assert(Part<ItemsControl>("ModeList").Items.OfType<ChoiceCard>().All(x=>(PressMode)x.Choice!=PressMode.WhenNeeded),"A selector position is never offered as on or off");Tap("BackButton");Shoot("cockpit-selector");
        Put("BEACON","chaff","Chaff");Tap("HowFacts","Change: Sent as");Tap("RouteList","Keyboard key");assert(Sees("KeyStep")&&Part<ItemsControl>("FreeKeyList").Items.Count>0,"Free keys are offered");
        Cockpit.Read(new KeyChord("Key_L",[]));UiTests.Pump();assert(!Part<Button>("UseKeyButton").IsEnabled&&Part<ItemsControl>("KeyIssues").Items.OfType<string>().Single().Contains("Landing gear"),"A key Elite uses is named and refused");Shoot("cockpit-key-taken");
        Press(UiTests.Visuals<Button>(Part<ItemsControl>("FreeKeyList")).First());assert(Sees("HowStep")&&Part<ItemsControl>("HowFacts").Items.OfType<FactRow>().ElementAt(1).Value.StartsWith("Key "),"Picking a free key returns to the example");
        assert(Text("CockpitMarkText")=="3 unsaved","Unrelated drafts are still there");

        // An answer in progress waits on its switch.
        SelectControl("TAXI");Tap("RestMain");Find("chaff");SelectControl("STROBE");Tap("RestMain");assert(Part<TextBox>("ActionSearch").Text=="","A new question starts empty");
        SelectControl("TAXI");assert(Sees("WhatStep")&&Part<TextBox>("ActionSearch").Text=="chaff","A typed search is still there after a look at another switch");Tap("BackButton");
        Put("TAXI","heat sink","Heat sink");Tap("HowFacts","Change: Sent as");Tap("RouteList","Another key");Cockpit.Read(new KeyChord("Key_F8",["Key_LeftControl"]));UiTests.Pump();var pressed=Part<TextBox>("KeyBox").Text;
        SelectControl("NAV");SelectControl("TAXI");assert(Sees("KeyStep")&&Part<TextBox>("KeyBox").Text==pressed&&pressed.Contains("F8")&&Part<Button>("UseKeyButton").IsEnabled,"A pressed key is still there after a look at another switch");
        Tap("UseKeyButton");assert(Part<ItemsControl>("HowFacts").Items.OfType<FactRow>().ElementAt(1).Value.Contains("F8"),"The key that waited can be used");Tap("TryButton");Tap("PracticeDone");Tap("KeepStep","Reset this change");

        MakeProfile("Combat");var names=Part<ListBox>("ProfileList");Keyboard.Focus((ListBoxItem)names.ItemContainerGenerator.ContainerFromIndex(names.SelectedIndex));UiTests.Pump();Cockpit.ReadSources();UiTests.Pump();
        assert(Keyboard.FocusedElement is ListBoxItem {IsSelected:true},"Drawing the module again keeps keyboard focus in the profile list");assert(Says("Title")=="PZ55 / Combat"&&Part<ListBox>("ProfileList").Items.OfType<ProfileRow>().Single(x=>x.Name=="Exploration").Pending=="Unsaved changes","Another profile opens beside the drafts of the first");
        Put("COWL","cargo scoop","Cargo scoop");Tap("HowFacts","Change: Sent as");Tap("RouteList","Joystick button");var first=Part<ItemsControl>("HowFacts").Items.OfType<FactRow>().ElementAt(1).Value;Tap("TryButton");Tap("PracticeDone");Tap("SaveButton");
        var list=Part<ListBox>("ProfileList");list.SelectedItem=list.Items.OfType<ProfileRow>().Single(x=>x.Name=="Exploration");UiTests.Pump();
        Put("STROBE","cargo scoop","Cargo scoop");Tap("HowFacts","Change: Sent as");Tap("RouteList","Joystick button");
        assert(Part<ItemsControl>("HowFacts").Items.OfType<FactRow>().ElementAt(1).Value==first,"An action keeps its joystick button in every profile and on every switch");Shoot("cockpit-profiles");
        Answer("KeepAsItIs","cockpit-close");window.Close();UiTests.Pump();assert(window.IsVisible,"Closing with unsaved switches asks first");Close();
    }
    void CockpitOffline()
    {
        cockpit=new(){VJoy=new(VJoyState.NotInstalled,0,0),Panels=0};OpenCockpit(bound:false);MakeProfile("Without anything");SelectControl("COWL");Tap("RestMain");
        assert(Says("ActionNote").Contains("were not found")&&Found.Count is >0 and <60&&Found.All(x=>!x.Action.InBindings),"Without Elite’s files the list falls back to common actions and says so");Shoot("cockpit-no-bindings");
        Find("cargo");Tap("ActionResults","Cargo scoop");Tap("HowFacts","Change: Sent as");
        assert(Part<ItemsControl>("RouteList").Items.OfType<ChoiceCard>().Single(x=>x.Title=="Joystick button") is {Enabled:false},"A joystick button is not offered without vJoy");Shoot("cockpit-no-vjoy");
        Tap("RouteList","Keyboard key");assert(Part<ItemsControl>("FreeKeyList").Items.Count==0&&Says("KeyNote").Contains("were not read"),"No key is called free when the bindings were not read");
        Cockpit.Read(new KeyChord("Key_F9",["Key_LeftControl"]));UiTests.Pump();Tap("UseKeyButton");Tap("TryButton");Tap("PracticeDone");Tap("SaveButton");
        assert(SavedProfile("Without anything").Assignments["COWL"].Route==RouteKind.Keyboard,"The keyboard route works without vJoy and without Elite");
        var file=Directory.GetFiles(Path.Combine(root,"cockpit"),"*.json",SearchOption.AllDirectories).First(x=>File.ReadAllText(x).Contains("Without anything"));var whole=File.ReadAllText(file);Close();File.WriteAllText(file,"{ damaged");Open();
        assert(Says("NoProfileTitle")=="1 profile could not be read."&&!Sees("FirstProfileButton")&&Sees("DamagedActions"),"A damaged profile is not called a missing one");
        assert(Says("ProfilesNote").Contains("could not be read")&&File.ReadAllText(file)=="{ damaged","A damaged profile is reported and left as it is");Shoot("cockpit-damaged");
        Tap("DamagedActions","Try again");assert(File.ReadAllText(file)=="{ damaged"&&Text("StatusText").StartsWith("Still not readable"),"Trying again changes nothing");
        File.WriteAllText(file,whole);Tap("DamagedActions","Try again");assert(Says("Title")=="PZ55 / Without anything","A repaired profile opens");Close();
    }

    FlightView Flight=>Part<FlightView>("Flight");
    T Step<T>(string name) where T:FrameworkElement=>(T)Flight.FindName(name);
    string Tells(string name)=>new System.Windows.Documents.TextRange(Step<TextBlock>(name).ContentStart,Step<TextBlock>(name).ContentEnd).Text;
    void Stage(string title){Press(UiTests.Visuals<Button>(Step<ItemsControl>("StageList")).Single(x=>AutomationProperties.GetName(x).StartsWith(title)));}
    static bool Until(Func<bool> met,double seconds=6){var end=DateTime.UtcNow.AddSeconds(seconds);while(DateTime.UtcNow<end){UiTests.Pump();if(met())return true;Thread.Sleep(15);}return met();}
    void Assign(string control,string search,string action,string? route=null)
    {
        SelectControl(control);Tap("RestMain");Find(search);Tap("ActionResults",action);
        if(route!=null){Tap("HowFacts","Change: Sent as");Tap("RouteList",route);}
        Tap("TryButton");Tap("PracticeDone");Tap("SaveButton");
    }
    void Tick(CheckBox box){((IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(box).GetPattern(PatternInterface.Toggle)).Toggle();box.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));UiTests.Pump();UiTests.Pump();}
    /// <summary>Picks a preset the way Elite records the pilot's choice.</summary>
    void ChooseInElite(string preset){File.WriteAllText(Path.Combine(Options,"Bindings","StartPreset.4.start"),string.Join("\n",Enumerable.Repeat(preset,4)));Nav("CockpitNav");}

    void CockpitSetup()
    {
        OpenCockpit();MakeProfile("Exploration");Assign("COWL","cargo scoop","Cargo scoop","Joystick button");
        assert(AutomationProperties.GetName(Part<Button>("RestMain"))=="Use it in flight…"&&Says("SavedText").EndsWith("Not in use yet."),"A saved switch says it is not in use yet");
        var folder=Path.Combine(Options,"Bindings");var own=File.ReadAllBytes(Path.Combine(folder,"Synthetic.4.2.binds"));var start=File.ReadAllBytes(Path.Combine(folder,"StartPreset.4.start"));
        Tap("RestMain");assert(Flight.IsVisible&&Step<StackPanel>("ApplyStage").IsVisible&&Step<ItemsControl>("ApplyRows").Items.OfType<ChangeRow>().Single() is {Name:"COWL",Now:"Nothing"} change&&change.After.StartsWith("Cargo scoop"),"Use in flight starts with what changes on the panel");Shoot("flight-apply");
        Press(Step<Button>("ApplyButton"));assert(Text("CockpitName")=="Exploration"&&Step<StackPanel>("SetupStage").IsVisible&&cockpit!.Sent.IsEmpty,"Applying names the profile for the next flight and sends nothing");
        assert(Step<ItemsControl>("SetupRows").Items.OfType<SetupLine>().Single() is {Primary:"Home"} line&&line.After=="Empty  →  JOY 2 · vJoy 1","Setup shows the primary that stays and the secondary it fills");Shoot("flight-setup");
        Step<TextBox>("CopyName").Text="Synthetic";UiTests.Pump();assert(!Step<Button>("WriteButton").IsEnabled&&Tells("SetupWarning").Contains("already has a preset"),"A name Elite already uses is refused");
        running=true;Step<TextBox>("CopyName").Text="Synthetic Console";UiTests.Pump();assert(!Step<Button>("WriteButton").IsEnabled&&Tells("SetupWarning").StartsWith("Close Elite first"),"Nothing is written while Elite runs");assert(Text("FlightGame")=="Elite is running","The line above knows it at the same moment");Shoot("flight-setup-running");
        running=false;assert(Until(()=>Text("FlightGame")=="Elite is closed"&&Tells("SetupWarning")==""&&Step<Button>("WriteButton").IsEnabled),"Both follow when Elite closes, without a click");Press(Step<Button>("WriteButton"));
        var copy=Path.Combine(folder,"Synthetic Console.4.2.binds");
        assert(File.Exists(copy)&&File.ReadAllBytes(Path.Combine(folder,"Synthetic.4.2.binds")).SequenceEqual(own)&&File.ReadAllBytes(Path.Combine(folder,"StartPreset.4.start")).SequenceEqual(start),"The copy is a new file, and the pilot’s preset and choice stay as they are: "+Text("StatusText")+" / "+Tells("SetupWarning"));
        assert(Tells("SetupQuestion")=="Choose Synthetic Console in Elite"&&!Step<Button>("WriteButton").IsVisible,"The next step belongs to the pilot in Elite");Shoot("flight-choose");
        Press(Step<Button>("UndoButton"));assert(!File.Exists(copy)&&Step<Button>("WriteButton").IsVisible,"Undo removes the copy");
        Press(Step<Button>("WriteButton"));File.AppendAllText(copy," ");Press(Step<Button>("UndoButton"));assert(File.Exists(copy)&&Text("StatusText").StartsWith("The files changed"),"A copy changed by someone else is not undone");
        File.WriteAllBytes(copy,File.ReadAllBytes(copy)[..^1]);Nav("CockpitNav");ChooseInElite("Synthetic Console");
        Stage("Set up in Elite");assert(Tells("SetupQuestion")=="Elite has every key and button.","Once Elite uses the copy, setup is done");
        Stage("Check in Elite");assert(Keyboard.FocusedElement is Button {DataContext:StageCard {Stage:FlightStage.Check}},"Keyboard focus stays on the chosen step");var row=Step<ItemsControl>("CheckRows").Items.OfType<CheckRow>().Single();assert(row is {CanConfirm:true,Confirmed:false},"The pilot confirms each one");Shoot("flight-check");
        Stage("Turn the switches on");assert(!Step<Button>("UseButton").IsEnabled,"Switches stay off until everything is confirmed");
        Stage("Check in Elite");Tick(UiTests.Visuals<CheckBox>(Step<ItemsControl>("CheckRows")).Single());assert(Step<StackPanel>("UseStage").IsVisible&&Step<Button>("UseButton").IsEnabled&&cockpit!.Sent.IsEmpty,"After the last tick the switches can be turned on, and are not");Shoot("flight-use");
        Press(UiTests.Visuals<Button>(Flight).First(x=>x.Content as string=="‹  Back"));assert(!Flight.IsVisible&&Part<Grid>("Editor").IsVisible,"Back returns to the switches");

        // An occupied secondary is replaced in the copy only, and only when ticked.
        Assign("PITOT_HEAT","night vision","Night vision","Joystick button");Tap("RestMain");Press(Step<Button>("ApplyButton"));
        var busy=Step<ItemsControl>("SetupRows").Items.OfType<SetupLine>().Single(x=>x.Name=="Night vision");assert(busy.ReplaceShown==Visibility.Visible&&busy.ReplaceText.Contains(Chord)&&!Step<Button>("WriteButton").IsEnabled,"Replacing a key needs a tick");Shoot("flight-replace");
        Tick(UiTests.Visuals<CheckBox>(Step<ItemsControl>("SetupRows")).Single(x=>x.IsVisible));assert(Step<Button>("WriteButton").IsEnabled,"The tick allows it");
        // The tick belongs to what was on screen when it was made.
        CheckBox Agree()=>UiTests.Visuals<CheckBox>(Step<ItemsControl>("SetupRows")).Single(x=>x.IsVisible);
        Step<TextBox>("CopyName").Text="Another name";UiTests.Pump();assert(Agree().IsChecked==false&&!Step<Button>("WriteButton").IsEnabled,"Another copy asks again");
        var suggested=Step<TextBox>("CopyName");suggested.Text="Synthetic Console 2";UiTests.Pump();Tick(Agree());
        var source=Path.Combine(folder,"Synthetic Console.4.2.binds");var inUse=File.ReadAllBytes(source);File.WriteAllText(source,File.ReadAllText(source).Replace("Key_F5","Key_F6"));Nav("CockpitNav");
        assert(Agree().IsChecked==false&&Agree().Content is string now&&now.Contains("F6")&&!Step<Button>("WriteButton").IsEnabled,"A slot that changed after the tick asks again");
        File.WriteAllBytes(source,inUse);Nav("CockpitNav");Tick(Agree());Press(Step<Button>("WriteButton"));
        assert(File.Exists(Path.Combine(folder,"Synthetic Console 2.4.2.binds"))&&File.ReadAllBytes(source).SequenceEqual(inUse)&&Tells("SetupQuestion")=="Choose Synthetic Console 2 in Elite","The copy Elite uses is left alone, and the change goes to the next one");ChooseInElite("Synthetic Console 2");assert(!Step<Button>("UndoButton").IsVisible,"No undo is offered for a copy Elite uses");ChooseInElite("Synthetic Console");Shoot("flight-next-copy");
        // A typed name is for a copy of the preset that was on the page.
        Step<TextBox>("CopyName").Text="Mine";UiTests.Pump();Nav("CockpitNav");assert(Step<TextBox>("CopyName").Text=="Mine","Reading the same preset again keeps the name");
        ChooseInElite("Synthetic Console 2");assert(Step<TextBox>("CopyName").Text is not "Mine" and not "","Another preset gets a name of its own: "+Step<TextBox>("CopyName").Text);Close();
    }
    /// <summary>Buttons saved on two vJoy devices. Only one can hear the console, so the other is never written as if it could.</summary>
    void TwoVJoys()
    {
        OpenCockpit();var fake=cockpit!;MakeProfile("Two devices");Assign("COWL","cargo scoop","Cargo scoop","Joystick button");
        fake.VJoy=new(VJoyState.Ready,2,20);Nav("CockpitNav");Assign("PITOT_HEAT","night vision","Night vision","Joystick button");
        fake.VJoy=new(VJoyState.NotInstalled,0,0);Nav("CockpitNav");Tap("FlightButton");Press(Step<Button>("ApplyButton"));Stage("Set up in Elite");
        assert(Tells("SetupWarning").StartsWith("These switches use buttons of more than one vJoy device")&&!Step<Button>("WriteButton").IsEnabled&&!Step<Expander>("ManualSetup").IsVisible,"Without vJoy nobody can say which device it is: "+Tells("SetupWarning"));Shoot("flight-two-devices");
        fake.VJoy=new(VJoyState.Ready,2,20);Nav("CockpitNav");
        Tick(UiTests.Visuals<CheckBox>(Step<ItemsControl>("SetupRows")).Single(x=>x.IsVisible));
        assert(Step<ItemsControl>("SetupRows").Items.OfType<SetupLine>().Single(x=>x.Name=="Cargo scoop").After.EndsWith("vJoy 1, not written")&&Step<ItemsControl>("SetupRows").Items.OfType<SetupLine>().Single(x=>x.Name=="Night vision").After.EndsWith("vJoy 2")&&Tells("SetupWarning").StartsWith("Cargo scoop cannot be written.")&&Step<Button>("WriteButton").IsEnabled&&Tells("ManualText").Contains("Night vision")&&!Tells("ManualText").Contains("Cargo scoop"),"With vJoy back the other button is named and left out: "+Tells("SetupWarning")+" "+Tells("ManualText"));Shoot("flight-other-device");
        Press(Step<Button>("WriteButton"));var copy=File.ReadAllText(Path.Combine(Options,"Bindings","Synthetic Console.4.2.binds"));assert(copy.Contains("Joy_")&&fake.Sent.IsEmpty,"The one that fits is written");assert(Tells("SetupQuestion")=="Choose Synthetic Console in Elite"&&Step<StackPanel>("SetupTable").IsVisible&&Tells("SetupWarning").StartsWith("Cargo scoop cannot be written."),"The one that is missing stays named beside the next step");Shoot("flight-other-device-written");Stage("Check in Elite");Shoot("flight-other-device-check");
        // A profile whose only button belongs to the other device gets nothing from this copy.
        Press(UiTests.Visuals<Button>(Flight).First(x=>x.Content as string=="‹  Back"));MakeProfile("Scoop only");Assign("COWL","cargo scoop","Cargo scoop","Joystick button");Tap("FlightButton");Press(Step<Button>("ApplyButton"));Stage("Set up in Elite");
        assert(Tells("SetupQuestion")=="Let Elite hear the switches?"&&Step<ItemsControl>("SetupRows").IsVisible&&Tells("SetupWarning").StartsWith("Cargo scoop cannot be written.")&&!Step<Button>("WriteButton").IsEnabled,"A copy without its route is not offered: "+Tells("SetupQuestion")+" "+Tells("SetupWarning"));Shoot("flight-copy-without");
        // The preset no longer names vJoy itself, so what the copy keeps could be either device. Both would react to JOY 2.
        var mine=Path.Combine(Options,"Bindings","Synthetic.4.2.binds");File.WriteAllText(mine,File.ReadAllText(mine).Replace("Device=\"vJoy\" Key=\"Joy_1\"","Device=\"{NoDevice}\" Key=\"\""));fake.VJoy=new(VJoyState.Ready,1,20);Nav("CockpitNav");
        assert(Tells("SetupWarning").StartsWith("In this copy, Night vision on JOY 2 has no vJoy device number, so it may also react to the button for Cargo scoop. Change one")&&Step<ItemsControl>("SetupRows").Items.OfType<SetupLine>().Single(x=>x.Name=="Night vision").After=="JOY 2, in the copy"&&!Step<Button>("WriteButton").IsEnabled&&File.ReadAllText(Path.Combine(Options,"Bindings","Synthetic Console.4.2.binds"))==copy,"Two actions on one button are named and not written: "+Tells("SetupWarning"));Shoot("flight-copy-conflict");
        Step<TextBox>("CopyName").Text="Scoop";UiTests.Pump();assert(Step<Button>("WriteButton").IsEnabled&&!Tells("SetupWarning").StartsWith("In this copy"),"Another name is a way out: "+Tells("SetupWarning"));Press(Step<Button>("WriteButton"));assert(File.Exists(Path.Combine(Options,"Bindings","Scoop.4.2.binds")),"The new copy is written");
        // Another profile wants the same action on its key. The button it takes out of the copy is named before the write.
        Press(UiTests.Visuals<Button>(Flight).First(x=>x.Content as string=="‹  Back"));MakeProfile("Scoop by key");Assign("COWL","cargo scoop","Cargo scoop","Key Home");Assign("BEACON","ship lights","Ship lights","Joystick button");Tap("FlightButton");Press(Step<Button>("ApplyButton"));Stage("Set up in Elite");
        Step<TextBox>("CopyName").Text="Scoop";UiTests.Pump();assert(Tells("SetupLeaves").Contains("Cargo scoop on JOY 2 · vJoy 1")&&Step<Button>("WriteButton").IsEnabled,"What an update takes out is named: "+Tells("SetupLeaves")+" / "+Tells("SetupWarning"));Shoot("flight-copy-leaves");
        Step<TextBox>("CopyName").Text="Another";UiTests.Pump();assert(Tells("SetupLeaves")=="","A new copy takes nothing out");
        // The pilot changed what an agreed replacement stood on. Only a new tick saves it.
        File.WriteAllText(mine,File.ReadAllText(mine).Replace("Key_F5","Key_F6"));Step<TextBox>("CopyName").Text="Synthetic Console";Nav("CockpitNav");
        assert(Step<Button>("WriteButton").IsEnabled&&Tells("SetupLeaves").Contains("Night vision on JOY 2. Tick it above to keep it"),"An old agreement that no longer holds is not lost in silence: "+Tells("SetupLeaves")+" / "+Tells("SetupWarning"));Shoot("flight-copy-tick");
        assert(Step<ItemsControl>("SetupRows").Items.OfType<SetupLine>().Single(x=>x.Name=="Cargo scoop").After=="Not needed","An action whose own key does the work needs no second one");
        Tick(UiTests.Visuals<CheckBox>(Step<ItemsControl>("SetupRows")).Single(x=>x.IsVisible));assert(Tells("SetupLeaves")=="","The tick saves it");
        Press(Step<Button>("WriteButton"));var made=System.Xml.Linq.XDocument.Load(Path.Combine(Options,"Bindings","Synthetic Console.4.2.binds")).Root!;string Second(string action)=>(string)made.Element(action)!.Element("Secondary")!.Attribute("Key")!;
        assert(Second("NightVisionToggle")=="Joy_2"&&Second("ShipSpotLightToggle")=="Joy_1"&&Second("ToggleCargoScoop")=="","The whole copy is as the page said: "+Second("NightVisionToggle")+" "+Second("ShipSpotLightToggle")+" "+Second("ToggleCargoScoop"));Close();
    }
    /// <summary>What a write does depends on the ticks, so the page says it again after each one.</summary>
    void TicksDecide()
    {
        void Key(string control,string search,string action,KeyChord keys)
        {
            SelectControl(control);Tap("RestMain");Find(search);Tap("ActionResults",action);Tap("HowFacts","Change: Sent as");Tap("RouteList","Another key");Cockpit.Read(keys);UiTests.Pump();Tap("UseKeyButton");
            Tap("TryButton");Tap("PracticeDone");Tap("SaveButton");
        }
        CheckBox Box(string name)=>UiTests.Visuals<CheckBox>(Step<ItemsControl>("SetupRows")).Single(x=>x.IsVisible&&((SetupLine)x.DataContext).Name==name);
        OpenCockpit();MakeProfile("First");Key("COWL","cargo scoop","Cargo scoop",new("Key_H",["Key_LeftShift"]));Tap("FlightButton");Press(Step<Button>("ApplyButton"));Stage("Set up in Elite");Press(Step<Button>("WriteButton"));ChooseInElite("Synthetic Console");
        Press(UiTests.Visuals<Button>(Flight).First(x=>x.Content as string=="‹  Back"));MakeProfile("Second");Assign("COWL","cargo scoop","Cargo scoop","Joystick button");Key("PITOT_HEAT","night vision","Night vision",new("Key_H",[]));
        Tap("FlightButton");Press(Step<Button>("ApplyButton"));Stage("Set up in Elite");assert(!Step<Button>("WriteButton").IsEnabled&&Tells("SetupWarning").StartsWith("Tick a key"),"Nothing is ticked yet: "+Tells("SetupWarning"));
        var night=Box("Night vision");night.Focus();Tick(night);
        assert(!Step<Button>("WriteButton").IsEnabled&&Tells("SetupWarning").Contains("Cargo scoop")&&Tells("SetupWarning").Contains("would react to the same key or button. Tick the other replacement too"),"One tick alone makes two actions clash, and the page says what helps: "+Tells("SetupWarning"));
        assert(Keyboard.FocusedElement is CheckBox{DataContext:SetupLine{Name:"Night vision",Allow:true}},"The tick keeps the keyboard");Shoot("flight-tick-other");
        Tick(Box("Cargo scoop"));assert(Step<Button>("WriteButton").IsEnabled&&Tells("SetupWarning")==""&&Tells("SetupLeaves").StartsWith("Synthetic Console has what this copy will not: Cargo scoop on Shift+H"),"Both ticks are fine, and what the copy in use had is named: "+Tells("SetupWarning")+" / "+Tells("SetupLeaves"));Shoot("flight-not-carried");
        Press(Step<Button>("WriteButton"));assert(Text("StatusText").Contains("is written"),"The write does what the page said: "+Text("StatusText"));Close();
    }
    void TurnOn(){Press(Step<Button>("UseButton"));Until(()=>FlightWords.IsLive(Get<CockpitFlight>("flight").Now));}
    void CockpitFlying()
    {
        OpenCockpit();var fake=cockpit!;fake.Heard["JOY 2"]="ToggleCargoScoop";fake.Heard["Key_F5+Key_LeftControl+Key_LeftShift"]="NightVisionToggle";
        MakeProfile("Exploration");Assign("COWL","cargo scoop","Cargo scoop","Joystick button");Assign("PITOT_HEAT","night vision","Night vision");
        assert(Until(()=>Says("DevicePresence")=="Connected"),"A connected panel is found without being opened");
        Tap("WatchButton");Until(()=>Get<CockpitFlight>("flight").Now.State==FlightState.Watching);fake.Move("BAT",Position.Off);Until(()=>Part<PanelDrawing>("Panel").Keys["BAT"].Position==Position.Off);fake.Move("NAV",Position.On);
        assert(Until(()=>Says("SentenceText")=="NAV does nothing yet.")&&Part<PanelDrawing>("Panel").Keys["NAV"].Position==Position.On&&fake.Sent.IsEmpty,"Moving a real switch selects it and sends nothing");Shoot("flight-watch");fake.Move("NAV",Position.Off);UiTests.Pump();Tap("WatchButton");

        Tap("FlightButton");Press(Step<Button>("ApplyButton"));Press(Step<Button>("WriteButton"));ChooseInElite("Synthetic Console");Stage("Check in Elite");
        foreach(var _ in Enumerable.Range(0,2))Tick(UiTests.Visuals<CheckBox>(Step<ItemsControl>("CheckRows")).First(x=>x.IsChecked!=true));
        TurnOn();assert(Until(()=>Shown("StopSwitchesButton"))&&Text("CockpitSummary").Contains("starting")&&Tells("UseQuestion")=="The switches are waiting."&&fake.Sent.IsEmpty,"Turning the switches on waits and offers Stop on every screen");Shoot("flight-starting");
        fake.Fly();fake.Move("COWL",Position.On);assert(Until(()=>Text("CockpitSummary").EndsWith("Switches on"))&&fake.Sent.IsEmpty,"The first report is only read, even with a switch up");assert(Text("FlightGame")=="Elite is running","The line above and the switches agree that Elite runs");Shoot("flight-on");
        Press(UiTests.Visuals<Button>(Flight).First(x=>x.Content as string=="‹  Back"));SelectControl("COWL");
        assert(Until(()=>Says("LiveText")=="Now up. The ship reports retracted. Move the switch to match. That sends nothing."),"The switch and the ship are shown as two facts: "+Says("LiveText"));Shoot("flight-mismatch");
        fake.Move("COWL",Position.Off);assert(Until(()=>Says("LiveText")=="Now down. The ship reports retracted.")&&fake.Sent.IsEmpty,"Matching the ship by hand sends nothing");
        fake.Move("COWL",Position.On);assert(Until(()=>Says("LiveText")=="Now up. The ship reports deployed.")&&Until(()=>fake.Sent.Count==2)&&fake.Sent.SequenceEqual(["down JOY 2","up JOY 2"]),"One flip gives one press of one button");assert(!Text("StatusText").Contains("Nothing is sent"),"The status bar does not deny a press");Shoot("flight-sent");
        fake.Move("PITOT_HEAT",Position.On);assert(Until(()=>fake.Sent.Count==4)&&fake.Sent.ElementAt(2).Contains("Key_F5"),"Night vision uses its key, not the joystick");
        fake.Answers=false;fake.Move("COWL",Position.Off);assert(Until(()=>Says("LiveText").Contains("Waiting for the ship"))&&Until(()=>Says("LiveText").Contains("did not answer"),8)&&fake.Sent.Count==6,"No answer is reported and not retried");Shoot("flight-no-answer");
        fake.Focused=false;assert(Until(()=>Text("CockpitSummary").EndsWith("waiting")),"Losing Elite pauses the switches");fake.Move("PITOT_HEAT",Position.Off);Thread.Sleep(200);UiTests.Pump();fake.Focused=true;Until(()=>Text("CockpitSummary").EndsWith("Switches on"));
        assert(fake.Sent.Count==6,"A movement made while waiting is not sent later");
        Nav("GraphicsNav");assert(Shown("StopSwitchesButton"),"Stop is there in Graphics too");Shoot("flight-graphics");Click("StopSwitchesButton");assert(Until(()=>!Shown("StopSwitchesButton"))&&Text("CockpitSummary").EndsWith("Switches stopped"),"Stop stops at once");
        fake.Move("COWL",Position.On);Thread.Sleep(100);UiTests.Pump();assert(fake.Sent.Count==6,"Nothing is sent after Stop");
        Nav("CockpitNav");Tap("FlightButton");Stage("Turn the switches on");TurnOn();fake.Move("BEACON",Position.On);Until(()=>Text("CockpitSummary").EndsWith("Switches on"));fake.Mapper="SPAD.neXt";
        assert(Until(()=>Tells("UseText").StartsWith("Another mapper started."))&&!Shown("StopSwitchesButton")&&fake.Sent.Count==6,"A second mapper stops the switches and is explained");Shoot("flight-stopped");fake.Mapper="EliteGraphicsConsole";Until(()=>false,1.5);Cockpit.ReadSources();TurnOn();assert(Until(()=>Step<ItemsControl>("GateRows").Items.OfType<GateRow>().Any(x=>x.State=="Close the other Elite Console first")),"A second console is named as one");Click("StopSwitchesButton");

        // A button that does not come up is never called stopped.
        fake.Mapper=null;fake.Answers=true;TurnOn();fake.Move("BEACON",Position.Off);Until(()=>Text("CockpitSummary").EndsWith("Switches on"));fake.Sticks=true;fake.Move("COWL",Position.Off);
        assert(Until(()=>Text("CockpitSummary").EndsWith("May still be down: JOY 2"))&&Shown("StopSwitchesButton")&&Get<Button>("StopSwitchesButton").Content as string=="Let go again"&&Tells("UseText").StartsWith("JOY 2 may still be down."),"A button that may still be down is named, and Stop stays: "+Text("CockpitSummary"));assert(!Text("StatusText").Contains("stopped"),"The status bar does not say stopped while a button may be down");Shoot("flight-stuck");
        Click("StopSwitchesButton");assert(Shown("StopSwitchesButton")&&Text("StatusText").StartsWith("JOY 2 may still be down."),"Trying again does not claim success");
        fake.Sticks=false;var sent=fake.Sent.Count(x=>x.StartsWith("down"));Click("StopSwitchesButton");assert(Until(()=>!Shown("StopSwitchesButton"))&&fake.Sent.Count(x=>x.StartsWith("down"))==sent&&Tells("UseQuestion")=="The switches stopped.","Once it is up, the console says stopped and has pressed nothing new");

        // Elite closes while the switches are on. Nothing waits for the three second check.
        TurnOn();fake.Move("BEACON",Position.On);Until(()=>Text("CockpitSummary").EndsWith("Switches on"));assert(Text("FlightGame")=="Elite is running","Elite runs before it closes");fake.Running=false;
        assert(Until(()=>Text("CockpitSummary").EndsWith("Switches stopped"))&&Text("FlightGame")=="Elite is closed"&&Tells("UseText").StartsWith("Elite closed."),"When Elite closes, the line, the page and the switches say so together: "+Text("FlightGame")+" / "+Tells("UseText"));Shoot("flight-closed");OpenDash();assert(Text("DetailsGame").StartsWith("Elite reads these files when it starts.")&&Dash("Cockpit").Problem.StartsWith("Elite closed."),"The dashboard tells the same");Click("FlightStrip");
        Close();cockpit=new();Open();assert(Text("CockpitSummary").EndsWith("Switches off")&&Text("CockpitName")=="Exploration"&&cockpit.Sent.IsEmpty,"A restart keeps the applied profile and leaves the switches off");Close();
    }

    /// <summary>Text on screen that is wider than its place and has no ellipsis to say so.</summary>
    IEnumerable<string> CutShort()
    {
        foreach(var text in UiTests.Visuals<TextBlock>(window).Where(x=>x.IsVisible&&x.TextWrapping==TextWrapping.NoWrap&&x.TextTrimming==TextTrimming.None&&x.Text.Trim().Length>0))
        {
            var free=new TextBlock{Text=text.Text,FontFamily=text.FontFamily,FontSize=text.FontSize};System.Windows.Media.TextOptions.SetTextFormattingMode(free,System.Windows.Media.TextFormattingMode.Display);free.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            if(free.DesiredSize.Width>text.ActualWidth+1.5)yield return text.Text;
        }
    }
    /// <summary>What is on screen inside a part, as colours.</summary>
    (double Contrast,int Strong) Ink(FrameworkElement part)
    {
        var content=(FrameworkElement)window.Content;content.IsHitTestVisible=false;Mouse.Synchronize();UiTests.Pump();
        var shot=new System.Windows.Media.Imaging.RenderTargetBitmap((int)content.ActualWidth*2,(int)content.ActualHeight*2,192,192,System.Windows.Media.PixelFormats.Pbgra32);shot.Render(window);content.IsHitTestVisible=true;
        var at=part.TransformToAncestor(window).TransformBounds(new Rect(part.RenderSize));var box=new Int32Rect((int)(at.X*2),(int)(at.Y*2),(int)(at.Width*2),(int)(at.Height*2));var raw=new int[box.Width*box.Height];shot.CopyPixels(box,raw,box.Width*4,0);
        static double Light(int colour){double One(int v){var x=v/255d;return x<=.03928?x/12.92:Math.Pow((x+.055)/1.055,2.4);}return .2126*One(colour>>16&255)+.7152*One(colour>>8&255)+.0722*One(colour&255);}
        var back=Light(raw.GroupBy(x=>x).MaxBy(x=>x.Count())!.Key);double Against(int x){var light=Light(x);return (Math.Max(light,back)+.05)/(Math.Min(light,back)+.05);}
        return (raw.Max(Against),raw.Count(x=>Against(x)>=4.5));
    }
    /// <summary>The control that gets a press at this point of the panel, asked from the window as the pointer does.</summary>
    string? Hitting(PanelDrawing panel,Point point)
    {
        var top=(UIElement)window.Content;var hit=top.InputHitTest(panel.TranslatePoint(point,top)) as DependencyObject;while(hit is not(null or PanelKey or PanelDrawing))hit=System.Windows.Media.VisualTreeHelper.GetParent(hit);
        return hit is PanelKey key?key.Control.Id:hit is PanelDrawing?panel.Owner(point) is PanelDrawing.Dial?PanelDrawing.Dial:null:null;
    }
    /// <summary>A switch stands out of the plate. A press on any visible part of it is its own, also where that part lies over the plate of its neighbour.</summary>
    void RaisedParts()
    {
        cockpit=new();OpenCockpit();var panel=Part<PanelDrawing>("Panel");var moving=panel.Keys.Keys.Where(x=>!x.StartsWith("IGNITION")).ToArray();
        void Everywhere(string state)
        {
            foreach(var (width,height) in new[]{(1120,760),(1440,940)})foreach(var position in new[]{Position.On,Position.Off,Position.Unknown})foreach(var chosen in new string?[]{null,"BAT"})
            {
                window.Width=width;window.Height=height;foreach(var key in panel.Keys.Values)key.IsChecked=key.Control.Id==chosen;foreach(var id in moving)panel.Keys[id].Position=position;UiTests.Pump();
                var (a,b)=(panel.Within("BAT",0,0),panel.Within("BAT",1,1));var (c,d)=(PanelArt.Within("BAT",0,0),PanelArt.Within("BAT",1,1));var scale=(b.X-a.X)/(d.X-c.X);Point On(Point at)=>new(a.X+(at.X-c.X)*scale,a.Y+(at.Y-c.Y)*scale);
                // What is painted last is what the pilot sees.
                var order=moving.OrderBy(x=>x==chosen).ToArray();var wrong=new List<string>();var tried=0;
                foreach(var id in moving)foreach(var shape in PanelArt.Of(id,position).Where(x=>x.Tone!=PanelTone.Line))
                {
                    var box=shape.Shape.Bounds;
                    for(var i=1;i<6;i++)for(var j=1;j<6;j++)
                    {
                        var at=new Point(box.X+box.Width*i/6,box.Y+box.Height*j/6);if(!shape.Shape.FillContains(at))continue;
                        var seen=order.Last(x=>PanelArt.Of(x,position).Any(y=>y.Tone!=PanelTone.Line&&y.Shape.FillContains(at)));tried++;var hit=Hitting(panel,On(at));if(hit!=seen)wrong.Add($"{seen} at {at.X:0},{at.Y:0} gave {hit??"nothing"}");
                    }
                }
                assert(tried>150&&wrong.Count==0,$"{state}: a press on a part that stands out is its own, {position} at {width} with {chosen??"nothing"} chosen: {string.Join(", ",wrong.Take(6))}");
                // The edge of BAT that leans over the plate of ALT.
                if(position==Position.On)assert(Hitting(panel,On(PanelArt.See(222.5,64,8+(64-43.5)/22*17)))=="BAT",$"{state}: the raised edge of BAT is BAT at {width}");
            }
        }
        Everywhere("without a profile");
        // The knob is none of its five positions, so it asks.
        var dial=panel.Within("IGNITION.L",.5,.5);dial=new(dial.X,(panel.Within("IGNITION.OFF",.5,1).Y+panel.Within("IGNITION.START",.5,1).Y)/2+20);var open=()=>Get<CockpitView>("CockpitModule").StopMenu;string[] Offered()=>[..open()!.Items.OfType<MenuItem>().Skip(1).Select(x=>(string)x.Header)];
        assert(Hitting(panel,dial)==PanelDrawing.Dial,"The knob answers on its own");panel.Press(dial);UiTests.Pump();assert(open() is {IsOpen:true}&&Offered().SequenceEqual(["OFF","R","L","BOTH/ ALL","START"])&&panel.Keys.Where(x=>x.Key.StartsWith("IGNITION")).All(x=>x.Value.IsChecked!=true),"A press on the knob asks which position, and takes none: "+string.Join(", ",Offered()));
        var choice=open()!.Items.OfType<MenuItem>().Skip(1).ElementAt(3);choice.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));open()!.IsOpen=false;UiTests.Pump();assert(panel.Keys["IGNITION.BOTH"].IsChecked==true&&Says("NoProfileControl").Length>0,"The chosen position opens, also without a profile");
        MakeProfile("Exploration");Assign("IGNITION.START","hardpoints","Hardpoints");Everywhere("with a profile");Tap("AllButton");
        Until(()=>Says("DevicePresence")=="Connected");Tap("WatchButton");Until(()=>Get<CockpitFlight>("flight").Now.State==FlightState.Watching);cockpit!.Move("IGNITION.R",Position.On);Until(()=>panel.Stop=="IGNITION.R");
        dial=new(panel.Within("IGNITION.L",.5,.5).X,(panel.Within("IGNITION.OFF",.5,1).Y+panel.Within("IGNITION.START",.5,1).Y)/2+20);panel.Press(dial);UiTests.Pump();assert(Offered()[4]=="START  ·  Hardpoints"&&Offered()[1]=="R  ·  nothing assigned  ·  turned here now"&&panel.Keys["IGNITION.R"].IsChecked!=true,"It says what each does and where the selector stands, and still asks: "+string.Join(", ",Offered()));
        // Chosen with the keyboard, the position has its frame. With the pointer it has none, and Escape takes nothing.
        void Choice(Key? key){var ask=open()!;if(key is {} press){var source=PresentationSource.FromVisual(ask)!;ask.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,source,0,press){RoutedEvent=Keyboard.PreviewKeyDownEvent});}else ask.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=Mouse.PreviewMouseDownEvent});if(key!=Key.Escape)ask.Items.OfType<MenuItem>().Skip(1).ElementAt(2).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));ask.IsOpen=false;UiTests.Pump();UiTests.Pump();}
        Choice(Key.Return);Until(()=>panel.Keys["IGNITION.L"].IsKeyboardFocused,5);assert(panel.Keys["IGNITION.L"] is {IsChecked:true,IsKeyboardFocused:true,Ringed:true},$"Chosen with the keyboard: chosen, focused, framed: {panel.Keys["IGNITION.L"].IsChecked} {panel.Keys["IGNITION.L"].IsKeyboardFocused} {panel.Keys["IGNITION.L"].Ringed} / {Keyboard.FocusedElement} / {open()!.IsOpen}");Tap("AllButton");
        void Ask(){var (l,o,s)=(panel.Within("IGNITION.L",.5,.5),panel.Within("IGNITION.OFF",.5,1),panel.Within("IGNITION.START",.5,1));panel.Press(new(l.X,(o.Y+s.Y)/2+20));UiTests.Pump();}
        Ask();Choice(null);Until(()=>panel.Keys["IGNITION.L"].IsKeyboardFocused,5);assert(panel.Keys["IGNITION.L"] is {IsChecked:true,IsKeyboardFocused:true,Ringed:false},"Chosen with the pointer: no frame");Tap("AllButton");Ask();Choice(Key.Escape);assert(panel.Keys.Values.All(x=>x.IsChecked!=true),"Escape chooses none");Ask();
        var menu=open()!;UiTests.CaptureElement((FrameworkElement)System.Windows.Media.VisualTreeHelper.GetChild(menu,0),Path.Combine(root,"selector-ask.png"));menu.IsOpen=false;UiTests.Pump();
        // A frame that the keyboard left behind goes with the next press, also when it is on the same control.
        SelectControl("IGNITION.START");panel.Keys["IGNITION.START"].Focus();Strike(Key.Escape);assert(panel.Keys["IGNITION.START"].Ringed,"Back on the whole panel the keyboard has its frame");
        var words=panel.Callouts.Single(x=>x.Id=="IGNITION.START").Words;panel.Press(new(words.X+words.Width/2,words.Y+words.Height/2));UiTests.Pump();assert(panel.Keys["IGNITION.START"] is {Ringed:false,IsChecked:true},"A press on its words leaves no keyboard frame");
        Strike(Key.LeftShift);assert(panel.Keys["IGNITION.START"].Ringed==panel.Keys["IGNITION.START"].IsKeyboardFocused,"The next key brings it back");Close();
    }
    /// <summary>Every position of the selector can be read and pressed in every state.</summary>
    void Selector()
    {
        string[] words=["IGNITION.OFF","IGNITION.R","IGNITION.L","IGNITION.BOTH","IGNITION.START"];
        OpenCockpit();var fake=cockpit!;MakeProfile("Exploration");Assign("IGNITION.START","hardpoints","Hardpoints");Assign("IGNITION.OFF","heat sink","Heat sink");var panel=Part<PanelDrawing>("Panel");
        TextBlock Word(string id)=>UiTests.Visuals<TextBlock>(panel.Keys[id]).Single();FrameworkElement Bar(string id)=>UiTests.Visuals<Border>(panel.Keys[id]).Single(x=>x.Name=="Set");
        void Readable(string state)
        {
            foreach(var id in words)
            {
                SelectControl(id);var faint=words.Select(x=>(Id:x,Ink:Ink(Word(x)))).Where(x=>x.Ink.Contrast<4.5||x.Ink.Strong<25).ToArray();assert(faint.Length==0,$"Every position can be read, {state}, with {id} chosen: "+string.Join(", ",faint.Select(x=>$"{x.Id} {x.Ink.Contrast:0.0} over {x.Ink.Strong} pixels")));
                assert(Bar("IGNITION.START").IsVisible&&Bar("IGNITION.OFF").IsVisible&&!Bar("IGNITION.R").IsVisible,$"An assigned position keeps its mark, {state}");
                assert(panel.Keys[id].IsChecked==true&&words.Count(x=>panel.Keys[x].IsChecked==true)==1,"One position is chosen");
            }
        }
        foreach(var (width,height) in new[]{(1120,760),(1440,940)})
        {
            window.Width=width;window.Height=height;UiTests.Pump();var boxes=panel.Keys.ToDictionary(x=>x.Key,x=>x.Value.TransformToAncestor(panel).TransformBounds(new Rect(x.Value.RenderSize)));
            foreach(var (id,box) in boxes)
            {
                assert(box.Width>=24&&box.Height>=24,$"{id} is large enough to press at {width}");
                foreach(var point in new[]{new Point(.5,.5),new(.04,.5),new(.96,.5),new(.5,.06),new(.5,.94),new(.04,.06),new(.96,.06),new(.04,.94),new(.96,.94)})
                {
                    // A switch has a small margin to its neighbour, and nothing answers there.
                    var hit=Hitting(panel,panel.Within(id,point.X,point.Y));assert(hit!=null?hit==id:!id.StartsWith("IGNITION"),$"A press on {id} at {point} gets {id} at {width}: {hit}");
                }
            }
            Readable("without a report");
        }
        Until(()=>Says("DevicePresence")=="Connected");Tap("WatchButton");Until(()=>Get<CockpitFlight>("flight").Now.State==FlightState.Watching);
        foreach(var id in words)
        {
            fake.Move(id,Position.On);Until(()=>panel.Keys[id].Position==Position.On);SelectControl("COWL");SelectControl("IGNITION.R");
            assert(panel.Keys[id].Position==Position.On&&panel.Stop==id&&panel.Keys["IGNITION.R"].IsChecked==true,$"The needle stays on {id} while another position is edited");
        }
        Readable("with the needle on START");Shoot("selector-shown");UiTests.Sharpen(window,Path.Combine(root,"selector-close.png"),3);
        var focus=panel.Keys["IGNITION.L"];focus.Focus();UiTests.Pump();var focused=Ink(Word("IGNITION.L"));assert(focused.Contrast>=4.5&&focused.Strong>=10&&fake.Sent.IsEmpty,"The keyboard frame leaves the word readable, and nothing was sent");
        fake.Panels=0;Until(()=>Says("DevicePresence")=="Not connected");assert(panel.Stop==null&&panel.Keys.Values.All(x=>x.Position==Position.Unknown),"An unplugged panel has no needle");Readable("unplugged");Shoot("selector-gone");
        SelectControl("IGNITION.L");Tap("RestMain");Find("galaxy");Tap("ActionResults","Galaxy map");assert(panel.Keys["IGNITION.L"].Unsaved,"An open change marks its position");var draft=Ink(Word("IGNITION.L"));assert(draft.Contrast>=4.5&&draft.Strong>=10,"And its word stays readable");Close();
    }
    /// <summary>The whole panel with its actions beside it, up to all nineteen with long names.</summary>
    void PanelMap()
    {
        cockpit=new();WriteBindings();var panel=()=>Part<PanelDrawing>("Panel");OpenCockpit(bound:false);MakeProfile("Exploration");
        assert(!Sees("StoryScroll")&&!Sees("AllButton")&&panel().Callouts.Count==0&&Says("MapHint").StartsWith("Nothing is assigned yet.")&&panel().Keys.Values.All(x=>x.IsChecked!=true),"A new profile opens with the whole panel, nothing chosen and a word on how to begin");Shoot("panel-empty");
        Close();var made=SavedProfile("Exploration");Assignment Goes(string action)=>new(action,PressMode.EveryFlip,RouteKind.Joystick,null);
        string[] day=["BAT:ToggleFlightAssist","DE_ICE:DeployHeatSink","PITOT_HEAT:NightVisionToggle","COWL:ToggleCargoScoop","NAV:GalaxyMapOpen","STROBE:ToggleButtonUpInput","LANDING:ShipSpotLightToggle","IGNITION.START:DeployHardpointToggle","GEAR:LandingGearToggle"];
        string[] all=["BAT:CyclePreviousHostileTarget","ALT:ToggleFlightAssist","AVIONICS:TargetNextRouteSystem","FUEL_PUMP:ChargeECM","DE_ICE:DisableRotationCorrectToggle","PITOT_HEAT:NightVisionToggle","COWL:ToggleCargoScoop","PANEL:TriggerFieldNeutraliser","BEACON:ExplorationFSSEnter","NAV:GalaxyMapOpen","STROBE:CyclePreviousSubsystem","TAXI:DeployHeatSink","LANDING:ShipSpotLightToggle","IGNITION.OFF:SetSpeedZero","IGNITION.R:SetSpeed50","IGNITION.L:SetSpeed75","IGNITION.BOTH:ToggleReverseThrottleInput","IGNITION.START:UseBoostJuice","GEAR:LandingGearToggle"];
        foreach(var (name,set) in new[]{("day",day),("full",all)})
        {
            var now=SavedProfile("Exploration");Saved.Save(now.Id,now.Revision,set.Select(x=>x.Split(':')).ToDictionary(x=>x[0],x=>(Assignment?)Goes(x[1])));Open();Nav("CockpitNav");
            foreach(var (width,height) in new[]{(1120,760),(1440,940)})
            {
                window.Width=width;window.Height=height;UiTests.Pump();var map=panel();var face=map.Face;var calls=map.Callouts;var room=new Rect(map.RenderSize);
                assert(calls.Count==set.Length&&face.Width>room.Width*.78,$"Every action stands beside the panel, and the panel stays large at {width}: {calls.Count}, {face.Width:0} of {room.Width:0}");
                var wrong=new List<string>();
                foreach(var one in calls)
                {
                    if(one.Cut)wrong.Add(one.Id+" is cut");if(!room.Contains(one.Words))wrong.Add(one.Id+" is off the page");if(map.OnCase(one.Words))wrong.Add(one.Id+" lies on the panel");
                    var end=one.Line[^1];if(one.Line.Any(map.OnFront)||one.Lead.Length==0&&!(map.OnFront(end+new Vector(0,12))||map.OnFront(end+new Vector(0,-12))))wrong.Add(one.Id+" has a line on the panel or one that ends far from it");
                    foreach(var other in calls.Where(x=>x.Id!=one.Id))
                    {
                        if(one.Words.IntersectsWith(Rect.Inflate(other.Words,-1,-1)))wrong.Add(one.Id+" shares words with "+other.Id);
                        if(other.Line.Skip(1).Zip(other.Line,(a,b)=>new Rect(a,b)).Any(x=>Rect.Inflate(one.Words,-1,-1).IntersectsWith(x)))wrong.Add(other.Id+" runs through "+one.Id);
                    }
                }
                assert(wrong.Count==0,$"Every action has its own words and its own line, off the panel, at {width}: {string.Join(", ",wrong)}");
            }
            Shoot("panel-"+name);Close();
        }
        Open();Nav("CockpitNav");var drawn=panel();var words=drawn.Callouts.Single(x=>x.Id=="BEACON").Words;drawn.Press(new(words.X+words.Width/2,words.Y+words.Height/2));UiTests.Pump();
        assert(Sees("StoryScroll")&&drawn.Keys["BEACON"].IsChecked==true&&Says("SentenceText").Contains("Full spectrum scanner")&&drawn.Callouts.Count==0,"A press on the words opens the control: "+Says("SentenceText"));Shoot("panel-open");
        Strike(Key.Escape);assert(!Sees("StoryScroll")&&drawn.Callouts.Count==all.Length&&Keyboard.FocusedElement==drawn.Keys["BEACON"],"Escape goes back to the whole panel, with the keyboard on the same control");
        Strike(Key.Right);Strike(Key.Space);assert(Sees("StoryScroll")&&drawn.Keys.Values.Count(x=>x.IsChecked==true)==1,"The arrows and the space bar open a control as well");Tap("AllButton");assert(!Sees("StoryScroll"),"All controls goes back too");
        // Positions and the chosen control do not stand for each other.
        Until(()=>Says("DevicePresence")=="Connected");Tap("WatchButton");Until(()=>Get<CockpitFlight>("flight").Now.State==FlightState.Watching);foreach(var id in new[]{"BAT","FUEL_PUMP","PANEL","GEAR"})cockpit!.Move(id,Position.On);cockpit!.Move("IGNITION.BOTH",Position.On);Until(()=>drawn.Stop=="IGNITION.BOTH");if(Sees("AllButton"))Tap("AllButton");assert(drawn.Keys["COWL"].Position==Position.Off&&drawn.Keys["BAT"].Position==Position.On&&!Sees("StoryScroll"),"Positions are shown on the whole panel");Shoot("panel-positions");
        // Between two stops, and the lever between its ends: the panel says so, and the drawing forgets the last place.
        cockpit.Between();cockpit.Move("GEAR",Position.Unknown);Until(()=>drawn.Keys["GEAR"].Position==Position.Unknown);
        assert(drawn.Stop==null&&drawn.Keys.Values.Count(x=>x.Position==Position.Unknown)==6&&drawn.Keys["BAT"].Position==Position.On,"An unknown position is not the last known one: "+drawn.Stop);SelectControl("GEAR");assert(Says("LiveText").StartsWith("The panel does not say where it stands."),"Neither do the words claim one: "+Says("LiveText"));Tap("AllButton");Shoot("panel-between");
        cockpit.Move("IGNITION.R",Position.On);cockpit.Move("GEAR",Position.Off);Until(()=>drawn.Stop=="IGNITION.R"&&drawn.Keys["GEAR"].Position==Position.Off);assert(drawn.Stop=="IGNITION.R"&&drawn.Keys["GEAR"].Position==Position.Off,"The next stop shows again");if(Sees("AllButton"))Tap("AllButton");
        cockpit.Panels=0;Until(()=>Says("DevicePresence")=="Not connected");assert(drawn.Keys.Values.All(x=>x.Position==Position.Unknown)&&drawn.Stop==null,"Unplugged, no position is claimed");Shoot("panel-unplugged");assert(cockpit.Sent.IsEmpty,"Nothing was sent");Close();
    }
    void TypeAndNames()
    {
        const string preset="Дальняя разведка: туманности и кольца, HMD 1.4",profile="Исследование поверхности";
        store.Fork(preset,"VR",store.Files(quality.Id),Definitions,"4.0.0-test","Synthetic");SeedRuns();OpenCockpit();
        var family=(System.Windows.Media.FontFamily)window.FindResource("AppFont");new System.Windows.Media.Typeface(family,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal).TryGetGlyphTypeface(out var play);
        assert(play?.FamilyNames.Values.Contains("Play")==true&&"АЯабвгдежзийклмнопрстуфхцчшщъыьэюяЁё".All(x=>play.CharacterToGlyphMap.ContainsKey(x)),"Play is loaded from the program and draws Russian itself");
        bool OneFace()=>UiTests.Visuals<FrameworkElement>(window).Where(x=>x.IsVisible&&x is TextBlock or AccessText or TextBox or MenuItem).All(x=>System.Windows.Documents.TextElement.GetFontFamily(x).Source is var used&&(used==family.Source||used=="Consolas")&&System.Windows.Documents.TextElement.GetFontWeight(x)==FontWeights.Normal);
        System.Windows.Media.Color Shade(string key)=>((System.Windows.Media.SolidColorBrush)window.FindResource(key)).Color;
        double Light(string key){var c=Shade(key);double One(byte v){var x=v/255d;return x<=.03928?x/12.92:Math.Pow((x+.055)/1.055,2.4);}return .2126*One(c.R)+.7152*One(c.G)+.0722*One(c.B);}
        foreach(var back in new[]{"Ink","Rail","Panel","Control","ControlHover","CoolPanel","CoolSelected"})assert((Light("TextLabel")+.05)/(Light(back)+.05)>=4.5,$"Quiet labels stay readable on {back}");
        MakeProfile(profile);Assign("COWL","cargo scoop","Cargo scoop","Joystick button");
        foreach(var (width,height) in new[]{(1120,760),(1440,940)})
        {
            window.Width=width;window.Height=height;UiTests.Pump();
            foreach(var screen in new[]{"CockpitNav","GraphicsNav","PerformanceNav"}){Nav(screen);if(screen=="GraphicsNav")Select(preset);assert(OneFace(),$"One face and one weight in {screen[..^3]}");var cut=CutShort().ToArray();assert(cut.Length==0,$"Nothing is cut at {width} in {screen[..^3]}: {string.Join(", ",cut)}");}
        }
        Nav("GraphicsNav");Shoot("type-graphics");foreach(var (scale,label) in new[]{(1.25,"125"),(1.5,"150")})UiTests.Sharpen(window,Path.Combine(root,$"type-graphics-{label}.png"),scale);
        Nav("CockpitNav");Shoot("type-cockpit");foreach(var (scale,label) in new[]{(1.25,"125"),(1.5,"150")})UiTests.Sharpen(window,Path.Combine(root,$"type-cockpit-{label}.png"),scale);
        Close();
    }
}
