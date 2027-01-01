using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace EliteGraphics.Core.Cockpit;

/// <summary>AlreadyThere: this action needs nothing new, in the source or in the copy written before.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SetupState>))]
public enum SetupState { AlreadyThere, Fills, Replaces, Blocked }
public sealed record SetupRow(string ActionId,BindingSlot? Primary,BindingSlot? Before,BindingSlot After,SetupState State);

/// <summary>
/// NameNotAllowed: use letters, digits, spaces, - and _, at most 60, and not a name Elite or Windows keeps for itself. In a very deep folder the name must be shorter.
/// SourceNotVersioned: a stock preset without a format version. Saving it under a new name in Elite gives it one.
/// CopyInUse: Elite is set to use this preset now, so it is not written, replaced or undone.
/// MixedVJoy: the saved buttons of this profile belong to several vJoy devices, and vJoy is not ready to say which one it is now.
/// CopyConflict: every row is right by itself, but together in the copy some would fight over a key or button. Conflicts names them. Another name starts without what earlier writes gave this copy.
/// Busy: another setup is working in this folder. OtherLibrary: a setup from another data folder was interrupted here and must be undone there first.
/// </summary>
public enum SetupProblem { None, GameRunning, GameUnknown, BindingsNotRead, PathNotAllowed, NameTaken, NoVJoyIdentity, NothingToDo, UnfinishedWrite, ChangedSince, NameNotAllowed, SourceNotVersioned, CopyInUse, Busy, OtherLibrary, MixedVJoy, CopyConflict }
/// <summary>Two routes that would answer to the same key or button in the finished copy. Unnumbered: the one of the two whose slot names no vJoy device while the other one's does.</summary>
public sealed record SetupConflict(string ActionId,string OtherId,string? Unnumbered=null);

public sealed record SetupPlan
{
    public SetupProblem Problem{get;init;}
    public string SourcePreset{get;init;}="";
    public string SourceFile{get;init;}="";
    public string TargetPreset{get;init;}="";
    /// <summary>File name only. It always goes to Elite's Bindings folder.</summary>
    public string TargetFile{get;init;}="";
    public bool UpdatesCopy{get;init;}
    /// <summary>The write this copy came from, and its bytes, as the pilot reviewed them. 0 and null: the name was free.</summary>
    public int TargetReceipt{get;init;}
    public string? TargetHash{get;init;}
    /// <summary>The profile's actions, then actions of other profiles that an earlier copy already had.</summary>
    public IReadOnlyList<SetupRow> Rows{get;init=>field=ValueList<SetupRow>.Of(value);}=ValueList<SetupRow>.Of([]);
    public string SourceFingerprint{get;init;}="";
    public bool AssumedDevice{get;init;}
    /// <summary>The one vJoy device this plan writes buttons for. Null when it writes none, or cannot tell.</summary>
    public int? VJoyDevice{get;init;}
    /// <summary>Each pair once. Empty unless the problem is CopyConflict: the routes clash even when the pilot agrees to every replacement.</summary>
    public IReadOnlyList<SetupConflict> Conflicts{get;init=>field=ValueList<SetupConflict>.Of(value);}=ValueList<SetupConflict>.Of([]);
    /// <summary>With CopyConflict: the same plan under a free name has no conflict.</summary>
    public bool AnotherNameHelps{get;init;}
    /// <summary>The replacement that keeps a slot of Leaves or NotCarried if the pilot agrees to it. Null when no tick saves it.</summary>
    public SetupRow? KeptBy(SetupRow leaving)=>Promise.Of(leaving,Buttons) is var (route,button)?Rows.FirstOrDefault(x=>x.State==SetupState.Replaces&&x.ActionId==leaving.ActionId&&Advisor.Fits(x.After,route,button)):null;
    /// <summary>What earlier writes put in the copy for actions whose row is Blocked now. Nothing new is written for them, and the copy keeps what it has.</summary>
    internal IReadOnlyList<SetupRow> Kept{get;init=>field=ValueList<SetupRow>.Of(value);}=ValueList<SetupRow>.Of([]);
    /// <summary>What Write needs to ask the finished copy the same questions again.</summary>
    internal CockpitProfile Profile{get;init;}=new();
    internal IReadOnlyDictionary<string,JoystickButton> Buttons{get;init=>field=ValueMap<JoystickButton>.Of(value);}=ValueMap<JoystickButton>.Of([]);
}

/// <summary>What a write with exactly these ticks would do. Problem is what it would refuse with. The lists are empty unless it applies.</summary>
public sealed record SetupPreview
{
    public SetupProblem Problem{get;init;}
    /// <summary>With CopyConflict, each pair once. A missing tick can bring one that the plan does not have.</summary>
    public IReadOnlyList<SetupConflict> Conflicts{get;init=>field=ValueList<SetupConflict>.Of(value);}=ValueList<SetupConflict>.Of([]);
    /// <summary>What earlier writes gave the copy to update, and it would no longer have. Each row as it was written. SetupPlan.KeptBy names a tick that saves one.</summary>
    public IReadOnlyList<SetupRow> Leaves{get;init=>field=ValueList<SetupRow>.Of(value);}=ValueList<SetupRow>.Of([]);
    /// <summary>The same for the copy Elite uses now: it has this, and the finished copy would not.</summary>
    public IReadOnlyList<SetupRow> NotCarried{get;init=>field=ValueList<SetupRow>.Of(value);}=ValueList<SetupRow>.Of([]);
}

/// <summary>
/// A route an earlier write gave: an action with its chord, or with its button on the device that button is saved on. The text of the slot is not the promise, because it may name no device.
/// The one rule of setup: a promise that worked before a plan works in the finished copy, or nothing is written, or the promise is named as gone.
/// </summary>
sealed record Promise(Assignment Route,JoystickButton? Button)
{
    /// <summary>Without a saved button the receipt's own device must do. Device 0 then only fits a slot without a number.</summary>
    public static Promise Of(SetupRow row,IReadOnlyDictionary<string,JoystickButton> buttons)=>row.After.Chord is {} keys?new(new(row.ActionId,PressMode.EveryFlip,RouteKind.Keyboard,keys),null):
        new(new(row.ActionId,PressMode.EveryFlip,RouteKind.Joystick,null),row.After.JoystickButton is not {} number?null:buttons.GetValueOrDefault(row.ActionId) is {} saved&&saved.Button==number?saved:new(row.After.DeviceIndex??0,number));
    public RouteAnswer In(BindingsSnapshot preset)=>Advisor.Ask(Route,Button,preset);
}

[JsonConverter(typeof(JsonStringEnumConverter<ReceiptState>))]
public enum ReceiptState { Unfinished, Written, Undone }

public sealed record SetupReceipt
{
    public int Schema{get;init;}=1;
    public string Id{get;init;}="";
    /// <summary>Orders receipts written within one clock tick.</summary>
    public int Number{get;init;}
    public string PresetName{get;init;}="";
    public string FileName{get;init;}="";
    public string Folder{get;init;}="";
    public string SourcePreset{get;init;}="";
    public DateTimeOffset At{get;init;}
    public ReceiptState State{get;init;}
    /// <summary>Null when this write created the copy.</summary>
    public string? BeforeHash{get;init;}
    public string AfterHash{get;init;}="";
    /// <summary>Every slot this app has set in the copy.</summary>
    public IReadOnlyList<SetupRow> Rows{get;init=>field=ValueList<SetupRow>.Of(value);}=ValueList<SetupRow>.Of([]);
    /// <summary>True once the pilot has selected this copy in Elite.</summary>
    public bool IsActive(BindingsSnapshot active)=>active.State==ReadState.Ready&&active.PresetName.Equals(PresetName,StringComparison.OrdinalIgnoreCase)&&BindingsSetup.SamePath(active.File,Path.Combine(Folder,FileName));
}

/// <summary>Nothing was changed, or the change was taken back. Problem says why.</summary>
public sealed class SetupException(SetupProblem problem,IReadOnlyList<SetupConflict>? conflicts=null) : InvalidOperationException("Setup stopped: "+problem)
{
    public SetupProblem Problem=>problem;
    /// <summary>With CopyConflict: the pairs. Write finds some that the plan could not know, when only one of two replacements was agreed to.</summary>
    public IReadOnlyList<SetupConflict> Conflicts=>conflicts??[];
}

/// <summary>Writes one kind of file: a preset copy this app created, beside the pilot's own presets, and one lock file. Whatever Elite is set to use, and its start file, are only read.</summary>
/// <remarks>readBindings must be the reader the app uses everywhere. A second one with other folders could see another preset.</remarks>
public sealed partial class BindingsSetup(string dataRoot,string bindingsFolder,Func<bool> gameRunning,Func<BindingsSnapshot> readBindings)
{
    static readonly string suffix="\\"+string.Join('\\',"Frontier Developments","Elite Dangerous","Options","Bindings");
    const int longestPath=260;
    readonly Lock gate=new();
    /// <summary>For tests that stop the process between two steps.</summary>
    internal Action<string>? AfterStep{get;set;}
    string History=>Path.Combine(Path.GetFullPath(dataRoot),"cockpit","setup");

    [GeneratedRegex(@"\A(?!(custom|con|prn|aux|nul|com[0-9]|lpt[0-9])\z)[a-z0-9](?:[a-z0-9 _-]{0,58}[a-z0-9_-])?\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)]
    private static partial Regex AllowedName();

    /// <summary>One file can be spelled in several ways on Windows, such as with a short name.</summary>
    internal static bool SamePath(string a,string b)
    {
        if(BindingsReader.Same(a,b))return true;
        try{return BindingsReader.Same(GraphicsTarget.CheckedPath(a),GraphicsTarget.CheckedPath(b));}catch(Exception ex) when(BindingsReader.CannotRead(ex)){return false;}
    }

    SetupProblem Game(){try{return gameRunning()?SetupProblem.GameRunning:SetupProblem.None;}catch(Exception){return SetupProblem.GameUnknown;}}
    void Closed(){if(Game() is var problem&&problem!=SetupProblem.None)throw new SetupException(problem);}

    string CheckedFolder()
    {
        try
        {
            var folder=GraphicsTarget.CheckedPath(bindingsFolder);
            if(Directory.Exists(folder)&&folder.EndsWith(suffix,StringComparison.OrdinalIgnoreCase)){GraphicsTarget.CheckedPath(History);return folder;}
        }
        catch(Exception ex) when(BindingsReader.CannotRead(ex)){}
        throw new SetupException(SetupProblem.PathNotAllowed);
    }

    List<SetupReceipt> Receipts(string folder)
    {
        if(!Directory.Exists(History))return [];
        // A receipt that cannot be read proves nothing, so its copy is treated as the pilot's own.
        return Directory.GetDirectories(History).Select(x=>Path.Combine(x,"receipt.json")).Where(File.Exists).Select(path=>
        {
            try{var receipt=JsonIO.Load<SetupReceipt>(path);return receipt.Schema==1&&receipt.Id==Path.GetFileName(Path.GetDirectoryName(path))&&receipt.FileName==Path.GetFileName(receipt.FileName)&&receipt.Rows.All(x=>x is{After:not null,ActionId:not null})?receipt:null;}
            catch(Exception ex) when(ex is JsonException||BindingsReader.CannotRead(ex)){return null;}
        }).OfType<SetupReceipt>().Where(x=>x.State!=ReceiptState.Undone&&BindingsReader.Same(x.Folder,folder)).OrderByDescending(x=>x.Number).ToList();
    }

    /// <summary>The latest write that was not undone. An Unfinished one was interrupted and its file changed since: Undo lets go of it.</summary>
    public SetupReceipt? Last(){lock(gate){try{var folder=CheckedFolder();Settle(folder);return Receipts(folder).FirstOrDefault();}catch(SetupException){return null;}}}

    /// <summary>
    /// Finishes what a crash left behind. Every move is atomic, so the file holds either its old or its new bytes, and only the receipt, the staged file and the folder's marker can lag.
    /// Preset bytes are never changed here. Someone else at work, or a file that cannot be read now, is left for the next call.
    /// </summary>
    void Settle(string folder)
    {
        try
        {
            if(!Receipts(folder).Any(x=>x.State==ReceiptState.Unfinished)&&!TargetTransaction.Check(folder,History))return;
            using var only=new TargetTransaction(folder,History);var open=false;
            foreach(var receipt in Receipts(folder).Where(x=>x.State==ReceiptState.Unfinished))
            {
                var now=HashOf(Path.Combine(folder,receipt.FileName));
                if(now==receipt.AfterHash){RemoveTemp(receipt);Save(receipt with{State=ReceiptState.Written});}
                else if(now==null||now==receipt.BeforeHash){RemoveTemp(receipt);Save(receipt with{State=ReceiptState.Undone});}
                else open=true;
            }
            if(!open)only.Complete();
        }
        catch(Exception ex) when(ex is OtherLibraryException||BindingsReader.CannotRead(ex)){}
    }
    static void RemoveTemp(SetupReceipt receipt){var temp=Temp(receipt);if(File.Exists(temp))File.Delete(temp);}

    public SetupPlan Plan(CockpitProfile profile,BindingsSnapshot bindings,VJoyInfo vjoy,JoystickMap map,string presetName)
    {
        lock(gate)
        {
            var plan=new SetupPlan{SourcePreset=bindings.PresetName,SourceFile=bindings.File,SourceFingerprint=bindings.Fingerprint,TargetPreset=presetName};
            if(bindings.State!=ReadState.Ready||DeviceTypes.Find(profile.DeviceTypeId) is not {} device)return plan with{Problem=SetupProblem.BindingsNotRead};
            try
            {
                var source=Source(plan);if(FileSet.Hash(source.Bytes)!=bindings.FileHash)throw new SetupException(SetupProblem.ChangedSince);
                plan=plan with{TargetFile=$"{presetName}.{source.Version}.binds"};
                // Only a ready vJoy says which device it is. Otherwise the saved buttons of the joystick rows do, when they agree.
                var saved=device.Controls.Select(x=>profile.Assignments.GetValueOrDefault(x.Id)).Where(x=>x?.Route==RouteKind.Joystick).Select(x=>map.Saved.GetValueOrDefault(x!.ActionId)?.Device).OfType<int>().Distinct().ToArray();
                plan=plan with{VJoyDevice=saved.Length==0?null:vjoy.State==VJoyState.Ready?vjoy.Device:saved is [var only]?only:null};
                var identity=Identity(source.Root,plan.VJoyDevice??0);
                SetupReceipt? copy=null;var problem=SetupProblem.None;var past=new Past([],[],[]);
                try{var folder=CheckedFolder();Settle(folder);Owned(()=>TargetTransaction.Check(folder,History));copy=Copy(folder,plan);NotInUse(folder,presetName);past=Before(folder,copy,bindings,map.Saved);}catch(SetupException ex){problem=ex.Problem;}
                if(problem==SetupProblem.None&&saved.Length>0&&plan.VJoyDevice==null)problem=SetupProblem.MixedVJoy;
                SetupPlan Composed(SetupReceipt? copy,Past past)
                {
                    var (rows,kept)=Rows(device,profile,bindings,vjoy,map,plan.VJoyDevice,identity,copy);
                    return Compose(plan with{Problem=problem,Rows=rows,Kept=kept,Profile=profile,Buttons=map.Saved,UpdatesCopy=copy!=null,TargetReceipt=copy?.Number??0,TargetHash=copy?.AfterHash},source,bindings,identity,copy,past);
                }
                plan=Composed(copy,past);
                if(plan.Problem==SetupProblem.CopyConflict)return plan with{AnotherNameHelps=Composed(null,past with{OfCopy=[]}).Problem!=SetupProblem.CopyConflict};
                return plan.Problem==SetupProblem.None&&Game() is var game&&game!=SetupProblem.None?plan with{Problem=game}:plan;
            }
            catch(SetupException ex){return plan with{Problem=ex.Problem};}
            catch(Exception ex) when(BindingsReader.CannotRead(ex)){return plan with{Problem=SetupProblem.BindingsNotRead};}
        }
    }

    /// <summary>What earlier writes gave the copy to update and the copy in use, as far as it works there now. Rows: all of both receipts, working or not.</summary>
    sealed record Past(IReadOnlyList<(SetupRow Row,Promise Promise)> OfCopy,IReadOnlyList<(SetupRow Row,Promise Promise)> InUse,IReadOnlyList<SetupRow> Rows);
    Past Before(string folder,SetupReceipt? copy,BindingsSnapshot active,IReadOnlyDictionary<string,JoystickButton> buttons)
    {
        var used=OurCopy(folder,active);
        (SetupRow,Promise)[] Working(SetupReceipt? receipt,BindingsSnapshot preset)=>[..(receipt?.Rows??[]).Select(x=>(x,Promise.Of(x,buttons))).Where(x=>x.Item2.In(preset).Works)];
        return new(copy==null?[]:Working(copy,BindingsReader.InPlaceOf(active,BindingsReader.ReadBytes(Path.Combine(folder,copy.FileName)))),Working(used,active),[..copy?.Rows??[],..used?.Rows??[]]);
    }
    /// <summary>The write behind the preset Elite uses. Elite may have saved it again since, under the same name.</summary>
    SetupReceipt? OurCopy(string folder,BindingsSnapshot active)=>Receipts(folder).FirstOrDefault(x=>BindingsReader.Same(x.PresetName,active.PresetName)||x.AfterHash==active.FileHash);

    /// <summary>The copy this would be, in memory and read back as the app reads any preset.</summary>
    sealed record Finished(List<SetupRow> Written,byte[] Bytes,BindingsSnapshot Preset);
    static Finished Finish(SourceFile source,SetupPlan plan,BindingsSnapshot active,SetupReceipt? copy,IReadOnlyCollection<SetupRow> agreed)
    {
        var written=Chosen(source,plan,copy,agreed);var bytes=PresetText.Rewrite(source.Bytes,plan.TargetPreset,written.ToDictionary(x=>x.ActionId,x=>x.After));
        return new(written,bytes,BindingsReader.InPlaceOf(active,bytes));
    }

    /// <summary>Judged with every replacement agreed to, because the ticks are not known yet. Preview and Write judge the real ones.</summary>
    static SetupPlan Compose(SetupPlan plan,SourceFile source,BindingsSnapshot active,Controller? identity,SetupReceipt? copy,Past past)
    {
        if(plan.Problem!=SetupProblem.None)return plan;
        if(plan.Rows.Any(x=>x.After.Main.IsVJoy&&x.State is SetupState.Fills or SetupState.Replaces))
        {
            if(identity==null)return plan with{Problem=SetupProblem.NoVJoyIdentity};
            plan=plan with{AssumedDevice=identity.Assumed};
        }
        while(true)
        {
            var end=Finish(source,plan,active,copy,plan.Rows);
            if(end.Written.Count==0)return plan with{Problem=SetupProblem.NothingToDo};
            var conflicts=new List<SetupConflict>();var refused=Judge(plan,end,past,conflicts);
            if(conflicts.Count>0)return plan with{Problem=SetupProblem.CopyConflict,Conflicts=conflicts};
            if(refused.Count==0)return plan.Rows.All(x=>x.State is SetupState.AlreadyThere or SetupState.Blocked)&&copy!=null&&FileSet.Hash(end.Bytes)==copy.AfterHash?plan with{Problem=SetupProblem.NothingToDo}:plan;
            plan=plan with{Rows=plan.Rows.Select(x=>refused.Contains(x.ActionId)?x with{State=SetupState.Blocked}:x).ToArray()};
        }
    }
    static SetupRow[] Gone(IReadOnlyList<(SetupRow Row,Promise Promise)> promises,Finished end)=>[..promises.Where(x=>!x.Promise.In(end.Preset).There).Select(x=>x.Row)];

    /// <summary>
    /// Asks the finished copy what a flight would ask: about every route of this profile in it, and about every promise. Adds each conflicting pair once.
    /// Returns the actions of this profile that are refused for another reason. How another profile presses its action is not known here.
    /// </summary>
    static HashSet<string> Judge(SetupPlan plan,Finished end,Past past,List<SetupConflict> conflicts)
    {
        var map=new JoystickMap();map.Load(plan.Buttons);var refused=new HashSet<string>();
        void Add(string action,IEnumerable<string> others)
        {
            foreach(var other in others)if(!conflicts.Any(x=>x.ActionId==action&&x.OtherId==other||x.ActionId==other&&x.OtherId==action))conflicts.Add(new(action,other,Unnumbered(end.Preset,action,other)));
        }
        var inCopy=end.Written.Concat(plan.Rows.Where(x=>x.State==SetupState.AlreadyThere)).Select(x=>x.ActionId).Except(plan.Kept.Select(x=>x.ActionId)).ToHashSet();
        foreach(var control in DeviceTypes.Find(plan.Profile.DeviceTypeId)!.Controls)if(plan.Profile.Assignments.TryGetValue(control.Id,out var assignment)&&inCopy.Contains(assignment.ActionId))
        {
            var issues=Advisor.Refusals(control,assignment,plan.Profile,end.Preset,new(VJoyState.NotChecked,0,0),map);Add(assignment.ActionId,issues.Where(Advisor.IsConflict).Select(x=>x.OtherId!));
            if(!Advisor.IsSetUp(assignment,end.Preset,map)||issues.Any(x=>!Advisor.IsConflict(x)))refused.Add(assignment.ActionId);
        }
        foreach(var (_,promise) in past.OfCopy.Concat(past.InUse))if(promise.In(end.Preset) is{There:true} answer)Add(promise.Route.ActionId,answer.Others);
        return refused;
    }
    /// <summary>The one of the two whose vJoy slot names no device, when that is why they meet.</summary>
    static string? Unnumbered(BindingsSnapshot preset,string action,string other)
    {
        BindingKey[] Buttons(string id)=>[..preset.All.Where(x=>x.Id==id).SelectMany(x=>x.Slots).Select(x=>x.Main).Where(x=>x.IsVJoy)];
        var meet=Buttons(action).SelectMany(x=>Buttons(other).Where(y=>x.JoystickButton==y.JoystickButton&&(x.DeviceIndex==null||y.DeviceIndex==null||x.DeviceIndex==y.DeviceIndex)).Select(y=>(Mine:x.DeviceIndex,Other:y.DeviceIndex))).ToArray();
        return meet.Length==0?null:meet.All(x=>x is{Mine:null,Other:not null})?action:meet.All(x=>x is{Mine:not null,Other:null})?other:null;
    }

    sealed record SourceFile(byte[] Bytes,System.Xml.Linq.XElement Root,Version Version)
    {
        public (BindingSlot? Primary,BindingSlot? Secondary) Slots(string action){var pair=Root.Elements(action).SingleOrDefault();return (Read(pair?.Element("Primary")),Read(pair?.Element("Secondary")));}
        static BindingSlot? Read(System.Xml.Linq.XElement? slot)=>slot==null?null:BindingsReader.Slot(slot);
    }
    static SourceFile Source(SetupPlan plan)
    {
        var bytes=BindingsReader.ReadBytes(plan.SourceFile);
        var root=BindingsReader.ReadXml(bytes)??throw new InvalidDataException("Empty preset.");
        var version=BindingsReader.Written(root) is var written&&written.Major>0?written:BindingsReader.NameOf(plan.SourceFile).Version;
        return new(bytes,root,version??throw new SetupException(SetupProblem.SourceNotVersioned));
    }

    /// <summary>The receipt of the copy that may be updated, or null when the name is free.</summary>
    SetupReceipt? Copy(string folder,SetupPlan plan)
    {
        var receipts=Receipts(folder);
        if(receipts.Any(x=>x.State==ReceiptState.Unfinished))throw new SetupException(SetupProblem.UnfinishedWrite);
        // Windows checks no path beyond 260 characters. Found out half-way, the staged file could not be cleaned up.
        if(!AllowedName().IsMatch(plan.TargetPreset)||Path.Combine(folder,StagedName(plan.TargetFile,new string('0',32))).Length>=longestPath)throw new SetupException(SetupProblem.NameNotAllowed);
        var ours=receipts.FirstOrDefault(x=>BindingsReader.Same(x.PresetName,plan.TargetPreset));
        // A preset with this name in any file or version, including one Elite saved from our copy.
        var beside=Path.GetDirectoryName(plan.SourceFile)!;
        var taken=new[]{folder,beside}.Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(Directory.GetFiles).Where(x=>x.EndsWith(".binds",StringComparison.OrdinalIgnoreCase)&&Named(x,plan.TargetPreset)).ToArray();
        if(taken.Length==0)return null;
        if(ours==null)throw new SetupException(SetupProblem.NameTaken);
        return taken.Length==1&&BindingsReader.Same(taken[0],Path.Combine(folder,ours.FileName))&&BindingsReader.Same(ours.FileName,plan.TargetFile)&&HashOf(taken[0])==ours.AfterHash?ours:throw new SetupException(SetupProblem.ChangedSince);
    }
    static bool Named(string path,string preset)
    {
        var (stem,name,_)=BindingsReader.NameOf(path);
        if(BindingsReader.Same(stem,preset)||BindingsReader.Same(name,preset))return true;
        try{return BindingsReader.Same(BindingsReader.PresetOf(BindingsReader.ReadBytes(path))??"",preset);}catch(Exception ex) when(BindingsReader.CannotRead(ex)){return false;}
    }
    static string? HashOf(string path)=>File.Exists(path)?FileSet.Hash(BindingsReader.ReadBytes(path)):null;

    sealed record Controller(string Device,int? Index,bool Assumed);
    /// <summary>How this preset names our vJoy device. Null when its vJoy bindings disagree or name another one.</summary>
    static Controller? Identity(System.Xml.Linq.XElement root,int vjoyDevice)
    {
        var seen=root.Descendants().Where(x=>x.Attribute("Device")!=null).Select(x=>BindingsReader.Slot(x).Main).Where(x=>x.IsVJoy).Select(x=>x with{Key=""}).Distinct().ToArray();
        return seen.Length==0?new("vJoy",vjoyDevice,true):seen.Length==1&&seen[0].IsOn(vjoyDevice)?new(seen[0].Device,seen[0].DeviceIndex,false):null;
    }

    static (List<SetupRow> Rows,List<SetupRow> Kept) Rows(DeviceType device,CockpitProfile profile,BindingsSnapshot bindings,VJoyInfo vjoy,JoystickMap map,int? vjoyDevice,Controller? identity,SetupReceipt? copy)
    {
        var rows=new List<SetupRow>();var kept=new List<SetupRow>();var empty=new BindingSlot("",null,"",[]);
        foreach(var control in device.Controls)if(profile.Assignments.TryGetValue(control.Id,out var assignment))
        {
            var action=bindings.Actions.FirstOrDefault(x=>x.Id==assignment.ActionId);var button=map.Saved.GetValueOrDefault(assignment.ActionId);
            // The plan names one device. A button saved on another one would fire something else there.
            var elsewhere=assignment.Route==RouteKind.Joystick&&button!=null&&button.Device!=vjoyDevice;
            var after=assignment.Route==RouteKind.Joystick?button==null?null:new BindingSlot(identity?.Device??"vJoy",identity==null||elsewhere?button.Device:identity.Index,"Joy_"+button.Button,[]):
                assignment.Keys==null?null:new BindingSlot("Keyboard",null,assignment.Keys.Key,assignment.Keys.Modifiers.Select(x=>new BindingKey("Keyboard",null,x)).ToArray());
            // Whether vJoy runs right now does not matter for writing a saved number.
            var blocked=action==null||after==null||elsewhere||Advisor.Check(control,assignment,profile,bindings,vjoy,map).Any(x=>x.Blocks&&x.Kind is not(IssueKind.NoVJoy or IssueKind.VJoyNotChecked or IssueKind.VJoyBusy or IssueKind.VJoyAmbiguous));
            if(blocked){rows.Add(new(assignment.ActionId,action?.Primary,action?.Secondary,after??action?.Secondary??empty,SetupState.Blocked));continue;}
            var there=new[]{action!.Primary,action.Secondary}.FirstOrDefault(x=>Advisor.Fits(x,assignment,button));
            rows.Add(Row(action,there??after!,there!=null,copy));
        }
        // The copy serves every profile, so what earlier writes gave it stays.
        foreach(var old in copy?.Rows??[])
        {
            // The pilot's own preset has this route now, or needs its key or button.
            var action=bindings.Actions.FirstOrDefault(x=>x.Id==old.ActionId);var mine=rows.FirstOrDefault(x=>x.ActionId==old.ActionId);var own=Promise.Of(old,map.Saved).In(bindings);
            if(action==null||own.There||own.Others.Length>0||mine is{State:not SetupState.Blocked}||kept.Any(x=>x.ActionId==old.ActionId))continue;
            var row=Row(action,old.After,false,copy);
            if(mine==null)rows.Add(row);else if(row.State!=SetupState.Replaces)kept.Add(row);
        }
        return (rows,kept);
    }
    static SetupRow Row(GameAction action,BindingSlot after,bool there,SetupReceipt? copy)=>new(action.Id,action.Primary,action.Secondary,after,
        there||Standing(copy,action.Id,action.Primary,action.Secondary,after)?SetupState.AlreadyThere:action.Secondary!.IsEmpty?SetupState.Fills:SetupState.Replaces);
    /// <summary>The copy already has this slot, and the pilot's own preset still has what it had when they agreed to it.</summary>
    static bool Standing(SetupReceipt? copy,string action,BindingSlot? primary,BindingSlot? before,BindingSlot after)=>copy?.Rows.Any(x=>x.ActionId==action&&x.After.Equals(after)&&Equals(x.Primary,primary)&&Equals(x.Before,before))==true;

    /// <summary>The slots to write. Decided from the file and the consent, not from the row's label.</summary>
    static List<SetupRow> Chosen(SourceFile source,SetupPlan plan,SetupReceipt? copy,IReadOnlyCollection<SetupRow> agreed)
    {
        var chosen=new List<SetupRow>();
        foreach(var row in plan.Rows.Where(x=>x.State!=SetupState.Blocked).Concat(plan.Kept))
        {
            var (primary,secondary)=source.Slots(row.ActionId);
            if(primary==null||secondary==null||!primary.Equals(row.Primary)||!secondary.Equals(row.Before))throw new SetupException(SetupProblem.ChangedSince);
            if(row.After.Equals(primary)||row.After.Equals(secondary))continue;
            if(row.After.Chord==null&&(row.After.JoystickButton==null||!row.After.Main.IsVJoy))throw new ArgumentException("Only a key chord or a vJoy button can be written.");
            var inCopy=copy?.Rows.Any(x=>x.ActionId==row.ActionId&&x.After.Equals(row.After))==true;
            if(row.After.Main.IsVJoy&&!inCopy&&!(plan.VJoyDevice is {} device&&Identity(source.Root,device) is {} identity&&row.After.Device==identity.Device&&row.After.DeviceIndex==identity.Index))throw new SetupException(SetupProblem.ChangedSince);
            if(secondary.IsEmpty||agreed.Contains(row)||Standing(copy,row.ActionId,primary,secondary,row.After))chosen.Add(row);
        }
        return chosen;
    }

    static T Owned<T>(Func<T> take)
    {
        try{return take();}
        catch(TargetBusyException){throw new SetupException(SetupProblem.Busy);}
        catch(OtherLibraryException){throw new SetupException(SetupProblem.OtherLibrary);}
    }
    /// <summary>Elite's start file is read again each time. One that cannot be read may name anything.</summary>
    void NotInUse(string folder,string preset)
    {
        string[] lines;
        try{lines=BindingsReader.StartLines(folder);}catch(Exception ex) when(BindingsReader.CannotRead(ex)){throw new SetupException(SetupProblem.BindingsNotRead);}
        if(lines.Append(Now().PresetName).Any(x=>BindingsReader.Same(x,preset)))throw new SetupException(SetupProblem.CopyInUse);
    }
    BindingsSnapshot Now(){try{return readBindings();}catch(Exception){throw new SetupException(SetupProblem.BindingsNotRead);}}
    /// <summary>The plan still describes what Elite is set to use: the same selection, file and bytes.</summary>
    (SourceFile File,BindingsSnapshot Bindings) Active(SetupPlan plan)
    {
        var now=Now();
        if(now.State!=ReadState.Ready||now.PresetName!=plan.SourcePreset||now.Fingerprint!=plan.SourceFingerprint||!SamePath(now.File,plan.SourceFile))throw new SetupException(SetupProblem.ChangedSince);
        var source=Source(plan);
        return FileSet.Hash(source.Bytes)==now.FileHash?(source,now):throw new SetupException(SetupProblem.ChangedSince);
    }
    /// <summary>The last look before a move or delete.</summary>
    void StillAllowed(string folder,string preset,string target,string? expected,SetupProblem otherwise)
    {
        Closed();NotInUse(folder,preset);
        if(HashOf(target)!=expected)throw new SetupException(otherwise);
    }

    /// <summary>The one decision behind Preview and Write, on the finished bytes. Throws SetupException when nothing may be written.</summary>
    (Finished End,Past Past,SetupReceipt? Copy,SetupPreview Outcome) Decide(string folder,SetupPlan plan,IReadOnlyCollection<SetupRow> agreed)
    {
        var (source,active)=Active(plan);
        if(plan.TargetFile!=$"{plan.TargetPreset}.{source.Version}.binds")throw new SetupException(SetupProblem.ChangedSince);
        var copy=Copy(folder,plan);NotInUse(folder,plan.TargetPreset);
        // Another window may have written this copy since. Its slots are not in these rows, and writing them would take its work away.
        if((copy?.Number??0)!=plan.TargetReceipt||copy?.AfterHash!=plan.TargetHash)throw new SetupException(SetupProblem.ChangedSince);
        var end=Finish(source,plan,active,copy,agreed);
        if(end.Written.Count==0||FileSet.Hash(end.Bytes)==copy?.AfterHash)throw new SetupException(SetupProblem.NothingToDo);
        var past=Before(folder,copy,active,plan.Buttons);var conflicts=new List<SetupConflict>();var refused=Judge(plan,end,past,conflicts);
        if(conflicts.Count>0)throw new SetupException(SetupProblem.CopyConflict,conflicts);
        return refused.Count>0?throw new SetupException(SetupProblem.ChangedSince):(end,past,copy,new(){Leaves=Gone(past.OfCopy,end),NotCarried=Gone(past.InUse,end)});
    }
    /// <summary>What Write would do with this plan and these ticks. It writes nothing.</summary>
    public SetupPreview Preview(SetupPlan plan,IReadOnlyCollection<SetupRow> agreed)
    {
        lock(gate)
        {
            if(plan.Problem!=SetupProblem.None)return new(){Problem=plan.Problem,Conflicts=plan.Conflicts};
            try{Closed();var folder=CheckedFolder();Owned(()=>TargetTransaction.Check(folder,History));return Decide(folder,plan,agreed).Outcome;}
            catch(SetupException ex){return new(){Problem=ex.Problem,Conflicts=ex.Conflicts};}
            catch(Exception ex) when(BindingsReader.CannotRead(ex)){return new(){Problem=SetupProblem.BindingsNotRead};}
        }
    }

    /// <summary>An occupied slot is replaced only when its whole row, as the pilot saw it, is among the agreed ones. Others are left as they are. Throws SetupException when the plan no longer holds.</summary>
    public SetupReceipt Write(SetupPlan plan,IReadOnlyCollection<SetupRow> agreed)
    {
        lock(gate)
        {
            if(plan.Problem!=SetupProblem.None)throw new SetupException(plan.Problem,plan.Conflicts);
            Closed();var folder=CheckedFolder();Directory.CreateDirectory(History);Settle(folder);using var only=Owned(()=>new TargetTransaction(folder,History));
            // The answer is about the very bytes that are written below.
            var (end,past,copy,_)=Decide(folder,plan,agreed);var (rows,bytes)=(end.Written,end.Bytes);
            var target=GraphicsTarget.CheckedPath(Path.Combine(folder,plan.TargetFile));
            // What earlier writes gave stays on record for as long as the copy has it, also when the pilot's own preset provides it now.
            var given=rows.Select(x=>Promise.Of(x,plan.Buttons)).ToHashSet();var earlier=past.Rows.Where(x=>Promise.Of(x,plan.Buttons) is var promise&&promise.In(end.Preset).There&&given.Add(promise));
            var receipt=new SetupReceipt
            {
                Id=Guid.NewGuid().ToString("N"),Number=1+AllNumbers(),PresetName=plan.TargetPreset,FileName=plan.TargetFile,Folder=folder,SourcePreset=plan.SourcePreset,
                At=DateTimeOffset.UtcNow,BeforeHash=copy?.AfterHash,AfterHash=FileSet.Hash(bytes),Rows=rows.Concat(earlier).ToArray()
            };
            var own=GraphicsTarget.CheckedPath(Path.Combine(History,receipt.Id));Directory.CreateDirectory(own);
            if(copy!=null)
            {
                WriteNew(Path.Combine(own,"before.binds"),BindingsReader.ReadBytes(target));
                if(HashOf(Path.Combine(own,"before.binds"))!=receipt.BeforeHash)throw new SetupException(SetupProblem.ChangedSince);
            }
            // The receipt comes before the folder's marker and outlives it, so a marker always has a receipt that can clear it.
            Save(receipt);AfterStep?.Invoke("journal");
            only.Begin();AfterStep?.Invoke("marked");
            try
            {
                var temp=Temp(receipt);WriteNew(temp,bytes);AfterStep?.Invoke("staged");
                _=Active(plan);StillAllowed(folder,plan.TargetPreset,target,receipt.BeforeHash,copy==null?SetupProblem.NameTaken:SetupProblem.ChangedSince);
                File.Move(GraphicsTarget.CheckedPath(temp),GraphicsTarget.CheckedPath(target),copy!=null);AfterStep?.Invoke("moved");
                if(HashOf(target)!=receipt.AfterHash)throw new IOException("The written copy failed its check.");
                receipt=receipt with{State=ReceiptState.Written};Save(receipt);AfterStep?.Invoke("saved");
                only.Complete();AfterStep?.Invoke("cleared");
                return receipt;
            }
            catch{try{PutBack(receipt);only.Complete();}catch(Exception ex) when(ex is SetupException||BindingsReader.CannotRead(ex)){}throw;}
        }
    }

    /// <summary>Deletes the copy, or puts back what it held before this write. Only the latest write of a file, only while nobody else changed it and Elite does not use it.</summary>
    public void Undo(string receiptId)
    {
        lock(gate)
        {
            Closed();var folder=CheckedFolder();Directory.CreateDirectory(History);
            var known=Receipts(folder).Any(x=>x.Id==receiptId);Settle(folder);
            // The crash came after the file was back, so only the receipt was missing.
            if(known&&Receipts(folder).All(x=>x.Id!=receiptId))return;
            using var only=Owned(()=>new TargetTransaction(folder,History));
            var receipts=Receipts(folder);var receipt=receipts.FirstOrDefault(x=>x.Id==receiptId)??throw new ArgumentException("There is no such receipt to undo.");
            if(receipts.First(x=>BindingsReader.Same(x.FileName,receipt.FileName))!=receipt)throw new SetupException(SetupProblem.ChangedSince);
            var target=Path.Combine(folder,receipt.FileName);var now=HashOf(target);
            if(now!=null&&now!=receipt.BeforeHash)
            {
                if(now!=receipt.AfterHash&&receipt.State==ReceiptState.Unfinished)
                {
                    // Interrupted, and then changed by someone else. The file is theirs now. Holding on to it would block this folder for ever.
                    RemoveTemp(receipt);Save(receipt with{State=ReceiptState.Undone});only.Complete();throw new SetupException(SetupProblem.ChangedSince);
                }
                StillAllowed(folder,receipt.PresetName,target,receipt.AfterHash,SetupProblem.ChangedSince);
            }
            // From here a crash leaves an unfinished write, which the next look settles.
            Save(receipt with{State=ReceiptState.Unfinished});only.Begin();AfterStep?.Invoke("undoing");
            try{PutBack(receipt);}
            catch
            {
                // Nothing was moved, so the write stands as it did.
                try{if(HashOf(Path.Combine(folder,receipt.FileName))==receipt.AfterHash){Save(receipt);only.Complete();}}catch(Exception ex) when(BindingsReader.CannotRead(ex)){}
                throw;
            }
            AfterStep?.Invoke("undone");only.Complete();AfterStep?.Invoke("cleared");
        }
    }

    void PutBack(SetupReceipt receipt)
    {
        var target=GraphicsTarget.CheckedPath(Path.Combine(receipt.Folder,receipt.FileName));var temp=Temp(receipt);var now=HashOf(target);
        RemoveTemp(receipt);
        // Already back, or removed by the pilot: there is nothing to undo.
        if(now!=null&&now!=receipt.BeforeHash)
        {
            void Last()=>StillAllowed(receipt.Folder,receipt.PresetName,target,receipt.AfterHash,SetupProblem.ChangedSince);
            if(receipt.BeforeHash==null){Last();File.Delete(target);}
            else
            {
                var bytes=BindingsReader.ReadBytes(GraphicsTarget.CheckedPath(Path.Combine(History,receipt.Id,"before.binds")));
                if(FileSet.Hash(bytes)!=receipt.BeforeHash)throw new InvalidDataException("The backup of this copy failed its check.");
                WriteNew(temp,bytes);AfterStep?.Invoke("restaged");
                try{Last();File.Move(temp,target,true);}catch{File.Delete(temp);throw;}
            }
            AfterStep?.Invoke("restored");
            if(HashOf(target)!=receipt.BeforeHash)throw new IOException("The copy could not be put back.");
        }
        Save(receipt with{State=ReceiptState.Undone});
    }

    /// <summary>The active preset is a copy this app wrote. Elite may have saved it again since, under the same name.</summary>
    public bool IsOurs(BindingsSnapshot bindings)
    {
        if(bindings is not{State:ReadState.Ready,Editable:true})return false;
        lock(gate)try{return OurCopy(CheckedFolder(),bindings)!=null;}catch(SetupException){return false;}
    }

    /// <summary>The last copy while Elite does not use it, so that it is updated. Otherwise the first free name for a new one. Empty when nothing could be read.</summary>
    public string SuggestName(BindingsSnapshot bindings)
    {
        if(bindings.State!=ReadState.Ready)return "";
        var ours=IsOurs(bindings);
        lock(gate)
        {
            string folder;SourceFile source;
            var plan=new SetupPlan{SourcePreset=bindings.PresetName,SourceFile=bindings.File};
            try{folder=CheckedFolder();source=Source(plan);}catch(Exception ex) when(ex is SetupException||BindingsReader.CannotRead(ex)){return "";}
            bool Works(string name)
            {
                try{Copy(folder,plan with{TargetPreset=name,TargetFile=$"{name}.{source.Version}.binds"});NotInUse(folder,name);return true;}
                catch(SetupException ex){return ex.Problem==SetupProblem.UnfinishedWrite;}
                catch(Exception ex) when(BindingsReader.CannotRead(ex)){return false;}
            }
            if(Receipts(folder).FirstOrDefault() is {} last&&Works(last.PresetName))return last.PresetName;
            var number=1;var words=new string([..bindings.PresetName.Where(x=>char.IsAsciiLetterOrDigit(x)||x is ' ' or '-' or '_')]).Trim(' ','-','_');
            if(ours&&Numbered().Match(words) is{Success:true} parts){words=parts.Groups["name"].Value;number=int.Parse(parts.Groups["number"].Value);}
            else if(!ours)words=(words+" Console").Trim();
            var room=Math.Min(60,longestPath-1-Path.Combine(folder,StagedName($".{source.Version}.binds",new string('0',32))).Length);
            for(;number<1000;number++)
            {
                var end=number==1?"":" "+number;if(room<=end.Length)return "";
                var name=words[..Math.Min(words.Length,room-end.Length)].TrimEnd()+end;if(Works(name))return name;
            }
            return "";
        }
    }
    [GeneratedRegex(@"\A(?<name>.*\S) (?<number>[1-9][0-9]{0,2})\z",RegexOptions.CultureInvariant)]
    private static partial Regex Numbered();

    /// <summary>Beside the target, so the final move is atomic. The name is ours alone and Elite does not read it.</summary>
    static string Temp(SetupReceipt receipt)=>GraphicsTarget.CheckedPath(Path.Combine(receipt.Folder,StagedName(receipt.FileName,receipt.Id)));
    static string StagedName(string file,string id)=>file+".egc-"+id+".tmp";
    static void WriteNew(string path,byte[] bytes)
    {
        using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        stream.Write(bytes);stream.Flush(true);
    }
    void Save(SetupReceipt receipt)=>JsonIO.Save(GraphicsTarget.CheckedPath(Path.Combine(History,receipt.Id,"receipt.json")),receipt);
    int AllNumbers()=>Directory.GetDirectories(History).Length;
}
