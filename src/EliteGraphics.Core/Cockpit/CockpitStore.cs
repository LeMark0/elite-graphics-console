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

    /// <summary>Reads the joystick numbers again. Another window may have saved some.</summary>
    public void ReloadButtons(){try{Joystick.Load(ReadButtons());}catch(InvalidDataException){Joystick.Load(null);}}

    public JoystickMap Joystick{get;}=new();
    /// <summary>For tests that let a write fail.</summary>
    internal Action<string>? BeforeWrite{get;set;}
    string ProfileFolder=>Path.Combine(root,"profiles");
    /// <summary>One folder for each profile and setup. An older console does not look here.</summary>
    string HistoryFolder(string id)=>Guid.TryParseExact(id,"N",out _)?Path.Combine(root,"history",id):throw new ArgumentException("Invalid history ID.");
    string VersionFile(string id,int number)=>Path.Combine(HistoryFolder(id),number.ToString(System.Globalization.CultureInfo.InvariantCulture)+".json");
    /// <summary>
    /// A version is written under this name, then the document that has it, and only then it gets its own name. So a version file is proof that its document was saved, whatever an older console saved since.
    /// One that a crash left here is proven only by the document. Without that it is shown as Unproven. Neither kind of file is ever overwritten, and no number is given out twice.
    /// </summary>
    string PendingFile(string id,int number)=>Path.ChangeExtension(VersionFile(id,number),".pending");
    /// <summary>A removed profile stands here as it was. An older console does not look here.</summary>
    string RemovedFolder=>Path.Combine(root,"removed");
    string AppliedFolder=>Path.Combine(root,"applied");
    string ButtonsFile=>Path.Combine(root,"joystick.json");
    string ConfirmedFile=>Path.Combine(root,"confirmed.json");
    string HotasFile=>Path.Combine(root,"hotas.json");
    string AppliedFile(string deviceTypeId)=>Path.Combine(AppliedFolder,Device(deviceTypeId).Id+".json");
    string ProfileFile(string id)=>Guid.TryParseExact(id,"N",out _)?Path.Combine(ProfileFolder,id+".json"):throw new ArgumentException("Invalid profile ID.");
    string RemovedFile(string id)=>Path.Combine(RemovedFolder,Path.GetFileName(ProfileFile(id)));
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
                string[] profiles=[..JsonFiles(ProfileFolder),..JsonFiles(RemovedFolder)];var bad=profiles.Where(x=>Fails(()=>ReadProfile(x))).Concat(JsonFiles(AppliedFolder).Where(x=>Fails(()=>ReadApplied(x)))).ToList();
                if(Fails(()=>ReadButtons()))bad.Add(ButtonsFile);
                if(Fails(()=>ReadConfirmed()))bad.Add(ConfirmedFile);
                if(Fails(()=>ReadHotas()))bad.Add(HotasFile);
                bad.AddRange((Try(ReadHotas)?.Setups??[]).SelectMany(x=>VersionFiles(x.Id).Where(y=>Fails(()=>ReadHotasVersion(x,y,[])))));
                bad.AddRange(profiles.Select(x=>Try(()=>ReadProfile(x))).OfType<CockpitProfile>().SelectMany(x=>VersionFiles(x.Id).Where(y=>Fails(()=>ReadProfileVersion(x.Id,y)))));
                return bad.Select(Named).ToArray();
            }
        }
    }

    public CockpitProfile Create(string deviceTypeId,string name,CockpitProfile? copyOf=null)=>Write(()=>
    {
        if(copyOf!=null&&copyOf.DeviceTypeId!=deviceTypeId)throw new ArgumentException("Copy a profile of the same device type.");
        return Keep(new(){Id=Guid.NewGuid().ToString("N"),DeviceTypeId=Device(deviceTypeId).Id,Name=name,Assignments=copyOf?.Assignments??ValueMap<Assignment>.Of([])},copyOf==null?VersionOrigin.Saved:VersionOrigin.Forked,copyOf?.Revision,copyOf?.Name??"");
    });
    /// <summary>While the present version still has its first name, the time of its save is its proof and stays.</summary>
    public CockpitProfile Rename(string id,string name)=>Write(()=>{var profile=Get(id);var open=Pending(profile)!=null&&!Publish(id,profile.Revision);return Keep(profile with{Name=name},at:open?profile.Updated:null);});

    /// <summary>Takes a profile out of the list and stops it being the applied one. The file and its versions are kept, and BringBack returns them.</summary>
    public void Delete(string id)=>Write(()=>
    {
        var profile=Get(id);var applied=AppliedFile(profile.DeviceTypeId);
        if(File.Exists(RemovedFile(id)))throw new InvalidOperationException("A removed profile with the same identity is kept already.");
        if(Try(()=>ReadApplied(applied))?.Profile.Id==id)File.Delete(applied);
        Move(ProfileFile(id),RemovedFile(id));
        // The time of removal only orders the list.
        try{File.SetLastWriteTimeUtc(RemovedFile(id),DateTime.UtcNow);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
        return true;
    });
    /// <summary>The latest removal first.</summary>
    public IReadOnlyList<CockpitProfile> Removed(string deviceTypeId)
    {
        lock(gate)return JsonFiles(RemovedFolder).OrderByDescending(File.GetLastWriteTimeUtc).Select(x=>Try(()=>ReadProfile(x))).OfType<CockpitProfile>().Where(x=>x.DeviceTypeId==deviceTypeId).ToArray();
    }
    /// <summary>The same profile with its versions, back in the list and nothing more: it is not applied and not confirmed by this.</summary>
    public CockpitProfile BringBack(string id)=>Write(()=>
    {
        if(File.Exists(ProfileFile(id)))throw new InvalidOperationException("This profile is in the list already.");
        var profile=ReadProfile(RemovedFile(id))??throw new InvalidOperationException("There is no such removed profile.");
        Move(RemovedFile(id),ProfileFile(id));return profile;
    });
    void Move(string from,string to){Directory.CreateDirectory(Path.GetDirectoryName(to)!);BeforeWrite?.Invoke(Named(to));File.Move(from,to);}
    string Named(string file)=>Path.GetRelativePath(root,file).Replace('\\','/');

    public CockpitProfile Save(string id,int expectedRevision,IReadOnlyDictionary<string,Assignment?> changes)=>Write(()=>
    {
        var profile=Get(id,expectedRevision);var assignments=new Dictionary<string,Assignment>(profile.Assignments);
        foreach(var (control,assignment) in changes)
        {
            if(Device(profile.DeviceTypeId).Control(control)==null)throw new ArgumentException("Unknown control: "+control);
            if(assignment==null)assignments.Remove(control);else assignments[control]=assignment;
        }
        return Next(profile,assignments,VersionOrigin.Saved);
    });
    /// <summary>The profile with other assignments, as its next version. The same assignments make none.</summary>
    CockpitProfile Next(CockpitProfile profile,IReadOnlyDictionary<string,Assignment> assignments,VersionOrigin origin,int? from=null,string fromName="")
    {
        var next=profile with{Assignments=assignments};if(next.Assignments.Equals(profile.Assignments))return profile;
        Check(next);return Keep(next with{Revision=Free(profile.Id,Record(profile))},origin,from,fromName);
    }
    /// <summary>
    /// What the profile has now gets a version file before it goes, also when an older app saved it. Returns its number.
    /// Its own number can hold something else, such as after a backup came back. When nothing works, nothing may be saved: the version would lose its proof.
    /// </summary>
    int Record(CockpitProfile profile)
    {
        if(Recorded(profile) is {} known)return known.Info.Number;
        var pending=Pending(profile)!=null;if(pending&&Publish(profile.Id,profile.Revision))return profile.Revision;
        var number=File.Exists(VersionFile(profile.Id,profile.Revision))?Free(profile.Id,profile.Revision):profile.Revision;var present=Present(profile);
        try{Put(VersionFile(profile.Id,number),present with{Info=present.Info with{Number=number},Profile=present.Profile with{Revision=number}});}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){throw new IOException("The version before this one could not be put away, so nothing was saved. Try again in a moment.",ex);}
        if(pending)Drop(PendingFile(profile.Id,profile.Revision));
        return number;
    }
    /// <summary>Gives a version its own name. Its document is saved already, so when this fails the version is as good as before and the next save tries again.</summary>
    bool Publish(string id,int number)
    {
        var (from,to)=(PendingFile(id,number),VersionFile(id,number));
        try{if(File.Exists(to))return false;BeforeWrite?.Invoke(Named(to));File.Move(from,to);return true;}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){return false;}
    }
    void Drop(string file){try{BeforeWrite?.Invoke(Named(file));File.Delete(file);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}}
    /// <summary>Saves a document with its new versions. A save that fails takes them back, unless the document is there after all. Only a crash leaves them behind.</summary>
    void PutWith<T>(string file,T document,Func<bool> there,params (string File,object Version)[] versions)
    {
        try{foreach(var (name,version) in versions)Put(name,version);Put(file,document);}
        catch
        {
            bool saved;try{saved=there();}catch(InvalidDataException){saved=true;}
            if(!saved)foreach(var (name,_) in versions)Drop(name);
            throw;
        }
    }

    /// <summary>
    /// The current one first, then the others from the newest down, and last what stands above the current one. Also of a removed profile. A number that is missing was saved by an older app, or its file is in Unreadable.
    /// One number can stand twice, and then one of the two is Unproven.
    /// </summary>
    public IReadOnlyList<ProfileVersion> Versions(string profileId)
    {
        lock(gate)
        {
            if(!Guid.TryParseExact(profileId,"N",out _)||Try(()=>ReadProfile(ProfileFile(profileId))??ReadProfile(RemovedFile(profileId))) is not {} profile)return [];
            var here=Recorded(profile)?.Info.Number;var all=VersionFiles(profileId).Select(x=>(Proven:IsPublished(x),Version:Try(()=>ReadProfileVersion(profileId,x)))).Where(x=>x.Version!=null).Select(x=>(x.Proven,Version:x.Version!)).ToArray();
            static bool Same(CockpitProfile a,CockpitProfile b)=>a.Revision==b.Revision&&a.Assignments.Equals(b.Assignments);
            // The present one stands first already, under either name. Another version file with its number waits for the next save, which gives the present one a number of its own.
            bool Shown(bool proven,ProfileVersion x)=>proven?x.Info.Number!=here&&x.Info.Number!=profile.Revision:!Same(x.Profile,profile)&&!all.Any(y=>y.Proven&&Same(y.Version.Profile,x.Profile));
            return [Present(profile),..InOrder(all.Where(x=>Shown(x.Proven,x.Version)).Select(x=>x.Version with{Info=x.Version.Info with{Unproven=!x.Proven}}),x=>x.Info,profile.Revision)];
        }
    }
    static IEnumerable<T> InOrder<T>(IEnumerable<T> all,Func<T,VersionInfo> info,int current)=>all.OrderBy(x=>info(x).Number>current).ThenByDescending(x=>info(x).Number).ThenBy(x=>info(x).Unproven);
    /// <summary>An earlier version's assignments as a new version on top. The name stays. Unproven: the one of two with this number that is not proven.</summary>
    public CockpitProfile Restore(string profileId,int expectedRevision,int number,bool unproven=false)=>Write(()=>
    {
        var profile=Get(profileId,expectedRevision);return Next(profile,Version(profile,number,unproven).Assignments,VersionOrigin.Restored,number,profile.Name);
    });
    /// <summary>A profile of its own, with its own history.</summary>
    public CockpitProfile Fork(string profileId,int number,string name,bool unproven=false)=>Write(()=>
    {
        var profile=Get(profileId);return Keep(Version(profile,number,unproven) with{Id=Guid.NewGuid().ToString("N"),Name=name,Revision=1},VersionOrigin.Forked,number,profile.Name);
    });
    CockpitProfile Version(CockpitProfile profile,int number,bool unproven)=>number==profile.Revision&&!unproven?profile:number>0&&ReadProfileVersion(profile.Id,FileOf(profile.Id,number,unproven)) is {} version?version.Profile:throw NoVersion();
    /// <summary>The version file, or the one with the first name when that is meant or there is no other.</summary>
    string FileOf(string id,int number,bool unproven)=>!unproven&&File.Exists(VersionFile(id,number))?VersionFile(id,number):PendingFile(id,number);
    static InvalidOperationException NoVersion()=>new("This version no longer exists.");
    /// <summary>
    /// The current version's own record. Null when there is none for just these assignments: an older app can have saved this number with others.
    /// When its number was taken, a save that failed later can have left the record under a higher one.
    /// </summary>
    ProfileVersion? Recorded(CockpitProfile profile)
    {
        ProfileVersion? At(int number)=>Try(()=>ReadProfileVersion(profile.Id,VersionFile(profile.Id,number))) is {} version&&version.Profile.Assignments.Equals(profile.Assignments)?version:null;
        return At(profile.Revision)??VersionFiles(profile.Id).Where(x=>IsPublished(x)&&NumberOf(x)>profile.Revision).Select(x=>At(NumberOf(x))).FirstOrDefault(x=>x?.Info.At==profile.Updated);
    }
    /// <summary>
    /// The same while it still has its first name. Number, assignments and the time of the save are the proof that it was this one.
    /// An older app can save the same assignments under this number after a crash, or give the profile another name. Then nobody knows which save it was, and the present version has no origin.
    /// </summary>
    ProfileVersion? Pending(CockpitProfile profile)=>Try(()=>ReadProfileVersion(profile.Id,PendingFile(profile.Id,profile.Revision))) is {} version&&version.Profile.Updated==profile.Updated&&version.Profile.Assignments.Equals(profile.Assignments)?version:null;
    ProfileVersion Present(CockpitProfile profile)=>(Recorded(profile)??Pending(profile)) is {} version?new(version.Info with{Number=profile.Revision},version.Profile with{Revision=profile.Revision}):new(new(profile.Revision,profile.Updated,profile.Name,VersionOrigin.Earlier),profile);

    static int NumberOf(string file)=>int.TryParse(Path.GetFileNameWithoutExtension(file),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out var number)?number:0;
    static bool IsPublished(string file)=>file.EndsWith(".json",StringComparison.Ordinal);
    /// <summary>All of an ID's versions, under either name.</summary>
    string[] VersionFiles(string id)=>Directory.Exists(HistoryFolder(id))?[..Directory.GetFiles(HistoryFolder(id)).Where(x=>NumberOf(x) is >0 and var number&&(x==VersionFile(id,number)||x==PendingFile(id,number))).Order(StringComparer.Ordinal)]:[];
    /// <summary>The next number that no file has, whatever it holds.</summary>
    int Free(string id,int current){var number=current+1;while(File.Exists(VersionFile(id,number))||File.Exists(PendingFile(id,number)))number++;return number;}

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

    /// <summary>Drafts and choices for the controllers. Empty while the file is missing or cannot be read.</summary>
    public HotasMemory Hotas{get{lock(gate)return Try(ReadHotas)??new();}}
    /// <summary>Value must come from Hotas, changed. Throws StaleProfileException when another copy of the app saved since, and writes nothing.</summary>
    public HotasMemory SaveHotas(HotasMemory value)=>Write(()=>
    {
        var now=ReadHotas()??new();return KeepHotas(Counted(value,now),now);
    });

    /// <summary>A setup's versions, in the order of Versions, also of a removed one. A number that is missing has its file in Unreadable.</summary>
    public IReadOnlyList<HotasVersion> HotasVersions(string setupId){lock(gate)return Try(ReadHotas) is {} memory&&memory.Setups.FirstOrDefault(x=>x.Id==setupId) is {} setup?Readable(setup,memory.Placed):[];}
    HotasVersion[] Readable(HotasSetup setup,IReadOnlyList<PlacedInput> placed)
    {
        bool Proven(string file)=>IsPublished(file)||setup.Unpublished.Contains(NumberOf(file))&&!File.Exists(VersionFile(setup.Id,NumberOf(file)));
        var all=VersionFiles(setup.Id).Select(x=>(Proven:Proven(x),Version:Try(()=>ReadHotasVersion(setup,x,placed)))).Where(x=>x.Version!=null).ToArray();
        return [..InOrder(all.Where(x=>x.Proven||!all.Any(y=>y.Proven&&y.Version!.Info.Number==x.Version!.Info.Number&&y.Version.Draft.Equals(x.Version.Draft))).Select(x=>x.Version! with{Info=x.Version.Info with{Unproven=!x.Proven}}),x=>x.Info,setup.Versions)];
    }

    /// <summary>The intentional save: the setup's present draft as a version with a name, which may be empty. None is added when the latest one holds the same draft.</summary>
    public HotasMemory KeepVersion(HotasMemory value,string setupId,string name,VersionOrigin origin)=>Change(value,setupId,(memory,setup,add)=>{add(setup.Draft,name,origin,null);return memory;});
    /// <summary>An earlier version's draft becomes the present one, as a new version on top. A present draft that no version holds is set aside as a version first.</summary>
    public HotasMemory RestoreVersion(HotasMemory value,string setupId,int number,bool unproven=false)=>Change(value,setupId,(memory,setup,add)=>
    {
        var version=ReadOr(setup,number,unproven,memory.Placed);if(Readable(setup,memory.Placed).All(x=>x.Info.Unproven||!x.Draft.Changes.Equals(setup.Draft.Changes)))add(setup.Draft,"",VersionOrigin.SetAside,null);
        add(version.Draft,version.Info.Name,VersionOrigin.Restored,number);return memory.With(setup with{Draft=version.Draft});
    });
    /// <summary>A new setup of the same preset with that version's draft and a history of its own. It becomes the active one.</summary>
    public HotasMemory ForkVersion(HotasMemory value,string setupId,int number,string name,bool unproven=false)=>Write(()=>
    {
        var now=ReadHotas()??new();var memory=Counted(value,now);var setup=Live(memory,setupId);var version=ReadOr(setup,number,unproven,memory.Placed);if(string.IsNullOrWhiteSpace(name))throw new ArgumentException("Give the new setup a name.");
        var made=new HotasSetup(Guid.NewGuid().ToString("N"),setup.Preset,name.Trim(),version.Draft,Versions:1);
        return KeepHotas(memory.With(made).Use(made.Id),now,made.Id,[new(new(1,DateTimeOffset.UtcNow,"",VersionOrigin.Forked,number,setup.Name),made.Draft)]);
    });
    /// <summary>Takes a setup out of use. Its draft and versions are kept, and BringBackSetup returns it. A preset keeps at least one.</summary>
    public HotasMemory RemoveSetup(HotasMemory value,string setupId)=>Write(()=>
    {
        var now=ReadHotas()??new();var memory=Counted(value,now);var setup=Live(memory,setupId);var next=memory.Of(setup.Preset).FirstOrDefault(x=>x.Id!=setupId)??throw new InvalidOperationException("A preset keeps at least one setup.");
        var stays=memory.Setup(setup.Preset).Id;return KeepHotas(memory.With(setup with{RemovedAt=DateTimeOffset.UtcNow}).Use(stays==setupId?next.Id:stays),now);
    });
    /// <summary>The setup is there again with all it had. The active one stays active.</summary>
    public HotasMemory BringBackSetup(HotasMemory value,string setupId)=>Write(()=>
    {
        var now=ReadHotas()??new();var memory=Counted(value,now);var setup=memory.Setups.FirstOrDefault(x=>x.Id==setupId&&x.RemovedAt!=null)??throw new InvalidOperationException("There is no such removed setup.");
        var active=memory.Setup(setup.Preset).Id;
        return KeepHotas((active.Length==0?memory:memory.Use(active)).With(setup with{RemovedAt=null}),now);
    });
    static HotasSetup Live(HotasMemory memory,string id)=>memory.Setups.FirstOrDefault(x=>x.Id==id&&x.RemovedAt==null)??throw new InvalidOperationException("This setup no longer exists.");
    HotasVersion ReadOr(HotasSetup setup,int number,bool unproven,IReadOnlyList<PlacedInput> placed)=>number>0&&ReadHotasVersion(setup,FileOf(setup.Id,number,unproven),placed) is {} version?version:throw NoVersion();

    /// <summary>One setup's new versions and the memory that counts them.</summary>
    HotasMemory Change(HotasMemory value,string setupId,Func<HotasMemory,HotasSetup,Action<MapDraft,string,VersionOrigin,int?>,HotasMemory> change)=>Write(()=>
    {
        var now=ReadHotas()??new();var memory=Counted(value,now);var setup=Live(memory,setupId);var added=new List<HotasVersion>();
        var latest=Try(()=>setup.Versions==0?null:ReadHotasVersion(setup,FileOf(setup.Id,setup.Versions,false),memory.Placed))?.Draft;var number=setup.Versions;
        var next=change(memory,setup,(draft,name,origin,from)=>
        {
            if(latest?.Changes.Equals(draft.Changes)==true)return;
            number=Free(setup.Id,number);latest=draft;added.Add(new(new(number,DateTimeOffset.UtcNow,(name??"").Trim(),origin,from,from==null?"":setup.Name),draft));
        });
        if(added.Any(x=>!HotasMemory.Named(x.Info.Name)))throw new ArgumentException("Use a name of at most 100 characters.");
        return KeepHotas(next.With(next.Setups.Single(x=>x.Id==setup.Id) with{Versions=number}),now,setup.Id,[..added]);
    });
    /// <summary>Value as it may be saved: made from what is saved now, with the store's own word on versions and removals, and with every setup still there.</summary>
    static HotasMemory Counted(HotasMemory value,HotasMemory now)
    {
        if(value.Revision!=now.Revision)throw new StaleProfileException("hotas",value.Revision,now.Revision);
        if(value.Problem is {} problem)throw new ArgumentException(problem);
        var known=now.Setups.ToDictionary(x=>x.Id);if(known.Keys.Except(value.Setups.Select(x=>x.Id)).Any())throw new ArgumentException("A setup leaves only through RemoveSetup.");
        return value with{Setups=value.Setups.Select(x=>known.GetValueOrDefault(x.Id) is var own&&own==null?x with{Versions=0,RemovedAt=null,Unpublished=[]}:x with{Versions=own.Versions,RemovedAt=own.RemovedAt,Unpublished=own.Unpublished}).ToArray()};
    }
    HotasMemory KeepHotas(HotasMemory value,HotasMemory now,string setupId="",IReadOnlyList<HotasVersion>? versions=null)
    {
        if(value.Problem is {} problem)throw new ArgumentException(problem);
        if(value.Equals(now))return now;
        // The memory names the versions it is saved with, so they are proven by it until their files have their own names.
        foreach(var setup in now.Setups)foreach(var number in setup.Unpublished)Publish(setup.Id,number);
        var made=(versions??[]).Select(x=>x.Info.Number).ToArray();
        var next=value with{Revision=now.Revision+1,Setups=value.Setups.Select(x=>x with{Unpublished=[..x.Unpublished.Where(y=>!File.Exists(VersionFile(x.Id,y))),..x.Id==setupId?made:[]]}).ToArray()};
        if(JsonSerializer.SerializeToUtf8Bytes(new Stored<HotasMemory>(schema,next),JsonIO.Options).Length>sizeLimit)throw new InvalidOperationException("These drafts are too large to keep.");
        PutWith(HotasFile,next,()=>ReadHotas()?.Revision==next.Revision,[..(versions??[]).Select(x=>(PendingFile(setupId,x.Info.Number),(object)(x with{Placed=next.Placed})))]);
        foreach(var number in made)Publish(setupId,number);return next;
    }

    /// <summary>Saves the joystick numbers this profile uses but could not get when it was saved, for example while vJoy was missing.</summary>
    public void KeepNumbers(CockpitProfile profile)=>Write(()=>{KeepButtons(profile);return true;});

    CockpitProfile Get(string id,int? expectedRevision=null)
    {
        var profile=ReadProfile(ProfileFile(id))??throw new InvalidOperationException("This profile no longer exists.");
        return expectedRevision is {} expected&&expected!=profile.Revision?throw new StaleProfileException(id,expected,profile.Revision):profile;
    }
    static void Check(CockpitProfile profile){if(Problem(profile) is {} problem)throw new ArgumentException(problem);}
    /// <summary>With an origin it is a new version.</summary>
    CockpitProfile Keep(CockpitProfile profile,VersionOrigin? origin=null,int? from=null,string fromName="",DateTimeOffset? at=null)
    {
        profile=profile with{Name=(profile.Name??"").Trim(),Updated=at??DateTimeOffset.UtcNow};Check(profile);
        // Buttons first: a number without its profile is harmless, a profile without its number is not.
        KeepButtons(profile);
        PutWith(ProfileFile(profile.Id),profile,()=>ReadProfile(ProfileFile(profile.Id))?.Equals(profile)==true,origin is {} made?[(PendingFile(profile.Id,profile.Revision),new ProfileVersion(new(profile.Revision,profile.Updated,profile.Name,made,from,fromName),profile))]:[]);
        if(origin!=null)Publish(profile.Id,profile.Revision);return profile;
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

    ProfileVersion? ReadProfileVersion(string id,string file)
    {
        var version=Read<ProfileVersion>(file);var number=NumberOf(file);
        return version!=null&&(!IsWhole(version.Info,number)||version.Profile==null||version.Profile.Id!=id||version.Profile.Revision!=number||Problem(version.Profile)!=null)?throw Damaged():version;
    }
    /// <summary>Placed: the inputs as the memory has them now.</summary>
    static HotasVersion? ReadHotasVersion(HotasSetup setup,string file,IReadOnlyList<PlacedInput> placed)
    {
        var version=Read<HotasVersion>(file);var number=NumberOf(file);
        return version!=null&&(!IsWhole(version.Info,number)||version.Draft==null||!BindingsReader.Same(version.Draft.Preset,setup.Preset)||!HotasMemory.Good(version.Draft)||!HotasMemory.Good(version.Placed))?throw Damaged():version==null?null:version with{Draft=InputDevices.Reseat(version.Draft,version.Placed,placed),Placed=placed};
    }
    static bool IsWhole(VersionInfo? x,int number)=>x is{Name:not null,FromName:not null}&&x.Number==number&&Enum.IsDefined(x.Origin);
    HotasMemory? ReadHotas()
    {
        var all=Read<HotasMemory>(HotasFile);
        return all!=null&&(all.Revision<1||all.Problem!=null)?throw Damaged():all;
    }

    static bool IsWhole(RouteConfirmation? x)=>x!=null&&IsActionId(x.ActionId)&&!string.IsNullOrEmpty(x.Route)&&!string.IsNullOrEmpty(x.BindingsFingerprint);
    internal static bool IsActionId(string? id)=>id is{Length:>0 and <=100}&&!char.IsAsciiDigit(id[0])&&id.All(x=>char.IsLetterOrDigit(x)||x is '_' or '-' or '.');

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

    /// <summary>The file first and the gate second, everywhere. So whoever has Hold can read without waiting for a writer that waits for the file.</summary>
    T Write<T>(Func<T> change){using var only=Alone();lock(gate)return change();}
    /// <summary>
    /// Until it is disposed nobody saves here: no other window, and nobody in this one. Reading goes on, on this thread as well. For a moment only, and a save on this thread meanwhile is a mistake and throws.
    /// Throws IOException when another window does not finish its own save within two seconds.
    /// </summary>
    public IDisposable Hold()=>new Held(this,Alone());
    sealed class Held : IDisposable
    {
        readonly CockpitStore store;FileStream? file;
        public Held(CockpitStore store,FileStream file){this.store=store;this.file=file;store.holder=Environment.CurrentManagedThreadId;}
        public void Dispose(){if(Interlocked.Exchange(ref file,null) is not {} mine)return;store.holder=0;mine.Dispose();}
    }
    volatile int holder;
    /// <summary>Held against every other window between the revision check and the write. The file is never deleted.</summary>
    FileStream Alone()
    {
        if(holder==Environment.CurrentManagedThreadId)throw new InvalidOperationException("This store is held on this thread.");
        Directory.CreateDirectory(root);
        for(var until=Environment.TickCount64+2000;;)
            try{return new(Path.Combine(root,".lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
            catch(IOException ex) when(ex is not DirectoryNotFoundException){if(Environment.TickCount64>=until)throw new IOException("Another window of this console is saving. Try again in a moment.",ex);Thread.Sleep(10);}
    }
    void Put<T>(string file,T value){BeforeWrite?.Invoke(Named(file));JsonIO.Save(file,new Stored<T>(schema,value));}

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
