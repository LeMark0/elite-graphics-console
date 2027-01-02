using System.Text;
using System.Xml.Linq;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

/// <summary>Maybe is not yes, and a wish does not depend on what the pilot did not touch.</summary>
static partial class CockpitTests
{
    /// <summary>One slot of the copy, by its action and its side.</summary>
    static string Copied(ControlMap map,MapDraft draft,string action,string side="Primary")=>Press_(XDocument.Parse(Encoding.UTF8.GetString(Written_(map,draft))).Root!.Element(action)!.Element(side)!);


    static void HotasDoubts(Action<string,Action> test)
    {
        test("HOTAS doubt: room for a control empties a slot only for that very entry of the preset, with and without a number",()=>
        {
            // One X56 under number 0, and one more entry without a number. In the chord the throttle is held, on both sides.
            foreach(var chord in new[]{false,true})foreach(var swap in new[]{false,true})foreach(var older in new[]{false,true})
            {
                string where=$"{chord} {swap} {older}",held=chord?pro+"#0 Joy_31+":"";var old=chord?Slot("Primary",On(x56,"Joy_1",0),On(pro,"Joy_31",0)):Slot("Primary",On(x56,"Joy_1",0));
                string Body(string more)=>Pair(scoop,Keyboard("Key_C"))+Pair(fire)+more;var bare=Map(Body(""));var map=Map(Body($"<{heat}>{old}{Slot("Secondary",none)}</{heat}>"+Pair(gear,On(x56,"Joy_8"))+Pair(next,On(pro,"Joy_8",0))));
                var now=bare;var root=Folder();var page=new Page(root,()=>now);page.Keep(new(){Preset="Pilot",Changes=[new(First(scoop),bare.Action(scoop)!.Primary!,new(DeviceKey.Planned(stickId).Device,null,"Joy_1",chord?[new(DeviceKey.Planned(proId).Device,null,"Joy_31")]:[]))]});now=map;
                string At(string action)=>page.Copy(action);string here=held+x56+"#0 Joy_1",room=swap?"Keyboard Key_C":"";
                // Open: the plan waits, the slot keeps what it has, and nothing is written.
                Is(page.Stops,"DevicePlanned",where);page.Pick(new(x56,0));var clash=page.Said().Single(x=>x.Kind==FindingKind.Clash);True(clash.Blocks);page.Do(x=>MapCheck.Apply(now,x,clash,clash.Fixes.Single(y=>y.Kind==(swap?FixKind.Swap:FixKind.ClearOther))));
                if(older)page.Store.SaveHotas(page.All.With(page.Stored with{Changes=[..page.Stored.Changes.Select(x=>x with{ForSlot=null})]}));Is(page.Stored.Changes.Single(x=>x.Id.ActionId==heat) is var mine&&mine.For==scoop&&mine.ForSlot==(older?null:SlotKind.Primary),true);
                foreach(var _ in new[]{1,2})
                {
                    Is(At(scoop),here,where);Is(At(heat),room,where);
                    page.Pick(new(x56,null));Is(At(scoop),(chord?pro+"#0 Joy_31+":"")+x56+" Joy_1",where);Is(At(heat),here,"it stands on the other entry "+where);Is(page.Said().Single(x=>x.Kind==FindingKind.Clash) is{Blocks:false,Together:Together.Unsure},true,"and the doubt is in sight");
                    page=page.Again();Is(At(heat),here);Is(page.Stored.Changes.Count,2);page.Pick(new(x56,0));
                }
                // The second entry without a number could be the first one. While nobody has picked, no copy is written and the slot is as it was.
                page.Store.SaveHotas(page.All with{Picked=new Dictionary<string,DeviceKey>()});Is(page.Stops,"DevicePlanned");Is(Held(now,page.Shown,First(heat)),x56+"#0 Joy_1");page.Pick(new(x56,0));Is(At(heat),room);
            }
            // By hand it is the pilot's own word, whatever is picked.
            var both=Map(Pair(scoop),Pair(heat,On(x56,"Joy_1",0)),Pair(gear,On(x56,"Joy_8")));var desk=new Page(Folder(),()=>both);desk.Do(x=>MapEditor.Clear(both,x,[First(heat)]));desk.Pick(new(x56,null));Is(desk.Copy(heat),"");
            // Two planned inputs clash for certain. The slot had something else, so the clear is no room.
            var none_=Map(Pair(scoop),Pair(heat,Keyboard("Key_H")));var plans=new[]{scoop,heat}.Aggregate(new MapDraft{Preset="Pilot"},(x,y)=>Done(MapEditor.Assign(none_,x,Plan(stickId,"Joy_1"),y,SlotKind.Primary)));var two=MapCheck.Check(none_,plans,[]).Single(x=>x.Kind==FindingKind.Clash);foreach(var fix in two.Fixes.Where(x=>x.Kind==FixKind.ClearOther))True(Done(MapCheck.Apply(none_,plans,two,fix)).Changes.All(x=>x.For==null));
        });
        test("HOTAS doubt: room belongs to one wish, and an edit beside that wish leaves it alone",()=>
        {
            foreach(var wished in new[]{SlotKind.Primary,SlotKind.Secondary})foreach(var older in new[]{false,true})foreach(var hidden in new[]{true,false})foreach(var end in new[]{"beside","beside, undone","the wish","the wish, undone","the other slot","taken back"})
            {
                string where=$"{wished} {older} {hidden} {end}";var side=wished.ToString();var other=wished==SlotKind.Primary?SlotKind.Secondary:SlotKind.Primary;
                string Body(string more)=>Pair(scoop)+Pair(fire)+Pair(vision)+more;var now=Map(Body(""));var there=Map(Body(Pair(heat,On(x56,"Joy_1",0))+Pair(gear,On(x56,"Joy_8",1))));var page=new Page(Folder(),()=>now);page.Put(stickId,"TRIGGER",scoop,wished);now=there;page.Pick(new(x56,0));
                var clash=page.Said().Single(x=>x.Kind==FindingKind.Clash);page.Do(x=>MapCheck.Apply(now,x,clash,clash.Fixes.Single(y=>y.Kind==FixKind.ClearOther)));Is(page.Copy(heat),"");if(older)page.Store.SaveHotas(page.All.With(page.Stored with{Changes=[..page.Stored.Changes.Select(x=>x with{ForSlot=null})]}));if(hidden){page.Pick(new(x56,1));Is(page.Copy(heat),x56+"#0 Joy_1",where);}
                var key=new DeviceKey(x56,hidden?1:0);var steps=new EditHistory<MapDraft>();void Do(Func<MapDraft,Edit> work){var before=page.Stored;page.Do(work);steps.Did("",before,page.Stored);}
                switch(end.Split(',')[0])
                {
                    case "beside":Do(x=>MapEditor.Assign(now,x,new(key,"Joy_3"),scoop,other));break;
                    case "the wish":Do(x=>MapEditor.Assign(now,x,new(key,"Joy_4"),scoop,wished));break;
                    // A plan that only changes its slot is the same wish.
                    case "the other slot":Do(x=>{var change=x.Changes.Single(y=>y.Id.ActionId==scoop);return MapEditor.Put(now,x,new Dictionary<SlotId,BindingSlot>{[new(scoop,other)]=change.After,[change.Id]=BindingSlot.Empty});});side=other.ToString();break;
                    default:Do(x=>MapEditor.Revert(now,x,[new(scoop,wished)]));break;
                }
                if(end.EndsWith("undone")){foreach(var back in new[]{true,false,true})page.Store.SaveHotas(page.All.With((back?steps.StepBack(page.Stored):steps.StepForward(page.Stored))!));}
                if(end=="the other slot")Is(page.Stored.Changes.Single(x=>x.Id.ActionId==heat).ForSlot,other,where);page=page.Again();page.Pick(new(x56,0));var stays=end is "beside" or "beside, undone" or "the wish, undone" or "the other slot";Is(page.Stored.Changes.Any(x=>x.Id.ActionId==heat),stays,where);Is(page.Copy(heat),stays?"":x56+"#0 Joy_1",where);if(stays)Is(page.Copy(scoop,side),x56+"#0 Joy_1",where);
                Is(page.Said().Any(x=>x.Kind==FindingKind.Clash&&x.Blocks),false,where);if(end is "beside")Is(page.Copy(scoop,other.ToString()),$"{x56}#{key.Index} Joy_3");
            }
            // The action has the input in the preset by now. Then the plan is done and the room is still for it.
            var late=Map(Pair(scoop,none,On(x56,"Joy_1",0)),Pair(heat,On(x56,"Joy_1",0)));var draft=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,new(DeviceKey.Planned(stickId).Device,null,"Joy_1",[])),new SlotChange(First(heat),late.Action(heat)!.Primary!,BindingSlot.Empty){For=scoop,ForSlot=SlotKind.Primary}]};
            var shown=MapEditor.Settle(late,draft,stickId,new(x56,0),[]);Is(shown.Changes.Single().Id,First(heat));Is(Copied(late,shown,heat),"");
            // The wish goes to another stick. That the action has this input in its other slot, in the preset or by another wish, was not what the pilot was asked.
            foreach(var byWish in new[]{true,false})
            {
                var map=Map(Pair(scoop,none,byWish?none:On(x56,"Joy_1",0)),Pair(heat,On(x56,"Joy_1",0)),Pair(gear,On(x56,"Joy_8",1)));var some=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,new(x56,1,"Joy_1",[])),new SlotChange(First(heat),map.Action(heat)!.Primary!,BindingSlot.Empty).Room(First(scoop)),..byWish?new[]{new SlotChange(Second(scoop),BindingSlot.Empty,new(x56,0,"Joy_1",[]))}:[]]};Is(Copied(map,some,heat),x56+"#0 Joy_1");
                // Without the wish of its own slot, what the action has is reason enough.
                Is(Copied(map,some with{Changes=[..some.Changes.Where(x=>x.Id!=First(scoop))]},heat),"");
            }
            // The fix for a controller under another number makes another wish of it, so the old room goes.
            var gone=Map(Pair(scoop),Pair(heat,On(x56,"Joy_1",1)),Pair(gear,On(x56,"Joy_8",1)));var away=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,new(x56,0,"Joy_1",[])),new SlotChange(First(heat),new(x56,0,"Joy_1",[]),BindingSlot.Empty).Room(First(scoop))]};var finding=MapCheck.Check(gone,away,[]).Single(x=>x.Kind==FindingKind.DeviceElsewhere);Is(Done(MapCheck.Apply(gone,away,finding,new(FixKind.UseNamed,First(scoop)){Device=new(x56,0),Goal=new(x56,1)})).Changes.Single().Id,First(scoop));
            // What stood there first may be the same input or not. Then the clear of the later one is the pilot's own word and no room.
            var loose=Map(Pair(heat),Pair(scoop,On(x56,"Joy_1")),Pair(gear,On(x56,"Joy_8",0)));var second=new[]{scoop,heat}.Aggregate(new MapDraft{Preset="Pilot"},(x,y)=>Done(MapEditor.Assign(loose,x,In(x56,"Joy_1",0),y,SlotKind.Primary)));var meet=MapCheck.Check(loose,second,[]).Single(x=>x is{Kind:FindingKind.Clash,Blocks:true});
            foreach(var fix in new[]{meet.Fixes.Single(x=>x.Kind==FixKind.ClearOther)}){Is(fix.Slot,First(scoop));var made=Done(MapCheck.Apply(loose,second,meet,fix));True(made.Changes.All(x=>x.For==null));Is(Held(loose,made,fix.Slot),"-");}
            // Carried without its wish: the new preset has it, on this stick or on the other one. And a clear by hand learns which slot it is for.
            foreach(var index in new[]{0,1}){var custom=Ready(Map(Listed(new Elite()).Start("Custom").Own("Custom.4.2.binds",Preset("Custom",Pair(scoop,On(x56,"Joy_1",index))+Pair(heat,On(x56,"Joy_1",0))))));var (come,left)=MapEditor.Carry(custom,new(){Preset="Pilot",Changes=[new SlotChange(First(heat),new(x56,0,"Joy_1",[]),BindingSlot.Empty).Room(First(scoop))]},Who(custom,new DeviceKey(x56,0)),[]);Is(come.Changes.Count,1-index);Is(Behind(left),index==0?"":$"{heat}.Primary:OtherController");}
            var target=Ready(Map(Listed(new Elite()).Start("Custom").Own("Custom.4.2.binds",Preset("Custom",Pair(scoop)+Pair(heat,On(x56,"Joy_1",0))))));Is(MapEditor.Carry(target,new(){Preset="Pilot",Changes=[new(Second(scoop),BindingSlot.Empty,new(DeviceKey.Planned(stickId).Device,null,"Joy_1",[])),new(First(heat),new(x56,0,"Joy_1",[]),BindingSlot.Empty)]},Who(target),[]).Draft.Changes.Single(x=>x.Id.ActionId==heat) is{For:scoop,ForSlot:SlotKind.Secondary},true);
            // The entry without a number is meant there. It may be the same stick, and that is not enough to empty a slot.
            var mixed=Ready(Map(Listed(new Elite()).Start("Custom").Own("Custom.4.2.binds",Preset("Custom",Pair(scoop)+Pair(heat,On(x56,"Joy_1",0))+Pair(gear,On(x56,"Joy_8"))))));foreach(var byFix in new[]{true,false})
            {
                var room=new SlotChange(First(heat),new(x56,0,"Joy_1",[]),BindingSlot.Empty);var source=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,new(DeviceKey.Planned(stickId).Device,null,"Joy_1",[])),byFix?room.Room(First(scoop)):room]};
                var (come,left)=MapEditor.Carry(mixed,source,Who(mixed,new DeviceKey(x56,null)),[]);Is(come.Changes.Single().Id,First(scoop));Is(Behind(left),$"{heat}.Primary:OtherController");Is(MapEditor.Carry(mixed,source,Who(mixed,new DeviceKey(x56,0)),[]).Draft.Changes.Count,2);
            }
        });
        test("HOTAS doubt: the steps of a setup mean the same after the pilot said which control sends a signal",()=>
        {
            // First the history alone: where it stands, what goes, and that states that can change are copied.
            var words=new EditHistory<string>();foreach(var (a,b) in new[]{("a","b"),("b","B"),("B","c"),("c","d")})words.Did(a+b,a,b);words.StepBack("d");words.Map(x=>x.ToLowerInvariant());Is(words.Undo,new("Bc","b","c"));Is(words.Redo,new("cd","c","d"));Is(words.StepBack("c"),"b");Is(words.StepBack("b"),"a");Is(words.Undo,null);Is(words.StepForward("a"),"b");
            words.Map(_=>"x");True(words.Undo==null&&words.Redo==null);words.Did("new","x","y");Is(words.StepBack("y"),"x");words.Map(x=>x);Is(words.Redo!.After,"y");Throws<InvalidOperationException>(()=>words.Map(_=>throw new InvalidOperationException()));Is(words.Redo!.After,"y","a failure leaves the steps as they were");
            var given=new List<int[]>{new[]{1}};var copies=new EditHistory<int[]>(same:EqualityComparer<int[]>.Create((a,b)=>a!.SequenceEqual(b!),x=>x.Length),copy:x=>[..x]);copies.Did("",given[0],[2]);copies.Map(x=>{x[0]+=10;given.Add(x);return x;});foreach(var x in given)x[0]=99;Is(string.Join(',',copies.Undo!.Before)+" "+string.Join(',',copies.Undo!.After),"11 12");

            // Two setups, and steps with a plan for the throttle's D, for the stick's T1, for an X56 and with a chord of them. All of them stand or were taken back when D's number turns out to be T1's.
            var map=Map(Pair(fire),Pair(scoop),Pair(heat),Pair(gear,On(x56,"Joy_8",0)),Pair(next,On(pro,"Joy_20",0)),Pair(vision));
            for(var taken=0;taken<=5;taken++)foreach(var order in new[]{true,false})
            {
                var page=new Page(Folder(),()=>map);var steps=new EditHistory<MapDraft>();var means=new List<string>{""};BindingKey P(string model,string token)=>new(DeviceKey.Planned(model).Device,null,token);
                void Did(SlotId id,BindingKey main,params BindingKey[] held){var before=page.Stored;page.Store.SaveHotas(page.All.With(before with{Preset="Pilot",Changes=[..before.Changes.Where(x=>x.Id!=id),new(id,BindingSlot.Empty,new(main.Device,main.DeviceIndex,main.Key,held))]}));steps.Did("",before,page.Stored);means.Add(Means());}
                string Means()=>string.Join(", ",page.Stored.Changes.Select(x=>x.Id.ActionId+"="+string.Join('+',MapEditor.Keys(x).Select(y=>y.IsPlanned?InputDevices.Meant(InputDevices.Find(Model(y.Device))!,page.All.Placed,y.Key)!.Id:y.Device+"#"+y.DeviceIndex+y.Key).Order(StringComparer.Ordinal))));
                Did(First(fire),P(proId,"Joy_7"));Did(First(scoop),P(proId,"Joy_9"));Did(First(heat),P(stickId,"Joy_1"),P(proId,"Joy_7"));Did(First(vision),new(pro,0,"Joy_7"));Did(First(fire),P(stickId,"Joy_2"));
                for(var i=0;i<taken;i++)page.Store.SaveHotas(page.All.With(steps.StepBack(page.Stored)!));var at=5-taken;Is(Means(),means[at]);
                foreach(var (token,control) in order?new[]{("Joy_7","S.T1.UP"),("Joy_41","D")}:[("Joy_41","D"),("Joy_7","S.T1.UP"),("Joy_60","S.T1.UP")])
                {
                    var from=page.All.Placed;page.Place(proId,token,control);steps.Map(x=>InputDevices.Reseat(x,from,page.All.Placed));Is(Means(),means[at],"now "+taken);
                    // All the way back, all the way forward, and to where it stood.
                    int i=at;while(steps.Undo!=null){page.Store.SaveHotas(page.All.With(steps.StepBack(page.Stored)!));Is(Means(),means[--i],token);}Is(i,0);while(steps.Redo!=null){page.Store.SaveHotas(page.All.With(steps.StepForward(page.Stored)!));Is(Means(),means[++i],token);}Is(i,5);if(!order||control=="D"){Is(page.Copy(vision),pro+"#0 Joy_7","a signal stays one");Is(page.Copy(heat),pro+"#0 Joy_41+"+x56+"#0 Joy_1");}
                    while(i>at){page.Store.SaveHotas(page.All.With(steps.StepBack(page.Stored)!));i--;}
                }
            }
            // A step that has nothing of this controller is the very same one.
            var far=new EditHistory<MapDraft>();var x56Only=Done(MapEditor.Assign(map,new(){Preset="Pilot"},Plan(stickId,"Joy_1"),fire));far.Did("X56",new(){Preset="Pilot"},x56Only);far.Map(x=>InputDevices.Reseat(x,[],[new(proId,"Joy_50","D")]));Is(far.Undo!.After,x56Only);
        });
        test("HOTAS doubt: a standard X52 and a Pro in one preset each take their own plan, in any order",()=>
        {
            // The same numbers are other controls on the two models. One chord holds a button of one for a button of the other.
            string Body(string more="")=>Pair(fire)+Pair(scoop)+Pair(vision)+Pair(up)+Pair(next)+AxisOf(throttle)+more;BindingKey P(string model,string token)=>new(DeviceKey.Planned(model).Device,null,token);
            MapDraft Wish(string preset)=>new(){Preset=preset,Changes=[new(First(fire),BindingSlot.Empty,new(P(proId,"Joy_7").Device,null,"Joy_7",[P(oldId,"Joy_7")])),new(First(scoop),BindingSlot.Empty,new(P(oldId,"Joy_31").Device,null,"Joy_31",[])),new(First(vision),BindingSlot.Empty,new(P(proId,"Joy_31").Device,null,"Joy_31",[])),new(AxisSlot(throttle),BindingSlot.Empty,new(P(oldId,"Joy_ZAxis").Device,null,"Joy_ZAxis",[])),new(Second(up),BindingSlot.Empty,new(P(oldId,"Joy_9").Device,null,"Joy_9",[P(proId,"Joy_1")]))]};
            var placed=new PlacedInput[]{new(proId,"Joy_50","D")};var draft=InputDevices.Reseat(Wish("Pilot"),[],placed);var old=new DeviceKey(x52,2);
            foreach(var mine in new[]{new DeviceKey(pro,0),new(pro,null)})
            {
                // The Pro is there twice, so one of them is picked. The standard one is alone.
                string more=Pair(heat,On(x52,"Joy_8",2))+Pair(gear,On(pro,"Joy_8",0),On(pro,"Joy_8"));var map=Map(Body(more));MapDraft One(MapDraft x,string model)=>model==oldId?MapEditor.Settle(map,x,oldId,old,placed):MapEditor.Settle(map,x,proId,mine,placed);
                var a=One(One(draft,oldId),proId);var b=One(One(draft,proId),oldId);Is(a,b);Is(One(One(a,oldId),proId),a);string p=mine.Index==null?pro:pro+"#0",s=x52+"#2";
                string[] All(MapDraft x,ControlMap on)=>[Copied(on,x,fire),Copied(on,x,scoop),Copied(on,x,vision),Copied(on,x,throttle,"Binding"),Copied(on,x,up,"Secondary")];string[] want=[$"{s} Joy_7+{p} Joy_50",s+" Joy_31",p+" Joy_31",s+" Joy_ZAxis",$"{p} Joy_1+{s} Joy_9"];
                Is(string.Join('\n',All(a,map)),string.Join('\n',want));True(MapCheck.Check(map,a,[]).All(x=>!x.StopsCopy));foreach(var half in new[]{One(draft,oldId),One(draft,proId)})Is(MapCheck.Check(map,half,[]).Count(x=>x.Kind==FindingKind.DevicePlanned),1);
                // Through the store, with a pick for the one that is there twice, and after a restart.
                var page=new Page(Folder(),()=>map);page.Place(proId,"Joy_50","D");page.Store.SaveHotas(page.All.With(draft));Is(page.Stops,"DevicePlanned");page.Pick(mine);page=page.Again();Is(page.Shown,a);
                // Room for the chord: the order of the models does not decide it either.
                var full=Map(Body(more)+$"<{yaw}>{Slot("Binding",none)}</{yaw}>"+$"<{"Pause"}>{Slot("Primary",On(pro,"Joy_50",mine.Index),On(x52,"Joy_7",2))}{Slot("Secondary",none)}</{"Pause"}>");var clear=new SlotChange(First("Pause"),full.Action("Pause")!.Primary!,BindingSlot.Empty){For=fire,ForSlot=SlotKind.Primary};var with=draft with{Changes=[..draft.Changes,clear]};
                foreach(var order in new[]{new[]{oldId,proId},[proId,oldId]}){var x=with;foreach(var model in order)x=model==oldId?MapEditor.Settle(full,x,oldId,old,placed):MapEditor.Settle(full,x,proId,mine,placed);True(x.Changes.Contains(clear));Is(Copied(full,x,"Pause"),"");var wrong=with;foreach(var model in order)wrong=model==oldId?MapEditor.Settle(full,wrong,oldId,new(x52,5),placed):MapEditor.Settle(full,wrong,proId,mine,placed);True(!wrong.Changes.Contains(clear));}
                // Carried to another preset with both.
                var custom=Ready(Map(Listed(new Elite()).Start("Custom").Own("Custom.4.2.binds",Preset("Custom",Body(more)))));var keys=new Dictionary<string,DeviceKey?>{[oldId]=old,[proId]=mine};var (made,left)=MapEditor.Carry(custom,draft,keys,placed);Is(left.Count,0);Is(made.Changes,draft.Changes);var end=MapEditor.Settle(custom,MapEditor.Settle(custom,made,proId,mine,placed),oldId,old,placed);Is(string.Join('\n',All(end,custom)),string.Join('\n',want));
                Is(MapEditor.Carry(custom,end,keys,placed).Draft.Changes.Count,5);
            }
            WindowsOnly();var hangar=Joined(Body(Pair(heat,On(x52,"Joy_8",2))+Pair(gear,On(pro,"Joy_8",0))));var ready=MapEditor.Settle(MapOf(hangar),MapEditor.Settle(MapOf(hangar),draft,oldId,old,placed),proId,new(pro,0),placed);
            foreach(var half in new[]{MapEditor.Settle(MapOf(hangar),draft,oldId,old,placed),MapEditor.Settle(MapOf(hangar),draft,proId,new(pro,0),placed)}){var plan=Joins(hangar,half);Is(plan.Problem,SetupProblem.DevicePlanned);Is(hangar.Refused(()=>hangar.Setup.WriteMap(plan with{Problem=SetupProblem.None,Findings=[]})),SetupProblem.DevicePlanned);}
            Put(hangar,ready);var text=hangar.Text("Panel.4.2.binds");Is(Raw(text,fire,"Primary")+", "+Raw(text,scoop,"Primary")+", "+Raw(text,vision,"Primary")+", "+Raw(text,throttle,"Binding"),$"{pro}0 Joy_50, {x52}2 Joy_31, {pro}0 Joy_31, {x52}2 Joy_ZAxis");True(text.Contains($"<Modifier Device=\"{x52}\" DeviceIndex=\"2\" Key=\"Joy_7\" />"));
        });
        test("HOTAS doubt: a long press is not proven to be the short one, for room, for a copy and on the way to another preset",()=>
        {
            static string Long_(string id,string main,bool second=false){var held=$"<{(second?"Secondary":"Primary")} {main}><Hold Value=\"1\"/></{(second?"Secondary":"Primary")}>";return second?$"<{id}>{Slot("Primary",none)}{held}</{id}>":$"<{id}>{held}{Slot("Secondary",none)}</{id}>";}
            string one=On(x56,"Joy_1",0),rest=Pair(vision)+Pair(gear,On(x56,"Joy_8",0))+Pair(next,On(pro,"Joy_8",0));string here=x56+"#0 Joy_1";
            MapDraft Made(ControlMap on,MapDraft planned){var shown=MapEditor.Settle(on,planned,stickId,new(x56,0),[]);var clash=MapCheck.Check(on,shown,[]).Single(x=>x.Kind==FindingKind.Clash);return MapEditor.ToKeep(on,planned,shown,Done(MapCheck.Apply(on,shown,clash,clash.Fixes.Single(x=>x.Kind==FixKind.ClearOther))));}
            var first=Map(Pair(scoop)+Pair(heat,one)+rest);var planned=Done(MapEditor.Assign(Map(Pair(scoop)),new(){Preset="Pilot"},Plan(stickId,"Joy_1"),scoop));var stored=Made(first,planned);MapDraft Show(ControlMap on,MapDraft x)=>MapEditor.Open(on,MapEditor.Settle(on,x,stickId,new(x56,0),[]));
            Is(Copied(first,Show(first,stored),heat),"");
            // Elite gives cargo scoop the trigger itself, in either slot, short or long. Only the short one takes what heat had.
            foreach(var second in new[]{false,true})foreach(var held in new[]{false,true})
            {
                string where=$"{second} {held}";var body=held?Long_(scoop,one,second):second?Pair(scoop,none,one):Pair(scoop,one);var now=Map(body+Pair(heat,one)+rest);var shown=Show(now,stored);string side=second?"Secondary":"Primary";
                var stale=MapCheck.Check(now,shown,[]).Where(x=>x.Kind==FindingKind.Stale).ToArray();Is(stale.Length,held&&!second?1:0,where);if(stale.Length>0)shown=Done(MapCheck.Apply(now,shown,stale[0],stale[0].Fixes.Single(x=>x.Kind==FixKind.LeaveOut)));
                Is(Copied(now,shown,heat),held?here:"",where);Is(Copied(now,shown,scoop,side),(held?"~":"")+here,where);True(MapCheck.Check(now,shown,[]).All(x=>!x.Blocks));
                // Carried there. The wish comes along or is done, and heat loses its input only to a short press.
                var custom=Ready(Map(Listed(new Elite()).Start("Custom").Own("Custom.4.2.binds",Preset("Custom",body+Pair(heat,one)+rest))));foreach(var source in new[]{stored,stored with{Changes=[..stored.Changes.Select(x=>x with{For=null,ForSlot=null})]}})
                {
                    var (come,left)=MapEditor.Carry(custom,source,Who(custom),[]);var copy=Show(custom,come);Is(Copied(custom,copy,heat),held?here:"",where);Is(Copied(custom,copy,scoop,side),(held?"~":"")+here,where);Is(Behind(left),held&&!second?$"{heat}.Primary:Together {scoop}.Primary:Taken":"",where);
                }
            }
            // Long for long is the same press. A long one that is cleared by hand made no room for a short one.
            var both=Map(Pair(scoop)+Long_(heat,one)+rest);var wish=new SlotChange(First(scoop),BindingSlot.Empty,new(DeviceKey.Planned(stickId).Device,null,"Joy_1",[],true));var gone=new SlotChange(First(heat),both.Action(heat)!.Primary!,BindingSlot.Empty);True(gone.Before.Hold);var target=Ready(Map(Listed(new Elite()).Start("Custom").Own("Custom.4.2.binds",Preset("Custom",Pair(scoop)+Long_(heat,one)+rest))));
            foreach(var held in new[]{true,false}){var draft=new MapDraft{Preset="Pilot",Changes=[wish with{After=wish.After with{Hold=held}},gone.Room(First(scoop))]};Is(Copied(both,Show(both,draft),heat),held?"":"~"+here);var (come,left)=MapEditor.Carry(target,draft with{Changes=[..draft.Changes.Select(x=>x with{For=null,ForSlot=null})]},Who(target),[]);Is(come.Changes.Count,held?2:1);Is(Behind(left),held?"":$"{heat}.Primary:OtherController");}
            // A modifier held for a long press, with the two parts of an X52.
            string chord=Slot("Primary",On(pro,"Joy_1",0),On(pro,"Joy_7",0));var parts=Map(Pair(scoop)+$"<{heat}>{chord}{Slot("Secondary",none)}</{heat}>"+rest);var mine=new BindingSlot(pro,0,"Joy_1",[new(pro,0,"Joy_7")]);foreach(var held in new[]{true,false}){var draft=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,mine with{Hold=held}),new SlotChange(First(heat),mine,BindingSlot.Empty).Room(First(scoop))]};Is(Copied(parts,draft,heat),held?pro+"#0 Joy_7+"+pro+"#0 Joy_1":"");}
            // A chord of both X52 models, of which one is not settled. The other half alone is not the press, so nothing is done yet.
            var two=Ready(Map(Listed(new Elite()).Start("Custom").Own("Custom.4.2.binds",Preset("Custom",Pair(scoop,none,On(pro,"Joy_1",0))+Pair(gear,On(x52,"Joy_8",0),On(x52,"Joy_8",1))))));var open=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,new(DeviceKey.Planned(proId).Device,null,"Joy_1",[new(DeviceKey.Planned(oldId).Device,null,"Joy_7")]))]};Is(MapEditor.Carry(two,open,Who(two),[]).Draft.Changes,open.Changes);
            WindowsOnly();
            // Both writers, and what the panel's writer takes over from the receipt.
            foreach(var held in new[]{true,false})foreach(var byPanel in new[]{true,false})
            {
                var hangar=Joined(Pair(scoop)+Pair(heat,one)+rest,("COWL",Key(vision,"Key_F5")));Put(hangar,Show(MapOf(hangar),stored));string Both(){var text=hangar.Text("Panel.4.2.binds");return Press_(XDocument.Parse(text).Root!.Element(scoop)!.Element("Primary")!)+", "+Press_(XDocument.Parse(text).Root!.Element(heat)!.Element("Primary")!);}Is(Both(),here+", ");
                hangar.Put("Pilot.4.2.binds",Preset("Pilot",(held?Long_(scoop,one):Pair(scoop,one))+Pair(heat,one)+rest));if(byPanel)hangar.Write();
                else{var map=MapOf(hangar);var shown=Show(map,stored);if(held){Is(Joins(hangar,shown).Problem,SetupProblem.StaleChange);shown=Done(MapEditor.Revert(map,shown,[First(scoop)]));}shown=Done(MapEditor.Assign(map,shown,In(x56,"Joy_3",0),vision,SlotKind.Secondary));Put(hangar,shown);}
                Is(Both(),held?$"~{here}, {here}":here+", ",$"{held} {byPanel}");
            }
        });
        test("HOTAS doubt: a pick stays the pilot's word when the preset names no controller of the model, whatever else is edited",()=>
        {
            foreach(var listed in new[]{true,false})foreach(var (mine,other) in new[]{(new DeviceKey(x56,0),new DeviceKey(x56,1)),(new(x56,1),new(x56,0)),(new(x56,null),new(x56,1))})foreach(var left in new[]{"none","the other one","the picked one"})
            {
                string where=$"{listed} {mine.Index} {left}";string Body(params DeviceKey[] all)=>Pair(fire)+Pair(scoop)+Pair(vision)+string.Concat(all.Select((x,i)=>Pair(i==0?gear:heat,On(x.Device,"Joy_8",x.Index))));ControlMap Read(string body)=>Ready(Map((listed?Listed(new Elite()):new Elite()).Start("Pilot").Own("Pilot.4.2.binds",Preset("Pilot",body))));string Key(DeviceKey x)=>x.Device+(x.Index is {} i?"#"+i:"");
                var now=Read(Body(mine,other));var root=Folder();var page=new Page(root,()=>now);page.Keep(new(){Preset="Pilot",Changes=[new(First(fire),BindingSlot.Empty,new(DeviceKey.Planned(stickId).Device,null,"Joy_1",[]))]});page.Pick(other);page.Put(stickId,"A",scoop);page.Pick(mine);Is(page.Copy(fire)+", "+page.Copy(scoop),$"{Key(mine)} Joy_1, {Key(other)} Joy_2");
                now=Read(left=="none"?Body():left=="the other one"?Body(other):Body(mine));page=page.Again();var choice=InputDevices.Identify(now,page.Stored,[stickId],page.All.Picked[stickId]);
                switch(left)
                {
                    case "none":
                        // The page still has the picked one, as an assumption. Nothing goes to the number of the other edit.
                        Is(choice.Key,mine,where);True(choice is{Assumed:true,Planned:false,Match:DeviceMatch.None,Candidates.Count:0});Is(page.Shown.Changes.Single(x=>x.Id.ActionId==fire).After.Main,new BindingKey(x56,mine.Index,"Joy_1"));Is(page.Shown.Changes.Single(x=>x.Id.ActionId==scoop).After.DeviceIndex,other.Index);
                        Is(page.Copy(fire)+", "+page.Copy(scoop),$"{Key(mine)} Joy_1, {Key(other)} Joy_2",where);
                        // Two entries that this preset has never named are too much to write. One is enough of a word, when Elite knows the name.
                        True(page.Stops.Contains("DeviceUnclear"),where);Is(page.Stops.Contains("DeviceNotListed"),!listed);var alone=page.Shown with{Changes=[..page.Shown.Changes.Where(x=>x.Id.ActionId==fire)]};Is(MapCheck.Check(now,alone,[]).Any(x=>x.StopsCopy),!listed,where);
                        page.Put(stickId,"B",vision);Is(page.Shown.Changes.Single(x=>x.Id.ActionId==vision).After.Main,new BindingKey(x56,mine.Index,"Joy_3"),where);break;
                    case "the other one":Is(choice.Key,null,where);Is(choice.Candidates.Single().Key,other);True(page.Stops.Contains("DevicePlanned"),where);break;
                    default:Is(choice.Key,mine,where);Is(choice.Assumed,false);break;
                }
                // Both are back, and the pilot picks anew.
                now=Read(Body(mine,other));Is(page.Copy(fire),Key(mine)+" Joy_1",where);page.Pick(other);Is(page.Copy(fire)+", "+page.Copy(scoop),$"{Key(other)} Joy_1, {Key(other)} Joy_2",where);if(left=="none")Is(page.Copy(vision),Key(mine.Index==null?other:mine)+" Joy_3",where);
            }
            // Without a pick it is as before: the one the pilot has worked with. A pick of another model says nothing, and one of two models asked for together does.
            var bare=Map(Pair(fire));var draft=new MapDraft{Preset="Pilot",Changes=[new(First(fire),BindingSlot.Empty,new(x56,1,"Joy_2",[]))]};Is(InputDevices.Identify(bare,draft,[stickId],null).Key,new DeviceKey(x56,1));Is(InputDevices.Identify(bare,draft,[stickId],new(pro,0)).Key,new DeviceKey(x56,1));Is(InputDevices.Identify(bare,draft,[oldId,proId],new(pro,0)).Key,new DeviceKey(pro,0));Is(InputDevices.Identify(bare,draft,[stickId],DeviceKey.Planned(stickId)).Key,new DeviceKey(x56,1));
        });
        test("HOTAS doubt: one input takes the name of its controller by the same rule as a whole draft",()=>
        {
            var found=Map(Pair(fire),Pair(gear,On(x56,"Joy_8",0)));var key=new DeviceKey(x56,0);var raw=Map(Pair(fire),Pair(gear,On("07382221","Joy_8",0)));var both=Map(Pair(fire),Pair(gear,On(x56,"Joy_8",0),On(x56,"Joy_8")));InputRef Now(ControlMap map,InputRef x,DeviceKey to,params PlacedInput[] placed)=>MapEditor.Settle(map,x,to,placed);
            // Planned, and named by Elite's list alone. A direction of an axis stays one.
            Is(Now(found,Plan(stickId,"Joy_1"),key),new(key,"Joy_1"));Is(Now(found,In(x56,"Neg_Joy_XAxis"),key),new(key,"Neg_Joy_XAxis"));Is(Now(found,Plan(stickId,"?TRIGGER"),key,new PlacedInput(stickId,"Joy_50","TRIGGER")),new(key,"Joy_50"));
            // Nothing is said about another name or number, another model, an entry of its own, a signal nobody knows, and by a key that is a plan itself.
            foreach(var (map,x,to) in new[]{(raw,In(x56,"Joy_1",0),new("07382221",0)),(raw,In(x56,"Joy_1"),new("07382221",0)),(found,In(x56,"Joy_1",1),key),(found,Plan(proId,"Joy_1"),key),(found,In(pad,"Joy_1"),key),(both,In(x56,"Joy_1"),key),(found,Plan(stickId,"Joy_1"),DeviceKey.Planned(stickId)),(found,In(x56,"Joy_1"),new(pad,null))})Is(Now(map,x,to),x);Is(Now(found,Plan(stickId,"?TRIGGER"),key,new PlacedInput(stickId,"Joy_1","A")),Plan(stickId,"?TRIGGER"));
            foreach(var x in new[]{Plan(stickId,"Joy_1"),In(x56,"Joy_1"),In(x56,"Joy_1",1)}){var change=new SlotChange(First(fire),BindingSlot.Empty,new(x.Device.Device,x.Device.Index,x.Token,[]));var one=Now(found,x,key);Is(MapEditor.Settle(found,new MapDraft{Preset="Pilot",Changes=[change]},stickId,key,[]).Changes[0].After.Main,new BindingKey(one.Device.Device,one.Device.Index,one.Token));}
        });
        test("HOTAS doubt: when the picked controller has left the preset, the other one is not taken for it",()=>
        {
            var both=Map(Pair(fire),Pair(gear,On(x56,"Joy_8",0)),Pair(heat,On(x56,"Joy_8",1)));var now=both;var page=new Page(Folder(),()=>now);page.Keep(new(){Preset="Pilot",Changes=[new(First(fire),BindingSlot.Empty,new(DeviceKey.Planned(stickId).Device,null,"Joy_1",[]))]});page.Pick(new(x56,1));Is(page.Copy(fire),x56+"#1 Joy_1");
            now=Map(Pair(fire),Pair(gear,On(x56,"Joy_8",0)),Pair(heat));var found=InputDevices.Match(now,[stickId],new(x56,1));Is(found.Match,DeviceMatch.Several);Is(found.Key,null);Is(found.Candidates.Single().Key,new DeviceKey(x56,0));Is(page.Stops,"DevicePlanned");page.Pick(new(x56,0));Is(page.Copy(fire),x56+"#0 Joy_1");
            // The same one in other letters, a pick of another model, and no pick at all. Under its other name only the pilot can say that it is the same.
            var raw=Map(Pair(fire),Pair(gear,On("07382221","Joy_8",1)));foreach(var pick in new DeviceKey?[]{new("07382221",1),new(pro,0),null})Is(InputDevices.Match(raw,[stickId,proId],pick).Key,new DeviceKey("07382221",1),pick?.Device??"");foreach(var pick in new DeviceKey[]{new(x56,1),new(x56,0),new(x56,null)})Is(InputDevices.Match(raw,[stickId],pick).Key,null);Is(InputDevices.Match(both,[stickId],null).Key,null);Is(InputDevices.Match(Map(Pair(gear,On(x56,"Joy_8",1))),[stickId],new(x56.ToUpperInvariant(),1)).Key,new DeviceKey(x56,1));
        });
        test("HOTAS doubt: what an edit leaves alone finds its own way back, also beside the same button of another controller",()=>
        {
            // One button number three times in one chord and its neighbour: planned, on another stick of the model, and on the throttle.
            var map=Map(Pair(fire),Pair(scoop),Pair(gear,On(x56,"Joy_8",0)),Pair(heat,On(x56,"Joy_8",1)),Pair(next,On(pro,"Joy_8",0)));BindingKey plan=new(DeviceKey.Planned(stickId).Device,null,"Joy_1"),other=new(x56,1,"Joy_1"),far=new(pro,0,"Joy_5");
            foreach(var main in new[]{plan,other})
            {
                var held=main==plan?other:plan;var stored=new MapDraft{Preset="Pilot",Changes=[new(First(fire),BindingSlot.Empty,new(main.Device,main.DeviceIndex,main.Key,[held,far]))]};var shown=MapEditor.Settle(map,stored,stickId,new(x56,0),[]);var next_=Done(MapEditor.Move(map,shown,In(pro,"Joy_5",0),In(pro,"Joy_6",0)));
                Is(MapEditor.ToKeep(map,stored,shown,next_).Changes[0].After,new BindingSlot(main.Device,main.DeviceIndex,main.Key,[held,far with{Key="Joy_6"}]));
            }
            // A swap of two buttons, one of them planned in one slot and a signal in another. The plan is kept, whatever the order of the actions.
            foreach(var (planned,signal) in new[]{(fire,scoop),(scoop,fire)})
            {
                var stored=new MapDraft{Preset="Pilot",Changes=[new(First(planned),BindingSlot.Empty,new(plan.Device,null,"Joy_1",[])),new(First(signal),BindingSlot.Empty,new(x56,0,"Joy_1",[far])),new(First("Pause"),BindingSlot.Empty,new(x56,0,"Joy_2",[]))]};var wide=Map(Pair(fire),Pair(scoop),Pair(gear,On(x56,"Joy_8",0)),Pair("Pause"));
                var shown=MapEditor.Settle(wide,stored,stickId,new(x56,0),[]);var kept=MapEditor.ToKeep(wide,stored,shown,Done(MapEditor.Move(wide,shown,In(x56,"Joy_1",0),In(x56,"Joy_2",0),null,true)));Is(kept.Changes.Single(x=>x.Id==First("Pause")).After.Main,plan);
            }
            // The two inputs of a chord change places, and a third slot takes part.
            var three=Map(Pair(fire),Pair(scoop),Pair(gear,On(x56,"Joy_8",0)));var chord=new MapDraft{Preset="Pilot",Changes=[new(First(fire),BindingSlot.Empty,new(plan.Device,null,"Joy_1",[plan with{Key="Joy_2"}])),new(First(scoop),BindingSlot.Empty,new(plan.Device,null,"Joy_2",[]))]};var seen=MapEditor.Settle(three,chord,stickId,new(x56,0),[]);
            var turned=MapEditor.ToKeep(three,chord,seen,Done(MapEditor.Move(three,seen,In(x56,"Joy_1",0),In(x56,"Joy_2",0),null,true)));Is(turned.Changes.Single(x=>x.Id==First(fire)).After,new BindingSlot(plan.Device,null,"Joy_2",[plan]));Is(turned.Changes.Single(x=>x.Id==First(scoop)).After.Main,plan);
        });
    }
}
