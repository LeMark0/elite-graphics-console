using EliteGraphics.Core.Cockpit;

static partial class CockpitTests
{
    static Assignment Joy(string id,PressMode mode=PressMode.WhenNeeded)=>new(id,mode,RouteKind.Joystick,null);
    static Assignment Key(string id,string key,params string[] modifiers)=>new(id,PressMode.WhenNeeded,RouteKind.Keyboard,new(key,modifiers));
    static CockpitProfile With(params (string Control,Assignment Value)[] all)=>new(){Assignments=all.ToDictionary(x=>x.Control,x=>x.Value)};
    static string Issues(Assignment value,BindingsSnapshot bindings,VJoyInfo? device=null,JoystickMap? map=null,CockpitProfile? profile=null,string control="COWL")=>
        string.Join(' ',Advisor.Check(Control(control),value,profile??With(),bindings,device??vjoy,map??new()).Select(x=>$"{x.Kind}{(x.Blocks?"!":"")}{(x.OtherId==null?"":":"+x.OtherId)}"));

    static void Outputs(Action<string,Action> test)
    {
        test("Cockpit: a button is adopted from Elite, else the lowest number no action or modifier uses",()=>
        {
            var read=Snapshot(Pair(scoop,none,Joystick(9)),Pair(gear,Joystick(1)),$"<{heat}>{Slot("Primary",Keyboard("Key_V"),Joystick(2))}{Slot("Secondary",none)}</{heat}>",Pair(vision),Pair(assist,Joystick(3,"Stick")));
            var map=new JoystickMap();
            Is(map.ButtonFor(scoop,read,vjoy),new(1,9));Is(map.ButtonFor(vision,read,vjoy),new(1,3),"3 on another controller is free");Is(map.ButtonFor(vision,read,vjoy),new(1,3));
            Is(map.ButtonFor(assist,read,vjoy),new(1,4),"a second draft");Is(map.Saved.Count,0);
            map.Release(vision);Is(map.ButtonFor(heat,read,vjoy),new(1,3),"released number returns");
        });
        test("Cockpit: an unsaved number is offered again only while it is still free",()=>
        {
            var free=Snapshot(Pair(scoop),Pair(vision));var map=new JoystickMap();Is(map.ButtonFor(scoop,free,vjoy),new(1,1));Is(map.ButtonFor(vision,free,vjoy),new(1,2));
            var taken=Snapshot(Pair(scoop),Pair(vision),Pair(heat,Joystick(1)));Is(map.ButtonFor(scoop,taken,vjoy),new(1,3),"Elite uses it now");Is(map.ButtonFor(vision,taken,vjoy),new(1,2),"the other draft keeps its own");
            Is(map.ButtonFor(vision,taken,vjoy with{State=VJoyState.Busy}),new(1,2),"still shown while vJoy is away");Is(map.ButtonFor(vision,taken,vjoy with{Device=2}),new(2,2));True(new JoystickMap().ButtonFor(scoop,free,vjoy with{Buttons=0})==null);
        });
        test("Cockpit: a long press, a chord and another vJoy index are not adopted",()=>
        {
            var read=Snapshot(Pair(scoop,Joystick(5)+"Hold=\"1\""),$"<{vision}>{Slot("Primary",Joystick(6),Joystick(7))}{Slot("Secondary",none)}</{vision}>",Pair(assist,Joystick(8,"vJoy",2)),Pair(heat,Joystick(10,"1234BEAD",1)),Pair(gear,Joystick(50)));
            var map=new JoystickMap();
            Is(map.ButtonFor(scoop,read,vjoy),new(1,1));Is(map.ButtonFor(vision,read,vjoy),new(1,2));Is(map.ButtonFor(assist,read,vjoy),new(1,3));Is(map.ButtonFor(heat,read,vjoy),new(1,10));Is(map.ButtonFor(gear,read,vjoy),new(1,4),"beyond capacity");
        });
        test("Cockpit: no number without a ready vJoy, readable bindings or a free button",()=>
        {
            var read=Snapshot(Pair(scoop),Pair(vision));var map=new JoystickMap();
            foreach(var state in Enum.GetValues<VJoyState>().Where(x=>x!=VJoyState.Ready))True(map.ButtonFor(scoop,read,vjoy with{State=state})==null,state.ToString());
            True(map.ButtonFor(scoop,new(),vjoy)==null);
            var one=vjoy with{Buttons=1};Is(map.ButtonFor(scoop,read,one),new(1,1));True(map.ButtonFor(vision,read,one)==null);
            Is(Issues(Joy(vision),read,one,map),"NoFreeButton!");Is(Issues(Joy(scoop),read,one,map),"");Is(map.ButtonFor(scoop,read,vjoy with{State=VJoyState.Busy}),new(1,1),"a known number survives");
        });
        test("Cockpit: suggested route is Elite's own keys, then a button, then a key to choose",()=>
        {
            var read=Snapshot(Pair(scoop,Joystick(3,"Stick"),Keyboard("Key_Home")),Pair(vision),Pair(gear,none,Joystick(7)),Pair(assist,Keyboard("Key_F4").TrimEnd()+" Hold=\"1\""));
            Suggestion For(string id,VJoyInfo device)=>Advisor.Suggest(Control("COWL"),Find(read,id),read,device,new());
            var own=For(scoop,vjoy);Is(own.Value.Keys,new KeyChord("Key_Home",[]));Is(own.RouteReason,SuggestionReason.AlreadyInElite);
            Is(For(vision,vjoy),new(Joy(vision),SuggestionReason.ReportsState,SuggestionReason.FreeButton));
            Is(For(gear,vjoy).RouteReason,SuggestionReason.AlreadyInElite);Is(For(gear,vjoy).Value.Route,RouteKind.Joystick);
            Is(For(assist,vjoy).Value.Route,RouteKind.Joystick,"a long press key is not reused");
            foreach(var device in new[]{vjoy with{State=VJoyState.NotInstalled},vjoy with{Buttons=0}}){var last=For(vision,device);Is(last.Value,new(vision,PressMode.WhenNeeded,RouteKind.Keyboard,null));Is(last.RouteReason,SuggestionReason.NeedsKey);}
        });
        test("Cockpit: with keys in both slots the secondary is suggested, unless something else hears it",()=>
        {
            string For(params string[] others){var read=Snapshot([Pair(scoop,Keyboard("Key_Home"),Keyboard("Key_End")),..others]);return Advisor.Suggest(Control("COWL"),Find(read,scoop),read,vjoy,new()).Value.Keys?.Label??"";}
            Is(For(),"End");Is(For(Pair("HumanoidJumpButton",Keyboard("Key_End"))),"End");Is(For(Pair(gear,Keyboard("Key_End"))),"Home");Is(For(Pair("UI_Up",Keyboard("Key_End"))),"Home");Is(For(Pair(gear,Keyboard("Key_End")),Pair("SomeFutureThing",Keyboard("Key_Home"))),"","both are heard by something else");
        });
        test("Cockpit: suggested and offered modes follow state, hold setting and control kind",()=>
        {
            var read=Snapshot(Pair(scoop,none,none,"<ToggleOn Value=\"0\"/>"),Pair(vision),Pair(heat),Pair("DisableRotationCorrectToggle",none,none,"<ToggleOn Value=\"1\"/>"));
            string For(string id,string control){var s=Advisor.Suggest(Control(control),Find(read,id),read,vjoy,new());return $"{s.Value.Mode} {s.ModeReason} [{string.Join(' ',Advisor.Modes(Control(control),Find(read,id)))}]";}
            Is(For(vision,"COWL"),"WhenNeeded ReportsState [WhenNeeded EveryFlip]");Is(For(vision,"GEAR"),"WhenNeeded ReportsState [WhenNeeded EveryFlip]");Is(For(vision,"IGNITION.L"),"EveryFlip OnDetent [EveryFlip]");
            Is(For(scoop,"COWL"),"Hold HeldInElite [Hold]");Is(For(heat,"COWL"),"EveryFlip NoReport [EveryFlip Hold]");Is(For("DisableRotationCorrectToggle","COWL"),"EveryFlip NoReport [EveryFlip]");
        });
        test("Cockpit: mode issues",()=>
        {
            var read=Snapshot(Pair(scoop,none,none,"<ToggleOn Value=\"0\"/>"),Pair(vision),Pair(heat));
            Is(Issues(Joy(scoop),read),"HeldBinding!");Is(Issues(Joy(scoop,PressMode.EveryFlip),read),"HeldBinding!");Is(Issues(Joy(scoop,PressMode.Hold),read),"");
            Is(Issues(Joy(vision,PressMode.Hold),read),"HeldBinding!");Is(Issues(Joy(heat),read),"NoState!");Is(Issues(Joy(heat,PressMode.EveryFlip),read),"");Is(Issues(Joy(vision),read,control:"IGNITION.L"),"NoState!");
        });
        test("Cockpit: keyboard issues",()=>
        {
            var read=Snapshot(Pair(scoop,Keyboard("Key_Home")),Pair(gear,Keyboard("Key_F5")),Pair(heat,Keyboard("Key_LeftShift")),Pair("UI_Up",Keyboard("Key_W")),Pair("ToggleCargoScoop_Buggy",Keyboard("Key_B")),Pair(vision),
                $"<{assist}>{Slot("Primary",Keyboard("Key_Z"),Keyboard("Key_X"))}{Slot("Secondary",none)}</{assist}>");
            Is(Issues(Key(scoop,"Key_Home"),read),"");Is(Issues(new(vision,PressMode.WhenNeeded,RouteKind.Keyboard,null),read),"NoKeys!");
            Is(Issues(Key(vision,"Key_F5"),read),"KeyTaken!:"+gear);Is(Issues(Key(vision,"Key_F5","Key_LeftControl"),read),"KeyOverlaps!:"+gear);
            Is(Issues(Key(vision,"Key_F6","Key_LeftShift"),read),"ModifierTaken!:"+heat);Is(Issues(Key(vision,"Key_X"),read),"ModifierTaken!:"+assist);
            Is(Issues(Key(vision,"Key_W"),read),"KeyTaken!:UI_Up","general");Is(Issues(Key(vision,"Key_B"),read),"KeyTaken:ToggleCargoScoop_Buggy","vehicle keys are advice");
            foreach(var bad in new[]{Key(vision,"Key_Hiragana"),Key(vision,"Key_F4","Key_LeftAlt"),Key(vision,"Key_Tab","Key_RightAlt"),Key(vision,"Key_Escape","Key_LeftControl"),Key(vision,"Key_F6","Key_Q"),Key(vision,"Key_CapsLock")})Is(Issues(bad,read),"UnsupportedKey!",bad.Keys!.Label);
            Is(Issues(Key(vision,"Key_F4"),read),"");Is(Issues(Key(vision,"Key_F8"),read,profile:With(("COWL",Key(vision,"Key_F8")),("BAT",Key(scoop,"Key_F8")))),"KeyTaken!:"+scoop);
            Is(Issues(Key(scoop,"Key_K"),Snapshot(Pair(scoop,Keyboard("Key_K").TrimEnd()+" Hold=\"1\""))),"HeldBinding!");
        });
        test("Cockpit: joystick issues, both ways",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var free=Snapshot(Pair(scoop),Pair(vision),Pair(heat));
            Is(store.Joystick.ButtonFor(scoop,free,vjoy),new(1,1));store.Save(store.Create("pz55","A").Id,1,Change(("COWL",Joy(scoop))));var map=store.Joystick;
            Is(Issues(Joy(scoop),free,map:map),"");
            Is(Issues(Joy(scoop),free,vjoy with{State=VJoyState.Busy},map),"VJoyBusy!");Is(Issues(Joy(scoop),free,vjoy with{State=VJoyState.Ambiguous},map),"VJoyAmbiguous!");
            foreach(var state in new[]{VJoyState.NotInstalled,VJoyState.Disabled,VJoyState.VersionMismatch,VJoyState.NoDevice})Is(Issues(Joy(scoop),free,vjoy with{State=state},map),"NoVJoy!");
            var unasked=new VJoyInfo(VJoyState.NotChecked,0,0);Is(Issues(Joy(scoop),free,unasked,map),"VJoyNotChecked!","not missing");Is(Advisor.Suggest(DeviceTypes.Pz55.Controls[0],free.Actions.First(x=>x.Id==vision),free,unasked,map).Value.Route,RouteKind.Keyboard,"not suggested");True(map.ButtonFor(vision,free,unasked)==null,"not offered");
            Is(Issues(Joy(scoop),free,vjoy with{Device=2},map),"ControllerMismatch!");Is(Issues(Joy(scoop),free,vjoy with{Buttons=0},map),"ControllerMismatch!");
            Is(Issues(Joy(scoop),Snapshot(Pair(scoop),Pair(vision,Joystick(1))),map:map),"ButtonTaken!:"+vision);
            Is(map.ButtonFor(scoop,Snapshot(Pair(scoop),Pair(vision,Joystick(1))),vjoy),new(1,1),"never renumbered");
            Is(Issues(Joy(scoop),Snapshot(Pair(scoop),Pair(vision,Joystick(1,"Stick")),Pair(heat,Joystick(1,"vJoy",2))),map:map),"","same number elsewhere");
            Is(Issues(Joy(scoop),Snapshot(Pair(scoop),$"<{heat}>{Slot("Primary",Keyboard("Key_V"),Joystick(1))}{Slot("Secondary",none)}</{heat}>"),map:map),"ModifierTaken!:"+heat);
            Is(Issues(Joy(scoop),Snapshot(Pair(scoop),Pair("ToggleCargoScoop_Buggy",Joystick(1))),map:map),"ButtonTaken:ToggleCargoScoop_Buggy","advice");
        });
        test("Cockpit: an action on another control, missing, unread or out of the ship is reported",()=>
        {
            var read=Snapshot(Pair(scoop),Pair("HumanoidJumpButton"),Pair("UI_Up"));
            Is(Issues(Joy(scoop),read,profile:With(("BAT",Joy(scoop)))),"OnOtherControl!:BAT");Is(Issues(Joy(scoop),read,profile:With(("COWL",Joy(scoop)))),"");
            Is(Issues(Joy(vision),read),"ActionMissing!");Is(Issues(Joy(scoop),new()),"BindingsNotRead!");Is(Issues(Joy("HumanoidJumpButton",PressMode.EveryFlip),read),"NotInShip!");
            Is(Issues(Joy("UI_Up",PressMode.EveryFlip),read),"");Is(Issues(Joy("UI_Up",PressMode.EveryFlip),read with{OtherPresetsInUse=true}),"BindingsNotRead!");Is(Issues(Joy(scoop),read with{OtherPresetsInUse=true}),"");
        });
        test("Cockpit: a route is set up only when the active preset has exactly that key or saved button",()=>
        {
            var store=new CockpitStore(Folder());var map=store.Joystick;var keys=Key(vision,"Key_F5","Key_LeftControl");bool Set(Assignment value,params string[] pairs)=>Advisor.IsSetUp(value,Snapshot(pairs),map);
            string Chord(string id,params string[] held)=>$"<{id}>{Slot("Primary",none)}{Slot("Secondary",Keyboard("Key_F5"),held.Select(Keyboard).ToArray())}</{id}>";
            True(Set(keys,Chord(vision,"Key_LeftControl")));True(!Set(keys,Chord(vision))&&!Set(keys,Chord(vision,"Key_LeftControl","Key_LeftShift"))&&!Set(keys,Pair(vision),Chord(scoop,"Key_LeftControl"))&&!Set(keys with{Keys=null},Chord(vision,"Key_LeftControl")));
            var good=Snapshot(Pair(scoop,Joystick(4)));map.ButtonFor(scoop,good,vjoy);True(!Advisor.IsSetUp(Joy(scoop),good,map),"number not saved");store.Save(store.Create("pz55","A").Id,1,Change(("COWL",Joy(scoop))));
            True(Advisor.IsSetUp(Joy(scoop),good,map));True(!Advisor.IsSetUp(Joy(scoop),good with{State=ReadState.Ambiguous},map));True(!Set(Joy(scoop),Pair(scoop,Joystick(5)))&&!Set(Joy(scoop),Pair(scoop,Joystick(4,"Stick")))&&!Set(Joy(scoop),Pair(scoop,Joystick(4)+"Hold=\"1\"")));
        });
        test("Cockpit: general and unclassified actions block a key, also from another general preset",()=>
        {
            var one=Snapshot(Pair(vision),Pair("Pause",Keyboard("Key_P")),Pair("SomeFutureThing",Keyboard("Key_O")),Pair("HumanoidJumpButton",Keyboard("Key_J")),Pair("SteerLeftButton",Keyboard("Key_K")));
            Is(Issues(Key(vision,"Key_P"),one),"KeyTaken!:Pause");Is(Issues(Key(vision,"Key_O"),one),"KeyTaken!:SomeFutureThing");Is(Issues(Key(vision,"Key_J"),one),"KeyTaken:HumanoidJumpButton","allowed");Is(Issues(Key(vision,"Key_K"),one),"KeyTaken:SteerLeftButton","allowed");
            Is(Issues(Key(vision,"Key_P","Key_LeftShift"),one),"KeyOverlaps!:Pause");Is(Issues(Key(vision,"Key_J","Key_LeftShift"),one),"KeyOverlaps:HumanoidJumpButton");

            var elite=new Elite().Start("Desk\nPilot\nPilot\nPilot").Own("Pilot.4.2.binds",Preset("Pilot",Pair(vision)+Pair(scoop)));Is(elite.Read().GeneralState,ReadState.Missing);var missing=elite.Read();
            Is(Issues(Key(vision,"Key_F5"),missing),"GeneralNotRead!");Is(Issues(Joy(vision),missing),"","a button is not a key");Is(Advisor.FreeKeys(missing,3).Count,0);
            elite.Own("Desk.4.2.binds",Preset("Desk",Pair("Pause",Keyboard("Key_P"),Joystick(1))+Pair("SomeFutureThing",Keyboard("Key_O"))+Pair(gear,Keyboard("Key_G"))+Pair("HumanoidJumpButton",Keyboard("Key_J"))));var read=elite.Read();
            Is(read.GeneralState,ReadState.Ready);Is(string.Join(' ',read.Actions.Select(x=>x.Id)),vision+" "+scoop,"the ship list stays the ship's");Is(string.Join(' ',read.GeneralActions.Select(x=>x.Id)),"Pause SomeFutureThing");
            Is(Issues(Key(vision,"Key_P"),read),"KeyTaken!:Pause");Is(Issues(Key(vision,"Key_O"),read),"KeyTaken!:SomeFutureThing");Is(Issues(Key(vision,"Key_G"),read),"","the ship line does not use it there");Is(new JoystickMap().ButtonFor(vision,read,vjoy),new(1,2));Is(Issues(Joy("Pause",PressMode.EveryFlip),read),"BindingsNotRead!","as before");
            True(read.Fingerprint!=missing.Fingerprint);elite.Own("Desk.4.2.binds",Preset("Desk",Pair("Pause",Keyboard("Key_Q"))));True(elite.Read().Fingerprint!=read.Fingerprint,"a change there asks for confirmation again");
            foreach(var (text,state) in new[]{("<broken",ReadState.Unreadable),(Preset("Else",""),ReadState.Ambiguous)}){elite.Own("Desk.4.2.binds",text);Is(elite.Read().GeneralState,state);Is(elite.Read().State,ReadState.Ready);}
            Is(new Elite().Start("Pilot\nPilot\nRover\nBoots").Own("Pilot.4.2.binds",Preset("Pilot",Pair(vision))).Read().GeneralState,ReadState.Ready,"vehicle and on foot lines do not matter");
        });
        test("Cockpit: a device or saved number beyond 32 buttons blocks the joystick and keeps the number",()=>
        {
            var root=Folder();new CockpitStore(root).Create("pz55","A");File.WriteAllText(Path.Combine(root,"cockpit","joystick.json"),"{\"Schema\":1,\"Value\":{\"ToggleCargoScoop\":{\"Device\":1,\"Button\":40}}}");var map=new CockpitStore(root).Joystick;var read=Snapshot(Pair(scoop),Pair(vision));
            Is(Issues(Joy(scoop),read,map:map),"VJoyTooMany!");Is(map.Saved[scoop],new(1,40));Is(map.ButtonFor(scoop,read,vjoy),new(1,40));
            foreach(var info in new VJoyInfo[]{new(VJoyState.TooManyButtons,1,64),new(VJoyState.Ready,1,33)}){Is(Issues(Joy(vision),read,info),"VJoyTooMany!");True(new JoystickMap().ButtonFor(vision,read,info)==null);Is(Advisor.Suggest(Control("COWL"),Find(read,vision),read,info,new()).Value.Route,RouteKind.Keyboard);}
        });
        test("Cockpit: free keys avoid keys live in the ship and need readable bindings",()=>
        {
            Is(string.Join(' ',Advisor.FreeKeys(Snapshot(Pair(gear,Keyboard("Key_F1"))),2).Select(x=>x.Label)),"Ctrl+Shift+F2 Ctrl+Shift+F3");
            var shift=Snapshot(Pair(heat,Keyboard("Key_LeftShift")),Pair("HumanoidSprintButton",Keyboard("Key_RightShift")));
            Is(Advisor.FreeKeys(shift,1).Single().Label,"Right Ctrl+Right Shift+F1");True(Advisor.FreeKeys(shift,99).All(x=>!x.Modifiers.Contains("Key_LeftShift")));
            Is(Advisor.FreeKeys(new(),5).Count,0);Is(Advisor.FreeKeys(shift,-1).Count,0);
            True(Advisor.FreeKeys(shift,99).All(x=>Issues(new(scoop,PressMode.WhenNeeded,RouteKind.Keyboard,x),shift with{Actions=[..shift.Actions,ActionCatalogue.Describe(scoop)]}).Contains('!')==false));
        });
    }
}
