using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>The Cockpit module. This file edits local profiles and shows positions. Turning the switches on is left to FlightView.</summary>
public partial class CockpitView : UserControl
{
    const int ShownActions=60;
    readonly Dictionary<(string Profile,string Control),SwitchDraft> drafts=[];
    readonly Dictionary<(string Profile,string Control),string> lastSaves=[];
    readonly DeviceType device=DeviceTypes.Pz55;
    CockpitStore store=null!;CockpitHost host=null!;CockpitSources sources=null!;CockpitFlight flight=null!;
    BindingsSnapshot bindings=null!;VJoyInfo vjoy=null!;
    IReadOnlyList<CockpitProfile> profiles=[];AppliedProfile? applied;
    CockpitProfile? profile;PanelControl control;bool rendering;

    public CockpitView(){control=device.Controls[0];InitializeComponent();}

    internal void Start(CockpitStore store,CockpitSources sources,CockpitHost host)
    {
        this.store=store;this.sources=sources;this.host=host;StartHotas();
        Panel.Build(device);Panel.Picked+=Pick;Panel.DialPressed+=AskStop;PanelTools.Undo+=()=>Step(true);PanelTools.Redo+=()=>Step(false);PanelTools.History+=()=>OpenHistory();Flight.Closed+=()=>ShowFlight(false);Flight.Touched+=()=>{applied=store.Applied(device.Id);Render();host.Changed();};ReadSources();
        RefreshProfiles(store.Applied(device.Id)?.Profile.Id);
    }
    /// <summary>Hands over the parts that can act. Called again when the game folder changes.</summary>
    internal void Connect(CockpitLink link){flight=link.Flight;Flight.Start(store,sources,host,flight,link.Setup,device);Hotas.Connect(link.Setup,flight);ShowFlight(false);}
    /// <summary>Reads Elite's bindings and the joystick state again. Drafts and the open question stay.</summary>
    internal void ReadSources(){bindings=sources.Bindings();vjoy=sources.VJoy();if(!store.Profiles(device.Id).SequenceEqual(profiles))RefreshProfiles(null);else if(profile!=null||profiles.Count>0)Render();Flight.Reread();Hotas.Read();RenderHotasRail();}
    internal string Presence(FlightSnapshot now)=>now.PanelsFound switch{0=>"Not connected",1=>now.State switch{FlightState.Watching=>"Connected, showing positions",FlightState.On or FlightState.Starting or FlightState.Stopping=>"Connected, in use",_=>"Connected"},var n=>$"{n} connected, use only one"};
    /// <summary>What each switch does in the applied profile, not in a draft or a newer save.</summary>
    internal IReadOnlyList<SettingFact> AppliedSwitches=>applied is not {} used?[]:device.Controls.Where(x=>used.Profile.Assignments.ContainsKey(x.Id)).Select(x=>{var value=used.Profile.Assignments[x.Id];return new SettingFact(CockpitWords.Name(x),Describe(value.ActionId).Title+", "+CockpitWords.Route(value,store.Joystick.Saved.GetValueOrDefault(value.ActionId)));}).ToArray();
    internal string TitleOf(string? action)=>action is {Length:>0}?Describe(action).Title:"";
    internal string DamagedNote=>ProfilesNote.Text;
    /// <summary>Brings the screen up to the latest flight snapshot. Moving a real switch selects it, and only while nothing is being edited.</summary>
    internal void ShowNow()
    {
        if(flight==null)return;
        var now=flight.Now;Panel.ShowPositions(device,x=>now.Controls.TryGetValue(x,out var reading)?reading.Reported:Position.Unknown);
        DevicePresence.Text=Presence(now);
        DevicePresence.Foreground=(Brush)FindResource(now.PanelsFound==1?"Cool":now.PanelsFound==0?"TextMuted":"Attention");
        WatchButton.Visibility=Shown(now.State==FlightState.Watching||now.PanelsFound==1&&now.State is FlightState.Off or FlightState.Stopped&&now.Held.Count==0);WatchButton.Content=now.State==FlightState.Watching?"Stop showing positions":"Show switch positions";
        if(now.State==FlightState.Watching&&now.LastMoved!=lastMoved&&now.LastMoved!=null&&hotas==null&&device.Control(now.LastMoved) is {} moved&&profile!=null&&!Flight.IsVisible&&(Open?.Step??EditStep.Rest)==EditStep.Rest&&moved.Id!=control.Id){Pick(moved);if(Panel.IsKeyboardFocusWithin)Panel.Keys[moved.Id].Focus();}
        lastMoved=now.LastMoved;
        LiveText.Text=profile!=null&&(Open?.Step??EditStep.Rest)==EditStep.Rest?LiveSentence(now):"";
        LiveText.Foreground=(Brush)FindResource(now.State==FlightState.On&&now.Controls.TryGetValue(control.Id,out var shown)&&(shown.Last.Reason==HeldReason.TimedOut||shown.Ship==null&&shown.ShipReason!=HeldReason.None)?"Attention":"Cool");
        if(Flight.IsVisible)Flight.Render();Hotas.FlightMoved();
    }
    string? lastMoved;
    /// <summary>The switch and the ship are two facts. The sentence never fills one in from the other.</summary>
    string LiveSentence(FlightSnapshot now)
    {
        if(now.State is FlightState.Off or FlightState.Stopped||!now.Controls.TryGetValue(control.Id,out var reading)||reading.Position==Position.Unknown)return "";
        var on=reading.Reported==Position.On;var text=reading.Reported==Position.Unknown?"The panel does not say where it stands.":"Now "+(on?CockpitWords.On(control):CockpitWords.Off(control)).ToLowerInvariant()+".";
        if(now.State!=FlightState.On||applied?.Profile.Id!=profile!.Id||applied.Profile.Assignments.GetValueOrDefault(control.Id) is not {Mode:PressMode.WhenNeeded} value||Describe(value.ActionId).State is not {} source)return text;
        if(reading.Waiting)return text+" Pressed once. Waiting for the ship.";
        if(reading.Last is {Kind:StepKind.Held,Reason:HeldReason.TimedOut})return text+" The ship did not answer. The console does not try again by itself.";
        return text+(reading.Ship is not {} ship?" The ship has not reported.":$" The ship reports {(ship?source.OnWord:source.OffWord).ToLowerInvariant()}."+(ship==on||reading.Reported==Position.Unknown?"":$" Move the switch to match. That sends nothing."));
    }
    void Watch_Click(object sender,RoutedEventArgs e)=>Try(()=>{if(flight.Now.State==FlightState.Watching){flight.Stop();return;}var go=flight;Task.Run(()=>{try{go.Watch(device.Id);}catch(Exception ex){Dispatcher.BeginInvoke(()=>host.Say(ex.Message));}});});
    void Flight_Click(object sender,RoutedEventArgs e)=>ShowFlight(true);
    void ShowFlight(bool open)
    {
        open&=profile!=null;if(open)Flight.Open(profile!);
        flightOpen=open;ShowPages();applied=store.Applied(device.Id);Render();host.Changed();
    }

    /// <summary>What a stick or throttle would do once the pilot writes or chooses the copy.</summary>
    internal string ControllerNote=>Hotas.WaitingCopy is {Length:>0} copy?$"{copy} waits to be chosen in Elite.":Hotas.KeptCount switch{0=>"",1=>"1 stick or throttle change is not in Elite.",var n=>$"{n} stick and throttle changes are not in Elite."};
    internal int UnsavedCount=>drafts.Count(x=>IsDirty(x.Key,x.Value))+Hotas.Open;
    internal string? AppliedName=>applied?.Profile.Name;
    internal bool AppliedIsOlder=>applied!=null&&profiles.Any(x=>x.Id==applied.Profile.Id&&x.Revision!=applied.Profile.Revision);
    internal DeviceType Device=>device;

    // ---- What is saved, what is edited

    Assignment? Saved(string id)=>profile!.Assignments.GetValueOrDefault(id);
    SwitchDraft? Draft(string id)=>profile==null?null:drafts.GetValueOrDefault((profile.Id,id));
    SwitchDraft? Open=>Draft(control.Id);
    bool IsDirty((string Profile,string Control) key,SwitchDraft draft)=>draft.TakenFrom!=null||draft.HasAnswer&&!Equals(draft.Value,profiles.FirstOrDefault(x=>x.Id==key.Profile)?.Assignments.GetValueOrDefault(key.Control));
    bool IsDirty(string id)=>Draft(id) is {} draft&&IsDirty((profile!.Id,id),draft);
    /// <summary>The assignment as it would be after saving every draft of this profile.</summary>
    Assignment? Planned(string id)=>Draft(id) is {HasAnswer:true} draft?draft.Value:GivenTo(id)!=null?null:Saved(id);
    /// <summary>The control whose unsaved change takes the saved action of this one.</summary>
    string? GivenTo(string id)=>drafts.Where(x=>x.Key.Profile==profile!.Id&&Takes(x.Value,id)).Select(x=>x.Key.Control).FirstOrDefault();
    /// <summary>Once the other control was saved with something else, there is nothing left to take.</summary>
    bool Takes(SwitchDraft draft,string id)=>draft.TakenFrom?.Id==id&&draft.Value!=null&&Saved(id)?.ActionId==draft.Value.ActionId;
    PanelControl? Owner(string action)=>device.Controls.FirstOrDefault(x=>x.Id!=control.Id&&Planned(x.Id)?.ActionId==action);
    GameAction Describe(string id)=>bindings.Actions.FirstOrDefault(x=>x.Id==id)??ActionCatalogue.Describe(id);
    /// <summary>The panel only works in the ship, so vehicle and on foot actions are not offered.</summary>
    GameAction[] Actions=>(bindings.State==ReadState.Ready?bindings.Actions:ActionCatalogue.Offline).Where(x=>x.Context is not (ActionContext.Vehicle or ActionContext.OnFoot)).ToArray();
    JoystickButton? Button(Assignment value)=>value.Route==RouteKind.Joystick?store.Joystick.ButtonFor(value.ActionId,bindings,vjoy):null;
    string Title_(string id)=>device.Control(id) is {} other?CockpitWords.Name(other):Describe(id).Title;
    IReadOnlyList<RouteIssue> Issues(Assignment? value)=>value==null||profile==null?[]:Advisor.Check(control,value,profile,bindings,vjoy,store.Joystick).Where(x=>x.Kind!=IssueKind.OnOtherControl).ToArray();
    static bool StopsSaving(RouteIssue issue)=>issue.Kind is IssueKind.NoKeys or IssueKind.UnsupportedKey or IssueKind.NoFreeButton;

    // ---- Profiles

    void RefreshProfiles(string? open)
    {
        var before=profile?.Id;profiles=store.Profiles(device.Id);EndOldSteps();applied=store.Applied(device.Id);seen=null;unreadable=store.Unreadable.Where(x=>!InHistory(x)).ToArray();
        profile=profiles.FirstOrDefault(x=>x.Id==(open??profile?.Id))??profiles.FirstOrDefault();if(profile?.Id!=before)opened=false;
        Render();host.Changed();
    }
    void Profile_Selected(object sender,SelectionChangedEventArgs e)
    {
        if(rendering||ProfileList.SelectedItem is not ProfileRow row)return;
        LeaveQuestion();profile=row.Profile;opened=false;Render();if(flightOpen)ShowFlight(true);
    }
    void NewProfile_Click(object sender,RoutedEventArgs e)=>Try(()=>
    {
        if(host.Prompt("Create a profile","Profile name",profiles.Count==0?"My "+device.Name:"New profile") is not {} name)return;
        RefreshProfiles(store.Create(device.Id,name.Trim()).Id);
    });
    /// <summary>Files the store could not read, apart from earlier versions and removed profiles, which History names. Looked up when profiles are read and not on each drawing, because it opens every file.</summary>
    string[] unreadable=[];
    static bool InHistory(string file)=>file.StartsWith("history/",StringComparison.OrdinalIgnoreCase)||file.StartsWith("removed/",StringComparison.OrdinalIgnoreCase);
    string[] DamagedProfiles=>unreadable.Where(x=>x.StartsWith("profiles/",StringComparison.OrdinalIgnoreCase)).ToArray();
    void ReadAgain_Click(object sender,RoutedEventArgs e){RefreshProfiles(null);host.Say(DamagedProfiles.Length==0?"The profile could be read.":"Still not readable. Nothing was changed.");}
    void ShowDamaged_Click(object sender,RoutedEventArgs e)=>Try(()=>{if(DamagedProfiles.FirstOrDefault() is {} file)host.ShowFile(file);});
    void CopyProfile_Click(object sender,RoutedEventArgs e)=>Try(()=>
    {
        if(profile==null||host.Prompt("Copy to a new profile","Profile name",profile.Name+" copy") is not {} name)return;
        RefreshProfiles(store.Create(device.Id,name.Trim(),profile).Id);
    });
    void RenameProfile_Click(object sender,RoutedEventArgs e)=>Try(()=>
    {
        if(profile==null||host.Prompt("Rename profile","Profile name",profile.Name) is not {} name)return;
        RefreshProfiles(store.Rename(profile.Id,name.Trim()).Id);
    });
    void DeleteProfile_Click(object sender,RoutedEventArgs e)=>Try(()=>
    {
        if(profile==null)return;
        applied=store.Applied(device.Id);var used=applied?.Profile.Id==profile.Id;
        if(!host.Confirm("Delete profile",$"Delete {profile.Name}? It leaves the list with its versions, and History brings it back under Removed. Unsaved changes are lost. Your Elite bindings stay as they are."+(used?"\n\nThis profile is applied. The device will have no applied profile.":""),"Delete profile"))return;
        // The store first: when it fails, the profile and its unsaved changes are still here.
        var (id,name)=(profile.Id,profile.Name);store.Delete(id);foreach(var key in drafts.Keys.Where(x=>x.Profile==id).ToArray())Forget(key);profile=null;RefreshProfiles(null);host.Say($"{name} is removed. "+(profiles.Count>0?"History brings it back under Removed.":"You can bring it back here."));
    });
    void Try(Action action){try{action();}catch(Exception ex){host.Say(ex.Message);}}

    // ---- Moving through the questions

    /// <summary>A control is open below the panel. Without one the whole panel is on the page with everything it does.</summary>
    bool opened;
    void Pick(PanelControl picked){LeaveQuestion();control=picked;opened=true;Render();}
    /// <summary>The knob stands for five controls. Which one is meant is asked, never guessed.</summary>
    internal ContextMenu? StopMenu{get;private set;}
    void AskStop()
    {
        PanelKey? chosen=null;var menu=StopMenu=new ContextMenu{PlacementTarget=Panel,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};AutomationProperties.SetName(menu,"Positions of the selector");
        menu.Items.Add(new MenuItem{Header="Which position of the selector?",Focusable=false,IsHitTestVisible=false});menu.Items.Add(new Separator());
        foreach(var stop in device.Controls.Where(x=>x.Kind==ControlKind.Detent))
        {
            var does=profile==null?"":Planned(stop.Id) is {} planned?"  ·  "+Describe(planned.ActionId).Title:"  ·  nothing assigned";
            var item=new MenuItem{Header=PanelArt.Printed(stop.Id)+does+(Panel.Stop==stop.Id?"  ·  turned here now":"")};item.Click+=(_,_)=>{chosen=Panel.Keys[stop.Id];Pick(stop);};menu.Items.Add(item);
        }
        // The menu gives the keyboard back when it has closed. The frame shows only if the choice was made with it.
        menu.PreviewKeyDown+=(_,_)=>PickKey.ByPointer=false;menu.PreviewMouseDown+=(_,_)=>PickKey.ByPointer=true;
        menu.Closed+=(_,_)=>{if(chosen is {} key)Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle,()=>{if(PickKey.ByPointer)key.Pointed();key.Focus();});};
        menu.IsOpen=true;
    }
    /// <summary>Back to the whole panel. An answer that is not saved yet waits on its control.</summary>
    void All_Click(object sender,RoutedEventArgs e)=>ShowAll();
    void ShowAll(){LeaveQuestion();opened=false;Render();UpdateLayout();Panel.Keys[control.Id].Focus();host.Changed();}
    protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.Key==Key.Escape&&!e.Handled&&opened&&Editor.IsVisible&&(Open?.Step??EditStep.Rest)==EditStep.Rest){ShowAll();e.Handled=true;}}
    /// <summary>A question nobody started to answer leaves nothing behind.</summary>
    void LeaveQuestion(){if(Open is {HasAnswer:false,Search:"",Offer:null})Forget((profile!.Id,control.Id));}
    void Forget((string Profile,string Control) key)
    {
        if(!drafts.Remove(key,out var draft)||draft.Value?.ActionId is not {} action)return;
        if(drafts.Values.All(x=>x.Value?.ActionId!=action))store.Joystick.Release(action);
    }
    void Go(EditStep step){Open!.Step=step;Render();FocusStep(step);}
    void Ask(EditStep step,EditStep origin){var draft=Edit();draft.Origin=origin;Go(step);}
    SwitchDraft Edit()
    {
        if(Open is {} open)return open;
        // Not the saved one: its action may be on its way to another switch.
        var now=Planned(control.Id);
        return drafts[(profile!.Id,control.Id)]=new SwitchDraft{Value=now,Action=now==null?null:Describe(now.ActionId)};
    }
    void FocusStep(EditStep step)
    {
        StoryScroll.ScrollToTop();UpdateLayout();
        FrameworkElement? target=step switch{EditStep.Rest=>null,EditStep.What=>ActionSearch,EditStep.Key=>KeyBox,EditStep.Try=>PracticeSwitch,_=>BackButton};
        (target??Panel.Keys[control.Id]).Focus();
    }
    void RestMain_Click(object sender,RoutedEventArgs e){if(Open==null&&Planned(control.Id)!=null)ShowFlight(true);else if(Open is {HasAnswer:true})Go(EditStep.Keep);else Ask(EditStep.What,EditStep.How);}
    void Change_Click(object sender,RoutedEventArgs e){if(Open==null&&Planned(control.Id)!=null)Ask(EditStep.Keep,EditStep.Keep);else Ask(EditStep.What,EditStep.How);}
    void Clear_Click(object sender,RoutedEventArgs e){var draft=Edit();draft.Cleared=true;draft.Value=null;draft.Action=null;Go(EditStep.Keep);}
    void ChangeFact_Click(object sender,RoutedEventArgs e){if(((FrameworkElement)sender).DataContext is FactRow row)Ask(row.Target,Open!.Step);}
    void Back_Click(object sender,RoutedEventArgs e)
    {
        var draft=Open!;
        switch(draft.Step)
        {
            case EditStep.What when draft.Origin==EditStep.Keep&&draft.HasAnswer:Go(EditStep.Keep);break;
            case EditStep.Move:draft.Offer=null;Go(EditStep.What);break;
            case EditStep.How:draft.Origin=EditStep.How;Go(EditStep.What);break;
            case EditStep.When or EditStep.Sent:Go(draft.Origin);break;
            case EditStep.Key:Go(EditStep.Sent);break;
            case EditStep.Try:Go(EditStep.How);break;
            case EditStep.Keep when !draft.Cleared&&IsDirty(control.Id):Go(EditStep.How);break;
            default:
                if(draft.Cleared||!IsDirty(control.Id)){gaveUp=true;Forget((profile!.Id,control.Id));}else draft.Step=EditStep.Rest;
                Render();FocusStep(EditStep.Rest);host.Changed();break;
        }
    }

    // What should it do?
    void ActionSearch_Changed(object sender,TextChangedEventArgs e){if(rendering)return;Open!.Search=ActionSearch.Text;ShowActions();}
    void ActionSearch_KeyDown(object sender,KeyEventArgs e)
    {
        if(e.Key!=Key.Down&&e.Key!=Key.Return)return;
        e.Handled=true;var first=UiButtons(ActionResults).FirstOrDefault();if(first==null)return;
        ActionScroll.ScrollToTop();
        if(e.Key==Key.Return&&ActionTiles.Items.Count+ActionList.Items.Count==1)Choose(((ActionRow)first.DataContext).Action);else first.Focus();
    }
    static IEnumerable<Button> UiButtons(DependencyObject root)
    {
        for(var i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var child=VisualTreeHelper.GetChild(root,i);if(child is Button button)yield return button;else foreach(var inner in UiButtons(child))yield return inner;}
    }
    /// <summary>The list takes the height that is left, so only the list scrolls.</summary>
    void Story_SizeChanged(object sender,SizeChangedEventArgs e){ActionScroll.Height=Math.Max(120,e.NewSize.Height-134);Lift(QuestionSide.Visibility==Visibility.Visible);}
    void ShowActions()
    {
        var text=ActionSearch.Text.Trim();
        var found=ActionCatalogue.Search(Actions,text).Where(x=>text.Length>0||x.Context is ActionContext.Ship or ActionContext.General).ToArray();
        // Without a search, the actions Elite reports come first: they can be matched to the ship.
        if(text.Length==0)found=found.OrderBy(x=>x.State==null).ToArray();
        var current=Planned(control.Id)?.ActionId;
        var rows=found.Take(ShownActions).Select(x=>new ActionRow(x,x.Id==current?"On this control":Owner(x.Id) is {} owner?"On "+CockpitWords.Name(owner):x.Context==ActionContext.Other?"Other":"")).ToArray();
        // Actions the ship reports are the ones a switch can follow, so they get the tiles. The long tail stays a list.
        ActionTiles.Fill(rows.Where(x=>x.Action.State!=null).ToArray());ActionList.Fill(rows.Where(x=>x.Action.State==null).ToArray());
        ActionNote.Text=(found.Length==0?"No action matches. Try another word, or Elite’s own name for it. ":found.Length>ShownActions?$"{ShownActions} of {found.Length} shown. Type to narrow the list. ":text.Length==0?"Search also finds camera and other controls. ":"")+CockpitWords.Bindings(bindings);
        ActionNote.Foreground=(Brush)FindResource(bindings.State==ReadState.Ready?"TextMuted":"Attention");
    }
    void Action_Click(object sender,RoutedEventArgs e){if(((FrameworkElement)sender).DataContext is ActionRow row)Choose(row.Action);}
    void Choose(GameAction action)
    {
        if(Owner(action.Id) is {} owner){Open!.Offer=(action,owner);Go(EditStep.Move);return;}
        Accept(action,null);
    }
    void Move_Click(object sender,RoutedEventArgs e){var (action,owner)=Open!.Offer!.Value;Accept(action,owner);}
    void PickAgain_Click(object sender,RoutedEventArgs e){Open!.Offer=null;Go(EditStep.What);}
    void Accept(GameAction action,PanelControl? owner)
    {
        var draft=Open!;var before=draft.Value?.ActionId;
        if(owner!=null&&Draft(owner.Id)?.Value?.ActionId==action.Id){Forget((profile!.Id,owner.Id));if(Saved(owner.Id)?.ActionId!=action.Id)owner=null;}
        var saved=Saved(control.Id);
        draft.Action=action;draft.Cleared=false;draft.Offer=null;draft.Practice=null;draft.Practised=null;draft.Key=null;draft.Search="";
        draft.TakenFrom=owner;draft.Origin=EditStep.How;
        draft.Value=saved?.ActionId==action.Id?saved:Advisor.Suggest(control,action,bindings,vjoy,store.Joystick).Value;
        if(before!=null&&before!=action.Id&&drafts.Values.All(x=>x.Value?.ActionId!=before))store.Joystick.Release(before);
        Go(EditStep.How);host.Changed();
    }

    // When, and how it is sent
    void Mode_Click(object sender,RoutedEventArgs e)
    {
        if(((FrameworkElement)sender).DataContext is not ChoiceCard {Choice:PressMode mode})return;
        Open!.Value=Open.Value! with{Mode=mode};Open.Practice=null;Go(Open.Origin);host.Changed();
    }
    void Route_Click(object sender,RoutedEventArgs e)
    {
        if(((FrameworkElement)sender).DataContext is not ChoiceCard card)return;
        if(card.Choice is not Assignment value){Go(EditStep.Key);return;}
        Open!.Value=value;Go(Open.Origin);host.Changed();
    }
    void FreeKey_Click(object sender,RoutedEventArgs e){if(((FrameworkElement)sender).DataContext is KeyChord keys)UseKey(keys);}
    void UseKey_Click(object sender,RoutedEventArgs e){if(Open!.Key is {} keys)UseKey(keys);}
    void UseKey(KeyChord keys){Open!.Value=Open.Value! with{Route=RouteKind.Keyboard,Keys=keys};Open.Key=null;Go(Open.Origin);host.Changed();}
    void KeyBox_Focus(object sender,RoutedEventArgs e){if(Open is {Key:null})KeyBox.Text="Press a key, or hold Ctrl, Alt or Shift with it";}
    void KeyBox_Lost(object sender,RoutedEventArgs e){if(Open is {Key:null})KeyBox.Text="Select here, then press a key";}
    void KeyBox_KeyDown(object sender,KeyEventArgs e)
    {
        var key=e.Key==Key.System?e.SystemKey:e.Key;
        if(key==Key.Tab&&(Keyboard.Modifiers&~ModifierKeys.Shift)==0)return;
        e.Handled=true;
        if(key==Key.Escape){Back_Click(sender,e);return;}
        if(KeyNames.IsModifier(key))return;
        Read(KeyNames.Name(key) is {} name?new KeyChord(name,KeyNames.Held(Keyboard.Modifiers)):null);
    }
    /// <summary>Shows a pressed key and what Elite already does with it. The key itself goes nowhere.</summary>
    internal void Read(KeyChord? keys)
    {
        Open!.Key=keys;
        if(keys==null){KeyBox.Text="This key cannot be used. Press another.";KeyIssues.ItemsSource=null;UseKeyButton.IsEnabled=false;return;}
        KeyBox.Text=keys.Label;var issues=Issues(Open.Value! with{Route=RouteKind.Keyboard,Keys=keys});
        KeyIssues.ItemsSource=issues.Select(x=>CockpitWords.Issue(x,Title_)).ToArray();UseKeyButton.IsEnabled=issues.All(x=>!x.Blocks||x.Kind is IssueKind.BindingsNotRead or IssueKind.GeneralNotRead);
    }

    // Try it
    void Try_Click(object sender,RoutedEventArgs e){var draft=Open!;draft.Practice=new PracticeShip(control,draft.Value!);draft.Practised=null;Go(EditStep.Try);}
    void PracticeSwitch_Click(object sender,RoutedEventArgs e)=>Flip();
    void PracticePosition_Click(object sender,RoutedEventArgs e){if((string?)((FrameworkElement)sender).Tag!="here")Flip();}
    void Flip(){var draft=Open!;draft.Practised=draft.Practice!.Flip();ShowPractice(draft);}
    void PracticeChange_Click(object sender,RoutedEventArgs e){Open!.Practice!.ChangeOnShip();ShowPractice(Open,"The ship changed by itself. Your switch did not move.");}
    void PracticeReport_Click(object sender,RoutedEventArgs e)
    {
        var ship=Open!.Practice!;
        if(ship.Ship==null){ship.ReportAgain();ShowPractice(Open,"The ship reports again. Nothing was pressed by itself.");}
        else{ship.LoseReport();ShowPractice(Open,"The ship stopped reporting. Flip the switch to see what happens.");}
    }
    void PracticeDone_Click(object sender,RoutedEventArgs e)=>Go(EditStep.Keep);

    // Keep it?
    void Reset_Click(object sender,RoutedEventArgs e){gaveUp=true;Forget((profile!.Id,control.Id));Render();FocusStep(EditStep.Rest);host.Say($"{CockpitWords.Name(control)} is as it was saved.");host.Changed();}
    void Save_Click(object sender,RoutedEventArgs e)=>Try(()=>
    {
        var draft=Open!;var changes=new Dictionary<string,Assignment?>{[control.Id]=draft.Value};
        if(draft.TakenFrom is {} other&&Takes(draft,other.Id))changes[other.Id]=null;
        var before=Saved(control.Id);
        try{profile=store.Save(profile!.Id,profile.Revision,changes);ground[profile.Id]=profile;}
        catch(StaleProfileException){RefreshProfiles(profile!.Id);host.Say("This profile was changed by another copy of the app. It was read again and your change is still unsaved.");return;}
        lastSaves[(profile.Id,control.Id)]=before==null?"Saved. Before: nothing.":"Saved. Before: "+Describe(before.ActionId).Title+".";
        drafts.Remove((profile.Id,control.Id));RefreshProfiles(profile.Id);FocusStep(EditStep.Rest);host.Say($"{CockpitWords.Name(control)} saved in {profile.Name}. Nothing was sent.");
    });

    // ---- Drawing

    void Render()
    {
        if(store==null)return;
        rendering=true;
        try
        {
            var used=applied;
            ProfileList.Fill(profiles.Select(x=>new ProfileRow(x,used?.Profile.Id==x.Id?"Applied":"",Pending(x,used))).ToArray());
            ProfileList.SelectedItem=ProfileList.Items.OfType<ProfileRow>().FirstOrDefault(x=>x.Profile.Id==profile?.Id);
            ProfilesNote.Text=unreadable.Length==0?"":unreadable.Length==1?"1 Cockpit file could not be read. It was left as it is.":$"{unreadable.Length} Cockpit files could not be read. They were left as they are.";
            DeviceName.Text=device.Name;
            Title.Text=profile==null?device.Name:device.Name+" / "+profile.Name;
            Subtitle.Text=device.Product+(profile==null?"":used?.Profile.Id==profile.Id?"  ·  Applied profile":"");
            Story.Visibility=PanelTools.Visibility=ProfileMenu.Visibility=FlightButton.Visibility=Shown(profile!=null);NoProfile.Visibility=Shown(profile==null);
            Panel.Alone=opened||profile==null;AllButton.Visibility=Shown(opened&&profile!=null);StoryScroll.Visibility=Shown(opened&&profile!=null);PanelRow.Height=Panel.Alone?GridLength.Auto:new(1,GridUnitType.Star);StoryRow.Height=Panel.Alone?new(1,GridUnitType.Star):GridLength.Auto;
            RenderPanel();MapHint.Text=Panel.Alone||device.Controls.Any(x=>Planned(x.Id)!=null)?"":"Nothing is assigned yet. Pick a switch, the lever or a position of the selector.";
            var damaged=DamagedProfiles.Length;FirstProfileButton.Visibility=Shown(damaged==0);DamagedActions.Visibility=Shown(damaged>0);RemovedButton.Visibility=Shown(profile==null&&store.Removed(device.Id).Count>0);
            if(profile==null)
            {
                NoProfileControl.Text=opened?CockpitWords.Name(control)+"  ·  "+control.Place:"";NoProfileTitle.Text=damaged==0?"This panel has no profile yet.":damaged==1?"1 profile could not be read.":$"{damaged} profiles could not be read.";
                NoProfileText.Text=damaged==0?"A profile says what each switch does. You can set it up without the panel connected.":"The console found the file but cannot use it. It may be damaged, or saved by a newer version. It was left as it is.";
            }
            else RenderStory();
            NoticeEdit();ShowNow();
        }
        finally{rendering=false;}
    }
    string Pending(CockpitProfile item,AppliedProfile? used)=>string.Join("  ·  ",new[]{used?.Profile.Id==item.Id&&used.Profile.Revision!=item.Revision?"Newer save not applied":"",drafts.Any(x=>x.Key.Profile==item.Id&&IsDirty(x.Key,x.Value))?"Unsaved changes":""}.Where(x=>x.Length>0));
    static Visibility Shown(bool value)=>value?Visibility.Visible:Visibility.Collapsed;

    void RenderPanel()
    {
        foreach(var item in device.Controls)
        {
            var key=Panel.Keys[item.Id];key.IsChecked=opened&&item.Id==control.Id;
            var planned=profile==null?null:Planned(item.Id);key.Assigned=planned!=null;key.Unsaved=profile!=null&&IsDirty(item.Id);
            var effect=planned==null?"nothing assigned":Describe(planned.ActionId).Title;
            AutomationProperties.SetName(key,$"{CockpitWords.Name(item)}, {item.Place}, {effect}{(key.Unsaved?", not saved":"")}");key.ToolTip=planned==null?null:effect;key.Does=planned==null?"":effect;
        }
    }
    /// <summary>A question starts right under the rising edge of the panel, and the sentence under its lowest corner.</summary>
    void Lift(bool asking)
    {
        var rise=asking&&Panel.ActualWidth>0?Math.Floor(PanelDrawing.Rise(Panel.ActualWidth,Panel.ActualWidth*5/11)):0;StoryScroll.Margin=new(0,12-rise,0,0);SentenceSide.Margin=new(0,rise,asking?20:0,0);
    }
    (string Profile,string Control,EditStep Step) drawn;
    void RenderStory()
    {
        var draft=Open;var step=draft?.Step??EditStep.Rest;var dirty=IsDirty(control.Id);var asking=step!=EditStep.Rest;
        var value=draft is {HasAnswer:true}?draft.Value:Planned(control.Id);
        foreach(var (panel,when) in new (FrameworkElement,EditStep)[]{(WhatStep,EditStep.What),(MoveStep,EditStep.Move),(HowStep,EditStep.How),(WhenStep,EditStep.When),(SentStep,EditStep.Sent),(KeyStep,EditStep.Key),(TryStep,EditStep.Try),(KeepStep,EditStep.Keep)})panel.Visibility=Shown(step==when);
        QuestionSide.Visibility=StepBar.Visibility=Shown(asking);RestActions.Visibility=Shown(!asking);
        QuestionColumn.Width=new GridLength(asking?6:0,GridUnitType.Star);Lift(asking);
        if(asking)Progress.Fill(Enumerable.Range(0,4).Select(i=>(Brush)FindResource(i<=Stage(step)?"Amber":"PanelEdge")).ToArray());
        RenderSentence(draft,value,step,dirty);
        IssueList.Fill(step is EditStep.What or EditStep.Move or EditStep.Key or EditStep.Try?[]:Issues(value).Select(x=>CockpitWords.Issue(x,Title_)).ToArray());
        // Drawn again on the same question, a typed search or a pressed key stays.
        var here=(profile!.Id,control.Id,step);var again=here==drawn;drawn=here;
        switch(step)
        {
            case EditStep.Rest:RenderRest(value,dirty);break;
            case EditStep.What:if(!again){ActionSearch.Text=draft!.Search;ActionScroll.ScrollToTop();}ShowActions();break;
            case EditStep.Move:var (action,owner)=draft!.Offer!.Value;MoveText.Text=$"{action.Title} is on {CockpitWords.Name(owner)}. {CockpitWords.Name(owner)} will do nothing.";MoveButton.Content="Move it to "+CockpitWords.Name(control);break;
            case EditStep.How:RenderHow(draft!);break;
            case EditStep.When:RenderWhen(draft!);break;
            case EditStep.Sent:RenderSent(draft!);break;
            case EditStep.Key:if(again)break;var free=Advisor.FreeKeys(bindings,4);FreeKeyList.Fill(free);KeyNote.Text=free.Count>0?"Pick one that is free in Elite, or press your own key or chord.":"Press the key or chord you want. Your Elite bindings were not read, so check that it is free there.";KeyBox.Text="Select here, then press a key";KeyIssues.ItemsSource=null;UseKeyButton.IsEnabled=false;if(draft!.Key is {} pressed)Read(pressed);break;
            case EditStep.Try:draft!.Practice??=new PracticeShip(control,draft.Value!);ShowPractice(draft);break;
            case EditStep.Keep:RenderKeep(draft!);break;
        }
    }
    static int Stage(EditStep step)=>step switch{EditStep.What or EditStep.Move=>0,EditStep.Try=>2,EditStep.Keep=>3,_=>1};
    void RenderSentence(SwitchDraft? draft,Assignment? value,EditStep step,bool dirty)
    {
        var name=new Piece(CockpitWords.Name(control),Tint.Control);
        IReadOnlyList<Piece> pieces=step switch
        {
            EditStep.What or EditStep.Move=>[name,new(" will …")],
            _ when draft is {Cleared:true}=>[name,new(" will do nothing.")],
            _=>CockpitWords.Sentence(control,value,value==null?null:Describe(value.ActionId))
        };
        SentenceText.Inlines.Clear();
        foreach(var piece in pieces)SentenceText.Inlines.Add(new Run(piece.Text){Foreground=(Brush)FindResource(piece.Tint switch{Tint.Control=>"Amber",Tint.Action=>"Cool",Tint.Muted=>"TextMuted",Tint.Warn=>"Attention",_=>"Text"})});
        AutomationProperties.SetName(SentenceText,CockpitWords.Plain(pieces));
        PlaceText.Text=control.Place;
        var saved=Saved(control.Id);
        DraftNote.Text=dirty?"Not saved yet.  Saved: "+(saved==null?"nothing":Describe(saved.ActionId).Title):"";
        SavedText.Text="";
    }
    /// <summary>The leading tile speaks in capitals. A name under it keeps the letters the pilot typed.</summary>
    static void Lead(Button tile,string verb,string name=""){tile.Content=verb.ToUpperInvariant()+(name.Length>0?"\n"+name:"");AutomationProperties.SetName(tile,(verb+" "+name).Trim());}
    void RenderRest(Assignment? value,bool dirty)
    {
        var saved=Saved(control.Id);
        if(!dirty)SavedText.Text=string.Join(" ",new[]{lastSaves.GetValueOrDefault((profile!.Id,control.Id),""),saved==null?"":"Sends "+CockpitWords.Route(saved,Button(saved))+"."}.Where(x=>x.Length>0));
        var giver=dirty?null:GivenTo(control.Id);
        if(giver!=null)SavedText.Text=$"Its action moves to {CockpitWords.Name(device.Control(giver)!)} when you save that change.";
        var inUse=applied?.Profile.Assignments.GetValueOrDefault(control.Id) is {} used&&applied.Profile.Id==profile!.Id&&used.Equals(value);
        if(!dirty&&value!=null&&!inUse)SavedText.Text+=" Not in use yet.";
        Lead(RestMain,dirty?"Continue":value==null?"Assign an action":"Use it in flight…");RestMain.Tag=dirty?"try":value==null?"add":"fly";RestMain.Visibility=Shown(dirty||value==null||!inUse);RestSide.Visibility=Shown(!dirty&&value!=null);
    }
    void RenderHow(SwitchDraft draft)
    {
        var value=draft.Value!;var action=draft.Action!;
        string Result(bool on)=>value.Mode switch{PressMode.WhenNeeded=>on?action.State!.OnWord:action.State!.OffWord,PressMode.Hold=>on?"Pressed and held":"Let go",_=>control.Kind==ControlKind.Detent&&!on?"Nothing":"One press"};
        var rows=new[]{new ExampleRow(control.Kind,Position.On,CockpitWords.On(control),Result(true)),new ExampleRow(control.Kind,Position.Off,CockpitWords.Off(control),Result(false))};
        ExampleList.Fill(control.Kind==ControlKind.Lever?Enumerable.Reverse(rows).ToArray():rows);
        HowNote.Text=value.Mode switch{PressMode.WhenNeeded=>$"Already {action.State!.OnWord.ToLowerInvariant()}? Moving it {CockpitWords.On(control).ToLowerInvariant()} presses nothing.",PressMode.EveryFlip when action.State==null=>"Elite does not report this action, so nothing is checked first.",PressMode.EveryFlip=>"It reverses whatever the ship has now.",_=>"Losing the panel or Elite lets go of it."};
        HowFacts.Fill(Facts(draft,compare:false));
    }
    IReadOnlyList<FactRow> Facts(SwitchDraft draft,bool compare)
    {
        var value=draft.Value;var saved=Saved(control.Id);var rows=new List<FactRow>();
        if(compare){var now=value==null?"Nothing":draft.Action!.Title;var was=saved==null?"nothing":Describe(saved.ActionId).Title;var changed=saved?.ActionId!=value?.ActionId;rows.Add(new("Does",now,changed?", was "+was:"",changed,false,EditStep.What,value!=null&&Symbol.Knows(value.ActionId)?value.ActionId:value==null?"clear":"switch"));}
        if(value==null)return rows;
        var same=compare&&saved?.ActionId==value.ActionId;
        var newMode=same&&saved!.Mode!=value.Mode;rows.Add(new("Presses",CockpitWords.Mode(control,value.Mode),newMode?", was "+CockpitWords.Mode(control,saved!.Mode).ToLowerInvariant():"",newMode,false,EditStep.When,"press"));
        var newRoute=same&&(saved!.Route!=value.Route||!Equals(saved.Keys,value.Keys));rows.Add(new("Sent as",CockpitWords.Route(value,Button(value)),newRoute?", was "+CockpitWords.Route(saved!,Button(saved!)):"",newRoute,Issues(value).Any(StopsSaving),EditStep.Sent,value.Route==RouteKind.Joystick?"joystick":"key"));
        return rows;
    }
    void RenderWhen(SwitchDraft draft)
    {
        var action=draft.Action!;var suggested=Advisor.Suggest(control,action,bindings,vjoy,store.Joystick);
        WhenNote.Text=action.ToggleOn==false?$"Elite holds {action.Title} only while its button is down.":action.State!=null?$"In Elite this is a toggle: each press reverses {action.Title}.":"Elite does not report the state of this action.";
        ModeList.Fill(Advisor.Modes(control,action).Select(x=>new ChoiceCard(CockpitWords.Mode(control,x),CockpitWords.ModeHelp(control,action,x),x==suggested.Value.Mode?CockpitWords.ModeReason(suggested.ModeReason)??"":"",draft.Value!.Mode==x?"Chosen":"",draft.Value.Mode==x,true,x)).ToArray());
        WhenFoot.Text=action.State!=null?"If the ship has not reported, “only when needed” waits and presses nothing.":"";
    }
    void RenderSent(SwitchDraft draft)
    {
        var value=draft.Value!;var suggested=Advisor.Suggest(control,draft.Action!,bindings,vjoy,store.Joystick);
        string Why(RouteKind kind)=>suggested.Value.Route==kind?CockpitWords.RouteReason(suggested.RouteReason)??"":"";
        var joystick=value with{Route=RouteKind.Joystick,Keys=null};var button=vjoy.State==VJoyState.Ready||value.Route==RouteKind.Joystick?Button(joystick):null;var onStick=value.Route==RouteKind.Joystick;
        var cards=new List<ChoiceCard>();
        var known=new[]{draft.Action!.Secondary?.Chord,draft.Action.Primary?.Chord}.OfType<KeyChord>().Distinct().Where(x=>!Issues(value with{Route=RouteKind.Keyboard,Keys=x}).Any(StopsSaving)).ToArray();
        foreach(var keys in known){var chosen=!onStick&&Equals(value.Keys,keys);cards.Add(new("Key "+keys.Label,"Elite already has it for this action.",Equals(keys,suggested.Value.Keys)?Why(RouteKind.Keyboard):"",chosen?"Chosen":"",chosen,true,value with{Route=RouteKind.Keyboard,Keys=keys}));}
        cards.Add(new("Joystick button",vjoy.State==VJoyState.Ready||onStick?"vJoy is a virtual joystick. Elite sees one of its buttons.":vjoy.State==VJoyState.TooManyButtons?CockpitWords.TooManyButtons:vjoy.State==VJoyState.NotChecked?"vJoy is a virtual joystick. It has not answered yet.":"vJoy is a virtual joystick. It was not found on this PC, and you can fly without it.",Why(RouteKind.Joystick),(onStick?"Chosen":"")+(button==null?"":(onStick?"  ·  ":"")+"JOY "+button.Button),onStick,button!=null,joystick));
        var other=!onStick&&!known.Contains(value.Keys);cards.Add(new(known.Length==0?"Keyboard key":"Another key","A normal key or chord. No vJoy needed.",known.Length==0?Why(RouteKind.Keyboard):"",other&&value.Keys!=null?"Chosen  ·  "+value.Keys.Label:"Pick one  ›",other&&value.Keys!=null,true,EditStep.Key));
        RouteList.Fill(cards);
    }
    void ShowPractice(SwitchDraft draft,string? said=null)
    {
        var ship=draft.Practice!;var action=draft.Action!;var value=draft.Value!;var on=ship.Switch==Position.On;
        PracticeFace.Kind=control.Kind;PracticeFace.Position=ship.Switch;
        var upperIsOn=control.Kind!=ControlKind.Lever;
        PracticeUpper.Content=upperIsOn?CockpitWords.On(control):CockpitWords.Off(control);PracticeLower.Content=upperIsOn?CockpitWords.Off(control):CockpitWords.On(control);
        PracticeUpper.Tag=on==upperIsOn?"here":null;PracticeLower.Tag=on==upperIsOn?null:"here";
        AutomationProperties.SetName(PracticeSwitch,$"{CockpitWords.Name(control)}, {(on?CockpitWords.On(control):CockpitWords.Off(control)).ToLowerInvariant()}. Flip it");
        PracticeShipText.Text=value.Mode==PressMode.Hold?on?"Held":"Not pressed":action.State==null?ship.Presses==1?"1 press":$"{ship.Presses} presses":ship.Ship switch{true=>action.State.OnWord,false=>action.State.OffWord,null=>"No report"};
        PracticeShipText.Foreground=(Brush)FindResource(action.State!=null&&ship.Ship==null&&value.Mode!=PressMode.Hold?"Attention":"Cool");
        PracticeShipName.Text=action.Title;
        PracticeText.Text=said??(draft.Practised is {} step?CockpitWords.Practice(control,action,value,step,ship.Ship):control.Kind==ControlKind.Detent?"Turn the selector.":control.Kind==ControlKind.Lever?"Move the lever.":"Flip the switch.");
        PracticeText.Foreground=(Brush)FindResource(said==null&&draft.Practised is {Kind:StepKind.Held}?"Attention":"Cool");
        PracticeCases.Visibility=Shown(value.Mode==PressMode.WhenNeeded);PracticeChange.Content="Change it on the ship";PracticeReport.Content=ship.Ship==null?"Let the ship report again":"Stop the ship’s reports";
        PracticeDone.Content=ship.SawBoth?"Continue":"Skip practice";PracticeDone.Style=(Style)FindResource(ship.SawBoth?"MainAction":"SideAction");
    }
    void RenderKeep(SwitchDraft draft)
    {
        KeepFacts.Fill(Facts(draft,compare:true));var dirty=IsDirty(control.Id);
        var stops=Issues(draft.Value).Where(StopsSaving).ToArray();
        Lead(SaveButton,"Save","to "+profile!.Name);SaveButton.IsEnabled=dirty&&stops.Length==0;
        SaveButton.ToolTip=stops.Length>0?CockpitWords.Issue(stops[0],Title_):dirty?null:"Nothing has changed yet.";
    }
}
