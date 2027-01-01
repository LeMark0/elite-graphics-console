using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using EliteGraphics.Core;

namespace EliteGraphics.App;

public sealed record RunCell(ScenarioEvidence Evidence, double BestFps, Brush BarBrush)
{
    public bool IsEvidence => Evidence.IsEvidence;
    public string Headline => Evidence.Headline;
    public string Unit => Evidence.Unit;
    public string Detail => Evidence.Detail;
    public string Observation => Evidence.Observation;
    double Share => Evidence.AverageFps is double fps && BestFps > 0 ? Math.Clamp(fps / BestFps, 0, 1) : 0;
    public GridLength BarFilled => new(Share, GridUnitType.Star);
    public GridLength BarRest => new(1 - Share, GridUnitType.Star);
    public Visibility BarVisibility => Evidence.AverageFps != null ? Visibility.Visible : Visibility.Collapsed;
    public Visibility OpenVisibility => Evidence.Run != null ? Visibility.Visible : Visibility.Collapsed;
    public string OpenName => "Open run: " + Evidence.Scenario;
}
public sealed record RunPlace(string Scenario, RunCell A, RunCell? B);
public sealed record TestedDifference(string Setting, string A, string B);
public sealed record RunNotes(string Scenario, string Runtime, string Overlay, string Visual);

public partial class MainWindow
{
    const string NoRuns="No runs with these settings. Performance is unknown until you test them.";
    IReadOnlyList<BenchmarkRun> runs=[];
    string runsError="",evidenceKey="",testedA="",testedB="",untested="";
    bool listingRuns;
    readonly Dictionary<string,double?> peaks=[];
    /// <summary>Runs with the settings in the game files. Worked out when either is read, so a screen that shows them reads nothing.</summary>
    IReadOnlyList<ScenarioEvidence> gameEvidence=[];
    void ReadGameEvidence()=>gameEvidence=checkedGameFiles==null?[]:EvidenceFor(checkedGameFiles.Hashes());
    readonly Dictionary<string,RunNotes> runDrafts=[];

    void ReadRuns()
    {
        evidenceKey="";
        try{runs=benchmarks.List();runsError="";}
        catch(Exception ex) when(ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException){runs=[];runsError="Run history could not be read: "+ex.Message;}
        ReadGameEvidence();
    }
    double? PeakOf(BenchmarkRun run)
    {
        if(peaks.TryGetValue(run.Id,out var known))return known;
        try{var peak=Peak(benchmarks.Samples(run.Id));if(run.Ended!=null)peaks[run.Id]=peak;return peak;}
        catch(IOException ex){StatusText.Text="GPU samples of a run could not be read: "+ex.Message;return null;}
    }
    IReadOnlyList<ScenarioEvidence> EvidenceFor(IReadOnlyDictionary<string,string> hashes)=>RunEvidence.Scenarios(RunEvidence.For(runs,hashes),PeakOf);
    string EvidenceSummary(IReadOnlyList<ScenarioEvidence> evidence)=>runsError.Length>0?runsError:evidence.Count==0?NoRuns:
        evidence.Any(x=>x.AverageFps!=null)?"FPS comes from imported PresentMon frame times.":evidence.Any(x=>x.Run!.Mode!="FLAT")?"Headset FPS is not measured. GPU memory is for the whole GPU.":"FPS is not measured. GPU memory is for the whole GPU.";

    string BuildNote(IEnumerable<ScenarioEvidence> evidence)=>evidence.Any(x=>x.IsEvidence&&x.Run!.GameBuild!=installedBuild)?"Some runs are from another game build.":"";

    void RenderEvidence(FileSet? files)
    {
        EvidencePanel.Visibility=Show(ConfigureTab.IsSelected);
        var key=files==null?"none"+viewingGame:RunEvidence.Key(files.Hashes());
        if(key==evidenceKey)return;
        evidenceKey=key;
        var evidence=files==null?[]:EvidenceFor(files.Hashes());var shown=evidence.Take(3).ToList();
        if(shown.Count is >0 and <3)
        {
            var mode=evidence[0].Run!.Mode;
            shown.AddRange(runs.Where(x=>x.Mode==mode).Select(RunEvidence.Place).Distinct(StringComparer.OrdinalIgnoreCase).Where(x=>evidence.All(e=>!e.Scenario.Equals(x,StringComparison.OrdinalIgnoreCase))).Take(3-shown.Count).Select(x=>new ScenarioEvidence(x,null,0,null)));
        }
        EvidenceList.ItemsSource=shown;EvidenceList.Visibility=Show(shown.Count>0);
        EvidenceNote.Text=(evidence.Any(x=>x.IsEvidence&&x.AverageFps==null)?evidence.Any(x=>x.Run!.Mode!="FLAT")?"    Headset FPS not measured":"    FPS not measured":"")+(BuildNote(shown) is {Length:>0} build?"    "+build:"")+(evidence.Count>3?$"    {evidence.Count-3} more in Performance":"");
        EvidenceEmpty.Text=shown.Count>0?"":runsError.Length>0?runsError:files==null?viewingGame?"The game files could not be read.":"Finish the current edit to see runs for these values.":NoRuns;
    }

    void RenderRunComparison()
    {
        var tested=RunEvidence.Tested(runs,revisions);var liveKey=checkedGameFiles==null?"":RunEvidence.Key(checkedGameFiles.Hashes());
        if(tested.All(x=>x.Key!=testedA))testedA=(tested.FirstOrDefault(x=>x.Key==liveKey)??tested.FirstOrDefault(x=>x.Key!=testedB)??tested.FirstOrDefault())?.Key??"";
        var a=tested.FirstOrDefault(x=>x.Key==testedA);
        if(tested.All(x=>x.Key!=testedB))testedB=(tested.FirstOrDefault(x=>x.Key!=testedA&&x.Mode==a?.Mode)??tested.FirstOrDefault(x=>x.Key!=testedA))?.Key??"";
        var b=tested.FirstOrDefault(x=>x.Key==testedB);
        listingRuns=true;TestedA.ItemsSource=TestedB.ItemsSource=tested;TestedA.SelectedItem=a;TestedB.SelectedItem=b;listingRuns=false;

        RunsEmpty.Visibility=Show(a==null);RunsComparison.Visibility=Show(a!=null);
        RunsEmptyText.Text=runsError.Length>0?runsError:runs.Count==0?"No runs recorded yet. Put a saved preset in the game files, fly the same route each time, and record it.":"The recorded runs have no file hashes, so they cannot be linked to settings. They are listed under Record.";
        var idle=heads.Where(x=>runs.All(run=>!RunEvidence.SameFiles(x.Hashes,run.ActualHashes))).Select(x=>$"{x.Name} r{x.Number:000}").ToArray();
        NotRunText.Text=runsError.Length>0||idle.Length==0?"":"Not run: "+string.Join(", ",idle)+".";
        if(a==null){RunsCaption.Text="Runs are grouped by scenario and linked to the exact files they were recorded with.";return;}

        var left=RunEvidence.Scenarios(a.Runs,PeakOf);var right=b==null?[]:RunEvidence.Scenarios(b.Runs,PeakOf);
        var best=left.Concat(right).Max(x=>x.AverageFps)??0;
        RunCell Cell(IReadOnlyList<ScenarioEvidence> evidence,string place,TestedSettings owner)=>new(RunEvidence.At(evidence,place),best,Tone(owner.Key==liveKey?"Cool":"TextMuted"));
        RunPlaces.ItemsSource=left.Concat(right).Select(x=>x.Scenario).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x=>RunEvidence.At(left,x).IsEvidence&&RunEvidence.At(right,x).IsEvidence).Select(x=>new RunPlace(x,Cell(left,x,a),b==null?null:Cell(right,x,b))).ToArray();
        RunsCaption.Text="Runs are grouped by scenario and linked to the exact files they were recorded with."+
            (best>0?" FPS is the average of Elite's own frames on a flat screen; the longest bar is the highest average here.":"")+
            (a.Mode!="FLAT"||b is {Mode:not "FLAT"}?" VR runs record whole-GPU load, not headset FPS.":"");
        string[] Shown(Func<BenchmarkRun,string> fact)=>left.Concat(right).Where(x=>x.IsEvidence).Select(x=>fact(x.Run!)).Distinct().ToArray();
        RunsWarning.Text=string.Join(" ",new[]
        {
            untested.Length>0?untested+" has no runs yet, so another tested preset is shown.":"",
            b==null?"Only one set of settings has runs.":"",
            checkedGameFiles!=null&&tested.All(x=>x.Key!=liveKey)?"The game files match no tested settings. These runs describe other settings.":"",
            b!=null&&a.Mode!=b.Mode?"One side is VR and the other is flat, so the figures are not comparable.":"",
            Shown(x=>x.GameBuild) is {Length:>1} builds?$"Recorded on different game builds: {string.Join(", ",builds)}.":"",
            Shown(x=>x.Hardware).Length>1?"Recorded on different hardware.":""
        }.Where(x=>x.Length>0));
        RenderTested(a,liveKey,TestedAState,TestedASame,TestedAInfo,TestedAActions,OpenA,ApplyA);RenderTested(b,liveKey,TestedBState,TestedBSame,TestedBInfo,TestedBActions,OpenB,ApplyB);
        RenderTestedDifferences(a,b);
    }
    void RenderTested(TestedSettings? tested,string liveKey,TextBlock state,TextBlock same,TextBlock info,WrapPanel actions,Button open,Button applyButton)
    {
        actions.Visibility=Show(tested!=null);
        if(tested==null){state.Text=same.Text=info.Text="";return;}
        var applied=tested.Key==liveKey;var newer=tested.Revision==null?null:heads.FirstOrDefault(x=>IdentityOf(x)==IdentityOf(tested.Revision)&&x.Id!=tested.Revision.Id);
        state.Text=applied?"Applied":"";var twins=Twins(tested.Revision);same.Text=twins.Length==0?"":"Same files as "+twins+".";
        info.Text=$"Last run {tested.Latest.Started.ToLocalTime().ToString("d MMM yyyy",CultureInfo.InvariantCulture)} · build {tested.Latest.GameBuild}"+(newer==null?"":$" · r{newer.Number:000} is newer");
        open.IsEnabled=tested.Revision!=null;open.ToolTip=tested.Revision==null?"This revision is no longer in the library.":"Open the exact revision these runs recorded.";
        applyButton.Visibility=Show(!applied);applyButton.IsEnabled=tested.Revision is {Historical:false}&&gameIsRunning!=true;
        applyButton.ToolTip=gameIsRunning==true?"Close Elite first.":tested.Revision==null?"This revision is no longer in the library.":tested.Revision.Historical?"Migrate this historical preset first.":"Open this revision and compare it with the game files before anything is written.";
    }
    void RenderTestedDifferences(TestedSettings a,TestedSettings? b)
    {
        TestedDifferences.ItemsSource=null;
        if(b==null){TestedNote.Text="Record a run with another preset to compare settings.";return;}
        if(a.Key==b.Key){TestedNote.Text="Both columns show the same files.";return;}
        if(a.Revision==null||b.Revision==null){TestedNote.Text="Settings cannot be compared: a tested revision is no longer in the library.";return;}
        try
        {
            ComparisonSource Source(ProfileRevision x)=>new(x.Name,store.Files(x.Id),store.Definitions(x.Id));
            var rows=PresetComparison.Build([Source(a.Revision),Source(b.Revision)],false,true).Select(x=>new TestedDifference(x.Setting,x.Cells[0].Value,x.Cells[1].Value)).ToArray();
            TestedDifferences.ItemsSource=rows;TestedNote.Text=rows.Length>0?"":"No differences in the resolved settings. Graphics, Compare shows the raw files.";
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or JsonException or UnauthorizedAccessException or InvalidOperationException){TestedNote.Text="Settings cannot be compared: "+ex.Message;}
    }
    void Tested_Changed(object sender,SelectionChangedEventArgs e)
    {
        if(listingRuns||((ComboBox)sender).SelectedItem is not TestedSettings tested)return;
        untested="";if(sender==TestedA)testedA=tested.Key;else testedB=tested.Key;
        Guard(RenderRunComparison);
    }
    ProfileRevision TestedRevision(bool first)=>((first?TestedA:TestedB).SelectedItem as TestedSettings)?.Revision??throw new InvalidOperationException("This revision is no longer in the library.");
    void OpenTested_Click(object sender,RoutedEventArgs e)=>Guard(()=>OpenRevision(TestedRevision(sender==OpenA).Id,exact:true));
    void ApplyTested_Click(object sender,RoutedEventArgs e)=>Guard(()=>{if(OpenRevision(TestedRevision(sender==ApplyA).Id,exact:true))Apply_Click(sender,e);});
    /// <summary>Game files on the left, the displayed settings on the right when they are something else.</summary>
    void CompareRuns_Click(object sender,RoutedEventArgs e)=>Guard(()=>
    {
        var other=!detailsOpen&&!viewingGame&&selected!=null&&evidenceKey.Contains(':')&&(checkedGameFiles==null||evidenceKey!=RunEvidence.Key(checkedGameFiles.Hashes()));
        ShowComparison(other?evidenceKey:"",other&&runs.All(x=>RunEvidence.Key(x.ActualHashes)!=evidenceKey)?ProfileTitle.Text.TrimEnd(' ','*')+(IsDirty?" with unsaved changes":""):"");
    });
    void CompareRun_Click(object sender,RoutedEventArgs e)=>Guard(()=>{if(selectedRun is {ActualHashes.Count:>0})ShowComparison(RunEvidence.Key(selectedRun.ActualHashes),"");});
    void ShowComparison(string key,string missing)
    {
        testedA="";testedB=key;untested=missing;
        if(checkedGameFiles!=null&&key==RunEvidence.Key(checkedGameFiles.Hashes()))testedB="";
        PerformanceTabs.SelectedItem=CompareRunsTab;OpenModule(ConsoleModule.Performance);
    }
    void OpenGameFiles_Click(object sender,RoutedEventArgs e)=>Guard(()=>{ShowGameFiles();OpenModule(ConsoleModule.Graphics);});
    /// <summary>Latest saved versions with byte-equal files. A run counts for each of them.</summary>
    string Twins(ProfileRevision? revision)=>revision==null?"":string.Join(", ",heads.Where(x=>x.Id!=revision.Id&&RunEvidence.SameFiles(x.Hashes,revision.Hashes)).Select(x=>$"{x.Name} r{x.Number:000}"));
    void RecordRun_Click(object sender,RoutedEventArgs e)=>PerformanceTabs.SelectedItem=RecordTab;
    void OpenRun_Click(object sender,RoutedEventArgs e)
    {
        if((sender as FrameworkElement)?.DataContext is not RunCell{Evidence.Run:BenchmarkRun run})return;
        PerformanceTabs.SelectedItem=RecordTab;RunsList.SelectedItem=RunsList.Items.OfType<BenchmarkRun>().FirstOrDefault(x=>x.Id==run.Id);
    }
    void RunPreset_Click(object sender,RoutedEventArgs e)=>Guard(()=>{if(selectedRun!=null&&RunEvidence.Measured(selectedRun,revisions) is ProfileRevision measured)OpenRevision(measured.Id,exact:true);});

    ProfileRevision? RecordingRevision(IReadOnlyDictionary<string,string> live){var found=FindMatches(live);return found.FirstOrDefault(x=>x.Id==OpenPreset?.Id)??Best(found);}
    void RenderRecordTarget()
    {
        RecordingMark.Visibility=Show(recorder!=null);
        var target=checkedGameFiles==null?null:RecordingRevision(checkedGameFiles.Hashes());
        RecordTarget.Text=recorder!=null?"Recording with "+recorder.Run.ProfileName+".":checkedGameFiles==null?checkedGameError:
            target==null?"The game files match no saved preset. Save or apply one before you record.":
            $"A new run is linked to {target.Name} r{target.Number:000}, which is in the game files."+(Twins(target) is {Length:>0} twins?$" The same files are saved as {twins}, so the run counts there too.":"")+
            (OpenPreset is ProfileRevision opened&&!RunEvidence.SameFiles(opened.Hashes,target.Hashes)?$" {opened.Name} r{opened.Number:000} is open in Graphics but is not in the game files.":"");
        RecordButton.IsEnabled=recorder!=null||target!=null;OpenGameFiles.Visibility=Show(recorder==null&&target==null&&checkedGameFiles!=null);
        if(recorder==null)RecordingText.Text=target==null?"":RecordingText.Text.Length==0?"Ready.":RecordingText.Text;
        RunCompareButton.IsEnabled=selectedRun is {ActualHashes.Count:>0};
        RecordTarget.Foreground=Tone(recorder!=null||target!=null?"Text":"Attention");
        RunPresetButton.IsEnabled=selectedRun!=null&&RunEvidence.Measured(selectedRun,revisions)!=null;
        RunPresetButton.ToolTip=RunPresetButton.IsEnabled?"Open the saved revision with the files this run recorded":"No saved preset has the files this run recorded.";
    }

    RunNotes TypedNotes=>new(ScenarioBox.Text,RuntimeBox.Text,OverlayBox.Text,VisualBox.Text);
    static RunNotes SavedNotes(BenchmarkRun run)=>new(run.Scenario,run.RuntimeNotes,run.OverlayObservations,run.VisualNotes);
    void WireRunNotes(){foreach(var box in new[]{ScenarioBox,RuntimeBox,OverlayBox,VisualBox})box.TextChanged+=(_,_)=>RenderRunNotes();}
    void RenderRunNotes()=>RunNotesStatus.Text=!listingRuns&&selectedRun!=null&&TypedNotes!=SavedNotes(selectedRun)?"Unsaved notes for this run.":"";
    /// <summary>Keeps notes that were typed but not saved when another run is opened.</summary>
    void KeepRunNotes()
    {
        if(selectedRun==null)return;
        if(TypedNotes!=SavedNotes(selectedRun))runDrafts[selectedRun.Id]=TypedNotes;else runDrafts.Remove(selectedRun.Id);
    }
    void ShowRunNotes(BenchmarkRun run)
    {
        var notes=runDrafts.GetValueOrDefault(run.Id,SavedNotes(run));if(notes==SavedNotes(run))runDrafts.Remove(run.Id);
        listingRuns=true;ScenarioBox.Text=notes.Scenario;RuntimeBox.Text=notes.Runtime;OverlayBox.Text=notes.Overlay;VisualBox.Text=notes.Visual;listingRuns=false;
        RenderRunNotes();
    }
    void SaveRunNotes(BenchmarkRun run,RunNotes notes)
    {
        // Write a copy first: a failed write must leave the open run equal to what is on disk.
        benchmarks.Save(run with{Scenario=notes.Scenario,RuntimeNotes=notes.Runtime,OverlayObservations=notes.Overlay,VisualNotes=notes.Visual});
        run.Scenario=notes.Scenario;run.RuntimeNotes=notes.Runtime;run.OverlayObservations=notes.Overlay;run.VisualNotes=notes.Visual;runDrafts.Remove(run.Id);
    }
    bool ConfirmRunNotes(){KeepRunNotes();return runDrafts.Count==0||CreateRunNotesDialog().ShowDialog()==true;}
    Window CreateRunNotesDialog()
    {
        var window=Dialog("Unsaved run notes",780,300);window.SizeToContent=SizeToContent.Height;window.MinHeight=0;var panel=new StackPanel{Margin=new Thickness(24)};window.Content=panel;
        panel.Children.Add(new TextBlock{Text="YOU HAVE UNSAVED RUN NOTES",Foreground=Tone("Amber"),FontSize=20,Margin=new Thickness(0,0,0,14)});
        panel.Children.Add(new TextBlock{Text=string.Join("\n",runDrafts.Keys.Select(id=>runs.FirstOrDefault(x=>x.Id==id)?.DisplayName??"Current run")),Margin=new Thickness(0,0,0,10)});
        panel.Children.Add(new TextBlock{Text="Discard removes only the notes you typed. The recorded samples stay.",Style=(Style)FindResource("Muted"),Margin=new Thickness(0,0,0,18)});
        var error=new TextBlock{Name="RunNotesError",Foreground=Tone("Attention"),Margin=new Thickness(0,0,0,12)};panel.Children.Add(error);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};panel.Children.Add(actions);
        var keep=new Button{Name="KeepRunNotesOpen",Content="Keep editing",IsCancel=true,IsDefault=true};actions.Children.Add(keep);
        var discard=new Button{Name="DiscardRunNotes",Content="Discard notes and close"};discard.Click+=(_,_)=>window.DialogResult=true;actions.Children.Add(discard);
        var save=new Button{Name="SaveRunNotes",Content="Save notes and close",Style=(Style)FindResource("Primary")};actions.Children.Add(save);
        save.Click+=(_,_)=>{try{foreach(var (id,notes) in runDrafts.ToArray())SaveRunNotes(recorder?.Run.Id==id?recorder.Run:benchmarks.List().First(x=>x.Id==id),notes);window.DialogResult=true;}catch(Exception ex){error.Text="Could not save: "+ex.Message;}};
        window.ContentRendered+=(_,_)=>keep.Focus();return window;
    }
}
