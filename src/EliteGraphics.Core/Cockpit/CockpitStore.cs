using System.Text.Json;
using System.Text.Json.Serialization;

namespace EliteGraphics.Core.Cockpit;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CockpitProfile
{
    public string Id{get;init;}="";
    public string DeviceTypeId{get;init;}="";
    public string Name{get;init;}="";
    /// <summary>Counts changes to the assignments. Renaming does not change it.</summary>
    public int Revision{get;init;}=1;
    public DateTimeOffset Updated{get;init;}
    public IReadOnlyDictionary<string,Assignment> Assignments{get;init=>field=ValueMap<Assignment>.Of(value);}=ValueMap<Assignment>.Of([]);
}

/// <summary>A full copy, so an older applied version stays exact.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AppliedProfile(CockpitProfile Profile,DateTimeOffset At);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RouteConfirmation(string ActionId,string Route,string BindingsFingerprint)
{
    /// <summary>Null while the route has no key, no saved button, or no bindings to confirm it against.</summary>
    public static RouteConfirmation? For(Assignment assignment,BindingsSnapshot bindings,JoystickMap map)
    {
        var route=assignment.Route==RouteKind.Keyboard?assignment.Keys is {} keys?"keys:"+keys.Id:null:
            map.Saved.TryGetValue(assignment.ActionId,out var button)?$"vjoy:{button.Device}:{button.Button}":null;
        return route==null||bindings.State!=ReadState.Ready?null:new(assignment.ActionId,route,bindings.Fingerprint);
    }
}

public sealed class StaleProfileException(string id,int expected,int actual) : InvalidOperationException($"Profile {id} is at revision {actual}, not {expected}.")
{
    public int Actual=>actual;
}

/// <summary>Profiles and what is in use, under the app's own data folder. Nothing here sends output or touches the game's files.</summary>
public sealed class CockpitStore
{
    const int schema=1,sizeLimit=1_000_000;
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    sealed record Stored<T>(int Schema,T Value);

    readonly string root;
    readonly Lock gate=new();

    public CockpitStore(string dataRoot)
    {
        root=Path.Combine(Path.GetFullPath(dataRoot),"cockpit");
        ReloadButtons();Joystick.Refresh=ReloadButtons;
    }

    void ReloadButtons(){try{Joystick.Load(ReadButtons());}catch(InvalidDataException){Joystick.Load(null);}}

    public JoystickMap Joystick{get;}=new();
    string ProfileFolder=>Path.Combine(root,"profiles");
    string AppliedFolder=>Path.Combine(root,"applied");
    string ButtonsFile=>Path.Combine(root,"joystick.json");
    string ConfirmedFile=>Path.Combine(root,"confirmed.json");
    string AppliedFile(string deviceTypeId)=>Path.Combine(AppliedFolder,Device(deviceTypeId).Id+".json");
    string ProfileFile(string id)=>Guid.TryParseExact(id,"N",out _)?Path.Combine(ProfileFolder,id+".json"):throw new ArgumentException("Invalid profile ID.");
    static DeviceType Device(string id)=>DeviceTypes.Find(id)??throw new ArgumentException("Unknown device type.");

    public IReadOnlyList<CockpitProfile> Profiles(string deviceTypeId)
    {
        lock(gate)return JsonFiles(ProfileFolder).Select(x=>Try(()=>ReadProfile(x))).OfType<CockpitProfile>().Where(x=>x.DeviceTypeId==deviceTypeId)
            .OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.Id,StringComparer.Ordinal).ToArray();
    }

    /// <summary>File names inside the cockpit folder that are damaged, or written by a newer version. They are never overwritten.</summary>
    public IReadOnlyList<string> Unreadable
    {
        get
        {
            lock(gate)
            {
                var bad=JsonFiles(ProfileFolder).Where(x=>Fails(()=>ReadProfile(x))).Concat(JsonFiles(AppliedFolder).Where(x=>Fails(()=>ReadApplied(x)))).ToList();
                if(Fails(()=>ReadButtons()))bad.Add(ButtonsFile);
                if(Fails(()=>ReadConfirmed()))bad.Add(ConfirmedFile);
                return bad.Select(x=>Path.GetRelativePath(root,x).Replace('\\','/')).ToArray();
            }
        }
    }

    public CockpitProfile Create(string deviceTypeId,string name,CockpitProfile? copyOf=null)=>Write(()=>
    {
        if(copyOf!=null&&copyOf.DeviceTypeId!=deviceTypeId)throw new ArgumentException("Copy a profile of the same device type.");
        return Keep(new(){Id=Guid.NewGuid().ToString("N"),DeviceTypeId=Device(deviceTypeId).Id,Name=name,Assignments=copyOf?.Assignments??ValueMap<Assignment>.Of([])});
    });
    public CockpitProfile Rename(string id,string name)=>Write(()=>Keep(Get(id) with{Name=name}));

    /// <summary>A deleted profile stops being the applied one.</summary>
    public void Delete(string id)=>Write(()=>
    {
        var profile=Get(id);var applied=AppliedFile(profile.DeviceTypeId);
        if(Try(()=>ReadApplied(applied))?.Profile.Id==id)File.Delete(applied);
        File.Delete(ProfileFile(id));return true;
    });

    public CockpitProfile Save(string id,int expectedRevision,IReadOnlyDictionary<string,Assignment?> changes)=>Write(()=>
    {
        var profile=Get(id,expectedRevision);var assignments=new Dictionary<string,Assignment>(profile.Assignments);
        foreach(var (control,assignment) in changes)
        {
            if(Device(profile.DeviceTypeId).Control(control)==null)throw new ArgumentException("Unknown control: "+control);
            if(assignment==null)assignments.Remove(control);else assignments[control]=assignment;
        }
        var next=profile with{Assignments=assignments,Revision=profile.Revision+1};
        return next.Assignments.Equals(profile.Assignments)?profile:Keep(next);
    });

    public AppliedProfile? Applied(string deviceTypeId){lock(gate)return DeviceTypes.Find(deviceTypeId)==null?null:Try(()=>ReadApplied(AppliedFile(deviceTypeId)));}
    public void Apply(string id,int expectedRevision)=>Write(()=>
    {
        var profile=Get(id,expectedRevision);var file=AppliedFile(profile.DeviceTypeId);
        _=ReadApplied(file);KeepButtons(profile);Put(file,new AppliedProfile(profile,DateTimeOffset.UtcNow));return true;
    });
    public void ClearApplied(string deviceTypeId)=>Write(()=>{var file=AppliedFile(deviceTypeId);if(ReadApplied(file)!=null)File.Delete(file);return true;});

    public bool IsConfirmed(RouteConfirmation route){lock(gate)return route.BindingsFingerprint.Length>0&&Try(ReadConfirmed)?.Contains(route)==true;}
    public void Confirm(RouteConfirmation route)=>Write(()=>
    {
        if(!IsWhole(route))throw new ArgumentException("A confirmation needs an action, a route and a bindings fingerprint.");
        var all=ReadConfirmed()??[];
        if(!all.Contains(route))Put(ConfirmedFile,all.Append(route).ToArray());
        return true;
    });

    /// <summary>Saves the joystick numbers this profile uses but could not get when it was saved, for example while vJoy was missing.</summary>
    public void KeepNumbers(CockpitProfile profile)=>Write(()=>{KeepButtons(profile);return true;});

    CockpitProfile Get(string id,int? expectedRevision=null)
    {
        var profile=ReadProfile(ProfileFile(id))??throw new InvalidOperationException("This profile no longer exists.");
        return expectedRevision is {} expected&&expected!=profile.Revision?throw new StaleProfileException(id,expected,profile.Revision):profile;
    }
    CockpitProfile Keep(CockpitProfile profile)
    {
        profile=profile with{Name=(profile.Name??"").Trim(),Updated=DateTimeOffset.UtcNow};
        if(Problem(profile) is {} problem)throw new ArgumentException(problem);
        // Buttons first: a number without its profile is harmless, a profile without its number is not.
        KeepButtons(profile);Put(ProfileFile(profile.Id),profile);return profile;
    }
    void KeepButtons(CockpitProfile profile)
    {
        var added=Joystick.Unsaved(profile.Assignments.Values.Where(x=>x.Route==RouteKind.Joystick).Select(x=>x.ActionId));
        if(added.Count==0)return;
        // Another copy of the app may have saved numbers since this one started.
        var all=new Dictionary<string,JoystickButton>(ReadButtons()??ValueMap<JoystickButton>.Of([]));
        foreach(var (action,button) in added)if(!all.ContainsKey(action))
        {
            // Loading drops the number that lost, so the next offer is a free one.
            if(all.ContainsValue(button)){Joystick.Load(all);throw new InvalidOperationException("Another action has taken this joystick button. Choose the output again.");}
            all[action]=button;
        }
        Put(ButtonsFile,all);Joystick.Load(all);
    }

    CockpitProfile? ReadProfile(string file)
    {
        var profile=Read<CockpitProfile>(file);
        if(profile!=null&&(Problem(profile)!=null||profile.Id!=Path.GetFileNameWithoutExtension(file)))throw Damaged();
        return profile;
    }
    AppliedProfile? ReadApplied(string file)
    {
        var applied=Read<AppliedProfile>(file);
        if(applied!=null&&(applied.Profile==null||Problem(applied.Profile)!=null||applied.Profile.DeviceTypeId!=Path.GetFileNameWithoutExtension(file)))throw Damaged();
        return applied;
    }
    IReadOnlyDictionary<string,JoystickButton>? ReadButtons()
    {
        var buttons=Read<Dictionary<string,JoystickButton>>(ButtonsFile);
        if(buttons==null)return File.Exists(ButtonsFile)?throw Damaged():ValueMap<JoystickButton>.Of([]);
        if(buttons.Any(x=>!IsActionId(x.Key)||x.Value is not{Device:>=1 and <=16,Button:>=1 and <=128})||buttons.Values.Distinct().Count()<buttons.Count)throw Damaged();
        return buttons;
    }
    RouteConfirmation[]? ReadConfirmed()
    {
        var all=Read<RouteConfirmation[]>(ConfirmedFile);
        return all?.All(IsWhole)==false?throw Damaged():all;
    }

    static bool IsWhole(RouteConfirmation? x)=>x!=null&&IsActionId(x.ActionId)&&!string.IsNullOrEmpty(x.Route)&&!string.IsNullOrEmpty(x.BindingsFingerprint);
    static bool IsActionId(string? id)=>id is{Length:>0 and <=100}&&!char.IsAsciiDigit(id[0])&&id.All(x=>char.IsLetterOrDigit(x)||x is '_' or '-' or '.');

    /// <summary>The rules every stored profile keeps, checked on the way in and on the way out.</summary>
    static string? Problem(CockpitProfile profile)
    {
        if(!Guid.TryParseExact(profile.Id,"N",out _)||profile.Revision<1)return "Invalid profile identity.";
        if(DeviceTypes.Find(profile.DeviceTypeId) is not {} device)return "Unknown device type.";
        if(string.IsNullOrWhiteSpace(profile.Name)||profile.Name.Length>100)return "Enter a profile name of 1–100 characters.";
        foreach(var (id,assignment) in profile.Assignments)
        {
            if(device.Control(id) is not {} control||assignment==null||!IsActionId(assignment.ActionId)||!Enum.IsDefined(assignment.Mode)||!Enum.IsDefined(assignment.Route))return "Invalid assignment on "+id;
            if(assignment.Keys is {} keys&&(string.IsNullOrEmpty(keys.Key)||keys.Modifiers.Any(string.IsNullOrEmpty)))return "Invalid keys on "+id;
            if(control.Kind==ControlKind.Detent&&assignment.Mode==PressMode.WhenNeeded)return "A selector position cannot follow a ship state: "+id;
        }
        return profile.Assignments.Values.Select(x=>x.ActionId).Distinct().Count()<profile.Assignments.Count?"An action stays on one control in a profile.":null;
    }

    T Write<T>(Func<T> change)
    {
        lock(gate)
        {
            Directory.CreateDirectory(root);
            // Held against a second copy of the app between the revision check and the write. Never deleted.
            using var other=new FileStream(Path.Combine(root,".lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            return change();
        }
    }
    static void Put<T>(string file,T value)=>JsonIO.Save(file,new Stored<T>(schema,value));

    /// <summary>Null when the file does not exist. Throws InvalidDataException for anything this version cannot read in full.</summary>
    static T? Read<T>(string file) where T:class
    {
        if(!File.Exists(file))return null;
        try
        {
            if(new FileInfo(file).Length>sizeLimit)throw Damaged();
            var text=File.ReadAllText(file);
            using(var json=JsonDocument.Parse(text))
                if(json.RootElement.ValueKind!=JsonValueKind.Object||!json.RootElement.TryGetProperty("Schema",out var version)||!version.TryGetInt32(out var number)||number!=schema)throw Damaged();
            return JsonSerializer.Deserialize<Stored<T>>(text,JsonIO.Options)?.Value??throw Damaged();
        }
        catch(Exception ex) when(ex is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or ArgumentException){throw new InvalidDataException("A cockpit file cannot be read.",ex);}
    }
    static InvalidDataException Damaged()=>new("A cockpit file is damaged or comes from a newer version.");
    static IEnumerable<string> JsonFiles(string folder)=>Directory.Exists(folder)?Directory.GetFiles(folder).Where(x=>x.EndsWith(".json",StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal):[];
    static T? Try<T>(Func<T?> read) where T:class{try{return read();}catch(InvalidDataException){return null;}}
    static bool Fails(Action read){try{read();return false;}catch(InvalidDataException){return true;}}
}
