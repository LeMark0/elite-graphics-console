using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>What the pilot reads about sticks, throttles and the actions on them. The core gives facts, the words live here.</summary>
internal static class InputWords
{
    public static string Mode(GameMode mode)=>mode switch
    {
        GameMode.Always=>"Anywhere",GameMode.Ship=>"In the ship",GameMode.Landing=>"Ship, gear down",GameMode.FlightAssistOff=>"Ship, flight assist off",GameMode.HeadLook=>"Head look",GameMode.Menu=>"Menus and panels",
        GameMode.Map=>"Maps",GameMode.FullSpectrumScan=>"Full spectrum scan",GameMode.SurfaceScan=>"Surface scan",GameMode.MultiCrew=>"Multi-crew",GameMode.Srv=>"In the SRV",GameMode.SrvTurret=>"SRV turret",
        GameMode.OnFoot=>"On foot",GameMode.OnFootWheel=>"On foot, item wheel",GameMode.Camera=>"Camera",GameMode.Placement=>"Construction",GameMode.Store=>"Ship stores",_=>"Mode not known"
    };
    /// <summary>A title taken from Elite’s own ID still carries its plumbing: “Roll axis raw”, “Up thrust button”, “Buggy primary fire”. The mode stands beside it anyway.</summary>
    public static string Title(string title)
    {
        foreach(var tail in new[]{" raw"," axis"," button"," input"})if(title.EndsWith(tail,StringComparison.Ordinal)&&title.Length>tail.Length+2)title=title[..^tail.Length];
        foreach(var head in new[]{"Toggle ","Buggy ","Humanoid "})if(title.StartsWith(head,StringComparison.Ordinal)&&title.Length>head.Length+2)title=char.ToUpperInvariant(title[head.Length])+title[(head.Length+1)..];
        return title;
    }
    public static string Section(EliteSection section)=>section switch{EliteSection.General=>"general",EliteSection.Ship=>"ship",EliteSection.Srv=>"SRV",_=>"on foot"};
    public static string Slot(SlotKind slot)=>slot switch{SlotKind.Primary=>"Primary",SlotKind.Secondary=>"Secondary",_=>"Axis"};

    /// <summary>An axis can also work as two buttons, one for each way. This is the axis both belong to.</summary>
    public static string Whole(string token)=>token[Way(token).Length..];
    public static string Way(string token)=>token.StartsWith("Pos_",StringComparison.Ordinal)||token.StartsWith("Neg_",StringComparison.Ordinal)?token[..4]:"";
    public static bool IsAxis(string token)=>Way(token).Length==0&&token.EndsWith("Axis",StringComparison.Ordinal);
    /// <summary>Elite's word for an input, as a pilot would say it.</summary>
    public static string Token(string token)
    {
        if(Way(token) is {Length:>0} way)return Token(Whole(token))+(way=="Pos_"?" +":" −");
        if(token.StartsWith("Joy_POV",StringComparison.Ordinal)&&token.Length>8)return "POV "+token[7]+" "+token[8..].ToLowerInvariant();
        if(token.StartsWith("Joy_",StringComparison.Ordinal)&&token.EndsWith("Axis",StringComparison.Ordinal))return token[4..^4]+" axis";
        return token.StartsWith("Joy_",StringComparison.Ordinal)?"JOY "+token[4..]:token.Replace('_',' ');
    }
    /// <summary>A control on a device this console draws, by its name. Anything else keeps Elite's own words, and no index is ever filled in.</summary>
    public static string Input(string device,int? index,string token,Func<string,string,(InputDevice Model,DeviceInput? Input)?> known)
    {
        if(known(device,token) is var (model,input))
        {
            var half=Way(token) switch{"Pos_"=>" +","Neg_"=>" −",_=>""};
            return Part(model,input)+" "+(input==null?Token(token):input.Label+half)+(Which(device,index) is {Length:>0} which?$" ({which})":"");
        }
        return Token(token)+" · "+device+(index is {} number?$" (no. {number})":"");
    }
    /// <summary>Which controller of a model: its number, and the ID in place of a name when the preset has only that. Two with one number differ in the ID alone. Empty when the preset says neither.</summary>
    public static string Which(string device,int? index)=>string.Join(", ",new[]{index is {} at?$"no. {at}":"",device.Length==8&&device.All(char.IsAsciiHexDigit)?device.ToUpperInvariant():""}.Where(x=>x.Length>0));
    /// <summary>An X52 is one device to Elite, but two things on a desk. A signal without a control belongs to neither.</summary>
    public static string Part(InputDevice model,DeviceInput? input)=>model.Id==InputDevices.X56Stick.Id||input is not {Drawn:true}?model.Name:model.Name+(input.Part==DevicePart.Stick?" stick":" throttle");
    public static string Binding(BindingSlot? slot,Func<string,string,(InputDevice Model,DeviceInput? Input)?> known)
    {
        if(slot is not {IsEmpty:false})return "Nothing";
        if(slot.Chord!=null)return "Key "+slot.Label;
        string One(string device,int? index,string key)=>device=="Keyboard"?"Key "+new BindingSlot(device,null,key,[]).Label:Input(device,index,key,known);
        var main=One(slot.Device,slot.DeviceIndex,slot.Key);
        return (slot.Modifiers.Count==0?main:main+" while holding "+string.Join(" and ",slot.Modifiers.Select(x=>One(x.Device,x.DeviceIndex,x.Key))))+(slot.Hold?", long press":"");
    }
    public static bool IsVJoy(string device)=>device.Equals("vJoy",StringComparison.OrdinalIgnoreCase)||device.Equals("1234BEAD",StringComparison.OrdinalIgnoreCase);
    public static string Map(ControlMap map)=>map.State switch
    {
        ReadState.Missing=>"Elite’s bindings were not found. Check the game folders in Paths.",
        ReadState.Ambiguous=>"The console cannot tell which Elite preset is active, so it changes nothing.",
        ReadState.Unreadable=>"Elite’s bindings could not be read, so nothing can be changed.",
        _=>map.Editable?"":"This is one of Elite’s own presets. Save it under a new name in Elite once, then change it here."
    };
}
