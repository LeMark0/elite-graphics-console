using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using EliteGraphics.App.Cockpit;
using EliteGraphics.Core.Cockpit;

/// <summary>Stick and throttle journeys over generated bindings. The controllers are pretend ones: nothing is opened and nothing is sent.</summary>
internal sealed partial class Journeys
{
    const string X56="SaitekX56Joystick",Pro="SaitekX52Pro";
    HotasView Hotas=>Part<HotasView>("Hotas");
    /// <summary>What the app does when its window comes back: the page and the rail beside it.</summary>
    void Reread()=>Get<CockpitView>("CockpitModule").ReadSources();
    T In<T>(string name) where T:FrameworkElement=>(T)Hotas.FindName(name);
    string Reads(string name)=>new System.Windows.Documents.TextRange(In<TextBlock>(name).ContentStart,In<TextBlock>(name).ContentEnd).Text;
    bool See(string name)=>In<FrameworkElement>(name).IsVisible;
    void Hit(string name)=>Press(In<Button>(name));
    /// <summary>Presses the first button inside a part that a pilot would read this on.</summary>
    void Hit(string holder,string text)=>Press(UiTests.Visuals<Button>(In<FrameworkElement>(holder)).First(x=>x.IsVisible&&x.IsEnabled&&(AutomationProperties.GetName(x).StartsWith(text,StringComparison.Ordinal)||(x.Content as string)?.StartsWith(text,StringComparison.Ordinal)==true)));
    string[] Lines(string holder)=>UiTests.Visuals<TextBlock>(In<FrameworkElement>(holder)).Where(x=>x.IsVisible).Select(x=>new System.Windows.Documents.TextRange(x.ContentStart,x.ContentEnd).Text).Where(x=>x.Length>0).ToArray();
    void Device(string part){Part<RadioButton>(part).IsChecked=true;Part<RadioButton>(part).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));UiTests.Pump();}
    DeviceMap Map=>In<DeviceMap>("Drawing");
    void Choose(RadioButton item){item.IsChecked=true;item.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));UiTests.Pump();UiTests.Pump();}
    /// <summary>Picks one input on the whole device, by its row.</summary>
    void Take(string id){if(See("AllButton"))Hit("AllButton");Choose(Map.Keys[id]);}
    static string On(string tag,string device,string key,int? index=null,string inner="")=>$"<{tag} Device=\"{device}\" {(index is {} x?$"DeviceIndex=\"{x}\" ":"")}Key=\"{key}\">{inner}</{tag}>";
    static string Button(string id,string device,string key,string secondary="")=>Bind(id,On("Primary",device,key),secondary);
    static string Axis(string id,string device,string key,bool inverted=false,string deadzone="0.00000000")=>$"<{id}>{On("Binding",device,key)}<Inverted Value=\"{(inverted?1:0)}\" /><Deadzone Value=\"{deadzone}\" /></{id}>";

    /// <summary>An X52 Pro throttle whose own stick is still in the preset, beside an X56 stick.</summary>
    static string MixedSet=>
        Axis("PitchAxisRaw",X56,"Joy_YAxis",inverted:true)+Axis("RollAxisRaw",X56,"Joy_XAxis")+Axis("YawAxisRaw",X56,"Joy_RZAxis",deadzone:"0.05000000")+Axis("ThrottleAxis",Pro,"Joy_ZAxis")+Axis("RadarRangeAxis",Pro,"Joy_RYAxis")+Axis("LateralThrustRaw",X56,"Joy_RXAxis")+Axis("VerticalThrustRaw",X56,"Joy_RYAxis")+Axis("BuggyPitchAxis","{NoDevice}","")+Axis("SteeringAxis",X56,"Joy_XAxis")+
        Button("PrimaryFire",X56,"Joy_1")+Button("SecondaryFire",X56,"Joy_3")+Button("BuggyPrimaryFireButton",X56,"Joy_1")+Button("HumanoidPrimaryFireButton",X56,"Joy_1")+Button("UI_Select",X56,"Joy_2",Keyed("Secondary","Key_Space"))+Button("UI_Back",X56,"Joy_4")+
        Button("CycleFireGroupNext",X56,"Joy_2",On("Secondary",Pro,"Joy_3"))+Button("DeployHardpointToggle",X56,"Joy_5")+Button("SelectTarget",X56,"Joy_7")+Button("CycleNextTarget",X56,"Joy_8")+Button("SelectHighestThreat",X56,"Joy_9")+Button("CyclePreviousTarget",X56,"Joy_10")+
        Button("IncreaseEnginesPower",X56,"Joy_11")+Button("IncreaseWeaponsPower",X56,"Joy_12")+Button("ResetPowerDistribution",X56,"Joy_13")+Button("IncreaseSystemsPower",X56,"Joy_14")+
        Button("HeadLookToggle",X56,"Joy_POV1Down")+Button("UI_Up",X56,"Joy_POV1Up")+Button("UI_Down",X56,"Joy_POV1Down")+Button("UI_Left",X56,"Joy_POV1Left")+Button("UI_Right",X56,"Joy_POV1Right")+
        Button("UseBoostJuice",Pro,"Joy_7")+Button("HyperSuperCombination",Pro,"Joy_8")+Button("ToggleFlightAssist",Pro,"Joy_31")+Button("ToggleDriveAssist",Pro,"Joy_31")+Button("LeftThrustButton",Pro,"Joy_27")+Button("RightThrustButton",Pro,"Joy_25")+Button("UpThrustButton",Pro,"Joy_24")+Button("DownThrustButton",Pro,"Joy_26")+Button("GalaxyMapOpen",Pro,"Joy_19")+
        // What the old stick did. It still stands in the file.
        Button("DeployHeatSink",Pro,"Joy_2")+Button("ShipSpotLightToggle",Pro,"Joy_6")+Button("FireChaffLauncher",Pro,"Joy_5",Keyed("Secondary","Key_C"))+
        Bind("LandingGearToggle",Keyed("Primary","Key_L"))+Bind("NightVisionToggle",Keyed("Primary","Key_N"))+Bind("ToggleCargoScoop",Keyed("Primary","Key_Home"))+Bind("SystemMapOpen")+Bind("ExplorationFSSEnter")+Bind("PlayerHUDModeToggle")+Bind("HeadlightsBuggyButton")+Bind("AutoBreakBuggyButton")+Bind("HumanoidJumpButton",Keyed("Primary","Key_Space"))+Bind("HumanoidToggleFlashlightButton")+Bind("AnUnlistedNewControl");
    void WriteHotas(string body,string name="Synthetic",string? start=null)
    {
        var folder=Path.Combine(Options,"Bindings");Directory.CreateDirectory(folder);var schemes=Path.Combine(game,"ControlSchemes");Directory.CreateDirectory(schemes);
        File.WriteAllText(Path.Combine(schemes,"DeviceMappings.xml"),"<Root><SaitekX56Joystick><PID>2221</PID><VID>0738</VID></SaitekX56Joystick><SaitekX52Pro><PID>0762</PID><VID>06a3</VID></SaitekX52Pro><SaitekX52><PID>075C</PID><VID>06A3</VID></SaitekX52></Root>");
        File.WriteAllText(Path.Combine(folder,"StartPreset.4.start"),start??string.Join('\n',Enumerable.Repeat(name,4)));
        File.WriteAllText(Path.Combine(folder,name+".4.2.binds"),$"<?xml version=\"1.0\" encoding=\"UTF-8\" ?><Root PresetName=\"{name}\" MajorVersion=\"4\" MinorVersion=\"2\"><KeyboardLayout>en-US</KeyboardLayout>{body}</Root>",Encoding.UTF8);
    }
    void OpenHotas(string body,string device="X52Device"){WriteHotas(body);OpenCockpit(bound:false);Device(device);}

    HotasMemory Remembered=>Saved.Hotas;
    string[] KeptChanges=>Remembered.Draft("Synthetic").Changes.Select(x=>$"{x.Id.ActionId}.{x.Id.Slot}={(x.After.IsEmpty?"":x.After.Device+" "+x.After.Key)}").Order(StringComparer.Ordinal).ToArray();
    Dictionary<string,string> GameFiles()=>Directory.GetFiles(Options,"*",SearchOption.AllDirectories).ToDictionary(x=>x,x=>Convert.ToHexString(File.ReadAllBytes(x)));
    bool Same(Dictionary<string,string> before)=>GameFiles() is var now&&now.Count==before.Count&&before.All(x=>now.GetValueOrDefault(x.Key)==x.Value);
    void Seek(string text){In<TextBox>("ActionSearch").Text=text;UiTests.Pump();}

    /// <summary>No line covers a control or what is printed on it, in either window size.</summary>
    void Free(){foreach(var (width,height) in new[]{(1120,760),(1440,940)}){window.Width=width;window.Height=height;UiTests.Pump();assert(Map.Touching.Count==0,$"Every line stays clear of the controls and of other lines at {width}: {string.Join(", ",Map.Touching)}");}}
    void HotasLook()
    {
        cockpit=new();cockpit.Inputs.Refuses=true;
        OpenHotas(MixedSet);Shoot("hotas-throttle");Take("I");
        assert(Reads("Title")=="X52 Pro"&&Reads("RestName")=="Button i"&&Lines("RestGroups").Contains("Flight assist"),"The i button of an X52 Pro says what it does in each mode");Shoot("hotas-x52pro");
        Hit("AllButton");assert(!See("Side")&&Map.Keys["I"].Does=="Flight assist"&&Map.Keys["I"].More=="+1","The whole device shows what every control does");Shoot("hotas-x52pro-all");Free();
        assert(!Map.Keys.Keys.Any(x=>x.StartsWith("S."))&&!See("OtherSide"),"The throttle shows only what is on it");Choose(In<RadioButton>("StickPart"));Choose(In<RadioButton>("OtherSide"));
        assert(Lines("OtherList").Any(x=>x=="On the X52 stick")&&Lines("OtherList").Count(x=>x.StartsWith("JOY"))==4&&Map.Keys.Keys.All(x=>x.StartsWith("S.")),"What the old stick did is apart from the throttle, with its reason");Shoot("hotas-other");
        Choose(In<RadioButton>("DrawnSide"));Device("X56Device");Take("C");assert(Reads("Title")=="X56 stick"&&Lines("RestGroups").Contains("UI back")&&Map.Keys["H2.UP"].Does.Length>0,"The X56 stick says what its C button does");Shoot("hotas-x56");Hit("AllButton");Shoot("hotas-x56-all");Free();
        Close();
    }

    void HotasAssign()
    {
        OpenHotas(MixedSet);var before=GameFiles();
        // A free control takes a free slot without a question.
        Take("MOUSE");assert(Reads("RestEmpty")=="Does nothing in Elite yet."&&Reads("RestName")=="Mouse button","A control without an action says so");Hit("AddButton");
        assert(See("WhatStep")&&Keyboard.FocusedElement==In<TextBox>("ActionSearch")&&Reads("WhatTitle")=="What should Mouse button do?","Adding asks one question and takes the keyboard");Shoot("hotas-what");
        Seek("cargo");assert(Lines("ActionList").Any(x=>x.Contains("Key Home")),"The list says where an action is now");Hit("ActionList","Cargo scoop");
        assert(See("EffectStep")&&Lines("EffectLines").Any(x=>x.Contains("Nothing  →  X52 Pro throttle Mouse button"))&&Lines("EffectLines").Contains("Key Home stays."),"The effect names the slot, the old value, the new one and what stays: "+string.Join(" / ",Lines("EffectLines")));
        assert(KeptChanges.Length==0&&Same(before),"Looking at an effect keeps nothing");Shoot("hotas-effect");Hit("KeepButton");
        assert(KeptChanges.SequenceEqual(["ToggleCargoScoop.Secondary=SaitekX52Pro Joy_16"])&&Same(before)&&Reads("RestName")=="Mouse button"&&Lines("RestGroups").Any(x=>x.Contains("not in Elite yet")),"A kept change is on this PC and not in Elite’s files: "+string.Join(" ",KeptChanges));Shoot("hotas-kept");

        // No free slot: the pilot names the one that gives way.
        Take("D");Hit("AddButton");Seek("fire group next");Hit("ActionList","Next fire group");
        assert(See("CardStep")&&Reads("CardTitle")=="Which one gives way?"&&KeptChanges.Length==1,"A full action asks which slot gives way");Shoot("hotas-slot");
        Hit("Cards","Secondary");assert(See("EffectStep")&&Lines("EffectLines").Any(x=>x.Contains("X52 Pro stick A  →  X52 Pro throttle D")),"The replaced slot is named: "+string.Join(" / ",Lines("EffectLines")));
        // D already boosts in the ship, and both would fire.
        assert(Lines("EffectFindings").Any(x=>x.Contains("already does"))&&!In<Button>("KeepButton").IsEnabled,"Two actions on one control at the same time block the change: "+string.Join(" / ",Lines("EffectFindings")));Shoot("hotas-clash");
        Hit("EffectStep","Cancel");assert(See("RestStep")&&KeptChanges.Length==1,"Cancel leaves the kept changes alone");

        Take("D");Hit("AddButton");Seek("engine boost");Hit("ActionList","Engine boost");assert(!In<Button>("KeepButton").IsEnabled&&Reads("EffectEmpty")=="This control does it already.","An action goes on a control once: "+Reads("EffectEmpty"));Hit("EffectStep","Cancel");
        // Another mode may use the same control.
        Take("D");Hit("AddButton");In<WrapPanel>("Areas").Children.OfType<RadioButton>().Single(x=>x.Content as string=="On foot").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));UiTests.Pump();Seek("flashlight");Hit("ActionList",Lines("ActionList").First());
        assert(Lines("EffectFindings").Length==0&&In<Button>("KeepButton").IsEnabled,"One control may do one thing in the ship and another on foot");Hit("KeepButton");assert(KeptChanges.Length==2,"Both changes are kept");
        Close();Open();Nav("CockpitNav");Device("X52Device");assert(KeptChanges.Length==2&&Part<ItemsControl>("KeptList").Items.Count==2,"Kept changes come back after a restart");Close();
    }

    void HotasClash()
    {
        // Each way out of one clash starts from the same place.
        foreach(var (way,expected) in new[]{("Take",new[]{"ToggleFlightAssist.Primary=","UseBoostJuice.Primary=SaitekX52Pro Joy_31"}),("Swap",["ToggleFlightAssist.Primary=SaitekX52Pro Joy_7","UseBoostJuice.Primary=SaitekX52Pro Joy_31"])})
        {
            OpenHotas(MixedSet);Take("D");Hit("MoveButton");assert(See("PickBar")&&Reads("PickText").Contains("X52 Pro throttle D"),"Moving asks for the new place on the drawing");if(way=="Take")Shoot("hotas-pick");
            Take("I");assert(See("EffectStep")&&Lines("EffectFindings").Any(x=>x.Contains("Flight assist"))&&!In<Button>("KeepButton").IsEnabled,"A move onto a used control shows both sides: "+string.Join(" / ",Lines("EffectFindings")));if(way=="Take")Shoot("hotas-move-clash");
            Console.WriteLine("FIXES "+string.Join(" / ",UiTests.Visuals<Button>(In<ItemsControl>("EffectFindings")).Select(AutomationProperties.GetName)));
            Hit("EffectFindings",way);assert(In<Button>("KeepButton").IsEnabled,$"{way} solves it: "+string.Join(" / ",Lines("EffectFindings")));Shoot("hotas-solved-"+way.ToLowerInvariant());Hit("KeepButton");
            assert(KeptChanges.SequenceEqual(expected),$"{way} keeps exactly this: "+string.Join(" ",KeptChanges));Close();File.Delete(Path.Combine(root,"cockpit","hotas.json"));
        }
    }

    /// <summary>A whole X52 Pro in the preset, and an X56 stick that has only its trigger bound, to something else.</summary>
    static string OldSet=>
        Axis("PitchAxisRaw",Pro,"Joy_YAxis",inverted:true)+Axis("RollAxisRaw",Pro,"Joy_XAxis")+Axis("YawAxisRaw",Pro,"Joy_RZAxis",deadzone:"0.05000000")+Axis("SteeringAxis",Pro,"Joy_XAxis")+Axis("ThrottleAxis",Pro,"Joy_ZAxis")+
        Button("PrimaryFire",Pro,"Joy_1")+Button("BuggyPrimaryFireButton",Pro,"Joy_1")+Button("HumanoidPrimaryFireButton",Pro,"Joy_1")+Button("UI_Select",Pro,"Joy_1")+Button("DeployHeatSink",Pro,"Joy_2")+Button("SecondaryFire",Pro,"Joy_3")+Button("CycleFireGroupNext",Pro,"Joy_4")+Button("FireChaffLauncher",Pro,"Joy_5",Keyed("Secondary","Key_C"))+Button("ShipSpotLightToggle",Pro,"Joy_6")+Button("SelectTarget",Pro,"Joy_9")+
        Button("HeadLookToggle",Pro,"Joy_POV1Up")+Button("UseBoostJuice",Pro,"Joy_7")+Button("HyperSuperCombination",Pro,"Joy_8")+Button("ToggleFlightAssist",Pro,"Joy_31")+Button("SelectHighestThreat",X56,"Joy_1")+Bind("LandingGearToggle",Keyed("Primary","Key_L"));
    void HotasOldStick()
    {
        OpenHotas(OldSet);var before=GameFiles();Choose(In<RadioButton>("StickPart"));Choose(In<RadioButton>("OtherSide"));var list=Lines("OtherList");
        assert(list.Any(x=>x.Contains("8 of 11 match a control on the X56 stick. Choose a place for the other 3 yourself"))&&list.Count(x=>x=="Choose a place")==3&&list.Count(x=>x.StartsWith("Matches "))==8,"Before anything moves, each control says whether it has a match: "+string.Join(" / ",list));Shoot("swap-list");
        Hit("OtherList","Move 8 of 11 to the X56 stick");var lead=Reads("EffectLead");
        assert(Reads("EffectTitle")=="Move 8 controls to the X56 stick?"&&lead.Contains("8 of 11")&&lead.Contains("Without a match: Fire, C, T1.")&&lead.Contains("The throttle keeps all 4 of its controls.")&&lead.Contains("1 conflict to settle first."),"The page says what moves, what does not and what stays: "+lead);
        assert(Lines("EffectFirst").Any(x=>x.Contains("already does Highest threat"))&&!In<Button>("KeepButton").IsEnabled&&KeptChanges.Length==0,"A conflict stands first and holds the move back: "+string.Join(" / ",Lines("EffectFirst")));Shoot("swap-conflict");assert(!Lines("EffectFirst").Contains("Swap the two"),"Nothing is offered to the stick that is gone");
        Hit("EffectFirst","Take Highest threat off it");assert(In<Button>("KeepButton").IsEnabled&&Lines("EffectLines").Any(x=>x.Contains("Trigger  →  "))&&Lines("EffectLines").Count(x=>x.StartsWith("Primary fire"))==3,"One pair moves with every mode it has: "+string.Join(" / ",Lines("EffectLines")));Shoot("swap-ready");foreach(var (width,height) in new[]{(1120,760),(1440,940)}){window.Width=width;window.Height=height;UiTests.Pump();UiTests.Pump();var keep=In<Button>("KeepButton").TransformToAncestor(In<ScrollViewer>("SideScroll")).TransformBounds(new Rect(In<Button>("KeepButton").RenderSize));assert(keep.Bottom<=In<ScrollViewer>("SideScroll").ActualHeight,$"Keep stays in sight at {width}: {keep.Bottom:0} of {In<ScrollViewer>("SideScroll").ActualHeight:0}");}Hit("KeepButton");
        assert(See("OtherInputs")&&Lines("OtherList").Count(x=>x=="Choose a place")==3&&!Lines("OtherList").Any(x=>x.StartsWith("Matches "))&&Same(before),"Back at the old stick, only the unmatched are left: "+string.Join(" / ",Lines("OtherList")));Shoot("swap-left");
        var kept=KeptChanges;assert(kept.Contains("PitchAxisRaw.Axis=SaitekX56Joystick Joy_YAxis")&&kept.Contains("UI_Select.Primary=SaitekX56Joystick Joy_1")&&!kept.Any(x=>x.Contains("ThrottleAxis")||x.Contains("UseBoostJuice")||x.Contains("ToggleFlightAssist")),"The throttle is as it was: "+string.Join(" ",kept));
        // The rest is placed by hand: one pick, all its modes.
        var fire=UiTests.Visuals<RadioButton>(In<ItemsControl>("OtherList")).First(x=>System.Windows.Automation.AutomationProperties.GetName(x).StartsWith("Fire"));Choose(fire);Hit("MoveButton");assert(See("PickBar")&&Reads("Title")=="X56 stick"&&Part<RadioButton>("X56Device").IsChecked==true,"Choosing a place starts on the new stick, in the device list too");Shoot("swap-pick");Take("D");Hit("KeepButton");
        assert(KeptChanges.Contains("DeployHeatSink.Primary=SaitekX56Joystick Joy_5")&&Lines("OtherList").Count(x=>x=="Choose a place")==2&&Text("StatusText").Contains("2 of the old stick still need a place"),"Two are left: "+Text("StatusText"));
        Tap("ReviewButton");Hit("WriteButton");var copy=PresetFile("Synthetic Console");var made=System.Xml.Linq.XDocument.Parse(copy).Root!;string On56(string action,string slot)=>made.Element(action)!.Element(slot)!.Attribute("Device")!.Value+" "+made.Element(action)!.Element(slot)!.Attribute("Key")!.Value;
        assert(On56("PitchAxisRaw","Binding")=="SaitekX56Joystick Joy_YAxis"&&made.Element("PitchAxisRaw")!.Element("Inverted")!.Attribute("Value")!.Value=="1"&&made.Element("YawAxisRaw")!.Element("Deadzone")!.Attribute("Value")!.Value.StartsWith("0.05")&&On56("ThrottleAxis","Binding")=="SaitekX52Pro Joy_ZAxis"&&On56("FireChaffLauncher","Primary")=="SaitekX52Pro Joy_5"&&On56("FireChaffLauncher","Secondary")=="Keyboard Key_C","The copy has the new stick, inversion and deadzone included, and the rest as it was");
        assert(before.All(x=>GameFiles().GetValueOrDefault(x.Key)==x.Value),"The pilot’s own preset is untouched");Close();
    }

    void HotasFind()
    {
        OpenHotas(MixedSet);In<TextBox>("FindBox").Text="hardpoints";UiTests.Pump();assert(Lines("ActionList").Contains("Hardpoints"),"Every action can be looked up");Shoot("hotas-lookup");
        Hit("ActionList","Hardpoints");assert(Reads("Title")=="X56 stick"&&Map.Chosen=="D"&&Reads("RestName")=="Button D"&&Keyboard.FocusedElement==In<Button>("AddButton"),"Looking up an action goes to its control, also on the other device");assert(Part<RadioButton>("X56Device").IsChecked==true&&Part<RadioButton>("X52Device").IsChecked!=true,"The device list follows");Shoot("hotas-found");
        In<TextBox>("FindBox").Text="system map";UiTests.Pump();Hit("ActionList","System map");assert(See("PickBar")&&Reads("PickText")=="Pick a control for System map.","An action on no control asks for one");
        Hit("PickBar","Cancel");assert(!See("PickBar"),"The question can be left");Close();
    }

    /// <summary>Every state of the search, with pretend controllers. Nothing is sent, kept or written by it.</summary>
    void HotasPressing()
    {
        cockpit=new();var pads=cockpit.Inputs;OpenHotas(MixedSet);var before=GameFiles();bool Title(string text)=>Until(()=>Reads("PressTitle")==text,14);
        Hit("PressButton");assert(Title("No X52 Pro found.")&&!See("PressFacts")&&Reads("PressText").Contains("on the drawing"),"A controller that is not there leaves the drawing as the way on");Shoot("press-none");
        pads.Connected["x52pro-throttle"]=2;Hit("PressMain");assert(Title("2 of them are connected.")&&pads.Opened==0,"Two of one kind are not guessed, and neither is opened");
        pads.Connected["x52pro-throttle"]=1;pads.Refuses=true;Hit("PressMain");assert(Title("The controller did not open."),"A controller another program holds says so");Shoot("press-refused");pads.Refuses=false;
        pads.Press("Joy_28");Hit("PressMain");assert(Title("Let go first.")&&Reads("PressText").Contains("Mode 1")&&!See("PressFacts"),"What was down before is named and is not taken for the answer: "+Reads("PressText"));Shoot("press-held");
        pads.Release("Joy_28");assert(Title("Press the control."),"Then it waits for a press");Shoot("press-wait");
        pads.Press("Joy_31");assert(Title("That is button i.")&&Reads("PressText")=="It is down now."&&Map.Chosen=="I","The pressed control lights up on the drawing: "+Reads("PressTitle"));
        assert(Reads("PressWindows")=="Button 31"&&Reads("PressPreset").Contains("Flight assist")&&Reads("PressPreset").Contains("Drive assist")&&Reads("PressElite").StartsWith("Not known."),"Windows, the preset and Elite are three separate facts: "+Reads("PressWindows")+" / "+Reads("PressPreset")+" / "+Reads("PressElite"));
        assert(Reads("PressHelp").Contains("Enable Clutch Mode")&&Reads("PressHelp").Contains("Latched Clutch Button"),"The clutch is explained for the button it belongs to");Shoot("press-i");
        pads.Release("Joy_31");assert(Until(()=>Reads("PressText")=="It was pressed and let go."),"Letting go keeps the answer on the page");
        pads.Press("Joy_16");assert(Title("That is Mouse button.")&&!Reads("PressHelp").Contains("Clutch"),"A later press replaces it, and other controls get no clutch advice");pads.Release("Joy_16");
        pads.Press("Joy_44");assert(Title("A signal without a place.")&&See("PressFacts"),"A number no table has is shown as it came");Shoot("press-unknown");pads.Release("Joy_44");
        pads.Connected["x52pro-throttle"]=0;assert(Title("The controller is gone."),"A cable that comes out is noticed");Shoot("press-lost");
        pads.Connected["x52pro-throttle"]=1;Hit("PressMain");assert(Title("Nothing arrived yet.")&&Reads("PressHelp").Contains("Only if it is the i button"),"Silence offers things to try, and claims no cause");assert(!See("OtherInputs"),"A new search starts from the drawing");Shoot("press-silence");
        pads.Press("Joy_7");assert(Title("That is button D."),"It still listens after that");pads.Release("Joy_7");Hit("PressMain");assert(See("RestStep")&&Reads("RestName")=="Button D","From there the control can be changed like any other");
        Hit("PressButton");Until(()=>Get<CockpitView>("CockpitModule").IsVisible,.2);Hit("PressStop");assert(!See("PressStep")&&Keyboard.FocusedElement==In<Button>("PressButton"),"Stop ends the search");
        // Every way off the page lets go of the controller.
        foreach(var (name,leave) in new (string,Action)[]{("another module",()=>{Nav("GraphicsNav");Nav("CockpitNav");}),("the panel",()=>{Device("PanelDevice");Device("X52Device");}),("a control on the drawing",()=>{Map.Press(Map.Middle("I"));UiTests.Pump();}),("the search for an action",()=>{In<TextBox>("FindBox").Text="cargo";UiTests.Pump();In<TextBox>("FindBox").Text="";UiTests.Pump();})})
        {
            var opened=pads.Opened;Hit("PressButton");assert(Until(()=>pads.Opened>opened)&&pads.Closed==opened,"A search opens one controller");leave();assert(Until(()=>pads.Closed==pads.Opened)&&!See("PressStep"),$"Going to {name} ends the search and closes it: {pads.Closed} of {pads.Opened}");
        }
        assert(KeptChanges.Length==0&&Same(before)&&cockpit.Sent.IsEmpty,"The search kept, wrote and sent nothing");
        Close();
    }

    string PresetFile(string name)=>File.ReadAllText(Path.Combine(Options,"Bindings",name+".4.2.binds"));
    void HotasWrite()
    {
        OpenHotas(MixedSet);var before=GameFiles();
        Take("MOUSE");Hit("AddButton");Seek("cargo");Hit("ActionList","Cargo scoop");Hit("KeepButton");
        Take("D");Hit("MoveButton");Take("I");Hit("EffectFindings","Swap");Hit("KeepButton");assert(KeptChanges.Length==3,"Three changes wait: "+string.Join(" ",KeptChanges));
        var clock=System.Diagnostics.Stopwatch.StartNew();Tap("ReviewButton");Console.WriteLine($"REVIEW {clock.ElapsedMilliseconds} ms");assert(Reads("ReviewCount")=="3 changes for Elite"&&Lines("ReviewGroups").Contains("In the ship")&&In<TextBox>("CopyName").Text=="Synthetic Console"&&In<Button>("WriteButton").IsEnabled&&Same(before),"Review lists every change and names the copy before anything is written: "+Reads("WriteWarning"));Shoot("hotas-review");
        In<TextBox>("CopyName").Text="Synthetic";UiTests.Pump();assert(!In<Button>("WriteButton").IsEnabled&&Reads("WriteWarning").Length>0,"The pilot’s own preset is not a name for the copy: "+Reads("WriteWarning"));In<TextBox>("CopyName").Text="Synthetic Console";UiTests.Pump();
        cockpit!.Running=true;Hit("WriteButton");assert(Same(before),"Nothing is written while Elite runs");cockpit.Running=false;Reread();UiTests.Pump();
        Hit("WriteButton");var copy=PresetFile("Synthetic Console");
        var fresh=GameFiles().Keys.Except(before.Keys).Select(Path.GetFileName).ToArray();
        assert(before.All(x=>GameFiles()[x.Key]==x.Value)&&fresh.Where(x=>x!.EndsWith(".binds")).SequenceEqual(["Synthetic Console.4.2.binds"])&&copy.Contains("PresetName=\"Synthetic Console\""),"Only a new copy appears, and every file that was there is as it was: "+string.Join(", ",fresh)+" / "+Text("StatusText"));
        assert(copy.Contains("Key=\"Joy_16\"")&&Reads("WriteTitle")=="Choose Synthetic Console in Elite"&&See("UndoButton")&&!See("WriteButton"),"The copy has the change, and the next step is the pilot’s: "+Reads("WriteTitle"));assert(Says("KeptNote")=="Written. Choose Synthetic Console in Elite.","The device list says the same: "+Says("KeptNote"));Shoot("hotas-written");
        Hit("UndoButton");assert(before.All(x=>GameFiles().GetValueOrDefault(x.Key)==x.Value)&&!GameFiles().Keys.Any(x=>x.Contains("Synthetic Console"))&&KeptChanges.Length==3&&See("WriteButton"),"Undo removes the copy and keeps the changes here");
        Hit("WriteButton");ChooseInElite("Synthetic Console");Device("X52Device");if(See("AllButton"))Hit("AllButton");assert(Map.Keys["MOUSE"].Does=="Cargo scoop"&&!Map.Keys["MOUSE"].Unsaved&&Map.Keys["D"].Does=="Flight assist","Once Elite uses the copy, its controls are the plain truth: "+Map.Keys["D"].Does+" / "+Map.Keys["MOUSE"].Does+" / "+Map.Keys["MOUSE"].Unsaved+" / "+Reads("Subtitle")+" / "+string.Join(" ",KeptChanges));Shoot("hotas-in-elite");
        // The next change goes into a new copy of the one in use.
        Take("SLIDER");Hit("AddButton");Seek("pitch");assert(Lines("ActionList").Length>0,"An axis is offered axis actions");Close();
    }
    void HotasBack()
    {
        OpenHotas(MixedSet);Take("MOUSE");Hit("AddButton");Seek("cargo");Hit("ActionList","Cargo scoop");Hit("KeepButton");Tap("ReviewButton");Hit("ReviewGroups","Take back Cargo scoop");
        assert(KeptChanges.Length==0&&Reads("ReviewCount")=="Nothing is waiting here."&&!See("WriteButton"),"A kept change can be taken back from the review");
        // Elite saved the preset again with another key for it.
        Hit("ReviewBack");Take("MOUSE");Hit("AddButton");Seek("cargo");Hit("ActionList","Cargo scoop");Hit("SlotButton");Hit("Cards","Primary");Hit("KeepButton");WriteHotas(MixedSet.Replace("Key_Home","Key_End"));Reread();Tap("ReviewButton");
        assert(!In<Button>("WriteButton").IsEnabled&&Lines("ReviewFindings").Any(x=>x.Contains("Cargo scoop")),"A change made against an older preset is not written: "+Reads("WriteWarning"));Shoot("hotas-stale");Close();
    }

    /// <summary>From the device list to a kept change without a pointer, and with long names in both sizes.</summary>
    void HotasKeyboard()
    {
        OpenHotas(MixedSet);Map.Keys["SLIDER"].Focus();UiTests.Pump();assert(Map.Keys["SLIDER"].Hot,"The keyboard lights the label and its control together");
        ((UIElement)Keyboard.FocusedElement).MoveFocus(new TraversalRequest(FocusNavigationDirection.Down));UiTests.Pump();assert(Keyboard.FocusedElement==Map.Keys["THROTTLE"],"Arrows walk down the labels: "+((Keyboard.FocusedElement as InputKey)?.Input.Id??Keyboard.FocusedElement?.GetType().Name));
        Choose(Map.Keys["MOUSE"]);assert(See("RestStep"),"A label opens its control");Strike(Key.Escape);assert(!See("Side")&&Keyboard.FocusedElement==Map.Keys["MOUSE"],"Escape goes back to the label");
        // The drawing is a second way to the same control.
        Map.Press(Map.Middle("I"));UiTests.Pump();assert(Map.Chosen=="I"&&Reads("RestName")=="Button i","Pressing the drawing selects what its label selects");Hit("AllButton");
        Map.Press(Map.Middle("HAT")+new Vector(0,-9));UiTests.Pump();assert(Reads("RestName")=="Hat up","The side of a hat that is pressed counts: "+Reads("RestName"));Hit("AllButton");
        foreach(var (width,height) in new[]{(1120,760),(1440,940)})foreach(var device in new[]{"X56Device","X52Device"})
        {
            window.Width=width;window.Height=height;Device(device);var cut=CutShort().ToArray();assert(cut.Length==0,$"Nothing is cut at {width} on {device}: {string.Join(", ",cut)}");
            var names=Map.Keys.Values.Select(System.Windows.Automation.AutomationProperties.GetName).ToArray();assert(names.Distinct().Count()==names.Length&&names.All(x=>x.Length>3),"Every label has a name of its own for a screen reader");
        }
        Close();
    }
    /// <summary>A kept button without a device number is not given one on screen, also when its slot would be replaced.</summary>
    void Unnumbered()
    {
        void Write(string scoop,string gear)=>File.WriteAllText(Path.Combine(Options,"Bindings","Synthetic.4.2.binds"),"<?xml version=\"1.0\" encoding=\"UTF-8\" ?><Root PresetName=\"Synthetic\" MajorVersion=\"4\" MinorVersion=\"2\">"+scoop+Bind("DeployHeatSink")+gear+"</Root>",Encoding.UTF8);
        WriteBindings();Write(Bind("ToggleCargoScoop"),Bind("LandingGearToggle",Slot("Primary","vJoy","Joy_9")));OpenCockpit(bound:false);var fake=cockpit!;MakeProfile("Two");Assign("COWL","cargo scoop","Cargo scoop","Joystick button");
        Tap("FlightButton");Press(Step<Button>("ApplyButton"));Stage("Set up in Elite");Press(Step<Button>("WriteButton"));Press(UiTests.Visuals<Button>(Flight).First(x=>x.Content as string=="‹  Back"));
        fake.VJoy=new(VJoyState.Ready,2,20);Nav("CockpitNav");Assign("BAT","heat sink","Heat sink","Joystick button");SelectControl("COWL");Tap("ClearButton");Tap("SaveButton");
        Write(Bind("ToggleCargoScoop",secondary:Keyed("Secondary","Key_F9")),Bind("LandingGearToggle"));Nav("CockpitNav");Tap("FlightButton");Press(Step<Button>("ApplyButton"));Stage("Set up in Elite");
        var rows=Step<ItemsControl>("SetupRows").Items.OfType<SetupLine>().ToArray();Console.WriteLine("ROWS "+string.Join(" | ",rows.Select(x=>x.Name+": "+x.After+" "+x.Row.State))+" | "+Tells("SetupWarning"));
        var scoop=rows.Single(x=>x.Name=="Cargo scoop");assert(Tells("SetupWarning").Contains("has no vJoy device number")&&!scoop.After.Contains("vJoy"),"No device is claimed for it: "+scoop.After);Close();
    }

    /// <summary>The standard X52, a signal the table gets wrong or does not know, and actions that come from another preset.</summary>
    void HotasPlaces()
    {
        const string plain="SaitekX52";OpenHotas(Button("ToggleFlightAssist",plain,"Joy_30")+Button("GalaxyMapOpen",plain,"Joy_28")+Button("SystemMapOpen",plain,"Joy_40")+Bind("HumanoidJumpButton",Keyed("Primary","Key_Space")));
        assert(Reads("Title")=="X52"&&Map.Keys["I"].Does=="Flight assist"&&!Map.Keys.ContainsKey("MFD.SELECT")&&Map.Keys["MFD.START"].Unsure,"The standard X52 has its own numbers and no Select roller");Free();Shoot("hotas-x52-standard");
        Take("MFD.START");assert(Reads("RestUnsure").Length>0&&See("RestPlaceLink"),"A number the sources disagree on says so");Hit("RestPlaceLink");assert(Reads("CardTitle")=="Which control sends JOY 28?","The pilot can say where it belongs");Shoot("hotas-place");Hit("Cards","Reset");
        assert(Reads("RestName")=="Reset"&&Lines("RestGroups").Contains("Galaxy map")&&KeptChanges.Length==0,"The drawing follows the pilot, and Elite’s actions stay: "+Reads("RestName"));
        Hit("AllButton");Choose(In<RadioButton>("OtherSide"));assert(Lines("OtherList").Contains("JOY 40"),"A signal without a control stays in reach: "+string.Join(" / ",Lines("OtherList")));Close();Open();Nav("CockpitNav");Device("X52Device");assert(Map.Keys["MFD.RESET"].Does=="Galaxy map","The place is remembered");Close();

        // On foot comes from another preset than the ship.
        WriteHotas(MixedSet,"Walker");WriteHotas(MixedSet,start:"Synthetic\nSynthetic\nSynthetic\nWalker");OpenCockpit(bound:false);Device("X56Device");Take("TRIGGER");
        assert(Part<ComboBox>("PresetBox").IsVisible&&Lines("RestGroups").Any(x=>x.Contains("from Walker")),"An action from another preset names it: "+string.Join(" / ",Lines("RestGroups")));Shoot("hotas-two-presets");
        Part<ComboBox>("PresetBox").SelectedIndex=Part<ComboBox>("PresetBox").Items.Count-1;UiTests.Pump();assert(Hotas.Map.PresetName=="Walker"&&UiTests.Visuals<TextBlock>(Part<ComboBox>("PresetBox")).Any(x=>x.Text=="Walker")&&Says("PresetNote")=="Elite uses it for on foot.","The other preset can be opened: "+Hotas.Map.PresetName+" / "+Says("PresetNote"));Close();
    }

    void HotasStates()
    {
        void Show(string name,string body,string device,Action check){OpenHotas(body,device);Shoot(name);Console.WriteLine(name+" | "+Reads("Title")+" | "+Reads("Subtitle")+" | "+Reads("CardTitle")+" | "+string.Join(" / ",Lines("Cards"))+" | "+Reads("UnreadText"));check();Close();}
        Show("hotas-none",Bind("LandingGearToggle",Keyed("Primary","Key_L")),"X52Device",()=>assert(Reads("CardTitle")=="Which X52 do you have?","A preset without an X52 asks which one it is"));
        Show("hotas-several",Button("PrimaryFire",X56,"Joy_1").Replace("Key=\"Joy_1\"","DeviceIndex=\"0\" Key=\"Joy_1\"")+Button("SecondaryFire",X56,"Joy_3").Replace("Key=\"Joy_3\"","DeviceIndex=\"1\" Key=\"Joy_3\""),"X56Device",()=>assert(Reads("CardTitle")=="Which X56 stick?","Two sticks of one kind are not guessed"));
        WriteHotas(MixedSet);File.Delete(Path.Combine(Options,"Bindings","StartPreset.4.start"));OpenCockpit(bound:false);Device("X56Device");assert(See("Unread"),"Unread bindings say so and offer another try");Shoot("hotas-unread");Close();
    }
}
