using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

internal enum FlightStage { Apply, Setup, Check, Use }
internal sealed record StageCard(FlightStage Stage,string Title,string State,bool Done,bool Chosen){public string Spoken=>Title+", "+State;}
internal sealed record ChangeRow(string Name,string Now,string After);
internal sealed class SetupLine(SetupRow row,string name,bool allow,int? vjoy)
{
    public SetupRow Row=>row;
    public string Name=>name;
    public string Primary=>row.Primary is {IsEmpty:false} primary?primary.Label:"Empty";
    public string After=>row.State==SetupState.AlreadyThere&&row.After.Equals(row.Primary)?"Not needed":row.State==SetupState.AlreadyThere?Says(row,vjoy)+(row.After.Equals(row.Before)?", already there":", in the copy"):row.State==SetupState.Blocked?(row.After.IsEmpty?"":Says(row,vjoy)+", ")+"not written":(row.Before is {IsEmpty:false}?"":"Empty  →  ")+Says(row,vjoy);
    /// <summary>The same button number can exist on two vJoy devices, so the device is named wherever it is known. A preset may leave it out, and then the saved button knows it.</summary>
    internal static string Says(SetupRow row,int? vjoy)=>row.After.JoystickButton is {} button?"JOY "+button+((row.After.DeviceIndex??vjoy) is {} device?$" · vJoy {device}":""):row.After.Label;
    /// <summary>The device number stays with its name when the line wraps.</summary>
    public string Shown=>After.Replace("vJoy ","vJoy\u00a0");
    public string ReplaceText=>"Replace "+row.Before?.Label+" in the copy";
    public Visibility ReplaceShown=>row.State==SetupState.Replaces?Visibility.Visible:Visibility.Collapsed;
    public bool Allow{get;set;}=allow;
}
internal sealed record CheckRow(string ActionId,string Title,string Help,bool Confirmed,bool CanConfirm,RouteConfirmation? Route);
internal sealed record GateRow(string Name,string State);

/// <summary>The way from a saved profile to switches that work in Elite. Only Turn switches on can lead to a key or a button.</summary>
public partial class FlightView : UserControl
{
    /// <summary>The exact rows the pilot ticked. Another row, source or copy needs a new tick.</summary>
    readonly HashSet<SetupRow> agreed=[];
    CockpitStore store=null!;CockpitSources sources=null!;CockpitHost host=null!;CockpitFlight flight=null!;BindingsSetup setup=null!;DeviceType device=null!;
    CockpitProfile? profile;BindingsSnapshot bindings=null!;VJoyInfo vjoy=null!;SetupPlan? plan;IReadOnlyList<SetupRow>? drawnRows;SetupProblem? drawnFor;SetupReceipt? receipt;FlightStage stage;string copyName="",named="";bool typedName,rendering;
    internal event Action? Closed,Touched;
    public FlightView(){InitializeComponent();notBegunBeat.Tick+=(_,_)=>{if(ReferenceEquals(flight.Now,notBegun))return;NotBegun(null);Render();};}

    internal void Start(CockpitStore store,CockpitSources sources,CockpitHost host,CockpitFlight flight,BindingsSetup setup,DeviceType device){this.store=store;this.sources=sources;this.host=host;this.flight=flight;this.setup=setup;this.device=device;}
    internal void Open(CockpitProfile profile)
    {
        this.profile=profile;agreed.Clear();drawnRows=null;typedName=false;Read();KeepNumbers();
        Read();stage=Enum.GetValues<FlightStage>().First(x=>x==FlightStage.Use||!IsDone(x));Render();
    }
    internal void Reread(){if(!IsVisible||profile==null)return;profile=store.Profiles(device.Id).FirstOrDefault(x=>x.Id==profile.Id)??profile;var late=vjoy.State!=VJoyState.Ready;Read();if(late&&vjoy.State==VJoyState.Ready){KeepNumbers();Read();}Render();}
    /// <summary>A joystick route saved without vJoy has no number until vJoy is there.</summary>
    void KeepNumbers()
    {
        foreach(var value in profile!.Assignments.Values.Where(x=>x.Route==RouteKind.Joystick))_=store.Joystick.ButtonFor(value.ActionId,bindings,vjoy);
        try{store.KeepNumbers(profile);}catch(Exception ex){host.Say(ex.Message);}
    }
    void Read()
    {
        bindings=sources.Bindings();vjoy=sources.VJoy();receipt=setup.Last();
        // A typed name was for a copy of the preset that was there.
        if(bindings.State==ReadState.Ready){if(named!=bindings.PresetName)typedName=false;named=bindings.PresetName;}
        if(!typedName)copyName=setup.SuggestName(bindings);
        MakePlan();
    }
    void MakePlan()
    {
        var before=plan;planned=new(profile!,false,store.Joystick.Saved);plan=copyName.Length==0?null:setup.Plan(profile!,bindings,vjoy,store.Joystick,copyName);
        if(before?.TargetFile!=plan?.TargetFile||before?.SourceFile!=plan?.SourceFile||before?.SourceFingerprint!=plan?.SourceFingerprint||before?.TargetReceipt!=plan?.TargetReceipt||before?.TargetHash!=plan?.TargetHash){agreed.Clear();drawnRows=null;}
        agreed.IntersectWith(plan?.Rows??[]);See();
    }
    /// <summary>What Write would do with the ticks as they are.</summary>
    SetupPreview? outcome;
    void See()=>outcome=plan==null?null:setup.Preview(plan,agreed);
    string TitleOf(string action)=>(bindings.Actions.FirstOrDefault(x=>x.Id==action)??ActionCatalogue.Describe(action)).Title;
    AppliedProfile? Applied=>store.Applied(device.Id);
    bool NothingAssigned=>profile!.Assignments.Count==0;
    /// <summary>The copy is ready and holds a route of this profile that the preset in use lacks. A copy written for another profile alone is no reason to choose it.</summary>
    bool WaitsForElite=>receipt is {State:ReceiptState.Written}&&!receipt.IsActive(bindings)&&plan is {Problem:SetupProblem.NothingToDo,UpdatesCopy:true}&&plan.TargetReceipt==receipt.Number&&!IsDone(FlightStage.Setup)&&
        plan.Rows.Any(x=>x.State==SetupState.AlreadyThere&&!x.After.Equals(x.Primary)&&!x.After.Equals(x.Before)&&profile!.Assignments.Values.Any(y=>y.ActionId==x.ActionId));
    bool SomeBlocked=>plan?.Rows.Any(x=>x.State==SetupState.Blocked)==true;
    /// <summary>In the preset Elite uses now. A copy it has not been told to use does not count.</summary>
    bool IsSetUp(Assignment value)=>Advisor.IsSetUp(value,bindings,store.Joystick);
    bool IsDone(FlightStage x)=>x switch
    {
        FlightStage.Apply=>Applied is {} used&&used.Profile.Id==profile!.Id&&used.Profile.Revision==profile.Revision&&!NothingAssigned,
        FlightStage.Setup=>!NothingAssigned&&profile!.Assignments.Values.All(IsSetUp),
        FlightStage.Check=>!NothingAssigned&&Routes.All(r=>r.Confirmed),
        _=>flight.Now is {State:FlightState.On,Ready:true}
    };
    IReadOnlyList<CheckRow> Routes=>profile!.Assignments.OrderBy(x=>TitleOf(x.Value.ActionId)).Select(x=>
    {
        var value=x.Value;var route=RouteConfirmation.For(value,bindings,store.Joystick);var title=TitleOf(value.ActionId);var there=IsSetUp(value);
        var sent=CockpitWords.Route(value,store.Joystick.Saved.GetValueOrDefault(value.ActionId));
        var help=!there?"Set it up in Elite first.":value.Route==RouteKind.Keyboard?$"In the ship, press {value.Keys?.Label} yourself. {title} should react, and nothing else.":$"In Elite, open Options › Controls and find {title}. Its secondary should show {sent}.";
        return new CheckRow(value.ActionId,$"{title}, {sent}",help,route!=null&&store.IsConfirmed(route),there&&route!=null,route);
    }).ToArray();

    // ---- Actions
    void Try(Action action){try{action();}catch(SetupException ex){host.Say(FlightWords.Problem(ex.Problem));profile=store.Profiles(device.Id).FirstOrDefault(x=>x.Id==profile!.Id)??profile;Read();}catch(Exception ex){host.Say(ex.Message);}Render();Touched?.Invoke();}
    void Back_Click(object sender,RoutedEventArgs e)=>Closed?.Invoke();
    void Stage_Click(object sender,RoutedEventArgs e)
    {
        if(((FrameworkElement)sender).DataContext is not StageCard card)return;
        stage=card.Stage;Read();Render();StageList.UpdateLayout();
        ((UIElement)StageList.ItemContainerGenerator.ContainerFromIndex((int)stage)).MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }
    void Next(){foreach(var x in Enum.GetValues<FlightStage>())if(x==FlightStage.Use||!IsDone(x)){stage=x;break;}}
    void Apply_Click(object sender,RoutedEventArgs e)=>Try(()=>
    {
        flight.Stop(StopCause.ProfileChanged);store.Apply(profile!.Id,profile.Revision);Read();Next();host.Say($"{profile.Name} is applied to the {device.Name}. Nothing was sent.");
    });
    void CopyName_Changed(object sender,TextChangedEventArgs e){if(rendering)return;typedName=true;copyName=CopyName.Text.Trim();MakePlan();DrawRows();RenderSetupState();}
    void Allow_Click(object sender,RoutedEventArgs e)
    {
        if(((FrameworkElement)sender).DataContext is not SetupLine line)return;
        if(line.Allow)agreed.Add(line.Row);else agreed.Remove(line.Row);var had=SetupRows.ItemsSource;See();DrawRows();RenderSetupState();
        // New rows take the focus away from the tick that made them.
        if(!ReferenceEquals(had,SetupRows.ItemsSource)){SetupRows.UpdateLayout();var at=SetupRows.Items.OfType<SetupLine>().ToList().FindIndex(x=>x.Row.Equals(line.Row));if(at>=0)((UIElement)SetupRows.ItemContainerGenerator.ContainerFromIndex(at)).MoveFocus(new TraversalRequest(FocusNavigationDirection.First));}
    }
    /// <summary>The profile and the joystick numbers this plan was made with.</summary>
    PanelUse? planned;
    /// <summary>Null when the store no longer has the profile or the numbers of this plan. Otherwise nobody changes them until the answer is disposed.</summary>
    IDisposable? HoldIfStill()
    {
        var held=store.Hold();var same=false;
        try{store.ReloadButtons();same=store.Profiles(device.Id).FirstOrDefault(x=>x.Id==profile!.Id) is {} now&&new PanelUse(now,false,store.Joystick.Saved).Equals(planned);return same?held:null;}
        finally{if(!same)held.Dispose();}
    }
    void Write_Click(object sender,RoutedEventArgs e)=>Try(()=>{if(FlightWords.IsLive(flight.Now))return;receipt=setup.Write(plan!,agreed,HoldIfStill);typedName=false;Read();host.Say($"{receipt.PresetName} is written. Your own preset was not changed.");});
    void Undo_Click(object sender,RoutedEventArgs e)=>Try(()=>{if(receipt==null||FlightWords.IsLive(flight.Now))return;
        // A copy changed after a crash is not ours to put back. Undo only forgets it.
        if(receipt.State==ReceiptState.Unfinished){try{setup.Undo(receipt.Id);}catch(SetupException ex) when(ex.Problem==SetupProblem.ChangedSince){}typedName=false;Read();host.Say("The changed copy was left as it is. You can write a new one.");return;}
        setup.Undo(receipt.Id);typedName=false;Read();host.Say("The copy is back to what it was before.");});
    void Confirm_Click(object sender,RoutedEventArgs e){if(((FrameworkElement)sender).DataContext is CheckRow {Confirmed:false,Route:{} route})Try(()=>{store.Confirm(route);if(IsDone(FlightStage.Check))Next();});}
    bool beginning;
    /// <summary>What the flight said when a start could not begin. It says something newer as soon as the driver in the way comes back.</summary>
    FlightSnapshot? notBegun;
    readonly System.Windows.Threading.DispatcherTimer notBegunBeat=new(){Interval=TimeSpan.FromSeconds(2)};
    void NotBegun(FlightSnapshot? now){notBegun=now;notBegunBeat.IsEnabled=now!=null;}
    void Use_Click(object sender,RoutedEventArgs e)
    {
        if(FlightWords.IsLive(flight.Now)){Try(()=>flight.Stop());return;}
        if(beginning||Applied is not {} used)return;
        // The first step asks every driver, and one that hangs must not take the window with it.
        beginning=true;NotBegun(null);Render();var go=flight;var before=go.Now;
        // This click is the proof that Stop can be pressed too. The worker may start much later, so it must not give it.
        go.WindowAnswers();
        Task.Run(()=>{string? failed=null;try{go.Use(used);}catch(Exception ex){failed=ex.Message;}Dispatcher.BeginInvoke(()=>{beginning=false;if(failed!=null)host.Say(failed);else if(!FlightWords.IsLive(go.Now)&&go.Now.StoppedAt==before.StoppedAt)NotBegun(before);Render();Touched?.Invoke();});});
    }

    // ---- Drawing
    internal void Render()
    {
        if(profile==null)return;
        rendering=true;
        try
        {
            FlightTitle.Text=$"Use {profile.Name} in flight";FlightLead.Text=NothingAssigned?"Assign at least one switch first.":"Each step can be left and picked up later. Nothing is sent before the last one.";
            StageList.Fill(new[]{Card(FlightStage.Apply,"Apply to the "+device.Name,IsDone(FlightStage.Apply)?"Applied":"Not applied"),Card(FlightStage.Setup,"Set up in Elite",IsDone(FlightStage.Setup)?"Elite has every key and button":WaitsForElite?$"Choose {receipt!.PresetName} in Elite":"Not set up"),Card(FlightStage.Check,"Check in Elite",$"{Routes.Count(x=>x.Confirmed)} of {Routes.Count} checked"),Card(FlightStage.Use,"Turn the switches on",FlightWords.Short(flight.Now))});
            foreach(var (panel,which) in new (FrameworkElement,FlightStage)[]{(ApplyStage,FlightStage.Apply),(SetupStage,FlightStage.Setup),(CheckStage,FlightStage.Check),(UseStage,FlightStage.Use)})panel.Visibility=which==stage?Visibility.Visible:Visibility.Collapsed;
            switch(stage){case FlightStage.Apply:RenderApply();break;case FlightStage.Setup:RenderSetup();break;case FlightStage.Check:RenderCheck();break;default:RenderUse();break;}
        }
        finally{rendering=false;}
        StageCard Card(FlightStage which,string title,string state)=>new(which,title,state,IsDone(which),which==stage);
    }
    void RenderApply()
    {
        var done=IsDone(FlightStage.Apply);var now=Applied?.Profile;
        ApplyQuestion.Text=done?$"{profile!.Name} is applied.":$"Put {profile!.Name} on the {device.Name}?";
        string Says(CockpitProfile? from,string id)=>from?.Assignments.GetValueOrDefault(id) is {} value?TitleOf(value.ActionId)+", "+CockpitWords.Route(value,store.Joystick.Saved.GetValueOrDefault(value.ActionId)):"Nothing";
        ApplyRows.Fill(device.Controls.Select(x=>new ChangeRow(CockpitWords.Name(x),Says(now,x.Id),Says(profile,x.Id))).Where(x=>done?x.After!="Nothing":x.Now!=x.After).ToArray());
        ApplyNote.Text=now==null?"No profile is applied now.":done?"":now.Id==profile.Id?"An older version of this profile is applied.":$"{now.Name} is applied now.";
        ApplyButton.Content=$"Apply {profile.Name}";ApplyButton.IsEnabled=!done&&!NothingAssigned;ApplyButton.Visibility=done?Visibility.Collapsed:Visibility.Visible;
    }
    void RenderSetup()
    {
        var done=IsDone(FlightStage.Setup);
        SetupQuestion.Text=done?"Elite has every key and button.":WaitsForElite?$"Choose {receipt!.PresetName} in Elite":"Let Elite hear the switches?";
        SetupText.Text=done?"The active preset already holds them. Nothing needs to be written.":WaitsForElite?$"The copy is written. In Elite, open Options › Controls and choose {receipt!.PresetName}. Then come back here.":setup.IsOurs(bindings)?$"Elite uses {bindings.PresetName}, a copy this console wrote. It is left alone. The console writes the next copy from it, and you choose that one in Elite. Then every switch needs checking again.":$"The console writes a separate copy of {bindings.PresetName}. Your own preset is not changed, and Elite uses the copy only when you choose it.";
        CopyNaming.Visibility=WaitsForElite?Visibility.Collapsed:Visibility.Visible;SetupTable.Visibility=done||plan==null||WaitsForElite&&!SomeBlocked?Visibility.Collapsed:Visibility.Visible;
        DrawRows();if(CopyName.Text.Trim()!=copyName)CopyName.Text=copyName;
        UndoButton.Visibility=receipt is {State:ReceiptState.Written or ReceiptState.Unfinished}&&!receipt.IsActive(bindings)?Visibility.Visible:Visibility.Collapsed;var byHand=(plan?.Rows??[]).Where(x=>x.State is SetupState.Fills or SetupState.Replaces).ToArray();ManualSetup.Visibility=done||byHand.Length==0||plan!.Problem==SetupProblem.MixedVJoy?Visibility.Collapsed:Visibility.Visible;
        ManualText.Text="Open Options › Controls in Elite. Set the secondary of each action:\n"+string.Join("\n",byHand.Select(x=>$"{TitleOf(x.ActionId)}: {SetupLine.Says(x,SavedOn(x))}"))+"\nElite records a joystick button only when it hears one, so use the copy for those.";
        RenderSetupState();
    }
    /// <summary>A vJoy button without a device number may be heard from any vJoy, so no device is claimed for it.</summary>
    string Clash(SetupConflict x)
    {
        if(x.Unnumbered is {} old)return $"In this copy, {TitleOf(old)}{(store.Joystick.Saved.GetValueOrDefault(old) is {} saved?" on JOY "+saved.Button:"")} has no vJoy device number, so it may also react to the button for {TitleOf(old==x.ActionId?x.OtherId:x.ActionId)}.";
        return $"In this copy, {TitleOf(x.ActionId)} and {TitleOf(x.OtherId)} would react to the same key or button.";
    }
    string WayOut=>plan!.Problem!=SetupProblem.CopyConflict?" Tick the other replacement too, or change one of them.":plan.AnotherNameHelps?" Change one of them, or use another name for the copy.":" Change one of them.";
    /// <summary>The device a button is saved on. A slot without a number that may be heard from any vJoy gets none, whatever its state.</summary>
    int? SavedOn(SetupRow row)=>row.After.DeviceIndex==null&&(outcome?.Conflicts??[]).Any(x=>x.Unnumbered==row.ActionId)?null:store.Joystick.Saved.GetValueOrDefault(row.ActionId) is {} saved&&saved.Button==row.After.JoystickButton?saved.Device:null;
    void DrawRows(){if(drawnRows!=null&&drawnRows.Equals(plan?.Rows)&&drawnFor==outcome?.Problem)return;drawnRows=plan?.Rows;drawnFor=outcome?.Problem;SetupRows.ItemsSource=plan?.Rows.Select(x=>new SetupLine(x,TitleOf(x.ActionId),agreed.Contains(x),SavedOn(x))).ToArray();}
    void RenderSetupState()
    {
        var waiting=plan?.Rows.Where(x=>x.State==SetupState.Replaces&&!agreed.Contains(x)).ToArray()??[];
        WriteButton.Visibility=IsDone(FlightStage.Setup)||WaitsForElite?Visibility.Collapsed:Visibility.Visible;WriteButton.Content=plan?.UpdatesCopy==true?"Update the copy":"Write the copy";
        // The switches read the preset while they are on. The page leaves it alone then, and says nothing about Elite that the switches might see another way.
        var live=FlightWords.IsLive(flight.Now);UndoButton.IsEnabled=!live;
        WriteButton.IsEnabled=!live&&outcome?.Problem==SetupProblem.None;var blocked=plan?.Rows.Where(x=>x.State==SetupState.Blocked).Select(x=>TitleOf(x.ActionId)).ToArray()??[];
        // Said for the ticks as they are now. Without a write nothing is lost.
        string Lost(IReadOnlyList<SetupRow> rows)=>string.Join(", ",rows.Select(x=>$"{TitleOf(x.ActionId)} on {SetupLine.Says(x,null)}"));
        var gone=WriteButton.IsEnabled?outcome!.Leaves:[];var missing=WriteButton.IsEnabled?outcome!.NotCarried.Where(x=>gone.All(y=>y.ActionId!=x.ActionId||!y.After.Equals(x.After))).ToArray():[];var saved=gone.Concat(missing).Any(x=>plan!.KeptBy(x)!=null);
        SetupLeaves.Text=(gone.Count==0?"":"This update takes out what an earlier one put in the copy: "+Lost(gone)+". ")+(missing.Length==0?"":$"{bindings.PresetName} has what this copy will not: "+Lost(missing)+". ")+(WriteButton.IsEnabled&&outcome!.MapLeaves.Count>0?"It also takes out changes for a stick or throttle: "+string.Join(", ",outcome.MapLeaves.Select(x=>TitleOf(x.Id.ActionId)).Distinct())+". ":"")+(saved?"Tick it above to keep it.":gone.Count>0&&missing.Length==0?"To keep it, use another name.":"");
        var problem=outcome?.Problem is {} now and not(SetupProblem.None or SetupProblem.NothingToDo)?now:plan?.Problem??SetupProblem.None;
        SetupWarning.Text=IsDone(FlightStage.Setup)?"":live?"Stop the switches before you change the copy.":plan==null?"Enter a name for the copy.":outcome is{Problem:SetupProblem.CopyConflict}?string.Join(" ",outcome.Conflicts.Select(Clash))+WayOut:problem is not(SetupProblem.None or SetupProblem.NothingToDo)?FlightWords.Problem(problem):blocked.Length>0?string.Join(", ",blocked)+" cannot be written. Open the switch to see why."+(waiting.Length>0?" Tick a key to replace it in the copy.":""):waiting.Length>0?"Tick a key to replace it in the copy. A switch whose key stays as it is will not work in Elite.":plan.AssumedDevice?"Your preset has no vJoy binding yet, so the console assumes how Elite names it. Check it in Elite before you fly.":"";
    }
    void RenderCheck(){CheckText.Text="The console cannot see what Elite does with a key, so try each one yourself and tick it.";CheckRows.Fill(Routes);}
    void RenderUse()
    {
        var now=flight.Now;var live=FlightWords.IsLive(now);var stuck=now.Held.Count>0;var blocked=notBegun!=null&&!live;var ready=IsDone(FlightStage.Apply)&&IsDone(FlightStage.Setup)&&IsDone(FlightStage.Check);
        UseQuestion.Text=now.Stalled?"Cockpit is not answering.":stuck?"Something may still be down.":now.State==FlightState.Stopping?"The switches are stopping.":live&&!now.Ready?"The switches are waiting.":live?"The switches are on.":blocked?"The switches are still off.":now.State==FlightState.Stopped?"The switches stopped.":"Turn the switches on?";
        UseText.Text=now.Stalled?FlightWords.NotAnswering(now):stuck?FlightWords.StillDown(now):now.State==FlightState.Stopping?"No new key or button is sent. The console is still letting go.":live?now.Ready?"Moving a switch can now send its key or button to Elite.":"Nothing is sent now. A movement made now is not sent later.":blocked?"They did not turn on, because a driver or Windows is holding the console up. Nothing is sent. Try again in a moment.":now.State==FlightState.Stopped&&now.Cause!=StopCause.User?FlightWords.Stopped(now.Cause)+" Nothing is sent until you turn them on again.":"The first position of each switch is only read. A key or button is sent when you move one after that.";
        UseButton.Content=now.Stalled?"Stop the switches":stuck?"Let go again":live?"Stop the switches":"Turn switches on";UseButton.IsEnabled=live||ready&&!beginning;UseButton.ToolTip=live||ready?null:"Finish the steps before this one.";
        // Only what is missing. The first report cannot be there before the switches are on.
        var missing=now.Gates.Where(x=>!x.Ok&&(live||x.Gate!=Gate.FirstReport)).Select(x=>new GateRow(FlightWords.Gate(x.Gate),FlightWords.State(x,x.Gate is Gate.Routes or Gate.Confirmed&&x.Subject is {Length:>0} id?TitleOf(id):""))).ToArray();if(now.Stalled||stuck||blocked||now.State==FlightState.Stopping)missing=[];
        GateRows.Fill(missing);GateNote.Text=now.Stalled||stuck||blocked||now.State==FlightState.Stopping?"":missing.Length==0?"Everything is ready.":live?"Waiting for:":"Still missing. You can turn the switches on first, and they wait:";
    }
}
