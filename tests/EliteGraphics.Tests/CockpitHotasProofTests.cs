using System.Xml.Linq;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

/// <summary>Only exactly equal acts: the same name, number and token. What may be equal asks or refuses, whatever Elite's list says.</summary>
static partial class CockpitTests
{
    static void HotasProofs(Action<string,Action> test)
    {
        // What the list can say about a raw ID. Null: there is no list. None of it may make a difference.
        static IReadOnlyDictionary<string,string>? Rows(string what,string raw,string name)=>what switch{"none"=>null,"no row"=>new Dictionary<string,string>{["12345678"]=name},"other"=>new Dictionary<string,string>{[raw]="SomethingElse"},_=>new Dictionary<string,string>{[raw]=name}};string[] lists=["none","no row","other","same"];
        (string Name,string Id,string[] Raw)[] models=[(x56,stickId,["07382221"]),(pro,proId,["06A30762"]),(x52,oldId,["06A30255","06A3075C"])];

        test("HOTAS proof: a raw name beside the name of its model is a maybe, and two raw names are two",()=>
        {
            foreach(var (name,raw) in models.SelectMany(x=>x.Raw.Select(y=>(x.Name,y))).Append(("vJoy","1234BEAD")))foreach(var (a,b) in new[]{(raw,name),(name,raw.ToLowerInvariant())})
                foreach(var (x,y,want) in new (int?,int?,Together)[]{(1,1,Together.Unsure),(null,null,Together.Unsure),(null,1,Together.Unsure),(1,null,Together.Unsure),(0,1,Together.No)})Is(InputDevices.SameController(new(a,x),new(b,y)),want,$"{a} {x} {b} {y}");
            Is(InputDevices.SameController(new("06A30255",0),new("06A3075C",0)),Together.No);Is(InputDevices.SameController(new("06A30255",null),new("06A3075C",null)),Together.No);Is(InputDevices.SameController(new(x52,0),new(pro,0)),Together.No);Is(InputDevices.SameController(new("SomePad",0),new("OtherPad",0)),Together.No);
            Is(InputDevices.SameController(new(x52,0),new(x52.ToLowerInvariant(),0)),Together.Yes);Is(InputDevices.SameController(new(x52,null),new(x52,null)),Together.Yes);Is(InputDevices.SameController(new(x52,null),new(x52,0)),Together.Unsure);Is(InputDevices.SameController(new(x52,1),new(x52,0)),Together.No);
            foreach(var name in new[]{x52,"06A30255"})Is(InputDevices.SameController(DeviceKey.Planned(oldId),new(name,0)),Together.Unsure,"a plan can be any of them");Is(InputDevices.SameController(DeviceKey.Planned(oldId),new(pro,0)),Together.No);
        });
        test("HOTAS proof: a pick, a change and an open question never move to another name, and the page asks once",()=>
        {
            foreach(var (name,id,raws) in models)foreach(var raw in raws)foreach(var (mine,now) in new[]{(name,raw),(raw,name)})foreach(var index in new int?[]{0,null})foreach(var what in lists)
            {
                // The pilot has worked with one name, and the preset has the other one now. One change was made with the name, one is a plan, one is for another number.
                string where=$"{what} {mine} > {now} {index}",n=index==null?"":"#0";var there=new DeviceKey(now,index);var picked=new DeviceKey(mine,index);var map=Map(Pair(scoop)+Pair(fire)+Pair(heat)+Pair(gear,On(now,"Joy_8",index))) with{Listed=Rows(what,raw,name)};
                var page=new Page(Folder(),()=>map);page.Store.SaveHotas(page.All.With(new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,new(mine,index,"Joy_7",[new(mine,index,"Joy_3")])),new(First(fire),BindingSlot.Empty,new(DeviceKey.Planned(id).Device,null,"Joy_1",[])),new(First(heat),BindingSlot.Empty,new(mine,1,"Joy_9",[]))]}));page.Pick(picked);page=page.Again();
                var found=InputDevices.Identify(map,page.Stored,[id],picked);Is(found.Key,null,where);Is(found.Match,DeviceMatch.Several,where);Is(found.Candidates.Single().Key,there);
                string At(string action)=>Text_(page.Shown.Changes.Single(x=>x.Id.ActionId==action).After);string old=$"{mine}{n} Joy_3+{mine}{n} Joy_7",next_=$"{now}{n} Joy_3+{now}{n} Joy_7";
                Is(At(scoop),old,where);Is(At(heat),mine+"#1 Joy_9");Is(At(fire),DeviceKey.Planned(id).Device+" Joy_1",where);True(page.Stops.Contains("DeviceElsewhere"),where);
                foreach(var number in new int?[]{0,1,null})Is(MapEditor.Settle(map,new InputRef(new(mine,number),"Joy_2"),there,[]),new InputRef(new(mine,number),"Joy_2"),where);
                // The pilot picks the one that is there. The plan goes to it. What was made for the other name still waits, and the fix is the pilot's own word.
                page.Pick(there);page=page.Again();Is(At(fire),now+n+" Joy_1",where);Is(At(scoop),old,where);page.Do(x=>MapEditor.Revert(map,x,[First(heat)]));
                var waits=page.Said().Single(x=>x.StopsCopy);Is(waits.Kind,FindingKind.DeviceElsewhere,where);Is(waits.Device,picked);page.Do(x=>MapCheck.Apply(map,x,waits,waits.Fixes.Single()));
                Is(page.Stops,"");Is(page.Copy(scoop),next_,where);Is(page.Copy(fire),now+n+" Joy_1",where);Is(page.Copy(gear),now+n+" Joy_8");Is(page.Again().Copy(scoop),next_,where);
            }
            // The writer with a list of its own, in the bytes of the copy.
            WindowsOnly();foreach(var (name,id,raws) in models)foreach(var raw in raws)foreach(var what in lists)
            {
                var hangar=Joined(Pair(scoop)+Pair(gear,On(raw,"Joy_8",0)));var file=Path.Combine(hangar.Game,"ControlSchemes","DeviceMappings.xml");if(what=="none")File.Delete(file);else File.WriteAllText(file,"<Root>"+string.Concat(Rows(what,raw,name)!.Select(x=>$"<{x.Value}><PID>{x.Key[4..]}</PID><VID>{x.Key[..4]}</VID></{x.Value}>"))+"</Root>");
                var draft=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,new(name,0,"Joy_7",[]))]};Is(MapEditor.Settle(MapOf(hangar),draft,id,new(raw,0),[]),draft);var plan=Joins(hangar,draft);Is(plan.Problem,SetupProblem.DeviceElsewhere,what);Is(hangar.Refused(()=>hangar.Setup.WriteMap(plan)),SetupProblem.DeviceElsewhere);True(!File.Exists(hangar.At("Panel.4.2.binds")));
                var waits=plan.Findings.Single(x=>x.Kind==FindingKind.DeviceElsewhere);Put(hangar,Done(MapCheck.Apply(MapOf(hangar),draft,waits,waits.Fixes.Single())));Is(Press_(XDocument.Parse(hangar.Text("Panel.4.2.binds")).Root!.Element(scoop)!.Element("Primary")!),raw+"#0 Joy_7");
            }
        });
        test("HOTAS proof: on the way to another preset a change keeps its name, and another name there proves nothing",()=>
        {
            foreach(var (name,id,raws) in models)foreach(var raw in raws)foreach(var (mine,now) in new[]{(name,raw),(raw,name)})foreach(var what in lists)
            {
                string where=$"{what} {mine} > {now}";ControlMap Of(string body)=>Ready(Map(new Elite().Start("Custom").Own("Custom.4.2.binds",Preset("Custom",body)))) with{Listed=Rows(what,raw,name)};
                var wish=new SlotChange(First(scoop),BindingSlot.Empty,new(mine,0,"Joy_7",[]));var source=new MapDraft{Preset="Pilot",Changes=[wish]};var keys=new Dictionary<string,DeviceKey?>{[id]=new(now,0)};
                var bare=Of(Pair(scoop)+Pair(gear,On(now,"Joy_8",0)));var (come,left)=MapEditor.Carry(bare,source,keys,[]);Is(left.Count,0);Is(come.Changes.Single(),wish);Is(MapEditor.Settle(bare,come,id,new(now,0),[]),come);Is(Copied(bare,come,scoop),mine+"#0 Joy_7",where);True(MapCheck.Check(bare,come,[]).Any(x=>x.Kind==FindingKind.DeviceElsewhere),where);
                // The action has it there under the other name. In the same slot the pilot decides again, and in the other one the copy waits.
                foreach(var second in new[]{false,true}){var has=Of((second?Pair(scoop,none,On(now,"Joy_7",0)):Pair(scoop,On(now,"Joy_7",0)))+Pair(gear,On(now,"Joy_8",0)));var (made,behind)=MapEditor.Carry(has,source,keys,[]);Is(made.Changes.Count,second?1:0,where);Is(Behind(behind),second?"":$"{scoop}.Primary:Taken",where);Is(Say(has,made).Contains("DeviceUnclear!"),second,where);}
                // A clear comes only with a wish that takes that very input there.
                var clear=new SlotChange(First(heat),new(now,0,"Joy_7",[]),BindingSlot.Empty);var full=Of(Pair(scoop)+Pair(heat,On(now,"Joy_7",0))+Pair(gear,On(now,"Joy_8",0)));foreach(var byFix in new[]{true,false})
                {
                    var (made,behind)=MapEditor.Carry(full,source with{Changes=[wish,byFix?clear.Room(First(scoop)):clear]},keys,[]);Is(Behind(behind),$"{heat}.Primary:OtherController",where);Is(Copied(full,made,heat),now+"#0 Joy_7",where);
                }
            }
        });
        test("HOTAS proof: changes for both raw names of an X52 never become one controller",()=>
        {
            var both=new Dictionary<string,string>{["06A30255"]=x52,["06A3075C"]=x52};string a="06A30255",b="06A3075C";var there=new DeviceKey(x52,0);var map=Map(Pair(scoop)+Pair(fire)+Pair(gear,On(x52,"Joy_8",0))) with{Listed=both};
            SlotChange Wish(string action,string device,int? index=0)=>new(First(action),BindingSlot.Empty,new(device,index,"Joy_7",[]));MapDraft Draft(params SlotChange[] all)=>new(){Preset="Pilot",Changes=all};var two=Draft(Wish(scoop,a),Wish(fire,b));
            Finding[] Waits(ControlMap on,MapDraft x)=>[..MapCheck.Check(on,x,[]).Where(y=>y.Kind==FindingKind.DeviceElsewhere)];Is(MapEditor.Settle(map,two,oldId,there,[]),two);Is(MapEditor.Carry(map,two,new Dictionary<string,DeviceKey?>{[oldId]=there},[]).Draft,two);
            // The preset's name can be either of them, so neither has the fix, also when one has no number. Alone, or with one that cannot be meant, the pilot can say it.
            foreach(var index in new int?[]{0,null})foreach(var x in Waits(map,Draft(Wish(scoop,a),Wish(fire,b,index)))){Is(x.Fixes.Count,0);Is(MapCheck.Apply(map,Draft(Wish(scoop,a),Wish(fire,b,index)),x,new(FixKind.UseNamed,x.One.ActionId==scoop?First(scoop):First(fire)){Device=x.Device,Goal=there}).Problem,EditProblem.NothingToMove);}
            foreach(var x in new[]{Draft(Wish(scoop,a)),Draft(Wish(scoop,b)),Draft(Wish(scoop,a),Wish(fire,b,1))}){var one=Waits(map,x).Single(y=>y.One.ActionId==scoop);Is(Copied(map,Done(MapCheck.Apply(map,x,one,one.Fixes.Single())),scoop),x52+"#0 Joy_7");}
            // An open question on one of them stays one while the other is kept, all the way into the copy.
            var page=new Page(Folder(),()=>map);page.Store.SaveHotas(page.All.With(Draft(Wish(scoop,b))));var open=MapEditor.Settle(map,new InputRef(new(a,0),"Joy_7"),there,[]);Is(open.Device,new DeviceKey(a,0));page.Do(x=>MapEditor.Assign(map,x,open,fire));Is(page.Copy(scoop)+", "+page.Copy(fire),$"{b}#0 Joy_7, {a}#0 Joy_7");Is(page.Stops,"DeviceElsewhere DeviceElsewhere");
            // The preset has none. Changes under names that are two controllers wait for the list alone, and under names that can be one they wait for the pilot.
            foreach(var (one,other,unclear) in new[]{(a,b,false),(x52,a,true),(x52,pro,false)}){var none_=Map(Pair(scoop)+Pair(fire)) with{Listed=both};Is(Say(none_,Draft(Wish(scoop,one),Wish(fire,other))).Contains("DeviceUnclear!"),unclear,$"{one} {other}");}
            // The preset has both raw names. Each change stays with its own.
            var raw=Map(Pair(scoop)+Pair(fire)+Pair(gear,On(a,"Joy_8",0),On(b,"Joy_8",0))) with{Listed=both};foreach(var key in new[]{a,b})Is(MapEditor.Settle(raw,two,oldId,new(key,0),[]),two);Is(Copied(raw,two,scoop),a+"#0 Joy_7");Is(Copied(raw,two,fire),b+"#0 Joy_7");True(MapCheck.Check(raw,two,[]).All(x=>!x.StopsCopy));
        });
        test("HOTAS proof: no press holds what could be itself, and no action gets what it could have already",()=>
        {
            // Mine is in the preset, and the other one is new beside it. Maybe refuses, two controllers do not, and neither does an axis beside its direction.
            (string Device,int? Index)[] all=[(x56,0),(x56,null),(x56,1),("07382221",0),("07382221",1),(pro,0),(x52,0),("06A30255",0),("06A3075C",0)];foreach(var mine in all)foreach(var other in all)
            {
                var want=InputDevices.SameController(new(mine.Device,mine.Index),new(other.Device,other.Index));var refused=want!=Together.No;string where=$"{mine} {other}";string At(string token)=>On(mine.Device,token,mine.Index);var to=In(other.Device,"Joy_7",other.Index);string Said((string Device,int? Index) x,string token)=>x.Device+(x.Index==null?"":"#"+x.Index)+" "+token;
                var map=Map(Pair(scoop,At("Joy_7"))+Pair(fire,On("SomePad","Joy_1"))+Chorded(heat,On("SomePad","Joy_1"),At("Joy_7"))+Chorded(next,At("Joy_7"),On("SomePad","Joy_1"))+Pair(vision,On(other.Device,"Joy_8",other.Index))+Pair(gear,On("SomePad","Joy_2"),At("Joy_7")));var draft=new MapDraft{Preset="Pilot"};
                // The free slot, a named one, and both of them full.
                Is(MapEditor.Assign(map,draft,to,scoop).Problem,refused?EditProblem.SameInput:EditProblem.None,where);Is(MapEditor.Assign(map,draft,to,scoop,SlotKind.Secondary).Problem,refused?EditProblem.SameInput:EditProblem.None,where);Is(MapEditor.Assign(map,draft,to,gear).Problem,refused?EditProblem.SameInput:EditProblem.NeedsSlot,where);Is(MapEditor.Assign(map,draft,to,gear,SlotKind.Primary).Problem,refused?EditProblem.SameInput:EditProblem.None,where);
                // In its place it is a new choice and no second one.
                if(want!=Together.Yes)Is(Copied(map,Done(MapEditor.Assign(map,draft,to,scoop,SlotKind.Primary)),scoop),Said(other,"Joy_7"),where);
                // The input of a chord goes where its held one is, and the held one to the input.
                foreach(var action in new[]{heat,next}){var moved=MapEditor.Move(map,draft,In("SomePad","Joy_1"),to,[First(action)]);Is(moved.Problem,refused?EditProblem.SameInput:EditProblem.None,where+action);if(!refused)Is(Copied(map,moved.Draft,action),action==heat?$"{Said(mine,"Joy_7")}+{Said(other,"Joy_7")}":$"{Said(other,"Joy_7")}+{Said(mine,"Joy_7")}",where);}
                // One slot of an action moves beside the other one. An action that could have it twice is left alone, and the others move.
                var step=MapEditor.Move(map,draft,In("SomePad","Joy_2"),to);Is(step.Problem,refused?EditProblem.NothingToMove:EditProblem.None,where);var half=MapEditor.Move(map,draft,In("SomePad","Joy_1"),to,[First(fire),First(gear)]);Is(Copied(map,Done(half),fire),Said(other,"Joy_7"),where);
                // What a draft has from before asks, and what the preset has itself does not.
                if(want==Together.Unsure)
                {
                    var key=new BindingKey(other.Device,other.Index,"Joy_7");var mixed=new SlotChange(Second(scoop),BindingSlot.Empty,new(key.Device,key.DeviceIndex,key.Key,[]));var chord=new SlotChange(First(fire),map.Action(fire)!.Primary!,new(mine.Device,mine.Index,"Joy_7",[key]));
                    foreach(var x in new[]{mixed,chord})True(MapCheck.Check(map,draft with{Changes=[x]},[]).Any(y=>y is{Kind:FindingKind.DeviceUnclear,Blocks:true,Fixes.Count:0}&&y.One.ActionId==x.Id.ActionId),where);
                    var own=Map(Pair(scoop,At("Joy_7"),On(other.Device,"Joy_7",other.Index))+Chorded(heat,On(other.Device,"Joy_7",other.Index),At("Joy_7"))+Pair(fire));Is(Say(own,Done(MapEditor.Assign(own,draft,In(mine.Device,"Joy_9",mine.Index),fire))),"",where);Is(Copied(own,Done(MapEditor.Clear(own,draft,[First(scoop)])),scoop,"Secondary"),Said(other,"Joy_7"));
                }
            }
            // An action that has it twice in the preset can have another one of the three names in a slot, and nobody asks. A plan that could be what the other slot has asks until it has a name.
            var three=Map(Pair(scoop,On(x56,"Joy_7",0),On("07382221","Joy_7",0))+Pair(fire,none,On(x56,"Joy_7",0))+Pair(gear,On(x56,"Joy_8")));Is(Say(three,Done(MapEditor.Assign(three,new(){Preset="Pilot"},In(x56,"Joy_7"),scoop,SlotKind.Primary))).Contains("DeviceUnclear"),false);
            var plan=new MapDraft{Preset="Pilot",Changes=[new(First(fire),BindingSlot.Empty,new(DeviceKey.Planned(stickId).Device,null,"Joy_7",[]))]};True(Say(three,plan).Contains($"DeviceUnclear! {fire}.Primary*"));Is(MapEditor.Settle(three,plan,stickId,new(x56,0),[]).Changes.Count,0);True(Say(three,MapEditor.Settle(three,plan,stickId,new("07382221",0),[])).Contains($"DeviceUnclear! {fire}.Primary*"));
            // The axis itself beside one of its directions, as before.
            var axis=Map(Chorded(fire,On(x56,"Joy_1",0),On(x56,"Joy_XAxis",0))+Pair(gear,On("07382221","Joy_8",0)));Is(MapEditor.Move(axis,new(){Preset="Pilot"},In(x56,"Joy_1",0),In(x56,"Pos_Joy_XAxis",0)).Problem,EditProblem.None);Is(MapEditor.Move(axis,new(){Preset="Pilot"},In(x56,"Joy_1",0),In("07382221","Pos_Joy_XAxis",0)).Problem,EditProblem.None);
            // The fixes. Use the named one, use the other slot and swap are not offered where that would come of it, and do nothing when asked.
            string raw="07382221";var goal=Map(Pair(scoop)+Pair(gear,On(raw,"Joy_8",0)));var pair=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,new(x56,1,"Joy_7",[])),new(Second(scoop),BindingSlot.Empty,new(x56,0,"Joy_7",[]))]};
            var waits=MapCheck.Check(goal,pair,[]).Where(x=>x.Kind==FindingKind.DeviceElsewhere).ToDictionary(x=>x.Device!.Index!.Value);Is(waits[1].Fixes.Count,0,"beside the other one under number 0");Is(Done(MapCheck.Apply(goal,pair,waits[0],waits[0].Fixes.Single())).Changes.Count,2);
            var taken=Map(Pair(scoop,On(raw,"Joy_7",0))+Pair(heat,On(x56,"Joy_1",0),On(x56,"Joy_7",0))+Pair(gear,On(raw,"Joy_8",0)));var wanted=Done(MapEditor.Assign(taken,new(){Preset="Pilot"},In(x56,"Joy_1",0),scoop,SlotKind.Primary));var clash=MapCheck.Check(taken,wanted,[]).Single(x=>x.Kind==FindingKind.Clash&&x.Blocks);True(clash.Fixes.All(x=>x.Kind!=FixKind.Swap));Is(MapCheck.Apply(taken,wanted,clash,new(FixKind.Swap,First(heat))).Problem,EditProblem.SameInput);
            var swap=Map(Pair(scoop,On(raw,"Joy_7",0))+Pair(heat,On(x56,"Joy_1",0))+Pair(gear,On(raw,"Joy_8",0)));clash=MapCheck.Check(swap,wanted,[]).Single(x=>x.Kind==FindingKind.Clash&&x.Blocks);Is(Copied(swap,Done(MapCheck.Apply(swap,wanted,clash,clash.Fixes.Single(x=>x.Kind==FixKind.Swap))),heat),raw+"#0 Joy_7","alone it is offered");
            var keys=Map($"<{vision}>{Slot("Primary",Keyboard("Key_A"))}{Slot("Secondary",none)}</{vision}>"+Pair(gear,On(raw,"Joy_8",0)));var press=MapCheck.Check(keys,Done(MapEditor.Assign(keys,new(){Preset="Pilot"},In(raw,"Joy_7",0),vision,SlotKind.Primary)),[Cowl(vision,"Key_A")]).Single(x=>x.Kind==FindingKind.PanelLoses);True(press.Fixes.Any(x=>x.Kind==FixKind.UseOtherSlot));
        });
        test("HOTAS proof: an axis meets its directions, and that empties nothing and leaves nothing out",()=>
        {
            // The input itself and a held one, the whole axis and one direction, both ways round.
            string One(string token)=>$"Device=\"{x56}\" DeviceIndex=\"0\" Key=\"{token}\"";BindingSlot Chord(string held)=>new(x56,0,"Joy_1",[new(x56,0,held)]);string Said(string held)=>$"{x56}#0 {held}+{x56}#0 Joy_1";var key=new Dictionary<string,DeviceKey?>{[stickId]=new(x56,0)};
            string[] tokens=["Joy_XAxis","Pos_Joy_XAxis","Neg_Joy_XAxis"];foreach(var was in tokens)foreach(var now in tokens)
            {
                string where=was+" > "+now;var same=was==now;var opposite=!same&&was!="Joy_XAxis"&&now!="Joy_XAxis";
                // Heat had the chord, and cargo scoop took it. Now the pilot's preset gives scoop a chord itself.
                var wish=new SlotChange(First(scoop),BindingSlot.Empty,Chord(was));var hand=new SlotChange(First(heat),Chord(was),BindingSlot.Empty);var map=Map(Chorded(scoop,One("Joy_1"),One(now)),Chorded(heat,One("Joy_1"),One(was)),Pair(gear,One("Joy_8")));
                Is(MapCheck.Meet(Chord(was),Chord(now)),opposite?Together.No:Together.Yes,where);Is(MapCheck.SamePress(Chord(was),Chord(now)),same);Is(MapCheck.SameInputs(Chord(was),Chord(now) with{Hold=true}),same);
                foreach(var room in new[]{hand.Room(First(scoop)),hand with{For=scoop},hand})
                {
                    // What the panel takes over from the receipt, and the way to another preset.
                    var stands=BindingsSetup.Standing(map,[wish,room]);Is(Copied(map,new(){Preset="Pilot",Changes=stands},heat),same?"":Said(was),where);Is(stands.Count,same?1:0,where);
                    var (come,left)=MapEditor.Carry(map,new(){Preset="Other",Changes=[wish,room]},key,[]);Is(Copied(map,come,heat),same?"":Said(was),where);Is(Behind(left),same?"":$"{heat}.Primary:Together {scoop}.Primary:Taken",where);
                    // In the draft, without the wish and with one for the other half.
                    if(room.For!=null){Is(Copied(map,new(){Preset="Pilot",Changes=[room]},heat),same?"":Said(was),where);var free=Map(Pair(scoop),Chorded(heat,One("Joy_1"),One(was)));Is(Copied(free,new(){Preset="Pilot",Changes=[wish with{After=Chord(now)},room]},heat),same?"":Said(was),where);}
                }
                // For one action the other half is another press. It can be given to it, and moving one there keeps both.
                var bare=Map(Chorded(scoop,One("Joy_1"),One(was)),Pair(gear,One("Joy_8")));var two=new MapDraft{Preset="Pilot",Changes=[new(Second(scoop),BindingSlot.Empty,Chord(now))]};Is(MapEditor.Settle(bare,two,stickId,new(x56,0),[]).Changes.Count,same?0:1,where);
                if(was!="Joy_XAxis"&&now!="Joy_XAxis"){var half=Map(Pair(scoop,One(was)));Is(MapEditor.Assign(half,blank,In(x56,now,0),scoop).Problem,same?EditProblem.SameInput:EditProblem.None,where);}
            }
            // The warning is as before, both ways, and its fix does what the pilot says. The clear is their own then: it is for no wish, and it goes with that wish.
            foreach(var (mine,theirs) in new[]{("Joy_XAxis","Pos_Joy_XAxis"),("Neg_Joy_XAxis","Joy_XAxis")})
            {
                var map=Map(Pair(scoop),Chorded(heat,One("Joy_1"),One(theirs)),Pair(gear,One("Joy_8")));var draft=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,Chord(mine))]};var clash=MapCheck.Check(map,draft,[]).Single();Is(Say(clash),$"Clash! {scoop}.Primary* {heat}.Primary");
                var clear=Done(MapCheck.Apply(map,draft,clash,clash.Fixes.Single(x=>x.Kind==FixKind.ClearOther)));Is(clear.Changes.Single(x=>x.Id==First(heat)).For,null);Is(Copied(map,clear,heat),"");Is(BindingsSetup.Standing(map,clear.Changes).Count,2);
                var later=Map(Pair(scoop,Keyboard("Key_C")),Chorded(heat,One("Joy_1"),One(theirs)),Pair(gear,One("Joy_8")));Is(BindingsSetup.Standing(later,clear.Changes).Count,0,"the wish does not fit any more, so heat keeps its chord");
                var done=Map(Chorded(scoop,One("Joy_1"),One(mine)),Chorded(heat,One("Joy_1"),One(theirs)),Pair(gear,One("Joy_8")));Is(Copied(done,new(){Preset="Pilot",Changes=BindingsSetup.Standing(done,clear.Changes)},heat),"","the pilot gave it to scoop in the preset as well");
                // A swap is the same: heat gets what scoop had, only where scoop comes along.
                var full=Map(Pair(scoop,One("Joy_9")),Chorded(heat,One("Joy_1"),One(theirs)));var taken=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),full.Action(scoop)!.Primary!,Chord(mine))]};clash=MapCheck.Check(full,taken,[]).Single(x=>x.Kind==FindingKind.Clash);var swap=Done(MapCheck.Apply(full,taken,clash,clash.Fixes.Single(x=>x.Kind==FixKind.Swap)));Is(Copied(full,swap,heat),x56+"#0 Joy_9");
                Is(BindingsSetup.Standing(full,swap.Changes).Count,2);Is(BindingsSetup.Standing(later,swap.Changes).Count,0);Is(Behind(MapEditor.Carry(later,swap,key,[]).Left),$"{heat}.Primary:Together {scoop}.Primary:Taken");
            }
            // Both writers, in the bytes of the copy, after the pilot gave scoop a chord in the preset.
            WindowsOnly();foreach(var (was,now) in new[]{("Joy_XAxis","Pos_Joy_XAxis"),("Neg_Joy_XAxis","Joy_XAxis"),("Joy_XAxis","Joy_XAxis")})foreach(var byPanel in new[]{true,false})foreach(var byFix in new[]{true,false})
            {
                string where=$"{was} {now} {byPanel} {byFix}",rest=Chorded(heat,One("Joy_1"),One(was))+Pair(vision)+Pair(gear,One("Joy_8"));var hangar=Joined(Pair(scoop)+rest,("COWL",Key(vision,"Key_F5")));var clear=new SlotChange(First(heat),Chord(was),BindingSlot.Empty);
                var draft=new MapDraft{Preset="Pilot",Changes=[new(First(scoop),BindingSlot.Empty,Chord(was)),byFix?clear.Room(First(scoop)):clear]};string In_(string action)=>Press_(XDocument.Parse(hangar.Text("Panel.4.2.binds")).Root!.Element(action)!.Element("Primary")!);
                Put(hangar,draft);Is(In_(scoop)+", "+In_(heat),Said(was)+", ",where);hangar.Put("Pilot.4.2.binds",Preset("Pilot",Chorded(scoop,One("Joy_1"),One(now))+rest));var same=was==now;
                if(byPanel)hangar.Write();else{var map=MapOf(hangar);if(!same)draft=Done(MapEditor.Revert(map,draft,byFix?[First(scoop)]:[First(scoop),First(heat)]));Put(hangar,Done(MapEditor.Assign(map,draft,In(x56,"Joy_3",0),vision,SlotKind.Secondary)));}
                Is(In_(scoop)+", "+In_(heat),Said(now)+", "+(same?"":Said(was)),where);
            }
        });
        test("HOTAS proof: two slots that could be one in the preset are no reason to make them one",()=>
        {
            string raw="06A30255";MapDraft none_=new(){Preset="Pilot"};string Said(ControlMap on,MapDraft x,string action)=>Copied(on,x,action)+", "+Copied(on,x,action,"Secondary");
            foreach(var (a,b) in new (DeviceKey,DeviceKey)[]{(new(x52,0),new(raw,0)),(new(raw,0),new(x52,0)),(new(x52,null),new(x52,0)),(new(x52,0),new(x52,null))})foreach(var held in new[]{false,true})foreach(var turned in new[]{false,true})
            {
                // Scoop has the button of both, or one button with each of them held. The lights have the one that moves as well.
                string On_(DeviceKey x)=>On(x.Device,"Joy_7",x.Index);string Full(DeviceKey x)=>x.Device+(x.Index==null?"":"#"+x.Index)+" Joy_7";string Press(DeviceKey x)=>held?$"{Full(x)}+{x56}#0 Joy_1":Full(x);string where=$"{a} {b} {held} {turned}";string One(string side,DeviceKey x)=>held?Slot(side,On(x56,"Joy_1",0),On_(x)):Slot(side,On_(x));
                var (first,second)=turned?(b,a):(a,b);var map=Map($"<{scoop}>{One("Primary",first)}{One("Secondary",second)}</{scoop}>"+Pair(lights,On_(b))+Pair(gear,On(a.Device,"Joy_8",a.Index)));InputRef from=new(b,"Joy_7"),to=new(a,"Joy_7");string was=Press(first)+", "+Press(second);
                // Moved to the other one, scoop would have one press twice. It stays, and the lights move.
                var moved=MapEditor.Move(map,none_,from,to);Is(Said(map,Done(moved),scoop),was,where);Is(Said(map,moved.Draft,lights),Full(a)+", ",where);True(MapCheck.Check(map,moved.Draft,[]).All(x=>!x.StopsCopy),where);Is(MapEditor.Move(map,none_,from,to,[First(scoop),Second(scoop)]).Problem,EditProblem.NothingToMove,where);
                // Both at once change places, and that is as far from a repeat as before.
                Is(Said(map,Done(MapEditor.Move(map,none_,from,to,null,true)),scoop),Press(second)+", "+Press(first),where);
                // Given to the slot by name, and in a draft from before.
                var side=turned?SlotKind.Primary:SlotKind.Secondary;var slot=map.Action(scoop)!.Slot(side)!;var twice=map.Action(scoop)!.Slot(turned?SlotKind.Secondary:SlotKind.Primary)!;if(!held)Is(MapEditor.Assign(map,none_,to,scoop,side).Problem,EditProblem.SameInput,where);Is(MapEditor.Put(map,none_,new Dictionary<SlotId,BindingSlot>{[new(scoop,side)]=twice}).Problem,EditProblem.SameInput,where);
                var old=none_ with{Changes=[new(new(scoop,side),slot,twice)]};True(MapCheck.Check(map,old,[]).Any(x=>x is{Kind:FindingKind.DeviceUnclear,Blocks:true}&&x.One.ActionId==scoop),where);
            }
            // What the preset has twice itself moves in both slots, and another change of such an action is free.
            var own=Map(Pair(scoop,On(raw,"Joy_7",0),On(raw,"Joy_7",0))+Pair(lights,On(x52,"Joy_7",0),On(raw,"Joy_7",0))+Pair(gear,On(x52,"Joy_8",0)));var both=Done(MapEditor.Move(own,none_,In(raw,"Joy_7",0),In(x52,"Joy_9",0)));Is(Said(own,both,scoop),$"{x52}#0 Joy_9, {x52}#0 Joy_9");Is(Said(own,both,lights),$"{x52}#0 Joy_7, {x52}#0 Joy_9");Is(Say(own,both),"");
            WindowsOnly();var hangar=Joined(Pair(scoop,On(x52,"Joy_7",0),On(raw,"Joy_7",0))+Pair(lights,On(raw,"Joy_7",0))+Pair(gear,On(x52,"Joy_8",0)));var on=MapOf(hangar);var bad=none_ with{Changes=[new(Second(scoop),on.Action(scoop)!.Secondary!,on.Action(scoop)!.Primary!)]};Is(Joins(hangar,bad).Problem,SetupProblem.MapConflict);Is(hangar.Refused(()=>hangar.Setup.WriteMap(Joins(hangar,bad))),SetupProblem.MapConflict);
            Put(hangar,Done(MapEditor.Move(on,none_,In(raw,"Joy_7",0),In(x52,"Joy_7",0))));var copy=XDocument.Parse(hangar.Text("Panel.4.2.binds")).Root!;Is(string.Join(", ",new[]{(scoop,"Primary"),(scoop,"Secondary"),(lights,"Primary"),(lights,"Secondary")}.Select(x=>Press_(copy.Element(x.Item1)!.Element(x.Item2)!))),$"{x52}#0 Joy_7, {raw}#0 Joy_7, {x52}#0 Joy_7, ");
        });
        test("HOTAS proof: a wish is left out only for what the other slot has in effect",()=>
        {
            string body=Pair(gear,On(x56,"Joy_8",0));ControlMap now=Map(Pair(scoop)+body);var plan=new BindingSlot(DeviceKey.Planned(stickId).Device,null,"Joy_1",[]);BindingSlot Key_(string key)=>new("Keyboard",null,key,[]);var real=new BindingSlot(x56,0,"Joy_1",[]);
            foreach(var turned in new[]{false,true})
            {
                var (one,other)=turned?(Second(scoop),First(scoop)):(First(scoop),Second(scoop));string Both(string a,string b)=>turned?$"{b}, {a}":$"{a}, {b}";ControlMap With_(string key)=>Map((turned?Pair(scoop,none,Keyboard(key)):Pair(scoop,Keyboard(key)))+Pair(heat,On(x56,"Joy_3",0))+body);
                string Said(ControlMap on,MapDraft x)=>Copied(on,x,scoop)+", "+Copied(on,x,scoop,"Secondary");MapDraft Draft(params SlotChange[] all)=>new(){Preset="Pilot",Changes=all};MapDraft Show(ControlMap on,MapDraft x)=>MapEditor.Settle(on,x,stickId,new(x56,0),[]);
                // The pilot put a button in the place of Key C, and Elite has Key D there by now. The plan for the other slot does not wait for that, in the draft and through the store.
                var late=With_("Key_D");var draft=Draft(new(one,Key_("Key_C"),real),new(other,BindingSlot.Empty,plan));Is(Said(late,Show(late,draft)),Both("Keyboard Key_D",x56+"#0 Joy_1"),turned.ToString());
                var store=new Page(Folder(),()=>now);store.Store.SaveHotas(store.All.With(draft));now=late;Is(Both(store.Copy(scoop,one.Slot.ToString()),store.Copy(scoop,other.Slot.ToString())),Both("Keyboard Key_D",x56+"#0 Joy_1"));Is(store.Stored.Changes.Count,2);
                // While it fits, it is a real repeat, and one of them goes. So it does beside the preset's own.
                var fits=With_("Key_C");var shown=Show(fits,draft);Is(shown.Changes.Count,1);Is(shown.Changes.Single().Id,First(scoop));Is(Said(fits,shown).Split(", ").Count(x=>x==x56+"#0 Joy_1"),1);var has=Map((turned?Pair(scoop,none,On(x56,"Joy_1",0)):Pair(scoop,On(x56,"Joy_1",0)))+body);Is(Show(has,Draft(new SlotChange(other,BindingSlot.Empty,plan))).Changes.Count,0);
                // A swap for a wish that is not there any more gives the slot nothing either.
                var swap=new SlotChange(one,Key_("Key_C"),real).Room(First(heat));Is(Said(fits,Show(fits,Draft(swap,new(other,BindingSlot.Empty,plan)))),Both("Keyboard Key_C",x56+"#0 Joy_1"));
                // A clear for a plan on another controller is open until that one has its name. The button that the cleared slot had is for the first slot then, in any order of the models.
                var clock=Map((turned?Pair(scoop,none,On(x56,"Joy_1",0)):Pair(scoop,On(x56,"Joy_1",0)))+Pair(heat)+Pair(next,On(pro,"Joy_8",0))+body);BindingKey clutch=new(DeviceKey.Planned(proId).Device,null,"Joy_31");
                foreach(var held in new[]{false,true}){var ground=held?Map(Pair(scoop)+Pair(heat)+Pair(next,On(pro,"Joy_8",0))+body):clock;if(held)ground=Map((turned?$"<{scoop}>{Slot("Primary",none)}{Slot("Secondary",On(x56,"Joy_1",0),On(pro,"Joy_31",0))}</{scoop}>":Chorded(scoop,On(x56,"Joy_1",0),On(pro,"Joy_31",0)))+Pair(heat)+Pair(next,On(pro,"Joy_8",0))+body);
                    BindingKey[] plans=held?[clutch]:[],reals=held?[new(pro,0,"Joy_31")]:[];var all=Draft(new SlotChange(one,ground.Action(scoop)!.Slot(one.Slot)!,BindingSlot.Empty).Room(First(heat)),new(other,BindingSlot.Empty,real with{Modifiers=reals}),new(First(heat),BindingSlot.Empty,plan with{Modifiers=plans}));string want=(held?pro+"#0 Joy_31+":"")+x56+"#0 Joy_1";
                    foreach(var models_ in new[]{new[]{stickId,proId},[proId,stickId]}){var end=models_.Aggregate(all,(x,id)=>MapEditor.Settle(ground,x,id,new(id==stickId?x56:pro,0),[]));Is(Said(ground,end),Both("",want),$"{turned} {held} {models_[0]}");Is(Copied(ground,end,heat),want);}}
                // A swap that waits in the same way can come to nothing, when the other controller is another one. Then the wish for what it would have given is still there.
                var chord=Map((turned?$"<{scoop}>{Slot("Primary",none)}{Slot("Secondary",On(x56,"Joy_1",0),On(pro,"Joy_31",0))}</{scoop}>":Chorded(scoop,On(x56,"Joy_1",0),On(pro,"Joy_31",0)))+Pair(heat,On(x56,"Joy_9",0))+Pair(next,On(pro,"Joy_8",0),On(pro,"Joy_8",1))+body);
                var given=Draft(new SlotChange(one,chord.Action(scoop)!.Slot(one.Slot)!,real with{Key="Joy_9"}).Room(First(heat)),new(other,BindingSlot.Empty,plan with{Key="Joy_9"}),new(First(heat),real with{Key="Joy_9"},plan with{Modifiers=[clutch]}));
                foreach(var number in new[]{0,1}){var end=MapEditor.Settle(chord,MapEditor.Settle(chord,given,stickId,new(x56,0),[]),proId,new(pro,number),[]);Is(Said(chord,end).Split(", ").Count(x=>x==x56+"#0 Joy_9"),1,$"{turned} {number}");if(number==1)Is(Said(chord,end),Both($"{pro}#0 Joy_31+{x56}#0 Joy_1",x56+"#0 Joy_9"));}
                // A clear for a wish under another name never stands. So the slot has its button, and the same one in the other slot is a repeat.
                var far=Draft(new SlotChange(one,real,BindingSlot.Empty).Room(First(heat)),new(other,BindingSlot.Empty,real),new(First(heat),BindingSlot.Empty,real with{Device="07382221"}));Is(string.Join(' ',Show(clock,far).Changes.Select(x=>x.Id.ActionId)),heat);
                // Another button that is overtaken still asks.
                True(MapCheck.Check(late,Show(late,Draft(new(one,Key_("Key_C"),real with{Key="Joy_2"}),new(other,BindingSlot.Empty,plan))),[]).Any(x=>x is{Kind:FindingKind.Stale,Blocks:true}));
            }
        });
        test("HOTAS proof: what may be one controller clashes as a maybe, and nothing offers to empty it",()=>
        {
            foreach(var (name,_,raws) in models)foreach(var raw in raws)foreach(var what in lists)foreach(var (a,b) in new[]{(name,raw),(raw,name)})
            {
                var map=Map(Pair(scoop),Pair(heat,On(a,"Joy_1",0)),Pair(gear,On(b,"Joy_8",0))) with{Listed=Rows(what,raw,name)};var draft=Done(MapEditor.Assign(map,new(){Preset="Pilot"},In(b,"Joy_1",0),scoop));Is(Say(map,draft),$"Clash? {scoop}.Primary* {heat}.Primary",what+" "+a);var clash=MapCheck.Check(map,draft,[]).Single();Is(clash.Fixes.Count,0);True(!clash.StopsCopy);
                // A clear by hand is the pilot's own. As room for the wish it does not count.
                Is(Copied(map,draft with{Changes=[..draft.Changes,new SlotChange(First(heat),new(a,0,"Joy_1",[]),BindingSlot.Empty).Room(First(scoop))]},heat),a+"#0 Joy_1");foreach(var key in new[]{a,b})Is(MapEditor.Settle(map,draft,Model(name),new(key,0),[]),draft);
                // A name without a number beside the other name is another name. Beside its own name with two numbers it says too little.
                var loose=Map(Pair(scoop),Pair(gear,On(b,"Joy_8",0))) with{Listed=Rows(what,raw,name)};Is(Say(loose,Done(MapEditor.Assign(loose,new(){Preset="Pilot"},In(a,"Joy_1"),scoop))).Replace("; DeviceNotListed "+scoop+".Primary*",""),$"DeviceElsewhere {scoop}.Primary*");
                var pair=Map(Pair(scoop),Pair(gear,On(a,"Joy_8",0),On(a,"Joy_8",1)));Is(Say(pair,Done(MapEditor.Assign(pair,new(){Preset="Pilot"},In(a,"Joy_1"),scoop))),$"DeviceUnclear! {scoop}.Primary*");
            }
            // Both raw names of the X52 and the listed one in one preset, in either order.
            string one="06A30255",two="06A3075C";foreach(var (x,y) in new[]{(one,two),(two,one)}){var map=Map(Pair(scoop),Pair(fire,On(x,"Joy_7",0)),Pair(heat,On(y,"Joy_7",0)),Pair(gear,On(x52,"Joy_8",0)));var draft=Done(MapEditor.Assign(map,new(){Preset="Pilot"},In(x52,"Joy_7",0),scoop));var said=MapCheck.Check(map,draft,[]);Is(said.Count,2);True(said.All(z=>z is{Kind:FindingKind.Clash,Blocks:false,Together:Together.Unsure,Fixes.Count:0}));Is(string.Join(", ",new[]{scoop,fire,heat}.Select(z=>Copied(map,draft,z))),$"{x52}#0 Joy_7, {x}#0 Joy_7, {y}#0 Joy_7");}
        });
    }
    static string Text_(BindingSlot x){static string One(BindingKey y)=>y.Device+(y.DeviceIndex is {} i?"#"+i:"")+" "+y.Key;return string.Join('+',x.Modifiers.Append(new(x.Device,x.DeviceIndex,x.Key)).Select(One));}
}
