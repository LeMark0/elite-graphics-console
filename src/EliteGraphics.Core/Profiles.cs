namespace EliteGraphics.Core;

public sealed class ProfileStore
{
    public string Root { get; }
    public string Profiles => Path.Combine(Root,"profiles");
    public ProfileStore(string root) { Root = Path.GetFullPath(root); Directory.CreateDirectory(Profiles); }
    /// <summary>For tests that let a write fail.</summary>
    internal Action<string>? BeforeWrite { get; set; }
    string Folder(string id) { if(!Guid.TryParseExact(id,"N",out _)) throw new InvalidDataException("Invalid profile ID."); return Path.Combine(Profiles,id); }
    /// <summary>Held from the look at the latest revision until the new one is there, against every other window on this library. Never deleted.</summary>
    T Alone<T>(Func<T> change){using var only=Lock();return change();}
    FileStream Lock()
    {
        for(var until=Environment.TickCount64+5000;;)
            try{return new(Path.Combine(Root,".lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
            catch(IOException ex) when(ex is not DirectoryNotFoundException){if(Environment.TickCount64>=until)throw new IOException("Another window is saving presets. Try again in a moment.",ex);Thread.Sleep(20);}
    }
    /// <summary>A folder without revision.json is no revision: its save never finished.</summary>
    IEnumerable<string> Folders()=>Directory.GetDirectories(Profiles).Where(x=>File.Exists(Path.Combine(x,"revision.json")));
    static ProfileRevision Read(string folder)
    {
        var revision=JsonIO.Load<ProfileRevision>(Path.Combine(folder,"revision.json"));
        return revision is{Name:not null,Mode:not null,Hashes:not null,DefinitionHash:not null,Number:>0}&&revision.Id==Path.GetFileName(folder)?revision:throw new InvalidDataException("The record of this revision is damaged.");
    }
    static ProfileRevision? Try(string folder){try{return Read(folder);}catch(Exception ex) when(Unusable(ex)){return null;}}
    static bool Unusable(Exception ex)=>ex is System.Text.Json.JsonException or NotSupportedException or InvalidDataException or IOException or UnauthorizedAccessException;
    IReadOnlyList<ProfileRevision> All()=>Folders().Select(Try).OfType<ProfileRevision>().OrderByDescending(x=>x.Created).ToList();
    /// <summary>Folder names of the revisions whose record cannot be read, and deleted-presets.json when that is damaged. They are left as they are, and everything else can be used.</summary>
    public IReadOnlyList<string> Unreadable=>[..Folders().Where(x=>Try(x)==null).Select(x=>Path.GetFileName(x)).Order(StringComparer.Ordinal),..Removed()==null?[Path.GetFileName(DeletedFile)]:Array.Empty<string>()];
    /// <summary>A damaged one counts, so a library is never taken for a new one.</summary>
    public bool HasRevisions=>Folders().Any();
    string DeletedFile=>Path.Combine(Root,"deleted-presets.json");
    HashSet<string>? Removed(){try{return File.Exists(DeletedFile)?JsonIO.Load<HashSet<string>>(DeletedFile):[];}catch(Exception ex) when(Unusable(ex)){return null;}}
    HashSet<string> Deleted()=>Removed()??[];
    void Change(Action<HashSet<string>> change){var deleted=Removed()??throw new InvalidDataException("The list of removed presets cannot be read, so it is not changed.");change(deleted);BeforeWrite?.Invoke("deleted-presets.json");JsonIO.Save(DeletedFile,deleted);}
    public IReadOnlyList<ProfileRevision> List(){var deleted=Deleted();return All().Where(p=>!deleted.Contains(Identity(p))).ToArray();}
    public void Delete(string id)=>Alone(()=>{var key=Identity(Get(id));Change(x=>x.Add(key));return true;});
    /// <summary>The latest revision of every deleted preset. RestoreDeleted brings one back.</summary>
    public IReadOnlyList<ProfileRevision> DeletedHeads(){var deleted=Deleted();return All().Where(p=>deleted.Contains(Identity(p))).GroupBy(Identity).Select(Latest).OrderByDescending(p=>p.Created).ToArray();}
    /// <summary>By number, because a clock can go back. Two windows of an older version could give one number twice, and then the time decides, as it did there.</summary>
    static IEnumerable<ProfileRevision> Newest(IEnumerable<ProfileRevision> all)=>all.OrderByDescending(p=>p.Number).ThenByDescending(p=>p.Created).ThenBy(p=>p.Id,StringComparer.Ordinal);
    static ProfileRevision Latest(IEnumerable<ProfileRevision> all)=>Newest(all).First();
    public void RestoreDeleted(string id)=>Alone(()=>{var key=Identity(Get(id));Change(x=>x.Remove(key));return true;});
    public ProfileRevision Get(string id) => Read(Folder(id));
    public string Identity(ProfileRevision revision)
    {
        var visited=new HashSet<string>();var own=revision.Id;
        while(string.IsNullOrEmpty(revision.PresetId)&&revision.ParentId!=null)
        {
            if(!visited.Add(revision.Id))return own;
            // Without its parent's record nobody can tell whose it is, so it stands by itself.
            if(!Guid.TryParseExact(revision.ParentId,"N",out _)||Try(Folder(revision.ParentId)) is not {} parent||parent.Name!=revision.Name||parent.Mode!=revision.Mode)break;
            revision=parent;
        }
        return string.IsNullOrEmpty(revision.PresetId)?revision.Id:revision.PresetId;
    }
    public IReadOnlyList<ProfileRevision> Heads()=>List().GroupBy(Identity).Select(Latest).ToList();
    public IReadOnlyList<ProfileRevision> History(string id){var key=Identity(Get(id));return Newest(All().Where(p=>Identity(p)==key)).ToList();}
    void NeedLatest(string identity,string id,string before)
    {
        var head=Heads().FirstOrDefault(p=>Identity(p)==identity)??throw new InvalidOperationException("This preset was removed. Bring it back first.");
        if(head.Id!=id)throw new InvalidOperationException($"A newer revision exists. Select the latest preset before {before}.");
    }
    public ProfileRevision Update(string id,string mode,FileSet files,byte[] definitions,string build,string notes)=>Alone(()=>Next(id,mode,files,definitions,build,notes));
    ProfileRevision Next(string id,string mode,FileSet files,byte[] definitions,string build,string notes)
    {
        var original=Get(id);
        if(original.Protected)throw new InvalidOperationException("Protected baselines can only be forked.");
        var identity=Identity(original);NeedLatest(identity,id,"updating, or fork these changes");
        return Keep(original.Name,mode,files,definitions,build,notes,id,false,false,identity);
    }
    /// <summary>The files, definitions, build and mode of an earlier revision as a new one on top. Nothing in between goes away.</summary>
    public ProfileRevision Restore(string headId,string revisionId)=>Alone(()=>
    {
        var head=Get(headId);var revision=Get(revisionId);
        if(Identity(head)!=Identity(revision))throw new InvalidOperationException("That revision belongs to another preset. Fork it instead.");
        if(head.Protected||head.Historical||revision.Protected||revision.Historical)throw new InvalidOperationException("Protected baselines and historical revisions can only be forked.");
        NeedLatest(Identity(head),headId,"restoring");
        var files=Files(revisionId);
        return revision.Mode==head.Mode&&FileSet.ByContent.Equals(files,Files(headId))?head:Next(headId,revision.Mode,files,Definitions(revisionId),revision.GameBuild,$"Restored from r{revision.Number:000}.");
    });
    public ProfileRevision Fork(string name,string mode,FileSet files,byte[] definitions,string build,string notes,string? parent=null,bool historical=false)
        =>Save(name,mode,files,definitions,build,notes,parent,false,historical,Guid.NewGuid().ToString("N"));
    public FileSet Files(string id)
    {
        var meta=Get(id); var data=FileSet.Read(Path.Combine(Folder(id),"Graphics")); data.Validate();
        if(data.Count!=meta.Hashes.Count || meta.Hashes.Any(x=>!data.TryGetValue(x.Key,out var b)||FileSet.Hash(b)!=x.Value)) throw new InvalidDataException("Revision integrity check failed. Restore its original files before using it.");
        return data;
    }
    public byte[] Definitions(string id)
    {
        var meta=Get(id);var path=Path.Combine(Folder(id),"Definitions.xml");var bytes=File.Exists(path)?File.ReadAllBytes(path):[];
        if(bytes.Length>0 && FileSet.Hash(bytes)!=meta.DefinitionHash) throw new InvalidDataException("Definition snapshot was modified.");
        if(bytes.Length==0 && meta.DefinitionHash.Length>0) throw new InvalidDataException("Definition snapshot missing.");
        return bytes;
    }
    public ProfileRevision Save(string name, string mode, FileSet data, byte[] definitions, string build, string notes="", string? parentId=null, bool protect=false, bool historical=false,string? presetId=null)
        =>Alone(()=>Keep(name,mode,data,definitions,build,notes,parentId,protect,historical,presetId));
    ProfileRevision Keep(string name,string mode,FileSet data,byte[] definitions,string build,string notes,string? parentId,bool protect,bool historical,string? presetId)
    {
        if(string.IsNullOrWhiteSpace(name)||name.Length>100) throw new ArgumentException("Enter a profile name of 1–100 characters.");
        if(mode is not ("VR" or "FLAT")) throw new ArgumentException("Choose VR or FLAT.");
        data.Validate(); if(definitions.Length>0) _=XmlIO.Read(definitions);
        if(parentId!=null) _=Get(parentId);
        var parent=parentId==null?null:Get(parentId);
        presetId??=parent!=null&&parent.Name==name.Trim()&&parent.Mode==mode?Identity(parent):Guid.NewGuid().ToString("N");
        if(!Guid.TryParseExact(presetId,"N",out _))throw new InvalidDataException("Invalid preset identity.");
        // A removed preset keeps its numbers too.
        var number=All().Where(x=>Identity(x)==presetId).Select(x=>x.Number).DefaultIfEmpty(0).Max()+1;
        var revision=new ProfileRevision { PresetId=presetId,Name=name.Trim(),Mode=mode,Number=number,ParentId=parentId,Protected=protect,Historical=historical,Status=historical?"Historical / requires migration":"Untested",Notes=notes,GameBuild=build,DefinitionHash=definitions.Length>0?FileSet.Hash(definitions):"",Hashes=data.Hashes() };
        var path=Folder(revision.Id);Directory.CreateDirectory(Path.Combine(path,"Graphics"));
        foreach(var (filename,bytes) in data) { BeforeWrite?.Invoke(filename); File.WriteAllBytes(Path.Combine(path,"Graphics",filename),bytes); }
        BeforeWrite?.Invoke("Definitions.xml");
        if(definitions.Length>0) File.WriteAllBytes(Path.Combine(path,"Definitions.xml"),definitions);
        // Last, because a folder without it is no revision.
        BeforeWrite?.Invoke("revision.json");JsonIO.Save(Path.Combine(path,"revision.json"),revision);
        return revision;
    }
}
