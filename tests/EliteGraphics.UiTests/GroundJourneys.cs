using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;
using EliteGraphics.App.Cockpit;
using EliteGraphics.Core.Cockpit;

/// <summary>The ground moves under an open page: a control gets another signal, a binding goes elsewhere, a second controller has the action. What the pilot meant stays, or the page asks again.</summary>
internal sealed partial class Journeys
{
    static readonly BindingSlot none=new("{NoDevice}",null,"",[]);
    static SlotChange Gets(string action,string device,int? index,string key,SlotKind slot=SlotKind.Primary,params BindingKey[] held)=>new(new(action,slot),none,new(device,index,key,held));
    /// <summary>Another window of the console says which control sends a signal.</summary>
    void PlacedElsewhere(string token,string control,string model="x52pro-throttle"){var store=Saved;store.SaveHotas(store.Hotas.With(new PlacedInput(model,token,control)));Reread();UiTests.Pump();}
    void KeptElsewhere(params SlotChange[] changes){var store=Saved;store.SaveHotas(store.Hotas.With(new MapDraft{Preset="Synthetic",Changes=changes}));Reread();UiTests.Pump();}
    void Afresh(string body,bool listed=false)
    {
        if(Directory.Exists(Path.Combine(root,"cockpit")))Directory.Delete(Path.Combine(root,"cockpit"),true);cockpit=new();
        WriteHotas(body);File.Delete(Path.Combine(Options,"Bindings","Synthetic Console.4.2.binds"));if(!listed)File.Delete(Path.Combine(game,"ControlSchemes","DeviceMappings.xml"));OpenCockpit(bound:false);
    }
    void Changed(string body){WriteHotas(body);Reread();UiTests.Pump();}

    /// <summary>An answer is about controls and about what stood in a slot. Neither a new number nor a new binding turns it into another answer.</summary>
    void MovingGround()
    {
        // A move, open at its new place, and then that place gets another signal.
        var free=OldSet.Replace(Button("UseBoostJuice",Pro,"Joy_7"),Bind("UseBoostJuice"));Afresh(free);Device("X52Device");
        void Start(string from){Part52("StickPart");Take(from);Hit("MoveButton");Part52("ThrottlePart");}
        Start("S.A");Choose(Map.Keys["D"]);assert(See("EffectStep")&&Lines("EffectLines").Any(x=>x.Contains("X52 Pro throttle D")),"A move waits for its answer: "+string.Join(" / ",Lines("EffectLines")));
        PlacedElsewhere("Joy_50","D");assert(See("EffectStep")&&Map.Chosen=="D"&&Lines("EffectSince").Any(x=>x=="X52 Pro throttle D  ·  JOY 7")&&Lines("EffectSince").Any(x=>x=="X52 Pro throttle D  ·  JOY 50"),"It stays open on its control, and the page names both signals: "+string.Join(" / ",Lines("EffectSince")));Hit("KeepButton");assert(KeptChanges.SequenceEqual(["SecondaryFire.Primary=SaitekX52Pro Joy_50"]),"And goes to the signal the control has now: "+string.Join(" ",KeptChanges));Press(SetupHead.UndoButton);
        // The control it comes from gets another signal. Nothing is on that one, so nothing moves.
        Start("S.A");Choose(Map.Keys["D"]);PlacedElsewhere("Joy_51","S.A");assert(See("EffectStep")&&Reads("EffectEmpty")=="Nothing would change."&&!In<Button>("KeepButton").IsEnabled&&KeptChanges.Length==0,"The old signal does not move in place of the control: "+string.Join(" / ",Lines("EffectLines"))+Reads("EffectEmpty"));Hit("EffectStep","Cancel");
        // The same while the new place is still asked for.
        Start("S.B");PlacedElsewhere("Joy_52","S.B");assert(See("PickBar"),"The question for a place stays");Choose(Map.Keys["D"]);assert(Reads("EffectEmpty")=="Nothing would change."&&KeptChanges.Length==0,"It asks about the control: "+Reads("EffectEmpty"));Hit("EffectStep","Cancel");
        Start("S.FIRE");PlacedElsewhere("Joy_2","I");assert(!See("PickBar")&&Text("StatusText").Contains("Nothing was moved"),"Without a signal there is nothing to move: "+Text("StatusText"));Close();

        // A whole stick at once. One of its signals turns out to belong to the throttle.
        Afresh(OldSet);Device("X52Device");Choose(In<RadioButton>("StickPart"));Choose(In<RadioButton>("OtherSide"));Hit("OtherList","Move 8 of 11");assert(See("EffectStep"),"All at once");PlacedElsewhere("Joy_3","D");
        assert(!See("EffectStep")&&KeptChanges.Length==0&&Hotas.Open==0&&Text("StatusText").Contains("is closed"),"The answer about the stick ends: "+Text("StatusText"));
        Device("X52Device");Choose(In<RadioButton>("StickPart"));Choose(In<RadioButton>("OtherSide"));Hit("OtherList","Move 7 of 10");foreach(var fix in new[]{"Take ","Leave "})while(UiTests.Visuals<Button>(In<FrameworkElement>("EffectFirst")).Any(x=>x.IsVisible&&System.Windows.Automation.AutomationProperties.GetName(x).StartsWith(fix)))Hit("EffectFirst",fix);
        Hit("KeepButton");assert(KeptChanges.Length>0&&!KeptChanges.Any(x=>x.StartsWith("SecondaryFire.")),"Asked again, the throttle keeps its action: "+string.Join(" ",KeptChanges));Close();

        // Take it off this control, and the action has gone to another one meanwhile.
        string Fire(string key,string held="")=>KeyboardSet(Bind("LandingGearToggle",On("Primary",Pro,"Joy_8")))  .Replace(Bind("SecondaryFire"),Bind("SecondaryFire",On("Primary",Pro,key,null,held)));
        Afresh(Fire("Joy_3"));KeptElsewhere();Device("X52Device");Part52("StickPart");
        void Asks(string control){Take(control);Hit("RestGroups","Take Secondary fire off");assert(See("EffectStep")&&Hotas.Open==1,"The page asks about it");}
        void Ends(string why){assert(!See("EffectStep")&&Hotas.Open==0&&Text("StatusText").Contains("Secondary fire has changed"),why+": "+Text("StatusText"));}
        Asks("S.A");Reread();UiTests.Pump();assert(See("EffectStep")&&!See("EffectNote"),"Reading the same again changes nothing");PlacedElsewhere("Joy_53","D");assert(See("EffectStep"),"Nor does a signal of another control");
        Changed(Fire("Joy_4"));Ends("Elite has it on another control");assert(KeptChanges.Length==0,"Nothing was taken off");
        Asks("S.B");KeptElsewhere(new SlotChange(new("SecondaryFire",SlotKind.Primary),new(Pro,null,"Joy_4",[]),new(Pro,null,"Joy_2",[])));Ends("Another window moved it");assert(KeptChanges.SequenceEqual(["SecondaryFire.Primary=SaitekX52Pro Joy_2"]),"Its change stays: "+string.Join(" ",KeptChanges));
        KeptElsewhere();Asks("S.B");Changed(Fire("Joy_4",$"<Modifier Device=\"{Pro}\" Key=\"Joy_6\" />"));Ends("A button has to be held now");
        // Change what it does is the same question with one more answer.
        Changed(Fire("Joy_4"));Take("S.B");Hit("RestGroups","Secondary fire");Seek("night");Hit("ActionList","Night vision");assert(See("EffectStep")&&Lines("EffectLines").Any(x=>x.Contains("Secondary fire")),"One takes the place of the other");Changed(Fire("Joy_3"));Ends("The first one is gone");
        // A way out of a conflict was for what stood there.
        Changed(Fire("Joy_3"));Take("S.A");Hit("AddButton");Seek("heat sink");Hit("ActionList","Heat sink");Hit("EffectFindings","Take Secondary fire off it");assert(In<Button>("KeepButton").IsEnabled,"The conflict is settled");
        Changed(Fire("Joy_3",$"<Modifier Device=\"{Pro}\" Key=\"Joy_6\" />"));assert(See("EffectStep")&&!Lines("EffectLines").Any(x=>x.Contains("Secondary fire")),"The answer stays without the way out: "+string.Join(" / ",Lines("EffectLines")));Hit("EffectStep","Cancel");assert(KeptChanges.Length==0,"Nothing was kept");Close();
    }

    /// <summary>Another window says which controller the page shows.</summary>
    void PickedElsewhere(DeviceKey key,string model){var store=Saved;var all=store.Hotas.Picked.Where(x=>x.Key!=model).Append(new(model,key)).ToDictionary(x=>x.Key,x=>x.Value);store.SaveHotas(store.Hotas with{Picked=all,X52Model=model.StartsWith("x52")?model:store.Hotas.X52Model});Reread();UiTests.Pump();}
    string In(string file,string action,string slot="Primary"){var at=XDocument.Parse(PresetFile(file)).Root!.Element(action)!.Element(slot)!;return $"{at.Attribute("Device")!.Value}#{at.Attribute("DeviceIndex")?.Value}:{at.Attribute("Key")!.Value}";}

    /// <summary>A slot that holds something else by now ends the answer, however it came to that: a change that was overtaken, a step back, another controller with the same number.</summary>
    void SameSlot()
    {
        const string RawOne="06A30255",RawTwo="06A3075C";string Fire(string device,string key,int? index=null,string more="")=>KeyboardSet(Bind("LandingGearToggle",On("Primary",Pro,"Joy_8"))+more).Replace(Bind("SecondaryFire"),Bind("SecondaryFire",On("Primary",device,key,index)));
        void Asks(string control){Part52("StickPart");Take(control);Hit("RestGroups","Take Secondary fire off");assert(See("EffectStep")&&Hotas.Open==1,"The page asks about it");}
        void Ends(string why){assert(!See("EffectStep")&&Hotas.Open==0&&Text("StatusText").Contains("Secondary fire has changed"),why+": "+Text("StatusText"));}
        // Elite had it on Fire, the pilot moved it to A, and then Elite puts it on B.
        Afresh(Fire(Pro,"Joy_2"));Device("X52Device");var moved=new SlotChange(new("SecondaryFire",SlotKind.Primary),new(Pro,null,"Joy_2",[]),new(Pro,null,"Joy_3",[]));KeptElsewhere(moved);Asks("S.A");Changed(Fire(Pro,"Joy_4"));Ends("The change was overtaken");
        assert(Map.Keys["S.B"].Does=="Secondary fire"&&Map.Keys["S.A"].Does=="not assigned","The drawing shows what Elite has");Tap("ReviewButton");assert(!In<Button>("WriteButton").IsEnabled&&Lines("ReviewFindings").Any(x=>x.Contains("has changed Secondary fire")),"And the review asks about the old change: "+string.Join(" / ",Lines("ReviewFindings")));Hit("ReviewBack");
        Hotas.ShowKept(Hotas.KeptRows.Single());UiTests.Pump();assert(See("Review"),"The list leads to the same question");Hit("ReviewFindings","Take this change back");assert(KeptChanges.Length==0,"Taken back, nothing waits");Hit("ReviewBack");
        // A step back puts it on a control of the same part.
        Changed(Fire(Pro,"Joy_2"));if(See("AllButton"))Hit("AllButton");Part52("StickPart");Take("S.FIRE");Hit("MoveButton");Choose(Map.Keys["S.A"]);Hit("KeepButton");assert(KeptChanges.SequenceEqual(["SecondaryFire.Primary=SaitekX52Pro Joy_3"]),"It is on A");Asks("S.A");Press(SetupHead.UndoButton);Ends("The step back moved it");assert(KeptChanges.Length==0&&Map.Keys["S.FIRE"].Does=="Secondary fire","Fire has it again, and keeps it");
        Press(SetupHead.RedoButton);Asks("S.A");Press(SetupHead.UndoButton);Press(SetupHead.RedoButton);assert(Hotas.Open==0,"And it does not come back by itself");
        // An answer on one control waits while another one is kept. Only the one about the same slot ends.
        Take("S.C_BUTTON");Hit("AddButton");Seek("night");Hit("ActionList","Night vision");Asks2();void Asks2(){Take("S.A");Hit("RestGroups","Take Secondary fire off");assert(Hotas.Open==2,"Two answers wait");}
        Take("S.C_BUTTON");Hit("AddButton");Hit("KeepButton");assert(Hotas.Open==1,"The other question is not touched");Take("S.A");Hit("MoveButton");Choose(Map.Keys["S.B"]);Hit("KeepButton");assert(Hotas.Open==0&&KeptChanges.Contains("SecondaryFire.Primary=SaitekX52Pro Joy_4"),"The one about the slot that moved is over: "+string.Join(" ",KeptChanges));Close();

        // Two controllers of one model with names of their own and the same number on the button.
        string raw=Bind("SystemMapOpen",On("Primary",RawOne,"Joy_8",0))+Bind("GalaxyMapOpen",On("Primary",RawTwo,"Joy_8",0));string Both(string who,string key="Joy_3")=>KeyboardSet(raw).Replace(Bind("SecondaryFire"),Bind("SecondaryFire",On("Primary",who,key,0)));
        Afresh(Both(RawOne),listed:true);Device("X52Device");PickedElsewhere(new(RawOne,0),"x52-throttle");Asks("S.A");Changed(Both(RawTwo));Ends("The other one has it");assert(KeptChanges.Length==0&&Map.Keys["S.A"].Does=="not assigned","Nothing is taken off the other controller");Close();
        // A short press became a long one.
        Afresh(Fire(Pro,"Joy_3"));Device("X52Device");Asks("S.A");Changed(Fire(Pro,"Joy_3").Replace($"<Primary Device=\"{Pro}\" Key=\"Joy_3\"></Primary>",$"<Primary Device=\"{Pro}\" Key=\"Joy_3\"><Hold Value=\"1\" /></Primary>"));Ends("It needs a long press now");Close();
        // What is written at the end is what the page showed.
        Afresh(Fire(Pro,"Joy_2"));Device("X52Device");KeptElsewhere(moved);Asks("S.A");Changed(Fire(Pro,"Joy_4"));Take("S.B");Hit("RestGroups","Take Secondary fire off");assert(Lines("EffectLines").Any(x=>x.Contains("X52 Pro stick B"))&&!Lines("EffectLines").Any(x=>x.Contains("X52 Pro stick A")),"Asked again, it is about what Elite has: "+string.Join(" / ",Lines("EffectLines")));Hit("KeepButton");
        Tap("ReviewButton");Hit("WriteButton");assert(In("Synthetic Console","SecondaryFire")=="{NoDevice}#:"&&In("Synthetic Console","LandingGearToggle").EndsWith("Joy_8"),"Said so, it is off: "+In("Synthetic Console","SecondaryFire"));Close();
    }

    /// <summary>Elite writes while an answer is open. The answer finds its controller again, shows what is another effect by now, or ends with a word. It is never left where nobody can open it.</summary>
    void OpenMeanwhile()
    {
        // Elite's list knows the stick, the preset does not. Then the pilot binds the stick in Elite.
        string There(params int[] index)=>KeyboardSet(string.Concat(index.Select(x=>Bind(new[]{"LandingGearToggle","SystemMapOpen"}[x],On("Primary",X56,"Joy_6",x)))));
        Afresh(KeyboardSet(),listed:true);var pads=cockpit!.Inputs;pads.Connected["x56-stick"]=1;Device("X56Device");assert(Reads("Subtitle").Contains("not in this preset"),"Only the list knows it: "+Reads("Subtitle"));
        Take("TRIGGER");Hit("AddButton");Seek("cargo");Hit("ActionList","Cargo scoop");Changed(There(0));assert(Hotas.Open==1&&See("EffectStep")&&Map.Chosen=="TRIGGER"&&Lines("EffectLines").Any(x=>x.Contains("X56 stick Trigger (no. 0)")),"The answer is on the stick that came: "+string.Join(" / ",Lines("EffectLines")));Hit("KeepButton");assert(Hotas.Open==0&&KeptChanges.Single().EndsWith("Joy_1")&&Remembered.Draft("Synthetic").Changes.Single().After.DeviceIndex is null or 0,"And is kept for it: "+string.Join(" ",KeptChanges));Close();
        // The same for a move that waits for its place, and for a signal without a control.
        Afresh(KeyboardSet(Bind("GalaxyMapOpen",On("Primary",Pro,"Joy_8"))).Replace(Bind("SecondaryFire"),Bind("SecondaryFire",On("Primary",Pro,"Joy_3"))),listed:true);cockpit!.Inputs.Connected["x56-stick"]=1;pads=cockpit.Inputs;Device("X52Device");Part52("StickPart");Take("S.A");Hit("MoveButton");Device("X56Device");Choose(Map.Keys["A"]);assert(See("EffectStep"),"A move to a stick of the list");
        Changed(There(0).Replace(Bind("SecondaryFire"),Bind("SecondaryFire",On("Primary",Pro,"Joy_3")))+Bind("GalaxyMapOpen",On("Primary",Pro,"Joy_8")));assert(Hotas.Open==1&&Lines("EffectLines").Any(x=>x.Contains("X56 stick A (no. 0)")),"It goes along: "+string.Join(" / ",Lines("EffectLines")));Close();
        Afresh(KeyboardSet());pads=cockpit!.Inputs;pads.Connected["x56-stick"]=1;Device("X56Device");Hit("PressButton");Until(()=>Reads("PressTitle")=="Press the control.",14);pads.Press("Joy_40");assert(Until(()=>Reads("PressTitle")=="A signal without a place.",14),"The stick sends something the drawing does not have");pads.Release("Joy_40");Hit("PressMain");Hit("AddButton");Seek("cargo");Hit("ActionList","Cargo scoop");
        Changed(There(0));assert(Hotas.Open==1&&See("EffectStep"),"An answer on a signal goes along as well");Hit("KeepButton");assert(KeptChanges.Single().EndsWith("Joy_40"),"And is kept: "+string.Join(" ",KeptChanges));Close();
        // The chosen one of two leaves the preset.
        Afresh(There(0,1));Device("X56Device");Hit("Cards","X56 stick, no. 1");Take("TRIGGER");Hit("AddButton");Seek("cargo");Hit("ActionList","Cargo scoop");assert(Hotas.Open==1,"An answer waits on no. 1");Changed(There(0));assert(Hotas.Open==0&&Text("StatusText").Contains("does not have that controller now"),"It ends with a word and is not left behind: "+Text("StatusText"));Close();

        // The page chose the free slot. Elite fills it, and then the other one.
        string Scoop(string first,string second="")=>KeyboardSet(Bind("LandingGearToggle",On("Primary",X56,"Joy_6",0))).Replace(Bind("ToggleCargoScoop",Keyed("Primary","Key_Home")),Bind("ToggleCargoScoop",first,second));
        Afresh(Scoop(""));Device("X56Device");Take("TRIGGER");Hit("AddButton");Seek("cargo");Hit("ActionList","Cargo scoop");assert(Lines("EffectLines").Any(x=>x.Contains("primary"))&&!See("EffectNote"),"It would go to the free first slot: "+string.Join(" / ",Lines("EffectLines")));
        Changed(Scoop(Keyed("Primary","Key_Home")));assert(See("EffectNote")&&Lines("EffectSince").SequenceEqual(["Cargo scoop, primary","Before","Nothing","Now","Key Home"])&&Lines("EffectLines").Any(x=>x.Contains("secondary")),"The page says that it is another effect now: "+string.Join(" / ",Lines("EffectSince"))+" / "+string.Join(" / ",Lines("EffectLines")));Shoot("effect-changed");
        Changed(Scoop(Keyed("Primary","Key_Home"),Keyed("Secondary","Key_End")));assert(See("CardStep")&&Reads("CardTitle")=="Which one gives way?","With both taken it asks: "+Reads("CardTitle"));Hit("Cards","Secondary");assert(!See("EffectNote")&&In<Button>("KeepButton").IsEnabled,"What the pilot says now counts");
        Changed(Scoop(Keyed("Primary","Key_Home"),Keyed("Secondary","Key_PageUp")));assert(See("CardStep"),"For what stood there, and not for the next one");Hit("CardBack");Hit("WhatStep","‹  Back");assert(KeptChanges.Length==0,"Nothing was kept");Close();
        // One action of a move was unticked. Elite gives its slot to a key.
        string Two(string fire)=>KeyboardSet(Bind("LandingGearToggle",On("Primary",X56,"Joy_6",0))).Replace(Bind("SecondaryFire"),Bind("SecondaryFire",fire)).Replace(Bind("BuggyPrimaryFireButton"),Bind("BuggyPrimaryFireButton",On("Primary",X56,"Joy_1",0)));
        Afresh(Two(On("Primary",X56,"Joy_1",0)));Device("X56Device");Take("TRIGGER");Hit("MoveButton");Choose(Map.Keys["A"]);var tick=UiTests.Visuals<CheckBox>(In<ItemsControl>("EffectLines")).First(x=>x.IsVisible&&System.Windows.Automation.AutomationProperties.GetName(x).Contains("Secondary fire"));tick.IsChecked=false;tick.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));UiTests.Pump();assert(Lines("EffectLines").Any(x=>x.Contains("stays")),"One stays behind: "+string.Join(" / ",Lines("EffectLines")));
        Changed(Two(Keyed("Primary","Key_V")));assert(!Lines("EffectLines").Any(x=>x.Contains("Secondary fire")),"A key has nothing to do with the move: "+string.Join(" / ",Lines("EffectLines")));Changed(Two(On("Primary",X56,"Joy_1",0)));assert(Lines("EffectLines").Any(x=>x.Contains("Secondary fire"))&&!Lines("EffectLines").Any(x=>x.Contains("stays"))&&See("EffectNote"),"Back on the trigger it is part of it again, and the page says that something changed: "+string.Join(" / ",Lines("EffectLines")));
        // Another answer at a place where one waits.
        Hit("EffectStep","Cancel");Take("B");Hit("AddButton");Seek("night");Hit("ActionList","Night vision");Take("TRIGGER");Hit("MoveButton");Choose(Map.Keys["B"]);assert(Text("StatusText").Contains("takes the place of an open answer on X56 stick B")&&Hotas.Open==1,"The one before does not go without a word: "+Text("StatusText"));Close();
        // Two controls exchange their signals in another window. Both answers go with their controls.
        Afresh(KeyboardSet(Bind("LandingGearToggle",On("Primary",Pro,"Joy_8"))));Device("X52Device");void Answer2(string control,string words,string action){Take(control);Hit("AddButton");Seek(words);Hit("ActionList",action);}
        Part52("StickPart");Answer2("S.A","cargo","Cargo scoop");Answer2("S.B","night","Night vision");{var store=Saved;store.SaveHotas(store.Hotas.With(new PlacedInput("x52pro-throttle","Joy_4","S.A")).With(new PlacedInput("x52pro-throttle","Joy_3","S.B")));Reread();UiTests.Pump();}
        assert(Hotas.Open==2,"Both are still open: "+Text("StatusText"));Take("S.A");Hit("AddButton");Hit("KeepButton");Take("S.B");Hit("AddButton");Hit("KeepButton");assert(KeptChanges.Any(x=>x.StartsWith("ToggleCargoScoop")&&x.EndsWith("Joy_4"))&&KeptChanges.Any(x=>x.StartsWith("NightVisionToggle")&&x.EndsWith("Joy_3")),"Each is kept on the new signal of its control: "+string.Join(" ",KeptChanges));
        // Another window turns the page to another setup. An answer for the first one is not kept in it.
        Answer2("S.FIRE","heat sink","Heat sink");{var store=Saved;var all=store.Hotas.With(new HotasSetup("","Synthetic","Second",new MapDraft{Preset="Synthetic"}));store.SaveHotas(all.Use(all.Setups.Single(x=>x.Name=="Second").Id));Reread();UiTests.Pump();}
        assert(Hotas.Open==0&&Text("StatusText").Contains("another setup now")&&KeptChanges.Length==0,"The answer ends with a word: "+Text("StatusText"));Close();
        // Before the first change there is no setup. The one another window makes meanwhile, or a copy of it, is not the one of this answer.
        foreach(var fork in new[]{false,true})
        {
            Afresh(OldSet+Bind("ToggleCargoScoop")+Bind("NightVisionToggle"));Device("X56Device");Answer2("TRIGGER","cargo","Cargo scoop");{var store=Saved;store.SaveHotas(store.Hotas.With(new MapDraft{Preset="Synthetic",Changes=[Gets("NightVisionToggle",Pro,null,"Joy_16")]}));if(fork){var id=store.Hotas.Setup("Synthetic").Id;store.ForkVersion(store.KeepVersion(store.Hotas,id,"One",VersionOrigin.Saved),id,1,"Second",false);}Reread();UiTests.Pump();}
            assert(Hotas.Open==0&&Text("StatusText").Contains("another setup now")&&Remembered.Setups.Count==(fork?2:1)&&Remembered.Setups.All(x=>x.Draft.Changes.Count==1),$"The answer ends, and no setup gets it, fork {fork}: "+Text("StatusText"));Close();
        }
        // The first change made here gives the setup its ID. That is no other one.
        Afresh(OldSet+Bind("ToggleCargoScoop")+Bind("NightVisionToggle"));Device("X56Device");Answer2("TRIGGER","cargo","Cargo scoop");Answer2("B","night","Night vision");Hit("KeepButton");assert(Hotas.Open==1,"The other answer stays when the first one is kept: "+Text("StatusText"));
        // A whole stick comes to where an answer waits.
        Device("X52Device");Choose(In<RadioButton>("StickPart"));Choose(In<RadioButton>("OtherSide"));Hit("OtherList","Move ");assert(See("EffectStep")&&(Hotas.Open==2||Text("StatusText").Contains("takes the place of an open answer")),"It says what it replaces: "+Hotas.Open+" / "+Text("StatusText"));Close();
        // Another window keeps something while this one makes a version. That is refused, and the answer stays: the setup is the same.
        Afresh(Scoop(""));KeptElsewhere(Gets("DeployHeatSink",X56,0,"Joy_3"));Device("X56Device");Answer2("TRIGGER","cargo","Cargo scoop");{var store=Saved;store.SaveHotas(store.Hotas.With(new MapDraft{Preset="Synthetic",Changes=[Gets("NightVisionToggle",X56,0,"Joy_2")]}));}
        InHistory(SetupHead,at=>{Answer("Save",check:x=>UiTests.Visuals<TextBox>(x).Single().Text="Late");Press(Of<Button>(at,"ExtraButton"));});assert(Hotas.Open==1&&!Text("StatusText").Contains("another setup"),"A refused version closes no answer: "+Text("StatusText"));Close();
        // A question without an answer does not keep an answer out of its place.
        Afresh(KeyboardSet(Bind("LandingGearToggle",On("Primary",X56,"Joy_6",0))).Replace(Bind("BuggyPrimaryFireButton"),Bind("BuggyPrimaryFireButton",On("Primary",X56,"Joy_40",0))));KeptElsewhere();Device("X56Device");Choose(In<RadioButton>("OtherSide"));Choose(UiTests.Visuals<RadioButton>(In<ItemsControl>("OtherList")).First());Hit("AddButton");Seek("night");Answer2("TRIGGER","cargo","Cargo scoop");PlacedElsewhere("Joy_40","TRIGGER","x56-stick");
        assert(Hotas.Open==1&&See("EffectStep")&&Map.Chosen=="TRIGGER","The answer goes to the signal of its control: "+Text("StatusText"));Hit("KeepButton");assert(KeptChanges.Single().EndsWith("Joy_40"),"And is kept there: "+string.Join(" ",KeptChanges));Close();
        // The effect is the same and means more: the other way is gone.
        string Way2(string other)=>KeyboardSet(Bind("LandingGearToggle",On("Primary",X56,"Joy_6",0))).Replace(Bind("SecondaryFire"),Bind("SecondaryFire",On("Primary",X56,"Joy_1",0),other));
        Afresh(Way2(Keyed("Secondary","Key_C")));Device("X56Device");Take("TRIGGER");Hit("RestGroups","Take Secondary fire off");assert(!See("EffectNote")&&Lines("EffectLines").Any(x=>x.Contains("stays")),"A key still does it");Changed(Way2(""));assert(See("EffectStep")&&Lines("EffectSince").SequenceEqual(["Secondary fire, secondary","Before","Key C","Now","Nothing"])&&Lines("EffectFindings").Any(x=>x.Contains("Nothing else does")),"Now nothing else would, and the page asks to look again: "+string.Join(" / ",Lines("EffectFindings")));Close();
        // The button held for a move belongs to another controller of the same model by now. Both have the same number, and only the ID tells them apart.
        const string RawOne="06A30255",RawTwo="06A3075C";string Held(string who)=>KeyboardSet(Bind("LandingGearToggle",On("Primary",RawOne,"Joy_8",0))+Bind("SystemMapOpen",On("Primary",RawTwo,"Joy_8",0))).Replace(Bind("SecondaryFire"),Bind("SecondaryFire",On("Primary",X56,"Joy_1",0,$"<Modifier Device=\"{who}\" DeviceIndex=\"0\" Key=\"Joy_7\" />")));
        Afresh(Held(RawOne));Device("X56Device");Take("TRIGGER");Hit("MoveButton");Choose(Map.Keys["A"]);assert(Lines("EffectLines").Any(x=>x.Contains(RawOne))&&!See("EffectNote"),"The page says which one is held: "+string.Join(" / ",Lines("EffectLines")));Reread();UiTests.Pump();assert(!See("EffectNote"),"The same again asks nothing");
        Changed(Held(RawTwo));assert(See("EffectNote")&&Lines("EffectSince").SequenceEqual(["Secondary fire, primary: the button that is held","Before",$"X52 throttle D (no. 0, {RawOne})","Now",$"X52 throttle D (no. 0, {RawTwo})"])&&Lines("EffectLines").Any(x=>x.Contains(RawTwo)),"It is another one now, and the page shows both: "+string.Join(" / ",Lines("EffectSince")));Shoot("held-changed");Hit("KeepButton");assert(Remembered.Draft("Synthetic").Changes.Single().After.Modifiers.Single().Device==RawTwo,"Seen again, it is kept as shown");Close();
        // Elite writes the name where it wrote an ID before, and its list has both IDs under that name. Nobody can say which one it is now, so the answer does not go there by itself.
        const string Name="SaitekX52";string Who(string who)=>KeyboardSet(Bind("LandingGearToggle",On("Primary",who,"Joy_8",0)));
        Afresh(Who(RawOne),listed:true);KeptElsewhere(Gets("NightVisionToggle",RawTwo,0,"Joy_3"));Device("X52Device");Answer2("D","cargo","Cargo scoop");assert(Hotas.Open==1,"An answer on a controller with an ID");
        Changed(Who(Name));assert(Hotas.Open==0&&Text("StatusText").Contains(RawOne)&&Text("StatusText").Contains("does not have that controller now"),"It ends and names the controller it was for: "+Text("StatusText"));
        var still=Remembered.Draft("Synthetic").Changes.Single();Tap("ReviewButton");assert(still.After.Device==RawTwo&&!In<Button>("WriteButton").IsEnabled,"What was kept for the other ID stays with it, and nothing is written: "+still.After.Device);Close();
        // The preset has a controller by its name and by an ID. It could be one, so an action does not get the same button under both.
        Afresh(KeyboardSet(Bind("LandingGearToggle",On("Primary",Name,"Joy_8",0))).Replace(Bind("SecondaryFire"),Bind("SecondaryFire",On("Primary",RawOne,"Joy_7",0))));PickedElsewhere(new(Name,0),"x52-throttle");Device("X52Device");Answer2("D","secondary","Secondary fire");
        assert(Reads("EffectEmpty").StartsWith("This could be the same button under another name")&&!In<Button>("KeepButton").IsEnabled&&KeptChanges.Length==0,"The page says why it does not do that: "+Reads("EffectEmpty"));Close();
        // Two actions come to one button, and both clash with a third one there. The way out belongs to the card it was taken from, so it goes when that action is taken back.
        foreach(var (mine,other) in new[]{("Cargo scoop","Secondary fire"),("Secondary fire","Cargo scoop")})
        {
            var trigger=On("Primary",X56,"Joy_1",0);Afresh(KeyboardSet(Bind("LandingGearToggle",On("Primary",Pro,"Joy_8",0))).Replace(Bind("SecondaryFire"),Bind("SecondaryFire",trigger)).Replace(Bind("ToggleCargoScoop",Keyed("Primary","Key_Home")),Bind("ToggleCargoScoop",trigger)).Replace(Bind("PrimaryFire",Keyed("Primary","Key_Space")),Bind("PrimaryFire",On("Primary",Pro,"Joy_7",0))));
            Device("X56Device");Take("TRIGGER");Hit("MoveButton");Device("X52Device");Part52("ThrottlePart");Choose(Map.Keys["D"]);var cards=In<ItemsControl>("EffectFindings");FindingCard For(string action)=>cards.Items.OfType<FindingCard>().Single(x=>x.Text.Contains("do both")&&x.Text.Contains("Primary fire")&&x.Text.Contains(action));
            assert(For(mine)!=For(other),"Each of the two has its own card");var way=For(mine).Fixes.Single(x=>x.Title=="Take Primary fire off it");Press(UiTests.Visuals<Button>(cards).Single(x=>ReferenceEquals(x.DataContext,way)));Hit("KeepButton");
            string Id(string action)=>action=="Cargo scoop"?"ToggleCargoScoop":"SecondaryFire";var clear=Remembered.Draft("Synthetic").Changes.Single(x=>x.Id.ActionId=="PrimaryFire");assert(clear.After.IsEmpty&&clear.For==Id(mine),$"{mine}: the free button belongs to its card: {clear.For}");
            Tap("ReviewButton");assert(In<Button>("WriteButton").IsEnabled,"All of it can be written");Hit("ReviewGroups","Take back "+mine);assert(!In<Button>("WriteButton").IsEnabled&&!Hotas.KeptRows.Any(x=>x.Title=="Primary fire")&&Lines("ReviewFindings").Any(x=>x.Contains("Primary fire")),$"Without {mine} the third one has its button again, and {other} asks: "+string.Join(" / ",Lines("ReviewFindings")));
            Hit("ReviewGroups","Take back "+other);assert(KeptChanges.Length==0,"And then nothing is left: "+string.Join(" ",KeptChanges));Close();
        }
        // Changes for two sticks, and the preset has none of them.
        Afresh(There(0,1),listed:true);Device("X56Device");Hit("Cards","X56 stick, no. 0");KeptElsewhere(Gets("SecondaryFire",DeviceKey.Planned("x56-stick").Device,null,"Joy_1"),Gets("DeployHeatSink",X56,1,"Joy_2"));Changed(KeyboardSet());Tap("ReviewButton");
        assert(Lines("ReviewFindings").Count(x=>x=="These changes are for more than one X56 stick.")==1&&Lines("ReviewFindings").Any(x=>x.StartsWith("They are for no. 0 and no. 1, and this preset names none of them."))&&!In<Button>("WriteButton").IsEnabled&&Hotas.KeptRows.Any(x=>x.Note=="X56 stick Trigger (no. 0)"),"The plan stays on the chosen one, and the review says why it waits: "+string.Join(" / ",Lines("ReviewFindings"))+" / "+string.Join(" / ",Hotas.KeptRows));Shoot("two-sticks-gone");Hit("ReviewGroups","Take back Heat sink");assert(!Lines("ReviewFindings").Any(x=>x.StartsWith("These changes are for more than one"))&&In<Button>("WriteButton").IsEnabled,"As the page said, with one stick left it can be written: "+string.Join(" / ",Lines("ReviewFindings"))+Reads("WriteWarning"));Close();
        // Or both come back.
        Afresh(There(0,1),listed:true);Device("X56Device");Hit("Cards","X56 stick, no. 0");KeptElsewhere(Gets("SecondaryFire",DeviceKey.Planned("x56-stick").Device,null,"Joy_1"),Gets("DeployHeatSink",X56,1,"Joy_2"));Changed(KeyboardSet());Changed(There(0,1));Tap("ReviewButton");assert(In<Button>("WriteButton").IsEnabled,"With both in the preset as well: "+Reads("WriteWarning"));Close();
    }

    /// <summary>Elite turns to another preset while something is being done. What was meant for the one before does not go along.</summary>
    void AnotherPreset()
    {
        var gear=Bind("LandingGearToggle",On("Primary",X56,"Joy_6",0));string On1(string action,string was)=>KeyboardSet(gear).Replace(was,Bind(action,On("Primary",X56,"Joy_1",0)));
        string fire=On1("SecondaryFire",Bind("SecondaryFire")),scoop=On1("ToggleCargoScoop",Bind("ToggleCargoScoop",Keyed("Primary","Key_Home")));
        int Kept(string preset)=>Remembered.Draft(preset).Changes.Count;void Whole(){Device("X56Device");if(See("AllButton"))Hit("AllButton");}
        void Assign(){Whole();Take("B");Hit("AddButton");Seek("night");Hit("ActionList","Night vision");assert(See("EffectStep"),"The question is open");}
        void Gone(string says){assert(Hotas.Map.PresetName=="Travel"&&!See("PickBar")&&!See("EffectStep")&&!See("WriteButton")&&Text("StatusText").Contains("This page shows Travel now.")&&Text("StatusText").Contains(says),$"{says} "+Text("StatusText"));}
        // The trigger does something else there, or the same.
        foreach(var travel in new[]{scoop,fire})
        {
            WriteHotas(travel,"Travel");Afresh(fire);Whole();Take("TRIGGER");Hit("MoveButton");Reread();assert(See("PickBar"),"Reading the same preset again leaves the move alone");
            ChooseInElite("Travel");Gone("Nothing was moved.");if(travel==scoop)Shoot("other-preset");Take("A");assert(!See("EffectStep")&&See("RestStep")&&Hotas.Open==0&&Kept("Travel")==0&&Kept("Synthetic")==0,"The next control is only looked at");
            ChooseInElite("Synthetic");assert(!See("PickBar"),"The move does not come back either");
            // The same by way of a moment in which nothing could be read.
            Whole();Take("TRIGGER");Hit("MoveButton");File.Delete(Path.Combine(Options,"Bindings","StartPreset.4.start"));Reread();ChooseInElite("Travel");Gone("Nothing was moved.");
            ChooseInElite("Synthetic");Whole();Take("TRIGGER");Hit("MoveButton");File.Delete(Path.Combine(Options,"Bindings","StartPreset.4.start"));Reread();ChooseInElite("Synthetic");assert(See("PickBar"),"The same preset is back, and so is the question");
            Choose(Map.Keys["A"]);Hit("KeepButton");assert(Kept("Synthetic")==1&&Kept("Travel")==0,"It is kept where it was meant");Close();
        }
        // An action that waits for its control.
        WriteHotas(scoop,"Travel");Afresh(fire);Whole();In<TextBox>("FindBox").Text="night";UiTests.Pump();Hit("ActionList","Night vision");assert(See("PickBar"),"The action asks for a control");ChooseInElite("Travel");Gone("Nothing was assigned.");ChooseInElite("Synthetic");
        // An open answer stays with its preset.
        Assign();ChooseInElite("Travel");Gone("The open answer waits in Synthetic.");assert(Hotas.Open==1,"It is not lost");Take("B");assert(See("RestStep")&&Reads("RestEmpty").Length>0,"Nothing is open here");
        Assign();Hit("KeepButton");assert(Kept("Travel")==1&&Kept("Synthetic")==0&&Hotas.Open==1,"Each preset has its own");ChooseInElite("Synthetic");Whole();Take("B");assert(See("EffectStep"),"There it is again");Hit("KeepButton");assert(Kept("Synthetic")==1,"And kept");
        // The review with a name the pilot typed.
        void Typed(){Tap("ReviewButton");In<TextBox>("CopyName").Text="Night fight";UiTests.Pump();assert(See("WriteButton")&&In<Button>("WriteButton").IsEnabled,"Ready to write: "+Reads("WriteWarning"));}
        Typed();Reread();assert(See("WriteButton")&&In<TextBox>("CopyName").Text=="Night fight","Reading the same preset again keeps the name");ChooseInElite("Travel");Gone("The review of Synthetic is closed.");
        Tap("ReviewButton");assert(In<TextBox>("CopyName").Text=="Travel Console","The name is for a copy of this preset: "+In<TextBox>("CopyName").Text);Hit("ReviewBack");
        // The same when the pilot picks the preset in the list.
        File.WriteAllText(Path.Combine(Options,"Bindings","StartPreset.4.start"),"Synthetic\nSynthetic\nSynthetic\nTravel");Reread();assert(Hotas.Map.PresetName=="Synthetic","The ship has the first one");Typed();
        Part<ComboBox>("PresetBox").SelectedItem="Travel";UiTests.Pump();assert(Hotas.Map.PresetName=="Travel"&&!See("WriteButton"),"The list leads there");Tap("ReviewButton");assert(In<TextBox>("CopyName").Text=="Travel Console","No name came along: "+In<TextBox>("CopyName").Text);
        ChooseInElite("Travel");assert(See("WriteButton")&&In<Button>("WriteButton").IsEnabled,"The ship uses it too, and it can be written: "+Reads("WriteWarning")+" / "+string.Join(" / ",Lines("ReviewFindings")));Hit("WriteButton");assert(PresetFile("Travel Console").Contains("Joy_3")&&!File.Exists(Path.Combine(Options,"Bindings","Night fight.4.2.binds")),"Only the copy that was named is there: "+Text("StatusText"));Close();
    }

    /// <summary>The standard X52 and the Pro are two controllers, and each has its own plan, whichever one the page shows.</summary>
    void TwoModels()
    {
        string plannedStandard=DeviceKey.Planned("x52-throttle").Device,plannedPro=DeviceKey.Planned("x52pro-throttle").Device;const string Standard="SaitekX52";
        string With(params (string Device,int Index)[] there)=>KeyboardSet(string.Concat(new[]{"LandingGearToggle","SystemMapOpen","GalaxyMapOpen"}.Zip(there).Select(x=>Bind(x.First,On("Primary",x.Second.Device,"Joy_8",x.Second.Index)))));
        string[] Write(){Hit("WriteButton");var copy=XDocument.Parse(PresetFile("Synthetic Console")).Root!;var all=new[]{"SecondaryFire","DeployHeatSink","NightVisionToggle"}.Select(x=>string.Join(" ",copy.Element(x)!.Element("Primary")!.DescendantsAndSelf().Select(y=>$"{y.Attribute("Device")!.Value}#{y.Attribute("DeviceIndex")?.Value}:{y.Attribute("Key")!.Value}"))).ToArray();Hit("UndoButton");return all;}
        foreach(var first in new[]{Standard,Pro})
        {
            Afresh(KeyboardSet());KeptElsewhere(Gets("SecondaryFire",plannedStandard,null,"Joy_1"),Gets("DeployHeatSink",plannedPro,null,"Joy_2"),Gets("NightVisionToggle",plannedPro,null,"Joy_7",SlotKind.Primary,new BindingKey(plannedStandard,null,"Joy_4")));
            Changed(With((first,0)));File.Delete(Path.Combine(game,"ControlSchemes","DeviceMappings.xml"));Reread();UiTests.Pump();Device("X52Device");Tap("ReviewButton");var other=first==Pro?"The X52 is still planned.":"The X52 Pro is still planned.";
            assert(Lines("ReviewFindings").Contains(other)&&!In<Button>("WriteButton").IsEnabled,"The other one still waits: "+string.Join(" / ",Lines("ReviewFindings")));Hit("ReviewBack");
            Changed(With((first,0),(first==Pro?Standard:Pro,1)));Device("X56Device");Device("X52Device");var (standard,pro)=first==Pro?(1,0):(0,1);string[] meant=[$"{Standard}#{standard}:Joy_1",$"{Pro}#{pro}:Joy_2",$"{Pro}#{pro}:Joy_7 {Standard}#{standard}:Joy_4"];
            assert(Reads("CardTitle")=="Which X52?","The page shows one, so it asks which");Tap("ReviewButton");assert(In<Button>("WriteButton").IsEnabled&&Write().SequenceEqual(meant),"Both plans are on their controllers, and both can be written: "+Reads("WriteWarning"));Hit("ReviewBack");
            foreach(var (card,index,action,control) in new[]{("X52 Pro",pro,"Heat sink","S.FIRE"),("X52,",standard,"Secondary fire","S.TRIGGER")})
            {
                if(!See("CardStep"))Hit("StateButton");Hit("Cards",card);if(See("AllButton"))Hit("AllButton");Part52("StickPart");assert(Map.Keys[control].Does==action&&Reads("StateText")==$"This is {(card=="X52,"?"X52":"X52 Pro")}, no. {index}. The preset names more than one.","The page shows its plan and says which one it is: "+Map.Keys[control].Does+" / "+Reads("StateText"));
                if(card!="X52,")Shoot("one-of-two");Tap("ReviewButton");assert(Write().SequenceEqual(meant),"What the page shows changes nothing in the copy");Hit("ReviewBack");
            }
            Close();
        }
        // Two of one model and one of the other. Each pick is for its own model and stays.
        Afresh(KeyboardSet());KeptElsewhere(Gets("SecondaryFire",plannedStandard,null,"Joy_1"),Gets("DeployHeatSink",plannedPro,null,"Joy_2"),Gets("NightVisionToggle",plannedPro,null,"Joy_7",SlotKind.Primary,new BindingKey(plannedStandard,null,"Joy_4")));Changed(With((Standard,0),(Standard,1),(Pro,0)));Device("X52Device");
        Hit("Cards","X52 Pro");Tap("ReviewButton");assert(Lines("ReviewFindings").Contains("The X52 is still planned.")&&!In<Button>("WriteButton").IsEnabled,"Which X52 it is was not said yet");Hit("ReviewBack");if(See("AllButton"))Hit("AllButton");
        Hit("StateButton");assert(Reads("CardTitle")=="Which X52?"&&Lines("Cards").Contains("Shown now"),"The choice can be made again");Shoot("which-one");Hit("Cards","X52, no. 1");if(See("AllButton"))Hit("AllButton");Hit("StateButton");Hit("Cards","X52 Pro");
        Tap("ReviewButton");assert(In<Button>("WriteButton").IsEnabled&&Write().SequenceEqual([$"{Standard}#1:Joy_1",$"{Pro}#0:Joy_2",$"{Pro}#0:Joy_7 {Standard}#1:Joy_4"]),"The pick of the first model stays when the page shows the other one: "+string.Join(" / ",Lines("ReviewFindings")));Close();
    }

    /// <summary>The drawing, the words and the edit are always about one controller.</summary>
    void OtherController()
    {
        string both=KeyboardSet().Replace(Bind("SecondaryFire"),Bind("SecondaryFire",On("Primary",X56,"Joy_1",0))).Replace(Bind("DeployHeatSink"),Bind("DeployHeatSink",On("Primary",X56,"Joy_1",1)));Afresh(both);Device("X56Device");Hit("Cards","X56 stick, no. 1");if(See("AllButton"))Hit("AllButton");
        void Find(string words,string action){In<TextBox>("FindBox").Text=words;UiTests.Pump();Hit("ActionList",action);}
        assert(Map.Keys["TRIGGER"].Does=="Heat sink"&&Reads("StateText").StartsWith("This is X56 stick, no. 1."),"One of two is on the page: "+Reads("StateText"));
        Find("secondary","Secondary fire");assert(Reads("CardTitle")=="Secondary fire is on another controller."&&Reads("CardText")=="It is on X56 stick Trigger (no. 0). The page shows X56 stick, no. 1."&&Map.Chosen==null&&!See("RestStep"),"The other stick is not opened on this drawing: "+Reads("CardTitle")+" "+Reads("CardText"));Shoot("other-controller");
        Hit("CardBack");assert(Map.Keys["TRIGGER"].Does=="Heat sink"&&Remembered.Picked["x56-stick"].Index==1,"Back leaves everything as it is");Find("secondary","Secondary fire");
        Hit("Cards","Show X56 stick, no. 0");assert(Reads("RestName")=="Trigger"&&Reads("RestPlace").Contains("X56 stick, no. 0")&&Lines("RestGroups").Contains("Secondary fire")&&Map.Chosen=="TRIGGER","Shown, it is the same controller everywhere: "+Reads("RestPlace"));Shoot("other-controller-shown");
        Hit("RestGroups","Take Secondary fire off");Hit("KeepButton");var change=Remembered.Draft("Synthetic").Changes.Single();assert(change is {Id:{ActionId:"SecondaryFire",Slot:SlotKind.Primary},Before.DeviceIndex:0,After.IsEmpty:true},"The edit is for that one: "+change);
        // The list of kept changes leads the same way.
        Hit("AllButton");Hit("StateButton");Hit("Cards","X56 stick, no. 1");Hotas.ShowKept(Hotas.KeptRows.Single());UiTests.Pump();assert(Reads("CardTitle")=="Secondary fire is on another controller."&&!See("RestStep"),"So does a kept change: "+Reads("CardTitle"));Hit("Cards","Show X56 stick, no. 0");assert(Reads("RestPlace").Contains("no. 0")&&Map.Chosen=="TRIGGER","And shows it there");Close();
        // The other stick has an action only as long as the plan is not for it. To choose it takes that action off, so there is nothing to open.
        Afresh(both);Device("X56Device");Hit("Cards","X56 stick, no. 0");{var plan=DeviceKey.Planned("x56-stick").Device;KeptElsewhere(Gets("ToggleCargoScoop",plan,null,"Joy_1",SlotKind.Secondary),new SlotChange(new("DeployHeatSink",SlotKind.Primary),new(X56,1,"Joy_1",[]),none){For="ToggleCargoScoop",ForSlot=SlotKind.Secondary});}
        if(See("AllButton"))Hit("AllButton");Find("heat sink","Heat sink");assert(See("CardStep"),"It is on the other one: "+Reads("CardTitle"));Hit("Cards","Show X56 stick, no. 1");assert(!See("RestStep")&&Text("StatusText").Contains("not there any more"),"The choice took it off, and the page says so: "+Text("StatusText"));Close();
        // The one the pilot chose leaves the preset. The one that is left is not taken for it.
        Afresh(both);Device("X56Device");Hit("Cards","X56 stick, no. 1");KeptElsewhere(Gets("NightVisionToggle",DeviceKey.Planned("x56-stick").Device,null,"Joy_6"));assert(Map.Keys["D"].Does!=""&&Hotas.KeptRows.Single().Note.Contains("no. 1"),"The plan is on the chosen one: "+Hotas.KeptRows.Single());
        Changed(both.Replace(On("Primary",X56,"Joy_1",1),""));assert(Reads("CardTitle")=="Is this your X56 stick now?"&&Reads("CardText")=="You chose no. 1, and this preset has no. 0. What you planned waits until you say so."&&!Hotas.KeptRows.Single().Note.Contains("no."),"It asks, and the plan waits: "+Reads("CardTitle")+" "+Reads("CardText")+" "+Hotas.KeptRows.Single());Shoot("chosen-gone");
        Hit("Cards","X56 stick, no. 0");assert(Hotas.KeptRows.Single().Note.Contains("no. 0")&&!See("CardStep"),"Said so, the plan goes to it: "+Hotas.KeptRows.Single());Close();
        // The same control on a standard X52 and on a Pro.
        Afresh(both.Replace(X56+"\" DeviceIndex=\"0\"","SaitekX52\" DeviceIndex=\"0\"").Replace(X56+"\" DeviceIndex=\"1\"",Pro+"\" DeviceIndex=\"0\""));Device("X52Device");Hit("Cards","X52 Pro");Find("secondary","Secondary fire");assert(Reads("CardText").Contains("X52 stick Trigger (no. 0)")&&Reads("CardText").Contains("The page shows X52 Pro, no. 0."),"Two models are two controllers: "+Reads("CardText"));
        Hit("Cards","Show X52, no. 0");assert(Reads("Title")=="X52"&&Map.Chosen=="S.TRIGGER"&&Lines("RestGroups").Contains("Secondary fire"),"And the page turns to the other model: "+Reads("Title"));Close();
        // Another window turns the page to the other controller while a control is open, and while a move waits.
        string two=both.Replace(X56+"\" DeviceIndex=\"0\"","SaitekX52\" DeviceIndex=\"0\"").Replace(X56+"\" DeviceIndex=\"1\"",Pro+"\" DeviceIndex=\"0\"");Afresh(two);Device("X52Device");Hit("Cards","X52 Pro");if(See("AllButton"))Hit("AllButton");Part52("StickPart");Take("S.TRIGGER");assert(Lines("RestGroups").Contains("Heat sink"),"The trigger of the Pro is open");
        PickedElsewhere(new("SaitekX52",0),"x52-throttle");assert(Reads("Title")=="X52"&&!See("RestStep")&&Map.Chosen==null&&Reads("CardTitle")=="Trigger is on another controller.","It is not edited on the drawing of the other one: "+Reads("Title")+" / "+Reads("CardTitle"));
        Hit("Cards","Show X52 Pro, no. 0");assert(Reads("Title")=="X52 Pro"&&Lines("RestGroups").Contains("Heat sink")&&Map.Chosen=="S.TRIGGER","Shown, it is open again");
        Hit("MoveButton");PickedElsewhere(new("SaitekX52",0),"x52-throttle");assert(See("PickBar")&&Reads("PickText").Contains("X52 Pro"),"The move still says where it starts: "+Reads("PickText"));Press(UiTests.Visuals<Button>(In<FrameworkElement>("PickBar")).Single());assert(!See("RestStep")&&Reads("CardTitle")=="Trigger is on another controller.","Cancelled, it does not open there either: "+Reads("CardTitle"));Close();
        Afresh(both);Device("X56Device");Hit("Cards","X56 stick, no. 1");if(See("AllButton"))Hit("AllButton");Take("TRIGGER");Hit("MoveButton");PickedElsewhere(new(X56,0),"x56-stick");Choose(Map.Keys["A"]);assert(Lines("EffectLines").Any(x=>x.Contains("Trigger (no. 1)")&&x.Contains("(no. 0)")),"A move to the other stick names both: "+string.Join(" / ",Lines("EffectLines")));Hit("EffectStep","Cancel");
        // What was searched for has gone elsewhere, or the page has another preset.
        Hit("AllButton");Find("heat sink","Heat sink");assert(See("CardStep"),"It is on the other stick");Changed(both.Replace(On("Primary",X56,"Joy_1",1),On("Primary",X56,"Joy_9",1)));assert(!See("CardStep"),"The offer goes with the action");Find("heat sink","Heat sink");Hit("Cards","Show X56 stick, no. 1");assert(Lines("RestGroups").Contains("Heat sink"),"Searched again, it is found where it is");Close();
        // Held for a key: the search leads to the control that is held.
        Afresh(KeyboardSet(Bind("LandingGearToggle",On("Primary",Pro,"Joy_8"))).Replace(Bind("NightVisionToggle"),Bind("NightVisionToggle",On("Primary","Keyboard","Key_N",null,$"<Modifier Device=\"{Pro}\" Key=\"Joy_4\" />"))));Device("X52Device");Find("night","Night vision");
        assert(Map.Chosen=="S.B"&&In<RadioButton>("StickPart").IsChecked==true&&Lines("RestGroups").Any(x=>x.StartsWith("Held for it"))&&Text("StatusText").StartsWith("Night vision needs this held:")&&!See("PickBar"),"A held button is found, and nothing new is started: "+Text("StatusText")+" / "+string.Join(" / ",Lines("RestGroups")));Close();
    }

    /// <summary>A found signal moves the plans in every step along, and steps that have nothing to do with it stay as they are.</summary>
    void StepsStay()
    {
        var there=Bind("LandingGearToggle",On("Primary",Pro,"Joy_8",0))+Bind("SystemMapOpen",On("Primary",X56,"Joy_6",0));Afresh(KeyboardSet());Device("X52Device");Hit("Cards","X52 Pro");Give("MFD.START","night","Night vision");Device("X56Device");Give("TRIGGER","secondary","Secondary fire");
        Changed(KeyboardSet(there));Give("A","heat sink","Heat sink");Press(SetupHead.UndoButton);assert(SetupHead.UndoButton.IsEnabled&&SetupHead.RedoButton.IsEnabled&&KeptChanges.Length==2,"One step is taken back, two are behind it");
        Device("X52Device");Take("MFD.RESET");Hit("RestPlaceLink");Hit("Cards","Start / Stop");Hit("AllButton");assert(Map.Keys["MFD.START"].Does=="Night vision"&&SetupHead.UndoButton.IsEnabled&&SetupHead.RedoButton.IsEnabled,"The plan is on the found signal, and every step is still there");
        Press(SetupHead.RedoButton);assert(KeptChanges.Length==3&&KeptChanges.Any(x=>x.StartsWith("DeployHeatSink.")),"Again: "+string.Join(" ",KeptChanges));Press(SetupHead.UndoButton);Press(SetupHead.UndoButton);assert(KeptChanges.Length==1&&KeptChanges[0].StartsWith("NightVisionToggle")&&KeptChanges[0].EndsWith("Joy_34"),"Back past it, the plan has the signal that was found: "+string.Join(" ",KeptChanges));
        PlacedElsewhere("Joy_60","MFD.START");assert(SetupHead.UndoButton.IsEnabled&&KeptChanges.Single().EndsWith("Joy_60"),"Said in another window, it is the same: "+string.Join(" ",KeptChanges));Press(SetupHead.UndoButton);assert(KeptChanges.Length==0&&!SetupHead.UndoButton.IsEnabled,"Back to the start");Press(SetupHead.RedoButton);Device("X52Device");if(See("AllButton"))Hit("AllButton");assert(KeptChanges.Single().EndsWith("Joy_60")&&Map.Keys["MFD.START"].Does=="Night vision","And forward again on the same control: "+string.Join(" ",KeptChanges));Close();

        // Two versions with the same slots. In one of them the free slot belongs to another action.
        Afresh(KeyboardSet().Replace(Bind("SecondaryFire"),Bind("SecondaryFire",On("Primary",X56,"Joy_1",0))));var scoop=Gets("ToggleCargoScoop",X56,0,"Joy_1",SlotKind.Secondary);var clear=new SlotChange(new("SecondaryFire",SlotKind.Primary),new(X56,0,"Joy_1",[]),none);
        KeptElsewhere(scoop,clear with{For="ToggleCargoScoop",ForSlot=SlotKind.Secondary});Device("X56Device");InHistory(SetupHead,at=>{Answer("Save",check:x=>UiTests.Visuals<TextBox>(x).Single().Text="Made room");Press(Of<Button>(at,"ExtraButton"));});KeptElsewhere(scoop,clear);
        InHistory(SetupHead,at=>{Pick(at,"r001");UiTests.Pump();var words=string.Join(" / ",UiTests.Visuals<TextBlock>(at).Where(x=>x.IsVisible).Select(x=>x.Text));assert(words.Contains("Nothing, while Cargo scoop needs the control in its secondary slot")&&words.Contains("Nothing, in any case")&&Of<Button>(at,"RestoreButton").IsEnabled,"The window says what the difference is: "+words);ShootHistory(at,"history-room");});Close();

        // Another window gives the reported signal to another control while this one still shows the report.
        Afresh(MixedSet,listed:true);var pads=cockpit!.Inputs;pads.Connected["x52pro-throttle"]=1;Device("X52Device");Hit("PressButton");Until(()=>Reads("PressTitle")=="Press the control.",14);pads.Press("Joy_7");assert(Until(()=>Reads("PressTitle")=="That is button D.",14),"It is D so far");
        PlacedElsewhere("Joy_7","S.T1.UP");assert(Reads("PressTitle")=="That is T1."&&Map.Chosen=="S.T1.UP"&&In<RadioButton>("StickPart").IsChecked==true,"The same report is T1 now: "+Reads("PressTitle"));pads.Release("Joy_7");Hit("PressMain");assert(Reads("RestName")=="T1"&&Lines("RestGroups").Contains("Engine boost"),"And what opens is T1 as well: "+Reads("RestName"));Close();
    }
}
