namespace EliteGraphics.Core.Cockpit;

/// <summary>
/// Clash: one input, two actions, both heard. OtherPreset: the same, and Elite takes the other action from another preset, which no fix touches.
/// Chord: an input is also part of another action's chord. How Elite settles that is not proven, so it informs.
/// PanelLoses and PanelClash: a route of the switch panel worked, and would be gone or would also fire something else. LastWay: an action that had an input would have none.
/// Stale: the preset changed under the draft. DeviceUnclear: two names or numbers in the result can be one controller, or a press or an action could have one input twice that way. DeviceNotListed: Elite's device list does not have the name, and Elite would drop the whole preset.
/// DevicePlanned: nothing names this controller yet. This one and DeviceNotListed do not block, because the change can be kept. They only keep it out of a copy.
/// DeviceElsewhere: the draft is for one controller, and the preset names another one of that model. Nobody knows whether it is the same one under another number, so this does not block either and keeps it out of a copy.
/// SignalUnknown: the controller is there, and nobody knows which signal this one control of it sends, because its number was found on another control. The same again: kept, and out of a copy.
/// </summary>
public enum FindingKind { Clash, Chord, PanelLoses, PanelClash, LastWay, OtherPreset, Stale, DeviceUnclear, DeviceNotListed, DevicePlanned, DeviceElsewhere, SignalUnknown }
/// <summary>PanelControl: the switch whose route this is. Changed: the draft sets this slot.</summary>
public sealed record FindingSide(string ActionId,GameMode Mode,SlotKind? Slot,BindingSlot? Binding,string? PanelControl,bool Changed);
/// <summary>ClearOther empties the other action's slot. UseOtherSlot puts the new input into the named free slot of the same action. Swap gives the other action's slot what the changed one had. LeaveOut takes the change back. UseNamed gives every change of one controller to the one the preset names.</summary>
public enum FixKind { ClearOther, UseOtherSlot, Swap, LeaveOut, UseNamed }
/// <summary>With UseNamed. Device: the controller whose changes move, and no other one's. Goal: the one that gets them.</summary>
public sealed record Fix(FixKind Kind,SlotId Slot){public DeviceKey? Device{get;init;}public DeviceKey? Goal{get;init;}}
/// <summary>Inherited: the preset has this very one already: the same two actions on the same input, or the same two slots after both moved together. Any further input that does both is new. Together: whether both would act at one moment. Fixes are only for what blocks and for DeviceElsewhere. Each one ends its finding and leaves nothing else blocked that was not before.</summary>
public sealed record Finding(FindingKind Kind,bool Blocks,bool Inherited,Together Together,FindingSide One,FindingSide? Two,IReadOnlyList<Fix> Fixes)
{
    public IReadOnlyList<Fix> Fixes{get;init=>field=ValueList<Fix>.Of(value);}=ValueList<Fix>.Of(Fixes);
    /// <summary>The controller a finding of the Device and Signal kinds is about. One is a slot that has it, and that slot can have others.</summary>
    public DeviceKey? Device{get;init;}
    /// <summary>In that slot it is only held for the input.</summary>
    public bool IsModifier{get;init;}
    /// <summary>With SignalUnknown: what InputDevices.Meant takes to name the control.</summary>
    public string Token{get;init;}="";
    /// <summary>With this no copy is written.</summary>
    internal bool StopsCopy=>Blocks||Kind is FindingKind.DeviceNotListed or FindingKind.DevicePlanned or FindingKind.DeviceElsewhere or FindingKind.SignalUnknown;
}
/// <summary>A panel profile with its joystick buttons. Applied: the one the switches use.</summary>
public sealed record PanelUse(CockpitProfile Profile,bool Applied,IReadOnlyDictionary<string,JoystickButton> Buttons)
{
    public IReadOnlyDictionary<string,JoystickButton> Buttons{get;init=>field=ValueMap<JoystickButton>.Of(value);}=ValueMap<JoystickButton>.Of(Buttons);
}

/// <summary>Judges the whole preset as it would be after the draft, never one step.</summary>
public static class MapCheck
{
    /// <summary>In a fixed order that does not depend on how the draft was made. Two untouched keyboard or mouse bindings are the pilot's own affair and are not listed, nor are untouched chords.</summary>
    public static IReadOnlyList<Finding> Check(ControlMap map,MapDraft draft,IReadOnlyList<PanelUse> panel)
    {
        if(map.State!=ReadState.Ready)return [];
        var all=Find(map,draft,panel);var blocked=Blocked(all);
        bool Holds(Finding finding,Fix fix)
        {
            var edit=Apply(map,draft,finding,fix);if(edit.Problem!=EditProblem.None)return false;
            var after=Blocked(Find(map,edit.Draft,panel));return !after.Contains(Name(finding))&&after.IsSubsetOf(blocked);
        }
        return ValueList<Finding>.Of(all.Select(x=>x.Blocks||x.Kind==FindingKind.DeviceElsewhere?x with{Fixes=Offered(map,draft,x).Where(y=>Holds(x,y)).ToArray()}:x));
    }
    static (FindingKind,string,SlotKind?,string?,string?,SlotKind?,DeviceKey?) Name(Finding x)=>(x.Kind,x.One.ActionId,x.One.Slot,x.One.PanelControl,x.Two?.ActionId,x.Two?.Slot,x.Device);
    static HashSet<(FindingKind,string,SlotKind?,string?,string?,SlotKind?,DeviceKey?)> Blocked(IEnumerable<Finding> all)=>[..all.Where(x=>x.Blocks).Select(Name)];

    internal static List<Finding> Find(ControlMap map,MapDraft draft,IReadOnlyList<PanelUse> panel)
    {
        var look=MapEditor.At(map,draft);var changed=look.Live.Select(x=>x.Id).ToHashSet();
        var found=look.Stale.Select(x=>new Finding(FindingKind.Stale,true,false,Together.No,Now(map,x.Id),null,[])).ToList();
        found.AddRange(Devices(map,look));found.AddRange(Meetings(map,look.After,changed));found.AddRange(Panel(map,look,panel));
        found.AddRange(look.Live.Select(x=>x.Id.ActionId).Distinct().Where(x=>map.Action(x)!.Bound.Any()&&!look.After.Action(x)!.Bound.Any()).Select(x=>new Finding(FindingKind.LastWay,false,false,Together.No,new(x,map.Action(x)!.Mode,null,null,null,true),null,[])));
        return [..found.Distinct().OrderBy(x=>!x.Blocks).ThenBy(x=>x.Kind).ThenBy(x=>x.One.ActionId,StringComparer.Ordinal).ThenBy(x=>x.One.Slot).ThenBy(x=>x.Two?.ActionId,StringComparer.Ordinal).ThenBy(x=>x.Two?.Slot).ThenBy(x=>x.One.PanelControl,StringComparer.Ordinal).ThenBy(x=>x.Device?.Device,StringComparer.Ordinal).ThenBy(x=>x.Device?.Index).ThenBy(x=>x.Token,StringComparer.Ordinal)];
    }
    static FindingSide Now(ControlMap map,SlotId id){var action=map.Action(id.ActionId);return new(id.ActionId,action?.Mode??GameMode.Unknown,id.Slot,action?.Slot(id.Slot),null,true);}

    /// <summary>The controllers of this model that the preset names.</summary>
    static DeviceKey[] NamedLike(ControlMap map,DeviceKey key)=>InputDevices.Named(key.Device) is {} model?[..map.Devices.Where(x=>x.InputDeviceId==model.Id).Select(x=>x.Key)]:[];
    /// <summary>It is not one the preset names, and the preset names another one of the model. Without a number it can be any of its name, and says too little for that.</summary>
    static bool IsElsewhere(ControlMap map,DeviceKey key)=>!key.IsPlanned&&NamedLike(map,key) is{Length:>0} there&&there.All(x=>!BindingsReader.Same(x.Device,key.Device)||key.Index!=null&&x.Index!=key.Index);
    /// <summary>Everything else about this planned input is settled: the preset, Elite's list or another change names its controller.</summary>
    internal static bool OnlySignal(ControlMap map,IEnumerable<BindingKey> all,BindingKey key)=>Tokens.Lost(key.Key)!=null&&InputDevices.Named(key.Device) is {} model&&
        (NamedLike(map,new(key.Device,null)).Length>0||InputDevices.NameIn(map.Listed,model.Id)!=null||all.Any(x=>!x.IsPlanned&&InputDevices.Named(x.Device)?.Id==model.Id));
    /// <summary>One finding for each controller the draft brings in, and one for each control without a signal. The slot is the first that has it.</summary>
    static IEnumerable<Finding> Devices(ControlMap map,MapEditor.Look look)
    {
        var all=look.After.Actions.SelectMany(x=>x.Bound).SelectMany(x=>Keys(x.Slot)).Distinct().ToArray();string Lost(BindingKey x)=>OnlySignal(map,all,x)?Tokens.Base(x.Key):"";
        ILookup<(DeviceKey Key,string Lost),SlotId> Named(ControlMap from)=>from.Actions.Where(x=>BindingsReader.Same(x.Preset,map.PresetName)).SelectMany(x=>x.Bound.SelectMany(y=>Keys(y.Slot).Select(key=>(Key:(new DeviceKey(key.Device,key.DeviceIndex),Lost(key)),Id:new SlotId(x.Id,y.Kind)))).Distinct()).ToLookup(x=>x.Key,x=>x.Id);
        var (before,after)=(Named(map),Named(look.After));
        // The file can also name a device in a part that Elite takes from another preset. That part stays as it is.
        var left=after.Select(x=>x.Key.Key).Where(x=>!x.IsPlanned).Concat(map.Devices.Where(x=>x.Slots>before[(x.Key,"")].Count()).Select(x=>x.Key)).ToArray();
        foreach(var use in after.Where(x=>x.Key.Key.Device is not("Keyboard" or "Mouse")&&map.Devices.All(y=>y.Key!=x.Key.Key)))
        {
            var (key,lost)=use.Key;var side=Now(look.After,use.First());var main=side.Binding!.Main;
            Finding Of(FindingKind kind,bool blocks=false)=>new(kind,blocks,false,Together.No,side,null,[]){Device=key,IsModifier=new DeviceKey(main.Device,main.DeviceIndex)!=key||Lost(main)!=lost,Token=lost};
            if(key.IsPlanned){yield return Of(lost==""?FindingKind.DevicePlanned:FindingKind.SignalUnknown);continue;}
            if(IsElsewhere(map,key)){yield return Of(FindingKind.DeviceElsewhere);continue;}
            if(!map.Devices.Any(x=>x.Key.Device==key.Device)&&map.Listed?.Values.Any(x=>BindingsReader.Same(x,key.Device))!=true)yield return Of(FindingKind.DeviceNotListed);
            if(left.Any(x=>x!=key&&InputDevices.SameController(x with{Index=null},key with{Index=null})!=Together.No))yield return Of(FindingKind.DeviceUnclear,true);
        }
        // A draft can come to what no edit would do, such as when a plan gets its name. Then the pilot has to say which controller is meant.
        foreach(var x in look.Live)if(HoldsItself(x.After)||Repeats(map.Action(x.Id.ActionId)!,look.After.Action(x.Id.ActionId)!))
            yield return new(FindingKind.DeviceUnclear,true,false,Together.No,Now(look.After,x.Id),null,[]){Device=new(x.After.Device,x.After.DeviceIndex)};
    }
    static IEnumerable<BindingKey> Keys(BindingSlot slot)=>slot.IsEmpty?[]:slot.Modifiers.Append(slot.Main);

    sealed record Side(MapAction Action,SlotKind Kind,BindingSlot Slot);
    static Together Least(Together a,Together b)=>a==Together.No||b==Together.No?Together.No:a==Together.Unsure||b==Together.Unsure?Together.Unsure:Together.Yes;

    internal static Together Most(Together a,Together b)=>a==Together.Yes||b==Together.Yes?Together.Yes:a==Together.Unsure||b==Together.Unsure?Together.Unsure:Together.No;

    static Together Same(BindingKey a,BindingKey b)=>InputDevices.SameController(new(a.Device,a.DeviceIndex),new(b.Device,b.DeviceIndex));
    static bool Same(BindingKey a,BindingKey b,bool maybe)=>a.Key==b.Key&&(Same(a,b) is var one&&one==Together.Yes||maybe&&one==Together.Unsure);
    /// <summary>The same input with the same ones held, for however long. Only without a maybe does it let anything act. With one it is enough to refuse.</summary>
    internal static bool SameInputs(BindingSlot? a,BindingSlot? b,bool maybe=false)=>a is{IsEmpty:false}&&b is{IsEmpty:false}&&Same(a.Main,b.Main,maybe)&&a.Modifiers.All(x=>b.Modifiers.Any(y=>Same(x,y,maybe)))&&b.Modifiers.All(x=>a.Modifiers.Any(y=>Same(x,y,maybe)));
    /// <summary>The whole press. Only this lets a change empty, replace or leave out something.</summary>
    internal static bool SamePress(BindingSlot? a,BindingSlot? b)=>SameInputs(a,b)&&a!.Hold==b!.Hold;
    /// <summary>Two inputs of one press could be the same one.</summary>
    internal static bool HoldsItself(BindingSlot slot){var all=Keys(slot).ToArray();return all.Where((x,i)=>all.Skip(i+1).Any(y=>Same(x,y,true))).Any();}
    /// <summary>The two slots of an action come closer to having the same: what could not be the same could be now, or what only could be is now.</summary>
    internal static bool Repeats(MapAction before,MapAction after)=>new[]{false,true}.Any(maybe=>SameInputs(after.Primary,after.Secondary,maybe)&&!SameInputs(before.Primary,before.Secondary,maybe));

    /// <summary>One movement can give both, on what may be one controller. Good for a warning, and no proof.</summary>
    static Together Meet(BindingKey a,BindingKey b)=>Tokens.Meet(a.Key,b.Key)?Same(a,b):Together.No;
    /// <summary>The best partner of every modifier. All must have one.</summary>
    static Together Within(IReadOnlyList<BindingKey> some,IReadOnlyList<BindingKey> all)=>some.Aggregate(Together.Yes,(sum,x)=>Least(sum,all.Select(y=>Meet(x,y)).Aggregate(Together.No,Most)));
    /// <summary>Whether two presses can meet: the clash. An axis meets its directions here, so its Yes is no proof either.</summary>
    internal static Together Meet(BindingSlot a,BindingSlot b)
    {
        if(a.IsEmpty||b.IsEmpty)return Together.No;var all=Least(Meet(a.Main,b.Main),Least(Within(a.Modifiers,b.Modifiers),Within(b.Modifiers,a.Modifiers)));
        // Stock presets put a short and a long press on one input. Whether the long one also counts as short is not known.
        return a.Hold==b.Hold?all:Least(all,Together.Unsure);
    }
    static Together PartOf(BindingSlot a,BindingSlot b)
    {
        var held=Within([a.Main],b.Modifiers);
        return held!=Together.No||a.Modifiers.Count>=b.Modifiers.Count?held:Least(Meet(a.Main,b.Main),Within(a.Modifiers,b.Modifiers));
    }

    static Func<MapAction,MapAction,Together> Live(ControlMap map){var bound=map.Actions.Where(x=>x.Bound.Any()).Select(x=>x.Id).ToHashSet();return (a,b)=>GameModes.Live(a,b,bound.Contains);}

    static IEnumerable<Finding> Meetings(ControlMap before,ControlMap after,HashSet<SlotId> changed)
    {
        bool Changed(Side x)=>changed.Contains(new(x.Action.Id,x.Kind));
        var live=Live(after);var was=Live(before);
        var rank=before.Actions.Select(x=>x.Id).Order(StringComparer.Ordinal).Select((id,i)=>(id,i)).ToDictionary(x=>x.id,x=>x.i);
        static Side[] Sides(ControlMap map)=>[..map.Actions.SelectMany(x=>x.Bound.Select(y=>new Side(x,y.Kind,y.Slot)))];
        // Every pair of slots that one press works, the actions of a pair always in the same order.
        ILookup<(string,string),(Side A,Side B,Together Together)> Pairs(Side[] sides,Func<MapAction,MapAction,Together> heard)
        {
            var all=new List<(Side A,Side B,Together Together)>();
            foreach(var group in sides.GroupBy(x=>Tokens.Base(x.Slot.Key)))foreach(var a in group)foreach(var b in group)if(rank[a.Action.Id]<rank[b.Action.Id])
            {
                var together=Meet(a.Slot,b.Slot);if(together!=Together.No)together=Least(together,heard(a.Action,b.Action));if(together!=Together.No)all.Add((a,b,together));
            }
            return all.ToLookup(x=>(x.A.Action.Id,x.B.Action.Id));
        }
        static bool SameInput(Side a,Side b)=>a.Slot.Main==b.Slot.Main&&a.Slot.Modifiers.Equals(b.Slot.Modifiers);
        var sides=Sides(after);var main=sides.ToLookup(x=>Tokens.Base(x.Slot.Key));var had=Pairs(Sides(before),was);
        foreach(var pair in Pairs(sides,live))
        {
            var earlier=had[pair.Key].ToArray();
            // What stands on the input it stood on first. Only an earlier meeting that is not accounted for so can have moved.
            var stayed=pair.Select(x=>earlier.Where(y=>SameInput(x.A,y.A)&&SameInput(x.B,y.B)).ToArray()).ToArray();var left=earlier.Except(stayed.SelectMany(x=>x)).ToArray();
            foreach(var (meeting,at) in pair.Select((x,i)=>(x,i)))
            {
                var (a,b,together)=meeting;if(!Changed(a)&&!Changed(b)&&a.Slot.Device is "Keyboard" or "Mouse")continue;
                var same=stayed[at].Length>0?stayed[at]:left.Where(x=>x.A.Kind==a.Kind&&x.B.Kind==b.Kind).ToArray();var inherited=same.Any(x=>x.Together==Together.Yes||x.Together==together);
                if(Order(b).CompareTo(Order(a))<0)(a,b)=(b,a);
                yield return new(BindingsReader.Same(a.Action.Preset,b.Action.Preset)?FindingKind.Clash:FindingKind.OtherPreset,together==Together.Yes&&!inherited,inherited,together,As(a),As(b),[]);
            }
        }
        foreach(var b in sides.Where(x=>x.Slot.Modifiers.Count>0))foreach(var a in Keys(b.Slot).Select(x=>Tokens.Base(x.Key)).Distinct().SelectMany(x=>main[x]))
        {
            if(a.Action.Id==b.Action.Id||!Changed(a)&&!Changed(b)||Meet(a.Slot,b.Slot)!=Together.No)continue;
            var together=PartOf(a.Slot,b.Slot);if(together!=Together.No)together=Least(together,live(a.Action,b.Action));if(together!=Together.No)yield return new(FindingKind.Chord,false,false,together,As(a),As(b),[]);
        }
        FindingSide As(Side x)=>new(x.Action.Id,x.Action.Mode,x.Kind,x.Slot,null,Changed(x));
        // What the draft changes comes first, then what can be edited, then by name.
        (bool,bool,int) Order(Side x)=>(!Changed(x),!x.Action.Editable,rank[x.Action.Id]);
    }

    /// <summary>Asks for every route of the panel what a flight asks, before and after.</summary>
    static IEnumerable<Finding> Panel(ControlMap map,MapEditor.Look look,IReadOnlyList<PanelUse> panel)
    {
        if(look.Live.Count==0||map.Flight.State!=ReadState.Ready)yield break;
        var after=map.FlightWith(look.Live);
        foreach(var use in panel)foreach(var (control,route) in use.Profile.Assignments)
        {
            var button=route.Route==RouteKind.Joystick?use.Buttons.GetValueOrDefault(route.ActionId):null;
            if(!Advisor.Ask(route,button,map.Flight).Works||map.Action(route.ActionId) is not {} action)continue;
            var now=Advisor.Ask(route,button,after);if(now.Works)continue;
            FindingSide Route(ControlMap from,bool changed)=>from.Action(route.ActionId)!.Bound.Where(x=>Advisor.Fits(x.Slot,route,button)).Select(x=>new FindingSide(route.ActionId,action.Mode,x.Kind,x.Slot,control,changed)).FirstOrDefault()??new(route.ActionId,action.Mode,null,null,control,changed);
            if(!now.There){yield return new(FindingKind.PanelLoses,use.Applied,false,Together.Yes,Route(map,true),null,[]);continue;}
            foreach(var change in look.Live.Where(x=>now.Others.Contains(x.Id.ActionId)&&Keys(x.After).Any(y=>y.IsKeyboard||y.IsVJoy)))yield return new(FindingKind.PanelClash,use.Applied,false,Together.Yes,Route(look.After,false),Now(look.After,change.Id),[]);
        }
    }

    static IEnumerable<Fix> Offered(ControlMap map,MapDraft draft,Finding x)
    {
        static SlotId Id(FindingSide side)=>new(side.ActionId,side.Slot!.Value);
        if(x.Kind is FindingKind.DeviceUnclear or FindingKind.DeviceNotListed)yield break;
        if(x.Kind==FindingKind.DeviceElsewhere){if(NamedLike(map,x.Device!) is [var only])yield return new(FixKind.UseNamed,Id(x.One)){Device=x.Device,Goal=only};yield break;}
        var after=MapEditor.After(map,draft);
        foreach(var side in new[]{x.One,x.Two}.OfType<FindingSide>().Where(y=>y is{Changed:true,Slot:not null}))yield return new(FixKind.LeaveOut,Id(side));
        if(x.Kind==FindingKind.PanelLoses&&x.One.Slot is SlotKind.Primary or SlotKind.Secondary&&after.Action(x.One.ActionId)?.Slot(Other(x.One.Slot.Value)) is{IsEmpty:true})yield return new(FixKind.UseOtherSlot,new(x.One.ActionId,Other(x.One.Slot.Value)));
        if(x.Kind is FindingKind.Clash or FindingKind.PanelClash&&x.Two?.Slot!=null&&after.Action(x.Two.ActionId)?.Editable==true)
        {
            yield return new(FixKind.ClearOther,Id(x.Two));
            if(x.Kind==FindingKind.Clash&&x.One.Changed&&!x.Two.Changed)yield return new(FixKind.Swap,Id(x.Two));
        }
    }
    static SlotKind Other(SlotKind slot)=>slot==SlotKind.Primary?SlotKind.Secondary:SlotKind.Primary;

    /// <summary>Carries out one offered fix. NothingToMove when the draft or the preset is no longer what the finding was about.</summary>
    public static Edit Apply(ControlMap map,MapDraft draft,Finding finding,Fix fix)
    {
        var after=MapEditor.After(map,draft);var none=new Edit{Problem=EditProblem.NothingToMove,Draft=draft};
        bool Stands(FindingSide? side)=>side?.Slot is not {} slot||finding.Kind is FindingKind.PanelLoses or FindingKind.Stale||Equals(after.Action(side.ActionId)?.Slot(slot),side.Binding);
        if(!Stands(finding.One)||!Stands(finding.Two))return none;
        if(fix.Kind==FixKind.UseNamed)
        {
            if(fix.Device is not {} old||old!=finding.Device||!IsElsewhere(map,old)||NamedLike(map,old) is not [var only]||only!=fix.Goal||MapEditor.Contested(draft,only))return none;
            var edit=MapEditor.Rename(map,draft,old,only);return edit.Draft.Changes.SelectMany(MapEditor.Keys).Any(x=>BindingsReader.Same(x.Device,old.Device)&&x.DeviceIndex==old.Index)?none:edit;
        }
        // Room for the first action, when it was the preset's own binding that stood in the way.
        Edit Room(Edit edit)=>draft.Changes.FirstOrDefault(x=>finding.One.Changed&&x.Id.ActionId==finding.One.ActionId&&x.Id.Slot==finding.One.Slot) is {} wish&&edit.Draft.Changes.FirstOrDefault(x=>x.Id==fix.Slot) is {} gives&&SamePress(gives.Before,wish.After)
            ?edit with{Draft=edit.Draft with{Changes=[..edit.Draft.Changes.Where(x=>x!=gives),gives.Room(wish.Id)]}}:edit;
        if(fix.Kind==FixKind.LeaveOut)return MapEditor.Revert(map,draft,[fix.Slot]);
        if(fix.Kind==FixKind.ClearOther)return Room(MapEditor.Clear(map,draft,[fix.Slot]));
        var changed=new SlotId(finding.One.ActionId,finding.One.Slot??SlotKind.Primary);
        if(draft.Changes.FirstOrDefault(x=>x.Id==changed) is not {} change||after.Action(fix.Slot.ActionId) is not{Editable:true} action||action.Slot(fix.Slot.Slot)==null)return none;
        if(fix.Kind==FixKind.Swap)return change.Before.IsEmpty||Tokens.IsAxis(change.Before.Key)!=action.IsAxis?none:Room(MapEditor.Put(map,draft,new Dictionary<SlotId,BindingSlot>{[fix.Slot]=change.Before with{Hold=action.Slot(fix.Slot.Slot)!.Hold}}));
        return change.After.IsEmpty||fix.Slot!=new SlotId(changed.ActionId,Other(changed.Slot))||!action.Slot(fix.Slot.Slot)!.IsEmpty?none:MapEditor.Put(map,draft,new Dictionary<SlotId,BindingSlot>{[fix.Slot]=change.After,[changed]=change.Before});
    }
}
