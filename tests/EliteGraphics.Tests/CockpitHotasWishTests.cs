using System.Text;
using System.Xml.Linq;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

/// <summary>
/// Random presets, plans, placed inputs, picks, fixes, steps back and carries. Beside the app a second account is kept, in plain words: what each slot is for.
/// Every step tells the account what it is for. Nothing is worked out from what came out of the app, and nothing here may use the app's own comparisons.
/// Whenever the app would write a copy, its bytes are held against that account.
/// </summary>
static partial class CockpitTests
{
    /// <summary>One input as the pilot means it: a control of a model, or a signal of one controller.</summary>
    sealed record Meaning(string Model,string Control,string Way,string Signal);
    /// <summary>One wish for one slot, the same object for as long as nobody makes another one of it. No parts: nothing is to be there. Long: a long press. Was: what the slot lost to Partner, the wish of another action, and only for it.</summary>
    sealed class Wish(Meaning[] parts,string was="",string action="",Wish? partner=null,bool held=false){public readonly Meaning[] Parts=parts;public readonly bool Long=held;public readonly string Was=was,Action=action;public readonly Wish? Partner=partner;public bool IsRoom=>Action!="";}
    static readonly (string Model,string Control,string Token)[] controls=[(stickId,"TRIGGER","Joy_1"),(stickId,"A","Joy_2"),(stickId,"B","Joy_3"),(stickId,"TWIST","Joy_RZAxis"),(stickId,"STICK.X","Joy_XAxis"),
        (proId,"S.TRIGGER","Joy_1"),(proId,"S.A","Joy_3"),(proId,"D","Joy_7"),(proId,"E","Joy_8"),(proId,"S.T1.UP","Joy_9"),(proId,"THROTTLE","Joy_ZAxis"),(proId,"S.TWIST","Joy_RZAxis"),
        (oldId,"S.TRIGGER","Joy_1"),(oldId,"D","Joy_7"),(oldId,"S.T1.UP","Joy_9"),(oldId,"THROTTLE","Joy_ZAxis")];

    static void HotasWishes(Action<string,Action> test)=>test("HOTAS wishes: a copy never says anything else than the pilot meant, whatever happened on the way",()=>
    {
        var seen=new Dictionary<string,int>();void Count(string what)=>seen[what]=seen.GetValueOrDefault(what)+1;string[] buttons=[fire,scoop,gear,heat,vision],axes=[yaw,throttle],models=[stickId,proId,oldId];
        for(var seed=0;seed<900;seed++)
        {
            var dice=new Random(seed);T Of<T>(IReadOnlyList<T> all)=>all[dice.Next(all.Count)];bool Chance(double part)=>dice.NextDouble()<part;
            static string Bare_(string press)=>press.Replace("Pos_","").Replace("Neg_","");static string Way(string press)=>press.Contains("Pos_")?"Pos_":press.Contains("Neg_")?"Neg_":"";
            static string Beside(string key)=>key.EndsWith(".Primary")?key[..^7]+"Secondary":key.EndsWith(".Secondary")?key[..^9]+"Primary":key;
            // ~ in front: a long press. It is another press than the short one, and the same inputs.
            static string[] Parts(string press)=>press.TrimStart('~').Split('+',StringSplitOptions.RemoveEmptyEntries);static bool Long(string press)=>press.StartsWith('~');static bool Inputs(string a,string? b)=>b!=null&&a.TrimStart('~')==b.TrimStart('~');static string Joined_(IReadOnlyList<string> all)=>all.Count==0?"":string.Join('+',[..all.Take(all.Count-1).Order(StringComparer.Ordinal),all[^1]]);static string Key(DeviceKey x)=>x.Device+(x.Index is {} i?"#"+i:"");

            // The preset as plain text by slot, and its file.
            var elite=new Elite();var slots=new Dictionary<string,string>();string preset="Pilot";var there=new HashSet<string>();
            // Elite's list, row by row: the two IDs of the plain X52 can have one name there, or one of them has another name, and a row can be missing. Null: no list.
            static string First_(string model)=>model==stickId?x56:model==proId?pro:x52;string[] raws=["07382221","06A30762","06A30255","06A3075C"];Dictionary<string,string>? rows=null;
            void List(){rows=null;elite.Stock("DeviceMappings.xml","<Root/>");if(Chance(0.4))return;rows=[];foreach(var x in raws)if(Chance(0.8))rows[x]=First_(Model(x));if(Chance(0.35)&&rows.ContainsKey(raws[2])&&rows.ContainsKey(raws[3]))rows[raws[dice.Next(2,4)]]="AnotherX52";elite.Stock("DeviceMappings.xml","<Root>"+string.Concat(rows.Select(x=>$"<{x.Value}><PID>{x.Key[4..]}</PID><VID>{x.Key[..4]}</VID></{x.Value}>"))+"</Root>");}
            string? Name__(string model)=>rows?.Where(x=>Model(x.Key)==model).Select(x=>x.Value).Distinct().ToArray() is [var only]?only:null;static string Of_(string key)=>key.Split('#')[0];static string Number(string key)=>key.Contains('#')?key[key.IndexOf('#')..]:"";
            // What could be one controller: one name, or the listed name beside a raw ID of its model, with numbers that do not differ. Nobody knows, so nothing may come of it.
            static bool Maybe(string a,string b){var (x,y)=(a.Split(' '),b.Split(' '));var (n,m)=(Number(x[0]),Number(y[0]));var model=Model(Of_(x[0]));return x[1]==y[1]&&(n==m||n==""||m=="")&&(Of_(x[0])==Of_(y[0])||model==Model(Of_(y[0]))&&(Of_(x[0])==First_(model)||Of_(y[0])==First_(model)));}
            static bool Twice(string a,string b){var (x,y)=(Parts(a),Parts(b));return x.Length>0&&y.Length>0&&Maybe(x[^1],y[^1])&&x[..^1].All(p=>y[..^1].Any(q=>Maybe(p,q)))&&y[..^1].All(p=>x[..^1].Any(q=>Maybe(p,q)));}static bool Itself(string a){var x=Parts(a);return x.Where((p,n)=>x.Skip(n+1).Any(q=>Maybe(p,q))).Any();}
            string Some(bool axis){var device=Of(there.Concat(there).Append("Keyboard").ToArray());return device=="Keyboard"&&!axis?"Keyboard Key_"+Of(["A","B","C"]):device=="Keyboard"?"":device+" "+(axis?Of(["Joy_XAxis","Joy_RZAxis","Joy_ZAxis"]):Of(["Joy_1","Joy_1","Joy_1","Joy_2","Joy_3","Joy_3","Joy_7","Joy_9","Joy_50","Pos_Joy_XAxis","Pos_Joy_RZAxis"]));}
            string Held(string main)=>main!=""&&!main.StartsWith("Key")&&Chance(0.2)&&there.Count>0&&$"{Of(there.ToArray())} {Of(["Joy_7","Joy_3","Joy_XAxis","Pos_Joy_XAxis"])}" is var held&&held!=main?held+"+"+main:main;
            string Xml(string key,string name){var all=Parts(slots[key]);string One(string x){var at=x.Split(' ');var id=at[0].Split('#');return On(id[0],at[1],id.Length>1?int.Parse(id[1]):null);}var xml=all.Length==0?Slot(name,none):Slot(name,One(all[^1]),[..all[..^1].Select(One)]);return Long(slots[key])?xml.Replace($"</{name}>",$"<Hold Value=\"1\"/></{name}>"):xml;}
            ControlMap Read(){elite.Start(preset).Own(preset+".4.2.binds",Preset(preset,string.Concat(buttons.Select(x=>$"<{x}>{Xml(x+".Primary","Primary")}{Xml(x+".Secondary","Secondary")}</{x}>"))+string.Concat(axes.Select(x=>$"<{x}>{Xml(x+".Axis","Binding")}</{x}>"))));return Ready(Map(elite));}
            void Fill(IEnumerable<string> keys,double full){foreach(var key in keys.ToArray())slots[key]=!Chance(full)?"":key.EndsWith("Axis")?Some(true):Held(Some(false)) is var made&&made!=""&&Chance(0.15)?"~"+made:made;}
            string[] Names_(string model)=>[..slots.Values.SelectMany(Parts).Select(x=>x.Split(' ')[0]).Where(x=>Model(x.Split('#')[0])==model).Distinct()];
            // Each model can be there under a number, under two, and once more without one.
            void Arrive(){there.Clear();foreach(var (name,often) in new[]{(x56,0.55),(pro,0.45),(x52,0.3)}.SelectMany(x=>Chance(0.7)?new[]{x}:raws.Where(y=>Model(y)==Model(x.Item1)&&Chance(0.7)).Select(y=>(y,x.Item2)).Concat(Chance(0.3)?[x]:[])).ToArray())foreach(var number in new[]{"#0","#1",""})if(Chance(number==""?often/2:often))there.Add(name+number);}
            foreach(var x in buttons)foreach(var side in new[]{".Primary",".Secondary"})slots[x+side]="";foreach(var x in axes)slots[x+".Axis"]="";List();var late=Chance(0.6);if(!late)Arrive();Fill(slots.Keys,0.45);if(Chance(0.4)){slots[vision+".Primary"]="";slots[vision+".Secondary"]="Keyboard Key_A";}var map=Read();var page=new Page(Folder(),()=>map);var cowl=Cowl(vision,"Key_A");

            // The second account.
            var wants=new Dictionary<string,Wish>();var places=new Dictionary<(string Model,string Control),string>();var picked=new Dictionary<string,string>();var kept=new List<Dictionary<string,Wish>>();
            var steps=new EditHistory<MapDraft>();var told=new Dictionary<string,(Dictionary<string,Wish> Before,Dictionary<string,Wish> After)>();
            string? Token(string model,string control){if(places.TryGetValue((model,control),out var found))return found;var first=controls.First(x=>x.Model==model&&x.Control==control).Token;return places.Any(x=>x.Key.Model==model&&x.Value==first)?null:first;}
            // The one in the preset, or the picked one of several. When the picked one has gone, nobody says that another one is meant. With none left it is still the picked one.
            // Without any in the preset and without a pick, the one the pilot has worked with, or the name in Elite's list.
            string[] Wanted(string model)=>[..wants.Values.SelectMany(y=>y.Parts).Where(y=>y.Signal!="").Select(y=>y.Signal.Split(' ')[0]).Where(y=>Model(Of_(y))==model).Distinct()];
            string? Chosen(string model)
            {
                var all=Names_(model);if(picked.TryGetValue(model,out var x))return all.Length==0||all.Contains(x)?x:null;if(all.Length>0)return all.Length==1?all[0]:null;
                var mine=Wanted(model);var numbered=mine.Where(y=>y.Contains('#')).ToArray();
                return numbered.Length==1?numbered[0]:Name__(model) is {} known?known:mine.Length==1?mine[0]:null;
            }
            // Null: nobody can say it yet. A signal without a number belongs to the only or picked one, unless the preset has an entry like that.
            string? Says(Meaning x)
            {
                if(x.Signal=="")return Chosen(x.Model) is {} key&&Token(x.Model,x.Control) is {} token?$"{key} {x.Way}{token}":null;
                var at=x.Signal.Split(' ');var model=Model(Of_(at[0]));return models.Contains(model)&&Number(at[0])==""&&!Names_(model).Contains(at[0])&&Chosen(model) is {} one&&Of_(one)==at[0]?one+" "+at[1]:x.Signal;
            }
            string? Whole_(Wish x){var all=x.Parts.Select(Says).ToArray();return all.Contains(null)?null:(x.Long?"~":"")+Joined_(all!);}
            // The same on the page, where a control that is open has a name as well.
            string OnPage(Meaning x)=>Says(x)??$"\u0001planned:{x.Model} {x.Way}{Token(x.Model,x.Control)??"?"+x.Control+(controls.First(y=>y.Model==x.Model&&y.Control==x.Control).Token.EndsWith("Axis")?"Axis":"")}";
            static string Text(BindingSlot? x){static string One(BindingKey y)=>y.Device+(y.DeviceIndex is {} i?"#"+i:"")+" "+y.Key;return x==null||x.IsEmpty?"":(x.Hold?"~":"")+Joined_([..x.Modifiers.Select(One),One(x.Main)]);}
            static SlotId Id(string key){var at=key.Split('.');return new(at[0],Enum.Parse<SlotKind>(at[1]));}static string Name_(SlotId x)=>x.ActionId+"."+x.Slot;
            Dictionary<string,string> All(MapDraft draft){var after=MapEditor.After(map,draft);return slots.Keys.ToDictionary(x=>x,x=>Text(after.Action(Id(x).ActionId)!.Slot(Id(x).Slot)));}
            bool InForce(Wish x,Func<string,string> copy)=>!x.IsRoom||(x.Partner!=null?Whole_(x.Partner)==x.Was:slots.Keys.Any(y=>y.StartsWith(x.Action+".")&&copy(y)==x.Was));
            // A new choice: a signal when the preset names the controller or the pilot works with one, and a plan when only a list or nothing names it.
            Meaning New(string model,string control,string way)=>Names_(model).Length==0&&page.Key(model)!.Index==null?new(model,control,way,""):new("","","",$"{Key(page.Key(model)!)} {way}{Token(model,control)}");

            // An input that the page had for this slot before stays what it was there, also when Elite has changed the slot meanwhile.
            Meaning Stays(string key,Meaning x)=>wants.TryGetValue(key,out var mine)&&page.Shown.Changes.Any(y=>Name_(y.Id)==key)&&mine.Parts.FirstOrDefault(y=>OnPage(y)==OnPage(x)) is {} same?same:x;
            // One edit. Means: what the slots are for after it, told by the step. What else it changes can only be room that is given back.
            void Do(string title,Func<MapDraft,Edit> work,Func<Dictionary<string,string>,Dictionary<string,string>,Dictionary<string,Wish?>> means)
            {
                var was=page.Shown;var before=All(was);var stored=page.Stored;var old=new Dictionary<string,Wish>(wants);var edit=work(was);if(edit.Problem!=EditProblem.None){Count("refused");if(edit.Problem==EditProblem.SameInput)Count("refused, the same");return;}
                var after=All(edit.Draft);Is(string.Join(' ',edit.Steps.Select(x=>Name_(x.Id)).Order()),string.Join(' ',slots.Keys.Where(x=>before[x]!=after[x]).Order()),"steps");var now=means(before,after);page.Keep(edit.Draft);
                foreach(var key in slots.Keys.Where(x=>before[x]!=after[x]&&!now.ContainsKey(x))){True(wants[key].IsRoom&&after[key]==slots[key],key+" changed and nobody asked");now[key]=null;Count("given back");}
                foreach(var (key,wish) in now)if(wish==null||after[key]==slots[key])wants.Remove(key);else{Is(after[key],wish.Parts.Length==0?"":(wish.Long?"~":"")+Joined_([..wish.Parts.Select(OnPage)]),"on the page "+key);wants[key]=wish;}
                Settle_(after);var id=title+" "+steps.GetHashCode()+" "+told.Count;steps.Did(id,stored,page.Stored);told[id]=(old,new(wants));
            }
            // Room without its wish goes, unless the action has the input in another way.
            void Settle_(Dictionary<string,string> after)
            {
                foreach(var (key,room) in wants.Where(x=>x.Value.IsRoom).ToArray())if(room.Partner!=null&&!wants.Values.Contains(room.Partner))if(after[key]!=slots[key]&&InForce(new(room.Parts,room.Was,room.Action,held:room.Long),x=>after[x]))wants[key]=new(room.Parts,room.Was,room.Action,held:room.Long);else wants.Remove(key);
            }
            void Judge()
            {
                // What is stored says the same as the account, control by control.
                var stored=page.Stored.Changes.ToDictionary(x=>Name_(x.Id));foreach(var (key,wish) in wants)if(!wish.IsRoom||wish.Partner!=null)True(stored.ContainsKey(key),key+" is not stored");
                foreach(var (key,change) in stored)
                {
                    if(!wants.TryGetValue(key,out var wish)){True(false,key+" is stored and nobody asked");return;}
                    Meaning Read_(BindingKey x)=>x.IsPlanned?InputDevices.Meant(InputDevices.Find(Model(x.Device))!,page.All.Placed,x.Key) is {} input?new(Model(x.Device),input.Id,Way(x.Key),""):new("","","","nothing"):new("","","",Key(new(x.Device,x.DeviceIndex))+" "+x.Key);
                    var parts=change.After.IsEmpty?[]:change.After.Modifiers.Append(change.After.Main).Select(Read_).ToArray();True(parts.Length==wish.Parts.Length&&(parts.Length==0||parts[^1]==wish.Parts[^1]&&parts.ToHashSet().SetEquals(wish.Parts))&&change.After.Hold==wish.Long,key+" is stored as something else");
                }
                var shown=page.Shown;var said=MapCheck.Check(map,shown,[]);
                // A control without a number, or a controller that is open, is never in a copy.
                var inForce=wants.Where(x=>shown.Changes.Any(y=>Name_(y.Id)==x.Key)).ToArray();if(said.Any(x=>x.Kind==FindingKind.DeviceElsewhere))Count("elsewhere");if(inForce.Any(x=>Whole_(x.Value)==null)){True(said.Any(x=>x.StopsCopy),"it must wait");Count("waits");if(said.Any(x=>x.Kind==FindingKind.SignalUnknown))Count("no signal");return;}
                if(said.Any(x=>x.StopsCopy)){Count("stopped");if(said.Any(x=>x.Kind==FindingKind.DeviceUnclear&&map.Devices.Any(y=>y.Key==x.Device)))Count("two names in one");return;}
                Count("written");if(inForce.Any(x=>x.Value.Long||Long(slots[x.Key])))Count("long");if(places.Count>0)Count("written, placed");if(picked.Count>0)Count("written, picked");if(preset!="Pilot")Count("written, carried");if(inForce.Any(x=>x.Value.Parts.Select(Says).Any(y=>!y!.Split(' ')[0].Contains('#')&&!y.StartsWith("Key"))))Count("written, no number");var used=inForce.SelectMany(x=>x.Value.Parts).Select(x=>Model(Says(x)!.Split(' ')[0].Split('#')[0])).ToHashSet();if(used.Contains(proId)&&used.Contains(oldId))Count("written, both X52");if(rows?.ContainsValue("AnotherX52")==true&&used.Contains(oldId))Count("written, rows differ");if(inForce.SelectMany(x=>x.Value.Parts).Any(x=>raws.Contains(Of_(Says(x)!.Split(' ')[0]))))Count("written, raw");
                var root=XDocument.Parse(Encoding.UTF8.GetString(Written_(map,shown))).Root!;var copy=slots.Keys.ToDictionary(x=>x,x=>Press_(root.Element(x.Split('.')[0])!.Element(x.EndsWith("Axis")?"Binding":x.Split('.')[1])!));
                foreach(var key in slots.Keys)
                {
                    string at=$"{key} had [{slots[key]}], has [{copy[key]}]";wants.TryGetValue(key,out var wish);var all=wish==null?null:Whole_(wish);
                    if(wish==null){Is(copy[key],slots[key],at+", nobody asked");continue;}
                    True(!Itself(copy[key])||Itself(slots[key]),at+", it could hold itself");True(key.EndsWith("Axis")||!Twice(copy[key],copy[Beside(key)])||Twice(slots[key],slots[Beside(key)]),at+", the action could have it twice");True(key.EndsWith("Axis")||copy[key]==""||!Inputs(copy[key],copy[Beside(key)])||Inputs(slots[key],slots[Beside(key)]),at+", the action has it twice");
                    if(wish.IsRoom)
                    {
                        // Empty only while the other action has the press in this very copy. Always so when the wish itself is in it, and not when a long press in its other slot keeps it out, or when a swap gives the slot what the other one has.
                        var needed=InForce(wish,x=>copy[x]);if(copy[key]!=slots[key]){True(needed&&slots.Keys.Any(x=>x.StartsWith(wish.Action+".")&&copy[x]==slots[key]),at+", without its reason "+wish.Action);Is(copy[key],all,at);Count("room");}
                        else{True(!needed||wish.Partner==null||slots[key]==all||all!=""&&Inputs(copy[Beside(key)],all)||wants.Any(x=>x.Value==wish.Partner&&copy[x.Key]!=Whole_(x.Value)),at+", the room is not made");Count("room not needed");}continue;
                    }
                    if(copy[key]!=all){True(copy[key]==slots[key]&&wish.Parts.Length>0&&Inputs(copy[Beside(key)],all),at+", a wish is lost");Count("once");}
                }
            }
            string doing="",note="";for(var step=0;step<18;step++)
            {
                try
                {
                string[] what=["plan","plan","plan","plan","chord","place","place","pick","pick","preset","clear","move","undo","undo","redo","version","restart","carry"];var fixes=MapCheck.Check(map,page.Shown,[cowl]).SelectMany(x=>x.Fixes.Select(y=>(Finding:x,Fix:y))).ToArray();
                var asked=models.Any(x=>Names_(x).Length>1&&!picked.ContainsKey(x)||Names_(x).Length==1&&Chosen(x)==null);
                // Often the plans come first, then the controllers, then the pick and the fixes, and then something changes below them.
                doing=late&&step<3?"plan":late&&step==3?"preset":asked&&Chance(0.5)?"pick":Chance(0.5)&&fixes.Length>0?"fix":wants.Values.Any(x=>x.IsRoom)&&Chance(0.5)?Of(["carry","pick","pick","place","plan"]):Of(what);
                (InputRef At,string Model,string Control)? Any(bool axis){var all=controls.Where(x=>x.Token.EndsWith("Axis")==axis).OrderBy(_=>dice.Next()).FirstOrDefault(x=>Token(x.Model,x.Control)!=null&&page.Key(x.Model)!=null);return all.Model==null?null:(new(page.Key(all.Model)!,Token(all.Model,all.Control)!),all.Model,all.Control);}
                switch(doing)
                {
                    case "plan":
                    {
                        var axis=Chance(0.2);var half=!axis&&Chance(0.25);if(Any(axis||half) is not {} x)break;var way=half?"Pos_":"";var action=Of(axis?axes:buttons);SlotKind? slot=axis?SlotKind.Axis:Chance(0.4)?null:Of<SlotKind>([SlotKind.Primary,SlotKind.Secondary]);
                        Do(doing,y=>MapEditor.Assign(map,y,x.At with{Token=way+x.At.Token},action,slot),(before,_)=>{var key=action+"."+(slot??(before[action+".Primary"]==""?SlotKind.Primary:SlotKind.Secondary));return new(){[key]=new([Stays(key,New(x.Model,x.Control,way))])};});break;
                    }
                    case "chord":
                    {
                        if(Any(false) is not {} main||Any(false) is not {} held||main.At==held.At)break;var key=Of(buttons)+"."+Of(["Primary","Secondary"]);BindingKey One(InputRef y)=>new(y.Device.Device,y.Device.Index,y.Token);
                        var slot=new BindingSlot(main.At.Device.Device,main.At.Device.Index,main.At.Token,[One(held.At)]);if(All(page.Shown) is var now&&(now[key]==Text(slot)||Inputs(now[Beside(key)],Text(slot))))break;Do(doing,y=>MapEditor.Put(map,y,new Dictionary<SlotId,BindingSlot>{[Id(key)]=slot}),(_,_)=>new(){[key]=new([..new[]{New(held.Model,held.Control,""),New(main.Model,main.Control,"")}.Select(y=>Stays(key,y))])});Count("chord");break;
                    }
                    case "clear":{var full=All(page.Shown).Where(x=>x.Value!="").Select(x=>x.Key).ToArray();if(full.Length==0)break;var key=Of(full);Do(doing,x=>MapEditor.Clear(map,x,[Id(key)]),(_,_)=>new(){[key]=new([])});break;}
                    case "move":
                    {
                        var axis=Chance(0.2);if(Any(axis) is not {} from||Any(axis) is not {} to)break;var swap=Chance(0.5);string a=Key(from.At.Device)+" "+from.At.Token,b=Key(to.At.Device)+" "+to.At.Token;note=$"{a} > {b} {swap}";
                        Do(swap?"swap":doing,x=>MapEditor.Move(map,x,from.At,to.At,null,swap),(before,after)=>
                        {
                            // Each slot that took part, with what its parts were for.
                            var old=slots.Keys.Where(x=>before[x]!=after[x]&&Parts(before[x]).Any(y=>Bare_(y)==Bare_(a)&&(axis||y==a)||swap&&Bare_(y)==Bare_(b)&&(axis||y==b))).ToDictionary(x=>x,x=>wants.TryGetValue(x,out var mine)&&mine.Parts.Length>0&&Inputs(Joined_([..mine.Parts.Select(OnPage)]),before[x])?mine.Parts:[..Parts(before[x]).Select(y=>new Meaning("","","",y))]);
                            bool Is_(Meaning x,string input)=>OnPage(x) is var y&&(y==input||axis&&Bare_(y)==input);
                            // Two inputs that change places take along what they stood for. A plan goes before a signal, but two that only change places in one chord stay what they were there. What the pilot picks anew stands for itself.
                            Meaning To(Meaning[] own,Meaning x,string input,(InputRef At,string Model,string Control) next)=>swap&&own.FirstOrDefault(y=>OnPage(y)==input.Replace(" "," "+Way(OnPage(x)))) is {} here?here:(swap?old.Values.SelectMany(y=>y).Where(y=>Is_(y,input)).OrderBy(y=>y.Signal==""?0:y.Signal.Contains('#')?2:1).FirstOrDefault():null) is {} stood?stood.Signal==""?stood with{Way=Way(OnPage(x))}:stood with{Signal=Bare_(stood.Signal).Replace(" "," "+Way(OnPage(x)))}:New(next.Model,next.Control,Way(OnPage(x)));
                            return old.ToDictionary(x=>x.Key,x=>(Wish?)new Wish([..x.Value.Select(y=>Is_(y,a)?To(x.Value,y,b,to):swap&&Is_(y,b)?To(x.Value,y,a,from):y)],held:Long(before[x.Key])));
                        });break;
                    }
                    case "fix":
                    {
                        var rare=fixes.Where(x=>x.Fix.Kind!=FixKind.LeaveOut&&x.Fix.Kind!=FixKind.ClearOther).ToArray();var rooms=fixes.Where(x=>x.Fix.Kind is FixKind.ClearOther or FixKind.Swap).ToArray();var (finding,fix)=Of(rooms.Length>0&&Chance(0.5)?rooms:rare.Length>0&&Chance(0.5)?rare:fixes);Count(fix.Kind.ToString());var key=Name_(fix.Slot);
                        if(fix.Kind==FixKind.UseNamed)
                        {
                            // It names one controller. Every part of that one changes, and no other one. What the preset or the other slot of the action has by then is nothing to wish for.
                            string from=Key(fix.Device!),to=Key(fix.Goal!);Is(Names_(Model(fix.Device!.Device)).Single(),to);True(finding.Device==fix.Device&&wants.Values.Any(x=>x.Parts.Any(y=>y.Signal.StartsWith(from+" "))),"it is the one on the card");
                            page.Keep(Done(MapCheck.Apply(map,page.Shown,finding,fix)));steps.Clear();foreach(var x in wants.Where(x=>x.Value.Parts.Any(y=>y.Signal.StartsWith(from+" "))).Select(x=>x.Key).ToArray())wants[x]=new([..wants[x].Parts.Select(y=>y.Signal.StartsWith(from+" ")?y with{Signal=to+y.Signal[from.Length..]}:y)],held:wants[x].Long);
                            var after=All(page.Shown);foreach(var x in wants.Keys.Where(x=>page.Stored.Changes.All(y=>Name_(y.Id)!=x)&&wants[x].Parts.Any(y=>y.Signal.StartsWith(to+" "))&&(Inputs(after[Beside(x)],Whole_(wants[x]))||Whole_(wants[x])==slots[x])).ToArray())wants.Remove(x);Settle_(after);break;
                        }
                        var first=finding.One.Slot is {} one?finding.One.ActionId+"."+one:"";var partner=finding.One.Changed&&finding.Two is{Changed:false}?wants.GetValueOrDefault(first):null;
                        // An axis and one of its directions are two presses. What the fix empties then is the pilot's own doing.
                        if(partner!=null&&Whole_(partner)!=slots[key]){partner=null;Count("by hand");}
                        Do(doing,x=>MapCheck.Apply(map,x,finding,fix),(_,_)=>fix.Kind switch
                        {
                            FixKind.ClearOther=>new(){[key]=partner==null?new([]):new([],slots[key],finding.One.ActionId,partner)},
                            FixKind.Swap=>new(){[key]=new([..Parts(slots[first]).Select(x=>new Meaning("","","",x))],partner==null?"":slots[key],partner==null?"":finding.One.ActionId,partner,Long(slots[key]))},
                            FixKind.UseOtherSlot=>new(){[key]=wants[Beside(key)],[Beside(key)]=null},
                            _=>new(){[key]=null}
                        });break;
                    }
                    case "place":
                    {
                        var some=wants.Values.Where(x=>x.Partner!=null).SelectMany(x=>x.Partner!.Parts).Where(x=>x.Signal=="").ToArray();var (model,control,token)=some.Length>0&&Chance(0.5)&&Of(some) is var mine?controls.First(x=>x.Model==mine.Model&&x.Control==mine.Control):Of(controls);token=Of<string>(token.EndsWith("Axis")?["Joy_XAxis","Joy_RZAxis","Joy_ZAxis","Joy_VAxis"]:["Joy_1","Joy_2","Joy_3","Joy_7","Joy_9","Joy_50","Joy_51"]);
                        // A number that the table gives to a control outside this small world stays away.
                        if(InputDevices.Find(model)!.ByToken(token) is {} taken&&!controls.Any(x=>x.Model==model&&x.Control==taken.Id))break;
                        foreach(var old in places.Where(x=>x.Key.Model==model&&x.Value==token).ToArray())places.Remove(old.Key);places[(model,control)]=token;var from=page.All.Placed;page.Place(model,token,control);var any=steps.Undo!=null;steps.Map(x=>InputDevices.Reseat(x,from,page.All.Placed));Is(steps.Undo!=null,any,"the steps stay");break;
                    }
                    case "pick":{var open=models.Where(x=>Names_(x).Length>1||Names_(x).Length==1&&Chosen(x)==null).ToArray();if(open.Length==0)break;var model=Of(open);var key=Of(Names_(model).Where(x=>!picked.TryGetValue(model,out var y)||x!=y).ToArray());picked[model]=key;page.Pick(new(key.Split('#')[0],key.Contains('#')?int.Parse(key.Split('#')[1]):null));break;}
                    case "preset":
                    {
                        // Elite numbers a controller anew, or it is another one. Nobody can tell.
                        if(Chance(0.4)){var name=Of([x56,pro,x52]);foreach(var key in slots.Keys.ToArray())slots[key]=slots[key].Replace(name+"#0",name+"#?").Replace(name+"#1",name+"#0").Replace(name+"#?",name+"#1");there=[..there.Select(x=>x.StartsWith(name+"#")?name+(x.EndsWith('0')?"#1":"#0"):x)];}
                        // Elite writes another name for the same number, and its list can be another one. Whether it is the same controller, only the list says.
                        else if(Chance(0.6)){var used=raws.Where(x=>there.Any(y=>Model(Of_(y))==Model(x))).ToArray();var raw=Of(used.Length>0?used:raws);var (from,to)=Chance(0.5)?(raw,First_(Model(raw))):(First_(Model(raw)),raw);string New_(string x)=>string.Join('+',x.Split('+').Select(y=>y.TrimStart('~') is var z&&(z.StartsWith(from+" ")||z.StartsWith(from+"#"))?(y[0]=='~'?"~":"")+to+z[from.Length..]:y));foreach(var key in slots.Keys.ToArray())slots[key]=New_(slots[key]);there=[..there.Select(New_)];if(Chance(0.4))List();Count("renamed");}
                        else if(late&&step==3||Chance(0.5))Arrive();foreach(var key in slots.Keys.Where(x=>!x.EndsWith("Axis")&&slots[x]!=""&&Chance(0.08)).ToArray())slots[key]=Long(slots[key])?slots[key][1..]:"~"+slots[key];Fill(slots.Keys.Where(x=>(!wants.ContainsKey(x)||Chance(0.1))&&Chance(late&&step==3?0.7:0.3)),0.6);
                        // Now and then the pilot has made a wish come true in Elite, in the other slot.
                        if(Chance(0.2)&&wants.Where(x=>!x.Key.EndsWith("Axis")&&!wants.ContainsKey(Beside(x.Key))&&x.Value.Parts.Length>0&&Whole_(x.Value)!=null).Select(x=>x.Key).ToArray() is{Length:>0} own&&Of(own) is var mine)slots[Beside(mine)]=Whole_(wants[mine])!;map=Read();
                        // What no longer fits the slot is looked at again, and here the pilot always gives it up.
                        var stale=MapCheck.Check(map,page.Shown,[]).Where(x=>x.Kind==FindingKind.Stale).Select(x=>new SlotId(x.One.ActionId,x.One.Slot!.Value)).ToArray();if(stale.Length>0)Do("stale",x=>MapEditor.Revert(map,x,stale),(_,_)=>stale.ToDictionary(Name_,_=>(Wish?)null));break;
                    }
                    case "undo":case "redo":
                    {
                        if((doing=="undo"?steps.Undo:steps.Redo) is not {} x)break;var now=page.Stored;if(!now.Equals(doing=="undo"?x.After:x.Before)){steps.Clear();break;}page.Store.SaveHotas(page.All.With(doing=="undo"?x.Before:x.After));Is((doing=="undo"?steps.StepBack(now):steps.StepForward(now))!=null,true);wants=new(doing=="undo"?told[x.Title].Before:told[x.Title].After);Count(doing);if(places.Count>0)Count(doing+", placed");break;
                    }
                    case "version":
                        if(page.Id=="")break;if(kept.Count>0&&Chance(0.5)){var at=dice.Next(kept.Count);var old=kept[at];var made=page.Store.HotasVersions(page.Id).Count;page.Store.RestoreVersion(page.All,page.Id,at+1);var count=page.Store.HotasVersions(page.Id).Count;if(count==made+2)kept.Add(wants);if(count>made)kept.Add(old);Is(kept.Count,count);wants=new(old);Count("restored");}
                        else{var count=page.Store.HotasVersions(page.Id).Count;page.Store.KeepVersion(page.All,page.Id,"v",VersionOrigin.Saved);if(page.Store.HotasVersions(page.Id).Count>count)kept.Add(new(wants));}break;
                    case "restart":page=page.Again();steps.Clear();break;
                    case "carry":
                    {
                        if(preset!="Pilot"||wants.Count==0)break;var source=page.Stored;var old=new Dictionary<string,string>(slots);preset="Custom";if(Chance(0.4))Arrive();if(Chance(0.3))List();Fill(slots.Keys.Where(_=>Chance(0.25)),0.7);map=Read();
                        var (draft,left)=MapEditor.Carry(map,source,page.Keys,page.All.Placed);page.Store.SaveHotas(page.All.With(draft));var mine=wants;wants=[];kept.Clear();steps.Clear();Count("carried");if(left.Count>0)Count("left");
                        foreach(var x in draft.Changes){var key=Name_(x.Id);wants[key]=mine[key];old[key]=Text(x.Before);Is(slots[key],old[key],"only where it is as it was");}
                        foreach(var x in left)Is(wants.ContainsKey(Name_(x.Id)),false,"left and carried");
                        foreach(var (key,wish) in mine.Where(x=>!wants.ContainsKey(x.Key)&&left.All(y=>Name_(y.Id)!=x.Key)))
                        {
                            // Said to be done: then it is, on the very controller.
                            var all=Whole_(wish);True(all!=null&&(slots[key]==all||slots[Beside(key)]==all||wants.TryGetValue(Beside(key),out var twin)&&Whole_(twin)==all),$"{key} [{all}] is not done");Count("done");
                        }
                        // A slot gives its input away here only when a wish for that very input came along or is done here. A clear by hand that had to do with one is room from here on.
                        foreach(var (key,wish) in wants.ToArray())
                        {
                            var change=draft.Changes.Single(x=>Name_(x.Id)==key);if(change.For is not {} action){True(!wish.IsRoom,key+" forgets its reason");continue;}
                            var partner=mine.GetValueOrDefault(action+"."+change.ForSlot);True(slots.Keys.Any(x=>x.StartsWith(action+".")&&(slots[x]==old[key]||wants.TryGetValue(x,out var y)&&Whole_(y)==old[key])),key+" is given away for nothing");Count("emptied");
                            wants[key]=new(wish.Parts,old[key],action,partner!=null&&wants.Values.Contains(partner)?partner:null,wish.Long);
                        }
                        break;
                    }
                }
                Judge();
                }
                catch(Exception ex){throw new Exception($"seed {seed}, step {step}: {ex.Message} · {Story()}",ex);}
            }
            // What both accounts say, for the one who has to find the mistake.
            string Story()=>$"{doing} {note} in {preset}\npreset {string.Join(", ",slots.Where(x=>x.Value!="").Select(x=>x.Key+"="+x.Value))}\nwants {string.Join(", ",wants.Select(x=>$"{x.Key}=[{string.Join('+',x.Value.Parts.Select(y=>y.Model+" "+y.Way+y.Control+y.Signal))}]{(x.Value.IsRoom?$" for {x.Value.Action} ({x.Value.Partner!=null})":"")}"))}\nstored {string.Join(", ",page.Stored.Changes.Select(x=>$"{Name_(x.Id)}={x.After.Label}#{x.After.DeviceIndex}{(x.For is {} y?$" for {y}.{x.ForSlot}":"")}"))}\nshown {string.Join(", ",page.Shown.Changes.Select(x=>$"{Name_(x.Id)}={x.After.Label}#{x.After.DeviceIndex}"))}\nplaces {string.Join(", ",places)} picks {string.Join(", ",picked)}\nlist {(rows==null?"none":string.Join(", ",rows))}";
        }
        if(Environment.GetEnvironmentVariable("HOTAS_COUNTS")!=null)Console.WriteLine(string.Join(", ",seen.OrderBy(x=>x.Key).Select(x=>x.Key+" "+x.Value)));
        foreach(var what in new[]{"waits","no signal","elsewhere","written","written, placed","written, picked","written, carried","written, no number","written, both X52","written, rows differ","written, raw","renamed","by hand","two names in one","room","room not needed","given back","once","long","chord","ClearOther","Swap","UseOtherSlot","UseNamed","carried","left","done","emptied","undo","redo","undo, placed","redo, placed","restored"})True(seen.GetValueOrDefault(what)>=3,what+" "+seen.GetValueOrDefault(what));
    });
}
