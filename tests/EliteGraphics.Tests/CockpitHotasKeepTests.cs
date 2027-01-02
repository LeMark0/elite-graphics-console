using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

/// <summary>What is stored is what the pilot planned. What a page shows, reviews and writes is worked out from it each time.</summary>
static partial class CockpitTests
{
    /// <summary>A page over a store, with no more in it than the calls a page makes.</summary>
    sealed class Desk(string root,Func<ControlMap> map,string model,DeviceKey? picked=null)
    {
        public readonly CockpitStore Store=new(root);public DeviceKey? Picked=picked;
        public MapDraft Stored=>Store.Hotas.Draft("Pilot");public string Id=>Store.Hotas.Setup("Pilot").Id;
        public MapDraft Show(MapDraft draft)=>InputDevices.Identify(map(),draft,[model],Picked) is{Planned:false,Key:{} key}?MapEditor.Open(map(),MapEditor.Settle(map(),draft,model,key,Store.Hotas.Placed)):MapEditor.Open(map(),draft);
        public MapDraft Shown=>Show(Stored);
        public void Keep(Func<MapDraft,Edit> work){var shown=Shown;var next=Done(work(shown));Store.SaveHotas(Store.Hotas.With(MapEditor.ToKeep(map(),Stored,shown,next)));}
        public void Place(string token,string input)=>Store.SaveHotas(Store.Hotas.With(new PlacedInput(model,token,input)));
        public string Token(string action)=>Shown.Changes.Single(x=>x.Id.ActionId==action).After.Key;
    }

    static void HotasKeep(Action<string,Action> test)
    {
        test("HOTAS keep: a control found after its device came still takes its plan along, whatever was kept in between",()=>
        {
            foreach(var between in new[]{"nothing","an unrelated change","a version","a restart","a restore","a step back and forward","all of it"})
            {
                var bare=Map(Pair(fire),Pair(scoop),Pair(gear),Pair(heat));var there=Map(Pair(fire),Pair(scoop),Pair(gear),Pair(heat),Pair("Pause",On(x56,"Joy_9",0)));var now=bare;var root=Folder();var desk=new Desk(root,()=>now,stickId);bool Does(string what)=>between==what||between=="all of it";
                desk.Keep(x=>MapEditor.Assign(now,x,Plan(stickId,"Joy_1"),fire));desk.Keep(x=>MapEditor.Assign(now,x,Plan(stickId,"Joy_2"),scoop));now=there;Is(Names(desk.Shown),x56+"#0");Is(Names(desk.Stored),"planned:"+stickId);
                if(Does("an unrelated change"))desk.Keep(x=>MapEditor.Assign(now,x,In(x56,"Joy_5",0),gear));
                if(Does("a version")||Does("a restore"))desk.Store.KeepVersion(desk.Store.Hotas,desk.Id,"v",VersionOrigin.Saved);
                if(Does("a step back and forward")){var steps=new EditHistory<MapDraft>();var before=desk.Stored;desk.Keep(x=>MapEditor.Clear(now,x,[First(fire)]));steps.Did("clear",before,desk.Stored);desk.Store.SaveHotas(desk.Store.Hotas.With(steps.StepBack(desk.Stored)!));Is(desk.Stored,before);desk.Store.SaveHotas(desk.Store.Hotas.With(steps.StepForward(desk.Stored)!));Is(desk.Shown.Changes.Count(x=>x.Id.ActionId==fire),0);desk.Store.SaveHotas(desk.Store.Hotas.With(steps.StepBack(desk.Stored)!));}
                if(Does("a restore")){desk.Keep(x=>MapEditor.Revert(now,x,[First(fire)]));desk.Store.RestoreVersion(desk.Store.Hotas,desk.Id,1);}
                if(Does("a restart"))desk=new(root,()=>now,stickId);
                Is(desk.Token(fire),"Joy_1",between);desk.Place("Joy_50","TRIGGER");Is(desk.Token(fire),"Joy_50",between);Is(desk.Token(scoop),"Joy_2");if(Does("an unrelated change"))Is(desk.Token(gear),"Joy_5");Is(desk.Shown.Changes.All(x=>x.After.DeviceIndex==0),true);Is(desk.Store.Unreadable.Count,0);
                // The versions say the same control, and compare without a word about names.
                foreach(var version in desk.Store.HotasVersions(desk.Id).Where(x=>x.Draft.Changes.Any(y=>y.Id.ActionId==fire)))Is(desk.Show(version.Draft).Changes.Single(x=>x.Id.ActionId==fire).After.Key,"Joy_50");
            }
        });
        test("HOTAS keep: an edit stores only what it touched, and the rest comes back as it was planned",()=>
        {
            var map=Map(Pair(fire),Pair(scoop),Pair(gear),Pair(heat),Chorded(toggle,On(pad,"Joy_9"),On(pad,"Joy_5")),AxisOf(yaw),Pair("Pause",On(x56,"Joy_9",0),On(pro,"Joy_7",0)));var stored=new[]{("Joy_1",fire),("Joy_2",scoop),("Joy_RZAxis",yaw)}.Aggregate(new MapDraft{Preset="Pilot"},(x,y)=>Done(MapEditor.Assign(map,x,Plan(stickId,y.Item1),y.Item2)));stored=Done(MapEditor.Move(map,Done(MapEditor.Move(map,stored,In(pad,"Joy_9"),Plan(stickId,"Joy_3"))),In(pad,"Joy_5"),Plan(proId,"Joy_31")));
            MapDraft Show(MapDraft x)=>MapEditor.Open(map,Settled(map,x,stickId,proId));var shown=Show(stored);Is(Names(shown),$"{pro}#0 {x56}#0");string At_(MapDraft x,string action)=>string.Join('+',x.Changes.Single(y=>y.Id.ActionId==action).After is var s?s.Modifiers.Append(new(s.Device,s.DeviceIndex,s.Key)).Select(y=>(y.Device.StartsWith('\u0001')?"plan ":"real ")+y.Key):[]);
            Is(MapEditor.ToKeep(map,stored,shown,shown),stored,"nothing was edited");var moved=MapEditor.ToKeep(map,stored,shown,Done(MapEditor.Move(map,shown,In(x56,"Joy_2",0),In(x56,"Joy_4",0))));Is(At_(moved,scoop)+", "+At_(moved,fire)+", "+At_(moved,yaw),"real Joy_4, plan Joy_1, plan Joy_RZAxis");Is(Show(moved),Done(MapEditor.Move(map,shown,In(x56,"Joy_2",0),In(x56,"Joy_4",0))),"and looks as the edit did");
            // One part of a chord is edited. The other one is still the planned control.
            Is(At_(stored,toggle),"plan Joy_31+plan Joy_3");var chord=MapEditor.ToKeep(map,stored,shown,Done(MapEditor.Move(map,shown,In(x56,"Joy_3",0),In(x56,"Joy_6",0))));Is(At_(chord,toggle),"plan Joy_31+real Joy_6");var held=MapEditor.ToKeep(map,stored,shown,Done(MapEditor.Move(map,shown,In(pro,"Joy_31",0),In(pro,"Joy_32",0))));True(At_(held,toggle) is "plan Joy_3+real Joy_32" or "real Joy_32+plan Joy_3");Is(held.Changes.Single(x=>x.Id.ActionId==toggle).Moved!.Single().To.Key,"Joy_32");Is(chord.Changes.Single(x=>x.Id.ActionId==toggle).Moved!.Single().To,new BindingKey(DeviceKey.Planned(proId).Device,null,"Joy_31"),"the element goes with the plan");
            // Two planned controllers with the same number in one chord, whose real names sort the other way round.
            var raw=Map(Pair(toggle),Pair("Pause",On("07382221","Joy_9",0),On(pro,"Joy_7",0)));MapDraft Real(MapDraft x)=>Settled(raw,x,stickId,proId);BindingKey Mod(string model,string token)=>new(DeviceKey.Planned(model).Device,null,token);
            var both=new MapDraft{Preset="Pilot",Changes=[new(First(toggle),BindingSlot.Empty,new(pad,null,"Joy_5",[Mod(proId,"Joy_3"),Mod(stickId,"Joy_3")]))]};var after=MapEditor.ToKeep(raw,both,Real(both),Done(MapEditor.Move(raw,Real(both),In("07382221","Joy_3",0),In("07382221","Joy_4",0)))).Changes[0].After;True(after.Modifiers.ToHashSet().SetEquals([Mod(proId,"Joy_3"),new("07382221",0,"Joy_4")]));
            // Taken back, cleared or replaced is gone from the plan.
            Is(MapEditor.ToKeep(map,stored,shown,Done(MapEditor.Revert(map,shown,[First(fire)]))),Done(MapEditor.Revert(map,stored,[First(fire)])));Is(At_(MapEditor.ToKeep(map,stored,shown,Done(MapEditor.Assign(map,shown,In(x56,"Joy_7",0),fire,SlotKind.Primary))),fire),"real Joy_7");Is(MapEditor.ToKeep(map,stored,shown,new(){Preset="Pilot"}),new MapDraft{Preset="Pilot"});Is(MapEditor.ToKeep(map,new(){Preset="Pilot"},new(){Preset="Pilot"},shown),shown,"without a plan");
            // A name from Elite's list was stored without a number.
            var loose=Done(MapEditor.Assign(map,new(){Preset="Pilot"},In(x56,"Joy_1"),fire));var page=Show(loose);Is(Names(page),x56+"#0");Is(MapEditor.ToKeep(map,loose,page,Done(MapEditor.Assign(map,page,In(x56,"Joy_2",0),scoop))).Changes.Single(x=>x.Id.ActionId==fire),loose.Changes[0]);
        });
        test("HOTAS keep: an action that has the input already gets it no second time, and the plan stays stored",()=>
        {
            foreach(var planned in new[]{SlotKind.Primary,SlotKind.Secondary})foreach(var index in new int?[]{null,0})
            {
                var now=Map(Pair(fire),Pair(scoop));var desk=new Desk(Folder(),()=>now,stickId);desk.Keep(x=>MapEditor.Assign(now,x,Plan(stickId,"Joy_1"),fire,planned));desk.Keep(x=>MapEditor.Assign(now,x,Plan(stickId,"Joy_2"),scoop));var stored=desk.Stored;
                // The pilot binds it in Elite, in the other slot.
                now=planned==SlotKind.Primary?Map(Pair(fire,none,On(x56,"Joy_1",index)),Pair(scoop)):Map(Pair(fire,On(x56,"Joy_1",index)),Pair(scoop));Is(string.Join(' ',desk.Shown.Changes.Select(x=>x.Id.ActionId)),scoop);var action=MapEditor.After(now,desk.Shown).Action(fire)!;Is((action.Primary!.IsEmpty?0:1)+(action.Secondary!.IsEmpty?0:1),1);Is(desk.Stored,stored);
                desk.Keep(x=>MapEditor.Assign(now,x,In(x56,"Joy_3",index),scoop,SlotKind.Secondary));Is(desk.Stored.Changes.Single(x=>x.Id.ActionId==fire),stored.Changes.Single(x=>x.Id.ActionId==fire),"an edit elsewhere leaves it");Is(desk.Shown.Changes.Count(x=>x.Id.ActionId==fire),0);
                // It turns out to be another number: the two are not the same input then, and the plan is there again.
                desk.Place("Joy_50","TRIGGER");Is(desk.Token(fire),"Joy_50");desk.Place("Joy_1","TRIGGER");Is(desk.Shown.Changes.Count(x=>x.Id.ActionId==fire),0);
                // An edit of that very slot is the pilot's word.
                desk.Keep(x=>MapEditor.Assign(now,x,In(x56,"Joy_6",index),fire,planned));Is(desk.Token(fire),"Joy_6");Is(desk.Stored.Changes.Count(x=>x.Id.ActionId==fire),1);
            }
            // Both slots of an action in the draft become one input as well: one of them waits.
            var free=Map(Pair(fire),Pair("Pause",On(x56,"Joy_9",0)));var half=Done(MapEditor.Assign(free,new(){Preset="Pilot"},Plan(stickId,"Joy_1"),fire));Is(MapEditor.Assign(free,half,In(x56,"Joy_1",0),fire).Problem,EditProblem.SameInput,"the plan can be this very one");var pair=half with{Changes=[..half.Changes,new(Second(fire),BindingSlot.Empty,new(x56,0,"Joy_1",[]))]};Is(Settled(free,pair,stickId).Changes.Single().Id,First(fire));
            // A long and a short press of one input are one press here as well. Another modifier makes it another one.
            var held=Map($"<{fire}><Primary {On(x56,"Joy_1",0)}><Hold Value=\"1\"/></Primary>{Slot("Secondary",none)}</{fire}>");Is(Settled(held,half with{Changes=[half.Changes.Single() with{Id=Second(fire)}]},stickId).Changes.Count,0);var chord=Map(Chorded(fire,On(x56,"Joy_1",0),On(pad,"Joy_5")));Is(Settled(chord,Done(MapEditor.Assign(chord,new(){Preset="Pilot"},Plan(stickId,"Joy_1"),fire)),stickId).Changes.Count,1);
        });
        test("HOTAS keep: a version that cannot be saved leaves the stored plan byte for byte",()=>
        {
            var now=Map(Pair(fire),Pair(scoop,On(x56,"Joy_9",0)));var root=Folder();var desk=new Desk(root,()=>now,stickId);desk.Keep(x=>MapEditor.Assign(now,x,Plan(stickId,"Joy_1"),fire));var all=Whole(root);var memory=desk.Store.Hotas;
            foreach(var at in new[]{"1.pending","hotas.json"}){desk.Store.BeforeWrite=x=>{if(x.EndsWith(at))throw new IOException("full");};Throws<IOException>(()=>desk.Store.KeepVersion(memory,desk.Id,"v",VersionOrigin.Saved));desk.Store.BeforeWrite=null;Is(Whole(root),all,at);}Is(Names(desk.Stored),"planned:"+stickId);
            // Two versions of one plan are one, whatever it looks like by now, and a diff on the page's side names no device.
            desk.Store.KeepVersion(desk.Store.Hotas,desk.Id,"v",VersionOrigin.Saved);var kept=desk.Store.Hotas;Is(desk.Store.KeepVersion(kept,desk.Id,"again",VersionOrigin.Written),kept);Is(VersionDiff.Between(desk.Show(desk.Store.HotasVersions(desk.Id)[0].Draft),desk.Shown).Count,0);
        });
        test("HOTAS keep: a controller the pilot chose is never changed for another one, and the pilot can do it",()=>
        {
            string[] ids=[stickId];ControlMap With(params string[] more)=>Map([Pair(fire),Pair(scoop),Pair(gear),Chorded(toggle,On(pad,"Joy_9"),On(pad,"Joy_5")),..more]);var first=With(Pair("Pause",On(x56,"Joy_9",0)));
            var draft=Done(MapEditor.Assign(first,new(){Preset="Pilot"},In(x56,"Joy_1",0),fire));draft=Done(MapEditor.Move(first,draft,In(pad,"Joy_5"),In(x56,"Joy_6",0)));draft=Done(MapEditor.Assign(first,draft,Plan(stickId,"Joy_2"),scoop));Is(Say(first,Settled(first,draft,stickId)),"");
            // The same preset names only the other one later.
            var later=With(Pair("Pause",On(x56,"Joy_9",1)));var shown=Settled(later,draft,stickId);Is(Names(shown),$"{x56}#0 {x56}#1 {pad}","the plan goes to the one that is there, the choice waits");var said=MapCheck.Check(later,shown,[]);var waits=said.Single(x=>x.Kind==FindingKind.DeviceElsewhere);True(said.All(x=>!x.Blocks),"it can be kept");Is(waits.Fixes.Single().Kind,FixKind.UseNamed);
            var mended=MapCheck.Apply(later,shown,waits,waits.Fixes[0]);Is(Names(Done(mended)),$"{x56}#1 {pad}");Is(Wishes(mended.Draft),Wishes(shown),"modifiers too");Is(string.Join(' ',mended.Steps.Select(x=>x.Id.ActionId)),$"{toggle} {fire}");Is(Say(later,mended.Draft),"");Is(MapCheck.Apply(later,mended.Draft,waits,waits.Fixes[0]).Problem,EditProblem.NothingToMove);
            // By hand, one control at a time.
            Is(Names(Done(MapEditor.Move(later,Done(MapEditor.Move(later,shown,In(x56,"Joy_1",0),In(x56,"Joy_1",1))),In(x56,"Joy_6",0),In(x56,"Joy_6",1)))),$"{x56}#1 {pad}");
            // With two others nobody can say which. Where the move would bring a clash, it is not offered.
            var two=With(Pair("Pause",On(x56,"Joy_9",1),On(x56,"Joy_9",2)));True(MapCheck.Check(two,draft,[]).Single(x=>x.Kind==FindingKind.DeviceElsewhere).Fixes.Count==0);Is(MapCheck.Apply(two,draft,MapCheck.Check(two,draft,[]).Single(x=>x.Kind==FindingKind.DeviceElsewhere),new(FixKind.UseNamed,First(fire))).Problem,EditProblem.NothingToMove);
            var busy=With(Pair("Pause",On(x56,"Joy_1",1)));True(MapCheck.Check(busy,draft,[]).Single(x=>x.Kind==FindingKind.DeviceElsewhere).Fixes.Count==0);
            // A name without a number is this one. Another name with the same number, and a number beside a name without one, are not.
            var loose=Done(MapEditor.Assign(first,new(){Preset="Pilot"},In(x56,"Joy_1"),fire));Is(Names(Settled(first,loose,stickId)),x56+"#0");var raw=With(Pair("Pause",On("07382221","Joy_9",0)));Is(Names(Settled(raw,Done(MapEditor.Assign(first,new(){Preset="Pilot"},In(x56,"Joy_1",0),fire)),stickId)),x56+"#0");
            var bare=With(Pair("Pause",On(x56,"Joy_9")));var single=Done(MapEditor.Assign(first,new(){Preset="Pilot"},In(x56,"Joy_1",0),fire));Is(Settled(bare,single,stickId),single);Is(Say(bare,single),$"DeviceElsewhere {fire}.Primary*");
            // Both names stand in the preset: then they are two, and the pilot's pick does not move the other one.
            var twice=With(Pair("Pause",On(x56,"Joy_9",0),On("07382221","Joy_8")));var second=Done(MapEditor.Assign(twice,new(){Preset="Pilot"},In("07382221","Joy_1"),fire));Is(MapEditor.Settle(twice,second,stickId,new(x56,0),[]),second);
            // The action has that input of the named one already, so the move leaves one and not two.
            var has=Map(Pair(fire,On(x56,"Joy_1",1)));var extra=new MapDraft{Preset="Pilot",Changes=[new(new(fire,SlotKind.Secondary),BindingSlot.Empty,new(x56,0,"Joy_1",[]))]};var one=MapCheck.Check(has,extra,[]).Single(x=>x.Kind==FindingKind.DeviceElsewhere);Is(Done(MapCheck.Apply(has,extra,one,one.Fixes.Single())).Changes.Count,0);
            // Two raw IDs of the plain X52 are two controllers, with or without a number.
            var old=Map(Pair(fire),Pair(gear,On("06A3075C","Joy_7",0)));foreach(var index in new int?[]{null,0}){var other=Done(MapEditor.Assign(old,new(){Preset="Pilot"},In("06A30255","Joy_1",index),fire));Is(MapEditor.Settle(old,other,oldId,new("06A3075C",0),[]),other);True(MapCheck.Check(old,other,[]).Any(x=>x.Kind==FindingKind.DeviceElsewhere));}
            // No controller is named at all: the choice stands, before the name in Elite's list, and the page goes on with it.
            var none_=With();Is(InputDevices.Identify(none_,draft,ids,null).Key,new DeviceKey(x56,0));Is(InputDevices.Identify(none_,loose,ids,null).Key,new DeviceKey(x56,null));True(MapCheck.Check(none_,single,[]).All(x=>x.Kind!=FindingKind.DeviceElsewhere));
        });
        test("HOTAS keep: a copy waits for a controller the preset does not name, and then has the one the pilot gave it",()=>
        {
            WindowsOnly();string Body(int index)=>Pair(fire)+Pair(scoop)+Pair("Pause",On(x56,"Joy_9",index));
            var hangar=new Hangar(Body(0));var draft=Done(MapEditor.Assign(MapOf(hangar),new(){Preset="Pilot"},In(x56,"Joy_1",0),fire));Is(Joins(hangar,draft).Problem,SetupProblem.None);
            hangar.Put("Pilot.4.2.binds",Preset("Pilot",Body(1)));var shown=Settled(MapOf(hangar),draft,stickId);var all=hangar.Everything;var plan=Joins(hangar,shown);Is(plan.Problem,SetupProblem.DeviceElsewhere);var waits=plan.Findings.Single(x=>x.Kind==FindingKind.DeviceElsewhere);
            foreach(var problem in new[]{SetupProblem.DeviceElsewhere,SetupProblem.None})Is(hangar.Refused(()=>hangar.Setup.WriteMap(plan with{Problem=problem,Findings=[]})),SetupProblem.DeviceElsewhere);Is(hangar.Everything,all);
            Put(hangar,Done(MapCheck.Apply(MapOf(hangar),shown,waits,waits.Fixes.Single())));var slot=MapOf(hangar,"Panel").Action(fire)!.Primary!;Is(slot.Key,"Joy_1");Is(slot.DeviceIndex,1);
        });
        test("HOTAS carry: half of a change that belongs together stays behind as a whole",()=>
        {
            // The plan gives the trigger to an action, and a clear takes it from the one that had it.
            var old=Map(Pair(scoop),Pair(heat,On(x56,"Joy_1",0)),Pair(gear,On(pad,"Joy_4")),Pair(next,On(x56,"Pos_Joy_RYAxis",0)),AxisOf(yaw));
            var draft=Done(MapEditor.Assign(old,new(){Preset="Pilot"},Plan(stickId,"Joy_1"),scoop));draft=Done(MapEditor.Assign(old,draft,Plan(stickId,"Joy_RYAxis"),yaw));draft=Done(MapEditor.Clear(old,draft,[First(heat),First(gear),First(next)]));
            string Body(string scoops,string heats,string gears="",string rest="")=>scoops+heats+(gears==""?Pair(gear,On(pad,"Joy_4")):gears)+(rest==""?Pair(next,On(x56,"Pos_Joy_RYAxis",0))+AxisOf(yaw):rest);ControlMap To(string body)=>Ready(Map(new Elite().Start("Custom").Own("Custom.4.2.binds",Preset("Custom",body))));
            void Says(string body,string comes,string stays,string why,params DeviceKey[] picked){var (made,left)=MapEditor.Carry(To(body),draft,Who(To(body),picked),[]);Is(string.Join(' ',made.Changes.Select(x=>x.Id.ActionId+(x.After.IsEmpty?"-":"+"))),comes,why);Is(Behind(left),stays,why);}
            var same=Pair(heat,On(x56,"Joy_1",0));Says(Body(Pair(scoop),same),$"{heat}- {gear}- {scoop}+ {yaw}+",$"{next}.Primary:OtherController","everything fits, and that an axis takes one of its directions is no proof");
            Says(Body("",Pair(heat,On(x56,"Joy_9",1))),$"{gear}- {yaw}+",$"{next}.Primary:OtherController {heat}.Primary:Taken {scoop}.Primary:NoAction","the report's case: the new binding is not emptied",new DeviceKey(x56,0));
            foreach(var picked in new DeviceKey[][]{[],[new(x56,1)]})Says(Body("",Pair(heat,On(x56,"Joy_9",1))),$"{gear}- {yaw}+",$"{next}.Primary:OtherController {heat}.Primary:Taken {scoop}.Primary:NoAction","which of the two the axis is for is open, or it is the other one",picked);
            Says(Body("",same),$"{gear}- {yaw}+",$"{next}.Primary:OtherController {heat}.Primary:Together {scoop}.Primary:NoAction","nothing took its place, so it is not emptied either");
            Says(Body(Pair(scoop,Keyboard("Key_C")),same),$"{gear}- {yaw}+",$"{next}.Primary:OtherController {heat}.Primary:Together {scoop}.Primary:Taken","the place is taken");
            Says(Body(Pair(scoop),same,rest:Pair(next,On(x56,"Pos_Joy_RYAxis",0))),$"{heat}- {gear}- {scoop}+",$"{next}.Primary:Together {yaw}.Axis:NoAction","one direction of the axis that stays behind");
            Says(Body(Pair(scoop),same,Pair(gear)),$"{heat}- {scoop}+ {yaw}+",$"{next}.Primary:OtherController","empty already");Says(Body(Pair(scoop),same,Pair(gear,Keyboard("Key_G"))),$"{heat}- {scoop}+ {yaw}+",$"{next}.Primary:OtherController {gear}.Primary:Taken","a clear on its own asks again when the slot changed");
            // The pilot has bound the planned control there already, in this slot or in the other one.
            Says(Body(Pair(scoop,On(x56,"Joy_1",0)),Pair(heat)),$"{gear}- {yaw}+",$"{next}.Primary:OtherController","done");Says(Body(Pair(scoop,none,On(x56,"Joy_1",0)),same),$"{heat}- {gear}- {yaw}+",$"{next}.Primary:OtherController","done in the other slot");Is(draft.Changes.Count,5,"the source keeps its plan");
            // Only a clear makes room. Another input in the slot is a wish of its own.
            var swap=Map(Pair(scoop),Pair(heat,On(x56,"Joy_1",0)));var changed=Done(MapEditor.Assign(swap,Done(MapEditor.Assign(swap,new(){Preset="Pilot"},In(x56,"Joy_7",0),heat,SlotKind.Primary)),Plan(stickId,"Joy_1"),scoop));var (kept,behind)=MapEditor.Carry(To(Pair(heat,On(x56,"Joy_1",0))),changed,Who(To(Pair(heat,On(x56,"Joy_1",0)))),[]);Is(kept.Changes.Single().After.Key,"Joy_7");Is(Behind(behind),$"{scoop}.Primary:NoAction");
            // Another stick's button of the same number is another button, and so is a chord.
            var apart=Done(MapEditor.Clear(Map(Pair(scoop),Pair(heat,On(x56,"Joy_1",1)),Pair(gear)),Done(MapEditor.Assign(Map(Pair(scoop),Pair(heat,On(x56,"Joy_1",1)),Pair(gear)),new(){Preset="Pilot"},In(x56,"Joy_1",0),scoop)),[First(heat)]));Is(Behind(MapEditor.Carry(To(Pair(heat,On(x56,"Joy_1",1))),apart,Who(To(Pair(heat,On(x56,"Joy_1",1)))),[]).Left),$"{scoop}.Primary:NoAction");
        });
    }
}
