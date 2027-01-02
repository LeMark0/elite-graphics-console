using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

/// <summary>The stick and the throttle of an X52 are one device in Elite. Work on one part must not reach the other.</summary>
static partial class CockpitTests
{
    /// <summary>What is on the throttle, written down here and not asked of the table. Everything else of an X52 is on its stick.</summary>
    static bool OnLever(string device,string token)=>(device==pro?"7 8 16 17 18 19 24 25 26 27 31 32 33 34 35 36 37 38 39":"7 8 20 21 22 23 27 28 29 30 31 32 33 34").Split(' ').Select(x=>"Joy_"+x).Concat(["Joy_ZAxis","Joy_RYAxis","Joy_RXAxis","Joy_UAxis"]).Contains(token.Replace("Pos_","").Replace("Neg_",""));
    /// <summary>Every slot with its input and modifiers, for one part of the X52, by the slot's own input.</summary>
    static string Slots_(ControlMap map,string device,bool lever)=>string.Join('\n',map.Actions.SelectMany(x=>new[]{("Primary",x.Primary),("Secondary",x.Secondary),("Axis",x.Axis)}.Where(y=>y.Item2 is{Key.Length:>0} slot&&(slot.Device==device||slot.Device.StartsWith('\u0001'))&&OnLever(device,slot.Key)==lever).Select(y=>$"{x.Id}.{y.Item1} {y.Item2!.Device}#{y.Item2.DeviceIndex} {y.Item2.Key} [{string.Join(',',y.Item2.Modifiers.Select(z=>z.Device+"#"+z.DeviceIndex+" "+z.Key))}] {y.Item2.Hold}")).Order(StringComparer.Ordinal));

    static void HotasParts(Action<string,Action> test)
    {
        const string target="SelectTarget",boost="UseBoostJuice",pips="ResetPowerDistribution",limit="ToggleButtonUpInput",lateral="LateralThrustRaw";
        // The number of the clutch differs, and so do those of both hats. Every number above 15 means something else on the other model.
        static (string Clutch,string LeverHat,string StickHat) Numbers(string device)=>device==pro?("Joy_31","Joy_24","Joy_20"):("Joy_30","Joy_20","Joy_16");
        string Body(string device)
        {
            var (clutch,leverHat,stickHat)=Numbers(device);return Pair(fire,On(device,"Joy_1",0),On(device,"Joy_15",0))+Pair(target,On(device,"Joy_3",0))+Pair(heat,On(device,"Joy_7",0))+Chorded(scoop,On(device,"Joy_3",0),On(device,clutch,0))+Chorded(gear,On(device,"Joy_8",0),On(device,"Joy_6",0))
                +AxisOf(roll,On(device,"Joy_XAxis",0),"1","0.05")+AxisOf(throttle,On(device,"Joy_ZAxis",0))+Pair(boost,On(device,stickHat,0))+Pair(pips,On(device,leverHat,0),On(device,"Joy_POV1Up",0))+Pair(limit,On(device,"Pos_Joy_RYAxis",0),On(device,"Joy_9",0))+AxisOf(lateral)+Pair("Pause")+Pair(next);
        }
        test("HOTAS parts: work on the stick of an X52 leaves every slot of its throttle, and the other way round, on both models",()=>
        {
            foreach(var (name,model) in new[]{(pro,InputDevices.X52ProThrottle),(x52,InputDevices.X52Throttle)})
            {
                var map=Map(Body(name));var (clutch,leverHat,stickHat)=Numbers(name);InputRef My(string token)=>In(name,token,0);var choice=InputDevices.Match(map,[oldId,proId],null);Is(choice.Key,new DeviceKey(name,0),"one device");
                var (levers,sticks)=(Slots_(map,name,true),Slots_(map,name,false));Is(levers.Split('\n').Length,5);Is(sticks.Split('\n').Length,8);
                // Each of these is one piece of work. The part it is not about stays as it was, slot by slot, modifiers included.
                void Only(bool lever,string what,Edit edit){True(edit.Problem==EditProblem.None&&edit.Steps.Count>0,$"{name} {what} {edit.Problem}");var after=MapEditor.After(map,edit.Draft);Is(Slots_(after,name,!lever),lever?sticks:levers,$"{name} {what}");True(Slots_(after,name,lever)!=(lever?levers:sticks),what+" did nothing");}
                Only(false,"assign",MapEditor.Assign(map,blank,My("Joy_4"),next));Only(false,"replace",MapEditor.Assign(map,blank,My("Joy_2"),target,SlotKind.Primary));Only(false,"assign an axis",MapEditor.Assign(map,blank,My("Joy_RZAxis"),lateral));Only(false,"move a button",MapEditor.Move(map,blank,My("Joy_3"),My("Joy_5")));Only(false,"move a hat",MapEditor.Move(map,blank,My(stickHat),My("Joy_10")));Only(false,"move an axis",MapEditor.Move(map,blank,My("Joy_XAxis"),My("Joy_YAxis")));Only(false,"swap",MapEditor.Move(map,blank,My("Joy_1"),My("Joy_9"),null,true));Only(false,"clear",MapEditor.Clear(map,blank,[First(fire),Second(limit),Second(pips)]));
                Only(true,"assign",MapEditor.Assign(map,blank,My("Joy_32"),next));Only(true,"replace",MapEditor.Assign(map,blank,My("Joy_32"),heat,SlotKind.Primary));Only(true,"move a button",MapEditor.Move(map,blank,My("Joy_7"),My("Joy_33")));Only(true,"move a hat",MapEditor.Move(map,blank,My(leverHat),My("Joy_34")));Only(true,"move an axis",MapEditor.Move(map,blank,My("Joy_ZAxis"),My("Joy_UAxis")));Only(true,"swap",MapEditor.Move(map,blank,My("Joy_8"),My("Joy_7"),null,true));Only(true,"clear",MapEditor.Clear(map,blank,[First(heat),AxisSlot(throttle)]));
                // Taking the changes of one part back leaves those of the other.
                var both=Done(MapEditor.Assign(map,Done(MapEditor.Assign(map,blank,My("Joy_4"),next)),My("Joy_32"),"Pause"));var less=MapEditor.After(map,Done(MapEditor.Revert(map,both,[First(next)])));Is(Slots_(less,name,false),sticks);True(Slots_(less,name,true).Contains("Pause.Primary"));
            }
        });
        test("HOTAS parts: a stick button held with a throttle button goes alone and keeps it",()=>
        {
            foreach(var name in new[]{pro,x52})
            {
                var map=Map(Body(name));var clutch=Numbers(name).Clutch;var levers=Slots_(map,name,true);var key=new BindingKey(name,0,clutch);string Chord(MapDraft draft)=>MapEditor.After(map,draft).Action(scoop)!.Primary is var x?$"{x!.Device} {x.Key} with {string.Join(',',x.Modifiers.Select(y=>y.Device+" "+y.Key))}":"";
                var own=Done(MapEditor.Move(map,blank,In(name,"Joy_3",0),In(name,"Joy_5",0)));Is(Chord(own),$"{name} Joy_5 with {name} {clutch}");var away=Done(MapEditor.Move(map,blank,In(name,"Joy_3",0),In(x56,"Joy_2")));Is(Chord(away),$"{x56} Joy_2 with {name} {clutch}");
                foreach(var draft in new[]{own,away}){Is(Slots_(MapEditor.After(map,draft),name,true),levers);Is(draft.Changes.Single(x=>x.Id==First(scoop)).Moved,null);Is(draft.Changes.Single(x=>x.Id==First(scoop)).After.Modifiers.Single(),key);}
                // The other way: the throttle button that is held moves, the stick button stays. And a stick button held for the throttle's.
                Is(Chord(Done(MapEditor.Move(map,blank,In(name,clutch,0),In(name,"Joy_32",0)))),$"{name} Joy_3 with {name} Joy_32");var gearSlot=MapEditor.After(map,Done(MapEditor.Move(map,blank,In(name,"Joy_6",0),In(x56,"Joy_6")))).Action(gear)!.Primary!;Is($"{gearSlot.Device} {gearSlot.Key} {gearSlot.Modifiers.Single().Device}",$"{name} Joy_8 {x56}");
            }
        });
        test("HOTAS parts: the old stick goes to an X56 in one batch, offer by offer as before, and the throttle does not notice",()=>
        {
            foreach(var (name,model) in new[]{(pro,proId),(x52,oldId)})
            {
                var map=Map(Body(name));var offers=MapEditor.Offers(map,blank,InputDevices.Find(model)!,new(name,0),InputDevices.X56Stick,new(x56,null));
                // The pinky of the X52 is a modifier here. Its second stage, its rockers and its own hat have no counterpart.
                Is(string.Join(' ',offers.Select(x=>x.FromInput+">"+x.ToInput)),"S.TRIGGER>TRIGGER S.A>A S.LEVER>LEVER S.POV.UP>POV.UP S.STICK.X>STICK.X",name);
                var draft=offers.Aggregate(new MapDraft{Preset="Pilot"},(x,offer)=>Done(MapEditor.Move(map,x,offer.From,offer.To,offer.Slots)));var after=MapEditor.After(map,draft);
                // The one chord of the throttle that holds the pinky goes along with it, in its modifier alone.
                static string Mains(string all)=>string.Join('\n',all.Split('\n').Select(x=>x.Split('[')[0]));Is(Mains(Slots_(after,name,true)),Mains(Slots_(map,name,true)));Is(string.Join('\n',Slots_(after,name,true).Split('\n').Where(x=>!x.StartsWith(gear))),string.Join('\n',Slots_(map,name,true).Split('\n').Where(x=>!x.StartsWith(gear))));
                Is(string.Join(' ',Slots_(after,name,false).Split('\n').Select(x=>x.Split(' ')[0]).Order(StringComparer.Ordinal)),string.Join(' ',new[]{fire+".Secondary",boost+".Primary",limit+".Secondary"}.Order(StringComparer.Ordinal)),"what has no counterpart stays on the old stick");Is(Slots_(after,x56,false).Split('\n').Length,5);
                var partly=Done(MapEditor.Move(map,blank,offers[0].From,offers[0].To,offers[0].Slots));Is(Slots_(MapEditor.After(map,partly),name,true),Slots_(map,name,true));
            }
        });
        test("HOTAS parts: one history for both, and what was stored before the stick was drawn reads as it was",()=>
        {
            foreach(var (name,model) in new[]{(pro,proId),(x52,oldId)})
            {
                // Written by hand in the form the store has had since planned devices.
                const string id="0123456789abcdef0123456789abcdef";var root=Folder();string Slot_(string device,string index,string key)=>$$"""{"Device":"{{device}}","DeviceIndex":{{index}},"Key":"{{key}}","Modifiers":[],"Hold":false}""";var free=Slot_("{NoDevice}","null","");string Draft(params (string Action,string Device,string Index,string Key)[] all)=>"{\"Preset\":\"Pilot\",\"Changes\":["+string.Join(',',all.Select(x=>$$"""{"Id":{"ActionId":"{{x.Action}}","Slot":"Primary"},"Before":{{free}},"After":{{Slot_(x.Device,x.Index,x.Key)}}}"""))+"]}";
                var planned="\\u0001planned:"+model;var all=Draft((fire,name,"0","Joy_10"),(heat,name,"0","Joy_7"),(next,planned,"null","Joy_12"));var inputs=(name==pro?InputDevices.X52ProThrottle:InputDevices.X52Throttle).Inputs;
                // Every control of the table, on its own token, as an input the pilot placed.
                var placed="["+string.Join(',',inputs.Select(x=>$$"""{"DeviceId":"{{model}}","Token":"{{x.Token}}","InputId":"{{x.Id}}"}"""))+"]";void Put(string file,string value){Directory.CreateDirectory(Path.GetDirectoryName(file)!);File.WriteAllText(file,"{\"Schema\":1,\"Value\":"+value+"}");}
                Put(At(root,"hotas.json"),$$"""{"Revision":4,"Setups":[{"Id":"{{id}}","Preset":"Pilot","Name":"","Draft":{{all}},"RemovedAt":null,"Versions":1,"Unpublished":[]}],"Active":{"Pilot":"{{id}}"},"Placed":{{placed}},"Picked":{"{{model}}":{"Device":"{{name}}","Index":0} },"X52Model":"{{model}}"}""");
                Put(At(root,"history",id,"1.json"),$$"""{"Info":{"Number":1,"At":"2027-01-01T12:00:00+00:00","Name":"old","Origin":"Saved","From":null,"FromName":""},"Draft":{{all}},"Placed":{{placed}}}""");
                var whole=Whole(root);var store=new CockpitStore(root);Is(store.Unreadable.Count,0);var now=store.Hotas;Is(now.Placed.Count,inputs.Count);Is(now.X52Model,model);Is(now.Picked[model],new DeviceKey(name,0));Is(string.Join(' ',now.Draft("Pilot").Changes.Select(x=>x.Id.ActionId+":"+x.After.Key)),$"{next}:Joy_12 {heat}:Joy_7 {fire}:Joy_10");Is(store.HotasVersions(id).Single().Draft,now.Draft("Pilot"));Is(Whole(root),whole,"reading writes nothing");
                var device=InputDevices.With(InputDevices.Find(model)!,now.Placed);True(device.Inputs.Count==inputs.Count&&device.Inputs.All(x=>x.Certainty==Certainty.Confirmed));Is(device.ByToken("Joy_10")!.Id+" "+device.ByToken("Joy_12")!.Label,"S.T1.DOWN T4");
                // An edit of each part, then the old version again: both parts are back, in one step of one history.
                var map=Map(Pair(fire),Pair(heat),Pair(next),Pair("Pause"));var draft=Done(MapEditor.Clear(map,Done(MapEditor.Assign(map,now.Draft("Pilot"),In(name,"Joy_2",0),"Pause")),[First(heat)]));now=store.KeepVersion(now.With(draft),id,"both",VersionOrigin.Saved);Is(now.Draft("Pilot").Changes.Count,3);now=store.RestoreVersion(now,id,1);Is(Tell(store.HotasVersions(id)),"3Restored<1 2Saved 1Saved");Is(now.Draft("Pilot"),store.HotasVersions(id)[2].Draft);
            }
        });
        test("HOTAS parts: a planned X52 is one plan, and its stick and throttle take the name together",()=>
        {
            foreach(var (name,model,clutch) in new[]{(pro,proId,"Joy_31"),(x52,oldId,"Joy_30")})
            {
                var bare=Ready(Map(new Elite().Start("Pilot").Own("Pilot.4.2.binds",Preset("Pilot",Pair(fire)+Pair(heat)+Pair(next)+Chorded(toggle,On(pad,"Joy_9"),On(pad,"Joy_5"))))));var draft=new[]{("Joy_1",fire),("Joy_9",next),("Joy_7",heat)}.Aggregate(new MapDraft{Preset="Pilot"},(x,y)=>Done(MapEditor.Assign(bare,x,Plan(model,y.Item1),y.Item2)));draft=Done(MapEditor.Move(bare,Done(MapEditor.Move(bare,draft,In(pad,"Joy_9"),Plan(model,"Joy_3"))),In(pad,"Joy_5"),Plan(model,clutch)));
                // Placing a control of the stick moves nothing of the throttle, also when it takes a number the table gives to the throttle.
                var memory=new HotasMemory().With(draft).With(new PlacedInput(model,"Joy_40","S.T1.UP"));string Keys(MapDraft x)=>string.Join(' ',x.Changes.Select(y=>y.Id.ActionId+":"+string.Join('+',y.After.Modifiers.Select(z=>z.Key).Append(y.After.Key))));
                Is(Keys(memory.Draft("Pilot")),$"{next}:Joy_40 {heat}:Joy_7 {toggle}:{clutch}+Joy_3 {fire}:Joy_1");
                foreach(var use in new[]{"Joy_2","Joy_8"}){var map=Map(Pair(fire),Pair(heat),Pair(next),Chorded(toggle,On(pad,"Joy_9"),On(pad,"Joy_5")),Pair("Pause",On(name,use,0)));var ready=Settled(map,memory.Draft("Pilot"),stickId,model);Is(Names(ready),name+"#0","whichever part Elite named it by");Is(Keys(ready),Keys(memory.Draft("Pilot")));Is(Say(map,ready),"");}
            }
        });
    }
}
