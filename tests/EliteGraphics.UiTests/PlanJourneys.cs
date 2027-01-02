using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;
using EliteGraphics.App.Cockpit;
using EliteGraphics.Core.Cockpit;

/// <summary>A stick and a throttle that are set up before they are there.</summary>
internal sealed partial class Journeys
{
    static string NoAxis(string id)=>$"<{id}><Binding Device=\"{{NoDevice}}\" Key=\"\" /><Inverted Value=\"0\" /><Deadzone Value=\"0.00000000\" /></{id}>";
    /// <summary>A preset of a pilot who flew with the keyboard so far. The new devices are not in it.</summary>
    static string KeyboardSet(string extra="")=>Bind("PrimaryFire",Keyed("Primary","Key_Space"))+Bind("SecondaryFire")+Bind("BuggyPrimaryFireButton")+Bind("CycleNextTarget")+Bind("CyclePreviousTarget")+Bind("SelectTarget")+Bind("SelectHighestThreat")+Bind("UseBoostJuice",Keyed("Primary","Key_Tab"))+Bind("ToggleFlightAssist")+Bind("DeployHeatSink")+Bind("NightVisionToggle")+Bind("ToggleCargoScoop",Keyed("Primary","Key_Home"))+NoAxis("PitchAxisRaw")+NoAxis("RollAxisRaw")+NoAxis("ThrottleAxis")+extra;
    void Give(string control,string words,string action)
    {
        Take(control);Hit("AddButton");Seek(words);Hit("ActionList",action);Hit("KeepButton");
    }
    void Planned()
    {
        cockpit=new();WriteHotas(KeyboardSet(Bind("LandingGearToggle",Keyed("Primary","Key_L"))));var mappings=Path.Combine(game,"ControlSchemes","DeviceMappings.xml");File.Delete(mappings);OpenCockpit(bound:false);var before=GameFiles();
        // The stick, without the stick, without a name for it in the preset and without Elite's list.
        Device("X56Device");assert(See("StateBar")&&Reads("StateText").StartsWith("The X56 stick is not in this preset yet. Set it up now")&&Map.Keys["TRIGGER"].Does=="not assigned","A device of the catalogue can be set up at once: "+Reads("StateText"));Shoot("plan-stick");
        Give("TRIGGER","primary fire","Primary fire");Give("H1.UP","next target","Next target");Give("STICK.Y","pitch","Pitch");assert(KeptChanges.Length==3,"A button, a hat and an axis are kept: "+string.Join(" / ",KeptChanges));
        // Two actions on one press are found like on any other device.
        Take("TRIGGER");Hit("AddButton");Seek("secondary");Hit("ActionList","Secondary fire");assert(!In<Button>("KeepButton").IsEnabled&&Lines("EffectFindings").Any(x=>x.Contains("Primary fire")),"A conflict is found on a planned device: "+string.Join(" / ",Lines("EffectFindings")));Hit("EffectStep","Cancel");
        Hit("AllButton");Hit("StateButton");assert(See("CardStep")&&Reads("CardTitle")=="The X56 stick is planned."&&Reads("CardText").Contains("bind any one of its controls in Elite"),"It says how the plan gets into Elite: "+Reads("CardTitle"));Shoot("plan-explained");
        // The throttle. Which model it is has to be said once.
        Device("X52Device");assert(Reads("CardTitle")=="Which X52 do you have?","The model is asked for");Hit("Cards","X52 Pro");assert(Map.Keys.Values.All(x=>x.IsEnabled)&&See("StateBar"),"Then all of it can be set up");
        Give("D","boost","Engine boost");Give("HAT.UP","heat sink","Heat sink");Give("THROTTLE","throttle","Throttle");Give("MFD.START","night","Night vision");assert(KeptChanges.Length==7,"Both devices have their plan: "+string.Join(" / ",KeptChanges));
        Hit("AllButton");Hit("StateButton");Hit("Cards","X52.");assert(Map.Keys["D"].Does=="not assigned"&&KeptChanges.Length==7,"The other model starts empty, and the plan of the first one stays");Hit("StateButton");assert(Reads("CardText").Contains("4 changes wait for the other model."),"It says where they are: "+Reads("CardText"));Hit("Cards","X52 Pro");assert(Map.Keys["D"].Does=="Engine boost","And back");Shoot("plan-throttle");
        InHistory(SetupHead,at=>{Answer("Save",check:x=>UiTests.Visuals<TextBox>(x).Single().Text="Before it arrives");Press(Of<Button>(at,"ExtraButton"));});
        Tap("ReviewButton");assert(Reads("ReviewCount")=="7 changes for Elite"&&!In<Button>("WriteButton").IsEnabled&&Reads("WriteWarning").Contains("does not have yet")&&Lines("ReviewFindings").Contains("The X56 stick is still planned.")&&Lines("ReviewFindings").Contains("The X52 Pro is still planned."),"The review says what it waits for, and nothing can be written: "+Reads("WriteWarning"));Shoot("plan-review");assert(Same(before),"No file of Elite changed");Close();

        void Whole(string state)
        {
            Device("X56Device");if(See("AllButton"))Hit("AllButton");assert(Map.Keys["TRIGGER"].Does=="Primary fire"&&Map.Keys["H1.UP"].Does=="Next target"&&Map.Keys["STICK.Y"].Does=="Pitch",$"{state}: the stick has its plan: {Map.Keys["TRIGGER"].Does} / {Map.Keys["H1.UP"].Does} / {Map.Keys["STICK.Y"].Does}");
            Device("X52Device");if(See("AllButton"))Hit("AllButton");assert(Reads("Title")=="X52 Pro"&&Map.Keys["D"].Does=="Engine boost"&&Map.Keys["HAT.UP"].Does=="Heat sink"&&Map.Keys["THROTTLE"].Does=="Throttle",$"{state}: so does the throttle: {Map.Keys["D"].Does} / {Map.Keys["HAT.UP"].Does} / {Map.Keys["THROTTLE"].Does}");
        }
        Open();Nav("CockpitNav");Whole("after a restart");assert(Same(before),"A start writes nothing");
        // They come in the other order. In Elite the pilot bound one control of each, and Elite gave them numbers.
        string Arrived(string device,string key,int index)=>On("Primary",device,key,index);
        WriteHotas(KeyboardSet(Bind("LandingGearToggle",Arrived(Pro,"Joy_8",0))+Bind("SystemMapOpen",Arrived(X56,"Joy_6",1))));File.Delete(mappings);var there=GameFiles();Reread();UiTests.Pump();
        Whole("once they are there");assert(See("StateBar")&&Reads("StateText").StartsWith("The X52 Pro is here, and your plan belongs to it.")&&Reads("StateText").Contains("Start / Stop"),"It asks to check the number that is not certain: "+Reads("StateText"));Shoot("plan-check");assert(Same(there)&&Remembered.Draft("Synthetic").Changes.Count==7,"Taking the plan over writes nothing and loses nothing");Device("X56Device");assert(!See("StateBar"),"The numbers of the stick are known");Shoot("plan-arrived");
        // Keeping a version, another change and a restart leave the plan on its controls. Then the pilot finds out which signal Start / Stop really sends.
        Give("A","flight assist","Flight assist");InHistory(SetupHead,at=>{Answer("Save",check:x=>UiTests.Visuals<TextBox>(x).Single().Text="They are here");Press(Of<Button>(at,"ExtraButton"));});Press(SetupHead.UndoButton);Press(SetupHead.RedoButton);Press(SetupHead.UndoButton);assert(KeptChanges.Length==7,"Back at the plan");Close();Open();Nav("CockpitNav");
        Device("X52Device");assert(See("StateBar")&&Reads("StateText").Contains("Start / Stop"),"It still asks about the number: "+Reads("StateText"));Take("MFD.RESET");Hit("RestPlaceLink");Hit("Cards","Start / Stop");Hit("AllButton");
        assert(Map.Keys["MFD.START"].Does=="Night vision"&&Map.Keys["MFD.RESET"].Does!="Night vision"&&!See("StateBar"),"The plan goes with its control to the signal the pilot found: "+Map.Keys["MFD.START"].Does);Device("X56Device");
        Tap("ReviewButton");assert(In<Button>("WriteButton").IsEnabled,"Now it can be written, when the pilot says so: "+Reads("WriteWarning"));Hit("WriteButton");
        var copy=XDocument.Parse(PresetFile("Synthetic Console")).Root!;string At(string action,string slot="Secondary")=>copy.Element(action)!.Element(slot)!.ToString(SaveOptions.DisableFormatting);
        assert(At("PrimaryFire")=="<Secondary Device=\"SaitekX56Joystick\" DeviceIndex=\"1\" Key=\"Joy_1\" />"&&At("CycleNextTarget","Primary").Contains("SaitekX56Joystick\" DeviceIndex=\"1\"")&&At("UseBoostJuice")=="<Secondary Device=\"SaitekX52Pro\" DeviceIndex=\"0\" Key=\"Joy_7\" />"&&At("NightVisionToggle","Primary").Contains("Key=\"Joy_34\"")&&At("ThrottleAxis","Binding").Contains("SaitekX52Pro\" DeviceIndex=\"0\" Key=\"Joy_ZAxis"),"Each change is on its own device: "+At("PrimaryFire")+" "+At("UseBoostJuice"));
        assert(!PresetFile("Synthetic Console").Contains("plan",StringComparison.OrdinalIgnoreCase)&&there.All(x=>GameFiles()[x.Key]==x.Value),"No made-up name is in it, and the pilot's own preset is as it was");var written=Saved.HotasVersions(Remembered.Setup("Synthetic").Id)[0];assert(written.Info.Origin==VersionOrigin.Written&&written.Draft.Changes.Count==7,"There is a version of what was written");Hit("UndoButton");
        // Both are unplugged, and the preset without them is back.
        WriteHotas(KeyboardSet(Bind("LandingGearToggle",Keyed("Primary","Key_L"))));File.Delete(mappings);Reread();UiTests.Pump();Whole("when they are gone again");Close();
        // Elite often makes a new preset when a new device is bound. The plan can follow.
        WriteHotas(KeyboardSet(Bind("LandingGearToggle",Arrived(X56,"Joy_6",0))),name:"Custom");File.Delete(mappings);Open();Nav("CockpitNav");Device("X56Device");if(See("AllButton"))Hit("AllButton");
        assert(See("CarryBar")&&Reads("CarryText").Contains("for the preset Synthetic"),"It offers the plan of the other preset: "+Reads("CarryText"));Shoot("plan-carry");Hit("CarryList","Bring 7 changes");Whole("in the new preset");assert(!See("CarryBar")&&Remembered.Draft("Synthetic").Changes.Count==7,"The first one keeps its own");Press(SetupHead.UndoButton);assert(Remembered.Draft("Custom").Changes.Count==0,"And it is one step to take back");Close();
        // Two sticks of one kind: asked once.
        Directory.Delete(Path.Combine(root,"cockpit"),true);WriteHotas(KeyboardSet());File.Delete(mappings);Open();Nav("CockpitNav");Device("X56Device");Give("TRIGGER","primary fire","Primary fire");
        WriteHotas(KeyboardSet(Bind("LandingGearToggle",Arrived(X56,"Joy_6",0))+Bind("SystemMapOpen",Arrived(X56,"Joy_6",1))));File.Delete(mappings);Reread();UiTests.Pump();
        assert(Reads("CardTitle")=="Which X56 stick?"&&Remembered.Draft("Synthetic").Changes.Count==1,"With two of them the plan waits for an answer");Press(UiTests.Visuals<Button>(In<ItemsControl>("Cards")).Last());if(See("AllButton"))Hit("AllButton");assert(Map.Keys["TRIGGER"].Does=="Primary fire","Then it belongs to that one");
        Close();Open();Nav("CockpitNav");Device("X56Device");assert(!See("CardStep")&&Map.Keys["TRIGGER"].Does=="Primary fire","And it is not asked again");assert(cockpit!.Sent.IsEmpty&&cockpit.Inputs.Opened==0,"No controller was opened and nothing was sent");Close();
    }
    /// <summary>A change for one controller does not go to another one by itself, and half of a move does not come along to another preset.</summary>
    void PlanMoves()
    {
        string There(int index)=>Bind("LandingGearToggle",On("Primary",X56,"Joy_6",index));
        cockpit=new();WriteHotas(KeyboardSet(There(0)));OpenCockpit(bound:false);Device("X56Device");Give("TRIGGER","primary fire","Primary fire");assert(!See("StateBar"),"The stick with this number is there");
        WriteHotas(KeyboardSet(There(1)));var before=GameFiles();Reread();UiTests.Pump();
        assert(See("StateBar")&&Reads("StateText").StartsWith("The preset names another X56 stick")&&Map.Keys["TRIGGER"].Does=="not assigned"&&Remembered.Draft("Synthetic").Changes.Single().After.DeviceIndex==0,"The change stays with the stick it was made for, and the page says so: "+Reads("StateText"));Shoot("plan-other-number");
        Hit("StateButton");assert(See("Review")&&!In<Button>("WriteButton").IsEnabled&&Lines("ReviewFindings").Any(x=>x.Contains("Primary fire is on no. 0, and the preset has no. 1."))&&Reads("WriteWarning").Contains("until you say which one is meant"),"Nothing can be written before it is clear which one is meant: "+Reads("WriteWarning")+" / "+string.Join(" / ",Lines("ReviewFindings")));Shoot("plan-other-number-review");
        Hit("ReviewFindings","Use no. 1 for it");assert(Remembered.Draft("Synthetic").Changes.Single().After.DeviceIndex==1&&In<Button>("WriteButton").IsEnabled&&Same(before),"Said once, it is for the other one: "+string.Join(" / ",Lines("ReviewFindings")));
        Hit("WriteButton");assert(PresetFile("Synthetic Console").Contains($"<Secondary Device=\"{X56}\" DeviceIndex=\"1\" Key=\"Joy_1\" />"),"And it is written for that one");Close();

        // A planned control takes an action, and the action that was on it is taken off. The next preset does not have the first action.
        Directory.Delete(Path.Combine(root,"cockpit"),true);File.Delete(Path.Combine(Options,"Bindings","Synthetic Console.4.2.binds"));var mappings=Path.Combine(game,"ControlSchemes","DeviceMappings.xml");WriteHotas(KeyboardSet());File.Delete(mappings);OpenCockpit(bound:false);Device("X56Device");
        Give("TRIGGER","primary fire","Primary fire");Give("A","flight assist","Flight assist");Give("B","heat sink","Heat sink");assert(KeptChanges.Length==3,"Three controls are planned");Close();
        var next=KeyboardSet(Bind("LandingGearToggle",On("Primary",X56,"Joy_6",0))).Replace(Bind("ToggleFlightAssist"),"").Replace(Bind("DeployHeatSink"),Bind("DeployHeatSink",Keyed("Primary","Key_H")));
        WriteHotas(next,name:"Custom");File.Delete(mappings);Open();Nav("CockpitNav");Device("X56Device");Hit("CarryList","Bring 1 change");
        assert(Remembered.Draft("Custom").Changes.Single().Id.ActionId=="PrimaryFire"&&Text("StatusText").Contains("Custom has no place for Flight assist.")&&Text("StatusText").Contains("Custom has something else for Heat sink"),"What cannot come along is named and left as it is there: "+Text("StatusText"));
        if(See("AllButton"))Hit("AllButton");assert(Map.Keys["TRIGGER"].Does=="Primary fire"&&Map.Keys["B"].Does=="not assigned","The rest is on its control");Close();
    }
    /// <summary>A plan for a control and a change on its number look the same as long as the number is right. History keeps them apart.</summary>
    void PlanVersions()
    {
        cockpit=new();WriteHotas(KeyboardSet());File.Delete(Path.Combine(game,"ControlSchemes","DeviceMappings.xml"));OpenCockpit(bound:false);Device("X56Device");Give("TRIGGER","primary fire","Primary fire");
        InHistory(SetupHead,at=>{Answer("Save",check:x=>UiTests.Visuals<TextBox>(x).Single().Text="The plan");Press(Of<Button>(at,"ExtraButton"));});
        WriteHotas(KeyboardSet(Bind("LandingGearToggle",On("Primary",X56,"Joy_6",0))));Reread();UiTests.Pump();Take("TRIGGER");Hit("RestGroups","Take Primary fire off");Hit("KeepButton");Give("TRIGGER","primary fire","Primary fire");
        assert(Remembered.Draft("Synthetic").Changes.Single().After is {Device:X56,DeviceIndex:0},"The same press again, now on the stick that is there");
        InHistory(SetupHead,at=>
        {
            var rows=Versions(at).ToArray();assert(rows.Length==2&&rows[0].Title=="Now","What is kept now is not the version: "+string.Join(", ",rows.Select(x=>x.Title)));
            Pick(at,"r001");UiTests.Pump();var words=string.Join(" / ",UiTests.Visuals<TextBlock>(at).Where(x=>x.IsVisible).Select(x=>x.Text));assert(words.Contains("wherever this control is")&&words.Contains("this number for good"),"The window says what the difference is: "+words);ShootHistory(at,"history-plan");
            assert(Of<Button>(at,"RestoreButton").IsEnabled,"And the plan can be restored");Press(Of<Button>(at,"RestoreButton"));
        });
        assert(new DeviceKey(Remembered.Draft("Synthetic").Changes.Single().After.Device,null).PlannedId=="x56-stick"&&Map.Keys["TRIGGER"].Does=="Primary fire","The plan is back, and the page looks the same");Close();
    }
    /// <summary>An answer that is not kept yet stays with its control, and a question stays with its signal.</summary>
    void OpenAnswers()
    {
        cockpit=new();var mappings=Path.Combine(game,"ControlSchemes","DeviceMappings.xml");WriteHotas(KeyboardSet());File.Delete(mappings);OpenCockpit(bound:false);Device("X52Device");Hit("Cards","X52 Pro");
        Take("MFD.START");Hit("AddButton");Seek("night");Hit("ActionList","Night vision");assert(Hotas.Open==1,"One answer is open");Hit("AllButton");
        // The device gets its name while the answer is open.
        WriteHotas(KeyboardSet(Bind("LandingGearToggle",On("Primary",Pro,"Joy_8",0))));File.Delete(mappings);Reread();UiTests.Pump();assert(Hotas.Open==1&&Map.Keys["MFD.START"].Unsaved,"The answer is still on its control");
        // Then the pilot says that another signal belongs to it.
        Take("MFD.RESET");Hit("RestPlaceLink");assert(Reads("CardTitle")=="Which control sends JOY 34?","The question is about one signal");Hit("CardStep","‹  Back");assert(See("RestStep")&&!See("CardStep"),"Back leaves the question");
        Hit("RestPlaceLink");Take("D");assert(See("RestStep")&&Reads("RestName")=="Button D","Another control does not get the question of the last one");Take("MFD.RESET");assert(See("RestStep"),"Nor does it come back by itself");Hit("RestPlaceLink");Hit("Cards","Start / Stop");
        assert(Map.Chosen=="MFD.START"&&Hotas.Open==1&&See("EffectStep"),"The open answer comes along: "+Map.Chosen+" / "+Hotas.Open);Hit("KeepButton");assert(KeptChanges.SequenceEqual(["NightVisionToggle.Primary=SaitekX52Pro Joy_34"]),"And it is kept on the right signal: "+string.Join(" ",KeptChanges));Close();
    }
    /// <summary>One control takes the number of another. The plan of the other one waits, with its name, until its own number is found.</summary>
    void LostSignal()
    {
        cockpit=new();var pads=cockpit.Inputs;pads.Connected["x52pro-throttle"]=1;var mappings=Path.Combine(game,"ControlSchemes","DeviceMappings.xml");WriteHotas(KeyboardSet());File.Delete(mappings);OpenCockpit(bound:false);Device("X52Device");Hit("Cards","X52 Pro");
        Give("MFD.START","night","Night vision");Give("MFD.RESET","heat sink","Heat sink");WriteHotas(KeyboardSet(Bind("LandingGearToggle",On("Primary",Pro,"Joy_8",0))));File.Delete(mappings);Reread();UiTests.Pump();
        Take("MFD.RESET");Hit("RestPlaceLink");Hit("Cards","Start / Stop");Hit("AllButton");
        assert(Map.Keys["MFD.START"].Does=="Night vision"&&Map.Keys["MFD.RESET"] is {Does:"Heat sink",Unsaved:true}&&See("StateBar")&&Reads("StateText")=="The console does not know which signal X52 Pro throttle Reset sends. What you set up there waits.","Both plans are on their own controls, and the page says which one waits: "+Reads("StateText"));Shoot("plan-lost-signal");
        assert(Hotas.KeptRows.Single(x=>x.Title=="Heat sink").Note=="X52 Pro throttle Reset (no. 0)"||Hotas.KeptRows.Single(x=>x.Title=="Heat sink").Note=="X52 Pro throttle Reset","The list names the control too: "+string.Join(" / ",Hotas.KeptRows));
        Map.Press(Map.Middle("MFD.RESET"));UiTests.Pump();assert(Reads("LookName")=="Reset"&&Reads("LookText").Contains("Heat sink waits for it."),"So does a press on it: "+Reads("LookText"));
        In<TextBox>("FindBox").Text="heat sink";UiTests.Pump();Hit("ActionList","Heat sink");assert(Reads("LookName")=="Reset"&&Map.Chosen=="MFD.RESET","And a search for the action: "+Reads("LookName"));
        Tap("ReviewButton");assert(!In<Button>("WriteButton").IsEnabled&&Reads("WriteWarning").Contains("does not know which signal")&&Lines("ReviewFindings").Contains("The signal of X52 Pro throttle Reset is not known."),"Nothing is written with a guessed number: "+Reads("WriteWarning")+" / "+string.Join(" / ",Lines("ReviewFindings")));Shoot("plan-lost-signal-review");Hit("ReviewBack");
        // Find by pressing shows its real number.
        Hit("AllButton");Hit("StateButton");Until(()=>Reads("PressTitle")=="Press the control.",14);pads.Press("Joy_45");assert(Until(()=>Reads("PressTitle")=="A signal without a place.",14),"The console does not know this one");pads.Release("Joy_45");Hit("PressMain");Hit("RestPlaceLink");Hit("Cards","Reset");
        assert(Reads("RestName")=="Reset"&&Lines("RestGroups").Contains("Heat sink"),"The plan is there: "+Reads("RestName"));Tap("ReviewButton");assert(In<Button>("WriteButton").IsEnabled,"Now it can be written: "+Reads("WriteWarning"));Hit("WriteButton");
        var copy=XDocument.Parse(PresetFile("Synthetic Console")).Root!;string At(string action)=>string.Join(" ",copy.Element(action)!.Elements().Select(x=>x.Attribute("Key")?.Value).Where(x=>x?.StartsWith("Joy")==true));assert(At("NightVisionToggle")=="Joy_34"&&At("DeployHeatSink")=="Joy_45","Each has the number that was found: "+At("NightVisionToggle")+" "+At("DeployHeatSink"));Close();

        // A chord of two controllers that the preset does not name any more: each card is about one of them and changes only that one.
        Directory.Delete(Path.Combine(root,"cockpit"),true);File.Delete(Path.Combine(Options,"Bindings","Synthetic Console.4.2.binds"));WriteHotas(KeyboardSet(Bind("LandingGearToggle",On("Primary","SaitekX52","Joy_7",3))+Bind("SystemMapOpen",On("Primary",Pro,"Joy_7",1))));
        var store=Saved;store.SaveHotas(store.Hotas.With(new MapDraft{Preset="Synthetic",Changes=[new(new("DeployHeatSink",SlotKind.Primary),new("{NoDevice}",null,"",[]),new("SaitekX52",2,"Joy_1",[new(Pro,0,"Joy_2")]))]}));
        Open();Nav("CockpitNav");Device("X52Device");Tap("ReviewButton");var cards=Lines("ReviewFindings");assert(cards.Contains("The preset names another X52 now.")&&cards.Contains("The preset names another X52 Pro now.")&&cards.Any(x=>x.StartsWith("Heat sink is on no. 2, and the preset has no. 3."))&&cards.Any(x=>x.StartsWith("The button held for Heat sink is on no. 0, and the preset has no. 1.")),"Each controller has its own card: "+string.Join(" / ",cards));Shoot("plan-chord-review");
        Hit("ReviewFindings","Use no. 1 for it");var slot=Remembered.Draft("Synthetic").Changes.Single().After;assert(slot.DeviceIndex==2&&slot.Modifiers.Single().DeviceIndex==1&&!In<Button>("WriteButton").IsEnabled,"Only the held button moved: "+slot);
        Hit("ReviewFindings","Use no. 3 for it");slot=Remembered.Draft("Synthetic").Changes.Single().After;assert(slot.DeviceIndex==3&&slot.Modifiers.Single().DeviceIndex==1&&In<Button>("WriteButton").IsEnabled,"And then the other one: "+Reads("WriteWarning"));Close();
    }
    /// <summary>A button that is held counts like the one that is pressed: in the plan of its own controller, and on the old stick.</summary>
    void HeldControls()
    {
        cockpit=new();var mappings=Path.Combine(game,"ControlSchemes","DeviceMappings.xml");var nothing=new BindingSlot("{NoDevice}",null,"",[]);WriteHotas(KeyboardSet());File.Delete(mappings);
        var store=Saved;store.SaveHotas((store.Hotas with{X52Model="x52pro-throttle"}).With(new MapDraft{Preset="Synthetic",Changes=[new(new("DeployHeatSink",SlotKind.Primary),nothing,new(DeviceKey.Planned("x56-stick").Device,null,"Joy_1",[new(DeviceKey.Planned("x52pro-throttle").Device,null,"Joy_34")]))]}));
        OpenCockpit(bound:false);Device("X52Device");Hit("StateButton");Hit("Cards","X52.");Hit("StateButton");assert(Reads("CardText").Contains("1 change waits for the other model."),"A held button belongs to its model: "+Reads("CardText"));Hit("Cards","X52 Pro");
        WriteHotas(KeyboardSet(Bind("LandingGearToggle",On("Primary",Pro,"Joy_8",0))));File.Delete(mappings);Reread();UiTests.Pump();assert(See("StateBar")&&Reads("StateText").StartsWith("The X52 Pro is here")&&Reads("StateText").Contains("Reset"),"And its number is checked too: "+Reads("StateText"));Close();

        // The X56 has the action, but only while a button of the old stick is held. The throttle stays, so a button held there is no reason.
        foreach(var (held,place) in new[]{("Joy_4","Choose a place"),("Joy_7","The X56 stick does it already")})
        {
            Directory.Delete(Path.Combine(root,"cockpit"),true);WriteHotas(KeyboardSet(Bind("LandingGearToggle",On("Primary",Pro,"Joy_2",0))+Bind("SystemMapOpen",On("Primary",X56,"Joy_6",0))));store=Saved;
            store.SaveHotas(store.Hotas.With(new MapDraft{Preset="Synthetic",Changes=[new(new("LandingGearToggle",SlotKind.Secondary),nothing,new(X56,0,"Joy_5",[new(Pro,0,held)]))]}));
            Open();Nav("CockpitNav");Device("X52Device");Part52("StickPart");Choose(In<RadioButton>("OtherSide"));var rows=Lines("OtherList").ToArray();var fire=UiTests.Visuals<RadioButton>(In<ItemsControl>("OtherList")).Single(x=>System.Windows.Automation.AutomationProperties.GetName(x).StartsWith("Fire"));
            assert(UiTests.Visuals<TextBlock>(fire).Any(x=>x.Text==place),$"With {held} held: {place}: "+string.Join(" / ",rows));Close();
        }
    }
}
