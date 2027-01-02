using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using EliteGraphics.Core;

namespace EliteGraphics.App;

internal static class HistoryText
{
    public static string Summary(IReadOnlyList<HistoryChange> changes)=>changes.Count switch{0=>"Same values as the one before",1=>$"{changes[0].What}: {Short(changes[0].Before,changes[0].After)} → {Short(changes[0].After,changes[0].Before)}",var n=>$"{n} changes: "+string.Join(", ",changes.Select(x=>x.What).Distinct())};
    /// <summary>The first line says what it is. The rest counts only when that is the same.</summary>
    static string Short(string text,string other)=>text.Split('\n') is var lines&&lines[0]==other.Split('\n')[0]?string.Join(", ",lines):lines[0];
}

/// <summary>Undo, redo and versions of graphics presets.</summary>
public partial class MainWindow
{
    /// <summary>By preset. Steps live as long as the window, and go on past a save. An earlier version that is only opened has its own.</summary>
    readonly Dictionary<string,EditHistory<FileSet>> graphicsSteps=[];
    string openDocument="";
    EditHistory<FileSet> GraphicsSteps=>graphicsSteps.TryGetValue(openDocument,out var steps)?steps:graphicsSteps[openDocument]=new(same:FileSet.ByContent,copy:x=>x.Clone());
    FileSet DraftNow=>draftFiles??selectedFiles!;
    void RenderGraphicsSteps()
    {
        // A value that is still being typed is the first thing to take back.
        if(InlinePending)GraphicsTools.Show("the unfinished value",null);
        else GraphicsTools.Show(GraphicsSteps.CanUndo(DraftNow,FileSet.ByContent),GraphicsSteps.CanRedo(DraftNow,FileSet.ByContent));
    }
    void StepGraphics(bool back)=>Guard(()=>
    {
        if(viewingGame||selected==null)return;NoRecording();
        if(InlinePending){foreach(var row in terminalRows.Where(x=>x.Pending)){row.Input=row.Entry.Value;row.Error="";}RefreshDirty();return;}
        var steps=GraphicsSteps;var title=back?steps.CanUndo(DraftNow,FileSet.ByContent):steps.CanRedo(DraftNow,FileSet.ByContent);if(title==null)return;
        var was=terminalRows.ToDictionary(x=>(x.GameSource,x.Entry.Path),x=>x.Entry.Value);if((back?steps.StepBack(DraftNow):steps.StepForward(DraftNow)) is not {} next)return;
        ShowDraft(next);
        if(terminalRows.FirstOrDefault(x=>was.GetValueOrDefault((x.GameSource,x.Entry.Path))!=x.Entry.Value&&SettingsGrid.Items.Contains(x)) is {} changed){SettingsGrid.SelectedItem=changed;SettingsGrid.ScrollIntoView(changed);}
        StatusText.Text=(back?"Undone: ":"Done again: ")+title+". Saved versions and the game files are as they were.";
    });
    void ShowDraft(FileSet files)
    {
        files.Validate();_=GraphicsModel.ActiveFile(files);terminalRows=[];
        draftFiles=files;ClearOutcome();LoadDraftControls(files);RefreshDirty();UpdateInventory();
    }

    /// <summary>Ctrl+Z and Ctrl+Y belong to the editor on screen. A text field that has something of its own to take back goes first.</summary>
    void StepKeys(object sender,KeyEventArgs e){if(StepKey(e.Key,Keyboard.Modifiers,e.OriginalSource))e.Handled=true;}
    internal bool StepKey(Key key,ModifierKeys held,object? source)
    {
        var back=key==Key.Z&&held==ModifierKeys.Control;
        if(!back&&!(key==Key.Y&&held==ModifierKeys.Control||key==Key.Z&&held==(ModifierKeys.Control|ModifierKeys.Shift))||detailsOpen)return false;
        if(source is TextBoxBase {IsReadOnly:false} text&&(back?text.CanUndo:text.CanRedo))return false;
        if(module==ConsoleModule.Cockpit)return CockpitModule.Step(back);
        if(module!=ConsoleModule.Graphics||viewingGame||selected==null)return false;
        StepGraphics(back);return true;
    }

    void GraphicsHistory_Open(bool removed=false)=>Guard(()=>{HistoryWindow.Open(this,new GraphicsVersions(this),removed);});
    void RemovedPresets_Click(object sender,RoutedEventArgs e)=>GraphicsHistory_Open(removed:true);

    sealed class GraphicsVersions(MainWindow app) : IHistorySource
    {
        const string now="now";
        readonly ProfileStore store=app.store;readonly Dictionary<string,FileSet> read=[];
        /// <summary>The preset this window was opened for. A question on the way may save and open another one.</summary>
        readonly ProfileRevision? document=!app.viewingGame&&!app.currentWorkspace?app.selected:null;
        string Identity=>store.Identity(document!);
        ProfileRevision Head=>store.Heads().FirstOrDefault(x=>store.Identity(x)==Identity)??throw new InvalidOperationException("This preset is no longer in the library.");
        bool IsOpen=>!app.currentWorkspace&&app.selected!=null&&store.Identity(app.selected)==Identity;
        FileSet Files(string id)=>id==now?app.Edited():read.TryGetValue(id,out var files)?files:read[id]=store.Files(id);
        static string Short(ProfileRevision x)=>$"r{x.Number:000}";

        public string Kind=>"preset";
        public string Name=>document!=null&&store.Heads().Any(x=>store.Identity(x)==Identity)?document.Name:"";
        public string About=>"Every save of this preset. Runs in Performance stay with the version they were recorded with.";
        public string Damaged=>store.Unreadable.Count switch{0=>"",1=>"1 version in the library could not be read, so it is not listed. It was left as it is.",var n=>$"{n} versions in the library could not be read, so they are not listed. They were left as they are."};
        public IReadOnlyList<HistoryEntry> Entries()
        {
            read.Clear();whole.Clear();var all=store.History(document!.Id);var head=Head;var rows=new List<HistoryEntry>();
            if(app.IsDirty&&IsOpen)rows.Add(new(now,"Now",null,"Not saved",()=>Summary(app.selected!.Id,now)));
            for(var i=0;i<all.Count;i++)
            {
                var x=all[i];var before=i+1<all.Count?all[i+1]:null;
                var tags=new[]{x.Id==head.Id?"Newest":"",x.Id==app.selected!.Id&&x.Id!=head.Id?"Open":"",app.matches.Any(y=>y.Id==x.Id)?"Applied":"",x.Protected?"Protected baseline":"",x.Historical?"Needs migration":"",x.Mode=="FLAT"?"Flat":x.Mode,x.Notes.Trim().Split('\n')[0]};
                rows.Add(new(x.Id,Short(x),x.Created,string.Join("  ·  ",tags.Where(y=>y.Length>0)),()=>!CanRead(x.Id)?"Damaged. It was left as it is.":before==null?"First version":!CanRead(before.Id)?"The one before it is damaged.":Summary(before.Id,x.Id)));
            }
            return rows;
        }
        readonly Dictionary<string,bool> whole=[];
        public bool CanRead(HistoryEntry entry)=>CanRead(entry.Id);
        bool CanRead(string id)
        {
            if(id==now||whole.TryGetValue(id,out var known)&&known)return true;if(whole.ContainsKey(id))return false;
            try{_=Files(id);_=store.Definitions(id);return whole[id]=true;}catch(Exception ex) when(HistoryWindow.IsExpected(ex)){return whole[id]=false;}
        }
        string Summary(string before,string after)=>HistoryText.Summary(Between(before,after));
        public IReadOnlyList<HistoryChange> Between(HistoryEntry before,HistoryEntry after)=>Between(before.Id,after.Id);
        HistoryChange[] Between(string before,string after)
        {
            var defs=after==now?app.selectedDefinitions:store.Definitions(after);
            return [..ChangeReview.Between(Files(before),Files(after)).Select(x=>new HistoryChange(SettingsInventory.Label(SettingReference.Field(x.Path)),x.File,Readable(x,x.Before,defs),Readable(x,x.After,defs)))];
        }
        public string? CannotRestore(HistoryEntry entry)
        {
            if(entry.Id==now)return "";var head=Head;
            return head.Protected||head.Historical?"This preset has one version and stays as it is. Copy it to a new preset to change it.":entry.Id==head.Id?"This is the newest version.":null;
        }
        public bool Restore(HistoryEntry entry)
        {
            app.NoRecording();if(!app.ConfirmLeave())return false;
            // The question before may have saved a version, so the newest one is looked up after it.
            var head=Head;var version=store.Get(entry.Id);var files=store.Files(version.Id);var changes=ChangeReview.Between(store.Files(head.Id),files).ToList();if(head.Mode!=version.Mode)changes.Add(new("Preset metadata","Mode",head.Mode,version.Mode));
            if(changes.Count==0)throw new InvalidOperationException($"{Short(version)} has the same values as the newest version.");
            if(app.CreateChangeReview(changes,"REVIEW / RESTORE A VERSION",$"{version.Name} {Short(version)}",$"NEWEST, {Short(head)}","TO RESTORE","Restore as a new version","Saves to your preset library only. Later versions stay. Game settings are unchanged.",store.Definitions(version.Id)).ShowDialog()!=true)return false;
            // A draft saved as another preset on the way stays there. Undo then starts from the version that was the newest here.
            var before=IsOpen?app.DraftNow:store.Files(head.Id);var made=store.Restore(head.Id,version.Id);app.FinishSave(made);app.GraphicsSteps.Did("Restore "+Short(version),before,files);app.RenderHeader();
            app.StatusText.Text=$"{Short(version)} is restored as {Short(made)}. The game files are as they were.";return true;
        }
        public bool Copy(HistoryEntry entry)
        {
            app.NoRecording();var version=store.Get(entry.Id);var files=store.Files(version.Id);var defs=store.Definitions(version.Id);
            if(app.Prompt("Copy to a new preset","New preset name",$"{version.Name} {Short(version)}") is not {} name||!app.ConfirmLeave())return false;
            var notes=$"Copied from {version.Name} {Short(version)}.";if(!app.ReviewSave(files,files,name,version.Mode,notes,"SOURCE VERSION",definitions:defs))return false;
            app.FinishSave(store.Fork(name,version.Mode,files,defs,version.GameBuild,notes,version.Id,version.Historical));app.StatusText.Text=$"{name.Trim()} is a preset of its own, with its own history.";return true;
        }
        public (string,Func<bool>)? Extra(HistoryEntry entry)=>entry.Id==now||entry.Id==app.selected!.Id?null:("Open "+entry.Title,()=>app.OpenRevision(entry.Id));
        public IReadOnlyList<RemovedEntry> Removed()=>store.DeletedHeads().Select(x=>new RemovedEntry(x.Id,x.Name,$"{Short(x)}  ·  {(x.Mode=="FLAT"?"Flat":x.Mode)}  ·  {(store.History(x.Id).Count is 1?"1 version":store.History(x.Id).Count+" versions")}")).ToArray();
        public bool BringBack(RemovedEntry entry)
        {
            store.RestoreDeleted(entry.Id);if(app.filter!="ALL"&&store.Get(entry.Id).Mode!=app.filter)app.filter="ALL";app.RefreshLibrary();
            app.StatusText.Text=$"{entry.Name} is back in the list with its versions. Nothing was applied.";return true;
        }
    }
}
