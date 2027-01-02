using EliteGraphics.Core.Cockpit;

/// <summary>Random presets and drafts. The judgement here is written from the rules alone, on plain text, and must not use the app's own comparisons.</summary>
static partial class CockpitTests
{
    /// <summary>"device|index|token" for the input and each held one.</summary>
    sealed record Press(string Main,string[] With,bool Long)
    {
        public bool Equals(Press? x)=>x!=null&&Main==x.Main&&Long==x.Long&&With.Order().SequenceEqual(x.With.Order());
        public override int GetHashCode()=>Main.GetHashCode();
    }
    // Letter: where it is heard. a everywhere, s ship, l landing, m menu, v vehicle, f on foot, u unknown.
    static readonly Dictionary<string,char> pool=new(){[gear]='s',[scoop]='s',["UpThrustButton"]='s',["UpThrustButton_Landing"]='l',["Pause"]='a',[up]='m',[lights]='v',[jump]='f',["SomeFutureThing"]='u',[yaw]='s',[roll]='s',["YawAxis_Landing"]='l',["SteeringAxis"]='v'};
    static bool Turns(string id)=>id.Contains("Axis");

    static string Heard(string a,string b,Dictionary<string,Press> all)
    {
        var (x,y)=(pool[a],pool[b]);if(x>y)(a,b,x,y)=(b,a,y,x);
        if(x=='a')return "yes";if(x=='u'||y=='u')return "maybe";if(x==y)return "yes";
        if((x,y)!=('l','s'))return "no";
        // A is the landing override, b a plain action. B is silent while landing when it has an override of its own.
        var own=b switch{"UpThrustButton"=>"UpThrustButton_Landing",yaw=>"YawAxis_Landing",_=>""};
        return own.Length>0&&all.Keys.Any(k=>k.Split('.')[0]==own)?"no":"yes";
    }
    static string Input(string a,string b)
    {
        var (x,y)=(a.Split('|'),b.Split('|'));static string Axis(string t)=>t.Replace("Pos_","").Replace("Neg_","");
        if(x[0]!=y[0]||x[2]!=y[2]&&!(Axis(x[2])==Axis(y[2])&&(Axis(x[2])==x[2]||Axis(y[2])==y[2])))return "no";
        return x[1]==y[1]?"yes":x[1]==""||y[1]==""?"maybe":"no";
    }
    static string Worst(params string[] all)=>all.Contains("no")?"no":all.Contains("maybe")?"maybe":"yes";
    static string Best(IEnumerable<string> all)=>all.Contains("yes")?"yes":all.Contains("maybe")?"maybe":"no";
    static string Pressed(Press a,Press b)=>a.With.Length!=b.With.Length?"no":Worst([Input(a.Main,b.Main),..a.With.Select(x=>Best(b.With.Select(y=>Input(x,y)))),..b.With.Select(x=>Best(a.With.Select(y=>Input(x,y)))),a.Long==b.Long?"yes":"maybe"]);

    /// <summary>
    /// Every pair of slots that meet, as the finding should say it. Before: the same preset without the draft.
    /// An earlier meeting excuses the one on the same input. One whose input is no longer shared by the two actions excuses the same two slots, which then moved together.
    /// </summary>
    static SortedSet<string> Meets(Dictionary<string,Press> before,Dictionary<string,Press> after)
    {
        static string Id(string slot)=>slot.Split('.')[0];var found=new SortedSet<string>(StringComparer.Ordinal);
        foreach(var (a,x) in after)foreach(var (b,y) in after)
        {
            if(string.CompareOrdinal(a,b)>=0||Id(a)==Id(b))continue;
            var now=Worst(Pressed(x,y),Heard(Id(a),Id(b),after));if(now=="no")continue;
            static string Plain_(Press p)=>p.Main+"["+string.Join(',',p.With.Order(StringComparer.Ordinal))+"]";var (one,two)=(Id(a),Id(b));
            (string A,string B,string Inputs,string How)[] Of(Dictionary<string,Press> all)=>[..from k in all from l in all where Id(k.Key)==one&&Id(l.Key)==two let how=Worst(Pressed(k.Value,l.Value),Heard(one,two,all)) where how!="no" select (k.Key,l.Key,Plain_(k.Value)+Plain_(l.Value),how)];
            var earlier=Of(before);var here=Of(after).Select(k=>k.Inputs).ToHashSet();var mine=earlier.Where(k=>k.Inputs==Plain_(x)+Plain_(y)).ToArray();if(mine.Length==0)mine=[..earlier.Where(k=>!here.Contains(k.Inputs)&&k.A==a&&k.B==b)];
            var old=mine.Any(k=>k.How=="yes"||k.How==now);found.Add($"{a} {b} {now}{(old?" old":"")}{(now=="yes"&&!old?" blocks":"")}");
        }
        return found;
    }
    static SortedSet<string> Told(IEnumerable<Finding> all)=>new(all.Where(x=>x.Kind==FindingKind.Clash).Select(x=>
    {
        var two=new[]{x.One,x.Two!}.Select(y=>y.ActionId+"."+y.Slot).Order(StringComparer.Ordinal).ToArray();
        return $"{two[0]} {two[1]} {(x.Together==Together.Yes?"yes":"maybe")}{(x.Inherited?" old":"")}{(x.Blocks?" blocks":"")}";
    }),StringComparer.Ordinal);

    static Dictionary<string,Press> Plain(ControlMap map)
    {
        static string One(string device,int? index,string key)=>$"{device}|{index}|{key}";var all=new Dictionary<string,Press>();
        foreach(var x in map.Actions)foreach(var (kind,slot) in new[]{("Primary",x.Primary),("Secondary",x.Secondary),("Axis",x.Axis)})if(slot is{Key.Length:>0})all[x.Id+"."+kind]=new(One(slot.Device,slot.DeviceIndex,slot.Key),slot.Modifiers.Select(y=>One(y.Device,y.DeviceIndex,y.Key)).ToArray(),slot.Hold);
        return all;
    }
    static string Text(Dictionary<string,Press> all)=>string.Join('\n',all.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>$"{x.Key} {x.Value.Main} [{string.Join(',',x.Value.With.Order(StringComparer.Ordinal))}] {x.Value.Long}"));

    static void HotasRandom(Action<string,Action> test)=>test("HOTAS: random presets and drafts are judged as the rules say, in any order, and can be taken back whole",()=>
    {
        var seen=new Dictionary<string,int>();void Count(string what)=>seen[what]=seen.GetValueOrDefault(what)+1;
        for(var seed=0;seed<250;seed++)
        {
            var dice=new Random(seed);T Of<T>(params T[] all)=>all[dice.Next(all.Length)];bool Chance(double part)=>dice.NextDouble()<part;
            string Device()=>Of(pro+"|0",pro+"|0",pro+"|",pro+"|1",x56+"|",x56+"|");string Button()=>Device()+"|"+Of("Joy_1","Joy_3","Joy_3","Joy_7","Pos_Joy_XAxis","Neg_Joy_XAxis");string Axis()=>Device()+"|"+Of("Joy_XAxis","Joy_RZAxis");
            static string Written(string input){var x=input.Split('|');return On(x[0],x[2],x[1]==""?null:int.Parse(x[1]));}
            string Xml(string name,string input)=>$"<{name} {Written(input)}>{(name!="Binding"&&Chance(0.25)?$"<Modifier {Written(Of(pro+"|0|Joy_31",pro+"|0|Joy_7",x56+"||Joy_3"))}/>":"")}{(name!="Binding"&&Chance(0.15)?"<Hold Value=\"1\"/>":"")}</{name}>";
            string Side(string name,Func<string> input)=>Chance(0.45)?Slot(name,none):Xml(name,input());
            var map=Map([..pool.Keys.OrderBy(_=>dice.Next()).Select(id=>Turns(id)?$"<{id}>{Side("Binding",Axis)}<Inverted Value=\"1\"/></{id}>":$"<{id}>{Side("Primary",Button)}{Side("Secondary",Button)}</{id}>")]);
            var before=Plain(map);var slots=pool.Keys.SelectMany(id=>Turns(id)?new[]{AxisSlot(id)}:[First(id),Second(id)]).ToArray();
            static InputRef Ref(string input){var x=input.Split('|');return In(x[0],x[2],x[1]==""?null:int.Parse(x[1]));}

            // One choice for each of some slots. Any order gives the same draft, the same preset and the same findings.
            var choices=slots.Where(_=>Chance(0.35)).Select(slot=>(Slot:slot,To:Chance(0.25)?"":slot.Slot==SlotKind.Axis?Axis():Button())).ToArray();
            MapDraft Build(IEnumerable<(SlotId Slot,string To)> order)
            {
                var draft=new MapDraft{Preset="Pilot"};
                foreach(var (slot,to) in order)
                {
                    var edit=to==""?MapEditor.Clear(map,draft,[slot]):MapEditor.Assign(map,draft,Ref(to),slot.ActionId,slot.Slot);
                    True(edit.Problem is EditProblem.None or EditProblem.SameInput or EditProblem.NothingToMove,edit.Problem.ToString());draft=edit.Draft;
                }
                return draft;
            }
            // Giving an action the input it has in its other slot is refused, and that depends on the order.
            choices=[..choices.Where(x=>x.To==""||x.Slot.Slot==SlotKind.Axis||choices.Count(y=>y.Slot.ActionId==x.Slot.ActionId)==1&&!MapEditor.Assign(map,blank,Ref(x.To),x.Slot.ActionId,x.Slot.Slot).Problem.Equals(EditProblem.SameInput))];
            var made=Build(choices);var want=new Dictionary<string,Press>(before);foreach(var (slot,to) in choices)if(to=="")want.Remove(slot.ActionId+"."+slot.Slot);else want[slot.ActionId+"."+slot.Slot]=new(to,[],false);
            Is(Text(Plain(MapEditor.After(map,made))),Text(want),"draft "+seed);var said=MapCheck.Check(map,made,[]);Is(string.Join('\n',Told(said)),string.Join('\n',Meets(before,want)),"findings "+seed);
            for(var i=0;i<3;i++){var other=Build(choices.OrderBy(_=>dice.Next()));Is(other,made,"order "+seed);Is(string.Join('\n',MapCheck.Check(map,other,[]).Select(Say)),string.Join('\n',said.Select(Say)),"order "+seed);}

            // Moves and swaps on top, one after the other.
            var draft=made;
            for(var step=0;step<3;step++)
            {
                var wide=Chance(0.3);var (from,to)=wide?(Axis(),Axis()):(Button(),Button());var swap=Chance(0.5);var now=Plain(MapEditor.After(map,draft));
                // Often from one slot of an action to what its other slot has.
                if(!wide&&Chance(0.4)&&pool.Keys.Where(x=>now.ContainsKey(x+".Primary")&&now.ContainsKey(x+".Secondary")).OrderBy(_=>dice.Next()).FirstOrDefault() is {} full){from=now[full+".Primary"].Main;to=now[full+".Secondary"].Main;}
                bool Is_(string key,string input){var (x,y)=(key.Split('|'),input.Split('|'));return x[0]==y[0]&&x[1]==y[1]&&(x[2]==y[2]||wide&&x[2][4..]==y[2]);}
                string Put(string key)=>Is_(key,from)?New(key,to):swap&&Is_(key,to)?New(key,from):key;string New(string key,string input){var x=input.Split('|');return $"{x[0]}|{x[1]}|{(wide&&key.Split('|')[2] is var old&&old[..4] is "Pos_" or "Neg_"?key.Split('|')[2][..4]:"")}{x[2]}";}
                var edit=MapEditor.Move(map,draft,Ref(from),Ref(to),null,swap);
                var used=now.Values.Any(x=>x.With.Append(x.Main).Any(y=>Is_(y,from)));
                if(from==to){Is(edit.Problem,EditProblem.SameInput);continue;}if(!used){Is(edit.Problem,EditProblem.NothingToMove);continue;}
                var next=now.ToDictionary(x=>x.Key,x=>x.Value with{Main=Put(x.Value.Main),With=x.Value.With.Select(Put).ToArray()});
                // An action never comes closer to one press twice: to what could be one, or from that to what is one. Its slots stay as they were. A name without a number can be the one with a number.
                static bool May(string a,string b){var (x,y)=(a.Split('|'),b.Split('|'));return x[0]==y[0]&&x[2]==y[2]&&(x[1]==y[1]||x[1]==""||y[1]=="");}static bool Both(Press a,Press b)=>May(a.Main,b.Main)&&a.With.All(x=>b.With.Any(y=>May(x,y)))&&b.With.All(x=>a.With.Any(y=>May(x,y)));
                foreach(var id in pool.Keys)if(next.TryGetValue(id+".Primary",out var p)&&next.TryGetValue(id+".Secondary",out var q)&&now[id+".Primary"] is var was&&now[id+".Secondary"] is var had&&(Both(p,q)&&!Both(was,had)||(p with{Long=q.Long}).Equals(q)&&!(was with{Long=had.Long}).Equals(had))){next[id+".Primary"]=now[id+".Primary"];next[id+".Secondary"]=now[id+".Secondary"];Count("twice");}
                if(!now.Any(x=>x.Value.With.Append(x.Value.Main).Any(y=>Is_(y,from))&&!next[x.Key].Equals(x.Value))){Is(edit.Problem,EditProblem.NothingToMove);continue;}
                // A press never holds what could be its own input. Then nothing moves at all.
                if(next.Any(x=>!x.Value.Equals(now[x.Key])&&x.Value.With.Any(y=>May(y,x.Value.Main)))){Is(edit.Problem,EditProblem.SameInput,"own modifier "+seed);Is(edit.Draft,draft);Count("own modifier");continue;}
                Is(edit.Problem,EditProblem.None);Is(Text(Plain(MapEditor.After(map,edit.Draft))),Text(next),$"move {seed} {from} {to}");Is(string.Join(' ',edit.Steps.Select(x=>x.Id.ActionId+"."+x.Id.Slot)),string.Join(' ',now.Where(x=>!next[x.Key].Equals(x.Value)).Select(x=>x.Key).OrderBy(x=>x.Split('.')[0],StringComparer.Ordinal).ThenBy(x=>x.EndsWith("Secondary"))),"steps");
                draft=edit.Draft;Count(swap?"swap":"move");
            }

            var end=MapCheck.Check(map,draft,[]);var left=Plain(MapEditor.After(map,draft));var truth=Meets(before,left);Is(string.Join('\n',Told(end)),string.Join('\n',truth),"after moves "+seed);
            // Each fix settles its clash and brings no new one. It touches one slot, or none of them was offered.
            foreach(var clash in end.Where(x=>x is{Kind:FindingKind.Clash,Blocks:true}))foreach(var fix in clash.Fixes)
            {
                var edit=MapCheck.Apply(map,draft,clash,fix);Is(edit.Problem,EditProblem.None);var fixedUp=Meets(before,Plain(MapEditor.After(map,edit.Draft))).Where(x=>x.EndsWith("blocks")).ToHashSet();var blocked=truth.Where(x=>x.EndsWith("blocks")).ToHashSet();
                True(fixedUp.IsProperSubsetOf(blocked),"fix "+seed);True(!fixedUp.Contains(Told([clash]).Single()));Is(edit.Steps.Single().Id,fix.Slot);Count(fix.Kind.ToString());
            }
            Count(end.Any(x=>x.Blocks)?"blocked":"clear");if(truth.Any(x=>x.Contains(" old")))Count("inherited");if(truth.Any(x=>x.Contains("maybe")))Count("unsure");

            // Taken back one by one, in any order, nothing is left. No slot outside the draft ever differs from the preset.
            var touched=draft.Changes.Select(x=>x.Id.ActionId+"."+x.Id.Slot).ToHashSet();foreach(var key in before.Keys.Concat(left.Keys).Where(x=>!touched.Contains(x)))True(before.TryGetValue(key,out var a)&&left.TryGetValue(key,out var b)&&a.Equals(b),"outside the draft "+key);
            foreach(var change in draft.Changes.OrderBy(_=>dice.Next()))draft=Done(MapEditor.Revert(map,draft,[change.Id]));Is(draft,new MapDraft{Preset="Pilot"});Is(MapEditor.After(map,draft),map);
        }
        foreach(var what in "blocked clear inherited unsure move swap LeaveOut ClearOther Swap".Split(' '))True(seen.GetValueOrDefault(what)>=20,what+" "+seen.GetValueOrDefault(what));True(seen.GetValueOrDefault("own modifier")>0&&seen.GetValueOrDefault("twice")>0,"own modifier, twice");
    });
}
