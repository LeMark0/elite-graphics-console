using System.Text.Json.Serialization;

namespace EliteGraphics.Core.Cockpit;

/// <summary>
/// One way to lay out the controllers over one preset. A preset can have several, and one is active. Name is empty for the first one.
/// Id is empty until With takes it in. RemovedAt and Versions, the number of its latest version, are the store's own: only its calls for removing, returning and keeping versions change them.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HotasSetup(string Id,string Preset,string Name,MapDraft Draft,DateTimeOffset? RemovedAt=null,int Versions=0)
{
    /// <summary>Versions this memory was saved with whose files may still have their first name. Also the store's own, and no difference between two setups.</summary>
    [JsonInclude] internal IReadOnlyList<int> Unpublished{get;init=>field=ValueList<int>.Of(value);}=ValueList<int>.Of([]);
    public bool Equals(HotasSetup? x)=>x!=null&&(Id,Preset,Name,RemovedAt,Versions)==(x.Id,x.Preset,x.Name,x.RemovedAt,x.Versions)&&Equals(Draft,x.Draft);
    public override int GetHashCode()=>HashCode.Combine(Id,Preset,Name,Draft,RemovedAt,Versions);
}

/// <summary>What the pilot chose for the controllers. Elite's files know nothing of it until a copy is written.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HotasMemory
{
    /// <summary>Counts saves. 0: nothing was saved yet.</summary>
    public int Revision{get;init;}
    public IReadOnlyList<HotasSetup> Setups{get;init=>field=ValueList<HotasSetup>.Of((value??[]).OrderBy(x=>x?.Preset,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x?.Name,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x?.Id,StringComparer.Ordinal));}=ValueList<HotasSetup>.Of([]);
    /// <summary>Preset to setup ID. A preset that is not here uses its first setup.</summary>
    public IReadOnlyDictionary<string,string> Active{get;init=>field=ValueMap<string>.Of(value);}=ValueMap<string>.Of([]);
    public IReadOnlyList<PlacedInput> Placed{get;init=>field=ValueList<PlacedInput>.Of((value??[]).OrderBy(x=>x?.DeviceId,StringComparer.Ordinal).ThenBy(x=>x?.InputId,StringComparer.Ordinal));}=ValueList<PlacedInput>.Of([]);
    /// <summary>By device ID: which of several devices in a preset is meant.</summary>
    public IReadOnlyDictionary<string,DeviceKey> Picked{get;init=>field=ValueMap<DeviceKey>.Of(value);}=ValueMap<DeviceKey>.Of([]);
    /// <summary>The device ID of the pilot's X52, stick and throttle.</summary>
    public string? X52Model{get;init;}

    /// <summary>The active setup of a preset, or a new empty one that is not kept yet.</summary>
    public HotasSetup Setup(string preset)=>Of(preset).FirstOrDefault(x=>x.Id==Chosen(preset))??Of(preset).FirstOrDefault()??new("",preset,"",new(){Preset=preset});
    /// <summary>The setups of a preset that can be used.</summary>
    public IReadOnlyList<HotasSetup> Of(string preset)=>Setups.Where(x=>x.RemovedAt==null&&BindingsReader.Same(x.Preset,preset)).ToArray();
    /// <summary>The latest removal first.</summary>
    public IReadOnlyList<HotasSetup> Removed(string preset)=>Setups.Where(x=>x.RemovedAt!=null&&BindingsReader.Same(x.Preset,preset)).OrderByDescending(x=>x.RemovedAt).ToArray();
    string? Chosen(string preset)=>Active.Where(x=>BindingsReader.Same(x.Key,preset)).Select(x=>x.Value).FirstOrDefault();
    /// <summary>Takes a setup in, in place of the one with its ID. A new one gets its ID here. A planned control that waited for its signal gets the one it has by now.</summary>
    public HotasMemory With(HotasSetup setup)
    {
        var kept=setup with{Id=setup.Id.Length>0?setup.Id:Guid.NewGuid().ToString("N"),Draft=InputDevices.Reseat(setup.Draft with{Preset=setup.Preset},Placed,Placed)};return this with{Setups=[..Setups.Where(x=>x.Id!=kept.Id),kept]};
    }
    /// <summary>Another setup of its preset becomes the active one.</summary>
    public HotasMemory Use(string setupId)
    {
        var setup=Setups.FirstOrDefault(x=>x.Id==setupId&&x.RemovedAt==null)??throw new ArgumentException("There is no such setup.");
        return this with{Active=Active.Where(x=>!BindingsReader.Same(x.Key,setup.Preset)).Append(new(setup.Preset,setup.Id)).ToDictionary(x=>x.Key,x=>x.Value)};
    }
    /// <summary>The draft of the active setup.</summary>
    public MapDraft Draft(string preset)=>Setup(preset).Draft;
    public HotasMemory With(MapDraft draft)=>With(Setup(draft.Preset) with{Draft=draft});
    /// <summary>A token sits on one control, and a control has one token, so an earlier choice for either goes. Planned changes in every setup stay with their controls and get the new numbers.</summary>
    public HotasMemory With(PlacedInput placed)
    {
        var next=this with{Placed=[..Placed.Where(x=>x.DeviceId!=placed.DeviceId||x.Token!=placed.Token&&x.InputId!=placed.InputId),placed]};return next with{Setups=Setups.Select(x=>x with{Draft=InputDevices.Reseat(x.Draft,Placed,next.Placed)}).ToArray()};
    }

    [JsonIgnore] internal string? Problem
    {
        get
        {
            if(Setups.Any(x=>x==null||!Guid.TryParseExact(x.Id,"N",out _)||!Word(x.Preset,260)||!Named(x.Name)||x.Versions<0||x.Unpublished.Any(y=>y<1)||x.Unpublished.Distinct().Count()<x.Unpublished.Count||x.Draft==null||x.Draft.Preset!=x.Preset||!Good(x.Draft)))return "Invalid setup.";
            if(Setups.DistinctBy(x=>x.Id,StringComparer.OrdinalIgnoreCase).Count()<Setups.Count)return "Two setups with one ID.";
            if(Active.Any(x=>!Setups.Any(y=>y.Id==x.Value&&y.RemovedAt==null&&BindingsReader.Same(y.Preset,x.Key)))||Active.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count()<Active.Count)return "Invalid active setup.";
            if(Placed.Any(x=>x==null||!Word(x.Token)||x.DeviceId==null||x.InputId==null||InputDevices.Find(x.DeviceId) is not {} device||!InputDevices.Fits(device,x)))return "Invalid place for an input.";
            if(Placed.DistinctBy(x=>(x.DeviceId,x.Token)).Count()<Placed.Count||Placed.DistinctBy(x=>(x.DeviceId,x.InputId)).Count()<Placed.Count)return "A control has one input, and an input one control.";
            if(Picked.Any(x=>InputDevices.Find(x.Key)==null||x.Value==null||!Word(x.Value.Device)))return "Invalid device choice.";
            return X52Model==null||X52Model==InputDevices.X52Throttle.Id||X52Model==InputDevices.X52ProThrottle.Id?null:"Unknown X52 model.";
        }
    }

    /// <summary>The same for the inputs a version was made with.</summary>
    internal static bool Good(IReadOnlyList<PlacedInput> placed)=>new HotasMemory{Placed=placed}.Problem==null;
    static bool Word(string? x,int most=100)=>x is{Length:>0}&&x.Length<=most&&!x.Any(char.IsControl);
    internal static bool Named(string? x)=>x is{Length:0}||Word(x);
    /// <summary>What every stored draft keeps to, in the memory and in a version.</summary>
    internal static bool Good(MapDraft draft)
    {
        static bool Key(BindingKey x)=>Word(x.Device)&&Word(x.Key);
        // What is wished for can be planned for a model of the catalogue. What a preset had cannot.
        static bool Wish(BindingKey x)=>Key(x)||new DeviceKey(x.Device,x.DeviceIndex).PlannedId is {} model&&Word(x.Key)&&(Tokens.Lost(x.Key) is not {} id||InputDevices.Find(model)!.Input(id)!=null);
        static bool Slot(BindingSlot x,Func<BindingKey,bool> key)=>x==BindingSlot.Empty||x is{Device:not null,Key:not null}&&!x.IsEmpty&&key(x.Main)&&x.Modifiers.All(key);
        return draft.Changes.All(x=>CockpitStore.IsActionId(x.Id.ActionId)&&Enum.IsDefined(x.Id.Slot)&&Slot(x.Before,Key)&&Slot(x.After,Wish)&&(x.For==null||CockpitStore.IsActionId(x.For))&&(x.Moved??[]).All(y=>Key(y.From)&&Wish(y.To)));
    }
}
