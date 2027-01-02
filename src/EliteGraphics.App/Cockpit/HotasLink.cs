using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>One entry in the device list. An X52 is one entry, because Elite sees its stick and throttle as one device. Its two models number their buttons differently, so which one it is comes from the preset or the pilot.</summary>
internal enum DeviceFamily { X56, X52 }

/// <summary>What the stick and throttle page may touch: the presets to read and the pilot's own choices to keep. It has nothing that could send.</summary>
internal sealed class HotasLink(CockpitStore store,Func<string?,ControlMap> read,InputFinder finder)
{
    HotasMemory memory=store.Hotas;string? preset;
    public InputFinder Finder=>finder;
    public ControlMap Map(){memory=store.Hotas;var map=read(preset);if(map.State==ReadState.Ready||preset==null)return map;preset=null;return read(null);}
    public void UsePreset(string name)=>preset=name;
    /// <summary>The kept changes of this preset. What was planned for a device that the preset names by now belongs to it from here on, whichever way it was plugged in.</summary>
    public MapDraft Draft(ControlMap map)=>map.State!=ReadState.Ready?new():Now(map,Stored(map));
    /// <summary>The same as it is stored: what was planned stays with its control, so that it can still follow when the pilot says which signal that control sends.</summary>
    public MapDraft Stored(ControlMap map)=>memory.Draft(map.PresetName);
    MapDraft Now(ControlMap map,MapDraft draft)=>MapEditor.Open(map,Shown(map,draft));
    /// <summary>A stored draft, such as an earlier version, with the names of the devices that are there.</summary>
    public MapDraft Shown(ControlMap map,MapDraft draft)
    {
        foreach(var (id,key) in Keys(map))if(key!=null)draft=MapEditor.Settle(map,draft,id,key,memory.Placed);
        return draft;
    }
    /// <summary>What is kept for other presets and is not in this one yet. Binding a new device in Elite often makes a new preset, and the plan can follow there.</summary>
    public IReadOnlyList<(HotasSetup Setup,MapDraft Draft,IReadOnlyList<(SlotId Id,CarryLeft Why)> Left)> Elsewhere(ControlMap map)
    {
        if(map.State!=ReadState.Ready||!map.Editable||memory.Of(map.PresetName).Any(x=>x.Draft.Changes.Count>0||x.Versions>0))return [];
        return [..memory.Setups.Where(x=>x.RemovedAt==null&&x.Draft.Changes.Count>0&&!x.Preset.Equals(map.PresetName,StringComparison.OrdinalIgnoreCase)&&memory.Setup(x.Preset).Id==x.Id)
            .Select(x=>{var (draft,left)=MapEditor.Carry(map,x.Draft,Keys(map),memory.Placed);return (x,draft,left);}).Where(x=>Now(map,x.draft).Changes.Count>0)];
    }
    public IReadOnlyList<PanelUse> Panel()
    {
        var device=DeviceTypes.Pz55.Id;var applied=store.Applied(device)?.Profile;var buttons=store.Joystick.Saved;
        return [..applied==null?[]:new[]{new PanelUse(applied,true,buttons)},..store.Profiles(device).Where(x=>x.Id!=applied?.Id||x.Revision!=applied.Revision).Select(x=>new PanelUse(x,false,buttons))];
    }

    // The pilot's own word for a control goes before the table.
    public IReadOnlyList<InputDevice> Devices()=>InputDevices.All.Select(x=>InputDevices.With(x,memory.Placed)).ToArray();
    public DeviceFamily Family(InputDevice device)=>device.Id==InputDevices.X56Stick.Id?DeviceFamily.X56:DeviceFamily.X52;
    string[] Ids(DeviceFamily family)=>InputDevices.All.Where(x=>Family(x)==family).Select(x=>x.Id).ToArray();
    /// <summary>Which controller of this preset each model is, whichever one the page shows. Null: not there, or two of a kind and none picked.</summary>
    Dictionary<string,DeviceKey?> Keys(ControlMap map){var draft=memory.Draft(map.PresetName);return InputDevices.All.ToDictionary(x=>x.Id,x=>InputDevices.Identify(map,draft,[x.Id],memory.Picked.GetValueOrDefault(x.Id)) is {Planned:false,Key:{} key}?key:null);}
    public DeviceKey? KeyOf(ControlMap map,InputDevice model)=>Keys(map)[model.Id];
    /// <summary>The controller the page shows. With several in the preset that is the one the pilot picked, or the only one of the model they have.</summary>
    public DeviceChoice Match(ControlMap map,DeviceFamily family)
    {
        var ids=Ids(family);var draft=memory.Draft(map.PresetName);var mine=family==DeviceFamily.X52?memory.X52Model:ids[0];var named=map.Devices.Where(x=>x.InputDeviceId==mine).Select(x=>x.Key).ToArray();
        var found=InputDevices.Identify(map,draft,ids,mine==null?null:memory.Picked.GetValueOrDefault(mine) is {} picked?picked:named is [var only]?only:null);
        return found is {Match:DeviceMatch.None,Key:null}&&family==DeviceFamily.X52&&memory.X52Model is {} model?InputDevices.Identify(map,draft,[model],null):found;
    }
    public InputDevice? Model(DeviceFamily family,DeviceKey? key)=>
        key!=null?Of(key.Device)??Chosen(family):Chosen(family);
    /// <summary>The model behind a name in a preset or behind a plan.</summary>
    public InputDevice? Of(string name)=>new DeviceKey(name,null).PlannedId is {} planned?Devices().FirstOrDefault(x=>x.Id==planned):Devices().FirstOrDefault(x=>x.EliteNames.Any(y=>y.Equals(name,StringComparison.OrdinalIgnoreCase)));
    /// <summary>The model and the control behind an input. A plan names its control also while nobody knows the signal of it.</summary>
    public (InputDevice Model,DeviceInput? Input)? Find(string name,string token)=>Of(name) is {} model?(model,new DeviceKey(name,null).IsPlanned?InputDevices.Meant(model,memory.Placed,token):model.ByToken(InputWords.Whole(token))):null;
    InputDevice? Chosen(DeviceFamily family)=>family==DeviceFamily.X56?Devices()[0]:Devices().FirstOrDefault(x=>x.Id==(memory.X52Model??InputDevices.X52ProThrottle.Id));
    /// <summary>Every control a change names: what is pressed and what is held with it.</summary>
    public static IEnumerable<(string Device,string Key)> Parts(SlotChange change)=>change.After.Modifiers.Select(x=>(x.Device,x.Key)).Append((change.After.Device,change.After.Key));
    /// <summary>Planned controls of a device that is there now, whose numbers the sources disagree on. Until the next change is kept, saying which control it is still moves the plan.</summary>
    public IReadOnlyList<DeviceInput> Unchecked(ControlMap map,InputDevice device)=>[..memory.Draft(map.PresetName).Changes.SelectMany(Parts).Where(x=>new DeviceKey(x.Device,null).PlannedId==device.Id).Select(x=>Find(x.Device,x.Key)?.Input).OfType<DeviceInput>().Where(x=>x is {Certainty:Certainty.Unsure,Token.Length:>0}).Distinct()];
    public bool ModelChosen=>memory.X52Model!=null;
    public string? X52Model=>memory.X52Model;
    /// <summary>How many changes wait for the X52 model that is not the one on the page.</summary>
    public int ForOtherModel(ControlMap map,InputDevice shown)=>memory.Draft(map.PresetName).Changes.Count(x=>Parts(x).Any(y=>Of(y.Device) is {} model&&model.Id!=shown.Id&&Family(model)==DeviceFamily.X52&&Family(shown)==DeviceFamily.X52));

    /// <summary>Every signal of one device the preset uses, with the control it belongs to where that is known.</summary>
    public IReadOnlyList<Spot> Inputs(ControlMap map,MapDraft draft,DeviceKey key)
    {
        bool Is(string device,int? index)=>index==key.Index&&device.Equals(key.Device,StringComparison.OrdinalIgnoreCase);
        var tokens=MapEditor.After(map,draft).Actions.SelectMany(x=>new[]{x.Primary,x.Secondary,x.Axis}).OfType<BindingSlot>().Where(x=>!x.IsEmpty)
            .SelectMany(x=>x.Modifiers.Where(y=>Is(y.Device,y.DeviceIndex)).Select(y=>y.Key).Concat(Is(x.Device,x.DeviceIndex)?[x.Key]:[])).Select(InputWords.Whole).Distinct().ToArray();
        var model=Of(key.Device);
        return tokens.Select(x=>new Spot(model,model?.ByToken(x),new(key,x))).OrderBy(x=>x.Input==null?int.MaxValue:model!.Inputs.ToList().IndexOf(x.Input)).ThenBy(x=>x.Ref.Token.Length).ThenBy(x=>x.Ref.Token,StringComparer.Ordinal).ToArray();
    }
    /// <summary>The X52's stick to the X56 stick.</summary>
    public IReadOnlyList<MoveOffer> Offers(ControlMap map,MapDraft draft,DeviceKey from)
    {
        var to=Match(map,DeviceFamily.X56);return to.Key is {} key&&key!=from&&Model(DeviceFamily.X56,key) is {} stick&&Of(from.Device) is {} old?MapEditor.Offers(map,draft,old,from,stick,key):[];
    }

    void Save(HotasMemory next)=>Write(()=>store.SaveHotas(next));
    void Write(Func<HotasMemory> write){try{memory=write();}catch(StaleProfileException){memory=store.Hotas;throw new InvalidOperationException("Another copy of this console changed these controls. They were read again, so look at them and try once more.");}}
    /// <summary>Shown is the draft on the page, next an edit of it.</summary>
    public MapDraft Keep(ControlMap map,MapDraft shown,MapDraft next)=>KeepStored(map,MapEditor.ToKeep(map,Stored(map),shown,next));
    public MapDraft KeepStored(ControlMap map,MapDraft next){Save(memory.With(next with{Preset=map.PresetName}));return Draft(map);}
    /// <summary>Null when the store no longer has what the pilot reviewed, because another copy of the console changed the setup, the panel or the choice between two controllers. Otherwise nobody changes it until the answer is disposed.</summary>
    public IDisposable? HoldIfStill(ControlMap map,string setup,MapDraft draft,IReadOnlyList<PanelUse> panel)
    {
        var held=store.Hold();var same=false;
        // Everything the draft on the page depends on comes from this one reading.
        try{store.ReloadButtons();memory=store.Hotas;same=Setup(map).Id==setup&&Draft(map).Changes.Equals(draft.Changes)&&Panel().SequenceEqual(panel);return same?held:null;}
        finally{if(!same)held.Dispose();}
    }
    public HotasSetup Setup(ControlMap map)=>memory.Setup(map.PresetName);
    public IReadOnlyList<HotasSetup> Setups(ControlMap map)=>memory.Of(map.PresetName);
    public IReadOnlyList<HotasSetup> Removed(ControlMap map)=>memory.Removed(map.PresetName);
    public IReadOnlyList<HotasVersion> Versions(string setup)=>store.HotasVersions(setup);
    public bool Owns(string file)=>memory.Setups.Any(x=>file.StartsWith("history/"+x.Id,StringComparison.OrdinalIgnoreCase));
    public int DamagedVersions=>store.Unreadable.Count(Owns);
    public void UseSetup(string id)=>Save(memory.Use(id));
    public void RemoveSetup(string id)=>Write(()=>store.RemoveSetup(memory,id));
    public void BringBackSetup(string id)=>Write(()=>store.BringBackSetup(memory,id));
    public void RestoreVersion(string id,int number,bool unproven)=>Write(()=>store.RestoreVersion(memory,id,number,unproven));
    public void ForkVersion(string id,int number,string name,bool unproven)=>Write(()=>store.ForkVersion(memory,id,number,name,unproven));
    public void KeepVersion(ControlMap map,string name,VersionOrigin origin){if(Setup(map).Id.Length==0)KeepStored(map,Stored(map));Write(()=>store.KeepVersion(memory,Setup(map).Id,name,origin));}
    /// <summary>The one the pilot picked of this model, whether the preset still has it or not.</summary>
    public DeviceKey? PickOf(string model)=>memory.Picked.GetValueOrDefault(model);
    public IReadOnlyList<PlacedInput> Placed=>memory.Placed;
    /// <summary>The page shows this one from now on, and the plan for its model goes to it. A pick for the other X52 model stays.</summary>
    public void Pick(DeviceUse use)=>Save(memory with{Picked=memory.Picked.Where(x=>x.Key!=use.InputDeviceId).Append(new(use.InputDeviceId!,use.Key)).ToDictionary(x=>x.Key,x=>x.Value),X52Model=InputDevices.Find(use.InputDeviceId!) is {} model&&Family(model)==DeviceFamily.X52?model.Id:memory.X52Model});
    public void PickModel(InputDevice model)=>Save(memory with{X52Model=model.Id});
    public void PlaceInput(InputDevice device,string token,string input)=>Save(memory.With(new PlacedInput(device.Id,token,input)));
}
