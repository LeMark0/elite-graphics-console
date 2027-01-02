using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using EliteGraphics.App.Cockpit;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App;

/// <summary>One module on the dashboard: what is true now, and at most one thing to look at.</summary>
public sealed record DashTile(string Symbol,string Module,string Title,string Line,string Problem){public string Caption=>Module.ToUpperInvariant();}
public sealed record DashRun(string Scenario,string Headline,string Note,bool IsEvidence);

/// <summary>The Next flight line, opened up. It repeats what the modules already know and changes nothing.</summary>
public partial class MainWindow
{
    const int DashRows=6;

    void RenderDetails()
    {
        StartChoice.IsChecked=settings.OpenLastSection;
        DetailsGame.Text=gameIsRunning switch
        {
            true=>"Elite is running and may still use older settings. It reads these files at the next start.",
            false=>"Elite reads these files when it starts.",
            null=>"The console could not check whether Elite is running."
        }+" Checked at "+checkedAt.ToString("HH:mm:ss")+".";
        Put(DashGraphics,GraphicsTile());DetailsSettings.Fill(KeySettings());
        RenderCockpitTile();
        var evidence=gameEvidence;Put(DashPerformance,PerformanceTile(evidence));
        DetailsRuns.Fill(evidence.Take(DashRows).Select(x=>new DashRun(x.Scenario,x.Headline,string.Join("  ·  ",new[]{x.Unit,x.Detail}.Where(y=>y.Length>0)),x.IsEvidence)).ToArray());
        DetailsRunsNote.Text=evidence.Count==0?"None yet. Runs with other settings can be compared.":EvidenceSummary(evidence);DashRunsPart.Visibility=Show(runs.Count>0);
    }
    void RenderCockpitTile()
    {
        Put(DashCockpit,CockpitTile());var rows=CockpitModule.AppliedSwitches;DetailsCockpit.Fill(rows.Take(DashRows).ToArray());
        DetailsCockpitNote.Text=rows.Count==0?"No switch does anything in flight until a profile is applied.":rows.Count>DashRows?$"{rows.Count-DashRows} more in Cockpit.":"";DetailsCockpitNote.Visibility=Show(DetailsCockpitNote.Text.Length>0);
    }
    static void Put(Button place,DashTile tile)
    {
        if(tile.Equals(place.Content))return;
        place.Content=tile;AutomationProperties.SetName(place,$"Open {tile.Module}. {string.Join(" ",new[]{tile.Title+".",tile.Line,tile.Problem}.Where(x=>x.Length>0))}");
    }

    DashTile GraphicsTile()
    {
        var draftApplied=DraftApplied();var (name,revision,note)=DescribeNextFlight(draftApplied);var last=revisions.FirstOrDefault(x=>x.Id==settings.LastAppliedRevisionId);
        var line=checkedGameFiles==null?"":matches.Count>0?"In the game files"+(note.Trim() is {Length:>0} more?", "+more:"")+".":draftApplied?"In the game files, not saved to a preset.":"No saved preset has the values in the game files.";
        var problem=recoveryNeeded?"An apply was interrupted. Open Graphics to restore the previous files.":checkedGameFiles==null?checkedGameError:
            matches.Count==0&&!draftApplied&&Drifted?"The game files changed outside the console"+(last==null?".":$" after {last.Name} r{last.Number:000} was applied."):
            IsDirty&&!draftApplied?$"Unsaved changes in {UnsavedOwner} are not included.":"";
        return new("graphics","Graphics",name+(revision.Trim() is {Length:>0} number?" "+number:""),line,problem);
    }
    DashTile CockpitTile()
    {
        var now=flight?.Now??new FlightSnapshot();var name=CockpitModule.AppliedName;var live=FlightWords.IsLive(now);
        // The panel is looked for only while Cockpit is on screen, so any other answer carries its time.
        var panel=CockpitModule.Device.Name+" "+(now.PanelsLookedAt==null?"not checked yet":(now.PanelsFound switch{0=>"not connected",1=>"connected",var n=>$"found {n} times, use only one"})+(now.State is FlightState.Starting or FlightState.On?"":$" at {now.PanelsLookedAt.Value.ToLocalTime():HH:mm}"));
        // Moving a switch helps only once everything else is there.
        var closed=now.Gates.Where(x=>!x.Ok).ToArray();var waits=closed.FirstOrDefault(x=>x.Gate!=Gate.FirstReport)??closed.FirstOrDefault();
        var problem=now.Stalled?FlightWords.NotAnswering(now):now.Held.Count>0?FlightWords.StillDown(now):now.State switch
        {
            FlightState.Stopping=>"No new key or button is sent. The console is still letting go.",
            FlightState.Starting or FlightState.On when !now.Ready=>"Nothing is sent now. "+(waits==null?"":FlightWords.Reason(waits,CockpitModule.TitleOf(waits.Subject))),
            FlightState.Stopped when now.Cause!=StopCause.User=>FlightWords.Stopped(now.Cause)+" Turn the switches on again in Cockpit.",
            _=>CockpitModule.DamagedNote is {Length:>0} damaged?damaged:CockpitModule.AppliedIsOlder?"A newer save of this profile is not applied.":CockpitModule.UnsavedCount switch{0=>CockpitModule.ControllerNote,1=>"1 unsaved change is not included.",var n=>$"{n} unsaved changes are not included."}
        };
        return new("switch","Cockpit",name??"No applied profile",$"{panel}. {(now.Stalled?"Not answering":now.Held.Count>0?"Switches off":FlightWords.Short(now))}.",problem);
    }
    DashTile PerformanceTile(IReadOnlyList<ScenarioEvidence> evidence)
    {
        var notes=runDrafts.Count switch{0=>"",1=>"Notes of 1 run are not saved.",var n=>$"Notes of {n} runs are not saved."};
        if(recorder?.Run is {} run)return new("performance","Performance","Recording",$"{run.ProfileName}, {run.Scenario}, since {run.Started.ToLocalTime():HH:mm}.",notes);
        if(runsError.Length>0)return new("performance","Performance","Run history unknown","",runsError);
        if(evidence.Where(x=>x.Run!=null).MaxBy(x=>x.Run!.Started) is not {} latest)
            return new("performance","Performance","No runs with these settings",checkedGameFiles==null?"The game files could not be read.":"Performance is unknown until you test them.",notes);
        return new("performance","Performance",(latest.Headline+" "+latest.Unit).Trim(),$"{latest.Scenario}, latest run with these settings.",notes.Length>0?notes:BuildNote(evidence));
    }
    /// <summary>Opens a module and puts the keyboard where the module begins. It applies, starts and stops nothing.</summary>
    void OpenFromDashboard(ConsoleModule target,RadioButton nav){if(target==ConsoleModule.Cockpit)CockpitNav_Click(nav,new());else OpenModule(target);nav.Focus();}
    void DashGraphics_Click(object sender,RoutedEventArgs e)=>Guard(()=>OpenFromDashboard(ConsoleModule.Graphics,GraphicsNav));
    void DashCockpit_Click(object sender,RoutedEventArgs e)=>Guard(()=>OpenFromDashboard(ConsoleModule.Cockpit,CockpitNav));
    void DashPerformance_Click(object sender,RoutedEventArgs e)=>Guard(()=>OpenFromDashboard(ConsoleModule.Performance,PerformanceNav));
    void CloseDashboard()
    {
        // Inside the page, focus would vanish with it.
        if(FlightDetails.IsKeyboardFocusWithin)FlightStrip.Focus();
        detailsOpen=false;RenderShell();RenderHeader();Guard(Remember);
    }
    void StartChoice_Click(object sender,RoutedEventArgs e)
    {
        var before=settings.OpenLastSection;
        Guard(()=>{try{settings.OpenLastSection=StartChoice.IsChecked==true;SaveSettings();}catch{settings.OpenLastSection=before;throw;}});
        StartChoice.IsChecked=settings.OpenLastSection;
    }
    void Dashboard_Click(object sender,RoutedEventArgs e){if(detailsOpen)CloseDashboard();else{detailsOpen=true;RenderShell();RenderHeader();}}
}
