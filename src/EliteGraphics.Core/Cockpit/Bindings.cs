using System.Security;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace EliteGraphics.Core.Cockpit;

public enum ReadState { Ready, Missing, Ambiguous, Unreadable }

public sealed record BindingKey(string Device,int? DeviceIndex,string Key)
{
    internal bool IsKeyboard=>Device=="Keyboard";
    internal int? JoystickButton=>!IsKeyboard&&Key.StartsWith("Joy_",StringComparison.Ordinal)&&int.TryParse(Key.AsSpan(4),System.Globalization.NumberStyles.None,null,out var number)?number:null;
    // Elite's device list names 1234:BEAD vJoy. The raw ID is how it writes a controller it cannot name.
    internal bool IsVJoy=>Device.Equals("vJoy",StringComparison.OrdinalIgnoreCase)||Device.Equals("1234BEAD",StringComparison.OrdinalIgnoreCase);
    internal bool IsOn(int vJoyDevice)=>IsVJoy&&(DeviceIndex==null||DeviceIndex==vJoyDevice);
}

/// <summary>Hold: Elite acts on this slot only after a long press.</summary>
public sealed record BindingSlot(string Device,int? DeviceIndex,string Key,IReadOnlyList<BindingKey> Modifiers,bool Hold=false)
{
    public IReadOnlyList<BindingKey> Modifiers{get;init=>field=Ordered(value);}=Ordered(Modifiers);
    static ValueList<BindingKey> Ordered(IEnumerable<BindingKey>? keys)=>ValueList<BindingKey>.Of((keys??[]).OrderBy(x=>x.Device,StringComparer.Ordinal).ThenBy(x=>x.Key,StringComparer.Ordinal));
    internal BindingKey Main=>new(Device,DeviceIndex,Key);
    [JsonIgnore] public bool IsEmpty=>Key.Length==0||Device.Length==0||Device=="{NoDevice}";
    [JsonIgnore] public bool IsKeyboard=>!IsEmpty&&Main.IsKeyboard;
    [JsonIgnore] public KeyChord? Chord=>IsKeyboard&&Modifiers.All(x=>x.IsKeyboard)?new(Key,Modifiers.Select(x=>x.Key).ToArray()):null;
    [JsonIgnore] public int? JoystickButton=>IsEmpty?null:Main.JoystickButton;
    [JsonIgnore] public string Label=>IsEmpty?"":Chord?.Label??string.Join("+",Modifiers.Append(Main).Select(x=>x.IsKeyboard?EliteKeys.Label(x.Key):x.Device+" "+EliteKeys.Label(x.Key)));
}

public sealed record BindingsSnapshot
{
    public ReadState State{get;init;}=ReadState.Missing;
    /// <summary>The file, preset or action the state is about. A name, never a sentence.</summary>
    public string Detail{get;init;}="";
    public string PresetName{get;init;}="";
    public string File{get;init;}="";
    /// <summary>Of the preset file, and of the general preset when Elite uses another one.</summary>
    public string Fingerprint{get;init;}="";
    internal string FileHash{get;init;}="";
    public bool Editable{get;init;}
    /// <summary>Elite uses another preset for general, vehicle or on foot controls. Actions never come from it.</summary>
    public bool OtherPresetsInUse{get;init;}
    /// <summary>Not Ready: Elite takes its general controls from another preset, which could not be read.</summary>
    public ReadState GeneralState{get;init;}=ReadState.Ready;
    /// <summary>What another general preset adds. Only for finding keys and buttons that are taken.</summary>
    public IReadOnlyList<GameAction> GeneralActions{get;init=>field=ValueList<GameAction>.Of(value);}=ValueList<GameAction>.Of([]);
    internal IEnumerable<GameAction> All=>Actions.Concat(GeneralActions);
    public IReadOnlyList<GameAction> Actions{get;init=>field=ValueList<GameAction>.Of(value);}=ValueList<GameAction>.Of([]);
}

/// <summary>Reads the ship preset Elite is set to use. Never writes, and reports a problem as a state.</summary>
public sealed partial class BindingsReader(string bindingsFolder,string gameFolder)
{
    const int sizeLimit=4_000_000,depthLimit=32;
    sealed record Candidate(string Path,bool NamesAgree,Version Version,byte[] Bytes,XElement? Root);

    [GeneratedRegex(@"\A(?<name>.+)\.(?<major>[0-9]{1,6})\.(?<minor>[0-9]{1,6})\z",RegexOptions.CultureInvariant)]
    private static partial Regex Versioned();

    public BindingsSnapshot Read()
    {
        var start=StartFile(bindingsFolder);
        if(start==null)return No(ReadState.Missing,"StartPreset.4.start");
        string[] lines;
        try{lines=StartLines(bindingsFolder);}
        catch(Exception ex) when(CannotRead(ex)){return No(ReadState.Unreadable,start);}
        if(lines.Length==0)return No(ReadState.Unreadable,start);
        // Four lines are general, ship, vehicle and on foot.
        var ship=lines.Length==4?lines[1]:lines.Distinct().Count()==1?lines[0]:"";
        if(ship.Length==0)return No(ReadState.Ambiguous,start);

        try
        {
            var read=Preset(ship) with{OtherPresetsInUse=lines.Any(x=>!Same(x,ship))};
            if(read.State!=ReadState.Ready||Same(lines[0],ship))return read;
            BindingsSnapshot general;
            try{general=lines[0].Length==0?No(ReadState.Ambiguous,start):Preset(lines[0]);}catch(Exception ex) when(CannotRead(ex)){general=No(ReadState.Unreadable,lines[0]);}
            // Which tab an unclassified action belongs to is unknown, so those count from both presets.
            return read with{GeneralState=general.State,GeneralActions=general.Actions.Where(x=>x.Context is ActionContext.General or ActionContext.Other).ToArray(),
                Fingerprint=FileSet.Hash(System.Text.Encoding.UTF8.GetBytes(read.FileHash+general.State+general.FileHash))};
        }
        catch(Exception ex) when(CannotRead(ex)){return No(ReadState.Unreadable,ship,ship);}
    }
    BindingsSnapshot Preset(string name)=>Choose(Candidates(bindingsFolder,name),gameFolder.Length>0?Candidates(Path.Combine(gameFolder,"ControlSchemes"),name):[],name);

    static string? StartFile(string folder)=>new[]{"StartPreset.4.start","StartPreset.start"}.FirstOrDefault(x=>folder.Length>0&&File.Exists(Path.Combine(folder,x)));
    /// <summary>The preset names Elite starts with. Empty when there is no start file.</summary>
    internal static string[] StartLines(string folder)=>StartFile(folder) is {} start?Lines(ReadBytes(Path.Combine(folder,start))):[];

    static BindingsSnapshot Choose(List<Candidate> own,List<Candidate> stock,string ship)
    {
        var all=own.Concat(stock).ToArray();
        if(all.Length==0)return No(ReadState.Missing,ship,ship);
        BindingsSnapshot Unclear(IEnumerable<Candidate> files)=>No(ReadState.Ambiguous,string.Join(", ",files.Select(x=>Path.GetFileName(x.Path)).Order(StringComparer.Ordinal)),ship);
        if(all.Any(x=>!x.NamesAgree))return Unclear(all.Where(x=>!x.NamesAgree));
        if(own.Count>0&&stock.Count>0)return Unclear(all);
        var newest=all.Where(x=>x.Version==all.Max(y=>y.Version)).ToArray();
        if(newest.Length>1)return Unclear(newest);
        var chosen=newest[0];
        if(chosen.Root==null)return No(ReadState.Unreadable,Path.GetFileName(chosen.Path),ship);
        var (actions,repeated)=Actions(chosen.Root);
        if(repeated!=null)return No(ReadState.Ambiguous,repeated,ship);
        return new(){State=ReadState.Ready,PresetName=ship,File=chosen.Path,Fingerprint=FileSet.Hash(chosen.Bytes),FileHash=FileSet.Hash(chosen.Bytes),Editable=own.Count>0,Actions=actions};
    }
    static (GameAction[] Actions,string? Repeated) Actions(XElement root)
    {
        var pairs=root.Elements().Where(x=>x.Element("Primary")!=null&&x.Element("Secondary")!=null).ToArray();
        var repeated=pairs.GroupBy(x=>x.Name.LocalName).FirstOrDefault(x=>x.Count()>1||x.Single().Elements("Primary").Count()>1||x.Single().Elements("Secondary").Count()>1);
        return (pairs.Select(Action).ToArray(),repeated?.Key);
    }
    /// <summary>What the app would read if Elite used this preset in place of the active one.</summary>
    internal static BindingsSnapshot InPlaceOf(BindingsSnapshot active,byte[] preset)=>ReadXml(preset) is {} root&&Actions(root) is{Repeated:null} read?active with{Actions=read.Actions}:throw new InvalidDataException("The prepared preset cannot be read back.");

    static List<Candidate> Candidates(string folder,string ship)
    {
        var found=new List<Candidate>();
        if(!Directory.Exists(folder))return found;
        foreach(var path in Directory.EnumerateFiles(folder).Where(x=>x.EndsWith(".binds",StringComparison.OrdinalIgnoreCase)))
        {
            var (stem,name,version)=NameOf(path);
            byte[] bytes=[];XElement? root=null;
            // A flight reads this folder often, so presets of other names are parsed no further than their root.
            try{bytes=ReadBytes(path);if(Same(name,ship)||Same(stem,ship)||Same(PresetOf(bytes)??"",ship))root=ReadXml(bytes);else continue;}catch(Exception ex) when(CannotRead(ex)){}
            var preset=root?.Name=="Root"?root.Attribute("PresetName")?.Value:null;
            if(preset==null)
            {
                if(Same(name,ship)||Same(stem,ship))found.Add(new(path,true,version??new(0,0),bytes,null));
                continue;
            }
            var agrees=Same(preset,name)||Same(preset,stem);
            if(Same(preset,ship)||!agrees&&(Same(name,ship)||Same(stem,ship)))found.Add(new(path,agrees,Same(preset,name)&&version!=null?version:Written(root!),bytes,root));
        }
        return found;
    }

    internal static (string Stem,string Name,Version? Version) NameOf(string path)
    {
        var stem=Path.GetFileNameWithoutExtension(path);var match=Versioned().Match(stem);
        return match.Success?(stem,match.Groups["name"].Value,new(int.Parse(match.Groups["major"].Value),int.Parse(match.Groups["minor"].Value))):(stem,stem,null);
    }
    static readonly XmlReaderSettings safe=new(){DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=sizeLimit};
    internal static string? PresetOf(byte[] bytes)
    {
        using var reader=XmlReader.Create(new MemoryStream(bytes),safe);
        return reader.MoveToContent()==XmlNodeType.Element?reader.GetAttribute("PresetName"):null;
    }

    /// <summary>An unversioned file is the oldest kind.</summary>
    internal static Version Written(XElement root)=>int.TryParse(root.Attribute("MajorVersion")?.Value,out var major)&&int.TryParse(root.Attribute("MinorVersion")?.Value,out var minor)&&major>=0&&minor>=0?new(major,minor):new(0,0);

    static GameAction Action(XElement element)=>ActionCatalogue.Describe(element.Name.LocalName) with
    {
        InBindings=true,Primary=Slot(element.Element("Primary")!),Secondary=Slot(element.Element("Secondary")!),
        ToggleOn=element.Element("ToggleOn")?.Attribute("Value")?.Value switch{"1"=>true,"0"=>false,_=>null}
    };
    internal static BindingSlot Slot(XElement slot){var key=Key(slot);return new(key.Device,key.DeviceIndex,key.Key,slot.Elements("Modifier").Select(Key).ToArray(),slot.Attribute("Hold")?.Value=="1");}
    static BindingKey Key(XElement x)=>new(x.Attribute("Device")?.Value??"",int.TryParse(x.Attribute("DeviceIndex")?.Value,out var index)?index:null,x.Attribute("Key")?.Value??"");

    internal static bool Same(string a,string b)=>a.Equals(b,StringComparison.OrdinalIgnoreCase);
    static BindingsSnapshot No(ReadState state,string detail,string preset="")=>new(){State=state,Detail=detail,PresetName=preset};
    internal static bool CannotRead(Exception ex)=>ex is IOException or UnauthorizedAccessException or SecurityException or XmlException or InvalidDataException or ArgumentException or NotSupportedException;
    static string[] Lines(byte[] bytes)
    {
        using var reader=new StreamReader(new MemoryStream(bytes));
        var lines=reader.ReadToEnd().Split('\n').Select(x=>x.Trim()).ToList();
        while(lines.Count>0&&lines[^1].Length==0)lines.RemoveAt(lines.Count-1);
        return [..lines];
    }
    internal static XElement? ReadXml(byte[] bytes)
    {
        // Building a deeply nested document takes quadratic time and would hang the app. Elite nests three levels.
        using var reader=XmlReader.Create(new MemoryStream(bytes),safe);
        while(reader.Read())if(reader.Depth>depthLimit)throw new InvalidDataException("Unexpectedly nested bindings file.");
        return XmlIO.Read(bytes).Root;
    }
    internal static byte[] ReadBytes(string path)
    {
        // Elite may have the file open, so share everything.
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        if(stream.Length>sizeLimit)throw new InvalidDataException("Unexpectedly large bindings file.");
        var bytes=new byte[stream.Length];stream.ReadExactly(bytes);return bytes;
    }
}
