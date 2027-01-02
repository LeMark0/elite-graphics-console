using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using EliteGraphics.Core.Cockpit;
using InputDevice=EliteGraphics.Core.Cockpit.InputDevice;

namespace EliteGraphics.App.Cockpit;

/// <summary>Shows and changes what a stick or throttle does in Elite. Changes are kept on this PC until the pilot writes them into a copy of the preset.</summary>
public partial class HotasView : UserControl
{
    const int ShownActions=60;
    readonly Dictionary<string,Dictionary<InputRef,InputDraft>> answers=[];
    /// <summary>Unfinished answers of the preset on screen. Those of another preset wait there.</summary>
    Dictionary<InputRef,InputDraft> open=>answers.TryGetValue(map.PresetName,out var here)?here:answers[map.PresetName]=[];
    /// <summary>The setup those answers are for, by preset. Another window can turn the page to another one.</summary>
    readonly Dictionary<string,string> answered=[];
    HotasLink link=null!;CockpitHost host=null!;
    ControlMap map=new();MapDraft kept=new();IReadOnlyList<PanelUse> panel=[];
    DeviceFamily family=DeviceFamily.X56;InputDevice device=InputDevices.X56Stick;DeviceKey? key;bool assumed,planned;IReadOnlyList<DeviceUse> candidates=[];
    /// <summary>The part of an X52 the pilot looked at last. It stays while the page shows another device.</summary>
    DevicePart part;DevicePart On=>family==DeviceFamily.X52?part:DevicePart.Main;
    /// <summary>Opened: a question or a control stands beside the device. Without it the whole device is on the page with everything it does.</summary>
    Spot? at;Picking? pick;bool rendering,others,opened;string lookup="";
    /// <summary>Waiting for the pilot to choose a control: for an action, or as the new place of everything another input does.</summary>
    sealed record Picking(Spot? From,MapAction? Action,bool Listed=false);

    public HotasView(){InitializeComponent();IsVisibleChanged+=(_,_)=>{if(!IsVisible&&pressing){StopPressing();Render();}};foreach(var (way,name) in new[]{("","Whole movement"),("Neg_","One way (−)"),("Pos_","One way (+)")}){var tab=new RadioButton{GroupName="AxisWay",Content=name,Tag=way};tab.SetResourceReference(StyleProperty,"Segment");tab.Click+=(x,_)=>{if(Draft is {} draft){draft.Way=(string)((FrameworkElement)x).Tag;ShowActions(draft);}};Ways.Children.Add(tab);}Drawing.Picked+=x=>{if(SpotOf(x) is {} spot)Choose(spot);else Look(x);};Drawing.NubPressed+=()=>Look(null);foreach(var area in Enum.GetValues<InputArea>()){var tab=new RadioButton{GroupName="ActionArea",Content=area switch{InputArea.Srv=>"SRV",InputArea.OnFoot=>"On foot",InputArea.Menus=>"Menus",var x=>x.ToString()},Tag=area};tab.SetResourceReference(StyleProperty,"Segment");tab.Click+=Area_Click;Areas.Children.Add(tab);}}
    internal event Action? Changed;
    internal void Start(HotasLink link,CockpitHost host){this.link=link;this.host=host;SetupTools.Undo+=()=>Step(true);SetupTools.Redo+=()=>Step(false);SetupTools.History+=OpenHistory;Read();}

    // ---- What is there

    internal ControlMap Map=>map;
    internal int Open=>answers.Values.SelectMany(x=>x.Values).Count(IsAnswer);
    static bool IsAnswer(InputDraft x)=>x.Step is InputStep.Slot or InputStep.Effect;
    InputDevice? Known(string name)=>link.Of(name);
    string Says(BindingSlot? slot)=>InputWords.Binding(slot,link.Find);
    string Says(Spot spot)=>spot.Input is {} input?input.Label:InputWords.Token(spot.Ref.Token);
    string Full(Spot spot)=>InputWords.Input(spot.Ref.Device.Device,spot.Ref.Device.Index,spot.Ref.Token,link.Find);
    Spot? SpotOf(DeviceInput input)=>key==null||input.Token.Length==0?null:new(device,input,new(key,input.Token));
    Spot SpotOf(InputRef at){var model=Known(at.Device.Device);var whole=at with{Token=InputWords.Whole(at.Token)};return new(model,link.Find(at.Device.Device,at.Token)?.Input,whole);}
    /// <summary>What waits for a control whose signal nobody knows.</summary>
    string[] Waiting(DeviceInput input)=>[..kept.Changes.Where(x=>HotasLink.Parts(x).Any(y=>Known(y.Device)?.Id==device.Id&&link.Find(y.Device,y.Key)?.Input?.Id==input.Id)).Select(x=>TitleOf(x.Id.ActionId)).Distinct()];
    MapAction? Action(string id)=>map.Actions.FirstOrDefault(x=>x.Id==id);
    string TitleOf(string id)=>InputWords.Title(Action(id)?.Title??ActionCatalogue.Describe(id).Title);
    /// <summary>What a slot would have in the copy. A change that Elite's preset has overtaken does not count: it waits in the review.</summary>
    BindingSlot? Value(MapDraft draft,SlotId id)
    {
        if(!ReferenceEquals(after.Map,map)||!ReferenceEquals(after.Draft,draft))after=(map,draft,MapEditor.After(map,draft).Actions.ToDictionary(x=>x.Id));
        return after.Actions.GetValueOrDefault(id.ActionId) is not {} action?null:id.Slot switch{SlotKind.Primary=>action.Primary,SlotKind.Secondary=>action.Secondary,_=>action.Axis};
    }
    (ControlMap? Map,MapDraft? Draft,Dictionary<string,MapAction> Actions) after=(null,null,[]);

    /// <summary>Reads the preset again. Kept changes and open answers stay.</summary>
    internal void Read()
    {
        map=link.Map();var turned=map.State==ReadState.Ready&&preset.Length>0&&preset!=map.PresetName?Turned():"";if(map.State==ReadState.Ready)preset=map.PresetName;
        kept=link.Draft(map);panel=link.Panel();FollowPlaces();
        Recall();Match();if(reviewing||CanUndo)MakePlan();if(turned.Length>0){ended=ended.Length>0?turned+" "+ended:turned;host.Say(ended);}Render();
    }
    /// <summary>The preset this page was last about.</summary>
    string preset="";
    /// <summary>Elite uses another preset now, or the chosen one cannot be read any more. What was being done was meant for the one before, so nothing of it goes along. Open answers wait with their preset.</summary>
    string Turned()
    {
        var left=pick is {} asks?asks.From==null?" Nothing was assigned.":" Nothing was moved.":reviewing?$" The review of {preset} is closed.":at!=null&&answers.GetValueOrDefault(preset)?.GetValueOrDefault(at.Ref) is {} waiting&&IsAnswer(waiting)?$" The open answer waits in {preset}.":"";
        LeavePreset();ended="";return left.Length==0?"":$"This page shows {map.PresetName} now.{left}";
    }
    void LeavePreset(){StopPressing();pick=null;at=null;looked=null;apart=null;choosing=typedName=false;CloseReview();}
    void Match()
    {
        var known=map.State==ReadState.Ready;var choice=link.Match(map,family);candidates=known?choice.Candidates:[];key=known?choice.Key:null;assumed=known&&choice.Assumed;planned=known&&choice.Planned;
        device=link.Model(family,key)??device;Follow();if(pressing&&listened!=(device.Id,key))StopPressing();if(pressing&&pressed is {} token)Hear(token);
        if(candidates.Count<2)choosing=false;
        // Once the device is known, what the pilot looked at can be worked with.
        if(looked is {} look)
        {
            if(look.On!=family||look.Input is {} old&&device.Input(old.Id)==null)looked=null;
            else if(look.Input is {} seen){var same=device.Input(seen.Id)!;looked=(family,same);if(SpotOf(same) is {} found){at=found;looked=null;opened=true;}}
        }
        if(at!=null&&at.Device?.Id==device.Id&&key!=null&&at.Ref.Device!=key&&at.Input!=null)at=null;
        if(at?.Device!=null&&!Belongs(at.Device))at=null;if(at==null&&looked==null)opened=false;
    }
    /// <summary>An unfinished answer is about a control. It goes along when the device gets its name or the control another signal, and ends when the control has no known signal any more.</summary>
    /// <returns>Whether an answer is another one now, or gone.</returns>
    bool Follow()
    {
        InputRef? Now(Spot spot)
        {
            var at=spot.Ref;if(spot.Device is not {} old||link.Devices().FirstOrDefault(x=>x.Id==old.Id) is not {} model)return at;
            if(spot.Input is {Drawn:true} input){var token=model.Input(input.Id)?.Token;if(string.IsNullOrEmpty(token))return null;at=at with{Token=InputWords.Way(at.Token)+token};}
            return link.KeyOf(map,model) is {} named?MapEditor.Settle(map,at,named,link.Placed):at;
        }
        // No list and no drawing leads to a controller that is neither in the preset nor the one that stands for its model.
        bool Gone(InputRef x)=>!x.Device.IsPlanned&&map.Devices.All(y=>y.Key!=x.Device)&&(Known(x.Device.Device) is not {} model||link.KeyOf(map,model)!=x.Device);
        if(map.State!=ReadState.Ready)return false;var changed=false;var reasons=new List<string>();void End(string why){changed=true;if(!reasons.Contains(why))reasons.Add(why);ended=string.Join(" ",reasons);host.Say(ended);}
        // Only a change made here gives the setup of an answer its ID. Any other ID is a setup of another window.
        var setup=link.Setup(map).Id;if(answered.TryGetValue(map.PresetName,out var was)&&was!=setup){var some=pick!=null||open.Values.Any(IsAnswer);open.Clear();pick=null;if(some)End(OtherSetup);}answered[map.PresetName]=setup;
        var moves=new List<(InputRef To,InputDraft Draft)>();
        foreach(var (place,draft) in open.ToArray())
        {
            // The pilot saw one thing in a slot. Anything else in it is not what they answered about, and neither is a slot that this control does not work any more.
            var moved=Now(draft.Spot);var other=draft.Saw.Where(x=>!x.Value.Equals(Value(kept,x.Key))).Select(x=>x.Key).ToArray();
            if(draft.Slots.Append(draft.Instead).OfType<SlotId>().Where(x=>other.Contains(x)||moved!=null&&!MapEditor.Uses(map,kept,moved).Any(y=>y.Id==x&&!y.AsModifier)).ToArray() is {Length:>0} gone){open.Remove(place);End($"{TitleOf(gone[0].ActionId)} has changed, so the open question about it on {Full(draft.Spot)} is closed.");continue;}
            if(other.Length>0)
            {
                changed=true;draft.Fixes.RemoveAll(x=>other.Contains(x.Fix.Slot));draft.Left.ExceptWith(other);if(draft.Slot is {} slot&&other.Contains(new(draft.ActionId!,slot)))draft.Slot=null;foreach(var x in other)draft.Saw.Remove(x);
            }
            var pairs=draft.Pairs.Select(x=>(From:Now(x.From),To:Now(x.To))).ToArray();
            var still=moved==place&&pairs.Zip(draft.Pairs).All(x=>x.First.From==x.Second.From.Ref&&x.First.To==x.Second.To.Ref);if(still&&SpotOf(place)==draft.Spot)continue;
            open.Remove(place);if(moved==null||pairs.Any(x=>x.From==null||x.To==null)){if(IsAnswer(draft))End($"The open answer on {Full(draft.Spot)} is closed, because the signal of a control in it is not known any more.");continue;}
            moves.Add((moved,draft.For(SpotOf(moved),pairs.Select(x=>(SpotOf(x.From!),SpotOf(x.To!))).ToArray(),!still)));
        }
        // Two controls can exchange their signals, so every answer leaves its place before the first one takes a new one.
        // An answer goes before a question that was only looked at.
        foreach(var (to,draft) in moves.OrderBy(x=>!IsAnswer(x.Draft)))if(!open.TryAdd(to,draft)&&IsAnswer(draft))if(!IsAnswer(open[to]))open[to]=draft;else End($"The open answer on {Full(draft.Spot)} is closed, because another one is open there.");
        foreach(var (place,draft) in open.ToArray())
        {
            if(Gone(place)||draft.Pairs.Any(x=>Gone(x.From.Ref)||Gone(x.To.Ref))){open.Remove(place);if(IsAnswer(draft))End($"The open answer on {Full(draft.Spot)} is closed, because this preset does not have that controller now.");continue;}
            // The effect is worked out on what is there. When that makes another one of it, the pilot did not see it yet.
            if(draft.Step!=InputStep.Effect)continue;var work=Work(draft);if(work.Problem==EditProblem.NeedsSlot){draft.Step=InputStep.Slot;changed=true;continue;}
            var told=Told(work);if(draft.Told is {} seen&&!seen.SequenceEqual(told))draft.Overtaken=changed=true;draft.Told=told;draft.Looked??=Slots(work);
        }
        if(pick is {From:{} from} asks){if(Now(from) is not {} here){pick=null;End($"Nothing was moved. The signal of {Full(from)} is not known any more.");}else if(Gone(here)){pick=null;End($"Nothing was moved. This preset does not have the controller of {Full(from)} now.");}else if(here!=from.Ref)pick=asks with{From=SpotOf(here)};}
        // A report of Windows is about its signal. Everything else on the page is about a control.
        if(at!=null&&!(pressing&&pressed!=null))
        {
            if(Now(at) is {} here){if(here!=at.Ref)at=SpotOf(here);}
            else{looked=at.Device?.Id==device.Id&&device.Input(at.Input!.Id) is {} silent?(family,silent):null;at=null;}
        }
        if(apart!=null)apart=Now(apart.Spot) is {} place?apart with{Spot=SpotOf(place)}:null;
        // The drawing and the editor are about one controller. When the page has another one by now, the open control is offered like one that was searched for.
        if(at is {Device:not null} there&&there.Ref.Device!=key){at=null;asked=null;apart=Offer(there,Says(there),()=>true);}
        if(apart is {} sought&&(sought.Show is DeviceUse use&&(use.Key==key||candidates.All(x=>x.Key!=use.Key))||!sought.Holds()))apart=null;
        return changed;
    }
    /// <summary>All the effect says: what changes, what it means, and what else the actions have.</summary>
    object?[] Told(Outcome work)=>[..work.Steps,..work.Findings,..work.Steps.Select(x=>x.Id.ActionId).Distinct().SelectMany(x=>Enum.GetValues<SlotKind>().Select(y=>Value(work.Draft,new(x,y))))];
    Dictionary<SlotId,(Read Had,Read Gets)> Slots(Outcome work)=>work.Steps.Select(x=>x.Id.ActionId).Distinct().SelectMany(x=>Enum.GetValues<SlotKind>().Select(y=>new SlotId(x,y))).ToDictionary(x=>x,x=>(Had:Reads(Value(kept,x)),Gets:Reads(Value(work.Draft,x))));
    Read Reads(BindingSlot? slot)=>slot is {IsEmpty:false}?new(slot,Says(slot),string.Join(" and ",slot.Modifiers.Select(x=>InputWords.Input(x.Device,x.DeviceIndex,x.Key,link.Find)))):new(slot,"Nothing","");
    /// <summary>What is different since the pilot answered, slot by slot. The signal is named where the words alone would read the same.</summary>
    SinceLine[] Since(InputDraft draft,Outcome work)
    {
        var now=Slots(work);var then=draft.Looked??now;var all=new List<SinceLine>();
        foreach(var action in then.Keys.Union(now.Keys).GroupBy(x=>x.ActionId).OrderBy(x=>TitleOf(x.Key),StringComparer.OrdinalIgnoreCase))
        {
            var title=TitleOf(action.Key);if(action.Any(x=>!now.ContainsKey(x))||action.Any(x=>!then.ContainsKey(x))){all.Add(new(title+(now.ContainsKey(action.First())?" was not part of it.":" is not part of it any more."),"",""));continue;}
            // What an action has explains what it would get. Only without the first the second is said.
            var has=action.Where(x=>!Equals(then[x].Had.Slot,now[x].Had.Slot)).Select(x=>Line(x,then[x].Had,now[x].Had,"")).ToArray();
            all.AddRange(has.Length>0?has:action.Where(x=>!Equals(then[x].Gets.Slot,now[x].Gets.Slot)).Select(x=>Line(x,then[x].Gets,now[x].Gets,", after this change")));
            SinceLine Line(SlotId id,Read a,Read b,string when)
            {
                var head=title+", "+InputWords.Slot(id.Slot).ToLowerInvariant()+when;
                if(a.Slot is {IsEmpty:false} x&&b.Slot is {IsEmpty:false} y&&x.Hold==y.Hold&&(x.Device,x.DeviceIndex,x.Key)==(y.Device,y.DeviceIndex,y.Key)&&x.Modifiers.Count>0&&y.Modifiers.Count>0)return Two(head+": the button that is held",a.Held,b.Held,x.Modifiers.Select(z=>z.Key),y.Modifiers.Select(z=>z.Key));
                return Two(head,a.Words,b.Words,Keys(a.Slot),Keys(b.Slot));
            }
        }
        return [..all];
        static IEnumerable<string> Keys(BindingSlot? x)=>x is {IsEmpty:false}?x.Modifiers.Select(y=>y.Key).Prepend(x.Key):[];
        static SinceLine Two(string head,string a,string b,IEnumerable<string> keysA,IEnumerable<string> keysB)
        {
            static string Signals(IEnumerable<string> keys)=>"  ·  "+string.Join(" and ",keys.Select(InputWords.Token));
            return a==b?new(head,a+Signals(keysA),b+Signals(keysB)):new(head,a,b);
        }
    }
    /// <summary>A message, and after it why an answer went by the way.</summary>
    void Tell(string text){host.Say(ended.Length>0?text+" "+ended:text);ended="";}
    const string OtherSetup="The page has another setup now, so the open answers of the one before are closed.";
    /// <summary>Why an open answer went without the pilot. The next message says it as well.</summary>
    string ended="";
    bool Belongs(InputDevice model)=>link.Family(model)==family;
    /// <summary>On the drawing that is on the page.</summary>
    bool IsHere(Spot spot)=>spot.Device!=null&&Belongs(spot.Device)&&(spot.Input?.Part??On)==On;
    /// <summary>Turns the page to the device and the part a control is on.</summary>
    void Turn(Spot spot){family=link.Family(spot.Device!);if(family==DeviceFamily.X52&&spot.Input is {Drawn:true} input)part=input.Part;Match();}
    internal DeviceFamily Family=>family;
    internal bool IsShown=>Visibility==Visibility.Visible;
    internal string NameOf(DeviceFamily which)=>link.Match(map,which).Key is {} found&&link.Model(which,found) is {} model?model.Name:which==DeviceFamily.X56?"X56 stick":"X52";
    /// <summary>A fact about the preset. Whether the device is plugged in is not known here, and not claimed.</summary>
    internal string Note(DeviceFamily which)
    {
        if(map.State!=ReadState.Ready)return "Bindings not read";
        var choice=link.Match(map,which);if(choice.Match==DeviceMatch.Several)return choice.Candidates.Count==1?"Not the one you chose":"Named more than once";if(choice.Key==null)return "Not in the preset";
        var used=link.Inputs(map,kept,choice.Key).Count;if(choice.Planned||choice.Assumed)return used==0?"Not in the preset":used==1?"Planned, 1 control":$"Planned, {used} controls";return used==1?"1 control in use":$"{used} controls in use";
    }
    internal IReadOnlyList<KeptRow> KeptRows=>kept.Changes.Select(x=>{var spot=new[]{x.After,x.Before}.SelectMany(OnDevices).FirstOrDefault();return new KeptRow(x.Id,TitleOf(x.Id.ActionId),x.After.IsEmpty?"Nothing, was "+Says(x.Before):Says(x.After),spot);}).OrderBy(x=>x.Title,StringComparer.OrdinalIgnoreCase).ToArray();
    internal void ShowKept(KeptRow row){CloseReview();StopPressing();pick=null;
        // What Elite's preset has overtaken is settled in the review, not on a control.
        if(kept.Changes.FirstOrDefault(x=>x.Id==row.Id) is {} change&&!change.After.Equals(Value(kept,row.Id))){OpenReview();Changed?.Invoke();return;}
        if(row.At is {} spot)GoTo(spot,row.Title,()=>KeptRows.Any(x=>x.Id==row.Id&&x.At?.Ref==spot.Ref));else Render();}
    /// <summary>The controls of a slot that a page has: the one that is pressed, then those that are held with it.</summary>
    IEnumerable<Spot> OnDevices(BindingSlot slot)=>slot.IsEmpty?[]:slot.Modifiers.Select(x=>new InputRef(new(x.Device,x.DeviceIndex),x.Key)).Prepend(new(new(slot.Device,slot.DeviceIndex),slot.Key)).Where(x=>Known(x.Device.Device)!=null).Select(SpotOf);
    /// <summary>
    /// Opens a control the pilot asked for. The drawing, the words and every edit are about one controller, so a control of another one is not opened here: the page says where it is and offers to show that one.
    /// False: the page is not on the control.
    /// </summary>
    bool GoTo(Spot spot,string title,Func<bool> holds)
    {
        pick=null;apart=null;choosing=false;Turn(spot);var silent=spot.Input is {Token.Length:0};
        if(spot.Device!.Id==device.Id&&(spot.Ref.Device==key||silent)){if(silent)Look(spot.Input);else{at=spot;looked=null;opened=true;others=spot.Input?.Drawn!=true;Render();}return true;}
        at=null;looked=null;apart=Offer(spot,title,holds);
        // A change for a controller the preset does not name is settled in the review.
        if(apart==null){OpenReview();Changed?.Invoke();return false;}
        opened=true;others=false;Render();FocusNext();return false;
    }
    /// <summary>The way to a control of another controller. Null when the page cannot show that one.</summary>
    Apart? Offer(Spot spot,string title,Func<bool> holds)=>candidates.FirstOrDefault(x=>x.Key==spot.Ref.Device) is {} named?new(spot,title,named,spot.Device!.Name+", "+Number(named.Key),holds):planned&&spot.Ref.Device.IsPlanned&&spot.Device!.Id!=device.Id?new(spot,title,spot.Device,spot.Device.Name,holds):null;
    static string Number(DeviceKey? key)=>key!=null&&InputWords.Which(key.Device,key.Index) is {Length:>0} which?which:"the one without a number";
    /// <summary>A control of another controller than the one on the page, and the question which one to show.</summary>
    Apart? apart;bool choosing;
    internal void UsePreset(string name){link.UsePreset(name);LeavePreset();preset="";Read();}
    internal void Show(DeviceFamily next)
    {
        if(family==next&&IsVisible){CloseReview();Render();return;}
        family=next;others=opened=whole=explained=choosing=false;at=null;looked=null;apart=null;CloseReview();StopPressing();Match();Render();
    }

    // ---- Choosing an input

    /// <summary>A click on the drawing, a row in a list, or a press that was found. While a place is asked for, it is the answer.</summary>
    void Choose(Spot? spot)
    {
        if(spot==null)return;StopPressing();looked=null;apart=null;explained=choosing=false;
        if(pick is {} asked){Place(asked,spot);return;}
        // The label goes away once its control is open, so the keyboard moves on to what opened.
        var wasOnMap=Drawing.IsKeyboardFocusWithin;Leave();at=spot;opened=true;lookup="";rendering=true;FindBox.Text="";rendering=false;Render();if(wasOnMap)FocusSpot();
    }
    /// <summary>
    /// A control of the device on the page that cannot be worked with yet: the preset does not have the device, names two of them or was not read, or its signal is not known.
    /// It is chosen all the same, and the page says what it is and what comes next. Input is null for the mouse nub.
    /// </summary>
    (DeviceFamily On,DeviceInput? Input)? looked;
    /// <summary>The whole device although it is not clear yet which one it is.</summary>
    bool whole;
    void Look(DeviceInput? input)
    {
        StopPressing();apart=null;explained=choosing=false;if(pick!=null){if(input!=null)looked=(family,input);Render();return;}
        var wasOnMap=Drawing.IsKeyboardFocusWithin;Leave();at=null;looked=(family,input);opened=true;others=false;lookup="";rendering=true;FindBox.Text="";rendering=false;Render();if(wasOnMap)FocusNext();
    }
    /// <summary>What can be done about a device that is not clear, or the way back.</summary>
    void FocusNext(){UpdateLayout();var next=UiParts(Cards).Concat(UiParts(Unread)).FirstOrDefault(x=>x.IsVisible&&x.IsEnabled);if(next!=null)next.Focus();else AllButton.Focus();}
    static IEnumerable<Button> UiParts(DependencyObject at){for(var i=0;i<VisualTreeHelper.GetChildrenCount(at);i++){var child=VisualTreeHelper.GetChild(at,i);if(child is Button button)yield return button;foreach(var inner in UiParts(child))yield return inner;}}
    const string elsewhere="Say which one",another="Show another one";
    void State_Click(object sender,RoutedEventArgs e){if(StateButton.Content as string==elsewhere){OpenReview();Changed?.Invoke();return;}if(StateButton.Content as string==another){choosing=true;Render();FocusNext();return;}if(Standing.Text.Length==0&&!planned){Press_Click(sender,e);return;}whole=opened=false;looked=null;at=null;explained=planned;Render();FocusNext();}
    /// <summary>What a plan waits for stands beside the device.</summary>
    bool explained;
    /// <summary>Why nothing can be changed for this device yet, and the word on the button that leads on. Empty: nothing stands in the way.</summary>
    (string Text,string Next) Standing=>map.State!=ReadState.Ready?(InputWords.Map(map),"What to do"):key!=null?("",""):candidates.Count==1?($"The {NameOf(family)} you chose is not in this preset now.","Choose again"):candidates.Count>0?($"This preset names more than one {(family==DeviceFamily.X56?"X56 stick":"X52")}.","Choose which one"):
        ("The two X52 models number their buttons differently.","Choose your model");
    string Article=>device.Name.StartsWith('X')?"The "+device.Name:device.Name;
    /// <summary>A question nobody started to answer leaves nothing behind.</summary>
    void Leave(){if(at!=null&&open.GetValueOrDefault(at.Ref) is {Step:InputStep.What,Search:""})open.Remove(at.Ref);}
    void Place(Picking asked,Spot to)
    {
        var said=Replaces(to);
        if(asked.Action is {} action)
        {
            at=to;opened=true;open[to.Ref]=new(to){Task=InputTask.Assign,ActionId=action.Id,Step=InputStep.Effect};pick=null;Settle(open[to.Ref]);if(said.Length>0)host.Say(said);return;
        }
        var from=asked.From!;if(from.Ref==to.Ref){PickText.Text="That is the same control. Pick another one.";return;}
        // Everything one input does moves together, so the answer belongs to the place it goes to.
        at=to;opened=true;open[to.Ref]=new(to){Task=InputTask.Move,Pairs=[(from,to)],Step=InputStep.Effect};pick=null;Settle(open[to.Ref]);if(said.Length>0)host.Say(said);
    }
    /// <summary>What to say when a new answer goes where another one waits. Empty: none does.</summary>
    string Replaces(Spot to)=>open.GetValueOrDefault(to.Ref) is {} waiting&&IsAnswer(waiting)?$"This takes the place of an open answer on {Full(to)}.":"";
    void CancelPick_Click(object sender,RoutedEventArgs e){var from=pick?.From;var listed=pick?.Listed==true;pick=null;if(from is {Device:not null}){if(GoTo(from,Says(from),()=>true)&&listed){others=true;Render();}}else{if(from!=null){at=from;opened=others=true;}Render();}}
    void Part_Click(object sender,RoutedEventArgs e){StopPressing();part=ReferenceEquals(sender,StickPart)?DevicePart.Stick:DevicePart.Main;others=opened=explained=choosing=false;apart=null;Leave();at=null;looked=null;if(key==null)whole=true;Render();}
    void Side_Click(object sender,RoutedEventArgs e){StopPressing();others=ReferenceEquals(sender,OtherSide);opened=choosing=false;apart=null;Leave();at=null;looked=null;if(key==null)whole=true;Render();}
    /// <summary>Back to the whole device. An answer that is not kept yet waits on its control.</summary>
    void All_Click(object sender,RoutedEventArgs e)=>ShowAll();
    void ShowAll(){var last=at?.Input?.Id??looked?.Input?.Id;StopPressing();Leave();looked=null;apart=null;explained=choosing=false;whole=true;opened=others=false;lookup="";rendering=true;FindBox.Text="";rendering=false;Render();if(last!=null&&Drawing.Keys.TryGetValue(last,out var row))row.Focus();}
    protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.Key==Key.Escape&&!e.Handled&&pick==null&&!reviewing&&(opened||explained||choosing||pressing||lookup.Length>0)){ShowAll();e.Handled=true;}}
    void Other_Click(object sender,RoutedEventArgs e){if(((FrameworkElement)sender).DataContext is OtherRow row)Choose(row.Spot);}
    InputDraft? Draft=>at==null?null:open.GetValueOrDefault(at.Ref);

    // ---- Rest

    void Add_Click(object sender,RoutedEventArgs e){if(Draft is {} waiting&&IsAnswer(waiting)){waiting.Step=InputStep.Effect;Settle(waiting);return;}Ask(null);}
    void Ask(SlotId? instead){var draft=open[at!.Ref]=new(at){Instead=instead,Area=instead==null?InputArea.Ship:AreaOf(Action(instead.ActionId)?.Mode??GameMode.Ship)};if(instead!=null)draft.Saw[instead]=Value(kept,instead)!;Render();ActionSearch.Focus();}
    void Use_Click(object sender,RoutedEventArgs e){if(((FrameworkElement)sender).DataContext is UseLine line)Ask(line.Id);}
    void Clear_Click(object sender,RoutedEventArgs e){if(((FrameworkElement)sender).DataContext is UseLine line){var draft=open[at!.Ref]=new(at){Task=InputTask.Clear,Slots=[line.Id],Step=InputStep.Effect};draft.Saw[line.Id]=Value(kept,line.Id)!;Settle(draft);}}
    void Move_Click(object sender,RoutedEventArgs e){pick=new(at,null,others);
        // From the list of what the old stick did, it goes to the new one. The device list still leads anywhere else.
        if(others&&OnOldStick(at!)&&link.Match(map,DeviceFamily.X56).Key!=null){family=DeviceFamily.X56;at=null;Match();}others=false;
        Render();Drawing.Keys.Values.First().Focus();}

    // ---- What should it do?

    static InputArea AreaOf(GameMode mode)=>mode switch{GameMode.Ship or GameMode.Landing or GameMode.FlightAssistOff or GameMode.HeadLook or GameMode.Always=>InputArea.Ship,GameMode.Srv or GameMode.SrvTurret=>InputArea.Srv,GameMode.OnFoot or GameMode.OnFootWheel=>InputArea.OnFoot,GameMode.Menu or GameMode.Map=>InputArea.Menus,_=>InputArea.All};
    void Area_Click(object sender,RoutedEventArgs e){if(Draft is {} draft){draft.Area=(InputArea)((FrameworkElement)sender).Tag;ActionScroll.ScrollToTop();ShowActions(draft);}}
    void ActionSearch_Changed(object sender,TextChangedEventArgs e){if(rendering||Draft is not {} draft)return;draft.Search=ActionSearch.Text;ShowActions(draft);}
    void ActionSearch_KeyDown(object sender,KeyEventArgs e)=>IntoList(e,ActionList);
    static void IntoList(KeyEventArgs e,ItemsControl list)
    {
        if(e.Key is not(Key.Down or Key.Return)||list.Items.Count==0)return;
        e.Handled=true;list.UpdateLayout();((UIElement)list.ItemContainerGenerator.ContainerFromIndex(0)).MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }
    void Side_SizeChanged(object sender,SizeChangedEventArgs e){ActionScroll.MaxHeight=Math.Max(140,e.NewSize.Height-196);if(EffectStep.IsVisible&&Draft is {} draft&&IsSwap(draft))RenderEffect(draft);}
    void ShowActions(InputDraft draft)
    {
        foreach(RadioButton tab in Areas.Children)tab.IsChecked=(InputArea)tab.Tag==draft.Area;
        var whole=InputWords.IsAxis(draft.Spot.Ref.Token);var axis=whole&&draft.Way.Length==0;Ways.Visibility=Shown(whole);foreach(RadioButton way in Ways.Children)way.IsChecked=(string)way.Tag==draft.Way;
        var all=Search(map.Actions.Where(x=>x.IsAxis==axis),draft.Search).ToArray();var found=all.Where(x=>draft.Area==InputArea.All||AreaOf(x.Mode)==draft.Area).ToArray();
        ActionList.Fill(found.Take(ShownActions).Select(x=>new ActionLine(x,Note(x),x.Editable,null)).ToArray());
        var elsewhere=all.Length-found.Length;
        ActionNote.Text=(found.Length==0?"Nothing here matches. ":found.Length>ShownActions?$"{ShownActions} of {found.Length} shown. Type to narrow the list. ":"")+(draft.Search.Trim().Length>0&&elsewhere>0?$"{elsewhere} more under All. ":"")+(!whole?"":axis?"The whole movement takes axis actions.":"One way works like a button. Try in Elite which way it is.")+(map.Actions.Count<100?$" This preset has only {map.Actions.Count} actions. Elite adds the others when it saves the preset.":"");
    }
    /// <summary>Where an action is now, in the mode it belongs to.</summary>
    string Note(MapAction action)
    {
        var ways=(action.IsAxis?new[]{SlotKind.Axis}:[SlotKind.Primary,SlotKind.Secondary]).Select(x=>Value(kept,new(action.Id,x))).Where(x=>x is {IsEmpty:false}).Select(Says).ToArray();
        return InputWords.Mode(action.Mode)+"  ·  "+(ways.Length==0?"not assigned":string.Join(", ",ways))+(action.Editable?"":"  ·  "+Fixed(action));
    }
    string Fixed(MapAction action)=>action.Preset!=map.PresetName?"from "+action.Preset:"cannot be changed here";
    static IEnumerable<MapAction> Search(IEnumerable<MapAction> actions,string text)
    {
        static string Plain(string value)=>value.ToLowerInvariant().Replace('ё','е');
        var words=Plain(text).Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
        return actions.Where(x=>{var all=Plain(string.Join('\n',x.Aliases.Prepend(x.Id).Prepend(x.Title).Append(InputWords.Mode(x.Mode))));return words.All(all.Contains);}).OrderBy(x=>x.Mode==GameMode.Unknown).ThenBy(x=>words.Length>0&&!Plain(x.Title).StartsWith(words[0],StringComparison.Ordinal)).ThenBy(x=>x.Title,StringComparer.OrdinalIgnoreCase);
    }
    void Action_Click(object sender,RoutedEventArgs e)
    {
        if(((FrameworkElement)sender).DataContext is not ActionLine line)return;
        if(lookup.Length>0){Found(line);return;}
        var draft=Draft!;draft.Task=InputTask.Assign;draft.ActionId=line.Action.Id;draft.Slot=null;draft.Fixes.Clear();draft.Step=InputStep.Effect;Settle(draft);
    }

    // ---- Where is an action?

    void FindBox_Changed(object sender,TextChangedEventArgs e){if(rendering)return;StopPressing();lookup=FindBox.Text.Trim();Render();}
    void FindBox_KeyDown(object sender,KeyEventArgs e){if(e.Key==Key.Escape&&FindBox.Text.Length>0){FindBox.Text="";e.Handled=true;}else if(lookup.Length>0)IntoList(e,ActionList);}
    IReadOnlyList<Spot> Places(MapAction action)=>(action.IsAxis?new[]{SlotKind.Axis}:[SlotKind.Primary,SlotKind.Secondary]).Select(x=>Value(kept,new(action.Id,x))).OfType<BindingSlot>().SelectMany(x=>OnDevices(x).Select((y,i)=>(Spot:y,Held:i>0||Known(x.Device)==null))).OrderBy(x=>x.Held).Select(x=>x.Spot).ToArray();
    void ShowLookup()
    {
        var found=Search(map.Actions,lookup).ToArray();
        ActionList.Fill(found.Take(ShownActions).Select(x=>{var places=Places(x);return new ActionLine(x,Note(x),places.Count>0||x.Editable,places.FirstOrDefault(y=>IsHere(y)&&y.Ref.Device==key)??places.FirstOrDefault(y=>y.Ref.Device==key)??places.FirstOrDefault(IsHere)??places.FirstOrDefault(y=>Belongs(y.Device!))??places.FirstOrDefault());}).ToArray());
        ActionNote.Text=found.Length==0?"No action matches. Try another word, or Elite’s own name for it.":found.Length>ShownActions?$"{ShownActions} of {found.Length} shown. Type to narrow the list.":"Pick one to see its control. One that is on no control can be put on one.";
    }
    void Found(ActionLine line)
    {
        lookup="";rendering=true;FindBox.Text="";rendering=false;
        if(line.At is {} spot)
        {
            var silent=spot.Input is {Token.Length:0};var held=!silent&&MapEditor.Uses(map,kept,spot.Ref).Where(x=>x.Id.ActionId==line.Action.Id).All(x=>x.AsModifier);
            if(GoTo(spot,line.Title,()=>Action(line.Action.Id) is {} now&&Places(now).Any(x=>x.Ref==spot.Ref))){if(silent)FocusNext();else FocusSpot();}host.Say(line.Title+(silent?" waits on ":held?" needs this held: ":" is on ")+Full(spot)+".");return;
        }
        pick=new(null,line.Action);others=false;Render();Drawing.Keys.Values.First().Focus();
    }
    void FocusSpot(){UpdateLayout();if(AddButton.IsVisible)AddButton.Focus();else AllButton.Focus();}

    // ---- Slot and effect

    /// <summary>Works an answer out on top of everything kept, and checks the whole result.</summary>
    Outcome Work(InputDraft draft)
    {
        var result=kept;var problem=EditProblem.None;IReadOnlyList<SlotKind> choices=[];
        void Take(Edit edit){problem=edit.Problem;choices=edit.Choices;if(edit.Problem==EditProblem.None)result=edit.Draft;}
        switch(draft.Task)
        {
            case InputTask.Clear:Take(MapEditor.Clear(map,result,draft.Slots));break;
            case InputTask.Assign:
                if(draft.Instead is {} old)Take(MapEditor.Clear(map,result,[old]));
                if(problem==EditProblem.None)Take(MapEditor.Assign(map,result,draft.Spot.Ref with{Token=draft.Way+draft.Spot.Ref.Token},draft.ActionId!,draft.Slot));break;
            default:
                foreach(var (from,to) in draft.Pairs)
                {
                    var moving=MapEditor.Uses(map,result,from.Ref).Where(x=>x.Editable&&!draft.Left.Contains(x.Id)).Select(x=>x.Id).ToArray();
                    if(moving.Length>0)Take(MapEditor.Move(map,result,from.Ref,to.Ref,moving));if(problem!=EditProblem.None)break;
                }
                break;
        }
        if(problem!=EditProblem.None)return new(kept,problem,choices,[],[]);
        foreach(var fix in draft.Fixes.ToArray())
        {
            if(MapCheck.Check(map,result,panel).FirstOrDefault(fix.IsFor) is not {} finding){draft.Fixes.Remove(fix);continue;}
            var mended=MapCheck.Apply(map,result,finding,fix.Fix);if(mended.Problem==EditProblem.None)result=mended.Draft;
        }
        var before=MapCheck.Check(map,kept,panel);
        return new(result,EditProblem.None,[],Steps(result),MapCheck.Check(map,result,panel).Where(x=>!before.Contains(x)).ToArray());
    }
    SlotChange[] Steps(MapDraft result)=>result.Changes.Concat(kept.Changes).Select(x=>x.Id).Distinct().Select(x=>new SlotChange(x,Value(kept,x)!,Value(result,x)!)).Where(x=>!Equals(x.Before,x.After)).ToArray();
    /// <summary>Shows the effect, or first asks which slot gives way.</summary>
    void Settle(InputDraft draft){draft.Told=null;draft.Looked=null;draft.Overtaken=false;draft.Step=Work(draft).Problem==EditProblem.NeedsSlot?InputStep.Slot:InputStep.Effect;Render();SideScroll.ScrollToTop();host.Changed();Changed?.Invoke();}
    void Slot_Click(object sender,RoutedEventArgs e){Draft!.Step=InputStep.Slot;Render();}
    void Fix_Click(object sender,RoutedEventArgs e)
    {
        if(((FrameworkElement)sender).DataContext is not FixCard card)return;
        if(reviewing){if(card.Fix is {} way)Try(()=>{if(MapCheck.Apply(map,kept,card.Finding,way) is {Problem:EditProblem.None} mended)KeepInstead(card.Title,mended.Draft);});return;}
        if(Draft is not {} draft)return;
        if(card.Fix is not {} fix){draft.Step=InputStep.What;Render();return;}
        if(fix.Kind==FixKind.LeaveOut&&draft.Task==InputTask.Move)draft.Left.Add(fix.Slot);else draft.Fixes.Add(new(card.Finding,fix));if(Value(kept,fix.Slot) is {} had)draft.Saw.TryAdd(fix.Slot,had);Settle(draft);
    }
    void Include_Click(object sender,RoutedEventArgs e)
    {
        if(((FrameworkElement)sender).DataContext is not ChangeLine line||Draft is not {} draft)return;
        if(!draft.Left.Remove(line.Id)){draft.Left.Add(line.Id);draft.Saw[line.Id]=Value(kept,line.Id)!;}Settle(draft);
        EffectLines.UpdateLayout();var index=EffectLines.Items.OfType<ChangeLine>().ToList().FindIndex(x=>x.Id==line.Id);if(index>=0)((UIElement)EffectLines.ItemContainerGenerator.ContainerFromIndex(index)).MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }
    void Keep_Click(object sender,RoutedEventArgs e)=>Try(()=>
    {
        // What the pilot sees is what is kept: when the ground has moved since, they look again.
        var draft=Draft!;if(Follow()){Render();return;}var work=Work(draft);if(work.Problem!=EditProblem.None||work.Blocked||work.Steps.Count==0)return;
        Change(StepName(draft),work.Draft);if(CanUndo)MakePlan();open.Remove(draft.Spot.Ref);if(BackToOldStick(draft)){host.Changed();Changed?.Invoke();return;}
        Render();FocusSpot();
        Tell(kept.Changes.Count==1?"Kept. 1 change waits here. Elite’s files are as they were.":$"Kept. {kept.Changes.Count} changes wait here. Elite’s files are as they were.");host.Changed();Changed?.Invoke();
    });
    void Cancel_Click(object sender,RoutedEventArgs e){if(at!=null)open.Remove(at.Ref);Render();FocusSpot();host.Changed();Changed?.Invoke();}
    void Back_Click(object sender,RoutedEventArgs e)
    {
        if(lookup.Length>0){FindBox.Text="";return;}
        if(Asking){asked=null;Render();RestPlaceLink.Focus();return;}
        if(apart!=null||choosing){ShowAll();return;}
        if(Draft is not {} draft)return;
        if(draft.Step==InputStep.Effect&&draft.Task==InputTask.Assign||draft.Step==InputStep.Slot){draft.Step=InputStep.What;Render();ActionSearch.Focus();}
        else Cancel_Click(sender,e);
    }
    /// <summary>After a failure everything is read again, the review with it, because another copy of the console may have changed it.</summary>
    void Try(Action action){ended="";try{action();}catch(Exception ex){Read();Changed?.Invoke();Tell(ex.Message);}}

    // ---- Cards: which device, which slot, which control

    void Token_Click(object sender,RoutedEventArgs e){asked=at!.Ref;Render();}
    /// <summary>The signal the page asks about: which control sends it. The question ends when another one is on the page.</summary>
    InputRef? asked;bool Asking=>at!=null&&asked==at.Ref;
    void Card_Click(object sender,RoutedEventArgs e)=>Try(()=>
    {
        switch(((PlainCard)((FrameworkElement)sender).DataContext).Choice)
        {
            case DeviceUse use:link.Pick(use);Shows();break;
            case InputDevice model:link.PickModel(model);explained=false;Shows();break;
            case SlotKind slot when Draft is {} draft:draft.Slot=slot;draft.Saw[new(draft.ActionId!,slot)]=Value(kept,new(draft.ActionId!,slot))!;draft.Step=InputStep.Effect;Settle(draft);break;
            case DeviceInput place when at is {} spot:link.PlaceInput(device,spot.Ref.Token,place.Id);kept=link.Draft(map);FollowPlaces();asked=null;var there=SpotOf(spot.Ref);Turn(there);at=there;looked=null;opened=true;others=false;Render();FocusSpot();break;
        }
        // Another controller is on the page now. What the pilot looked for on it opens.
        void Shows(){var sought=apart;apart=null;choosing=false;kept=link.Draft(map);Match();if(sought!=null&&!sought.Holds()){Render();Tell($"{sought.Title} is not there any more with this choice. Search for it again.");}else if(sought!=null){if(GoTo(SpotOf(sought.Spot.Ref),sought.Title,sought.Holds)&&at!=null)FocusSpot();}else Render();Changed?.Invoke();}
    });

    // ---- Drawing

    static Visibility Shown(bool value)=>value?Visibility.Visible:Visibility.Collapsed;
    Brush Tone(string name)=>(Brush)FindResource(name);
    /// <summary>The device the list on the left was last told about.</summary>
    DeviceFamily? told;
    internal void Render()
    {
        if(link==null)return;Follow();if(!Asking)asked=null;if(told!=family){told=family;Changed?.Invoke();}
        rendering=true;
        try
        {
            var readable=map.State==ReadState.Ready;
            Title.Text=NameOf(family);PartTabs.Visibility=Shown(family==DeviceFamily.X52&&!reviewing);if(family==DeviceFamily.X52)RenderParts();
            Subtitle.Text=!readable?"":map.PresetName+(planned?"  ·  planned":assumed?"  ·  not in this preset":"")+"  ·  "+(family==DeviceFamily.X52&&key==null&&(candidates.Count==0&&!link.ModelChosen||candidates.Select(x=>x.InputDeviceId).Distinct().Count()>1)?"Logitech / Saitek, standard or Pro":device.Product);
            UnreadText.Text=InputWords.Map(map);HeaderTools.Visibility=Shown(readable&&!reviewing);SetupTools.Visibility=Shown(readable);if(readable)RenderSteps();
            Body.Visibility=Shown(!readable||!reviewing);Review.Visibility=Shown(readable&&reviewing);
            if(readable&&reviewing){RenderReview();return;}
            RenderDrawing();RenderSide();
        }
        finally{rendering=false;}
    }
    /// <summary>Both parts of an X52 with how many of their controls the preset uses.</summary>
    void RenderParts()
    {
        var used=key==null?[]:link.Inputs(map,kept,key);
        foreach(var (tab,which,name) in new[]{(ThrottlePart,DevicePart.Main,"Throttle"),(StickPart,DevicePart.Stick,"Stick")}){var count=used.Count(x=>x.Input is {Drawn:true}&&x.Input.Part==which);tab.IsChecked=part==which;tab.Content=count==0?name:$"{name}  {count}";AutomationProperties.SetName(tab,count==0?name:count==1?name+", 1 control in use":$"{name}, {count} controls in use");}
    }
    (InputDevice Device,DevicePart Part)? drawn;
    void RenderDrawing()
    {
        if(drawn!=(device,On)){Drawing.Build(device,On);drawn=(device,On);}
        foreach(var item in Drawing.Keys.Values)
        {
            var spot=SpotOf(item.Input);var uses=spot==null?[]:MapEditor.Uses(map,kept,spot.Ref);var titles=spot==null&&key!=null?Waiting(item.Input):uses.Select(x=>TitleOf(x.Id.ActionId)).Distinct().ToArray();
            item.Assigned=titles.Length>0;item.IsChecked=false;item.Unsaved=spot==null?titles.Length>0:(open.TryGetValue(spot.Ref,out var waiting)&&IsAnswer(waiting)||uses.Any(x=>x.Changed));
            item.Does=titles.Length>0?titles[0]:spot==null?item.Way is {Length:>0} and not ("up" or "across" or "first" or "1" or "T1" or "T3" or "T5")?"":key!=null?"signal not known":map.State!=ReadState.Ready||candidates.Count>0?"not known":"not in preset":item.Way.Length>0?"–":"not assigned";item.More=titles.Length>1?"+"+(titles.Length-1):"";var does=spot==null&&titles.Length>0?"its signal is not known, "+string.Join(", ",titles)+" waits for it":spot==null?Standing.Text is {Length:>0} why?why.TrimEnd('.'):"its signal is not known":titles.Length==0?"nothing assigned":string.Join(", ",titles);
            AutomationProperties.SetName(item,$"{item.Input.Label}, {item.Input.Place}, {does}{(item.Unsaved?", not in Elite yet":"")}{(item.Unsure?", number not certain":"")}");item.ToolTip=titles.Length>0?string.Join("\n",uses.Select(x=>InputWords.Mode(x.Mode)+": "+TitleOf(x.Id.ActionId))):null;
        }
        var groups=OtherGroups();var count=groups.Sum(x=>x.Rows.Count);
        if(count==0)others=false;var moving=On==DevicePart.Stick;var beside=IsBeside;Side.Visibility=Shown(beside);Grid.SetColumnSpan(MapSide,beside?1:2);
        OtherSide.Content=moving?$"Move to the X56 stick  {count}":$"Other inputs  {count}";AutomationProperties.SetName(OtherSide,moving?$"Move to the X56 stick, {count} controls in use":$"Other inputs the preset uses, {count}");AllButton.Visibility=Shown(beside&&!others);DrawnSide.Visibility=OtherSide.Visibility=Shown(count>0&&(AllButton.Visibility!=Visibility.Visible||key==null));DrawnSide.IsChecked=!others;OtherSide.IsChecked=others;
        OtherList.Fill(groups);Drawing.Alone=beside;Drawing.Choose(pick!=null?looked?.Input?.Id:beside&&lookup.Length==0&&(!pressing||pressed!=null)?pressing?heard?.Id:looked is {} look?look.Input?.Id??DeviceMap.Nub:at?.Input?.Id:null);RenderBars(beside);Drawing.Visibility=Shown(!others);OtherInputs.Visibility=Shown(others);
        PickBar.Visibility=Shown(pick!=null);if(pick!=null)PickText.Text=Standing.Text is {Length:>0} bar?bar+" Nothing can go there yet. Pick a place on another device, on the left, or cancel.":pick.Action is {} action?$"Pick a control for {TitleOf(action.Id)}.":$"Pick the new place for {Full(pick.From!)}. Everything it does moves together. Other devices are on the left.";
    }
    /// <summary>Everything the preset uses that no drawing shows, so nothing is out of reach. Beside the stick of an X52: what it does, on its way to another stick.</summary>
    OtherGroup[] OtherGroups()
    {
        OtherRow Row(Spot spot,string next=""){var uses=MapEditor.Uses(map,kept,spot.Ref);return new(spot,spot.Input?.Label??InputWords.Token(spot.Ref.Token),uses.Count==0?"nothing assigned":string.Join(", ",uses.Select(x=>TitleOf(x.Id.ActionId)).Distinct()),InputWords.Token(spot.Ref.Token),at?.Ref==spot.Ref,next);}
        var groups=new List<OtherGroup>();
        if(key!=null)
        {
            var used=link.Inputs(map,kept,key);if(On==DevicePart.Stick)return used.Any(OnOldStick)?[OldStick(key,SwapOf(key),Row)]:[];
            var unknown=used.Where(x=>x.Input is not {Drawn:true}).Select(x=>Row(x)).ToArray();
            if(unknown.Length>0)groups.Add(new("Place not known","The preset uses these signals of this device. The console does not know which control sends them.","",unknown));
        }
        foreach(var other in map.Devices.Where(x=>x.InputDeviceId==null&&x.Key.Device is not("Keyboard" or "Mouse")&&!InputWords.IsVJoy(x.Key.Device)))
        {
            var rows=link.Inputs(map,kept,other.Key).Select(x=>Row(x)).ToArray();
            if(rows.Length>0)groups.Add(new(other.Key.Device+(other.Key.Index is {} index?$" (no. {index})":""),"Another controller in this preset. Pick a signal, then move what it does to this device.","",rows));
        }
        return [..groups];
    }
    /// <summary>A control, a question or a search stands beside the device. While a new place is asked for, the whole device is there to choose from.</summary>
    bool IsBeside=>pick==null&&(key==null&&!whole||explained||choosing||apart!=null||pressing||lookup.Length>0||opened&&(at!=null||looked!=null));
    void RenderSide()
    {
        if(!IsBeside)return;
        var draft=Draft;var step=pressing||map.State!=ReadState.Ready?null:lookup.Length>0?"What":key==null||explained||choosing||apart!=null||Asking?"Card":at==null?null:draft?.Step switch{InputStep.What=>"What",InputStep.Slot=>"Card",InputStep.Effect=>"Effect",_=>"Rest"};
        foreach(var (part,name) in new (FrameworkElement,string)[]{(RestStep,"Rest"),(WhatStep,"What"),(CardStep,"Card"),(EffectStep,"Effect")})part.Visibility=Shown(name==step);PressStep.Visibility=Shown(pressing);
        RenderLook();Unread.Visibility=Shown(!pressing&&map.State!=ReadState.Ready);
        if(pressing){RenderPressing();return;}
        switch(step)
        {
            case "What" when lookup.Length>0:WhatTitle.Text="Where is it?";ActionField.Visibility=Areas.Visibility=Ways.Visibility=Visibility.Collapsed;ShowLookup();break;
            case "What":WhatTitle.Text=draft!.Instead is {} old?$"What should {Says(draft.Spot)} do instead of {TitleOf(old.ActionId)}?":$"What should {Says(draft.Spot)} do?";ActionField.Visibility=Areas.Visibility=Visibility.Visible;if(ActionSearch.Text!=draft.Search)ActionSearch.Text=draft.Search;ShowActions(draft);break;
            case "Card":RenderCards(draft);break;
            case "Effect":RenderEffect(draft!);break;
            case "Rest":RenderRest();break;
        }
    }
    /// <summary>What stands over the whole device: why it cannot be worked with, what a plan waits for, or a plan that could come along from another preset.</summary>
    void RenderBars(bool beside)
    {
        var all=!beside&&pick==null&&!others;var bar=Standing;if(bar.Text.Length==0&&planned)bar=($"{Article} is not in this preset yet. Set it up now, and the plan waits here until it is.","How it gets there");
        var unsure=bar.Text.Length==0&&key!=null?link.Unchecked(map,device):[];if(unsure.Count>0)bar=($"{Article} is here, and your plan belongs to it. The sources disagree on the number of {string.Join(", ",unsure.Select(x=>x.Label))}. Press {(unsure.Count==1?"it":"each of them")} once to make sure.","Find by pressing");
        // A control that lost its number to another one has nothing a copy could say.
        var silent=bar.Text.Length==0&&key!=null?device.Inputs.Where(x=>x is {Drawn:true,Token.Length:0}&&Waiting(x).Length>0).ToArray():[];if(silent.Length>0)bar=($"The console does not know which signal {string.Join(" and ",silent.Select(x=>InputWords.Part(device,x)+" "+x.Label))} {(silent.Length==1?"sends":"send")}. What you set up there waits.","Find by pressing");
        // A change for a controller that is not named any more is not on this drawing, so the page says that it waits.
        var waits=all&&bar.Text.Length==0?MapCheck.Check(map,kept,panel).Count(x=>x is {Kind:FindingKind.DeviceElsewhere,Device:{} gone}&&Known(gone.Device) is {} model&&Belongs(model)):0;if(waits>0)bar=($"The preset names another {device.Name} than the one you made changes for.",elsewhere);
        // Nothing is wrong with this one: the page only says which of them it shows.
        var which=bar.Text.Length==0&&key!=null&&candidates.Count>1;if(which)bar=($"This is {device.Name}, {Number(key)}. The preset names more than one.",another);StateBar.BorderBrush=StateText.Foreground=Tone(which?"Cool":"Attention");
        StateBar.Visibility=Shown(all&&bar.Text.Length>0);(StateText.Text,StateButton.Content)=bar;
        var plans=all?link.Elsewhere(map):[];CarryBar.Visibility=Shown(plans.Count>0);CarryText.Text=plans.Count==1?$"You set up controls for the preset {plans[0].Setup.Preset}. {map.PresetName} does not have them.":$"You set up controls for other presets. {map.PresetName} does not have them.";
        CarryList.Fill(plans.Select(x=>new PlainCard($"Bring {(x.Draft.Changes.Count==1?"1 change":$"{x.Draft.Changes.Count} changes")} from {x.Setup.Preset}",x.Setup.Name,"",true,x.Setup.Id)).ToArray());
    }
    void Carry_Click(object sender,RoutedEventArgs e)=>Try(()=>
    {
        var id=(string)((PlainCard)((FrameworkElement)sender).DataContext).Choice;var (setup,draft,left)=link.Elsewhere(map).First(x=>x.Setup.Id==id);
        Change("Changes from "+setup.Preset,()=>link.KeepStored(map,draft));Read();Changed?.Invoke();host.Changed();
        Tell($"{(draft.Changes.Count==1?"1 change":$"{draft.Changes.Count} changes")} came along from {setup.Preset}. Elite’s files are as they were."+(draft.Changes.Count(x=>!x.Before.IsEmpty) is var over&&over==0?"":over==1?" 1 of them takes the place of something in this preset. Review shows both.":$" {over} of them take the place of something in this preset. Review shows both.")+Behind(CarryLeft.NoAction,$" {map.PresetName} has no place for","")+Behind(CarryLeft.Taken,$" {map.PresetName} has something else for",", so look at it there")+Behind(CarryLeft.OtherController," Still on its control, because here the change that needed the room is for another controller:","")+Behind(CarryLeft.Together," Still on its control, because what was meant to take its place did not come along:",""));
        string Behind(CarryLeft why,string lead,string tail)=>left.Where(x=>x.Why==why).Select(x=>TitleOf(x.Id.ActionId)).Distinct().ToArray() is {Length:>0} names?$"{lead} {string.Join(", ",names)}{tail}.":"";
    });
    /// <summary>What a control is, for as long as the preset cannot say what it does.</summary>
    void RenderLook()
    {
        LookPart.Visibility=Shown(looked!=null&&!pressing&&lookup.Length==0);if(looked is not {} look)return;
        var sure=key!=null||candidates.Count>0||family==DeviceFamily.X56||link.ModelChosen;
        LookName.Text=look.Input is not {} input?"Mouse nub":input.Label.Length==1?"Button "+input.Label:input.Label;
        LookPlace.Text=look.Input is not {} there?"Thumb side":there.Place+(sure&&there.Token.Length>0?"  ·  "+InputWords.Token(there.Token):"");
        LookText.Text=look.Input==null?"It reaches Windows as a mouse. Elite does not list it as a control, so there is nothing to set here.":
            key!=null?"The console does not know which signal it sends. Find by pressing can show it."+(Waiting(look.Input) is {Length:>0} titles?$" {string.Join(", ",titles)} {(titles.Length==1?"waits":"wait")} for it.":""):
            map.State!=ReadState.Ready?"What it does in Elite is not known.":
            candidates.Count>0?"What it does is not known until you say which one is meant.":
            "Nothing in this preset uses it. Say which model you have, and you can set it up right away.";
        LookUnsure.Text=sure&&look.Input is {Certainty:Certainty.Unsure}?"The sources for its number disagree or are few.":"";
        LookWays.Children.Clear();if(look.Input is {} shown&&Drawing.StationOf(shown.Id) is {Inputs.Length:>1} station)foreach(var (id,way) in station.Inputs){var other=device.Input(id)!;var tab=new RadioButton{GroupName="LookWay",Content=InputWays.Name(way),IsChecked=id==shown.Id};tab.SetResourceReference(StyleProperty,"Segment");tab.Click+=(_,_)=>Look(other);LookWays.Children.Add(tab);}
    }
    void RenderRest()
    {
        var spot=at!;var uses=MapEditor.Uses(map,kept,spot.Ref);var waiting=Draft is {} draft&&IsAnswer(draft);
        RestNote.Text=waiting?"An answer here is not kept yet.":"";RestName.Text=Says(spot) is {Length:1} letter?"Button "+letter:Says(spot);
        RestPlace.Text=string.Join("  ·  ",new[]{spot.Input?.Place??"",spot.Device==null?spot.Ref.Device.Device:candidates.Count>1?spot.Device.Name+", "+Number(spot.Ref.Device):"",InputWords.Token(spot.Ref.Token)}.Where(x=>x.Length>0));
        Siblings.Children.Clear();if(spot.Input is {} shown&&Drawing.StationOf(shown.Id) is {Inputs.Length:>1} station)foreach(var (id,way) in station.Inputs){var input=device.Input(id)!;var tab=new RadioButton{GroupName="InputWay",Content=InputWays.Name(way),IsChecked=id==shown.Id};tab.SetResourceReference(StyleProperty,"Segment");tab.Click+=(_,_)=>Choose(SpotOf(input));Siblings.Children.Add(tab);}
        RestUnsure.Text=spot.Input switch{{Certainty:Certainty.Unsure}=>"The sources for this control disagree or are few. Press it once with Find by pressing before you rely on it.",null when spot.Device!=null=>"The console does not know which control this is.",_=>""};
        RestPlaceLink.Visibility=Shown(spot.Device!=null&&spot.Input is null or {Certainty:Certainty.Unsure}&&spot.Device!=null);RestPlaceLink.Content=spot.Input==null?"Say which control it is":"It is another control";
        RestGroups.Fill(uses.GroupBy(x=>x.Mode).Select(x=>new LineGroup<UseLine>(InputWords.Mode(x.Key),x.Select(Line).ToArray())).ToArray());
        RestEmpty.Text=uses.Count>0?"":"Does nothing in Elite yet.";
        var can=map.Editable&&map.Actions.Any(x=>x.Editable);RestActions.Visibility=Shown(can);
        AddButton.Content=waiting?"CONTINUE":uses.Count==0?"ASSIGN AN ACTION":"ADD AN ACTION";AutomationProperties.SetName(AddButton,waiting?"Continue":uses.Count==0?"Assign an action":"Add an action");MoveButton.Visibility=Shown(uses.Any(x=>x.Editable)&&!waiting);
        if(!can){RestUnsure.Text=InputWords.Map(map);}
        UseLine Line(MappedUse x)
        {
            var action=Action(x.Id.ActionId);var with=x.Binding.Modifiers.Count>0||x.AsModifier?Says(x.Binding)+", ":InputWords.Way(x.Binding.Key) switch{"Pos_"=>"one way (+), ","Neg_"=>"one way (−), ",_=>""};
            var note=(x.AsModifier?"Held for it: ":"")+with+InputWords.Slot(x.Id.Slot).ToLowerInvariant()+(action is {IsAxis:true}?(action.Inverted==true?", inverted":"")+(action.Deadzone is >0 and var zone?$", deadzone {zone:P0}":""):action?.ToggleOn==false?", while held":"")+(x.Binding.Hold?", long press":"")+(x.Changed?"  ·  not in Elite yet":"")+(x.Editable?"":"  ·  "+(action==null?"":Fixed(action)));
            return new(x.Id,TitleOf(x.Id.ActionId),char.ToUpperInvariant(note[0])+note[1..],x.Editable&&!x.AsModifier,"Take "+TitleOf(x.Id.ActionId)+" off "+Says(spot));
        }
    }
    PlainCard[] Models()=>[..link.Devices().Where(x=>link.Family(x)==DeviceFamily.X52).Select(x=>new PlainCard(x.Name,x.Product,x.Id==link.X52Model?"Chosen":"",true,x))];
    void RenderCards(InputDraft? draft)
    {
        CardText.Text="";CardBack.Visibility=Shown(key!=null&&!explained);CardStep.Margin=new(0,looked==null?0:22,0,0);
        if(apart is {} sought)
        {
            CardTitle.Text=$"{sought.Title} is on another controller.";CardText.Text=$"It is on {Full(sought.Spot)}. "+(key==null?candidates.Count==1?"That is not the one you chose.":"The preset names more than one.":$"The page shows {device.Name}{(planned?"":", "+Number(key))}.");
            Cards.Fill([new PlainCard("Show "+sought.Name,"The page stays with that one, and what you plan for this model goes to it.","",true,sought.Show)]);return;
        }
        if((key==null||choosing)&&candidates.Count>0)
        {
            CardTitle.Text=family==DeviceFamily.X56?"Which X56 stick?":"Which X52?";if(candidates is [var left]&&link.PickOf(left.InputDeviceId!) is {} chosen){CardTitle.Text=$"Is this your {Known(left.Key.Device)?.Name} now?";CardText.Text=$"You chose {Number(chosen)}, and this preset has {Number(left.Key)}. What you planned waits until you say so.";}else CardText.Text=choosing?"The page shows one at a time. What you plan for a model goes to the one that is shown.":"This preset names more than one. The console does not guess which one is on your desk.";
            Cards.Fill(candidates.Select(x=>new PlainCard((Known(x.Key.Device)?.Name??x.Key.Device)+(InputWords.Which(x.Key.Device,x.Key.Index) is {Length:>0} which?", "+which:", without a number"),x.Key.Device+"  ·  "+(x.Inputs==1?"1 control in use":$"{x.Inputs} controls in use"),x.Key==key?"Shown now":"",true,x)).ToArray());
        }
        else if(key==null)
        {
            CardTitle.Text="Which X52 do you have?";CardText.Text="This preset has no X52 yet, and the two models number their buttons differently. You can set it up before it is plugged in.";Cards.Fill(Models());
        }
        else if(explained)
        {
            var other=family==DeviceFamily.X52?link.ForOtherModel(map,device):0;
            CardTitle.Text=$"{Article} is planned.";
            CardText.Text="Set up every control now, with the device on your desk or still in its box. The plan is kept on this PC.\n\nWhen you have it: plug it in, bind any one of its controls in Elite under Options, Controls, and come back here. The console finds it by itself and takes the plan over. If Elite made a new preset for it, the plan can follow there.\n\nThen Review writes the copy. Before that nothing is written, because Elite refuses a preset with a name it does not know."+
                (family==DeviceFamily.X52?"\n\nThe two X52 models number their buttons differently. This is the plan for:":"")+(other==0?"":other==1?" 1 change waits for the other model.":$" {other} changes wait for the other model.");
            Cards.Fill(family==DeviceFamily.X52?Models():[]);
        }
        else if(Asking)
        {
            CardTitle.Text=$"Which control sends {InputWords.Token(at!.Ref.Token)}?";CardText.Text="This only changes where the console draws it. Elite’s files stay as they are.";
            Cards.Fill(device.Inputs.Where(x=>x.Drawn&&x.Token!=at.Ref.Token&&(x.Kind==InputKind.Axis)==InputWords.IsAxis(at.Ref.Token)).OrderBy(x=>x.Part!=On).Select(x=>new PlainCard(x.Label,x.Place,x.Certainty==Certainty.Unsure?"Not certain":"",true,x)).ToArray());
        }
        else
        {
            var action=Action(draft!.ActionId!)!;CardTitle.Text="Which one gives way?";CardText.Text=$"Elite gives {TitleOf(action.Id)} two places.";
            Cards.Fill(new[]{SlotKind.Primary,SlotKind.Secondary}.Select(x=>{var held=Value(kept,new(action.Id,x));return new PlainCard(InputWords.Slot(x),held is {IsEmpty:false}?$"{Says(held)} will no longer do it.":"Empty now.",draft.Slot==x?"Chosen":"",true,x);}).ToArray());
        }
    }
    void RenderEffect(InputDraft draft)
    {
        var work=Work(draft);
        EffectTitle.Text=draft.Task switch{InputTask.Clear=>"Take it off?",InputTask.Move=>IsSwap(draft)?$"Move {(draft.Pairs.Count==1?"1 control":$"{draft.Pairs.Count} controls")} to the X56 stick?":"Move it like this?",_=>"Like this?"};
        var lines=work.Steps.Select(x=>Line(x,draft.Task==InputTask.Move&&!draft.Fixes.Any(y=>y.Fix.Slot==x.Id))).ToList();
        // What the pilot unticked stays in the list, so that it can come back.
        foreach(var id in draft.Left.Where(x=>lines.All(y=>y.Id!=x))){var held=Value(kept,id)!;lines.Add(new(id,TitleOf(id.ActionId),"  "+Where(id),Says(held),"stays",CanSkip:true,Included:false));}
        EffectChanged.Visibility=Shown(draft.Overtaken);EffectSince.Fill(draft.Overtaken?Since(draft,work):[]);EffectLead.Text=IsSwap(draft)?SwapLead(draft,work):"";
        if(IsSwap(draft))
        {
            // One heading for each pair of controls, then what moves with it.
            var pairs=draft.Pairs.SelectMany((x,i)=>MapEditor.Uses(map,kept,x.From.Ref).Select(y=>(y.Id,Index:i))).GroupBy(x=>x.Id).ToDictionary(x=>x.Key,x=>x.First().Index);var seen=new HashSet<int>();
            lines=[..lines.OrderBy(x=>pairs.GetValueOrDefault(x.Id,int.MaxValue)).ThenBy(x=>Action(x.Id.ActionId)?.Mode).Select(x=>!pairs.TryGetValue(x.Id,out var pair)?x:x with{Paired=true,Head=seen.Add(pair)?Says(draft.Pairs[pair].From)+"  →  "+Says(draft.Pairs[pair].To):""})];
        }
        else lines=[..lines.OrderBy(x=>Action(x.Id.ActionId)?.Mode).ThenBy(x=>x.Title)];
        EffectLines.Fill(lines);EffectEmpty.Text=lines.Count==0||work.Steps.Count==0?work.Problem switch{EditProblem.NotEditable=>"This action comes from another preset or cannot be changed here.",EditProblem.WrongKind=>"An axis and a button cannot take each other’s place.",EditProblem.SameInput when !DoesItAlready(draft)=>"This could be the same button under another name or number of its controller. Elite would then have it twice.",EditProblem.SameInput or EditProblem.NothingToMove=>"This control does it already.",_=>"Nothing would change."}:"";
        var both=draft.Task==InputTask.Assign&&Action(draft.ActionId!) is {IsAxis:false};SlotButton.Visibility=Shown(both&&work.Problem==EditProblem.None);SlotButton.Content="Use the other slot";
        var cards=Findings(work.Findings,draft);EffectFirst.Fill(IsSwap(draft)?cards:[]);
        // A long list scrolls on its own, so that Keep stays in sight.
        EffectScroll.MaxHeight=IsSwap(draft)&&!work.Blocked?Math.Max(150,SideScroll.ActualHeight-330-62*cards.Length):double.PositiveInfinity;EffectFindings.Fill(IsSwap(draft)?[]:cards);
        KeepButton.Content=work.Steps.Count>1?$"Keep {work.Steps.Count} changes":"Keep this change";KeepButton.IsEnabled=work.Steps.Count>0&&!work.Blocked;KeepButton.ToolTip=work.Blocked?"Solve the conflict above first.":null;
    }
    /// <summary>This very control has the action. Otherwise it only could be the same one.</summary>
    bool DoesItAlready(InputDraft draft)
    {
        string[] On(Spot spot)=>[..MapEditor.Uses(map,kept,spot.Ref).Select(x=>x.Id.ActionId)];
        return draft.Task==InputTask.Move?draft.Pairs.Any(x=>On(x.From).Intersect(On(x.To)).Any()):On(draft.Spot).Contains(draft.ActionId);
    }
    string Where(SlotId id)=>InputWords.Mode(Action(id.ActionId)?.Mode??GameMode.Unknown)+", "+InputWords.Slot(id.Slot).ToLowerInvariant();
    ChangeLine Line(SlotChange x,bool canSkip=false)
    {
        var action=Action(x.Id.ActionId);var other=action is {IsAxis:false}?Value(kept,new(x.Id.ActionId,x.Id.Slot==SlotKind.Primary?SlotKind.Secondary:SlotKind.Primary)):null;
        return new(x.Id,TitleOf(x.Id.ActionId),"  "+Where(x.Id),Says(x.Before),Says(x.After),other is {IsEmpty:false}?Says(other)+" stays.":"",canSkip);
    }
    FindingCard[] Findings(IReadOnlyList<Finding> findings,InputDraft? draft)=>findings.OrderByDescending(x=>x.Blocks).Select(x=>Explain(x,draft)).DistinctBy(x=>x.Fixes.Count>0?(object)x:(x.Title,x.Text)).ToArray();
    FindingCard Explain(Finding finding,InputDraft? draft)
    {
        var (mine,other)=finding.Two is {Changed:true}&&!finding.One.Changed?(finding.Two,finding.One):(finding.One,finding.Two);
        string one=TitleOf(mine.ActionId),two=other==null?"":TitleOf(other.ActionId);var place=mine.Binding==null?"":Says(mine.Binding);
        var fixes=finding.Fixes.Where(x=>draft==null||x.Kind!=FixKind.LeaveOut||draft.Task==InputTask.Move).Where(x=>x.Kind!=FixKind.Swap||draft==null||!FromOldStick(draft)).Select(x=>new FixCard(finding,x,FixTitle(x),FixHelp(x))).ToList();
        if(finding.Blocks&&draft?.Task==InputTask.Assign)fixes.Add(new(finding,null,"Pick something else",""));
        var (title,text)=finding.Kind switch
        {
            FindingKind.Clash when finding.Together==Together.Unsure=>($"{place} also does {two}.",$"{InputWords.Mode(mine.Mode)} and {InputWords.Mode(other!.Mode)}: it is not certain that Elite keeps these apart. Try it in Elite."),
            FindingKind.Clash=>($"{place} already does {two}.",$"{InputWords.Mode(other!.Mode)}. One press would do both {one} and {two}."),
            FindingKind.Chord=>($"{one} and {two} share a control.",$"{Says(mine.Binding)} and {Says(other!.Binding)}. Elite may react to both."),
            FindingKind.PanelLoses=>($"{mine.PanelControl??other?.PanelControl} on the PZ55 would stop working.",$"It presses {one} through {place}. This change takes that away."),
            FindingKind.PanelClash=>($"{mine.PanelControl??other?.PanelControl} on the PZ55 would do two things.",$"Its button would also do {two}."),
            FindingKind.LastWay=>($"Nothing else does {one}.","After this change no key or control does it."),
            FindingKind.OtherPreset=>($"{place} already does {two} in another preset.",$"Elite takes {two} from {Action(other!.ActionId)?.Preset}. One press would do both. Change it there, or pick something else."),
            FindingKind.Stale=>($"Elite’s preset has changed {one}.","Look at it again before you write: take this change back, or make it again on its control."),
            FindingKind.DevicePlanned=>((finding.Device is {} to&&Known(to.Device) is {} model?$"The {model.Name}":"This device")+" is still planned.","Its changes stay here. They can be written once the preset names the device."),
            FindingKind.SignalUnknown=>($"The signal of {InputWords.Input(finding.Device!.Device,null,finding.Token,link.Find)} is not known.",$"{one} {(finding.IsModifier?"needs it held":"is on it")}. Another control turned out to send the number it had. Find by pressing shows its own, and the change waits until then."),
            FindingKind.DeviceElsewhere=>($"The preset names another {(finding.Device is {} at&&Known(at.Device) is {} kind?kind.Name:"controller")} now.",$"{(finding.IsModifier?$"The button held for {one} is":$"{one} is")} on {Number(finding.Device)}"+(finding.Fixes.FirstOrDefault(x=>x.Kind==FixKind.UseNamed)?.Goal is {} goal?$", and the preset has {Number(goal)}. Nothing is written until it is clear which one is meant.":". Nothing is written until you choose its place again on the drawing.")),
            FindingKind.DeviceNotListed=>("Elite does not list this controller now.","Keep the change. It can be written once Elite lists the controller or the preset names it."),
            FindingKind.DeviceUnclear when finding.Device is {} any&&Known(any.Device) is {} sort&&map.Devices.All(x=>x.InputDeviceId!=sort.Id)=>($"These changes are for more than one {sort.Name}.",$"They are for {string.Join(" and ",Meant(sort))}, and this preset names none of them. Nothing is written while there are changes for more than one. Take back those for the one you do not use, in the list on the left. Or bind a control of each in Elite, so that the preset names them all."),
            _=>("The console cannot tell which controller is meant.","The preset and your changes name it in two ways that could be the same one. Take this change back, or set it up again on the controller that the page shows.")
        };
        // The controllers of a model that the kept changes are for.
        string[] Meant(InputDevice model)=>[..kept.Changes.SelectMany(x=>x.After.Modifiers.Select(y=>new DeviceKey(y.Device,y.DeviceIndex)).Append(new(x.After.Device,x.After.DeviceIndex))).Where(x=>!x.IsPlanned&&Known(x.Device)?.Id==model.Id).Distinct().OrderBy(x=>x.Index).Select(Number)];
        return new(title,text,Tone(finding.Blocks?"Attention":"Line"),fixes);
        string FixTitle(Fix x)=>x.Kind switch{FixKind.ClearOther=>$"Take {TitleOf(x.Slot.ActionId)} off it",FixKind.Swap=>"Swap the two",FixKind.LeaveOut when finding.Kind==FindingKind.Stale=>"Take this change back",FixKind.LeaveOut=>$"Leave {TitleOf(x.Slot.ActionId)} where it is",FixKind.UseNamed=>$"Use {Number(x.Goal)} for it",_=>$"Use the {InputWords.Slot(x.Slot.Slot).ToLowerInvariant()} slot"};
        string FixHelp(Fix x)
        {
            if(x.Kind==FixKind.Swap)return mine.Slot is {} slot&&Value(kept,new(mine.ActionId,slot)) is {IsEmpty:false} had?$"{TitleOf(x.Slot.ActionId)} takes {Says(had)}.":"";
            if(x.Kind==FixKind.UseNamed)return $"All changes for {Number(x.Device)} move with it.";
            if(x.Kind!=FixKind.ClearOther)return "";
            var left=new[]{SlotKind.Primary,SlotKind.Secondary}.Where(y=>y!=x.Slot.Slot).Select(y=>Value(kept,x.Slot with{Slot=y})).FirstOrDefault(y=>y is {IsEmpty:false});
            return left==null?"Then nothing else does it.":$"It keeps {Says(left)}.";
        }
    }
}
