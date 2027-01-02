using System.Text;
using System.Text.RegularExpressions;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

/// <summary>Layouts made before a controller was ever connected. The names that turn up later are written into made-up presets by hand.</summary>
static partial class CockpitTests
{
    const string stickId="x56-stick",proId="x52pro-throttle",oldId="x52-throttle",pad="SomePad";
    static InputRef Plan(string model,string token)=>new(DeviceKey.Planned(model),token);
    /// <summary>Model and token of every wish, modifiers first. A real device is told by its name here, not by the app.</summary>
    static string Wishes(MapDraft draft)=>string.Join('\n',draft.Changes.Select(x=>$"{x.Id.ActionId}.{x.Id.Slot} "+(x.After.IsEmpty?"-":string.Join('+',x.After.Modifiers.Append(new(x.After.Device,x.After.DeviceIndex,x.After.Key)).Select(y=>Model(y.Device)+" "+y.Key)))));
    static string Model(string device)=>device.StartsWith("\u0001planned:")?device[9..]:device switch{x56 or "07382221"=>stickId,pro or "06A30762"=>proId,x52 or "06A30255" or "06A3075C"=>oldId,_=>device};
    static string Names(MapDraft draft)=>string.Join(' ',draft.Changes.Where(x=>!x.After.IsEmpty).SelectMany(x=>x.After.Modifiers.Append(new(x.After.Device,x.After.DeviceIndex,x.After.Key))).Select(x=>(x.Device.StartsWith('\u0001')?"planned:"+Model(x.Device):x.Device)+(x.DeviceIndex is {} i?"#"+i:"")).Distinct().Order(StringComparer.Ordinal));

    // No controller of the catalogue, no device list. One chord on a pad that the plan takes over.
    const string throttle="ThrottleAxis",toggle="PlayerHUDModeToggle",next="CycleFireGroupNext";
    static string Bare(string extra="")=>Pair(fire)+Pair(gear,Keyboard("Key_L"))+Pair(scoop)+Pair(heat)+Pair(up)+Chorded(toggle,On(pad,"Joy_9"),On(pad,"Joy_5"))+Pair(next,On(pad,"Joy_2"))+AxisOf(yaw)+AxisOf(throttle)+Pair("Pause")+extra;
    static MapDraft Planned(ControlMap map,string lever,string clutch)
    {
        var draft=new MapDraft{Preset=map.PresetName};foreach(var (input,action,slot) in new[]{(Plan(stickId,"Joy_1"),fire,(SlotKind?)null),(Plan(stickId,"Joy_POV1Up"),up,null),(Plan(stickId,"Joy_RZAxis"),yaw,null),(Plan(stickId,"Neg_Joy_RYAxis"),heat,null),(Plan(lever,"Joy_7"),scoop,null),(Plan(lever,"Joy_ZAxis"),throttle,null),(Plan(lever,"Pos_Joy_RYAxis"),heat,SlotKind.Secondary),(Plan(lever,"Joy_8"),gear,SlotKind.Primary)})draft=Done(MapEditor.Assign(map,draft,input,action,slot));
        draft=Done(MapEditor.Move(map,draft,In(pad,"Joy_9"),Plan(stickId,"Joy_2")));draft=Done(MapEditor.Move(map,draft,In(pad,"Joy_5"),Plan(lever,clutch)));return Done(MapEditor.Clear(map,draft,[First(next)]));
    }
    static MapDraft Settled(ControlMap map,MapDraft draft,params string[] models)=>models.Aggregate(draft,(x,model)=>InputDevices.Identify(map,x,[model],null) is{Planned:false,Key:{} key}?MapEditor.Settle(map,x,model,key,[]):x);

    /// <summary>Which controller of this preset each model is, as a page finds it.</summary>
    static Dictionary<string,DeviceKey?> Who(ControlMap map,params DeviceKey[] picked)=>InputDevices.All.ToDictionary(x=>x.Id,x=>InputDevices.Identify(map,new(),[x.Id],picked.FirstOrDefault(y=>Model(y.Device)==x.Id)).Key);
    static string Behind(IEnumerable<(SlotId Id,CarryLeft Why)> left)=>string.Join(' ',left.Select(x=>$"{x.Id.ActionId}.{x.Id.Slot}:{x.Why}"));

    static void HotasPlans(Action<string,Action> test)
    {
        test("HOTAS plan: both controllers are set up before either is there, and each layout takes its own names when they come",()=>
        {
            foreach(var (lever,name,clutch) in new[]{(proId,pro,"Joy_31"),(oldId,x52,"Joy_30")})foreach(var stickFirst in new[]{false,true})foreach(var first in new int?[]{null,0,2})
            {
                var index=first;var where=$"{lever} {stickFirst} {first}";var elite=new Elite().Start("Pilot");ControlMap At(string extra){elite.Own("Pilot.4.2.binds",Preset("Pilot",Bare(extra)));return Ready(Map(elite));}var map=At("");Is(map.Devices.Count(x=>x.InputDeviceId!=null),0);
                foreach(var model in new[]{stickId,lever}){var choice=InputDevices.Identify(map,new(),[model],null);Is(choice.Key,DeviceKey.Planned(model));True(choice is{Planned:true,Assumed:true,Match:DeviceMatch.None,Candidates.Count:0});}
                var draft=Planned(map,lever,clutch);var wishes=Wishes(draft);
                Is(wishes,string.Join('\n',new[]{$"{next}.Primary -",$"{heat}.Primary {stickId} Neg_Joy_RYAxis",$"{heat}.Secondary {lever} Pos_Joy_RYAxis",$"{gear}.Primary {lever} Joy_8",$"{toggle}.Primary {lever} {clutch}+{stickId} Joy_2",$"{fire}.Primary {stickId} Joy_1",$"{throttle}.Axis {lever} Joy_ZAxis",$"{scoop}.Primary {lever} Joy_7",$"{up}.Primary {stickId} Joy_POV1Up",$"{yaw}.Axis {stickId} Joy_RZAxis"}.Order(StringComparer.Ordinal)),"as it was planned");
                // A second use of one planned input is a clash like any other, and the two models never meet.
                var clash=MapCheck.Check(map,Done(MapEditor.Assign(map,draft,Plan(stickId,"Joy_1"),"Pause")),[]).Where(x=>x.Kind==FindingKind.Clash).Single();True(clash.Blocks&&clash.Fixes.Count>0);Is(MapCheck.Check(map,Done(MapEditor.Assign(map,draft,Plan(stickId,"Joy_7"),"Pause")),[]).Count(x=>x.Kind==FindingKind.Clash),0);
                var said=MapCheck.Check(map,draft,[]);True(said.All(x=>!x.Blocks),"it can be kept");Is(said.Count(x=>x.Kind==FindingKind.DevicePlanned),2,"one for each");
                var root=Folder();var store=new CockpitStore(root);var memory=store.SaveHotas(store.Hotas.With(draft));memory=store.KeepVersion(memory,memory.Setup("Pilot").Id,"before",VersionOrigin.Saved);store=new(root);Is(store.Unreadable.Count,0);Is(store.Hotas.Draft("Pilot"),draft);draft=store.Hotas.Draft("Pilot");
                // One of them is used once in Elite, for something else, and then the other one.
                string One(bool isStick)=>isStick?Pair("UI_Down",On(x56,"Joy_12",index)):Pair("UI_Left",On(name,"Joy_9",index));string Real(bool isStick)=>(isStick?x56:name)+(index is {} i?"#"+i:"");string Still(bool isStick)=>"planned:"+(isStick?stickId:lever);
                map=At(One(stickFirst));var half=Settled(map,draft,stickId,lever);Is(Wishes(half),wishes,where);Is(Names(half),string.Join(' ',new[]{Real(stickFirst),Still(!stickFirst)}.Order(StringComparer.Ordinal)),where);Is(Settled(map,half,lever,stickId),half,"twice is the same");Is(half.Changes.Select(x=>x.Before).SequenceEqual(draft.Changes.Select(x=>x.Before)),true);
                Is(MapCheck.Check(map,half,[]).Count(x=>x.Kind==FindingKind.DevicePlanned),1);True(MapCheck.Check(map,half,[]).All(x=>!x.Blocks));
                map=At(One(stickFirst)+One(!stickFirst));foreach(var from in new[]{half,draft,store.Hotas.Draft("Pilot")}){var whole=Settled(map,from,stickId,lever);Is(Wishes(whole),wishes,where);Is(Names(whole),string.Join(' ',new[]{Real(true),Real(false)}.Order(StringComparer.Ordinal)),where);Is(Say(map,whole),$"LastWay {next}*",where);}
                var ready=Settled(map,draft,stickId,lever);Is(ready.Changes.Single(x=>x.Id==First(toggle)).Moved!.Single(),new ModifierMove(new(pad,null,"Joy_5"),new(name,index,clutch)),"the modifier keeps its element");
                // Elite forgets both again. The draft still knows them, and can still be edited.
                store.SaveHotas(store.Hotas.With(ready));map=At("");draft=new CockpitStore(root).Hotas.Draft("Pilot");Is(draft,ready);foreach(var (model,key) in new[]{(stickId,new DeviceKey(x56,index)),(lever,new(name,index))})True(InputDevices.Identify(map,draft,[model],null) is{Planned:false,Assumed:true} known&&known.Key==key,where);
                Is(Settled(map,draft,stickId,lever),draft);True(MapCheck.Check(map,draft,[]).All(x=>!x.Blocks));Is(MapCheck.Check(map,draft,[]).Count(x=>x.Kind==FindingKind.DeviceNotListed),2);var more=Done(MapEditor.Assign(map,draft,new(new(x56,index),"Joy_4"),"Pause"));Is(more.Changes.Count,draft.Changes.Count+1);
                // They come back under another number. Nobody knows whether these are the same two, so nothing moves before the pilot says so, except where no number was known.
                var open=index==null;index=index==2?0:2;map=At(One(true)+One(false));var back=Settled(map,more,stickId,lever);Is(Wishes(back),Wishes(more));
                if(!open)
                {
                    Is(back,more,where);foreach(var left in new[]{2,1}){var waits=MapCheck.Check(map,back,[]).Where(x=>x.Kind==FindingKind.DeviceElsewhere).ToArray();Is(waits.Length,left);True(waits.All(x=>!x.Blocks&&x.Fixes.Single().Kind==FixKind.UseNamed));back=Done(MapCheck.Apply(map,back,waits[0],waits[0].Fixes[0]));Is(Wishes(back),Wishes(more));}
                }
                Is(Names(back),string.Join(' ',new[]{Real(true),Real(false)}.Order(StringComparer.Ordinal)),where);True(MapCheck.Check(map,back,[]).All(x=>x.Kind==FindingKind.LastWay));
            }
        });
        test("HOTAS plan: nothing is written before the devices have names, and then the whole plan is",()=>
        {
            var hangar=new Hangar(Bare());var map=MapOf(hangar);var draft=Planned(map,proId,"Joy_31");var all=hangar.Everything;var plan=hangar.Setup.PlanMap(map,draft,[],"Panel");Is(plan.Problem,SetupProblem.DevicePlanned);Is(plan.Changes,draft.Changes);Is(plan.Findings.Count(x=>x.Kind==FindingKind.DevicePlanned),2);
            // One of ten is enough, also as a modifier, also when the preset moved on below it.
            foreach(var one in draft.Changes.Where(x=>!x.After.IsEmpty)){Is(hangar.Setup.PlanMap(map,draft with{Changes=[one,..draft.Changes.Where(x=>x.After.IsEmpty)]},[],"Panel").Problem,SetupProblem.DevicePlanned);Is(hangar.Setup.PlanMap(map,draft with{Changes=[one with{Before=new("Keyboard",null,"Key_Q",[])}]},[],"Panel").Problem,SetupProblem.DevicePlanned);}
            var held=new SlotChange(First(scoop),BindingSlot.Empty,new("Keyboard",null,"Key_Q",[new(DeviceKey.Planned(stickId).Device,null,"Joy_2")]));Is(hangar.Setup.PlanMap(map,new(){Preset="Pilot",Changes=[held]},[],"Panel").Problem,SetupProblem.DevicePlanned);Is(hangar.Everything,all);
            WindowsOnly();foreach(var problem in new[]{SetupProblem.DevicePlanned,SetupProblem.None})Is(hangar.Refused(()=>hangar.Setup.WriteMap(plan with{Problem=problem,Findings=[]})),SetupProblem.DevicePlanned);Is(hangar.Everything,all);
            // The names come from the preset, for the stick, and from Elite's own list, for the throttle.
            hangar.Put("Pilot.4.2.binds",Preset("Pilot",Bare(Pair("UI_Down",On(x56,"Joy_12",0)))));map=MapOf(hangar);var half=Settled(map,draft,stickId,proId);Is(hangar.Setup.PlanMap(map,half,[],"Panel").Problem,SetupProblem.DevicePlanned);
            hangar=Joined(Bare(Pair("UI_Down",On(x56,"Joy_12",0))));map=MapOf(hangar);var ready=Settled(map,draft,stickId,proId);plan=hangar.Setup.PlanMap(map,ready,[],"Panel");Is(plan.Problem,SetupProblem.None,string.Join("; ",plan.Findings.Select(Say)));hangar.Setup.WriteMap(plan);var made=hangar.Text("Panel.4.2.binds");True(!made.Contains("planned"));
            foreach(var (action,side,raw) in new[]{(fire,"Primary",x56+"0 Joy_1"),(up,"Primary",x56+"0 Joy_POV1Up"),(yaw,"Binding",x56+"0 Joy_RZAxis"),(heat,"Primary",x56+"0 Neg_Joy_RYAxis"),(heat,"Secondary",pro+" Pos_Joy_RYAxis"),(scoop,"Primary",pro+" Joy_7"),(throttle,"Binding",pro+" Joy_ZAxis"),(gear,"Primary",pro+" Joy_8"),(toggle,"Primary",x56+"0 Joy_2"),(next,"Primary","{NoDevice} ")})Is(Raw(made,action,side),raw);
            True(made.Contains($"<Modifier Device=\"{pro}\" Key=\"Joy_31\" />"));
            // Without a name in Elite's list the names in the draft are not enough.
            File.Delete(Path.Combine(hangar.Game,"ControlSchemes","DeviceMappings.xml"));Is(hangar.Setup.PlanMap(MapOf(hangar),ready,[],"Other").Problem,SetupProblem.DeviceNotListed);
        });
        test("HOTAS plan: of two sticks of one kind neither is taken until the pilot picks one",()=>
        {
            string[] ids=[stickId];var map=Map(Pair(fire),Pair(scoop),Pair(gear,On(x56,"Joy_3",0)),Pair(heat,On(x56,"Joy_3",1)));var draft=new[]{("Joy_1",fire),("Joy_2",scoop)}.Aggregate(new MapDraft{Preset="Pilot"},(x,y)=>Done(MapEditor.Assign(map,x,Plan(stickId,y.Item1),y.Item2)));
            True(InputDevices.Identify(map,draft,ids,null) is{Match:DeviceMatch.Several,Key:null,Planned:false,Candidates.Count:2});Is(Settled(map,draft,stickId),draft);Is(InputDevices.Identify(map,draft,ids,new(x56,1)).Key,new DeviceKey(x56,1));
            Is(Say(map,Done(MapEditor.Assign(map,new(){Preset="Pilot"},Plan(stickId,"Joy_3"),fire))),$"Clash? {fire}.Primary* {heat}.Primary; Clash? {fire}.Primary* {gear}.Primary; DevicePlanned {fire}.Primary*","it may be either of them");var raw=Map(Pair(fire),Pair(scoop),Pair(gear,On("07382221","Joy_3")));Is(Say(raw,Done(MapEditor.Assign(raw,new(){Preset="Pilot"},Plan(stickId,"Joy_3"),fire))),$"Clash? {fire}.Primary* {gear}.Primary; DevicePlanned {fire}.Primary*","also under its raw ID");
            var empty=Map(Pair(fire),Pair(scoop));Is(Say(empty,Done(MapEditor.Assign(empty,Done(MapEditor.Assign(empty,new(){Preset="Pilot"},Plan(stickId,"Joy_1"),fire)),In(x56,"Joy_2"),scoop))),$"DevicePlanned {fire}.Primary*","nothing else keeps it from being kept");
            var second=MapEditor.Settle(map,draft,stickId,new(x56,1),[]);Is(Names(second),x56+"#1");Is(MapEditor.Settle(map,second,stickId,new(x56,0),[]),second,"a change for the other one is its own");
            // Changes for both, and then only one is named: the other one's stay with their number.
            var both=Done(MapEditor.Assign(map,MapEditor.Settle(map,Done(MapEditor.Assign(map,new(){Preset="Pilot"},Plan(stickId,"Joy_1"),fire)),stickId,new(x56,0),[]),new(new(x56,1),"Joy_2"),scoop));var less=Map(Pair(fire),Pair(scoop),Pair(gear,On(x56,"Joy_3",0)),Pair(heat));Is(MapEditor.Settle(less,both,stickId,new(x56,0),[]),both);True(MapCheck.Check(less,both,[]).Single(x=>x.Kind==FindingKind.DeviceElsewhere) is{Blocks:false,StopsCopy:true},"and it is said");
            Is(MapEditor.Settle(less,second,stickId,new(x56,0),[]),second,"alone as well: either stick may have gone");var three=Map(Pair(fire),Pair(scoop),Pair(gear,On(x56,"Joy_3",2)),Pair(heat));Is(MapEditor.Settle(three,both,stickId,new(x56,2),[]),both,"two that differ are not made one");
            // A name without a number, beside one with a number, leaves nothing open.
            var loose=MapEditor.Settle(map,draft,stickId,new(x56,null),[]);Is(Names(MapEditor.Settle(less,loose,stickId,new(x56,0),[])),x56+"#0");Is(MapEditor.Settle(Map(Pair(fire),Pair(scoop),Pair(gear,On("07382221","Joy_3"))),loose,stickId,new("07382221",null),[]),loose,"another name stays");
        });
        test("HOTAS plan: one X52 is not taken for the other, and both can be planned",()=>
        {
            var map=Map(Pair(fire),Pair(scoop),Pair(gear,On(pro,"Joy_7",0)),Pair(heat));var draft=Done(MapEditor.Assign(map,Done(MapEditor.Assign(map,new(){Preset="Pilot"},Plan(oldId,"Joy_30"),fire)),Plan(proId,"Joy_31"),scoop));
            var found=InputDevices.Identify(map,draft,[oldId,proId],null);Is(found.Key,new DeviceKey(pro,0));var mixed=MapEditor.Settle(map,draft,proId,found.Key!,[]);Is(Wishes(mixed),Wishes(draft));Is(Names(mixed),$"{pro}#0 planned:{oldId}");Is(MapEditor.Settle(map,draft,oldId,found.Key!,[]),draft,"the key is not one of this model");
            Is(Names(Settled(map,draft,oldId,proId)),$"{x52} {pro}#0","the list has a name for the other one");True(MapCheck.Check(map,mixed,[]).All(x=>x.Kind is FindingKind.DevicePlanned));
            // Without the model nobody knows which of the two is planned.
            var bare=Ready(Map(new Elite().Start("Pilot").Own("Pilot.4.2.binds",Preset("Pilot",Pair(fire)+Pair(scoop)))));True(InputDevices.Identify(bare,new(),[oldId,proId],null) is{Match:DeviceMatch.None,Key:null,Planned:false,Assumed:false});True(InputDevices.Identify(bare,new(),["nope"],null).Key==null);
            var one=Done(MapEditor.Assign(bare,new(){Preset="Pilot"},new(new(x52,1),"Joy_7"),fire));Is(InputDevices.Identify(bare,one,[oldId,proId],null).Key,new DeviceKey(x52,1),"the draft knows it");Is(InputDevices.Identify(bare,one,[proId],null).Key,DeviceKey.Planned(proId));
        });
        test("HOTAS plan: a preset that cannot be read is no missing device, and a slot that changed meanwhile is not overwritten",()=>
        {
            foreach(var gone in new[]{new Elite(),new Elite().Start("Pilot"),new Elite().Start("Pilot").Own("Pilot.4.2.binds","<Root")}){var none=Map(gone);True(none.State!=ReadState.Ready);True(InputDevices.Identify(none,new(),[stickId],null) is{Match:DeviceMatch.None,Key:null,Planned:false});Is(MapEditor.Assign(none,new(),Plan(stickId,"Joy_1"),fire).Problem,EditProblem.NotEditable);}
            var elite=new Elite().Start("Pilot");ControlMap At(string body){elite.Own("Pilot.4.2.binds",Preset("Pilot",body));return Ready(Map(elite));}var map=At(Pair(fire)+Pair(scoop)+Pair(gear));var draft=Done(MapEditor.Assign(map,Done(MapEditor.Assign(map,Done(MapEditor.Assign(map,new(){Preset="Pilot"},Plan(stickId,"Joy_1"),fire)),Plan(stickId,"Joy_2"),scoop)),Plan(stickId,"Joy_3"),gear));
            // The pilot bound one of them in Elite just as planned, and another one in another way.
            map=At(Pair(fire,On(x56,"Joy_1",0))+Pair(scoop,Keyboard("Key_Home"))+Pair(gear));var now=Settled(map,draft,stickId);Is(now.Changes.Count,3);Is(Say(map,now),$"Stale! {scoop}.Primary*");Is(string.Join(' ',MapEditor.Open(map,now).Changes.Select(x=>x.Id.ActionId)),$"{gear} {scoop}","the first one is done");Is(Held(map,now,First(scoop)),"Keyboard Key_Home");
        });
        test("HOTAS plan: a planned control keeps its action when the pilot finds its real number, in every setup and version",()=>
        {
            var map=Map(Pair(fire),Pair(scoop),Pair(gear),Pair(heat),AxisOf(throttle),Pair("Pause"));string Places(HotasMemory all,MapDraft draft)
            {
                // Which control each wish stands on, told by the page's own table.
                return string.Join(' ',draft.Changes.Select(x=>x.Id.ActionId+":"+(Regex.Replace(x.After.Key,"^(Pos|Neg)_","") is var token&&x.After.Device.StartsWith('\u0001')?InputDevices.Meant(InputDevices.X52ProThrottle,all.Placed,token)?.Id:x.After.Device+token)));
            }
            var root=Folder();var store=new CockpitStore(root);var draft=new[]{("Joy_33",fire),("Joy_34",scoop),("Joy_35",gear),("Joy_ZAxis",throttle)}.Aggregate(new MapDraft{Preset="Pilot"},(x,y)=>Done(MapEditor.Assign(map,x,Plan(proId,y.Item1),y.Item2)));draft=Done(MapEditor.Assign(map,draft,Plan(proId,"Pos_Joy_ZAxis"),heat));draft=Done(MapEditor.Assign(map,draft,new(new(pro,0),"Joy_33"),"Pause"));
            var now=store.SaveHotas(store.Hotas.With(draft));var id=now.Setup("Pilot").Id;now=store.KeepVersion(now,id,"",VersionOrigin.Saved);now=store.ForkVersion(now,id,1,"Other");now=store.SaveHotas(now.Use(id));const string all=$"{fire}:MFD.START {scoop}:MFD.RESET";
            string Tokens_(MapDraft x)=>string.Join(' ',x.Changes.Select(y=>y.After.Key));string Of(string action,MapDraft x)=>x.Changes.Single(y=>y.Id.ActionId==action).After.Key;Is(Places(now,now.Draft("Pilot")),$"{heat}:THROTTLE {gear}:MFD.PGUP Pause:{pro}Joy_33 {fire}:MFD.START {throttle}:THROTTLE {scoop}:MFD.RESET");
            // Start is really 34, which the table gives to Reset. Reset has no known number now, and its action stays apart.
            now=store.SaveHotas(now.With(new PlacedInput(proId,"Joy_34","MFD.START")));var mine=now.Draft("Pilot");Is(Of(fire,mine),"Joy_34");Is(Of(scoop,mine),"?MFD.RESET");Is(mine.Changes.Single(x=>x.Id.ActionId==scoop).After.Label,"X52 Pro Reset");Is(Of("Pause",mine),"Joy_33","a signal of a real device stays one");Is(Names(mine),$"{pro}#0 planned:{proId}");
            // Reset is found too, on 40, and Page up on 33.
            now=store.SaveHotas(now.With(new PlacedInput(proId,"Joy_40","MFD.RESET")));now=store.SaveHotas(now.With(new PlacedInput(proId,"Joy_33","MFD.PGUP")));now=store.SaveHotas(now.With(new PlacedInput(proId,"Joy_RZAxis","THROTTLE")));
            foreach(var setup in now.Setups){Is(Places(now,setup.Draft),$"{heat}:THROTTLE {gear}:MFD.PGUP Pause:{pro}Joy_33 {fire}:MFD.START {throttle}:THROTTLE {scoop}:MFD.RESET",setup.Name);Is(Of(heat,setup.Draft),"Pos_Joy_RZAxis");}
            // The version was made under the old numbers. It says the same controls, here and after a restart, and can be restored.
            store=new(root);now=store.Hotas;Is(store.HotasVersions(id).Single().Draft,now.Draft("Pilot"));Is(store.KeepVersion(now,id,"",VersionOrigin.Saved),now,"nothing new to keep");now=store.SaveHotas(now.With(new MapDraft{Preset="Pilot"}));now=store.RestoreVersion(now,id,1);Is(Tokens_(now.Draft("Pilot")),Tokens_(now.Setups.Single(x=>x.Id!=id).Draft));
            // One made under the newer numbers follows from there.
            now=store.KeepVersion(now.With(new MapDraft{Preset="Pilot",Changes=[now.Draft("Pilot").Changes.Single(x=>x.Id.ActionId==fire)]}),id,"late",VersionOrigin.Saved);now=store.SaveHotas(now.With(new PlacedInput(proId,"Joy_41","MFD.START")));Is(Of(fire,store.HotasVersions(id)[0].Draft),"Joy_41");Is(Places(now,store.HotasVersions(id)[0].Draft),$"{fire}:MFD.START");now=store.SaveHotas(now.With(new PlacedInput(proId,"Joy_34","MFD.START")));now=store.RestoreVersion(now,id,1);
            var real=MapEditor.Settle(map,now.Draft("Pilot"),proId,new(pro,0),[]);Is(Of(fire,real)+" "+Of(scoop,real)+" "+Of(gear,real),"Joy_34 Joy_40 Joy_33");
            // Any order of finding gives the same, and no two controls ever share a number.
            for(var seed=0;seed<200;seed++)
            {
                var dice=new Random(seed);var device=InputDevices.X52ProThrottle;var buttons=device.Inputs.Where(x=>x.Kind!=InputKind.Axis).ToArray();var plan=new MapDraft{Preset="Pilot",Changes=[..buttons.Select((x,i)=>new SlotChange(First("A"+i),BindingSlot.Empty,new(DeviceKey.Planned(proId).Device,null,x.Token,[])))]};
                var memory=new HotasMemory().With(plan);var truth=buttons.Select(x=>x.Token).Append("Joy_50").Append("Joy_51").OrderBy(_=>dice.Next()).Take(buttons.Length).ToArray();foreach(var i in Enumerable.Range(0,buttons.Length).OrderBy(_=>dice.Next())){memory=memory.With(new PlacedInput(proId,truth[i],buttons[i].Id));Is(memory.Draft("Pilot").Changes.Select(x=>x.After.Key).Distinct().Count(),buttons.Length,"seed "+seed);}
                foreach(var change in memory.Draft("Pilot").Changes)Is(change.After.Key,truth[int.Parse(change.Id.ActionId[1..])],"seed "+seed);
            }
        });
        test("HOTAS plan: the wishes come along to the preset Elite made of it",()=>
        {
            var old=Map(Pair(fire),Pair(gear,Keyboard("Key_L")),Pair(scoop),Chorded(toggle,On(pad,"Joy_9"),On(pad,"Joy_5")),AxisOf(yaw),Pair(heat));var draft=new[]{("Joy_1",fire),("Joy_3",gear),("Joy_4",scoop),("Joy_RZAxis",yaw)}.Aggregate(new MapDraft{Preset="Pilot"},(x,y)=>Done(MapEditor.Assign(old,x,Plan(stickId,y.Item1),y.Item2,y.Item2==gear?SlotKind.Primary:null)));draft=Done(MapEditor.Move(old,draft,In(pad,"Joy_5"),Plan(proId,"Joy_31")));
            // Custom has one more binding, one other key, no scoop, and the yaw is a button there.
            var elite=new Elite().Start("Custom").Own("Custom.4.2.binds",Preset("Custom",Pair(fire)+Pair(gear,Keyboard("Key_G"))+Chorded(toggle,On(pad,"Joy_9"),On(pad,"Joy_5"))+Pair(yaw)+Pair(heat,On(x56,"Joy_6",0))));var custom=Ready(Map(elite));var (made,left)=MapEditor.Carry(custom,draft,Who(custom),[]);
            Is(made.Preset,"Custom");Is(Behind(left),$"{gear}.Primary:Taken {scoop}.Primary:NoAction {yaw}.Axis:NoAction");Is(Wishes(made),string.Join('\n',Wishes(draft).Split('\n').Where(x=>!x.StartsWith(gear)&&!x.StartsWith(scoop)&&!x.StartsWith(yaw))));Is(Say(custom,Settled(custom,made,stickId,proId)).Contains("Stale"),false);Is(made.Changes.Single(x=>x.Id.ActionId==toggle).Moved!.Count,1);
            Is(Names(Settled(custom,made,stickId)),$"{x56}#0 {pad} planned:{proId}");var done=Ready(Map(elite.Own("Custom.4.2.binds",Preset("Custom",Pair(fire,On(x56,"Joy_1",0))))));Is(MapEditor.Carry(done,MapEditor.Settle(done,draft,stickId,new(x56,0),[]) with{Changes=[..MapEditor.Settle(done,draft,stickId,new(x56,0),[]).Changes.Where(x=>x.Id.ActionId==fire)]},Who(done),[]).Draft.Changes.Count,0,"already so");
            // A stock preset and one that is written twice cannot be edited.
            var stock=Ready(Map(new Elite().Start("Stock").Stock("Stock.4.2.binds",Preset("Stock",Pair(fire)))));Is(MapEditor.Carry(stock,draft,Who(stock),[]).Left.Count,draft.Changes.Count);Is(MapEditor.Carry(new(),draft,Who(new()),[]).Draft.Changes.Count,0);
            // The chord is another one there, so the pilot decides again.
            var other=Map(Chorded(toggle,On(pad,"Joy_9"),On(pad,"Joy_6")));Is(MapEditor.Carry(other,draft,Who(other),[]).Draft.Changes.Count,0);True(Behind(MapEditor.Carry(other,draft,Who(other),[]).Left).Contains(toggle+".Primary:Taken"));
        });
        test("HOTAS plan: a planned name fits no file, no other place of the store, and nothing that writes",()=>
        {
            Throws<ArgumentException>(()=>DeviceKey.Planned("x99"));var key=DeviceKey.Planned(stickId);True(key is{IsPlanned:true,PlannedId:stickId,Index:null});True(!new DeviceKey("planned:x56-stick",null).IsPlanned&&new DeviceKey(x56,0) is{IsPlanned:false,PlannedId:null});var odd=new DeviceKey(key.Device.Replace("56","99"),null);True(odd is{IsPlanned:true,PlannedId:null});
            foreach(var name in new[]{key.Device,"&#1;planned:x56-stick","&#x1;planned:x56-stick"})Is(Map(new Elite().Start("Pilot").Own("Pilot.4.2.binds",Preset("Pilot",Pair(fire,On(name,"Joy_1"))))).State,ReadState.Unreadable);
            Is(new BindingSlot(key.Device,null,"Joy_7",[]).Label,"X56 stick JOY 7".Replace("JOY 7",new BindingSlot(pad,null,"Joy_7",[]).Label[(pad.Length+1)..]));
            var bytes=Encoding.UTF8.GetBytes(Preset("Pilot",Bare()));var real=new BindingSlot("Keyboard",null,"Key_A",[new(key.Device,null,"Joy_1")]);foreach(var slot in new[]{new BindingSlot(key.Device,null,"Joy_1",[]),new(odd.Device,null,"Joy_1",[]),real}){Throws<InvalidDataException>(()=>PresetText.Rewrite(bytes,"X",new Dictionary<SlotId,PresetText.Value>{[First(fire)]=new(slot)}));Throws<InvalidDataException>(()=>PresetText.Rewrite(bytes,"X",new Dictionary<string,BindingSlot>{[fire]=slot}));}
            // What the store takes, and what it does not.
            BindingSlot To(DeviceKey x)=>new(x.Device,x.Index,"Joy_1",[]);HotasMemory With(BindingSlot before,BindingSlot after,params ModifierMove[] moved)=>new HotasMemory().With(new MapDraft{Preset="Pilot",Changes=[new(First(fire),before,after,moved)]});var root=Folder();var store=new CockpitStore(root);
            foreach(var bad in new[]{With(BindingSlot.Empty,To(odd)),With(BindingSlot.Empty,To(key with{Index=0})),With(To(key),To(new(x56,null))),With(BindingSlot.Empty,To(key) with{Key=""}),With(BindingSlot.Empty,real with{Modifiers=[new(odd.Device,null,"Joy_1")]}),With(BindingSlot.Empty,real,new ModifierMove(new(key.Device,null,"Joy_1"),new(x56,null,"Joy_1"))),new HotasMemory{Picked=new Dictionary<string,DeviceKey>{[stickId]=key}}})Throws<ArgumentException>(()=>store.SaveHotas(bad));Is(Files(root).Length,0);
            var now=store.SaveHotas(With(BindingSlot.Empty,real));var id=now.Setup("Pilot").Id;store.KeepVersion(now,id,"",VersionOrigin.Saved);Is(new CockpitStore(root).Hotas.Draft("Pilot").Changes[0].After,real);foreach(var file in new[]{At(root,"hotas.json"),At(root,"history",id,"1.json")}){var whole=File.ReadAllText(file);True(whole.Contains("\\u0001planned:x56-stick"));File.WriteAllText(file,whole.Replace("planned:x56-stick","planned:x99"));True(new CockpitStore(root).Unreadable.Count>0);File.WriteAllText(file,whole);}Is(store.Unreadable.Count,0);
        });
    }
}
