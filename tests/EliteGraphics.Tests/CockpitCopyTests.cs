using System.Text.RegularExpressions;
using System.Xml.Linq;
using EliteGraphics.Core.Cockpit;

/// <summary>
/// Copies and what earlier writes promised. The judgement here is written from the rule alone and reads the files itself.
/// It must not use the app's own comparisons, or it would repeat their mistakes.
/// </summary>
static partial class CockpitTests
{
    sealed record Wire(string Device,string Number,string Key){public bool VJoy=>Device.ToLowerInvariant() is "vjoy" or "1234bead";}
    sealed record Side(Wire Main,Wire[] With,bool Hold);
    /// <summary>Route: "key Key_F5 Key_LeftControl" or "joy device button".</summary>
    sealed record Promise(string Action,string Route);

    static ILookup<string,Side> Sheet(string xml)
    {
        static Wire One(XElement x)=>new((string?)x.Attribute("Device")??"",(string?)x.Attribute("DeviceIndex")??"",(string?)x.Attribute("Key")??"");
        return XDocument.Parse(xml).Root!.Elements().SelectMany(x=>new[]{x.Element("Primary"),x.Element("Secondary")}.Select(y=>(x.Name.LocalName,Slot:y!))).Where(x=>x.Slot!=null&&(string?)x.Slot.Attribute("Key") is{Length:>0})
            .ToLookup(x=>x.LocalName,x=>new Side(One(x.Slot),x.Slot.Elements("Modifier").Select(One).ToArray(),(string?)x.Slot.Attribute("Hold")=="1"||(string?)x.Slot.Element("Hold")?.Attribute("Value")=="1"));
    }
    static bool Gives(Side side,string route)
    {
        var part=route.Split(' ');
        return !side.Hold&&(part[0]=="key"?side.Main.Device=="Keyboard"&&side.Main.Key==part[1]&&side.With.All(x=>x.Device=="Keyboard")&&side.With.Select(x=>x.Key).ToHashSet().SetEquals(part[2..]):
            side.Main.VJoy&&side.Main.Key=="Joy_"+part[2]&&(side.Main.Number.Length==0||side.Main.Number==part[1])&&side.With.Length==0);
    }
    /// <summary>The other actions that would react when this route is pressed. A vehicle action cannot, in the ship.</summary>
    static string[] Hears(Promise promise,params ILookup<string,Side>[] sheets)
    {
        var part=promise.Route.Split(' ');var pressed=part[1..];bool Same(Wire x)=>x.VJoy&&x.Key=="Joy_"+part[2]&&(x.Number.Length==0||x.Number==part[1]);
        bool Reacts(string id,Side side)=>part[0]=="key"?id!=promise.Action&&(side.Main.Device=="Keyboard"&&side.With.All(x=>x.Device=="Keyboard")&&pressed.Contains(side.Main.Key)&&side.With.All(x=>pressed.Contains(x.Key))||side.With.Any(x=>x.Device=="Keyboard"&&x.Key==part[1])):
            id!=promise.Action&&Same(side.Main)||side.With.Any(Same);
        return sheets.SelectMany(x=>x).Where(x=>x.Key!="HeadlightsBuggyButton"&&x.Any(y=>Reacts(x.Key,y))).Select(x=>x.Key).Distinct().ToArray();
    }
    static string RouteIn(BindingSlot slot,string action,JoystickMap map)=>slot.Chord is {} keys?string.Join(' ',keys.Modifiers.Prepend(keys.Key).Prepend("key")):$"joy {map.Saved[action].Device} {slot.JoystickButton}";

    // The flight's route gate, written out again so that a slip in the shared question shows.
    static string Refused(CockpitProfile profile,string control,BindingsSnapshot active,JoystickMap map)
    {
        var value=profile.Assignments[control];if(!Advisor.IsSetUp(value,active,map))return "not set up";
        return string.Join(' ',Advisor.Check(Control(control),value,profile,active,new(VJoyState.NotChecked,0,0),map).Where(x=>x.Blocks&&x.Kind!=IssueKind.VJoyNotChecked).Select(x=>x.Kind+":"+x.OtherId));
    }

    /// <summary>Random presets, profiles, devices, copies grown from copies, and undone writes. After each write every promise is kept or was named.</summary>
    static void RandomCopies(int seed,int cases,Action<string> count)
    {
        var dice=new Random(seed);T Of<T>(params T[] all)=>all[dice.Next(all.Length)];bool Chance(double part)=>dice.NextDouble()<part;
        string[] pool=[scoop,heat,gear,vision,assist,"ChargeECM","UseShieldCell","UIFocus","Pause","HeadlightsBuggyButton"];string[] ship=pool[..7];string[] keys=["Key_F5","Key_F6","Key_H"],held=["Key_LeftControl","Key_LeftShift"];
        for(var number=0;number<cases;number++)
        {
            var naming="";string NewNaming()=>Of("","",""," DeviceIndex=\"1\""," DeviceIndex=\"2\"","mixed");string VJoy()=>$"Device=\"{(Chance(0.1)?"1234BEAD":"vJoy")}\"{(naming=="mixed"?Of(""," DeviceIndex=\"1\""," DeviceIndex=\"2\""):naming)}";naming=NewNaming();
            string Side(string side)=>Chance(0.7)?Slot(side,none):Chance(0.6)?Slot(side,Keyboard(Of(keys))+(Chance(0.08)?"Hold=\"1\"":""),held.Where(_=>Chance(0.3)).Select(Keyboard).ToArray()):
                Chance(0.15)?Slot(side,Joystick(dice.Next(1,4),"231D0127"),Chance(0.5)?[VJoy()+$" Key=\"Joy_{dice.Next(1,4)}\""]:[]):Slot(side,VJoy()+$" Key=\"Joy_{dice.Next(1,4)}\"");
            // Every other preset has the long press as Elite writes it, as an element inside the slot.
            string Long(string slot)=>number%2==0?slot:Regex.Replace(slot,"Hold=\"1\">(.*)</",">$1<Hold Value=\"1\"/></");
            string One(string id)=>$"<{id}>{Long(Side("Primary"))}{Long(Side("Secondary"))}{(Chance(0.1)?$"<ToggleOn Value=\"{dice.Next(2)}\"/>":"")}</{id}>";
            var hangar=new Hangar(string.Concat(pool.Select(One)));var map=hangar.Store.Joystick;static string File(string name)=>name+".4.2.binds";var inUse="Pilot";
            // The general keys may come from another preset, even from another of our copies. Of this pool only Pause is a general action.
            var desk=Chance(0.35)?"Desk":"";void Select(string name){hangar.Select(name);if(desk.Length>0)hangar.Put("StartPreset.4.start",$"{desk}\n{name}\n{name}\n{name}");}
            hangar.Put(File("Desk"),Preset("Desk",One("Pause")));Select("Pilot");
            void Redo(string name,Func<string,bool> which)=>hangar.Put(File(name),pool.Where(which).Aggregate(hangar.Text(File(name)),(text,id)=>Regex.Replace(text,$"<{id}>.*?</{id}>",_=>One(id),RegexOptions.Singleline)));
            var profiles=Enumerable.Range(0,3).Select(n=>
            {
                var all=new List<(string,Assignment?)>();var controls=DeviceTypes.Pz55.Controls.Where(x=>x.Kind!=ControlKind.Detent).OrderBy(_=>dice.Next()).ToArray();var actions=ship.OrderBy(_=>dice.Next()).Take(dice.Next(1,4)).ToArray();
                for(var i=0;i<actions.Length;i++)
                {
                    var mode=Of(Advisor.Modes(controls[i],hangar.Active.Actions.Single(x=>x.Id==actions[i])).ToArray());
                    if(Chance(0.55)){map.ButtonFor(actions[i],hangar.Active,new(VJoyState.Ready,dice.Next(1,3),4));all.Add((controls[i].Id,new(actions[i],mode,RouteKind.Joystick,null)));}
                    else all.Add((controls[i].Id,new(actions[i],mode,RouteKind.Keyboard,new(Of(keys),held.Where(_=>Chance(0.4)).ToArray()))));
                }
                return hangar.Store.Save(hangar.Store.Create("pz55","P"+n).Id,1,Change(all.ToArray()));
            }).ToArray();
            // What earlier writes gave each file, and what each write replaced.
            var book=new Dictionary<string,List<Promise>>();var writes=new Dictionary<string,Stack<(string Receipt,string? Text,List<Promise> Book)>>();
            for(var step=0;step<7;step++)
            {
                var where=$"case {number} step {step}";
                if(Chance(0.3))Redo("Pilot",_=>Chance(0.25));
                if(Chance(0.15)){naming=NewNaming();if(naming!="mixed"){hangar.Put(File("Pilot"),Regex.Replace(hangar.Text(File("Pilot")),"(Device=\"(?:vJoy|1234BEAD)\")(?: DeviceIndex=\"[0-9]\")?",x=>x.Groups[1].Value+naming));count("vJoy named another way");}}
                if(desk.Length>0&&Chance(0.15)){hangar.Put(File("Desk"),Preset("Desk",One("Pause")));desk=Of(writes.Where(x=>x.Value.Count>0).Select(x=>x.Key).Append("Desk").Append("Pilot").ToArray());Select(inUse);count("general keys from elsewhere");}
                if(Chance(0.5))Select(inUse=Of(writes.Where(x=>x.Value.Count>0).Select(x=>x.Key).Append("Pilot").ToArray()));
                // Elite saves the preset it uses when the pilot changes something there.
                if(inUse!="Pilot"&&Chance(0.15)){Redo(inUse,_=>Chance(0.15));count("copies changed in Elite");}
                var all=hangar.Everything;
                if(writes.Values.Any(x=>x.Count>0)&&Chance(0.12))
                {
                    var (name,made)=Of(writes.Where(x=>x.Value.Count>0).ToArray());var last=made.Peek();
                    try{hangar.Setup.Undo(last.Receipt);}catch(SetupException){Is(hangar.Everything,all,where+": undo refused");continue;}
                    made.Pop();if(last.Text==null)True(!System.IO.File.Exists(hangar.At(File(name))),where);else Is(hangar.Text(File(name)),last.Text,where);book[name]=last.Book;count("undone");continue;
                }
                var mine=Of(profiles);var target=Chance(0.05)?inUse:Of(new[]{"Panel","Other","Third"}.Where(x=>x!=inUse&&(x!=desk||Chance(0.1))).ToArray());var found=Chance(0.7)?new VJoyInfo(VJoyState.Ready,dice.Next(1,3),20):new(Of(VJoyState.NotChecked,VJoyState.NotInstalled,VJoyState.Busy,VJoyState.Ambiguous),dice.Next(3),20);
                var from=hangar.Text(File(inUse));var old=System.IO.File.Exists(hangar.At(File(target)))?hangar.Text(File(target)):null;
                var general=(desk.Length==0||desk==inUse?[]:Sheet(hangar.Text(File(desk))).Where(x=>x.Key=="Pause").SelectMany(x=>x)).ToLookup(_=>"Pause");bool Works(Promise x,ILookup<string,Side> sheet)=>sheet[x.Action].Any(y=>Gives(y,x.Route))&&Hears(x,sheet,general).Length==0;
                var ofCopy=old==null?[]:book.GetValueOrDefault(target,[]).Where(x=>Works(x,Sheet(old))).ToArray();var ofUse=book.GetValueOrDefault(inUse,[]).Where(x=>Works(x,Sheet(from))).ToArray();

                var plan=hangar.Setup.Plan(mine,hangar.Active,found,map,target);Is(hangar.Everything,all,where+": planning");count("plan "+plan.Problem);
                Is(plan.Conflicts.Count>0,plan.Problem==SetupProblem.CopyConflict,where);
                void Real(IReadOnlyList<SetupConflict> named,Func<SetupRow,bool> ticked)
                {
                    // The copy as it would be with these ticks, built here from the rows.
                    var would=XDocument.Parse(from);foreach(var row in plan.Rows.Where(x=>x.State!=SetupState.Blocked&&(x.State!=SetupState.Replaces||ticked(x))).Concat(plan.Kept))if(Sheet(from)[row.ActionId].All(x=>!Gives(x,RouteIn(row.After,row.ActionId,map))))
                        would.Root!.Element(row.ActionId)!.Element("Secondary")!.ReplaceWith(XElement.Parse(Slot("Secondary",Wired(row.After.Device,row.After.DeviceIndex,row.After.Key),row.After.Modifiers.Select(x=>Wired(x.Device,x.DeviceIndex,x.Key)).ToArray())));
                    static string Wired(string device,int? index,string key)=>$"Device=\"{device}\" {(index==null?"":$"DeviceIndex=\"{index}\"")} Key=\"{key}\"";
                    var sheet=Sheet(would.ToString());var routes=plan.Rows.Where(x=>x.State!=SetupState.Blocked).Concat(plan.Kept).Select(x=>new Promise(x.ActionId,RouteIn(x.After,x.ActionId,map))).Concat(ofCopy).Concat(ofUse).Distinct().Where(x=>sheet[x.Action].Any(y=>Gives(y,x.Route))).ToArray();
                    foreach(var x in named)
                    {
                        True(routes.Any(y=>y.Action==x.ActionId&&Hears(y,sheet,general).Contains(x.OtherId)||y.Action==x.OtherId&&Hears(y,sheet,general).Contains(x.ActionId)),$"{where}: {x} is no conflict");count("conflicts");
                        // One of two slots on the same button names its device, the other does not.
                        var (a,b)=(sheet[x.ActionId].Where(y=>y.Main.VJoy).ToArray(),sheet[x.OtherId].Where(y=>y.Main.VJoy).ToArray());var same=a.SelectMany(y=>b.Where(z=>y.Main.Key==z.Main.Key&&(y.Main.Number==z.Main.Number||y.Main.Number==""||z.Main.Number=="")).Select(z=>(y.Main.Number,Other:z.Main.Number))).ToArray();
                        var expected=same.Length>0&&same.All(y=>y.Number==""&&y.Other!="")?x.ActionId:same.Length>0&&same.All(y=>y.Number!=""&&y.Other=="")?x.OtherId:null;Is(x.Unnumbered,expected,$"{where}: {x}");if(expected!=null)count("conflicts over a missing number");
                    }
                    Is(named.Select(x=>string.Join(' ',new[]{x.ActionId,x.OtherId}.Order())).Distinct().Count(),named.Count,where+": each pair once");
                }
                if(plan.Problem==SetupProblem.CopyConflict)
                {
                    Real(plan.Conflicts,_=>true);
                    Is(plan.AnotherNameHelps,hangar.Setup.Plan(mine,hangar.Active,found,map,"Fresh").Problem!=SetupProblem.CopyConflict,where+": another name");count(plan.AnotherNameHelps?"another name helps":"another name does not help");
                }
                else True(!plan.AnotherNameHelps,where);

                var agreed=plan.Rows.Where(_=>Chance(0.6)).ToArray();SetupReceipt receipt;
                // The pilot sees this first. It must be what Write then does.
                var preview=hangar.Setup.Preview(plan,agreed);Is(hangar.Everything,all,where+": preview");True(preview.Problem==SetupProblem.None||preview.Leaves.Count+preview.NotCarried.Count==0,where);
                var saved=plan.Rows.Where(x=>x.State==SetupState.Replaces&&!agreed.Contains(x)).ToDictionary(x=>x,x=>hangar.Setup.Preview(plan,[..agreed,x]));
                try{receipt=hangar.Setup.Write(plan,agreed);}
                catch(SetupException ex)
                {
                    Is(hangar.Everything,all,where+": refused");Is(ex.Conflicts.Count>0,ex.Problem==SetupProblem.CopyConflict,where);Is(ex.Problem,preview.Problem,where+": Write and Preview");True(ex.Conflicts.SequenceEqual(preview.Conflicts),where+": the same pairs");if(plan.Problem!=SetupProblem.None)continue;
                    // Only a missing tick can bring a conflict that the plan did not have.
                    if(ex.Problem!=SetupProblem.CopyConflict){Is(ex.Problem,SetupProblem.NothingToDo,where+": the plan promised more");continue;}
                    True(plan.Rows.Any(x=>x.State==SetupState.Replaces&&!agreed.Contains(x)),where+": everything was agreed to");Real(ex.Conflicts,agreed.Contains);count("conflicts from a missing tick");continue;
                }
                Is(preview.Problem,SetupProblem.None,where+": Write and Preview");count("written");if(inUse!="Pilot")count("grown from a copy");var made2=hangar.Text(File(target));var now=Sheet(made2);Is(hangar.Text(File(inUse)),from,where);
                foreach(var (promises,named,whose) in new[]{(ofCopy,preview.Leaves,"copy"),(ofUse,preview.NotCarried,"copy in use")})
                {
                    SetupRow? Named(Promise x)=>named.FirstOrDefault(y=>y.ActionId==x.Action&&RouteIn(y.After,x.Action,map)==x.Route);
                    True(named.All(x=>promises.Contains(new(x.ActionId,RouteIn(x.After,x.ActionId,map)))),$"{where}: names what the {whose} never had");
                    foreach(var x in promises)
                    {
                        var row=Named(x);var stays=now[x.Action].Any(y=>Gives(y,x.Route));
                        if(!stays)
                        {
                            True(row!=null,$"{where}: {x} left the {whose} without a word");count($"gone from the {whose}, named");
                            if(plan.KeptBy(row!) is {} saves){True(!agreed.Contains(saves),where);var withIt=saved[saves];if(withIt.Problem==SetupProblem.None){True(!withIt.Leaves.Concat(withIt.NotCarried).Contains(row),$"{where}: the tick does not save {x}");count("saved by a tick");}}
                            continue;
                        }
                        Is(string.Join(' ',Hears(x,now,general)),"",$"{where}: {x} of the {whose} no longer works");count($"kept from the {whose}");
                        True(row==null,$"{where}: {x} was named and stayed");
                    }
                }
                // Only secondaries change, and only those the receipt names.
                var (before,after)=(XDocument.Parse(from).Root!,XDocument.Parse(made2).Root!);var given=new List<Promise>();Is(after.Elements().Count(),before.Elements().Count());
                foreach(var (was,isNow) in before.Elements().Zip(after.Elements()))foreach(var (x,y) in was.Elements().Zip(isNow.Elements()))if(!XNode.DeepEquals(x,y))
                {
                    var id=was.Name.LocalName;True(x.Name=="Secondary"&&receipt.Rows.Any(z=>z.ActionId==id),$"{where}: {id} {x.Name} is not in a row");var slot=Sheet($"<Root><{id}>{y}</{id}></Root>")[id].Single();
                    given.Add(new(id,slot.Main.VJoy?$"joy {map.Saved[id].Device} {slot.Main.Key[4..]}":string.Join(' ',slot.With.Select(z=>z.Key).Order(StringComparer.Ordinal).Prepend(slot.Main.Key).Prepend("key"))));
                }
                Select(target);var active=hangar.Active;Select(inUse);Is(active.State,ReadState.Ready,where);
                foreach(var row in plan.Rows.Where(x=>x.State is SetupState.AlreadyThere or SetupState.Fills||agreed.Contains(x)&&x.State==SetupState.Replaces))if(mine.Assignments.FirstOrDefault(x=>x.Value.ActionId==row.ActionId) is{Key:not null} own){Is(Refused(mine,own.Key,active,map),"",$"{where}: {row.ActionId}");count("routes of the profile");}
                if(!writes.ContainsKey(target))writes[target]=[];writes[target].Push((receipt.Id,old,book.GetValueOrDefault(target,[])));
                book[target]=(old==null?[]:book.GetValueOrDefault(target,[])).Concat(book.GetValueOrDefault(inUse,[])).Where(x=>now[x.Action].Any(y=>Gives(y,x.Route))).Concat(given).Distinct().ToList();
            }
        }
    }

    static void Copies(Action<string,Action> test)
    {
        static CockpitProfile Next(Hangar hangar,string name,params (string,Assignment?)[] all)=>hangar.Profile=hangar.Store.Save(hangar.Store.Create("pz55",name).Id,1,Change(all));
        static string Names(IEnumerable<SetupRow> rows)=>string.Join(' ',rows.Select(x=>x.ActionId));
        static Assignment Flip(string action,string key,params string[] with)=>Key(action,key,with) with{Mode=PressMode.EveryFlip};
        test("Cockpit: a copy grown from a copy keeps the routes that one had, or is not written",()=>
        {
            WindowsOnly();
            foreach(var key in new[]{"Key_F6","Key_F5"})
            {
                // Profile A has Ctrl+F5 in the copy that Elite uses. Profile B adds a key to the next copy.
                var hangar=new Hangar(Pair(scoop)+Pair(heat),("COWL",Key(scoop,"Key_F5","Key_LeftControl")));var first=hangar.Profile;hangar.Write();hangar.Select("Panel");Next(hangar,"B",("BAT",Flip(heat,key)));
                var all=hangar.Everything;var plan=hangar.Plan("Next");Is(hangar.Everything,all);
                if(key=="Key_F6"){Is(plan.Problem,SetupProblem.None);Is(hangar.Setup.Preview(plan,[]),new());Is(hangar.Setup.Write(plan,[]).Rows.Count,2);hangar.Select("Next");Is(Refused(first,"COWL",hangar.Active,hangar.Store.Joystick),"");continue;}
                Is(plan.Problem,SetupProblem.CopyConflict);Is(new SetupConflict(scoop,heat),plan.Conflicts.Single());True(!plan.AnotherNameHelps,"every next copy starts from this one");Is(hangar.Refused(()=>hangar.Setup.Write(plan,plan.Rows)),SetupProblem.CopyConflict);
                Is(hangar.Refused(()=>hangar.Setup.Write(plan with{Problem=SetupProblem.None,Conflicts=[]},plan.Rows)),SetupProblem.CopyConflict,"asked again on the final bytes");Is(hangar.Everything,all);
            }
        });
        test("Cockpit: a clash that depends on the ticks is no reason to refuse the plan, and Preview says what Write will do",()=>
        {
            WindowsOnly();
            // The copy in use has Shift+H on scoop. This profile gives scoop another key, and plain H to heat, which is occupied too.
            var hangar=new Hangar(Pair(scoop)+Pair(heat,Keyboard("Key_1"),Keyboard("Key_2")),("COWL",Key(scoop,"Key_H","Key_LeftShift")));var old=hangar.Write().Rows.Single();hangar.Select("Panel");Next(hangar,"B",("COWL",Key(scoop,"Key_F5")),("BAT",Flip(heat,"Key_H")));
            var all=hangar.Everything;var plan=hangar.Plan("Next");Is(plan.Problem,SetupProblem.None);var (a,b)=(plan.Rows.Single(x=>x.ActionId==scoop),plan.Rows.Single(x=>x.ActionId==heat));True(a.State==SetupState.Replaces&&b.State==SetupState.Replaces);
            Is(hangar.Setup.Preview(plan,[a,b]),new(){NotCarried=[old]});Is(hangar.Setup.Preview(plan,[a]),new(){NotCarried=[old]});Is(hangar.Setup.Preview(plan,[]),new(){Problem=SetupProblem.NothingToDo});Is(hangar.Setup.Preview(plan,[b]),new(){Problem=SetupProblem.CopyConflict,Conflicts=[new(scoop,heat)]});
            try{hangar.Setup.Write(plan,[b]);throw new Exception("Expected a refusal");}catch(SetupException ex){Is(ex.Problem,SetupProblem.CopyConflict);Is(ex.Conflicts.Single(),new(scoop,heat));}
            hangar.Running=true;Is(hangar.Setup.Preview(plan,[a,b]).Problem,SetupProblem.GameRunning);hangar.Running=false;Is(hangar.Everything,all);hangar.Setup.Write(plan,[a,b]);Is(hangar.Setup.Preview(plan,[a,b]).Problem,SetupProblem.ChangedSince,"the name is taken by now");
        });
        test("Cockpit: a route the pilot had for a while in their own preset is still a promise when they take it out again",()=>
        {
            WindowsOnly();
            // F5 is written for scoop. Then the pilot's own preset has it, and the copy is updated. Then the pilot removes it.
            var hangar=new Hangar(Pair(scoop)+Pair(heat)+Pair(vision),("COWL",Key(scoop,"Key_F5")));hangar.Write();void Body(string primary)=>hangar.Put("Pilot.4.2.binds",Preset("Pilot",Pair(scoop,primary)+Pair(heat)+Pair(vision)));
            Body(Keyboard("Key_F5"));Next(hangar,"B",("BAT",Flip(heat,"Key_F6")));Is(hangar.Write().Rows.Count,2);Body(none);Next(hangar,"C",("NAV",Key(vision,"Key_F7")));var plan=hangar.Plan();Is(hangar.Setup.Preview(plan,[]),new());hangar.Setup.Write(plan,[]);
            hangar.Select("Panel");Is(string.Join(' ',hangar.Active.Actions.Select(x=>x.Secondary!.Label)),"F5 F6 F7");
            // A row that is blocked now, and a primary the pilot changed: the empty secondary can still hold what was there.
            hangar.Select("Pilot");Body(Keyboard("Key_1"));Next(hangar,"D",("COWL",Key(scoop,"Key_F9") with{Mode=PressMode.Hold}),("NAV",Key(vision,"Key_F8")));plan=hangar.Plan();Is(plan.Rows.Single(x=>x.ActionId==scoop).State,SetupState.Blocked);hangar.Setup.Write(plan,plan.Rows);hangar.Select("Panel");Is(hangar.Active.Actions[0].Secondary!.Label,"F5");
        });
        test("Cockpit: a button on another vJoy device does not stand for the one that was promised",()=>
        {
            WindowsOnly();
            foreach(var device in new[]{1,2})
            {
                // Written without a number and saved on device 1. Then the pilot puts the same button of a numbered device on that action.
                var hangar=new Hangar(Pair(scoop)+Pair(heat)+Pair(gear,Joystick(9)),("COWL",Joy(scoop)));var old=hangar.Write().Rows.Single();Is(old.After.DeviceIndex,null);Is(hangar.Store.Joystick.Saved[scoop],new(1,1));var first=hangar.Profile;
                hangar.Put("Pilot.4.2.binds",Preset("Pilot",Pair(scoop,Joystick(1,index:device),Keyboard("Key_F9"))+Pair(heat)+Pair(gear)));hangar.Add(("BAT",Flip(heat,"Key_F7")));var plan=hangar.Setup.Plan(hangar.Profile,hangar.Active,vjoy with{Device=2},hangar.Store.Joystick,"Panel");
                Is(plan.Problem,SetupProblem.None);var preview=hangar.Setup.Preview(plan,[]);Is(preview.Problem,SetupProblem.None);Is(Names(preview.Leaves),device==1?"":scoop,"device "+device);if(device==2){Is(preview.Leaves.Single(),old,"as it was written");True(plan.KeptBy(old)==null);}
                hangar.Setup.Write(plan,[]);hangar.Select("Panel");Is(Refused(first,"COWL",hangar.Active,hangar.Store.Joystick)=="",device==1);
            }
        });
        test("Cockpit: after any random history each write keeps, or named before, every route earlier writes gave",()=>
        {
            WindowsOnly();var counts=new SortedDictionary<string,int>();RandomCopies(4207,120,x=>counts[x]=counts.GetValueOrDefault(x)+1);
            var report=string.Join(", ",counts.Select(x=>x.Key+" "+x.Value));Console.WriteLine("     random copies: "+report);
            foreach(var (what,least) in new[]{("written",100),("grown from a copy",20),("undone",10),("conflicts",10),("another name helps",3),("another name does not help",3),("gone from the copy, named",3),("gone from the copy in use, named",2),("kept from the copy",30),("kept from the copy in use",20),("vJoy named another way",20),("copies changed in Elite",10),("general keys from elsewhere",10)})True(counts.GetValueOrDefault(what)>=least,$"too few to prove anything: {what}. {report}");
        });
    }
}
