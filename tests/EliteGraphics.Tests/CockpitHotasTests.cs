using EliteGraphics.Core.Cockpit;

/// <summary>Controllers that talk to Elite directly. Every preset and device list here is made up.</summary>
static partial class CockpitTests
{
    const string x52="SaitekX52",pro="SaitekX52Pro",x56="SaitekX56Joystick";
    static ControlMap Map(Elite elite,string? preset=null)=>new BindingsReader(elite.Bindings,elite.Game).ReadMap(preset);
    /// <summary>One preset for all four lines, and a device list with the devices this app draws.</summary>
    static ControlMap Map(params string[] body)=>Ready(Map(Listed(new Elite()).Start("Pilot").Own("Pilot.4.2.binds",Preset("Pilot",string.Concat(body)))));
    static ControlMap Ready(ControlMap map){Is(map.State,ReadState.Ready,map.Detail);return map;}
    static Elite Listed(Elite elite,string body="<SaitekX56Joystick><PID>2221</PID><VID>0738</VID></SaitekX56Joystick><SaitekX52Pro><PID>0762</PID><VID>06a3</VID></SaitekX52Pro><SaitekX52><PID>075C</PID><VID>06A3</VID><Alternative><PID>0255</PID><VID>06A3</VID></Alternative></SaitekX52>")=>elite.Stock("DeviceMappings.xml","<Root>"+body+"</Root>");

    static string On(string device,string key,int? index=null)=>$"""Device="{device}" {(index==null?"":$"DeviceIndex=\"{index}\"")} Key="{key}" """;
    static string AxisOf(string id,string binding=none,string inverted="0",string deadzone="0.00000000")=>$"<{id}><Binding {binding}/><Inverted Value=\"{inverted}\"/><Deadzone Value=\"{deadzone}\"/></{id}>";
    static string Chorded(string id,string main,string modifier)=>$"<{id}>{Slot("Primary",main,modifier)}{Slot("Secondary",none)}</{id}>";
    static InputRef In(string device,string token,int? index=null)=>new(new(device,index),token);
    static SlotId First(string action)=>new(action,SlotKind.Primary);
    static SlotId Second(string action)=>new(action,SlotKind.Secondary);
    static SlotId AxisSlot(string action)=>new(action,SlotKind.Axis);
    static readonly MapDraft blank=new();
    static MapDraft Done(Edit edit){Is(edit.Problem,EditProblem.None);return edit.Draft;}
    static string Held(ControlMap map,MapDraft draft,SlotId id)=>MapEditor.After(map,draft).Action(id.ActionId)!.Slot(id.Slot) is{IsEmpty:false} x?$"{x.Device}{(x.DeviceIndex==null?"":"#"+x.DeviceIndex)} {x.Key}":"-";
    static string Part(FindingSide? x)=>x==null?"":x.ActionId+(x.Slot==null?"":"."+x.Slot)+(x.PanelControl==null?"":"@"+x.PanelControl)+(x.Changed?"*":"");
    static string Say(Finding x)=>$"{x.Kind}{(x.Blocks?"!":"")}{(x.Inherited?" inherited":"")}{(x.Together==Together.Unsure?"?":"")} {Part(x.One)}{(x.Two==null?"":" "+Part(x.Two))}";
    static string Say(ControlMap map,MapDraft draft,params PanelUse[] panel)=>string.Join("; ",MapCheck.Check(map,draft,panel).Select(Say));

    static void Hotas(Action<string,Action> test){HotasDevices(test);HotasMap(test);HotasModes(test);HotasEdits(test);HotasFindings(test);HotasStore(test);HotasRandom(test);HotasCopies(test);HotasExact(test);HotasPlans(test);HotasParts(test);HotasKeep(test);HotasMeant(test);HotasDoubts(test);HotasProofs(test);HotasWishes(test);HotasFinder(test);}

    static void HotasDevices(Action<string,Action> test)
    {
        // ID=button, or ID=word. Written down from the sources apart from the code. ? marks what only one source gives.
        static void Table(InputDevice device,string names,string main,string stick,string undrawn="")
        {
            Is(string.Join(' ',device.EliteNames),names);
            static string Word(string x)=>int.TryParse(x.TrimEnd('?'),out var number)?"Joy_"+number+(x.EndsWith('?')?"?":""):"Joy_"+x;
            string Want(string text)=>string.Join('\n',text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Split('=')).Select(x=>x[0]+"="+Word(x[1])).Order(StringComparer.Ordinal));
            string Have(DevicePart part,bool drawn)=>string.Join('\n',device.Inputs.Where(x=>x.Part==part&&x.Drawn==drawn).Select(x=>x.Id+"="+x.Token+(x.Certainty==Certainty.Unsure?"?":"")).Order(StringComparer.Ordinal));
            Is(Have(DevicePart.Main,true),Want(main),device.Id);Is(Have(DevicePart.Stick,true),Want(stick),device.Id+" stick");Is(Have(DevicePart.Main,false),Want(undrawn),device.Id+" not drawn");Is(Have(DevicePart.Stick,false),"");
            Is(device.Inputs.Select(x=>x.Id).Distinct().Count(),device.Inputs.Count);Is(device.Inputs.Select(x=>x.Token).Distinct().Count(),device.Inputs.Count,"one control for each token");
            True(device.Inputs.All(x=>x.Certainty!=Certainty.Confirmed&&x.Label.Length>0&&x.Group.Length>0&&x.Place.Length>0));
            True(device.Inputs.All(x=>x.Part==DevicePart.Stick==x.Id.StartsWith("S.")));
            foreach(var x in device.Inputs){Is(device.Input(x.Id),x);Is(device.ByToken(x.Token),x);Is(x.Kind==InputKind.Axis,x.Token.EndsWith("Axis"),x.Id);Is(x.Kind==InputKind.Hat,x.Id.Contains("H1.")||x.Id.Contains("H2.")||x.Id.Contains("POV")||x.Id.Contains("HAT."),x.Id);}
        }
        test("HOTAS: the X56 stick has the numbers its sources agree on, and the rest is marked",()=>Table(InputDevices.X56Stick,"SaitekX56Joystick 07382221",
            "TRIGGER=1 A=2 B=3 C=4 D=5 LEVER=6 H1.UP=7 H1.RIGHT=8 H1.DOWN=9 H1.LEFT=10 H2.UP=11 H2.RIGHT=12 H2.DOWN=13 H2.LEFT=14 POV.UP=POV1Up POV.RIGHT=POV1Right POV.DOWN=POV1Down POV.LEFT=POV1Left STICK.X=XAxis STICK.Y=YAxis TWIST=RZAxis C.X=RXAxis C.Y=RYAxis","",
            "MODE.M1=15? MODE.M2=16? MODE.S1=17? POVBUTTON.UP=18? POVBUTTON.RIGHT=19? POVBUTTON.DOWN=20? POVBUTTON.LEFT=21?"));
        const string stick="S.TRIGGER=1 S.FIRE=2 S.A=3 S.B=4 S.C_BUTTON=5 S.LEVER=6 S.T1.UP=9 S.T1.DOWN=10 S.T2.UP=11 S.T2.DOWN=12 S.T3.UP=13 S.T3.DOWN=14 S.TRIGGER2=15 S.POV.UP=POV1Up S.POV.RIGHT=POV1Right S.POV.DOWN=POV1Down S.POV.LEFT=POV1Left S.STICK.X=XAxis S.STICK.Y=YAxis S.TWIST=RZAxis ";
        const string axes="THROTTLE=ZAxis ROTARY.E=RYAxis ROTARY.I=RXAxis SLIDER=UAxis ";
        test("HOTAS: the X52 Pro throttle has its own numbers, and its stick is a part of its own",()=>Table(InputDevices.X52ProThrottle,"SaitekX52Pro 06A30762",
            axes+"D=7 E=8 MOUSE=16 WHEEL.DOWN=17 WHEEL.UP=18 WHEEL.PRESS=19 HAT.UP=24 HAT.RIGHT=25 HAT.DOWN=26 HAT.LEFT=27 I=31 MFD.FUNCTION=32 MFD.START=33? MFD.RESET=34? MFD.PGUP=35? MFD.PGDN=36? MFD.UP=37? MFD.DOWN=38? MFD.SELECT=39?",
            stick+"S.HAT.UP=20 S.HAT.RIGHT=21 S.HAT.DOWN=22 S.HAT.LEFT=23 S.MODE.1=28 S.MODE.2=29 S.MODE.3=30"));
        test("HOTAS: the standard X52 throttle differs from the Pro",()=>Table(InputDevices.X52Throttle,"SaitekX52 06A30255 06A3075C",
            axes+"D=7 E=8 HAT.UP=20 HAT.RIGHT=21 HAT.DOWN=22 HAT.LEFT=23 MFD.FUNCTION=27? MFD.START=28? MFD.RESET=29? I=30 MOUSE=31 WHEEL.PRESS=32 WHEEL.DOWN=33? WHEEL.UP=34?",
            stick+"S.HAT.UP=16? S.HAT.RIGHT=17? S.HAT.DOWN=18? S.HAT.LEFT=19? S.MODE.1=24? S.MODE.2=25? S.MODE.3=26?"));
        test("HOTAS: the stick of both X52 models has the words on the unit, and the throttle keeps its own",()=>
        {
            // Written down from the manuals: part, label and place by ID. T1, T3 and T5 are the upper ends of the rockers, in the order of joystick buttons 9 to 14.
            const string words="""
                S.TRIGGER|Trigger|Front of the grip, inside the guard
                S.FIRE|Fire|Head, under the safety cover
                S.A|A|Head, top right
                S.B|B|Head, right, under A
                S.C_BUTTON|C|Head, left, under the hat
                S.LEVER|Pinky switch|In front of the grip, near the bottom
                S.T1.UP|T1|Base, near side
                S.T1.DOWN|T2|Base, near side
                S.T2.UP|T3|Base, near side
                S.T2.DOWN|T4|Base, near side
                S.T3.UP|T5|Base, near side
                S.T3.DOWN|T6|Base, near side
                S.TRIGGER2|Trigger, second stage|Front of the grip, inside the guard
                S.HAT.UP|Hat up|Head, top left
                S.HAT.RIGHT|Hat right|Head, top left
                S.HAT.DOWN|Hat down|Head, top left
                S.HAT.LEFT|Hat left|Head, top left
                S.POV.UP|POV up|Head, middle
                S.POV.RIGHT|POV right|Head, middle
                S.POV.DOWN|POV down|Head, middle
                S.POV.LEFT|POV left|Head, middle
                S.STICK.X|Roll|The whole stick
                S.STICK.Y|Pitch|The whole stick
                S.TWIST|Twist|The whole stick
                S.MODE.1|Mode 1|Ring at the right end of the head
                S.MODE.2|Mode 2|Ring at the right end of the head
                S.MODE.3|Mode 3|Ring at the right end of the head
                """;
            foreach(var device in new[]{InputDevices.X52Throttle,InputDevices.X52ProThrottle})
            {
                Is(string.Join('\n',device.Inputs.Where(x=>x.Part==DevicePart.Stick).Select(x=>$"{x.Id}|{x.Label}|{x.Place}")),words.ReplaceLineEndings("\n").Trim(),device.Id);True(device.Inputs.Where(x=>x.Part==DevicePart.Stick).All(x=>x.Group=="Stick"));
                for(var i=1;i<=6;i++)Is(device.ByToken("Joy_"+(8+i))!.Label,"T"+i);Is(device.Input("LEVER"),null);Is(device.Input("D")!.Place,"Thumb side, under the upper rotary");True(device.Inputs.Where(x=>x.Part==DevicePart.Main).All(x=>!x.Place.Contains("grip")&&!x.Place.Contains("Head")));
                // A token that lost its control to another one is on no part and not drawn.
                var moved=InputDevices.With(device,[new(device.Id,"Joy_9","S.FIRE")]);True(moved.Input("S.FIRE") is{Token:"Joy_9",Drawn:true,Part:DevicePart.Stick});Is(moved.Input("S.T1.UP")!.Token,"");True(moved.ByToken("Joy_2") is{Drawn:false,Part:DevicePart.Main,Place:""});
            }
            Is(InputDevices.X52ProThrottle.Name+"|"+InputDevices.X52ProThrottle.Product+"|"+InputDevices.X52Throttle.Name+"|"+InputDevices.X52Throttle.Product,"X52 Pro|Logitech / Saitek X52 Professional|X52|Logitech / Saitek X52");Is(InputDevices.X56Stick.Input("LEVER")!.Label,"Pinky lever");True(InputDevices.X56Stick.Inputs.All(x=>x.Part==DevicePart.Main));
        });
        test("HOTAS: the IDs that are stored, their order and their groups stay what they were",()=>
        {
            const string lever="D E I MOUSE WHEEL.PRESS WHEEL.DOWN WHEEL.UP HAT.UP HAT.RIGHT HAT.DOWN HAT.LEFT THROTTLE ROTARY.E ROTARY.I SLIDER MFD.FUNCTION MFD.START MFD.RESET",more=" MFD.PGUP MFD.PGDN MFD.UP MFD.DOWN MFD.SELECT",hand=" S.TRIGGER S.FIRE S.A S.B S.C_BUTTON S.LEVER S.T1.UP S.T1.DOWN S.T2.UP S.T2.DOWN S.T3.UP S.T3.DOWN S.TRIGGER2 S.HAT.UP S.HAT.RIGHT S.HAT.DOWN S.HAT.LEFT S.POV.UP S.POV.RIGHT S.POV.DOWN S.POV.LEFT S.STICK.X S.STICK.Y S.TWIST S.MODE.1 S.MODE.2 S.MODE.3";
            static string Ids(InputDevice x)=>string.Join(' ',x.Inputs.Select(y=>y.Id));static string Groups(InputDevice x)=>string.Join(' ',x.Inputs.GroupBy(y=>y.Group).Select(y=>y.Key.Replace(' ','_')+":"+y.Count()));
            Is(Ids(InputDevices.X52Throttle),lever+hand);Is(Ids(InputDevices.X52ProThrottle),lever+more+hand);Is(Groups(InputDevices.X52Throttle),"Throttle:4 Wheel:3 Throttle_hat:4 Axes:4 Display:3 Stick:27");Is(Groups(InputDevices.X52ProThrottle),"Throttle:4 Wheel:3 Throttle_hat:4 Axes:4 Display:8 Stick:27");
        });
        test("HOTAS: three devices, found by ID",()=>{Is(string.Join(' ',InputDevices.All.Select(x=>x.Id)),"x56-stick x52-throttle x52pro-throttle");Is(InputDevices.Find("x52pro-throttle"),InputDevices.X52ProThrottle);True(InputDevices.Find("pz55")==null);});

        test("HOTAS: a placed token leaves its control, keeps the old one reachable, and nothing has two",()=>
        {
            var device=InputDevices.X52ProThrottle;PlacedInput At(string token,string input,string id="x52pro-throttle")=>new(id,token,input);
            var one=InputDevices.With(device,[At("Joy_33","MFD.RESET")]);
            Is(one.Input("MFD.RESET")!.Token,"Joy_33");Is(one.Input("MFD.RESET")!.Certainty,Certainty.Confirmed);Is(one.Input("MFD.START")!.Token,"");Is(one.ByToken("Joy_33")!.Id,"MFD.RESET");
            var lost=one.ByToken("Joy_34")!;True(!lost.Drawn&&lost.Certainty==Certainty.Unsure);True(one.ByToken("")==null);
            Is(one.Inputs.Select(x=>x.Token).Where(x=>x.Length>0).Distinct().Count(),device.Inputs.Count);
            var two=InputDevices.With(device,[At("Joy_33","MFD.RESET"),At("Joy_34","MFD.START")]);Is(two.Input("MFD.START")!.Token,"Joy_34");Is(two.Inputs.Count,device.Inputs.Count);Is(two,InputDevices.With(device,[At("Joy_34","MFD.START"),At("Joy_33","MFD.RESET")]));
            Is(InputDevices.With(device,[At("Joy_40","D")]).Input("D")!.Token,"Joy_40","a number no table has");Is(InputDevices.With(device,[At("Joy_33","MFD.START")]).Input("MFD.START")!.Certainty,Certainty.Confirmed);
            foreach(var wrong in new[]{At("Joy_ZAxis","D"),At("Joy_7","THROTTLE"),At("Joy_7","NOPE"),At("","D"),At("Pos_Joy_ZAxis","D"),At("Joy_33","MFD.RESET","x52-throttle")})Is(InputDevices.With(device,[wrong]),device);
        });
    }

    static void HotasMap(Action<string,Action> test)
    {
        string Body(string mark)=>Pair("Pause",Keyboard("Key_"+mark))+Pair("UI_Up",Keyboard("Key_"+mark))+Pair(gear,Keyboard("Key_"+mark))+Pair("HeadLookReset",Keyboard("Key_"+mark))+Pair("HeadlightsBuggyButton",Keyboard("Key_"+mark))+Pair("HumanoidJumpButton",Keyboard("Key_"+mark))+Pair("SomeFutureThing",Keyboard("Key_"+mark));
        static string From(ControlMap map)=>string.Join(' ',map.Actions.OrderBy(x=>x.Id,StringComparer.Ordinal).Select(x=>$"{x.Id}:{x.Primary!.Key[4..]}{(x.Editable?"":"-")}"));
        Elite Four(string start)=>new Elite().Start(start).Own("G.4.2.binds",Preset("G",Body("G"))).Own("S.4.2.binds",Preset("S",Body("S"))).Own("V.4.2.binds",Preset("V",Body("V"))).Own("F.4.2.binds",Preset("F",Body("F")));

        test("HOTAS: each section comes from its own line, and only the preset shown can be edited",()=>
        {
            var four=Ready(Map(Four("G\nS\nV\nF")));Is(four.PresetName,"S");
            Is(From(four),"HeadLookReset:S HeadlightsBuggyButton:V- HumanoidJumpButton:F- LandingGearToggle:S Pause:S SomeFutureThing:S UI_Up:G-");
            Is(string.Join(' ',four.Presets.Select(x=>x.Name+"="+string.Join('+',x.Sections)+":"+x.State)),"G=General:Ready S=Ship:Ready V=Srv:Ready F=OnFoot:Ready");True(four.Action("SomeFutureThing")!.Section==null);Is(four.Action("UI_Up")!.Preset,"G");
            var foot=Ready(Map(Four("G\nS\nV\nF"),"f"));Is(From(foot),"HeadLookReset:S- HeadlightsBuggyButton:V- HumanoidJumpButton:F LandingGearToggle:S- Pause:S- SomeFutureThing:F UI_Up:G-");
            var two=Ready(Map(Four("S\nS\nS\nF")));Is(From(two),"HeadLookReset:S HeadlightsBuggyButton:S HumanoidJumpButton:F- LandingGearToggle:S Pause:S SomeFutureThing:S UI_Up:S");Is(two.Presets[0].Sections.Count,3);
            foreach(var start in new[]{"S","S\nS\nS\nS"}){var one=Ready(Map(Four(start)));Is(From(one),"HeadLookReset:S HeadlightsBuggyButton:S HumanoidJumpButton:S LandingGearToggle:S Pause:S SomeFutureThing:S UI_Up:S");Is(one.Presets.Single().Sections.Count,4);}
            var waiting=Ready(Map(Four("S"),"V"));Is(waiting.PresetName,"V");True(waiting.Actions.All(x=>x is{Editable:true,Preset:"V"}),"a copy Elite is not set to use yet");
        });
        test("HOTAS: a section whose preset cannot be read says so, and the rest stays",()=>
        {
            var elite=Four("G\nS\nGone\nBad").Own("Bad.4.2.binds","<broken");var map=Ready(Map(elite));
            Is(From(map),"HeadLookReset:S LandingGearToggle:S Pause:S SomeFutureThing:S UI_Up:G-");Is(string.Join(' ',map.Presets.Select(x=>x.State)),"Ready Ready Missing Unreadable");
            var print=map.Fingerprint;elite.Own("G.4.2.binds",Preset("G",Body("H")));True(Map(elite).Fingerprint!=print,"another preset changed");
            Is(Map(elite,"Gone").State,ReadState.Missing);Is(Map(elite,"Bad").State,ReadState.Unreadable);Is(Map(Four("G\n\nV\nF")).State,ReadState.Ambiguous);Is(Ready(Map(Four("G\n\nV\nF"),"F")).PresetName,"F");
        });
        test("HOTAS: no file, damage and hostile XML give a state and never throw",()=>
        {
            foreach(var folder in new[]{"","\0",Path.Combine(Folder(),"absent")})Is(new BindingsReader(folder,folder).ReadMap().State,ReadState.Missing);
            foreach(var text in new[]{"","<Root","<Root/>","<!DOCTYPE Root [<!ENTITY x \"y\">]><Root PresetName=\"Pilot\">&x;</Root>",string.Concat(Enumerable.Repeat("<a>",200_000)),"<Root PresetName=\"Pilot\"><!--"+new string('x',4_000_001)+"--></Root>"})
                Is(Map(new Elite().Start("Pilot").Own("Pilot.4.2.binds",text)).State,ReadState.Unreadable);
            var elite=new Elite().Start("Pilot");var whole=System.Text.Encoding.UTF8.GetBytes(Preset("Pilot",Chorded(scoop,On(pro,"Joy_7",0),On(pro,"Joy_31",0))+AxisOf("YawAxisRaw",On(x56,"Joy_RZAxis"),"1","0.05")));var file=Path.Combine(elite.Bindings,"Pilot.4.2.binds");
            for(var i=0;i<whole.Length;i++)
            {
                File.WriteAllBytes(file,whole[..i]);Is(Map(elite).State,ReadState.Unreadable,"cut at "+i);
                foreach(byte value in new byte[]{0,(byte)'<',(byte)'"',(byte)'/'}){var changed=whole.ToArray();changed[i]=value;File.WriteAllBytes(file,changed);var map=Map(elite);True(map.State==ReadState.Ready||map.Actions.Count==0);_=MapCheck.Check(map,new(),[]);}
            }
        });
        test("HOTAS: actions are told apart by shape, and a broken one is listed but not edited",()=>
        {
            var map=Map(Pair(gear,On(pro,"Joy_7")),AxisOf("YawAxisRaw",On(x56,"Joy_RZAxis"),"1","0.21875000"),"<DecreaseSpeedButtonPartial><Binding Device=\"{NoDevice}\" Key=\"\"/></DecreaseSpeedButtonPartial>",
                $"<Half>{Slot("Primary",On(pro,"Joy_9"))}</Half>",Pair(scoop,On(pro,"Joy_1")),Pair(scoop,On(pro,"Joy_2")),"<Twice><Binding Device=\"a\" Key=\"b\"/><Binding Device=\"a\" Key=\"b\"/></Twice>",$"<Both>{Slot("Primary",none)}{Slot("Secondary",none)}{Slot("Binding",none)}</Both>",
                "<MouseGUI Value=\"1\"/><MouseGUI Value=\"1\"/><KeyboardLayout>en-GB</KeyboardLayout><YawLeft/><Other><Primaries/></Other>");
            Is(string.Join(' ',map.Actions.Select(x=>x.Id+(x.IsAxis?"~":"")+(x.Editable?"":"-"))),$"{gear} YawAxisRaw~ DecreaseSpeedButtonPartial~ Half- {scoop}- Twice~- Both-");
            var yaw=map.Action("YawAxisRaw")!;True(yaw is{Inverted:true,Deadzone:0.21875,Primary:null,Secondary:null,Axis.Key:"Joy_RZAxis"});True(map.Action("DecreaseSpeedButtonPartial") is{Inverted:null,Deadzone:null,Axis.IsEmpty:true});
            True(map.Action("Half") is{Primary.Key:"Joy_9",Secondary:null});Is(map.Action(gear)!.Title,"Landing gear");True(map.Action(gear)!.Aliases.Count>0);var same=new Elite().Start("Pilot").Own("Pilot.4.2.binds",Preset("Pilot",Pair(gear,On(pro,"Joy_7"))));Is(Map(same),Map(same));
        });
        test("HOTAS: a long press is read in both forms, here and for the panel",()=>
        {
            string Child(string value)=>$"<{scoop}><Primary {Keyboard("Key_Home")}><Hold Value=\"{value}\"/></Primary>{Slot("Secondary",none)}</{scoop}>";
            foreach(var (body,held) in new[]{(Child("1"),true),(Child("0"),false),(Pair(scoop,Keyboard("Key_Home")+"Hold=\"1\""),true),(Pair(scoop,Keyboard("Key_Home")),false)})
            {
                Is(Map(body).Action(scoop)!.Primary!.Hold,held);var read=Snapshot(body);Is(Find(read,scoop).Primary!.Hold,held);
                // A panel presses briefly, so a route on a long press does not count as set up and is not suggested.
                var map=new JoystickMap();Is(Advisor.IsSetUp(Key(scoop,"Key_Home"),read,map),!held);Is(Advisor.Suggest(Control("COWL"),Find(read,scoop),read,new(VJoyState.NotInstalled,0,0),map).Value.Keys==null,held);
            }
        });
        test("HOTAS: devices are counted in the whole file, with the index as it is written",()=>
        {
            var map=Map(Pair(gear,On(pro,"Joy_7",0),On(pro,"Joy_7")),Chorded(scoop,On(x56,"Joy_1"),On(pro,"Joy_31",0)),Pair(heat,Keyboard("Key_A"),On("06a30762","Joy_3")),Pair("Pause",On("SomePad","Pad_A")));
            Is(string.Join(' ',map.Devices.Select(x=>$"{x.Key.Device}#{x.Key.Index}={x.InputDeviceId}:{x.Inputs}/{x.Slots}")),"06a30762#=x52pro-throttle:1/1 SaitekX52Pro#=x52pro-throttle:1/1 SaitekX52Pro#0=x52pro-throttle:2/2 SaitekX56Joystick#=x56-stick:1/1 SomePad#=:1/1");
            var split=new Elite().Start("P\nP\nP\nF").Own("P.4.2.binds",Preset("P",Pair("HumanoidJumpButton",On(x56,"Joy_2")))).Own("F.4.2.binds",Preset("F",""));Is(Ready(Map(split)).Devices.Single().Key,new DeviceKey(x56,null),"also where Elite uses another preset");
        });
        test("HOTAS: one device is meant, several are asked about, none gets its name from Elite's list",()=>
        {
            string[] both=["x52-throttle","x52pro-throttle"];var one=Map(Pair(gear,On("SAITEKX52PRO","Joy_7",0)));
            Is(InputDevices.Match(one,both,null) is{Match:DeviceMatch.One,Assumed:false} found?found.Key:null,new DeviceKey("SAITEKX52PRO",0),"its own spelling and index");
            foreach(var two in new[]{Map(Pair(gear,On(pro,"Joy_7",0),On(pro,"Joy_7",1))),Map(Pair(gear,On(pro,"Joy_7",0),On(pro,"Joy_7"))),Map(Pair(gear,On(pro,"Joy_7",0),On(x52,"Joy_7")))})
            {
                var open=InputDevices.Match(two,both,null);True(open is{Match:DeviceMatch.Several,Key:null,Candidates.Count:2});Is(InputDevices.Match(two,both,new(pro,7)).Match,DeviceMatch.Several,"a pick that is not there");
                foreach(var x in open.Candidates)True(InputDevices.Match(two,both,x.Key) is{Match:DeviceMatch.One,Assumed:false} picked&&picked.Key==x.Key);
            }
            var absent=Map(Pair(gear));True(InputDevices.Match(absent,both,null) is{Match:DeviceMatch.None,Key:null,Assumed:false},"the model is not known");
            Is(InputDevices.Match(absent,["x52-throttle"],null),new DeviceChoice(DeviceMatch.None,new(x52,null),true,[]));
        });
        test("HOTAS: a device's name comes from Elite's own list or not at all",()=>
        {
            string? Name(string body,string id="x52-throttle")=>InputDevices.KnownName(Listed(new Elite(),body).Game,id);string Entry(string name,string pid,string vid="06A3")=>$"<{name}><PID>{pid}</PID><VID>{vid}</VID></{name}>";
            Is(InputDevices.KnownName(Listed(new Elite()).Game,"x52-throttle"),x52);Is(InputDevices.KnownName(Listed(new Elite()).Game,"x56-stick"),x56);Is(Name(Entry("MyThrottle","0255")),"MyThrottle");
            True(Name(Entry("One","0255")+Entry("Two","075C"))==null,"two names");True(Name(Entry(pro,"0762"))==null);True(Name(Entry(x52,"0255"),"nope")==null);True(Name("<broken")==null);True(InputDevices.KnownName("","x52-throttle")==null&&InputDevices.KnownName("\0","x52-throttle")==null&&InputDevices.KnownName(Folder(),"x52-throttle")==null);
        });
    }
}
