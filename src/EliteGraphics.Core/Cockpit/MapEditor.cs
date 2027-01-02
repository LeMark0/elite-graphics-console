using System.Text.Json.Serialization;

namespace EliteGraphics.Core.Cockpit;

/// <summary>A modifier that another input took over, in one slot.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ModifierMove(BindingKey From,BindingKey To);
/// <summary>
/// Before is what the pilot saw. Once the preset has something else there, the change is stale and waits until the pilot looks again.
/// Moved says which modifier of Before became which one of After, so what the file keeps with one goes along. Null when none moved. One that is not named here stays if After has it, and is gone if not.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SlotChange(SlotId Id,BindingSlot Before,BindingSlot After,IReadOnlyList<ModifierMove>? Moved=null)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<ModifierMove>? Moved{get;init=>field=Ordered(value);}=Ordered(Moved);
    static ValueList<ModifierMove>? Ordered(IReadOnlyList<ModifierMove>? moves)
    {
        var all=(moves??[]).Select(x=>x is{From:not null,To:not null}?x:throw new ArgumentException("A moved modifier is incomplete.")).Where(x=>x.From!=x.To).Distinct().OrderBy(x=>x.From.Device,StringComparer.Ordinal).ThenBy(x=>x.From.Key,StringComparer.Ordinal).ThenBy(x=>x.From.DeviceIndex).ToArray();
        return all.Length==0?null:all.DistinctBy(x=>x.From).Count()<all.Length||all.DistinctBy(x=>x.To).Count()<all.Length?throw new ArgumentException("A modifier moves twice."):ValueList<ModifierMove>.Of(all);
    }
    /// <summary>The action that needed what this slot had. The change counts only while that wish takes this very input for certain: the very token on the same controller, with the same number and the same ones held, as long or as short a press.</summary>
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? For{get;init;}
    /// <summary>The slot of that wish. Null in a draft from before this was kept: either one.</summary>
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SlotKind? ForSlot{get;init;}
    internal SlotChange Room(SlotId wish)=>this with{For=wish.ActionId,ForSlot=wish.Slot};
    /// <summary>The same change as a preset shows it.</summary>
    internal SlotChange Plain=>this with{Moved=null,For=null,ForSlot=null};
}

/// <summary>A set of changes to one preset: one for each slot, in no order, and none that changes nothing.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MapDraft
{
    public string Preset{get;init;}="";
    public IReadOnlyList<SlotChange> Changes{get;init=>field=Ordered(value);}=ValueList<SlotChange>.Of([]);
    static ValueList<SlotChange> Ordered(IEnumerable<SlotChange>? changes)
    {
        var all=(changes??[]).Select(x=>x is{Id.ActionId:not null,Before:not null,After:not null}?x:throw new ArgumentException("A change is incomplete.")).ToArray();
        if(all.Select(x=>x.Id).Distinct().Count()<all.Length)throw new ArgumentException("A slot changes twice.");
        return ValueList<SlotChange>.Of(all.Where(x=>!x.Before.Equals(x.After)).OrderBy(x=>x.Id.ActionId,StringComparer.Ordinal).ThenBy(x=>x.Id.Slot));
    }
}

/// <summary>One input of one device. Pos_ and Neg_ name one direction of an axis. The axis itself stands for the axis and both directions.</summary>
public sealed record InputRef(DeviceKey Device,string Token);
/// <summary>AsModifier: the input is held for this action, and another one gives it.</summary>
public sealed record MappedUse(SlotId Id,GameMode Mode,BindingSlot Binding,bool AsModifier,bool Changed,bool Editable);
/// <summary>The control with the same role on another device, and the slots that would move.</summary>
public sealed record MoveOffer(string FromInput,string ToInput,InputRef From,InputRef To,IReadOnlyList<SlotId> Slots)
{
    public IReadOnlyList<SlotId> Slots{get;init=>field=ValueList<SlotId>.Of(value);}=ValueList<SlotId>.Of(Slots);
}

/// <summary>NoAction: this preset does not have the slot, or it cannot be edited. Taken: it holds something else than when the pilot changed it, so the pilot decides again. Together: it made room for a change that stays behind. OtherController: it made room for a change that comes along, and here that is for another controller, or for one that is not settled yet, or it is a longer or shorter press, or an axis beside one of its directions.</summary>
public enum CarryLeft { NoAction, Taken, Together, OtherController }
/// <summary>NeedsSlot: nothing is free, and Choices are the slots that could be replaced. WrongKind: an axis for a button action, or the other way round. SameInput: the action has it already, or could have it under another name, or an input could become its own modifier. NothingToMove: nothing uses the input, or only actions that have the other one already.</summary>
public enum EditProblem { None, NotEditable, NeedsSlot, WrongKind, SameInput, NothingToMove }
/// <summary>Draft is the new draft, or the old one when there is a problem. Steps is what this edit alone changed.</summary>
public sealed record Edit
{
    public EditProblem Problem{get;init;}
    public MapDraft Draft{get;init;}=new();
    public IReadOnlyList<SlotChange> Steps{get;init=>field=ValueList<SlotChange>.Of(value);}=ValueList<SlotChange>.Of([]);
    public IReadOnlyList<SlotKind> Choices{get;init=>field=ValueList<SlotKind>.Of(value);}=ValueList<SlotKind>.Of([]);
}

/// <summary>Edits a draft of one preset. Nothing here judges a result: MapCheck does, on all of it. No edit touches a slot it does not name in Steps. A draft of another preset is a caller's mistake and throws.</summary>
public static class MapEditor
{
    /// <summary>The draft against the preset as it is now. What the preset has already is in neither list, and neither is room that nobody needs.</summary>
    internal sealed record Look(ControlMap After,IReadOnlyList<SlotChange> Live,IReadOnlyList<SlotChange> Stale);
    internal static Look At(ControlMap map,MapDraft draft)
    {
        if(draft.Changes.Count>0&&!BindingsReader.Same(draft.Preset,map.PresetName))throw new ArgumentException("This draft belongs to another preset.");
        var live=new List<SlotChange>();var stale=new List<SlotChange>();var actions=map.Actions.ToDictionary(x=>x.Id);
        foreach(var change in draft.Changes.Where(x=>Taken(map,draft,x)==Together.Yes))
        {
            var action=actions.GetValueOrDefault(change.Id.ActionId);var now=action?.Slot(change.Id.Slot);
            if(change.After.Equals(now))continue;
            if(action is{Editable:true}&&change.Before.Equals(now)){live.Add(change);actions[action.Id]=action.Put(change.Id.Slot,change.After);}else stale.Add(change);
        }
        return new(live.Count==0?map:map with{Actions=map.Actions.Select(x=>actions[x.Id]).ToArray()},live,stale);
    }
    /// <summary>The wishes that room was made for. Without the one it names, whatever the action wishes.</summary>
    static SlotChange[] Wishes(IEnumerable<SlotChange> all,SlotChange room)
    {
        var mine=all.Where(x=>x.Id.ActionId==room.For).ToArray();return room.ForSlot!=null&&mine.FirstOrDefault(x=>x.Id.Slot==room.ForSlot) is {} wish?[wish]:mine;
    }
    /// <summary>The same room after an edit, also when its wish went to the other slot of its action. Null when the edit made another wish of it. A new wish beside it says nothing.</summary>
    static SlotChange? Kept(SlotChange room,IReadOnlyCollection<SlotChange> was,IReadOnlyCollection<SlotChange> now)
    {
        var old=Wishes(was,room);if(old is not [var wish]||room.ForSlot!=null&&wish.Id.Slot!=room.ForSlot)return old.All(x=>now.Any(y=>y.Id==x.Id&&y.After.Equals(x.After)))?room:null;
        return now.Where(x=>x.Id.ActionId==wish.Id.ActionId&&x.After.Equals(wish.After)).OrderBy(x=>x.Id!=wish.Id).FirstOrDefault() is {} stands?room.Room(stands.Id):null;
    }
    /// <summary>Whether what a change made room for takes that very input. Maybe is not enough to empty a slot: while the controller is open, the old binding stays in sight. Without the wish it was made for, the action can have the input in the preset.</summary>
    static Together Taken(ControlMap map,MapDraft draft,SlotChange room)
    {
        if(room.For is not {} id)return Together.Yes;var wishes=Wishes(draft.Changes,room);
        var slots=wishes is [var only]&&only.Id.Slot==room.ForSlot?[only.After]:wishes.Select(x=>x.After).Concat((map.Action(id)?.Bound??[]).Where(x=>wishes.All(y=>y.Id.Slot!=x.Kind)).Select(x=>x.Slot));
        return slots.Aggregate(Together.No,(sum,x)=>MapCheck.Most(sum,MapCheck.SamePress(room.Before,x)?Together.Yes:MapCheck.Meet(room.Before,x)==Together.No?Together.No:Together.Unsure));
    }
    /// <summary>The same in a draft that is not settled for every model. A maybe is open only while its wish has a planned input, and At decides in the end.</summary>
    static Together Stands(ControlMap map,MapDraft draft,SlotChange room)=>Taken(map,draft,room) is var taken&&taken==Together.Unsure&&!Wishes(draft.Changes,room).SelectMany(Keys).Any(x=>x.IsPlanned)?Together.No:taken;
    /// <summary>A change by hand that may have been for this wish: it empties a slot whose input can meet it, or gives the slot what the wish had before. Where the wish does not come along, neither does this, and the slot keeps what it has.</summary>
    internal static bool GaveWay(SlotChange x,SlotChange wish)=>x.For==null&&x.Id!=wish.Id&&(x.After.IsEmpty||MapCheck.SameInputs(x.After,wish.Before))&&MapCheck.Meet(x.Before,wish.After)!=Together.No;
    /// <summary>The actions as they would be. Stale changes are left out, and Devices stays as the file has it.</summary>
    public static ControlMap After(ControlMap map,MapDraft draft)=>At(map,draft).After;
    /// <summary>The draft without what the preset has already.</summary>
    public static MapDraft Open(ControlMap map,MapDraft draft)=>At(map,draft) is var look?draft with{Changes=[..look.Live,..look.Stale]}:draft;

    /// <summary>What was changed, read from two maps and not from any plan.</summary>
    internal static MapDraft Between(ControlMap before,ControlMap after)
    {
        var old=before.Actions.ToDictionary(x=>x.Id);
        return new(){Preset=before.PresetName,Changes=after.Actions.SelectMany(x=>x.Kinds.Select(kind=>(Id:new SlotId(x.Id,kind),Before:old[x.Id].Slot(kind),After:x.Slot(kind)))).Where(x=>x is{Before:not null,After:not null}).Select(x=>new SlotChange(x.Id,x.Before!,x.After!)).ToArray()};
    }

    static bool On(BindingKey key,InputRef input)=>BindingsReader.Same(key.Device,input.Device.Device)&&key.DeviceIndex==input.Device.Index&&(key.Key==input.Token||Tokens.IsAxis(input.Token)&&Tokens.Base(key.Key)==input.Token);
    /// <summary>The inputs a change asks for.</summary>
    internal static IEnumerable<BindingKey> Keys(SlotChange change)=>change.After.IsEmpty?[]:change.After.Modifiers.Append(change.After.Main);
    /// <summary>The same wishes with other inputs. A slot in which two inputs would become one stays as it is.</summary>
    internal static MapDraft Renamed(MapDraft draft,Func<BindingKey,BindingKey> name)=>draft with{Changes=draft.Changes.Select(x=>
    {
        var all=Keys(x).ToArray();var next=all.Select(name).ToArray();if(all.SequenceEqual(next)||next.Distinct().Count()<all.Distinct().Count())return x;
        return x with{After=x.After with{Device=next[^1].Device,DeviceIndex=next[^1].DeviceIndex,Key=next[^1].Key,Modifiers=next[..^1]},Moved=x.Moved?.Select(y=>y with{To=name(y.To)}).ToArray()};
    }).ToArray()};

    /// <summary>Without the changes that would give an action what its other slot has in effect: by another change while that one stands, and else in the preset.</summary>
    static MapDraft Once(ControlMap map,MapDraft draft)
    {
        var all=draft.Changes.ToDictionary(x=>x.Id);
        foreach(var x in draft.Changes.Where(x=>x.Id.Slot!=SlotKind.Axis).Reverse())
        {
            var other=x.Id with{Slot=x.Id.Slot==SlotKind.Primary?SlotKind.Secondary:SlotKind.Primary};
            var now=map.Action(other.ActionId)?.Slot(other.Slot);var wish=all.GetValueOrDefault(other);var stands=wish?.Before.Equals(now)==true?Stands(map,draft,wish):Together.No;
            // While it is open whether the other change stands, the slot can have either.
            if((stands==Together.Yes||MapCheck.SameInputs(x.After,now))&&(stands==Together.No||MapCheck.SameInputs(x.After,wish!.After)))all.Remove(x.Id);
        }
        return all.Count==draft.Changes.Count?draft:draft with{Changes=[..all.Values]};
    }

    /// <summary>
    /// The draft as it stands now that a model has a name. It is for the page, the review and the writer. What is stored stays as the pilot planned it, and ToKeep finds the way back.
    /// This key goes in place of the planned one, and of its own name without a number. No other name becomes this one, and a number is never changed: that is the pilot's choice of a controller.
    /// A change is left out while the other slot of its action has the same input. Before is never touched, and a change for another model stays as it is.
    /// A control whose signal nobody knows stays planned, and room that nobody needs is left out.
    /// Give it a key that is the only one or that the pilot picked.
    /// </summary>
    public static MapDraft Settle(ControlMap map,MapDraft draft,string modelId,DeviceKey key,IReadOnlyList<PlacedInput> placed)
    {
        if(key.IsPlanned||InputDevices.Named(key.Device)?.Id!=modelId)return draft;
        var next=Once(map,Renamed(draft,x=>Here(map,x,modelId,key,placed)??x));
        return next with{Changes=next.Changes.Where(x=>Stands(map,next,x)!=Together.No).ToArray()};
    }
    /// <summary>The same for one input, such as the one an open question is about. It stays as it is when the key says nothing about it: another name or number, an entry the preset has itself, or a signal nobody knows.</summary>
    public static InputRef Settle(ControlMap map,InputRef input,DeviceKey key,IReadOnlyList<PlacedInput> placed)=>
        !key.IsPlanned&&InputDevices.Named(key.Device) is {} model&&Here(map,new(input.Device.Device,input.Device.Index,input.Token),model.Id,key,placed) is {} here?new(new(here.Device,here.DeviceIndex),here.Key):input;
    /// <summary>What this input is once its model has this key. Null when that says nothing about it.</summary>
    static BindingKey? Here(ControlMap map,BindingKey input,string modelId,DeviceKey key,IReadOnlyList<PlacedInput> placed)
    {
        if(input.IsPlanned)return new DeviceKey(input.Device,input.DeviceIndex).PlannedId==modelId&&InputDevices.Signal(InputDevices.Find(modelId)!,placed,input.Key) is {} token?new(key.Device,key.Index,token):null;
        return input.DeviceIndex==null&&BindingsReader.Same(input.Device,key.Device)&&map.Devices.All(x=>!BindingsReader.Same(x.Key.Device,input.Device)||x.Key.Index!=null)?input with{Device=key.Device,DeviceIndex=key.Index}:null;
    }
    /// <summary>Two names can both stand for the one the preset names. When the draft has changes for both, nobody knows which of them it is.</summary>
    internal static bool Contested(MapDraft draft,DeviceKey key)=>draft.Changes.SelectMany(Keys).Where(x=>!x.IsPlanned&&!BindingsReader.Same(x.Device,key.Device)&&InputDevices.SameController(new(x.Device,x.DeviceIndex),key)==Together.Unsure).DistinctBy(x=>x.Device,StringComparer.OrdinalIgnoreCase).Count()>1;
    /// <summary>Every change of one controller for another one, with what this changed.</summary>
    internal static Edit Rename(ControlMap map,MapDraft draft,DeviceKey from,DeviceKey to)
    {
        var next=Once(map,Renamed(draft,x=>BindingsReader.Same(x.Device,from.Device)&&x.DeviceIndex==from.Index?x with{Device=to.Device,DeviceIndex=to.Index}:x));if(next.Equals(draft))return No(draft,EditProblem.NothingToMove);
        next=Tidy(map,draft,next,[]).Draft;var (before,after)=(At(map,draft).After,At(map,next).After);return new(){Draft=next,Steps=new MapDraft{Changes=Between(before,after).Changes}.Changes};
    }
    /// <summary>
    /// The draft to store after an edit. Shown is stored as Settle and Open gave it to the page, and next is an edit of shown.
    /// What the edit did not touch comes back as it is stored, so a planned control stays planned, also as one part of a chord, and also when the edit took it to another slot. An input that is new in its slot and left no other one is the pilot's choice as it is.
    /// What shown left out stays, unless next has something else in its slot, or it made room for a wish that the edit changed.
    /// A controller that only Elite's list names is a planned one as well: the preset has none of this model, so nobody has seen it send a number.
    /// </summary>
    public static MapDraft ToKeep(ControlMap map,MapDraft stored,MapDraft shown,MapDraft next)
    {
        var (was,seen)=(stored.Changes.ToDictionary(x=>x.Id),shown.Changes.ToDictionary(x=>x.Id));
        var left=new List<(BindingKey Page,BindingKey Stored)>();var asked=next.Changes.ToDictionary(x=>x.Id);
        // Each input of the page beside what is stored for it. Settle keeps the tokens, and the order of the modifiers goes by name.
        List<(BindingKey Page,BindingKey Stored)> Pairs(SlotId id)
        {
            var pairs=new List<(BindingKey,BindingKey)>();if(!was.TryGetValue(id,out var mine)||!seen.TryGetValue(id,out var page))return pairs;
            var names=Keys(mine).ToList();var open=Keys(page).Where(x=>!names.Remove(x)).ToArray();pairs.AddRange(Keys(page).Where(x=>!open.Contains(x)).Select(x=>(x,x)));
            foreach(var key in open)if(names.FirstOrDefault(y=>y.Key==key.Key&&InputDevices.Named(y.Device) is {} model&&model.Id==InputDevices.Named(key.Device)?.Id) is {} old){pairs.Add((key,old));names.Remove(old);}
            return pairs;
        }
        // An input has left as well when it only changed places in its chord: then another slot can have its part.
        foreach(var id in seen.Keys){var now=asked.GetValueOrDefault(id)?.After;left.AddRange(Pairs(id).Where(x=>now==null||now.IsEmpty||!(x.Page==seen[id].After.Main?x.Page==now.Main:now.Modifiers.Contains(x.Page))));}
        // One input can leave a slot where it was planned and one where it was a signal. The plan goes first, whatever the order of the slots.
        left=[..left.OrderBy(x=>x.Stored.IsPlanned?0:x.Stored.DeviceIndex==null?1:2)];
        SlotChange Back(SlotChange x)
        {
            if(seen.TryGetValue(x.Id,out var page)&&was.TryGetValue(x.Id,out var mine)&&x.Equals(page))return mine;
            var here=Pairs(x.Id);var had=(page==null?[]:Keys(page)).Concat(x.Before.IsEmpty?[]:x.Before.Modifiers.Append(x.Before.Main)).ToHashSet();
            return Renamed(new(){Changes=[x]},Stored).Changes.FirstOrDefault()??x;
            BindingKey Stored(BindingKey key)=>here.Where(y=>y.Page==key).Select(y=>y.Stored).FirstOrDefault()??(had.Contains(key)?key:
                left.Where(y=>y.Page with{Key=""}==key with{Key=""}&&Tokens.Base(y.Page.Key)==Tokens.Base(key.Key)).Select(y=>y.Stored with{Key=Tokens.Direction(key.Key)+Tokens.Base(y.Stored.Key)}).FirstOrDefault()??Plan(key));
        }
        BindingKey Plan(BindingKey key)=>key is{DeviceIndex:null,IsPlanned:false}&&InputDevices.Named(key.Device) is {} model&&map.Devices.All(x=>x.InputDeviceId!=model.Id)?key with{Device=DeviceKey.Planned(model.Id).Device}:key;
        var hidden=stored.Changes.Where(x=>!seen.ContainsKey(x.Id)&&!asked.ContainsKey(x.Id)).ToArray();SlotChange[] kept=[..next.Changes.Select(Back),..hidden];
        return next with{Changes=[..kept.Select(x=>x.For==null||!hidden.Contains(x)?x:Kept(x,stored.Changes,kept)).OfType<SlotChange>()]};
    }

    /// <summary>
    /// The same wishes for the preset this map shows, such as the one Elite makes when the pilot changes a stock preset. Left says what stays behind and why. What this preset has already, on the controller that is meant, is neither.
    /// Keys: by model ID, which controller of this preset it is. Null, or not there: not settled. A change that made room comes only together with what it made room for, and only if that takes this very input here. A clear that no other change has to do with comes alone.
    /// </summary>
    public static (MapDraft Draft,IReadOnlyList<(SlotId Id,CarryLeft Why)> Left) Carry(ControlMap map,MapDraft other,IReadOnlyDictionary<string,DeviceKey?> keys,IReadOnlyList<PlacedInput> placed)
    {
        // What an input is in this preset. Null while that is open.
        BindingKey? Now(BindingKey x)=>(InputDevices.Named(x.Device)?.Id is {} id&&keys.GetValueOrDefault(id) is{IsPlanned:false} key&&InputDevices.Named(key.Device)?.Id==id?Here(map,x,id,key,placed):null)??(x.IsPlanned?null:x);
        BindingSlot? Whole(SlotChange x)
        {
            var all=Keys(x).Select(Now).OfType<BindingKey>().ToArray();return all.Length==0||all.Length<=x.After.Modifiers.Count?null:x.After with{Device=all[^1].Device,DeviceIndex=all[^1].DeviceIndex,Key=all[^1].Key,Modifiers=all[..^1]};
        }
        // For certain, here.
        bool Takes(SlotChange x,BindingSlot? old)=>MapCheck.SamePress(old,Whole(x));
        var left=new List<(SlotChange Change,CarryLeft Why)>();var come=new List<SlotChange>();
        foreach(var x in other.Changes)
        {
            if(map.Action(x.Id.ActionId) is not{Editable:true} action||action.Slot(x.Id.Slot) is not {} now)left.Add((x,CarryLeft.NoAction));
            else if(now.Equals(x.After)||action.Bound.Any(y=>Takes(x,y.Slot)))continue;
            else if(!now.Equals(x.Before)&&!(now.IsEmpty&&x.Before.IsEmpty))left.Add((x,CarryLeft.Taken));else come.Add(x);
        }
        while(true)
        {
            var stays=new List<(SlotChange,CarryLeft)>();
            foreach(var x in come)
            {
                var wants=x.For!=null?Wishes(other.Changes,x):[..other.Changes.Where(y=>GaveWay(x,y))];
                if(wants.Length==0&&x.For!=null&&Taken(map,new(),x)==Together.Yes)continue;
                if(wants.Any(y=>left.Any(z=>z.Change.Id==y.Id)))stays.Add((x,CarryLeft.Together));else if((wants.Length>0||x.For!=null)&&!wants.Any(y=>Takes(y,x.Before)))stays.Add((x,CarryLeft.OtherController));
            }
            if(stays.Count==0)break;
            foreach(var x in stays){come.Remove(x.Item1);left.Add(x);}
        }
        // From here on the preset and the choice of a controller can change, so the change keeps its reason.
        come=[..come.Select(x=>other.Changes.FirstOrDefault(y=>GaveWay(x,y)&&left.All(z=>z.Change.Id!=y.Id)&&Takes(y,x.Before)) is {} wish?x.Room(wish.Id):x)];
        return (new(){Preset=map.PresetName,Changes=come},ValueList<(SlotId,CarryLeft)>.Of(left.Select(x=>(x.Change.Id,x.Why)).OrderBy(x=>x.Id.ActionId,StringComparer.Ordinal).ThenBy(x=>x.Id.Slot)));
    }

    static IEnumerable<(MapAction Action,SlotKind Kind,BindingSlot Slot)> Using(ControlMap map,InputRef input)=>
        from action in map.Actions from bound in action.Bound where bound.Slot.Modifiers.Append(bound.Slot.Main).Any(x=>On(x,input)) select (action,bound.Kind,bound.Slot);

    /// <summary>What this input would do after the draft, by mode.</summary>
    public static IReadOnlyList<MappedUse> Uses(ControlMap map,MapDraft draft,InputRef input)
    {
        var look=At(map,draft);var changed=look.Live.Select(x=>x.Id).ToHashSet();
        return ValueList<MappedUse>.Of(Using(look.After,input).Select(x=>new MappedUse(new(x.Action.Id,x.Kind),x.Action.Mode,x.Slot,!On(x.Slot.Main,input),changed.Contains(new(x.Action.Id,x.Kind)),x.Action.Editable))
            .OrderBy(x=>x.Mode).ThenBy(x=>x.Id.ActionId,StringComparer.Ordinal).ThenBy(x=>x.Id.Slot));
    }

    /// <summary>The input a modifier of the slot has after a change. Null when it is gone.</summary>
    internal static BindingKey? Goes(BindingKey key,IReadOnlyList<ModifierMove>? moved,BindingSlot after)=>moved?.FirstOrDefault(x=>x.From==key) is {} move?after.Modifiers.Contains(move.To)?move.To:null:after.Modifiers.Contains(key)&&moved?.Any(x=>x.To==key)!=true?key:null;

    static Edit No(MapDraft draft,EditProblem problem,params SlotKind[] choices)=>new(){Problem=problem,Draft=draft,Choices=choices};
    /// <summary>
    /// Went: where each modifier of a slot goes now. Without it, one with the same input stays and every other one is new.
    /// No press holds what could be its own input, and no action gets what it could have already. For one action a second time helps nobody, long or short. What the preset has twice itself can stay so.
    /// </summary>
    internal static Edit Put(ControlMap map,MapDraft draft,IReadOnlyDictionary<SlotId,BindingSlot> next,IReadOnlyDictionary<SlotId,ModifierMove[]>? went=null)
    {
        var look=At(map,draft);
        if(next.Values.Any(MapCheck.HoldsItself)||next.Keys.Select(x=>x.ActionId).Distinct().Select(x=>look.After.Action(x)!).Any(x=>MapCheck.Repeats(x,With(x,next))))return No(draft,EditProblem.SameInput);
        var steps=next.Select(x=>new SlotChange(x.Key,look.After.Action(x.Key.ActionId)!.Slot(x.Key.Slot)!,x.Value,went?.GetValueOrDefault(x.Key))).ToArray();
        var changes=look.Live.Concat(look.Stale).Where(x=>!next.ContainsKey(x.Id)).Concat(next.Select(x=>
        {
            var before=map.Action(x.Key.ActionId)!.Slot(x.Key.Slot)!;var earlier=look.Live.FirstOrDefault(y=>y.Id==x.Key);
            // From the preset through the draft so far to the new input.
            BindingKey? Now(BindingKey key)=>earlier==null?key:Goes(key,earlier.Moved,earlier.After);BindingKey? Next(BindingKey? key)=>key==null?null:went?.GetValueOrDefault(x.Key) is {} moves?moves.FirstOrDefault(y=>y.From==key)?.To:x.Value.Modifiers.Contains(key)?key:null;
            return new SlotChange(x.Key,before,x.Value,[..before.Modifiers.Distinct().Select(key=>(From:key,To:Next(Now(key)))).Where(y=>y.To!=null).Select(y=>new ModifierMove(y.From,y.To!))]);
        }));
        return Tidy(map,draft,new(){Preset=map.PresetName,Changes=changes.ToArray()},steps);
    }
    static MapAction With(MapAction action,IReadOnlyDictionary<SlotId,BindingSlot> next)=>action.Kinds.Aggregate(action,(x,kind)=>next.TryGetValue(new(action.Id,kind),out var slot)?x.Put(kind,slot):x);
    /// <summary>An edit that ends the need for room gives that room back, and Steps says so. One that takes the wish to the other slot takes the room along.</summary>
    static Edit Tidy(ControlMap map,MapDraft before,MapDraft draft,IEnumerable<SlotChange> steps)
    {
        var all=steps.ToList();
        draft=draft with{Changes=draft.Changes.Select(x=>x.For==null?x:Kept(x,before.Changes,draft.Changes)??x).ToArray()};
        while(draft.Changes.Where(x=>Taken(map,draft,x)!=Together.Yes).ToArray() is{Length:>0} over)
        {
            all.AddRange(over.Where(x=>x.Before.Equals(map.Action(x.Id.ActionId)?.Slot(x.Id.Slot))).Select(Backwards));draft=draft with{Changes=draft.Changes.Except(over).ToArray()};
        }
        return new(){Draft=draft,Steps=new MapDraft{Changes=all}.Changes};
    }
    static SlotChange Backwards(SlotChange x)=>new(x.Id,x.After,x.Before,x.Moved?.Select(y=>new ModifierMove(y.To,y.From)).ToArray());
    /// <summary>One device has one spelling in a file, or Elite refuses the file.</summary>
    static BindingKey Spelled(ControlMap map,InputRef input)=>new(map.Devices.FirstOrDefault(x=>BindingsReader.Same(x.Key.Device,input.Device.Device))?.Key.Device??input.Device.Device,input.Device.Index,input.Token);

    /// <summary>Takes the free slot, the primary first. An occupied one is replaced only when it is named. The slot then holds this input alone, without modifiers or a long press.</summary>
    public static Edit Assign(ControlMap map,MapDraft draft,InputRef input,string actionId,SlotKind? slot=null)
    {
        var action=At(map,draft).After.Action(actionId);
        if(action is not{Editable:true})return No(draft,EditProblem.NotEditable);
        if(input.Token.Length==0||input.Device.Device.Length==0||Tokens.IsAxis(input.Token)!=action.IsAxis||slot is {} named&&!action.Kinds.Contains(named))return No(draft,EditProblem.WrongKind);
        var key=Spelled(map,input);var after=new BindingSlot(key.Device,key.DeviceIndex,key.Key,[]);
        if(slot==null?action.Bound.Any(x=>MapCheck.SameInputs(x.Slot,after,true)):after.Equals(action.Slot(slot.Value)))return No(draft,EditProblem.SameInput);
        if((slot??action.Kinds.Select(x=>(SlotKind?)x).FirstOrDefault(x=>action.Slot(x!.Value)!.IsEmpty)) is not {} target)return No(draft,EditProblem.NeedsSlot,[..action.Kinds]);
        return Put(map,draft,new Dictionary<SlotId,BindingSlot>{[new(actionId,target)]=after});
    }

    public static Edit Clear(ControlMap map,MapDraft draft,IReadOnlyCollection<SlotId> slots)
    {
        var after=At(map,draft).After;
        if(slots.Any(x=>after.Action(x.ActionId) is not{Editable:true} action||action.Slot(x.Slot)==null))return No(draft,EditProblem.NotEditable);
        var next=slots.Distinct().Where(x=>!after.Action(x.ActionId)!.Slot(x.Slot)!.IsEmpty).ToDictionary(x=>x,_=>BindingSlot.Empty);
        return next.Count==0?No(draft,EditProblem.NothingToMove):Put(map,draft,next);
    }

    /// <summary>
    /// Gives every editable slot that uses one input the other one, as the key or as a modifier. An axis takes its two directions along. Everything else in the slot stays.
    /// A slot is left alone when that would bring its action closer to one press in both slots.
    /// Swap also gives the first input what the second one had. With only some slots moved, that is what could meet them.
    /// </summary>
    public static Edit Move(ControlMap map,MapDraft draft,InputRef from,InputRef to,IReadOnlyCollection<SlotId>? only=null,bool swap=false)
    {
        if(from.Token.Length==0||to.Token.Length==0||to.Device.Device.Length==0||Tokens.IsAxis(from.Token)!=Tokens.IsAxis(to.Token))return No(draft,EditProblem.WrongKind);
        if(On(new(to.Device.Device,to.Device.Index,to.Token),from))return No(draft,EditProblem.SameInput);
        var after=At(map,draft).After;var all=Using(after,from).Where(x=>only==null||only.Contains(new(x.Action.Id,x.Kind))).ToArray();var moved=all.Where(x=>x.Action.Editable).ToArray();
        if(moved.Length==0)return No(draft,all.Length==0?EditProblem.NothingToMove:EditProblem.NotEditable);
        bool Meets(MapAction other)=>moved.Any(x=>x.Action.Id==other.Id||GameModes.Live(x.Action.Mode,other.Mode)!=Together.No);
        var back=!swap?[]:Using(after,to).Where(x=>x.Action.Editable&&(only==null||Meets(x.Action)&&!x.Slot.Modifiers.Append(x.Slot.Main).Any(y=>On(y,from)))).ToArray();
        BindingKey Swapped(BindingKey key)=>On(key,from)?Other(key,to):swap&&On(key,to)?Other(key,from):key;
        BindingKey Other(BindingKey key,InputRef input)=>Spelled(map,input with{Token=(Tokens.IsAxis(input.Token)?Tokens.Direction(key.Key):"")+input.Token});
        var next=new Dictionary<SlotId,BindingSlot>();var went=new Dictionary<SlotId,ModifierMove[]>();
        foreach(var (action,kind,slot) in moved.Concat(back))
        {
            var main=Swapped(slot.Main);var modifiers=slot.Modifiers.Select(Swapped).ToArray();
            next[new(action.Id,kind)]=slot with{Device=main.Device,DeviceIndex=main.DeviceIndex,Key=main.Key,Modifiers=modifiers};went[new(action.Id,kind)]=[..slot.Modifiers.Zip(modifiers,(from,to)=>new ModifierMove(from,to))];
        }
        foreach(var action in moved.Concat(back).Select(x=>x.Action).DistinctBy(x=>x.Id).Where(x=>MapCheck.Repeats(x,With(x,next))))foreach(var kind in action.Kinds)next.Remove(new(action.Id,kind));
        return moved.Any(x=>next.ContainsKey(new(x.Action.Id,x.Kind)))?Put(map,draft,next,went):No(draft,EditProblem.NothingToMove);
    }

    /// <summary>Takes these slots out of the draft, stale ones too.</summary>
    public static Edit Revert(ControlMap map,MapDraft draft,IReadOnlyCollection<SlotId> slots)
    {
        var look=At(map,draft);var open=look.Live.Concat(look.Stale).ToArray();
        if(!open.Any(x=>slots.Contains(x.Id)))return No(draft,EditProblem.NothingToMove);
        return Tidy(map,draft,draft with{Changes=open.Where(x=>!slots.Contains(x.Id)).ToArray()},look.Live.Where(x=>slots.Contains(x.Id)).Select(Backwards));
    }

    /// <summary>A throttle's control keeps its ID on both X52 models, and the X52's stick part has the X56 stick's IDs behind S.</summary>
    static string Role(InputDevice device,DeviceInput input)=>device.Id==InputDevices.X56Stick.Id?"S."+input.Id:input.Id;
    /// <summary>
    /// What a device could hand over to another one, control by control. Both as the pilot knows them, with their placed inputs. No control of an X52's throttle has a role on the X56 stick, whatever its number is.
    /// An offer only: nothing moves by itself, and a control whose number only one source gives, or nobody, is not offered.
    /// </summary>
    public static IReadOnlyList<MoveOffer> Offers(ControlMap map,MapDraft draft,InputDevice old,DeviceKey from,InputDevice to,DeviceKey toKey)
    {
        var offers=new List<MoveOffer>();if(InputDevices.Named(from.Device)?.Id!=old.Id||InputDevices.Named(toKey.Device)?.Id!=to.Id)return [];
        foreach(var input in old.Inputs.Where(x=>x is{Token.Length:>0,Certainty:not Certainty.Unsure}))
        {
            if(to.Inputs.FirstOrDefault(x=>Role(to,x)==Role(old,input)) is not{Token.Length:>0,Certainty:not Certainty.Unsure} target)continue;
            var (one,two)=(new InputRef(from,input.Token),new InputRef(toKey,target.Token));
            var uses=Uses(map,draft,one).Select(x=>x.Id).ToHashSet();var slots=Move(map,draft,one,two).Steps.Select(x=>x.Id).Where(uses.Contains).ToArray();
            if(slots.Length>0)offers.Add(new(input.Id,target.Id,one,two,slots));
        }
        return ValueList<MoveOffer>.Of(offers);
    }
}
