using EliteGraphics.Core.Cockpit;

static partial class CockpitTests
{
    const string fire="PrimaryFire",jump="HumanoidJumpButton",lights="HeadlightsBuggyButton",up="UI_Up",yaw="YawAxisRaw",roll="RollAxisRaw";

    static void HotasModes(Action<string,Action> test)
    {
        test("HOTAS: known actions have a mode and a section, and unknown ones have neither",()=>
        {
            foreach(var row in """
                Pause Always Ship|GalnetAudio_Play_Pause Always General|LandingGearToggle Ship Ship|YawAxis_Landing Landing Ship|RollAxisAlternate FlightAssistOff Ship|HeadLookYawAxis HeadLook Ship|HeadLookToggle Ship Ship
                UI_Select Menu General|CycleNextPanel Menu General|CamZoomIn Map General|GalaxyMapOpen Ship Ship|ExplorationFSSEnter Ship Ship|ExplorationFSSQuit FullSpectrumScan Ship|ExplorationSAANextGenus SurfaceScan Ship
                MultiCrewPrimaryFire MultiCrew Ship|SteeringAxis Srv Srv|RecallDismissShip Srv Srv|BuggyTurretYawAxisRaw SrvTurret Srv|HumanoidSprintButton OnFoot OnFoot|HumanoidItemWheelButton OnFoot OnFoot|HumanoidItemWheelButton_XLeft OnFootWheel OnFoot
                PhotoCameraToggle Ship General|PhotoCameraToggle_Humanoid OnFoot General|VanityCameraOne Camera General|MoveFreeCamX Camera General|PlaceSettlement Placement General|CommanderCreator_Undo Store General|StoreYawCamera Store General
                ToggleVanityCamera Ship -|SomeFutureThing Unknown -|HumanoidFutureThing Unknown -|landinggeartoggle Unknown -
                """.Split(['|','\n'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
            {
                var (id,mode,section)=row.Split(' ') is [var a,var b,var c]?(a,b,c):throw new Exception(row);var action=Map(Pair(id)).Action(id)!;
                Is($"{action.Mode} {action.Section?.ToString()??"-"}",mode+" "+section,id);
            }
        });
        test("HOTAS: which modes hear one press at the same moment",()=>
        {
            var all=Enum.GetValues<GameMode>();
            foreach(var a in all)foreach(var b in all)Is(GameModes.Live(a,b),GameModes.Live(b,a),a+" "+b);
            string Row(GameMode mode)=>string.Concat(all.Select(x=>GameModes.Live(mode,x) switch{Together.Yes=>'y',Together.No=>'n',_=>'?'}));
            // Always Ship Landing FlightAssistOff HeadLook Menu Map FSS SAA MultiCrew Srv Turret OnFoot Wheel Camera Placement Store Unknown
            foreach(var (mode,row) in new[]{(GameMode.Always,"yyyyyyyyyyyyyyyyyy"),(GameMode.Ship,"yyyynnnnnnnnnnn?n?"),(GameMode.Landing,"yyy?nnnnnnnnnnn?n?"),(GameMode.FlightAssistOff,"yy?ynnnnnnnnnnn?n?"),(GameMode.HeadLook,"ynnnynnn?n?n??n?n?"),
                (GameMode.Menu,"ynnnnynnnnnnnnn?n?"),(GameMode.Map,"ynnnnnynnnnnnnn?n?"),(GameMode.FullSpectrumScan,"ynnnnnnynnnnnnn?n?"),(GameMode.SurfaceScan,"ynnn?nnnynnnnnn?n?"),(GameMode.MultiCrew,"ynnnnnnnn?nnnnn?n?"),
                (GameMode.Srv,"ynnn?nnnnny?nnn?n?"),(GameMode.SrvTurret,"ynnnnnnnnn?ynnn?n?"),(GameMode.OnFoot,"ynnn?nnnnnnnynn?n?"),(GameMode.OnFootWheel,"ynnn?nnnnnnnnyn?n?"),(GameMode.Camera,"ynnnnnnnnnnnnn??n?"),
                (GameMode.Placement,"y??????????????y??"),(GameMode.Store,"ynnnnnnnnnnnnnn???"),(GameMode.Unknown,"y?????????????????")})Is(Row(mode),row,mode.ToString());
        });
        test("HOTAS: an override takes the place of its own base action only",()=>
        {
            string One(params string[] ids)=>Say(Map([..ids.Select(x=>AxisOf(x,On(x56,"Joy_XAxis")))]),blank);
            Is(One("YawAxis_Landing",yaw),"");Is(One("LateralThrust_Landing","LateralThrustRaw"),"");Is(One("AheadThrust_Landing","AheadThrust"),"");Is(One("YawAxisAlternate",yaw),"");
            Is(One("YawAxis_Landing",roll),"Clash inherited RollAxisRaw.Axis YawAxis_Landing.Axis");Is(One("YawAxisAlternate","ThrottleAxis"),"Clash inherited ThrottleAxis.Axis YawAxisAlternate.Axis");
            Is(One("YawAxisAlternate",roll),"Clash inherited? RollAxisRaw.Axis YawAxisAlternate.Axis","stock presets count on it, and it is not proven");
            // Roll has an override of its own here, so the plain roll axis is silent while landing. This is how roll and yaw change places.
            Is(Say(Map(AxisOf(yaw,On(x56,"Joy_RZAxis")),AxisOf(roll,On(x56,"Joy_XAxis")),AxisOf("YawAxis_Landing",On(x56,"Joy_XAxis")),AxisOf("RollAxis_Landing",On(x56,"Joy_RZAxis"))),blank),"");
            Is(Say(Map(Pair("UpThrustButton_Landing",On(x56,"Joy_7")),Pair("UpThrustButton",On(x56,"Joy_7")),Pair(fire,On(x56,"Joy_7"))),blank),"Clash inherited PrimaryFire.Primary UpThrustButton.Primary; Clash inherited? PrimaryFire.Primary UpThrustButton_Landing.Primary");
        });
        test("HOTAS: pairs that stock presets share inside one mode",()=>
        {
            Is(Say(Map(AxisOf("BuggyRollAxisRaw",On(x56,"Joy_XAxis")),AxisOf("SteeringAxis",On(x56,"Joy_XAxis"))),blank),"");
            Is(Say(Map(Pair("BuggySecondaryFireButton",On(x56,"Joy_1")),Pair("SelectTarget_Buggy",On(x56,"Joy_1"))),blank),"Clash inherited? BuggySecondaryFireButton.Primary SelectTarget_Buggy.Primary");
            Is(Say(Map(Pair("HumanoidReloadButton",On(x56,"Joy_1")),Pair("HumanoidPrimaryInteractButton",On(x56,"Joy_1"))),blank),"Clash inherited? HumanoidPrimaryInteractButton.Primary HumanoidReloadButton.Primary");
        });
    }

    static void HotasEdits(Action<string,Action> test)
    {
        test("HOTAS: an input takes the free slot, and an occupied one only when it is named",()=>
        {
            var map=Map(Pair(gear),Pair(scoop,Keyboard("Key_Home")),Pair(heat,Keyboard("Key_A"),Keyboard("Key_B")),AxisOf(yaw),AxisOf(roll,On(pro,"Joy_XAxis")));var seven=In(x56,"Joy_7");
            var one=MapEditor.Assign(map,blank,seven,gear);Is(one.Steps.Single().Id,First(gear));Is(one.Draft.Changes,one.Steps);Is(one.Draft.Preset,"Pilot");
            Is(MapEditor.Assign(map,one.Draft,In(x56,"Joy_8"),gear).Steps.Single().Id,Second(gear),"after the draft the primary is taken");Is(MapEditor.Assign(map,blank,seven,scoop).Steps.Single().Id,Second(scoop));
            var full=MapEditor.Assign(map,one.Draft,seven,heat);Is(full.Problem,EditProblem.NeedsSlot);Is(string.Join(' ',full.Choices),"Primary Secondary");Is(full.Draft,one.Draft);Is(full.Steps.Count,0);
            var named=MapEditor.Assign(map,blank,seven,heat,SlotKind.Secondary);Is(Held(map,named.Draft,Second(heat)),x56+" Joy_7");Is(Held(map,named.Draft,First(heat)),"Keyboard Key_A");Is(named.Steps.Single().Before.Key,"Key_B");
            Is(MapEditor.Assign(map,blank,In(x56,"Joy_RZAxis"),yaw).Steps.Single().Id,AxisSlot(yaw));var axis=MapEditor.Assign(map,blank,In(x56,"Joy_RZAxis"),roll);Is(axis.Problem,EditProblem.NeedsSlot);Is(axis.Choices.Single(),SlotKind.Axis);
            Is(Held(map,Done(MapEditor.Assign(map,blank,In(x56,"Joy_RZAxis"),roll,SlotKind.Axis)),AxisSlot(roll)),x56+" Joy_RZAxis");
            Is(Held(map,Done(MapEditor.Assign(map,blank,In(x56,"Neg_Joy_YAxis"),gear)),First(gear)),x56+" Neg_Joy_YAxis","a direction works as a button");
        });
        test("HOTAS: what cannot be assigned changes nothing and says why",()=>
        {
            var map=Map(Pair(gear,On(x56,"Joy_7")),AxisOf(yaw),$"<Half>{Slot("Primary",none)}</Half>");
            foreach(var (edit,why) in new[]{(MapEditor.Assign(map,blank,In(x56,"Joy_XAxis"),gear),EditProblem.WrongKind),(MapEditor.Assign(map,blank,In(x56,"Joy_1"),yaw),EditProblem.WrongKind),(MapEditor.Assign(map,blank,In(x56,"Pos_Joy_XAxis"),yaw),EditProblem.WrongKind),
                (MapEditor.Assign(map,blank,In(x56,"Joy_1"),gear,SlotKind.Axis),EditProblem.WrongKind),(MapEditor.Assign(map,blank,In(x56,""),gear),EditProblem.WrongKind),(MapEditor.Assign(map,blank,In(x56,"Joy_7"),gear),EditProblem.SameInput),(MapEditor.Assign(map,blank,In(x56,"Joy_7"),gear,SlotKind.Secondary),EditProblem.SameInput),
                (MapEditor.Assign(map,blank,In(x56,"Joy_1"),"Half"),EditProblem.NotEditable),(MapEditor.Assign(map,blank,In(x56,"Joy_1"),"Nope"),EditProblem.NotEditable),(MapEditor.Clear(map,blank,[First("Nope")]),EditProblem.NotEditable),(MapEditor.Clear(map,blank,[First(yaw)]),EditProblem.NotEditable),(MapEditor.Clear(map,blank,[Second(gear)]),EditProblem.NothingToMove),
                (MapEditor.Move(map,blank,In(x56,"Joy_9"),In(x56,"Joy_10")),EditProblem.NothingToMove),(MapEditor.Move(map,blank,In(x56,"Joy_7"),In(x56,"Joy_7")),EditProblem.SameInput),(MapEditor.Move(map,blank,In(x56,"Joy_7"),In(x56,"Joy_XAxis")),EditProblem.WrongKind),(MapEditor.Revert(map,blank,[First(gear)]),EditProblem.NothingToMove)})
            {Is(edit.Problem,why);Is(edit.Draft,blank);Is(edit.Steps.Count,0);}
            var elite=new Elite().Start("G\nS\nS\nS").Own("G.4.2.binds",Preset("G",Pair(up,On(pro,"Joy_7")))).Own("S.4.2.binds",Preset("S",Pair(gear,On(pro,"Joy_7"))));var two=Ready(Map(elite));
            Is(MapEditor.Assign(two,blank,In(x56,"Joy_1"),up).Problem,EditProblem.NotEditable);Is(MapEditor.Move(two,blank,In(pro,"Joy_7"),In(pro,"Joy_8")).Steps.Single().Id,First(gear),"the other preset stays");
            Is(MapEditor.Move(Ready(Map(elite,"G")),blank,In(pro,"Joy_7"),In(pro,"Joy_8"),[First(gear)]).Problem,EditProblem.NotEditable);
            var stock=Map(new Elite().Start("Stock").Stock("Stock.binds",Preset("Stock",Pair(gear),"")));True(!stock.Editable);Is(MapEditor.Assign(stock,blank,In(x56,"Joy_1"),gear).Problem,EditProblem.NotEditable);
            Throws<ArgumentException>(()=>MapEditor.After(map,Done(MapEditor.Assign(two,blank,In(x56,"Joy_1"),gear))));
        });
        test("HOTAS: a move takes key and modifier uses along and keeps the rest of the slot",()=>
        {
            var map=Map($"<{gear}><Primary {On(pro,"Joy_7",0)}><Modifier {On(pro,"Joy_31",0)}/><Hold Value=\"1\"/></Primary>{Slot("Secondary",Keyboard("Key_L"))}<ToggleOn Value=\"1\"/></{gear}>",Chorded(scoop,On(pro,"Joy_8",0),On(pro,"Joy_7",0)),Pair(heat,On(pro,"Joy_7",1)),Pair(jump,On(x56,"Joy_7")));
            var moved=MapEditor.Move(map,blank,In(pro,"Joy_7",0),In(x56,"Joy_3"));Is(string.Join(' ',moved.Steps.Select(x=>x.Id.ActionId)),$"{gear} {scoop}");
            var first=MapEditor.After(map,moved.Draft).Action(gear)!;True(first.Primary is{Hold:true,Key:"Joy_3",DeviceIndex:null,Device:x56});Is(first.Primary!.Modifiers.Single(),new BindingKey(pro,0,"Joy_31"));Is(first.ToggleOn,true);Is(first.Secondary,map.Action(gear)!.Secondary);
            var second=MapEditor.After(map,moved.Draft).Action(scoop)!.Primary!;Is(second.Key,"Joy_8");Is(second.Modifiers.Single(),new BindingKey(x56,null,"Joy_3"));
            Is(MapEditor.Move(map,blank,In(pro,"Joy_31",0),In(pro,"Joy_7",0)).Problem,EditProblem.SameInput,"a button cannot be its own modifier");
            Is(MapEditor.Move(map,blank,In(pro,"Joy_7",0),In(x56,"Joy_3"),[Second(gear),First(scoop)]).Steps.Single().Id,First(scoop),"only what was chosen");
        });
        test("HOTAS: no edit gives one action the same press twice",()=>
        {
            const string next="CycleFireGroupNext";var map=Map(Pair(next,On(x56,"Joy_2"),On(pro,"Joy_3",0)),Pair("SelectTarget",On(pro,"Joy_3",0)),Pair(heat,On(pro,"Joy_1",0),On(x56,"Joy_1")),$"<{gear}><Primary {On(x56,"Joy_5")}><Hold Value=\"1\"/></Primary>{Slot("Secondary",none)}</{gear}>",Pair(scoop,On(pro,"Joy_7",0),On(pro,"Joy_7",0)));
            var offers=MapEditor.Offers(map,blank,InputDevices.X52ProThrottle,new(pro,0),InputDevices.X56Stick,new(x56,null));Is(string.Join(' ',offers.Select(x=>x.FromInput+":"+string.Join('+',x.Slots.Select(y=>y.ActionId)))),"S.A:SelectTarget","the trigger has nothing left to offer");
            var moved=MapEditor.Move(map,blank,In(pro,"Joy_3",0),In(x56,"Joy_2"));Is(moved.Steps.Single().Id,First("SelectTarget"));Is(Held(map,moved.Draft,Second(next)),pro+"#0 Joy_3","left where it was");
            var nothing=MapEditor.Move(map,blank,In(pro,"Joy_1",0),In(x56,"Joy_1"));Is(nothing.Problem,EditProblem.NothingToMove);Is(nothing.Draft,blank);Is(MapEditor.Move(map,blank,In(pro,"Joy_1",0),In(x56,"Joy_1"),null,true).Steps.Count,2,"a swap leaves each once");
            foreach(var slot in new SlotKind?[]{null,SlotKind.Primary,SlotKind.Secondary})Is(MapEditor.Assign(map,blank,In(x56,"Joy_2"),next,slot).Problem,EditProblem.SameInput);
            Is(MapEditor.Assign(map,blank,In(x56,"Joy_5"),gear).Problem,EditProblem.SameInput,"beside its own long press");Is(Done(MapEditor.Assign(map,blank,In(x56,"Joy_5"),gear,SlotKind.Primary)).Changes.Single().After.Hold,false,"the same slot, pressed short from now on");
            Is(MapEditor.Move(map,blank,In(pro,"Joy_7",0),In(x56,"Joy_9")).Steps.Count,2,"the preset has it twice already");
            // A swap fix would give heat the trigger it has in its other slot.
            var clash=Map(Pair(vision,On(pro,"Joy_1",0)),Pair(heat,On(pro,"Joy_1",0),On(pro,"Joy_9",0)));var draft=Done(MapEditor.Assign(clash,blank,In(pro,"Joy_9",0),vision,SlotKind.Primary));Is(Fixes(MapCheck.Check(clash,draft,[]).Single(x=>x.Blocks||x.Inherited)).Contains("Swap"),false);
        });
        test("HOTAS: an axis moves with its directions, and a direction moves alone",()=>
        {
            var map=Map(AxisOf(yaw,On(pro,"Joy_RZAxis"),"1","0.05"),Pair(gear,On(pro,"Pos_Joy_RZAxis"),On(pro,"Neg_Joy_RZAxis")));
            var all=Done(MapEditor.Move(map,blank,In(pro,"Joy_RZAxis"),In(x56,"Joy_RZAxis")));Is(Held(map,all,AxisSlot(yaw)),x56+" Joy_RZAxis");Is(Held(map,all,First(gear)),x56+" Pos_Joy_RZAxis");Is(Held(map,all,Second(gear)),x56+" Neg_Joy_RZAxis");
            True(MapEditor.After(map,all).Action(yaw) is{Inverted:true,Deadzone:0.05});
            Is(MapEditor.Move(map,blank,In(pro,"Pos_Joy_RZAxis"),In(x56,"Joy_4")).Steps.Single().Id,First(gear));Is(MapEditor.Uses(map,blank,In(pro,"Joy_RZAxis")).Count,3);Is(MapEditor.Uses(map,blank,In(pro,"Neg_Joy_RZAxis")).Count,1);
        });
        test("HOTAS: swap trades both ways, leaving out takes one back, and back again is no draft",()=>
        {
            var map=Map(Pair(gear,On(pro,"Joy_7")),Pair(scoop,On(pro,"Joy_8")),Pair(lights,On(pro,"Joy_8")),Pair(jump,Keyboard("Key_J")));var (a,b)=(In(pro,"Joy_7"),In(pro,"Joy_8"));
            var swapped=MapEditor.Move(map,blank,a,b,null,true);Is(swapped.Steps.Count,3);Is($"{Held(map,swapped.Draft,First(gear))} {Held(map,swapped.Draft,First(scoop))} {Held(map,swapped.Draft,First(lights))}",$"{pro} Joy_8 {pro} Joy_7 {pro} Joy_7");
            Is(Say(map,swapped.Draft),"");Is(MapEditor.Move(map,swapped.Draft,a,b,null,true).Draft.Changes.Count,0);
            Is(string.Join(' ',MapEditor.Move(map,blank,a,b,[First(gear)],true).Steps.Select(x=>x.Id.ActionId)),$"{gear} {scoop}","the vehicle's use of the button does not meet the gear");
            var left=Done(MapEditor.Revert(map,swapped.Draft,[First(lights)]));Is(left.Changes.Count,2);Is(Held(map,left,First(lights)),pro+" Joy_8");
            Is(Done(MapEditor.Revert(map,left,[First(gear),First(scoop)])).Changes.Count,0);Is(Done(MapEditor.Move(map,Done(MapEditor.Move(map,blank,a,In(x56,"Joy_9"))),In(x56,"Joy_9"),a)).Changes.Count,0);
        });
        test("HOTAS: one spelling for one device, whatever the caller writes",()=>
        {
            var map=Map(Pair(gear,On("SAITEKX56JOYSTICK","Joy_1")),Pair(scoop));Is(Held(map,Done(MapEditor.Assign(map,blank,In(x56,"Joy_2"),scoop)),First(scoop)),"SAITEKX56JOYSTICK Joy_2");Is(MapEditor.Uses(map,blank,In(x56,"Joy_1")).Count,1);
        });
        test("HOTAS: uses are listed by mode, as they would be after the draft",()=>
        {
            var map=Map(Pair(jump,On(pro,"Joy_7")),Pair(gear,On(pro,"Joy_7")),Chorded(heat,On(pro,"Joy_9"),On(pro,"Joy_7")),Pair(scoop,On(pro,"Joy_7",1)),Pair(up,On(pro,"Joy_7")));var draft=Done(MapEditor.Clear(map,blank,[First(up)]));
            Is(string.Join(' ',MapEditor.Uses(map,draft,In(pro,"Joy_7")).Select(x=>$"{x.Mode}:{x.Id.ActionId}{(x.AsModifier?"+":"")}{(x.Changed?"*":"")}")),$"Ship:{heat}+ Ship:{gear} OnFoot:{jump}");
            Is(MapEditor.Uses(map,Done(MapEditor.Assign(map,blank,In(x56,"Joy_1"),up)),In(x56,"Joy_1")).Single().Changed,true);
        });
    }
}
