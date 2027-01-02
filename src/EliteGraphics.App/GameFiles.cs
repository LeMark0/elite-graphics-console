using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using EliteGraphics.Core;

namespace EliteGraphics.App;

/// <summary>One preset in the list. Highlight is the open one, Applied means its files equal the game files, Pending is unfinished business.</summary>
public sealed class PresetRow(ProfileRevision revision,string identity) : INotifyPropertyChanged
{
    string applied="",pending="";
    public ProfileRevision Revision => revision;
    public string Identity => identity;
    public string Name => revision.Name;
    public string Meta => $"r{revision.Number:000}  ·  {(revision.Mode=="FLAT"?"Flat":revision.Mode)}{(revision.Protected?"  ·  Protected baseline":"")}{(revision.Historical?"  ·  Needs migration":"")}";
    public string Applied { get => applied; set { if(applied==value)return;applied=value;Changed(nameof(Applied));Changed(nameof(Spoken)); } }
    public string Pending { get => pending; set { if(pending==value)return;pending=value;Changed(nameof(Pending));Changed(nameof(Spoken)); } }
    public string Spoken => string.Join(", ",new[]{Name,Meta.Replace("  ·  ",", "),Applied,Pending}.Where(x=>x.Length>0));
    public override string ToString()=>Spoken;
    public event PropertyChangedEventHandler? PropertyChanged;
    void Changed(string name)=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(name));
}

public partial class MainWindow
{
    bool viewingGame;
    /// <summary>The editor holds a preset the pilot has not opened: the one loaded behind the game files at start.</summary>
    bool unopened;
    ProfileRevision? OpenPreset=>unopened||currentWorkspace?null:selected;
    FileSet? checkedGameFiles;
    string checkedGameError="Not checked yet.",checkedKey="",checkedFiles="";
    DateTime checkedAt;
    bool? gameIsRunning;
    bool recoveryNeeded;
    byte[] installedDefinitions=[];
    string installedBuild="Unknown",definitionsHash="",definitionsError="";
    IReadOnlyList<ProfileRevision> revisions=[],heads=[],matches=[];
    IReadOnlyList<PresetRow> presetRows=[];
    Dictionary<string,string> identities=[];
    Dictionary<(string Source,string Path),SettingEntry> gameEntries=[];
    List<TerminalSetting> gameRows=[];

    void RefreshLive()
    {
        var wasRunning=gameIsRunning;checkedGameFiles=null;checkedGameError="";gameIsRunning=ReadGameRunning();
        try
        {
            if(!Directory.Exists(settings.Paths.Graphics))throw new IOException("Graphics folder not found. Set it in Paths.");
            var files=FileSet.Read(settings.Paths.Graphics);files.Validate();
            checkedGameFiles=files;liveFingerprint=files.Fingerprint();ReadInstalledDefinitions();
        }
        catch(Exception ex){checkedGameError="Unable to read the game files: "+ex.Message;}
        try{recoveryNeeded=apply.List().Any(x=>x.State=="Prepared");}catch(Exception ex){StatusText.Text="Apply history could not be read: "+ex.Message;}
        checkedAt=DateTime.Now;
        var key=checkedGameFiles==null?"unreadable":liveFingerprint+definitionsHash+installedBuild;
        var changed=key!=checkedKey;
        if(changed)
        {
            evidenceKey="";ClearOutcome();ReadGameEvidence();
            var files=checkedGameFiles==null?"unreadable":liveFingerprint;
            if(checkedFiles.Length>0)StatusText.Text=files==checkedFiles?definitionsError.Length>0?definitionsError:"Elite's definitions file was read again.":checkedGameFiles==null?"The game files can no longer be read.":"The game files changed. The values shown are the current ones.";
            checkedFiles=files;
            // The key is kept only after everything built from it succeeded, so the next check retries a failure.
            try{IndexGameFiles();UpdateInventory();checkedKey=key;}
            catch(Exception ex){checkedKey="";gameEntries=[];gameRows=[];StatusText.Text="The game values could not be listed: "+ex.Message;}
        }
        if(wasRunning!=null&&gameIsRunning!=wasRunning)StatusText.Text=GameState+(gameIsRunning==true?". Apply and Edit a copy wait until it is closed.":".");
        RenderHeader();
        if((changed||wasRunning!=gameIsRunning)&&PerformanceModule.IsVisible)RenderRunComparison();
        if(wasRunning!=gameIsRunning&&flight!=null)CockpitModule.Flight.Reread();
    }
    /// <summary>Definitions that are damaged or cannot be read hide resolved values only. The saved values stay readable.</summary>
    void ReadInstalledDefinitions()
    {
        installedDefinitions=[];installedBuild="Unknown";definitionsHash="unreadable";definitionsError="";const string effect=", so texture sizes and some quality names are unknown.";
        try
        {
            installedBuild=settings.Paths.Build();var bytes=settings.Paths.ReadDefinitions();definitionsHash=FileSet.Hash(bytes);
            if(bytes.Length>0)_=XmlIO.Read(bytes);installedDefinitions=bytes;
        }
        catch(System.Xml.XmlException){definitionsError="Elite's definitions file is damaged"+effect;}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){definitionsError="Elite's definitions file could not be read"+effect;}
    }
    void IndexGameFiles()
    {
        matches=checkedGameFiles==null?[]:FindMatches(checkedGameFiles.Hashes());
        gameEntries=[];
        if(checkedGameFiles==null)return;
        foreach(var entry in SettingsInventory.Build(checkedGameFiles,installedDefinitions,true,true))gameEntries[(entry.Source,entry.Path)]=entry;
        foreach(var entry in EffectiveEntries(checkedGameFiles,installedDefinitions))gameEntries[(Resolved,entry.Path)]=entry;
    }
    IReadOnlyList<ProfileRevision> FindMatches(IReadOnlyDictionary<string,string> hashes)=>revisions.Where(x=>RunEvidence.SameFiles(x.Hashes,hashes)).ToArray();
    ProfileRevision? BestMatch()=>Best(matches);
    /// <summary>Several presets can hold the same files: the last applied one names them, then the open one, then the latest.</summary>
    ProfileRevision? Best(IReadOnlyList<ProfileRevision> found)=>found.FirstOrDefault(x=>x.Id==settings.LastAppliedRevisionId)??
        found.FirstOrDefault(x=>x.Id==OpenPreset?.Id)??found.FirstOrDefault(x=>heads.Any(h=>h.Id==x.Id))??found.FirstOrDefault();
    bool DraftApplied()
    {
        if(selected==null||checkedGameFiles==null||!IsDirty)return false;
        try{return Edited().Fingerprint()==liveFingerprint;}catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or InvalidDataException){return false;}
    }
    bool Drifted=>checkedGameFiles!=null&&settings.LastAppliedFingerprint.Length>0&&settings.LastAppliedFingerprint!=liveFingerprint;
    string MatchSentence(bool draftApplied)
    {
        if(checkedGameFiles==null)return checkedGameError;
        if(BestMatch() is ProfileRevision match)return $"Same as {match.Name} r{match.Number:000}"+(heads.All(x=>x.Id!=match.Id)?", an older version.":".");
        if(draftApplied)return $"Same as your unsaved changes in {UnsavedOwner}.";
        var last=revisions.FirstOrDefault(x=>x.Id==settings.LastAppliedRevisionId);
        return "No saved preset has these values."+(Drifted?" They changed outside the console"+(last==null?".":$" after {last.Name} r{last.Number:000} was applied."):"");
    }

    string IdentityOf(ProfileRevision revision)=>identities.TryGetValue(revision.Id,out var known)?known:store.Identity(revision);
    void SyncSource()
    {
        var before=loading;loading=true;
        ProfilesList.SelectedItem=viewingGame||currentWorkspace||selected==null?null:((IEnumerable<PresetRow>)ProfilesList.ItemsSource).FirstOrDefault(x=>x.Revision.Id==selected.Id);
        GameFilesButton.IsChecked=viewingGame;WorkspaceButton.IsChecked=!viewingGame&&currentWorkspace;WorkspaceButton.Visibility=Show(currentWorkspace);
        loading=before;
    }
    /// <summary>Shows the game files without touching the editor, its draft or a pending edit.</summary>
    void ShowGameFiles(){viewingGame=true;ClearOutcome();MainTabs.SelectedItem=ConfigureTab;SyncSource();BuildGameRows();ShowTerminalRows();RenderHeader();}
    void ShowEditor(){viewingGame=unopened=false;MainTabs.SelectedItem=ConfigureTab;SyncSource();ShowTerminalRows();RenderHeader();}
    void GameFiles_Click(object sender,RoutedEventArgs e)=>Guard(()=>{ShowGameFiles();RefreshLive();});
    void Workspace_Click(object sender,RoutedEventArgs e)=>Guard(ShowEditor);
    void ReviewLast_Click(object sender,RoutedEventArgs e)=>Guard(()=>{if(revisions.FirstOrDefault(x=>x.Id==settings.LastAppliedRevisionId) is ProfileRevision last&&OpenRevision(last.Id,exact:true))Apply_Click(sender,e);});

    /// <summary>Opens a saved revision in the editor. False means the current draft was kept. Exact also replaces a draft of the same revision.</summary>
    bool OpenRevision(string id,bool exact=false)
    {
        var revision=revisions.FirstOrDefault(x=>x.Id==id)??throw new InvalidOperationException("This revision is no longer in the library.");
        if(currentWorkspace||selected?.Id!=id||exact&&IsDirty)
        {
            if(!ConfirmLeave()){SyncSource();return false;}
            LoadProfile(revision);
        }
        else ShowEditor();
        OpenModule(ConsoleModule.Graphics);return true;
    }

    void ClearOutcome(){justApplied=false;SetOutcome("");}
    void SetOutcome(string text,bool restore=false,bool warning=false){OutcomeText.Text=text;OutcomeText.Foreground=Tone(warning?"Attention":"Cool");OutcomeRestore.Visibility=Show(restore);OutcomeBar.Visibility=Show(text.Length>0);}

    void RenderHeader()
    {
        if(AppliedLabel==null||settings==null)return;
        FileSet? draft=null;string? error=null;
        if(selected!=null)try{draft=Edited();}catch(Exception ex){error=ex.Message;}
        var dirty=IsDirty;var editing=!viewingGame&&selected!=null;
        var draftApplied=dirty&&draft!=null&&checkedGameFiles!=null&&draft.Fingerprint()==liveFingerprint;
        SettingsSearch.IsEnabled=CategoryBox.IsEnabled=InspectOlder.IsEnabled=InspectDefaults.IsEnabled=!editing||!InlinePending;
        HeaderApplyButton.Visibility=PresetActions.Visibility=Show(editing);EditCopyButton.Visibility=Show(!editing);
        if(recoveryNeeded)SetOutcome("An apply was interrupted. "+(gameIsRunning==false?"Restore":"Close Elite, then restore")+" the previous files before continuing.",restore:true,warning:true);
        if(editing){RenderEditorHeader(draft,error,dirty);RenderGraphicsSteps();}else RenderGameHeader(draftApplied);
        RenderRail(dirty,draftApplied);RenderFlight(dirty,draftApplied);
        RenderEvidence(editing?draft:checkedGameFiles);
        RenderRecordTarget();
    }
    void RenderGameHeader(bool draftApplied)
    {
        ProfileTitle.Text="Game files";ProfileSubtitle.Text="What Elite reads when it starts. Read-only here: open a preset or edit a copy to change the values.";
        AppliedLabel.Text=checkedGameFiles==null?"UNREADABLE":"READ-ONLY";AppliedLabel.Foreground=Tone(checkedGameFiles==null?"Attention":"Cool");AppliedBadge.Background=Tone("CoolPanel");
        LiveStatus.Text=MatchSentence(draftApplied)+(checkedGameFiles!=null?" Checked at "+checkedAt.ToString("HH:mm:ss")+".":"");
        LiveStatus.Foreground=Tone(matches.Count>0||draftApplied?"Cool":"Attention");
        var builtIn=checkedGameFiles==null||GraphicsModel.General(checkedGameFiles,"PresetName") is "Custom" or ""?"":GraphicsModel.General(checkedGameFiles,"PresetName");
        DirtyStatus.Text=string.Join(" ",new[]{definitionsError,builtIn.Length>0?$"Elite uses its built-in {builtIn} preset, so its quality values are not in these files. Select Custom in Elite once to edit them here.":"",gameIsRunning==true?"Elite is running and may still use older settings. Close it to edit a copy.":""}.Where(x=>x.Length>0));
        EditCopyButton.IsEnabled=checkedGameFiles!=null&&gameIsRunning!=true;
        EditCopyButton.ToolTip=gameIsRunning==true?"Close Elite first.":"Opens these values as unsaved current settings. No preset is created and the game files stay as they are.";
        var last=Drifted&&matches.Count==0&&!draftApplied?revisions.FirstOrDefault(x=>x.Id==settings.LastAppliedRevisionId):null;
        GameFilesActions.Visibility=Show(last!=null);
        if(last!=null){ReviewLastButton.Content=$"Review {last.Name} r{last.Number:000}";ReviewLastButton.IsEnabled=gameIsRunning!=true;ReviewLastButton.ToolTip="Compare the last applied preset with the game files before applying it again.";}
    }
    void RenderEditorHeader(FileSet? draft,string? error,bool dirty)
    {
        GameFilesActions.Visibility=Visibility.Collapsed;
        var known=draft!=null&&checkedGameFiles!=null;var same=known&&draft!.Fingerprint()==liveFingerprint;
        var latest=!currentWorkspace&&heads.Any(p=>p.Id==selected!.Id);
        ProfileTitle.Text=selected!.Name+(dirty?" *":"");
        ProfileSubtitle.Text=currentWorkspace?"Current game settings · captured from saved files · not saved as a preset":
            $"Revision {selected.Number:000}{(latest?"":", an earlier version")} · {selected.Mode} · {selected.Created.ToLocalTime():dd MMM yyyy HH:mm} · {selected.GameBuild} · {(selected.Protected?"Protected original / edit a derivative":selected.Status)}";
        AppliedLabel.Text=error!=null?"FINISH EDITING":!known?"STATUS UNKNOWN":same?"APPLIED":"NOT APPLIED";
        AppliedLabel.Foreground=Tone(same?"Cool":error!=null||!known?"Attention":"Text");AppliedBadge.Background=Tone(same?"CoolSelected":"Control");
        LiveStatus.Text=(!known?error??checkedGameError:same?"These values are in the game files.":"These values are not in the game files.")+
            (gameIsRunning==true?same?" Elite is running and may still use older settings.":" Close Elite to apply them.":gameIsRunning==null?" The console could not check whether Elite is running.":"")+
            (known&&Drifted?" The game files changed outside the console.":"")+(checkedGameFiles!=null&&error==null?" Checked at "+checkedAt.ToString("HH:mm:ss")+".":"");
        LiveStatus.Foreground=Tone(same?"Cool":!known?"Attention":"TextMuted");
        DirtyStatus.Text=!dirty||error!=null?"":currentWorkspace?"Unsaved changes. Save as a preset to keep them.":
            selected.Protected?"Unsaved changes. This baseline is protected: fork it to keep them.":!latest?"Unsaved changes. This is an earlier revision: fork it to keep them.":"Unsaved changes. Update this preset or fork a new one.";
        HeaderApplyButton.IsEnabled=known&&!same&&gameIsRunning!=true&&!selected.Historical;
        HeaderApplyButton.ToolTip=error??(selected.Historical?"Migrate this historical preset first.":same?"The game files already hold these values.":gameIsRunning==true?"Close Elite first.":"Review and apply the displayed values with Elite closed. No preset is created or updated.");
        SaveCurrentButton.Visibility=Show(currentWorkspace);ForkPresetButton.Visibility=Show(!currentWorkspace);
        UpdatePresetButton.Visibility=Show(!currentWorkspace&&dirty);DiscardButton.Visibility=Show(dirty);
        UpdatePresetButton.IsEnabled=dirty&&!selected.Protected&&!selected.Historical&&latest&&error==null;
        SaveCurrentButton.IsEnabled=ForkPresetButton.IsEnabled=error==null;DiscardButton.IsEnabled=dirty;DeletePresetButton.IsEnabled=!currentWorkspace;
    }
    void RenderRail(bool dirty,bool draftApplied)
    {
        GameFilesNote.Text=checkedGameFiles==null?"Could not be read":"Read when Elite starts";
        WorkspaceNote.Text=dirty?draftApplied?"Unsaved changes, applied":"Unsaved changes":"Editable copy, not a preset";
        var identity=selected==null||currentWorkspace?null:presetRows.FirstOrDefault(x=>x.Revision.Id==selected.Id)?.Identity??IdentityOf(selected);
        foreach(var row in presetRows)
        {
            var open=row.Identity==identity;
            row.Applied=matches.Any(x=>x.Id==row.Revision.Id)?"Applied":"";
            row.Pending=string.Join("  ·  ",new[]
            {
                open&&dirty?draftApplied?"Unsaved changes, applied":"Unsaved changes":"",
                row.Applied.Length==0&&matches.Any(x=>IdentityOf(x)==row.Identity)?"Newer save not applied":"",
                open&&selected!.Id!=row.Revision.Id?$"r{selected.Number:000} is open":""
            }.Where(x=>x.Length>0));
        }
        var shown=((IEnumerable<PresetRow>?)ProfilesList.ItemsSource)?.ToArray()??[];
        FilterNote.Text=presetRows.Count==0?"No presets yet.":filter=="ALL"?"":$"{shown.Length} of {presetRows.Count} shown."+(identity!=null&&shown.All(x=>x.Identity!=identity)?$" {selected!.Name} is still open.":"");
    }
}
