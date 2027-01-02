using System.Globalization;
using System.Text.Json.Serialization;
using System.Xml.Linq;

namespace EliteGraphics.Core.Cockpit;

[JsonConverter(typeof(JsonStringEnumConverter<SlotKind>))]
public enum SlotKind { Primary, Secondary, Axis }
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SlotId(string ActionId,SlotKind Slot);

/// <summary>One action with what the preset binds to it. A slot the preset leaves out is null, a free one IsEmpty. Section null: nobody has shown which line of the start file gives it, so it is read from the preset shown.</summary>
public sealed record MapAction
{
    public string Id{get;init;}="";
    public string Title{get;init;}="";
    public IReadOnlyList<string> Aliases{get;init=>field=ValueList<string>.Of(value);}=ValueList<string>.Of([]);
    public GameMode Mode{get;init;}=GameMode.Unknown;
    public EliteSection? Section{get;init;}
    public bool IsAxis{get;init;}
    public BindingSlot? Primary{get;init;}
    public BindingSlot? Secondary{get;init;}
    public BindingSlot? Axis{get;init;}
    public bool? Inverted{get;init;}
    public double? Deadzone{get;init;}
    public bool? ToggleOn{get;init;}
    /// <summary>The preset Elite takes this action from.</summary>
    public string Preset{get;init;}="";
    /// <summary>False for an action of another or a stock preset, and for one that is written twice or lacks a slot.</summary>
    public bool Editable{get;init;}
    /// <summary>The preset has the action or one of its slots twice. Only the first is shown.</summary>
    internal bool Repeated{get;init;}

    public BindingSlot? Slot(SlotKind kind)=>kind switch{SlotKind.Primary=>Primary,SlotKind.Secondary=>Secondary,_=>Axis};
    internal MapAction Put(SlotKind kind,BindingSlot slot)=>kind switch{SlotKind.Primary=>this with{Primary=slot},SlotKind.Secondary=>this with{Secondary=slot},_=>this with{Axis=slot}};
    internal IReadOnlyList<SlotKind> Kinds=>IsAxis?[SlotKind.Axis]:[SlotKind.Primary,SlotKind.Secondary];
    internal IEnumerable<(SlotKind Kind,BindingSlot Slot)> Bound=>Kinds.Where(x=>Slot(x) is{IsEmpty:false}).Select(x=>(x,Slot(x)!));
}

/// <summary>A preset the start file names, or the one shown, with the sections Elite takes from it.</summary>
public sealed record PresetUse(string Name,IReadOnlyList<EliteSection> Sections,ReadState State)
{
    public IReadOnlyList<EliteSection> Sections{get;init=>field=ValueList<EliteSection>.Of(value);}=ValueList<EliteSection>.Of(Sections);
}

/// <summary>What Elite uses: each section's actions from that section's preset. Only those of PresetName can be edited. Devices covers the whole file of PresetName, also the parts Elite takes from another preset.</summary>
public sealed record ControlMap
{
    public ReadState State{get;init;}=ReadState.Missing;
    /// <summary>The file, preset or action the state is about.</summary>
    public string Detail{get;init;}="";
    public string PresetName{get;init;}="";
    public string File{get;init;}="";
    /// <summary>Of every preset file behind this map.</summary>
    public string Fingerprint{get;init;}="";
    public bool Editable{get;init;}
    public IReadOnlyList<PresetUse> Presets{get;init=>field=ValueList<PresetUse>.Of(value);}=ValueList<PresetUse>.Of([]);
    public IReadOnlyList<MapAction> Actions{get;init=>field=ValueList<MapAction>.Of(value);}=ValueList<MapAction>.Of([]);
    public IReadOnlyList<DeviceUse> Devices{get;init=>field=ValueList<DeviceUse>.Of(value);}=ValueList<DeviceUse>.Of([]);
    public MapAction? Action(string id)=>Actions.FirstOrDefault(x=>x.Id==id);
    /// <summary>The sections whose preset is missing, damaged or not clear, or has an action of theirs twice. What Elite has there is unknown, so a clash with it cannot be seen and no copy is written. Editing and keeping a draft is still fine.</summary>
    public IReadOnlyList<EliteSection> NotRead=>ValueList<EliteSection>.Of(Presets.Where(x=>x.State!=ReadState.Ready).SelectMany(x=>x.Sections).Concat(Actions.Where(x=>x.Repeated).SelectMany(x=>x.Section is {} one?[one]:Presets.Where(y=>BindingsReader.Same(y.Name,x.Preset)).SelectMany(y=>y.Sections))).Distinct().Order());

    internal string FileHash{get;init;}="";
    /// <summary>The start file names the preset shown.</summary>
    public bool InUse{get;init;}
    /// <summary>The names in Elite's device list. Null when it could not be read.</summary>
    internal IReadOnlyDictionary<string,string>? Listed{get;init;}
    /// <summary>The same files as a flight reads them, for the panel's own questions.</summary>
    internal BindingsSnapshot Flight{get;init;}=new();
    internal bool Gives(EliteSection section)=>Presets.Any(x=>BindingsReader.Same(x.Name,PresetName)&&x.Sections.Contains(section));
    /// <summary>The same with other slots. Flight takes its ship actions from one preset and its general ones from another.</summary>
    internal BindingsSnapshot FlightWith(IEnumerable<SlotChange> changes)
    {
        var all=changes.ToLookup(x=>x.Id.ActionId);
        GameAction[] Changed(IReadOnlyList<GameAction> actions)=>[..actions.Select(x=>all[x.Id].Aggregate(x,(action,change)=>change.Id.Slot==SlotKind.Primary?action with{Primary=change.After}:action with{Secondary=change.After}))];
        return Flight with{Actions=Gives(EliteSection.Ship)?Changed(Flight.Actions):Flight.Actions,GeneralActions=Gives(EliteSection.General)?Changed(Flight.GeneralActions):Flight.GeneralActions};
    }
}

public sealed partial class BindingsReader
{
    static readonly EliteSection[] sections=[EliteSection.General,EliteSection.Ship,EliteSection.Srv,EliteSection.OnFoot];

    /// <summary>Everything the presets bind, for every device. Null reads the ship line's preset. A preset the start file does not name is shown as if all four lines did. Never writes, and reports a problem as a state.</summary>
    public ControlMap ReadMap(string? preset=null)
    {
        static ControlMap No(ReadState state,string detail,string name="")=>new(){State=state,Detail=detail,PresetName=name};
        try
        {
            var (state,start,lines)=Selected();
            if(state!=ReadState.Ready&&(preset==null||state!=ReadState.Ambiguous||lines.Length==0))return No(state,start,preset??"");
            var name=preset??lines[1];
            if(name.Length==0)return No(ReadState.Missing,name);
            var used=lines.Any(x=>Same(x,name));if(!used)lines=[name,name,name,name];
            var read=new Dictionary<string,Choice>(StringComparer.OrdinalIgnoreCase);
            Choice Once(string x)
            {
                if(read.TryGetValue(x,out var known))return known;
                try{return read[x]=x.Length==0?new(ReadState.Ambiguous,start):Choose(x);}catch(Exception ex) when(CannotRead(ex)){return read[x]=new(ReadState.Unreadable,x);}
            }
            var shown=Once(name);
            var uses=lines.Distinct(StringComparer.OrdinalIgnoreCase).Select(x=>new PresetUse(x,sections.Where((_,i)=>Same(lines[i],x)).ToArray(),Once(x).State)).ToArray();
            if(shown.File is not{Root:{} root} file)return No(shown.State,shown.Detail,name) with{Presets=uses};
            var print=string.Join('\n',uses.Select(x=>x.State+" "+(Once(x.Name).File is {} one?FileSet.Hash(one.Bytes):"")));
            return new()
            {
                State=ReadState.Ready,PresetName=name,File=file.Path,Editable=shown.Own,Presets=uses,Devices=Uses(root),Listed=InputDevices.Listed(gameFolder),InUse=used,FileHash=FileSet.Hash(file.Bytes),
                Fingerprint=uses.Length==1?FileSet.Hash(file.Bytes):FileSet.Hash(System.Text.Encoding.UTF8.GetBytes(print)),
                Flight=lines[1].Length==0?new():Read(lines,start,Once),
                Actions=uses.SelectMany(use=>Once(use.Name).File?.Root is not {} from?[]:MapActions(from,use.Name,shown.Own&&Same(use.Name,name)).Where(x=>x.Section is {} section?use.Sections.Contains(section):Same(use.Name,name))).ToArray()
            };
        }
        catch(Exception ex) when(CannotRead(ex)){return No(ReadState.Unreadable,preset??"",preset??"");}
    }

    /// <summary>The map as it would be read if this preset stood in place of the one shown.</summary>
    internal static ControlMap InPlaceOf(ControlMap map,byte[] preset)
    {
        var root=ReadXml(preset)??throw new InvalidDataException("The prepared preset cannot be read back.");var flight=map.Flight;
        if(flight.State==ReadState.Ready&&map.Gives(EliteSection.Ship))flight=InPlaceOf(flight,preset);
        else if(flight.State==ReadState.Ready&&map.Gives(EliteSection.General))flight=flight with{GeneralActions=General(Actions(root).Actions)};
        var mine=MapActions(root,map.PresetName,map.Editable).Where(x=>x.Section is not {} section||map.Gives(section)).ToDictionary(x=>x.Id);
        return map with{Devices=Uses(root),Flight=flight,Actions=map.Actions.Select(x=>!Same(x.Preset,map.PresetName)?x:mine.GetValueOrDefault(x.Id)??throw new InvalidDataException("An action is missing from the prepared preset.")).ToArray()};
    }

    /// <summary>Told apart by shape, as names say nothing: two slots for buttons, or one binding for an axis.</summary>
    static IEnumerable<MapAction> MapActions(XElement root,string preset,bool editable)
    {
        static BindingSlot? One(XElement x,string name)=>x.Element(name) is {} slot?Slot(slot) is{IsEmpty:false} bound?bound:BindingSlot.Empty:null;
        static string? Value(XElement x,string name)=>x.Element(name)?.Attribute("Value")?.Value;
        static bool? Switch(string? value)=>value switch{"1"=>true,"0"=>false,_=>null};
        foreach(var same in root.Elements().Where(x=>x.Elements().Any(y=>y.Name.LocalName is "Primary" or "Secondary" or "Binding")).GroupBy(x=>x.Name.LocalName))
        {
            var x=same.First();var (primaries,secondaries,bindings)=(x.Elements("Primary").Count(),x.Elements("Secondary").Count(),x.Elements("Binding").Count());
            var axis=primaries+secondaries==0;var whole=axis?bindings==1:primaries==1&&secondaries==1&&bindings==0;
            var (mode,section)=GameModes.Of(same.Key);var known=ActionCatalogue.Describe(same.Key);
            yield return new()
            {
                Id=same.Key,Title=known.Title,Aliases=known.Aliases,Mode=mode,Section=section,IsAxis=axis,Preset=preset,Editable=editable&&whole&&same.Count()==1,Repeated=same.Count()>1||primaries>1||secondaries>1||bindings>1||!axis&&bindings>0,
                Primary=axis?null:One(x,"Primary"),Secondary=axis?null:One(x,"Secondary"),Axis=axis?One(x,"Binding"):null,
                Inverted=Switch(Value(x,"Inverted")),ToggleOn=Switch(Value(x,"ToggleOn")),
                Deadzone=double.TryParse(Value(x,"Deadzone"),NumberStyles.Float,CultureInfo.InvariantCulture,out var zone)&&double.IsFinite(zone)?zone:null
            };
        }
    }

    /// <summary>From the file's own elements, so a device also counts where Elite does not use this preset now.</summary>
    static DeviceUse[] Uses(XElement root)
    {
        var slots=root.Elements().SelectMany(x=>x.Elements()).Where(x=>x.Name.LocalName is "Primary" or "Secondary" or "Binding").Select(Slot).Where(x=>!x.IsEmpty)
            .SelectMany((slot,number)=>slot.Modifiers.Append(slot.Main).Select(key=>(Number:number,Key:key))).Where(x=>x.Key.Device.Length>0&&x.Key.Device is not("Keyboard" or "Mouse" or "{NoDevice}"));
        return [..slots.GroupBy(x=>new DeviceKey(x.Key.Device,x.Key.DeviceIndex)).OrderBy(x=>x.Key.Device,StringComparer.Ordinal).ThenBy(x=>x.Key.Index)
            .Select(x=>new DeviceUse(x.Key,InputDevices.Named(x.Key.Device)?.Id,x.Select(y=>y.Key.Key).Distinct().Count(),x.Select(y=>y.Number).Distinct().Count()))];
    }
}
