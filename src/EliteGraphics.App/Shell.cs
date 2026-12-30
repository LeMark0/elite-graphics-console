using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using EliteGraphics.Core;

namespace EliteGraphics.App;

public sealed record SettingFact(string Label, string Value);

public partial class MainWindow
{
    enum ConsoleModule { Graphics, Performance }
    ConsoleModule module;
    bool detailsOpen;
    bool justApplied;
    readonly DispatcherTimer gameWatch=new(){Interval=TimeSpan.FromSeconds(3)};

    static Visibility Show(bool visible)=>visible?Visibility.Visible:Visibility.Collapsed;
    Brush Tone(string key)=>(Brush)FindResource(key);

    bool? ReadGameRunning()
    {
        try{return gameRunning();}
        catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception){return null;}
    }
    void WatchGame()
    {
        // The game writes its files while it runs, so both a start and an exit need a fresh read.
        gameWatch.Tick+=(_,_)=>{if(ReadGameRunning()!=gameIsRunning)RefreshLive();};
        gameWatch.Start();
        PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape&&detailsOpen){detailsOpen=false;RenderShell();RenderHeader();e.Handled=true;}};
    }

    void OpenModule(ConsoleModule target)
    {
        module=target;detailsOpen=false;ClearOutcome();RenderShell();RenderHeader();
        if(settings.LastModule==target.ToString())return;
        settings.LastModule=target.ToString();SaveSettings();
    }
    void RenderShell()
    {
        GraphicsModule.Visibility=Show(!detailsOpen&&module==ConsoleModule.Graphics);
        PerformanceModule.Visibility=Show(!detailsOpen&&module==ConsoleModule.Performance);
        FlightDetails.Visibility=Show(detailsOpen);
        GraphicsNav.IsChecked=!detailsOpen&&module==ConsoleModule.Graphics;
        PerformanceNav.IsChecked=!detailsOpen&&module==ConsoleModule.Performance;
        FlightAction.Text=detailsOpen?"Close  ×":"Details  ›";
        if(detailsOpen)RenderDetails();
        if(PerformanceModule.IsVisible)RenderRunComparison();
    }
    void GraphicsNav_Click(object sender,RoutedEventArgs e)=>Guard(()=>OpenModule(ConsoleModule.Graphics));
    void PerformanceNav_Click(object sender,RoutedEventArgs e)=>Guard(()=>OpenModule(ConsoleModule.Performance));
    void ChangeGraphics_Click(object sender,RoutedEventArgs e)=>Guard(()=>OpenModule(ConsoleModule.Graphics));
    void FlightStrip_Click(object sender,RoutedEventArgs e){detailsOpen=!detailsOpen;RenderShell();RenderHeader();}

    string GameState=>gameIsRunning switch{true=>"Elite is running",false=>"Elite is closed",null=>"Elite status unknown"};
    string UnsavedOwner=>currentWorkspace?"Current game settings":selected?.Name??"";

    (string Name,string Revision,string Note) DescribeNextFlight(bool draftApplied)
    {
        if(checkedGameFiles==null)return("Game files could not be read","","");
        if(BestMatch() is ProfileRevision match)
        {
            var older=heads.All(x=>x.Id!=match.Id);
            var same=matches.Select(IdentityOf).Distinct().Count()-1;
            return(match.Name,$"  r{match.Number:000}",older?"   older version":same>0?$"   +{same} with the same files":"");
        }
        return draftApplied?(UnsavedOwner,"","   unsaved changes applied"):("No matching preset","","");
    }
    void RenderFlight(bool dirty,bool draftApplied)
    {
        var (name,revision,note)=DescribeNextFlight(draftApplied);
        FlightGame.Text=GameState;FlightGame.Foreground=Tone(gameIsRunning==false?"TextMuted":"Attention");
        FlightName.Text=name;FlightName.Foreground=Tone(matches.Count>0||draftApplied?"Text":"Attention");FlightRevision.Text=revision;
        FlightNote.Text=recoveryNeeded?"   Interrupted apply. Restore previous files.":note;
        FlightSummary.Text=checkedGameFiles==null?checkedGameError:justApplied?"GRAPHICS   Just updated":"GRAPHICS   "+string.Join("  ·  ",ShortSettings());
        FlightSummary.Foreground=Tone(justApplied?"Cool":"TextMuted");
        FlightUnsaved.Text=dirty&&!draftApplied?"1 unsaved not included":"";
        UnsavedMark.Visibility=Show(dirty);
        System.Windows.Automation.AutomationProperties.SetName(GraphicsNav,dirty?"Graphics, unsaved changes":"Graphics");
        System.Windows.Automation.AutomationProperties.SetName(FlightStrip,$"Next flight. {GameState}. {name}{revision}{FlightNote.Text}. {FlightUnsaved.Text} {(detailsOpen?"Close":"Details")}");
        if(detailsOpen)RenderDetails();
    }

    IEnumerable<string> ShortSettings()
    {
        var facts=KeySettings().ToDictionary(x=>x.Label,x=>x.Value);
        yield return facts["Display mode"];
        if(facts["Display mode"]!="Flat")yield return "HMD "+facts["HMD image quality"];
        yield return facts["Anti-aliasing"];
        yield return "Planets "+facts["Planet texture size"];
    }
    IReadOnlyList<SettingFact> KeySettings()
    {
        if(checkedGameFiles==null)return [];
        string Read(Func<FileSet,string> read){try{var value=read(checkedGameFiles);return value.Length==0?"Unknown":value;}catch(Exception ex) when(ex is System.IO.InvalidDataException or KeyNotFoundException or InvalidOperationException){return "Unknown";}}
        string Quality(string field)=>Read(files=>GraphicsModel.Quality(files,field) is {Length:>0} raw?SettingsInventory.FormatValue(field,raw):"");
        string Texture(string feature)=>Read(files=>GraphicsModel.Texture(files,installedDefinitions,feature).Value is var value&&int.TryParse(value,out _)?value+" px":value);
        return
        [
            new("HMD image quality",Quality("HMDRenderTargetMultiplier")),new("Supersampling",Quality("SSAAMultiplier")),new("Anti-aliasing",Quality("AAMode")),
            new("Planet texture size",Texture("Planets")),new("Galaxy background texture size",Texture("GalaxyBackground")),
            new("Display mode",Read(files=>GraphicsModel.General(files,"StereoscopicMode") switch{""=>"","0"=>"Flat","3"=>"VR",var other=>$"Headset mode {other}"}))
        ];
    }
    void RenderDetails()
    {
        var draftApplied=DraftApplied();
        var (name,revision,note)=DescribeNextFlight(draftApplied);
        DetailsGame.Text=gameIsRunning switch
        {
            true=>"Elite is running and may still use older settings. It reads these files at the next start.",
            false=>"Elite is closed. It reads these files when it starts.",
            null=>"The console could not check whether Elite is running."
        }+" Checked at "+checkedAt.ToString("HH:mm:ss")+".";
        DetailsName.Text=name+revision;DetailsName.Foreground=Tone(matches.Count>0||draftApplied?"Cool":"Attention");
        DetailsMatch.Text=checkedGameFiles==null?checkedGameError:MatchSentence(draftApplied)+(recoveryNeeded?" An interrupted apply needs Restore previous apply.":"");
        DetailsSettings.ItemsSource=KeySettings();
        var evidence=checkedGameFiles==null?[]:EvidenceFor(checkedGameFiles.Hashes());
        DetailsRuns.ItemsSource=evidence;DetailsRunsNote.Text=(EvidenceSummary(evidence)+" "+BuildNote(evidence)).Trim();
        DetailsUnsaved.Text=IsDirty&&!draftApplied?$"Unsaved changes in {UnsavedOwner} are not included.":IsDirty?$"Unsaved changes in {UnsavedOwner} are applied, but not saved to a preset.":"No unsaved changes.";
        DetailsUnsaved.Foreground=Tone(IsDirty?"Attention":"TextMuted");
    }
}
