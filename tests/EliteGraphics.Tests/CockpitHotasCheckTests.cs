using EliteGraphics.Core.Cockpit;

static partial class CockpitTests
{
    static PanelUse Panel(bool applied,IReadOnlyDictionary<string,JoystickButton> buttons,params (string Control,Assignment Value)[] all)=>new(new(){Id=Guid.NewGuid().ToString("N"),DeviceTypeId="pz55",Name="A",Assignments=all.ToDictionary(x=>x.Control,x=>x.Value)},applied,buttons);
    static Finding Only(ControlMap map,MapDraft draft,params PanelUse[] panel)=>MapCheck.Check(map,draft,panel).Single();
    static string Fixes(Finding x)=>string.Join(' ',x.Fixes.Select(y=>$"{y.Kind}:{y.Slot.ActionId}.{y.Slot.Slot}"));

    static void HotasFindings(Action<string,Action> test)
    {
        test("HOTAS: one input on two actions clashes only on one device and in modes heard together",()=>
        {
            var map=Map(Pair(gear,On(pro,"Joy_3")),Pair(scoop),Pair(lights),Pair(jump),Pair("SomeFutureThing"),Pair("Pause"));
            string With(InputRef input,string action)=>Say(map,Done(MapEditor.Assign(map,blank,input,action)));
            Is(With(In(pro,"Joy_3"),scoop),$"Clash! {scoop}.Primary* {gear}.Primary");Is(With(In(pro,"Joy_3"),"Pause"),$"Clash! Pause.Primary* {gear}.Primary");
            Is(With(In(x56,"Joy_3"),scoop),"","the same number on another device");Is(With(In(pro,"Joy_3"),lights),"","the vehicle never hears it with the ship");Is(With(In(pro,"Joy_3"),jump),"");
            Is(With(In(pro,"Joy_3"),"SomeFutureThing"),$"Clash? SomeFutureThing.Primary* {gear}.Primary","unsure never blocks");
            var twice=Map(Pair(gear,On(pro,"Joy_3"),On(pro,"Joy_3")));Is(Say(twice,blank),"","two slots of one action");
        });
        test("HOTAS: a number that leaves open which device it is counts as maybe the same",()=>
        {
            string With(string old,int? had,string device,int? index)=>string.Join(' ',Say(Map(Pair(gear,On(old,"Joy_3",had)),Pair(scoop,On(device,"Joy_3",index))),blank).Split(' ').Take(2));
            Is(With(pro,0,pro,1),"");Is(With(pro,0,pro,0),"Clash inherited");Is(With(pro,null,pro,null),"Clash inherited");Is(With(pro,null,pro,0),"Clash inherited?");Is(With(pro,1,pro,null),"Clash inherited?");
            Is(With(pro,null,"06A30762",null),"Clash inherited?","the raw ID beside the name, whatever the list says");Is(With(x52,null,pro,null),"");Is(With("06A30255",null,"06A3075C",null),"","two raw IDs are two devices");
            Is(With("vJoy",null,"vJoy",1),"Clash inherited?");Is(With("vJoy",0,"vJoy",1),"");Is(With("vJoy",1,"1234BEAD",1),"Clash inherited?");
        });
        test("HOTAS: an axis meets its own directions, and the two directions do not meet",()=>
        {
            var map=Map(AxisOf(yaw,On(x56,"Joy_RZAxis")),Pair(gear),Pair(scoop));var one=Done(MapEditor.Assign(map,blank,In(x56,"Pos_Joy_RZAxis"),gear));
            Is(Say(map,one),$"Clash! {gear}.Primary* {yaw}.Axis");Is(Fixes(Only(map,one)),$"LeaveOut:{gear}.Primary ClearOther:{yaw}.Axis");
            var free=Done(MapEditor.Clear(map,one,[AxisSlot(yaw)]));Is(Say(map,Done(MapEditor.Assign(map,free,In(x56,"Neg_Joy_RZAxis"),scoop))),$"LastWay {yaw}*");
        });
        test("HOTAS: held modifiers make another input, and a modifier with a use of its own informs",()=>
        {
            var map=Map(Chorded(gear,On(pro,"Joy_3"),On(pro,"Joy_31")),Pair(scoop),Pair(heat),Pair(lights));
            Is(Say(map,Done(MapEditor.Assign(map,blank,In(pro,"Joy_3"),scoop))),$"Chord {scoop}.Primary* {gear}.Primary","a bare button beside its chord");
            Is(Say(map,Done(MapEditor.Assign(map,blank,In(pro,"Joy_31"),heat))),$"Chord {heat}.Primary* {gear}.Primary","a modifier that is also a main key");Is(Say(map,Done(MapEditor.Assign(map,blank,In(pro,"Joy_31"),lights))),"");
            var shift=Map(Chorded(gear,On(pro,"Joy_3"),On(pro,"Joy_31")),Chorded(scoop,On(pro,"Joy_3"),On(pro,"Joy_7")));Is(Say(shift,blank),"");
            Is(Say(shift,Done(MapEditor.Move(shift,blank,In(pro,"Joy_7"),In(pro,"Joy_31")))),$"Clash! {scoop}.Primary* {gear}.Primary","the modifier moved onto the other one");
            Is(Say(Map(Chorded(gear,On(pro,"Joy_3"),On(pro,"Joy_31")),Pair(heat,On(pro,"Joy_31"))),blank),"","nothing of it is the draft's");
        });
        test("HOTAS: a long and a short press on one input are unsure, two long ones clash",()=>
        {
            string Long(string id)=>$"<{id}><Primary {On(pro,"Joy_3")}><Hold Value=\"1\"/></Primary>{Slot("Secondary",none)}</{id}>";
            Is(Say(Map(Long(gear),Pair(scoop,On(pro,"Joy_3"))),blank),$"Clash inherited? {gear}.Primary {scoop}.Primary");Is(Say(Map(Long(gear),Long(scoop)),blank),$"Clash inherited {gear}.Primary {scoop}.Primary");
        });
        test("HOTAS: a shared input the preset already had never blocks, also when the pair moves",()=>
        {
            var map=Map(Pair(gear,On(pro,"Joy_3")),Pair(scoop,On(pro,"Joy_3")),Pair(heat,On(x56,"Joy_5")));Is(Say(map,blank),$"Clash inherited {gear}.Primary {scoop}.Primary");
            var pair=Done(MapEditor.Move(map,blank,In(pro,"Joy_3"),In(x56,"Joy_9")));Is(Say(map,pair),$"Clash inherited {gear}.Primary* {scoop}.Primary*");
            Is(Say(map,Done(MapEditor.Move(map,blank,In(pro,"Joy_3"),In(x56,"Joy_5")))),$"Clash! {gear}.Primary* {heat}.Primary; Clash! {scoop}.Primary* {heat}.Primary; Clash inherited {gear}.Primary* {scoop}.Primary*","a third action is new");
        });
        test("HOTAS: an input shared before excuses only itself, and a second one that does both actions blocks",()=>
        {
            var map=Map(Pair(gear,On(pro,"Joy_1"),On(pro,"Joy_2")),Pair(scoop,On(pro,"Joy_1")));Is(Say(map,blank),$"Clash inherited {gear}.Primary {scoop}.Primary");var second=Done(MapEditor.Assign(map,blank,In(pro,"Joy_2"),scoop));
            Is(Say(map,second),$"Clash! {scoop}.Secondary* {gear}.Secondary; Clash inherited {gear}.Primary {scoop}.Primary");
            // Moved together, swapped with another input, or each to its other slot: still the one it was.
            MapDraft Move(MapDraft from,string a,string b,bool swap=false)=>Done(MapEditor.Move(map,from,In(pro,a),In(pro,b),null,swap));Is(Say(map,Move(blank,"Joy_1","Joy_9")),$"Clash inherited {gear}.Primary* {scoop}.Primary*");Is(Say(map,Move(blank,"Joy_1","Joy_2",true)),$"Clash inherited {gear}.Primary* {scoop}.Primary*");
            Is(Say(map,Move(second,"Joy_1","Joy_9")),$"Clash! {scoop}.Secondary* {gear}.Secondary; Clash inherited {gear}.Primary* {scoop}.Primary*","the pair moved on, and the second is no less new");
            var apart=Done(MapEditor.Assign(map,Done(MapEditor.Clear(map,blank,[First(scoop)])),In(pro,"Joy_1"),scoop,SlotKind.Secondary));Is(Say(map,apart),$"Clash inherited {scoop}.Secondary* {gear}.Primary");
            // The old input does both again after the pair moved away: one of the two is new.
            var wide=Map(Pair(gear,On(pro,"Joy_1")),Pair(scoop,On(pro,"Joy_1")));var both=new[]{gear,scoop}.Aggregate(Done(MapEditor.Move(wide,blank,In(pro,"Joy_1"),In(pro,"Joy_9"))),(x,y)=>Done(MapEditor.Assign(wide,x,In(pro,"Joy_1"),y,SlotKind.Secondary)));Is(Say(wide,both),$"Clash! {gear}.Primary* {scoop}.Primary*; Clash inherited {gear}.Secondary* {scoop}.Secondary*");
            // Maybe shared before is no excuse for surely shared now.
            var maybe=Map(Pair(gear,On(pro,"Joy_1",0)),Pair(scoop,On(pro,"Joy_1")));Is(Say(maybe,Done(MapEditor.Move(maybe,Done(MapEditor.Move(maybe,blank,In(pro,"Joy_1",0),In(x56,"Joy_9"))),In(pro,"Joy_1"),In(x56,"Joy_9")))),$"Clash! {gear}.Primary* {scoop}.Primary*");
        });
        test("HOTAS: a panel profile with its numbers compares by what it holds",()=>
        {
            var id=Guid.NewGuid().ToString("N");PanelUse One(int button,string key="Key_F5")=>new(new(){Id=id,DeviceTypeId="pz55",Name="A",Assignments=new Dictionary<string,Assignment>{["COWL"]=Key(scoop,key),["BAT"]=Joy(heat)}},true,new Dictionary<string,JoystickButton>{[vision]=new(1,2),[heat]=new(1,button)});
            var other=new PanelUse(One(3).Profile with{Assignments=new Dictionary<string,Assignment>{["BAT"]=Joy(heat),["COWL"]=Key(scoop,"Key_F5")}},true,new Dictionary<string,JoystickButton>{[heat]=new(1,3),[vision]=new(1,2)});Is(One(3),other);Is(One(3).GetHashCode(),other.GetHashCode());True(One(3)!=One(4)&&One(3)!=One(3,"Key_F6")&&One(3)!=other with{Applied=false});True(new[]{One(3)}.SequenceEqual([other]));
        });
        test("HOTAS: fixes hold in the whole result and touch only what they name",()=>
        {
            var map=Map(Pair(gear,On(pro,"Joy_7")),Pair(scoop,On(pro,"Joy_8")),Pair(heat));var draft=Done(MapEditor.Assign(map,blank,In(pro,"Joy_8"),gear,SlotKind.Primary));var clash=Only(map,draft);
            Is(Fixes(clash),$"LeaveOut:{gear}.Primary ClearOther:{scoop}.Primary Swap:{scoop}.Primary");
            string After(FixKind kind){var edit=MapCheck.Apply(map,draft,clash,clash.Fixes.Single(x=>x.Kind==kind));Is(edit.Steps.Count,1);return $"{Held(map,edit.Draft,First(gear))}, {Held(map,edit.Draft,First(scoop))}: {Say(map,edit.Draft)}";}
            Is(After(FixKind.LeaveOut),$"{pro} Joy_7, {pro} Joy_8: ");Is(After(FixKind.ClearOther),$"{pro} Joy_8, -: LastWay {scoop}*");Is(After(FixKind.Swap),$"{pro} Joy_8, {pro} Joy_7: ");
            // The place the gear would go back to, and the one a swap would hand over, is taken by now.
            var taken=Done(MapEditor.Assign(map,draft,In(pro,"Joy_7"),heat));Is(Say(map,taken),$"Clash! {gear}.Primary* {scoop}.Primary");Is(Fixes(Only(map,taken)),$"ClearOther:{scoop}.Primary");
            Is(MapCheck.Apply(map,blank,clash,new(FixKind.Swap,First(scoop))).Problem,EditProblem.NothingToMove,"the finding is about another draft");
        });
        test("HOTAS: a clash with another preset's action is named, and no fix touches it",()=>
        {
            var map=Ready(Map(Listed(new Elite()).Start("G\nS\nS\nS").Own("G.4.2.binds",Preset("G",Pair("GalnetAudio_Play_Pause",On(pro,"Joy_7")))).Own("S.4.2.binds",Preset("S",Pair(gear)))));
            var draft=Done(MapEditor.Assign(map,blank,In(pro,"Joy_7"),gear));Is(Say(map,draft),$"OtherPreset! {gear}.Primary* GalnetAudio_Play_Pause.Primary");Is(Fixes(Only(map,draft)),$"LeaveOut:{gear}.Primary");
        });
        test("HOTAS: a new device needs a name Elite knows, and one way to write it",()=>
        {
            var map=Map(Pair(gear,On(pro,"Joy_7",0)),Pair(scoop),Pair(heat));Is(Say(map,Done(MapEditor.Assign(map,blank,In(x56,"Joy_1"),scoop))),"");Is(Say(map,Done(MapEditor.Assign(map,blank,In(pro,"Joy_1",0),scoop))),"");
            Is(Say(map,Done(MapEditor.Assign(map,blank,In("07382221","Joy_1"),scoop))),$"DeviceNotListed {scoop}.Primary*");Is(Say(map,Done(MapEditor.Assign(map,blank,In(pro,"Joy_1"),scoop))),$"DeviceUnclear! {scoop}.Primary*","the index is missing");
            var bare=Ready(Map(new Elite().Start("P").Own("P.4.2.binds",Preset("P",Pair(gear,On(pro,"Joy_7"))+Pair(scoop)))));Is(Say(bare,Done(MapEditor.Assign(bare,blank,In(x56,"Joy_1"),scoop))),$"DeviceNotListed {scoop}.Primary*","no list to look in");Is(Say(bare,Done(MapEditor.Assign(bare,blank,In(pro,"Joy_1"),scoop))),"","the preset has the name");
            var old=Map(Pair(gear,On("07382221","Joy_1")),Pair(scoop,On("07382221","Joy_2")));var half=Done(MapEditor.Move(old,blank,In("07382221","Joy_1"),In(x56,"Joy_1")));Is(Say(old,half),$"DeviceElsewhere {gear}.Primary*");
            Is(Say(old,Done(MapEditor.Move(old,half,In("07382221","Joy_2"),In(x56,"Joy_2")))),$"DeviceElsewhere {gear}.Primary*","also when all of it has the other name");
            var split=Ready(Map(Listed(new Elite()).Start("S\nS\nS\nF").Own("F.4.2.binds",Preset("F","")).Own("S.4.2.binds",Preset("S",Pair(gear)+Pair(jump,On(x56,"Joy_1",0))))));
            Is(Say(split,Done(MapEditor.Assign(split,blank,In(x56,"Joy_1"),gear))),$"DeviceUnclear! {gear}.Primary*","a part of the file Elite does not use still counts");
        });
        test("HOTAS: a change the preset has is done, and one it contradicts is stale until looked at again",()=>
        {
            var elite=Listed(new Elite()).Start("Pilot");ControlMap At(string key){elite.Own("Pilot.4.2.binds",Preset("Pilot",Pair(gear,key)+Pair(scoop)));return Ready(Map(elite));}
            var before=At(On(pro,"Joy_7"));var draft=Done(MapEditor.Assign(before,Done(MapEditor.Assign(before,blank,In(pro,"Joy_8"),gear,SlotKind.Primary)),In(pro,"Joy_9"),scoop));
            var done=At(On(pro,"Joy_8"));Is(Say(done,draft),"");Is(MapEditor.Open(done,draft).Changes.Single().Id,First(scoop));Is(MapEditor.Open(before,draft),draft);
            var other=At(Keyboard("Key_L"));Is(Say(other,draft),$"Stale! {gear}.Primary*");Is(Only(other,draft).One.Binding!.Key,"Key_L","what the preset has now");Is(Held(other,draft,First(gear)),"Keyboard Key_L","it is not applied");Is(Held(other,draft,First(scoop)),pro+" Joy_9");
            Is(Fixes(Only(other,draft)),$"LeaveOut:{gear}.Primary");Is(Done(MapCheck.Apply(other,draft,Only(other,draft),Only(other,draft).Fixes[0])).Changes.Single().Id,First(scoop));
            Is(Done(MapEditor.Clear(other,draft,[First(scoop)])).Changes.Single().Id,First(gear),"editing elsewhere keeps it");
            var again=Done(MapEditor.Assign(other,draft,In(pro,"Joy_8"),gear,SlotKind.Primary));Is(Say(other,again),"");Is(again.Changes.Single(x=>x.Id==First(gear)).Before.Key,"Key_L");
            elite.Own("Pilot.4.2.binds",Preset("Pilot",Pair(scoop)));Is(Say(Ready(Map(elite)),draft),$"Stale! {gear}.Primary*","the action is gone");Is(MapCheck.Check(new(),draft,[]).Count,0);
        });
        test("HOTAS: a panel route that would be lost blocks for the profile in use and informs for others",()=>
        {
            var map=Map(Pair(gear,On(pro,"Joy_7"),Keyboard("Key_L")),Pair(vision,none,Joystick(5,"vJoy",1)),Pair(scoop,Keyboard("Key_Home"),Keyboard("Key_Insert")));var buttons=new Dictionary<string,JoystickButton>{[vision]=new(1,5)};
            (string,Assignment)[] routes=[("GEAR",Key(gear,"Key_L")),("NAV",Joy(vision)),("COWL",Key(scoop,"Key_Home"))];var used=Panel(true,buttons,routes);var other=Panel(false,buttons,routes);
            var free=Done(MapEditor.Assign(map,blank,In(x56,"Joy_1"),vision));Is(Say(map,free,used),"","the free primary takes nothing away");
            var draft=Done(MapEditor.Assign(map,blank,In(x56,"Joy_1"),gear,SlotKind.Secondary));Is(Say(map,draft),"");Is(Say(map,draft,used),$"PanelLoses! {gear}.Secondary@GEAR*");Is(Say(map,draft,other),$"PanelLoses {gear}.Secondary@GEAR*");Is(Fixes(Only(map,draft,used)),$"LeaveOut:{gear}.Secondary","the primary is taken");
            var second=Done(MapEditor.Assign(map,blank,In(x56,"Joy_1"),vision,SlotKind.Secondary));var lost=Only(map,second,used);Is(Fixes(lost),$"LeaveOut:{vision}.Secondary UseOtherSlot:{vision}.Primary");
            var beside=Done(MapCheck.Apply(map,second,lost,lost.Fixes[1]));Is($"{Held(map,beside,First(vision))}, {Held(map,beside,Second(vision))}",$"{x56} Joy_1, vJoy#1 Joy_5");Is(Say(map,beside,used),"");
            Is(Say(map,Done(MapEditor.Assign(map,blank,new(new("Keyboard",null),"Key_L"),vision)),used),$"Clash! {vision}.Primary* {gear}.Secondary; PanelClash! {gear}.Secondary@GEAR {vision}.Primary*");
            Is(Say(map,draft,Panel(true,buttons,("GEAR",Key(gear,"Key_K")))),"","it did not work before either");
        });
        test("HOTAS: the panel's general keys count, and another preset's draft leaves its ship routes alone",()=>
        {
            var elite=new Elite().Start("G\nS\nS\nF").Own("G.4.2.binds",Preset("G",Pair(up))).Own("F.4.2.binds",Preset("F",Pair(gear,Keyboard("Key_L"))+Pair(jump))).Own("S.4.2.binds",Preset("S",Pair(gear,Keyboard("Key_L"))));
            var used=Panel(true,new Dictionary<string,JoystickButton>(),("GEAR",Key(gear,"Key_L")));var key=new InputRef(new("Keyboard",null),"Key_L");
            var general=Ready(Map(elite,"G"));Is(Say(general,Done(MapEditor.Assign(general,blank,key,up)),used),$"PanelClash! {gear}.Primary@GEAR {up}.Primary*");var foot=Ready(Map(elite,"F"));Is(Say(foot,Done(MapEditor.Assign(foot,blank,key,jump)),used),"");
        });
        // X52 throttle kept, its stick gone but still in the preset, an X56 stick added. The same numbers on all of them.
        string[] mixed=[Pair(fire,On(pro,"Joy_1",0)),Pair("SelectTarget",On(pro,"Joy_3",0)),Pair(heat,On(pro,"Joy_7",0)),Chorded(scoop,On(pro,"Joy_3",0),On(pro,"Joy_31",0)),AxisOf(roll,On(pro,"Joy_XAxis",0)),AxisOf("ThrottleAxis",On(pro,"Joy_ZAxis",0)),Pair("DeployHardpointToggle",On(x56,"Joy_3")),Pair(gear,On(x56,"Joy_7")),Pair("UseBoostJuice",On(x56,"Joy_1")),Pair("ToggleButtonUpInput")];
        test("HOTAS: old stick, kept throttle and new stick stay apart, in whatever order they are listed",()=>
        {
            string Story(ControlMap map)
            {
                string Uses(string device,int? index,Func<DeviceInput,bool> which)=>string.Join(' ',InputDevices.All.Single(x=>x.EliteNames.Contains(device)).Inputs.Where(which).SelectMany(x=>MapEditor.Uses(map,blank,In(device,x.Token,index)).Select(y=>x.Id+">"+y.Id.ActionId+(y.AsModifier?"+":""))).Order(StringComparer.Ordinal));
                var moved=MapEditor.Offers(map,blank,InputDevices.X52ProThrottle,new(pro,0),InputDevices.X56Stick,new(x56,null));
                return string.Join('\n',Say(map,blank),Uses(pro,0,x=>x.Part==DevicePart.Main),Uses(pro,0,x=>x.Part==DevicePart.Stick),Uses(x56,null,x=>x.Drawn),string.Join(' ',moved.Select(x=>x.FromInput+">"+x.ToInput)),string.Join(' ',map.Devices.Select(x=>x.Key)));
            }
            var told=Story(Map(mixed));Is(told.Split('\n')[0],"","equal numbers on two devices are no clash");
            Is(told.Split('\n')[1],$"D>{heat} I>{scoop}+ THROTTLE>ThrottleAxis");Is(told.Split('\n')[2],$"S.A>SelectTarget S.A>{scoop} S.STICK.X>{roll} S.TRIGGER>{fire}");Is(told.Split('\n')[3],$"B>DeployHardpointToggle H1.UP>{gear} TRIGGER>UseBoostJuice");
            Is(told.Split('\n')[4],"S.TRIGGER>TRIGGER S.A>A S.STICK.X>STICK.X");Is(Story(Map([..mixed.Reverse()])),told);
            True(InputDevices.Match(Map(mixed),["x52-throttle","x52pro-throttle"],null) is{Match:DeviceMatch.One,Key:{Device:pro,Index:0}});Is(InputDevices.Match(Map(mixed),["x56-stick"],null).Key,new DeviceKey(x56,null));
        });
        test("HOTAS: the old stick's work can go to the new one, one control at a time",()=>
        {
            var map=Map(mixed);var offers=MapEditor.Offers(map,blank,InputDevices.X52ProThrottle,new(pro,0),InputDevices.X56Stick,new(x56,null));
            var draft=Done(MapEditor.Move(map,blank,offers[0].From,offers[0].To));Is(Say(map,draft),$"Clash! {fire}.Primary* UseBoostJuice.Primary","the new trigger has a job already");
            draft=Done(MapEditor.Move(map,blank,offers[0].From,offers[0].To,null,true));Is(Say(map,draft),"");Is(Held(map,draft,First("UseBoostJuice")),pro+"#0 Joy_1");
            draft=Done(MapEditor.Move(map,blank,offers[1].From,offers[1].To));Is(Held(map,draft,First(scoop)),x56+" Joy_2");Is(MapEditor.After(map,draft).Action(scoop)!.Primary!.Modifiers.Single(),new BindingKey(pro,0,"Joy_31"),"the throttle's modifier stays");Is(MapEditor.Offers(map,draft,InputDevices.X52ProThrottle,new(pro,0),InputDevices.X56Stick,new(x56,null)).Count,2);
            Is(MapEditor.Offers(map,blank,InputDevices.X52ProThrottle,new("SomePad",null),InputDevices.X56Stick,new(x56,null)).Count,0);var standard=Map(Pair(gear,On(x52,"Joy_33")),Pair(scoop,On(x52,"Joy_30")));Is(string.Join(' ',MapEditor.Offers(standard,blank,InputDevices.X52Throttle,new(x52,null),InputDevices.X52ProThrottle,new(pro,null)).Select(x=>x.From.Token+">"+x.To.Token)),"Joy_30>Joy_31","the clutch has another number, and the wheel's number is unsure");
        });
    }

    static void HotasStore(Action<string,Action> test)
    {
        MapDraft Some(string preset,string key="Joy_1")=>new(){Preset=preset,Changes=[new(First(gear),new("{NoDevice}",null,"",[]),new(pro,0,key,[new(pro,0,"Joy_31")],true)),new(AxisSlot(yaw),new(pro,null,"Joy_RZAxis",[]),new(x56,null,"Joy_RZAxis",[]))]};
        test("HOTAS: drafts, placed inputs, the picked device and the X52 model survive a restart",()=>
        {
            var root=Folder();var store=new CockpitStore(root);Is(store.Hotas,new());Is(Files(root).Length,0,"reading writes nothing");
            var kept=store.SaveHotas(store.Hotas.With(Some("Pilot")).With(Some("Éclair")).With(new PlacedInput("x52pro-throttle","Joy_33","MFD.RESET")) with{Picked=new Dictionary<string,DeviceKey>{["x52pro-throttle"]=new(pro,1)},X52Model="x52pro-throttle"});
            Is(kept.Revision,1);var again=new CockpitStore(root);Is(again.Hotas,kept);Is(again.Hotas.Draft("PILOT").Changes,Some("Pilot").Changes);Is(again.Hotas.Draft("None"),new MapDraft{Preset="None"});Is(store.SaveHotas(kept).Revision,1,"no change");Is(again.Unreadable.Count,0);
            var cleared=store.SaveHotas(kept.With(new MapDraft{Preset="pilot"}));Is(cleared.Draft("Pilot").Changes.Count,0);Is(cleared.Setups.Count,2);Is(cleared.Setup("Pilot").Id,kept.Setup("Pilot").Id,"the same setup, as the preset is");
            var moved=new HotasMemory().With(new PlacedInput("x52pro-throttle","Joy_33","MFD.RESET")).With(new PlacedInput("x52pro-throttle","Joy_33","MFD.START"));Is(moved.Placed.Single().InputId,"MFD.START","a token sits on one control");
            var (a,b)=(Some("P"),Some("P") with{Changes=[..Some("P").Changes.Reverse()]});Is(a,b);Throws<ArgumentException>(()=>_=new MapDraft{Changes=[..a.Changes,a.Changes[0] with{After=a.Changes[1].After}]});
        });
        test("HOTAS: a second copy of the app cannot overwrite the first one's change",()=>
        {
            var root=Folder();var one=new CockpitStore(root);var two=new CockpitStore(root);var (mine,theirs)=(one.Hotas,two.Hotas);one.SaveHotas(mine.With(Some("A")));var before=File.ReadAllText(Files(root).Single());
            Throws<StaleProfileException>(()=>two.SaveHotas(theirs.With(Some("B"))));Is(File.ReadAllText(Files(root).Single()),before);Is(two.SaveHotas(two.Hotas.With(Some("B"))).Setups.Count,2);
        });
        test("HOTAS: damaged and newer files are listed, kept and never overwritten",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var kept=store.SaveHotas(store.Hotas.With(Some("Pilot")).With(new PlacedInput("x52pro-throttle","Joy_33","MFD.RESET")));var file=Files(root).Single();Is(Path.GetFileName(file),"hotas.json");var whole=File.ReadAllText(file);
            var texts=new[]{"","{","null",whole.Replace("\"Schema\": 1","\"Schema\": 2"),whole.Replace("\"X52Model\"","\"Future\": 1, \"X52Model\""),whole.Replace("\"X52Model\": null","\"X52Model\": \"x99\""),whole.Replace("\"Revision\": 1","\"Revision\": 0"),whole.Replace("\"Primary\"","\"Third\""),whole.Replace("\"Primary\"","9"),whole.Replace("MFD.RESET","NOPE"),whole.Replace("Joy_33","Joy_ZAxis"),
                whole.Replace("\"LandingGearToggle\"","\"bad id/..\""),whole.Replace("\"LandingGearToggle\"","null"),whole.Replace("\"Key\": \"Joy_1\"","\"Key\": null"),whole.Replace("\"Preset\": \"Pilot\"","\"Preset\": null"),whole.Replace("\"Setups\": [","\"Setups\": [null,"),whole.Replace("\"Versions\": 0","\"Versions\": -1"),whole.Replace("\"Active\": {}","\"Active\": {\"Pilot\": \"nope\"}"),whole.Replace(kept.Setups[0].Id,"x"),whole.Replace("\"Placed\": [","\"Placed\": [null,"),whole.Replace("\"Changes\": [","\"Changes\": [null,"),whole.Replace("\"Modifiers\": [","\"Modifiers\": [null,"),whole.Replace("\"Picked\": {}","\"Picked\": {\"x56-stick\": null}"),whole.Replace("\"Picked\": {}","\"Picked\": {\"nope\": {\"Device\": \"a\", \"Index\": null}}")};
            foreach(var text in texts.Concat(Enumerable.Range(0,whole.Length/7).Select(x=>whole[..(x*7)])))
            {
                True(text!=whole,"fixture changed nothing");File.WriteAllText(file,text);Is(string.Join(' ',store.Unreadable),"hotas.json",text);Is(store.Hotas,new());
                Throws<InvalidDataException>(()=>store.SaveHotas(new HotasMemory().With(Some("X"))));Throws<InvalidDataException>(()=>store.SaveHotas(kept));Is(File.ReadAllText(file),text);
            }
            File.WriteAllText(file,whole);Is(store.Hotas,kept);store.Create("pz55","Still works");
        });
        test("HOTAS: a choice that makes no sense is refused before anything is written",()=>
        {
            var root=Folder();var store=new CockpitStore(root);
            foreach(var bad in new HotasMemory[]{new(){X52Model="x56-stick"},new(){Placed=[new("x52pro-throttle","Joy_1","NOPE")]},new(){Placed=[new("x52pro-throttle","Joy_1","D"),new("x52pro-throttle","Joy_1","E")]},new HotasMemory().With(Some("")),new(){Setups=[new("x","A","",Some("A"))]},new(){Setups=[new(Guid.Empty.ToString("N"),"A","",Some("B"))]},new(){Setups=[new(Guid.Empty.ToString("N"),"A","",Some("A")),new(Guid.Empty.ToString("N"),"A","B",Some("A"))]},new(){Active=new Dictionary<string,string>{["A"]="x"}},new(){Picked=new Dictionary<string,DeviceKey>{["x56-stick"]=new("",null)}}})Throws<ArgumentException>(()=>store.SaveHotas(bad));
            Is(Files(root).Length,0);Throws<StaleProfileException>(()=>store.SaveHotas(new(){Revision=3}));
        });
    }
}
