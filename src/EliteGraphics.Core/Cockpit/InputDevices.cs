using System.Text.Json.Serialization;

namespace EliteGraphics.Core.Cockpit;

/// <summary>Hat and Wheel: one direction or step.</summary>
public enum DevicePart { Main, Stick }
public enum InputKind { Button, Hat, Axis, Wheel, Mode }
/// <summary>Known: two public sources agree on the number. Confirmed: the pilot said so.</summary>
public enum Certainty { Known, Confirmed, Unsure }
/// <summary>Token is Elite's own word, such as Joy_7, Joy_POV1Up or Joy_RYAxis. Empty when the pilot moved it to another control. Drawn: it can be seen on the drawing of its part. False for a second signal of another control, for what no source places on the device, and for a token without a control.</summary>
public sealed record DeviceInput(string Id,string Label,string Group,InputKind Kind,string Token,Certainty Certainty,bool Drawn,string Place,DevicePart Part=DevicePart.Main);
/// <summary>The pilot's own word that this token is that control.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PlacedInput(string DeviceId,string Token,string InputId);

/// <summary>A controller that talks to Elite directly. EliteNames: the name in Elite's device list, then vendor and product ID, which Elite writes for a device its list does not have.</summary>
public sealed record InputDevice(string Id,string Name,string Product,IReadOnlyList<string> EliteNames,IReadOnlyList<DeviceInput> Inputs)
{
    public IReadOnlyList<string> EliteNames{get;init=>field=ValueList<string>.Of(value);}=ValueList<string>.Of(EliteNames);
    public IReadOnlyList<DeviceInput> Inputs{get;init=>field=ValueList<DeviceInput>.Of(value);}=ValueList<DeviceInput>.Of(Inputs);
    public DeviceInput? Input(string id)=>Inputs.FirstOrDefault(x=>x.Id==id);
    public DeviceInput? ByToken(string token)=>token.Length==0?null:Inputs.FirstOrDefault(x=>x.Token==token);
}

/// <summary>Index null: the preset gives none. It is never filled in.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DeviceKey(string Device,int? Index)
{
    // XML has no place for this character, written or escaped, so no preset can have such a name.
    const string planned="\u0001planned:";
    /// <summary>Stands for a model whose name in Elite is not known yet. It is kept in drafts and never written into a preset.</summary>
    public static DeviceKey Planned(string modelId)=>InputDevices.Find(modelId) is {} model?new(planned+model.Id,null):throw new ArgumentException("There is no such model.");
    [JsonIgnore] public bool IsPlanned=>Marked(Device);
    /// <summary>The model it stands for. Null for a name from Elite, and for a model this version does not have.</summary>
    [JsonIgnore] public string? PlannedId=>IdOf(Device) is {} id&&Index==null?id:null;
    internal static bool Marked(string? name)=>name?.StartsWith(planned,StringComparison.Ordinal)==true;
    internal static string? IdOf(string name)=>Marked(name)?InputDevices.Find(name[planned.Length..])?.Id:null;
}
/// <summary>A controller the preset names, with how many of its inputs and slots it uses.</summary>
public sealed record DeviceUse(DeviceKey Key,string? InputDeviceId,int Inputs,int Slots);

public enum DeviceMatch { One, None, Several }
/// <summary>Assumed: the preset does not have this device yet. Its name comes from Elite's own device list or from the draft, or is Planned. Key is null when nothing settles it.</summary>
public sealed record DeviceChoice(DeviceMatch Match,DeviceKey? Key,bool Assumed,IReadOnlyList<DeviceUse> Candidates)
{
    /// <summary>Nothing names the device yet, so Key only stands for its model.</summary>
    public bool Planned=>Key?.IsPlanned==true;
    public IReadOnlyList<DeviceUse> Candidates{get;init=>field=ValueList<DeviceUse>.Of(value);}=ValueList<DeviceUse>.Of(Candidates);
}

/// <summary>Elite's words for inputs. It numbers buttons from 1. Pos_ and Neg_ are the two directions of an axis, used like buttons.</summary>
static class Tokens
{
    public static string Direction(string token)=>token.StartsWith("Pos_",StringComparison.Ordinal)||token.StartsWith("Neg_",StringComparison.Ordinal)?token[..4]:"";
    public static string Base(string token)=>token[Direction(token).Length..];
    public static bool IsAxis(string token)=>Direction(token).Length==0&&token.EndsWith("Axis",StringComparison.Ordinal);
    /// <summary>One movement can give both: the same input, or an axis and one of its directions.</summary>
    public static bool Meet(string a,string b)=>a==b||Base(a)==Base(b)&&(Direction(a).Length==0||Direction(b).Length==0);
    /// <summary>Stands in a planned key for a control whose signal nobody knows. Elite has no such word.</summary>
    public static string Lost(DeviceInput input)=>"?"+input.Id+(input.Kind==InputKind.Axis?"Axis":"");
    /// <summary>The ID of that control.</summary>
    public static string? Lost(string token)=>Base(token) is ['?',..var id]?IsAxis(id)?id[..^4]:id:null;
}

public static class InputDevices
{
    static readonly string[] clock=["UP","RIGHT","DOWN","LEFT"];
    static IEnumerable<DeviceInput> Hat(string id,string label,string group,string place,Func<int,string> token,Certainty certainty=Certainty.Known,bool drawn=true)=>
        clock.Select((x,i)=>new DeviceInput($"{id}.{x}",$"{label} {x.ToLowerInvariant()}",group,InputKind.Hat,token(i),certainty,drawn,place));
    static Func<int,string> From(int first)=>i=>"Joy_"+(first+i);
    static string Pov(int i)=>"Joy_POV1"+clock[i][0]+clock[i][1..].ToLowerInvariant();

    static DeviceInput On(string id,string label,string group,string token,string place,InputKind kind=InputKind.Button,Certainty certainty=Certainty.Known)=>new(id,label,group,kind,token,certainty,true,place);

    const string mini="Left of the grip, below the head",whole="The whole stick";
    public static InputDevice X56Stick{get;}=new("x56-stick","X56 stick","Logitech / Saitek X56 Rhino, stick",["SaitekX56Joystick","07382221"],
    [
        On("TRIGGER","Trigger","Grip","Joy_1","Front of the grip"),On("A","A","Grip","Joy_2","Head, top left"),On("B","B","Grip","Joy_3","Head, right edge"),On("C","C press","C mini stick","Joy_4",mini),
        On("D","D","Grip","Joy_5","Front of the grip, near the bottom"),On("LEVER","Pinky lever","Grip","Joy_6","Lever under the D button"),
        ..Hat("H1","H1","H1 hat","Head, top right",From(7)),..Hat("H2","H2","H2 hat","Head, lower right",From(11)),..Hat("POV","POV","POV hat","Head, left",Pov),
        On("STICK.X","Roll","Stick","Joy_XAxis",whole,InputKind.Axis),On("STICK.Y","Pitch","Stick","Joy_YAxis",whole,InputKind.Axis),On("TWIST","Twist","Stick","Joy_RZAxis",whole,InputKind.Axis),
        On("C.X","C left and right","C mini stick","Joy_RXAxis",mini,InputKind.Axis),On("C.Y","C up and down","C mini stick","Joy_RYAxis",mini,InputKind.Axis),
        ..new[]{"M1","M2","S1"}.Select((x,i)=>new DeviceInput("MODE."+x,"Mode "+x,"Mode switch",InputKind.Mode,"Joy_"+(15+i),Certainty.Unsure,false,"Not on the stick")),
        ..Hat("POVBUTTON","POV as a button,","POV hat","Head, left, second signal",From(18),Certainty.Unsure,false)
    ]);

    const string wheelAt="Finger side, beside the hat",guard="Front of the grip, inside the guard";
    static DeviceInput Stick(string id,string label,string token,string place,InputKind kind=InputKind.Button,Certainty certainty=Certainty.Known)=>new("S."+id,label,"Stick",kind,token,certainty,true,place,DevicePart.Stick);
    /// <summary>
    /// The stick of an X52 hangs on its throttle, and Elite sees one device. An S. in front keeps its IDs apart from the throttle's.
    /// The base has three rockers. The IDs name rocker and direction, and the unit numbers the six ends: up is the odd one.
    /// </summary>
    static IEnumerable<DeviceInput> X52Stick(int hat,Certainty hatCertainty,int mode,Certainty modeCertainty)=>
    [
        ..new[]{("TRIGGER","Trigger",guard),("FIRE","Fire","Head, under the safety cover"),("A","A","Head, top right"),("B","B","Head, right, under A"),("C_BUTTON","C","Head, left, under the hat"),("LEVER","Pinky switch","In front of the grip, near the bottom")}.Select((x,i)=>Stick(x.Item1,x.Item2,"Joy_"+(1+i),x.Item3)),
        ..new[]{"T1.UP","T1.DOWN","T2.UP","T2.DOWN","T3.UP","T3.DOWN"}.Select((x,i)=>Stick(x,"T"+(1+i),"Joy_"+(9+i),"Base, near side")),Stick("TRIGGER2","Trigger, second stage","Joy_15",guard),
        ..Hat("S.HAT","Hat","Stick","Head, top left",From(hat),hatCertainty).Concat(Hat("S.POV","POV","Stick","Head, middle",Pov)).Select(x=>x with{Part=DevicePart.Stick}),
        Stick("STICK.X","Roll","Joy_XAxis",whole,InputKind.Axis),Stick("STICK.Y","Pitch","Joy_YAxis",whole,InputKind.Axis),Stick("TWIST","Twist","Joy_RZAxis",whole,InputKind.Axis),
        ..Enumerable.Range(1,3).Select(i=>Stick("MODE."+i,"Mode "+i,"Joy_"+(mode+i-1),"Ring at the right end of the head",InputKind.Mode,modeCertainty))
    ];
    static IEnumerable<DeviceInput> X52Lever(string clutch,string mouse,string press,string down,string up,Certainty wheel,int hat)=>
    [
        On("D","D","Throttle","Joy_7","Thumb side, under the upper rotary"),On("E","E","Throttle","Joy_8","Middle of the upper rotary"),On("I","i","Throttle",clutch,"Middle of the lower rotary"),
        On("MOUSE","Mouse button","Throttle",mouse,"Thumb side, beside the mouse nub"),On("WHEEL.PRESS","Wheel press","Wheel",press,wheelAt),
        On("WHEEL.DOWN","Wheel down","Wheel",down,wheelAt,InputKind.Wheel,wheel),On("WHEEL.UP","Wheel up","Wheel",up,wheelAt,InputKind.Wheel,wheel),
        ..Hat("HAT","Hat","Throttle hat","Finger side",From(hat)),
        On("THROTTLE","Throttle","Axes","Joy_ZAxis","The whole handle",InputKind.Axis),On("ROTARY.E","E rotary","Axes","Joy_RYAxis","Top end of the handle",InputKind.Axis),
        On("ROTARY.I","i rotary","Axes","Joy_RXAxis","Thumb side, low",InputKind.Axis),On("SLIDER","Slider","Axes","Joy_UAxis","Thumb side, upper edge",InputKind.Axis)
    ];
    static DeviceInput Display(string id,string label,int button,Certainty certainty=Certainty.Unsure)=>On("MFD."+id,label,"Display","Joy_"+button,"Base, below the display",InputKind.Button,certainty);

    public static InputDevice X52ProThrottle{get;}=new("x52pro-throttle","X52 Pro","Logitech / Saitek X52 Professional",["SaitekX52Pro","06A30762"],
    [
        ..X52Lever("Joy_31","Joy_16","Joy_19","Joy_17","Joy_18",Certainty.Known,24),
        Display("FUNCTION","Function",32,Certainty.Known),Display("START","Start / Stop",33),Display("RESET","Reset",34),
        Display("PGUP","Page up",35),Display("PGDN","Page down",36),Display("UP","Up",37),Display("DOWN","Down",38),Display("SELECT","Select",39),
        ..X52Stick(20,Certainty.Known,28,Certainty.Known)
    ]);
    public static InputDevice X52Throttle{get;}=new("x52-throttle","X52","Logitech / Saitek X52",["SaitekX52","06A30255","06A3075C"],
    [
        ..X52Lever("Joy_30","Joy_31","Joy_32","Joy_33","Joy_34",Certainty.Unsure,20),
        Display("FUNCTION","Function",27),Display("START","Start / Stop",28),Display("RESET","Reset",29),
        ..X52Stick(16,Certainty.Unsure,24,Certainty.Unsure)
    ]);

    public static IReadOnlyList<InputDevice> All{get;}=ValueList<InputDevice>.Of([X56Stick,X52Throttle,X52ProThrottle]);
    public static InputDevice? Find(string id)=>All.FirstOrDefault(x=>x.Id==id);
    /// <summary>The model behind a name from Elite, or behind a planned one.</summary>
    internal static InputDevice? Named(string eliteName)=>DeviceKey.IdOf(eliteName) is {} id?Find(id):All.FirstOrDefault(x=>x.EliteNames.Any(y=>BindingsReader.Same(y,eliteName)));

    /// <summary>What two names with their numbers say. Only the same name and number are one controller. The name in Elite's list beside a raw ID of its model, a planned model beside any of its names, and a number on one side only leave it open. Anything else is two.</summary>
    internal static Together SameController(DeviceKey a,DeviceKey b)
    {
        if(a.Index!=null&&b.Index!=null&&a.Index!=b.Index)return Together.No;
        if(BindingsReader.Same(a.Device,b.Device))return a.Index==b.Index?Together.Yes:Together.Unsure;
        return new BindingKey(a.Device,null,"").IsVJoy&&new BindingKey(b.Device,null,"").IsVJoy||
            Named(a.Device) is {} model&&model.Id==Named(b.Device)?.Id&&new[]{a,b}.Any(x=>x.IsPlanned||BindingsReader.Same(x.Device,model.EliteNames[0]))?Together.Unsure:Together.No;
    }

    /// <summary>The device as the pilot knows it. A placed token leaves its old control, and a token that lost its control stays reachable without a place.</summary>
    public static InputDevice With(InputDevice device,IReadOnlyList<PlacedInput> placed)
    {
        var mine=placed.Where(x=>x.DeviceId==device.Id&&Fits(device,x)).GroupBy(x=>x.InputId).Select(x=>x.Last()).GroupBy(x=>x.Token).Select(x=>x.Last()).ToDictionary(x=>x.InputId,x=>x.Token);
        if(mine.Count==0)return device;
        var inputs=device.Inputs.Select(x=>mine.TryGetValue(x.Id,out var token)?x with{Token=token,Certainty=Certainty.Confirmed}:mine.ContainsValue(x.Token)?x with{Token="",Certainty=Certainty.Unsure}:x).ToArray();
        var lost=device.Inputs.Where(x=>inputs.All(y=>y.Token!=x.Token)).Select(x=>new DeviceInput(x.Token,x.Token,"No place",x.Kind,x.Token,Certainty.Unsure,false,""));
        return device with{Inputs=[..inputs,..lost]};
    }
    /// <summary>The control a planned change stands for, as the pilot knows it. Its token is empty while nobody knows its signal. Null for a signal without a control. Token is what the draft has, with or without a direction.</summary>
    public static DeviceInput? Meant(InputDevice device,IReadOnlyList<PlacedInput> placed,string token)
    {
        var model=Find(device.Id)??device;var mine=With(model,placed);if(Tokens.Lost(token) is {} id)return model.Input(id)==null?null:mine.Input(id);
        return mine.ByToken(Tokens.Base(token)) is {} input&&model.Input(input.Id)!=null?input:null;
    }
    /// <summary>What a planned token says in Elite. Null while the signal of its control is not known.</summary>
    internal static string? Signal(InputDevice device,IReadOnlyList<PlacedInput> placed,string token)=>
        Tokens.Lost(token)==null?token:Meant(device,placed,token) is{Token.Length:>0} input?Tokens.Direction(token)+input.Token:null;
    /// <summary>The planned changes of a draft under other placed inputs. They stay with their controls, also with one whose signal nobody knows now. A change with a name from Elite stays as it is, and so does a signal without a control: those were signals.</summary>
    public static MapDraft Reseat(MapDraft draft,IReadOnlyList<PlacedInput> from,IReadOnlyList<PlacedInput> to)
    {
        foreach(var device in All)
        {
            var key=DeviceKey.Planned(device.Id);if(!draft.Changes.SelectMany(MapEditor.Keys).Any(x=>x.Device==key.Device))continue;
            var now=With(device,to);string Seat(string token)=>Meant(device,from,token) is {} input?Tokens.Direction(token)+(now.Input(input.Id)!.Token is{Length:>0} seat?seat:Tokens.Lost(input)):token;
            BindingKey Moved(BindingKey x)=>x.Device==key.Device?x with{Key=Seat(x.Key)}:x;
            // A chord in which two inputs would become one waits, and must not keep a number that means something else by now.
            BindingKey Waits(BindingKey x)=>x!=Moved(x)&&Meant(device,from,x.Key) is {} input?x with{Key=Tokens.Direction(x.Key)+Tokens.Lost(input)}:x;
            var next=MapEditor.Renamed(draft,Moved);draft=next with{Changes=next.Changes.Select((x,i)=>x==draft.Changes[i]?MapEditor.Renamed(new(){Changes=[x]},Waits).Changes[0]:x).ToArray()};
        }
        return draft;
    }
    /// <summary>An axis cannot sit on a button, nor the other way round.</summary>
    internal static bool Fits(InputDevice device,PlacedInput placed)=>!string.IsNullOrEmpty(placed.Token)&&Tokens.Direction(placed.Token).Length==0&&device.Input(placed.InputId) is {} input&&(input.Kind==InputKind.Axis)==Tokens.IsAxis(placed.Token);

    /// <summary>Which device of the preset is meant. Two that fit are never guessed between: only a picked one settles it. When the preset no longer names the picked one, the one that is left is not taken for it, and Candidates has that one alone. That is so under another name as well: nobody but the pilot can say that it is the same one.</summary>
    public static DeviceChoice Match(ControlMap map,IEnumerable<string> deviceIds,DeviceKey? picked)
    {
        var ids=deviceIds.Distinct().ToArray();var all=map.Devices.Where(x=>ids.Contains(x.InputDeviceId)).ToArray();
        if(all.Length>1)return all.FirstOrDefault(x=>x.Key==picked) is {} chosen?new(DeviceMatch.One,chosen.Key,false,all):new(DeviceMatch.Several,null,false,all);
        if(all.Length==1)return picked!=null&&!picked.IsPlanned&&Named(picked.Device)?.Id==all[0].InputDeviceId&&SameController(picked,all[0].Key)!=Together.Yes?new(DeviceMatch.Several,null,false,all):new(DeviceMatch.One,all[0].Key,false,all);
        var name=ids.Length==1?NameIn(map.Listed,ids[0]):null;return new(DeviceMatch.None,name==null?null:new(name,null),name!=null,all);
    }

    /// <summary>
    /// The same for a page that can be used without the device: what Match finds in the preset, else the one the pilot picked, else the one controller with a number that the draft is for, else the name in Elite's list, else the one name the draft has, else the planned key, when only one model is asked for.
    /// A pick stays the pilot's word when the preset names none of its model. An edit for another number is no new choice.
    /// A preset that cannot be read is another matter and gives no key.
    /// </summary>
    public static DeviceChoice Identify(ControlMap map,MapDraft draft,IEnumerable<string> ids,DeviceKey? picked)
    {
        var models=ids.Distinct().ToArray();var found=Match(map,models,picked);if(found.Match!=DeviceMatch.None||map.State!=ReadState.Ready)return found;
        if(picked is{IsPlanned:false}&&models.Contains(Named(picked.Device)?.Id))return found with{Key=picked,Assumed=true};
        var known=draft.Changes.SelectMany(MapEditor.Keys).Select(x=>new DeviceKey(x.Device,x.DeviceIndex)).Where(x=>!x.IsPlanned&&models.Contains(Named(x.Device)?.Id)).Distinct().ToArray();
        if(known.Where(x=>x.Index!=null).ToArray() is [var chosen])return found with{Key=chosen,Assumed=true};if(found.Key!=null)return found;
        var key=known is [var only]?only:models is [var model]&&Find(model)!=null?DeviceKey.Planned(model):null;return key==null?found:found with{Key=key,Assumed=true};
    }

    /// <summary>The device's name in the game's own device list. Null when the list cannot be read or does not have it: a preset with a name Elite does not know is dropped as a whole.</summary>
    public static string? KnownName(string gameFolder,string deviceId)=>NameIn(Listed(gameFolder),deviceId);
    internal static string? NameIn(IReadOnlyDictionary<string,string>? listed,string deviceId)=>
        listed!=null&&Find(deviceId)?.EliteNames.Select(x=>listed.GetValueOrDefault(x)).OfType<string>().Distinct().ToArray() is [var only]?only:null;

    /// <summary>Vendor and product ID to name. Null when the list cannot be read.</summary>
    internal static IReadOnlyDictionary<string,string>? Listed(string gameFolder)
    {
        try
        {
            var file=Path.Combine(gameFolder,"ControlSchemes","DeviceMappings.xml");
            if(gameFolder.Length==0||!File.Exists(file)||BindingsReader.ReadXml(BindingsReader.ReadBytes(file)) is not {} root)return null;
            return ValueMap<string>.Of(root.Elements().SelectMany(x=>x.DescendantsAndSelf().Select(y=>(Name:x.Name.LocalName,Id:(Word(y,"VID")+Word(y,"PID")).ToUpperInvariant()))).Where(x=>x.Id.Length==8).GroupBy(x=>x.Id).ToDictionary(x=>x.Key,x=>x.First().Name));
        }
        catch(Exception ex) when(BindingsReader.CannotRead(ex)){return null;}
        static string Word(System.Xml.Linq.XElement x,string name)=>x.Element(name)?.Value.Trim()??"";
    }
}
