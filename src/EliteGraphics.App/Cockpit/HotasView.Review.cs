using System.Windows;
using System.Windows.Controls;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>All kept changes together, on their way into a copy of the preset.</summary>
public partial class HotasView
{
    BindingsSetup? setup;CockpitFlight? flight;SetupReceipt? receipt;MapPlan? plan;
    bool reviewing,typedName;string copyName="";
    /// <summary>Hands over the writer. Called again when the game folder changes.</summary>
    internal void Connect(BindingsSetup setup,CockpitFlight flight){this.setup=setup;this.flight=flight;typedName=false;if(link!=null)Read();}
    /// <summary>Only looks. An unfinished write is settled when the pilot writes or undoes, never by history or by opening a page.</summary>
    void Recall()=>receipt=setup?.Look();
    bool IsLive=>flight!=null&&FlightWords.IsLive(flight.Now);
    /// <summary>A copy with changes for a stick or throttle that Elite does not use yet.</summary>
    internal bool CanUndo=>receipt is {State:ReceiptState.Written,MapChanges.Count:>0}&&!receipt.IsActive(map);
    /// <summary>The copy has everything that is kept. Only the choice in Elite is left.</summary>
    bool IsWritten=>CanUndo&&(kept.Changes.Count==0||plan is {Problem:SetupProblem.NothingToDo}&&plan.TargetPreset==receipt!.PresetName);
    internal int KeptCount=>kept.Changes.Count;
    /// <summary>The copy that waits to be chosen in Elite, or nothing.</summary>
    internal string WaitingCopy=>IsWritten?receipt!.PresetName:"";
    internal void OpenReview(){StopPressing();pick=null;reviewing=true;Recall();MakePlan();Render();ReviewBack.Focus();}
    void CloseReview()=>reviewing=false;
    void CloseReview_Click(object sender,RoutedEventArgs e){CloseReview();Render();}
    void Reread_Click(object sender,RoutedEventArgs e){Read();Changed?.Invoke();}
    /// <summary>The switches started or stopped. They read the preset while they are on, so the copy has to wait.</summary>
    internal void FlightMoved(){if(reviewing)Render();}

    void MakePlan()
    {
        if(setup==null||map.State!=ReadState.Ready)return;
        if(!typedName)copyName=setup.SuggestNameFor(map);
        plan=copyName.Length==0?null:setup.PlanMap(map,kept,panel,copyName);
    }
    void TakeBack_Click(object sender,RoutedEventArgs e)=>Try(()=>{if(((FrameworkElement)sender).DataContext is ChangeLine line)KeepInstead("Take back "+line.Title,MapEditor.Revert(map,kept,[line.Id]).Draft);});
    void KeepInstead(string title,MapDraft next){Change(title,next);Recall();MakePlan();Render();ReviewBack.Focus();Changed?.Invoke();}
    void CopyName_Changed(object sender,TextChangedEventArgs e){if(rendering)return;typedName=true;copyName=CopyName.Text.Trim();MakePlan();Render();}
    void Write_Click(object sender,RoutedEventArgs e)=>Try(()=>
    {
        if(IsLive||setup==null||plan is not {Problem:SetupProblem.None})return;
        try
        {
            var reviewed=(Setup:link.Setup(map).Id,Draft:kept,Panel:panel);receipt=setup.WriteMap(plan,()=>link.HoldIfStill(map,reviewed.Setup,reviewed.Draft,reviewed.Panel));var done=$"{receipt.PresetName} is written. Your own preset was not changed.";
            // The copy is there whatever becomes of the version.
            try{link.KeepVersion(map,"",VersionOrigin.Written);Ours();}catch(Exception ex){done+=" No version was kept: "+ex.Message;}
            host.Say(done);
        }
        catch(SetupException ex){host.Say(FlightWords.Problem(ex.Problem));}
        typedName=false;Read();if(IsWritten)UndoButton.Focus();Changed?.Invoke();
    });
    void Undo_Click(object sender,RoutedEventArgs e)=>Try(()=>
    {
        if(IsLive||setup==null||receipt==null)return;
        // A copy changed after a crash is not ours to put back. Undo only forgets it.
        if(receipt.State==ReceiptState.Unfinished){try{setup.Undo(receipt.Id);}catch(SetupException ex) when(ex.Problem==SetupProblem.ChangedSince){}host.Say("The changed copy was left as it is. You can write a new one.");}
        else try{setup.Undo(receipt.Id);host.Say("The copy is back to what it was before. Your changes are still kept here.");}catch(SetupException ex){host.Say(FlightWords.Problem(ex.Problem));}
        typedName=false;Recall();Read();ReviewBack.Focus();Changed?.Invoke();
    });

    void RenderReview()
    {
        var count=kept.Changes.Count;var written=IsWritten;var live=IsLive;
        ReviewCount.Text=count==0?"Nothing is waiting here.":written?"In the copy":count==1?"1 change for Elite":$"{count} changes for Elite";
        ReviewGroups.Fill(kept.Changes.GroupBy(x=>Action(x.Id.ActionId)?.Mode??GameMode.Unknown).OrderBy(x=>x.Key).Select(x=>new LineGroup<ChangeLine>(InputWords.Mode(x.Key),x.Select(y=>Line(y)).ToArray())).ToArray());
        var sections=map.Presets.FirstOrDefault(x=>x.Name==map.PresetName)?.Sections??[];var where=sections.Count is 0 or 4?"":" for "+string.Join(", ",sections.Select(InputWords.Section));
        WriteTitle.Text=written?$"Choose {receipt!.PresetName} in Elite":count==0?"No copy to write":"Put them into a copy?";
        WriteText.Text=written?$"The copy is written. In Elite, open Options › Controls and choose {receipt!.PresetName}{where}. Then come back here.":count==0?"Change what a control does first.":$"The console writes a separate copy of {map.PresetName}. Your own preset is not changed, and Elite uses the copy only when you choose it{where}.";
        Naming.Visibility=Shown(!written&&count>0);if(CopyName.Text.Trim()!=copyName)CopyName.Text=copyName;
        ReviewFindings.Fill(written||count==0?[]:Findings((plan?.Findings??[]).Where(x=>!x.Inherited).ToArray(),null));
        var ready=plan?.Problem==SetupProblem.None;
        string Names(IEnumerable<string> ids)=>string.Join(", ",ids.Distinct().Select(TitleOf));
        WriteLeaves.Text=!ready||written?"":(plan!.Leaves.Count==0?"":"This update takes out what an earlier one put in the copy: "+Names(plan.Leaves.Select(x=>x.Id.ActionId))+". ")+(plan.PanelLeaves.Count==0?"":"The copy will not have these switches of the PZ55: "+Names(plan.PanelLeaves.Select(x=>x.ActionId))+". Set them up again in Use in flight.");
        WriteWarning.Text=written||count==0?"":live?"Stop the switches before you change the copy.":plan==null?"Enter a name for the copy.":plan.Problem==SetupProblem.CopyConflict?string.Join(" ",plan.Conflicts.Select(x=>$"In this copy, {TitleOf(x.ActionId)} from the PZ55 and {TitleOf(x.OtherId)} would react to the same key or button."))+" Change one of them, or use another name for the copy.":ready||plan.Problem is SetupProblem.StaleChange or SetupProblem.MapConflict&&ReviewFindings.HasItems?"":plan.Problem==SetupProblem.SectionNotRead?$"Elite’s preset for {string.Join(", ",plan.NotRead.Select(InputWords.Section))} cannot be read, so a conflict there could go unseen. Your changes stay kept here. Nothing is written until that preset is there and whole.":FlightWords.Problem(plan.Problem);
        WriteButton.Visibility=Shown(!written&&count>0);WriteButton.Content=plan?.UpdatesCopy==true?"Update the copy":"Write the copy";WriteButton.IsEnabled=ready&&!live;
        UndoButton.Visibility=Shown(receipt is {State:ReceiptState.Written or ReceiptState.Unfinished}&&!receipt.IsActive(map)&&(receipt.MapChanges.Count>0||receipt.State==ReceiptState.Unfinished));UndoButton.IsEnabled=!live;
    }
}
