using System.Windows;
using System.Windows.Controls;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>From an old stick to a new one. Controls with the same role move together, the pilot places the rest, and the throttle keeps what it has.</summary>
public partial class HotasView
{
    /// <summary>Matches: can move now. There: the new stick does it already, without a button held on the old one. Open: no control has the same role, so the pilot chooses.</summary>
    sealed record Swap(IReadOnlyList<Spot> Old,IReadOnlyList<MoveOffer> Matches,IReadOnlyList<Spot> There,IReadOnlyList<Spot> Open);
    static bool OnOldStick(Spot spot)=>spot.Input?.Part==DevicePart.Stick;
    Swap SwapOf(DeviceKey from)
    {
        var old=link.Inputs(map,kept,from).Where(OnOldStick).ToArray();var offers=link.Offers(map,kept,from);var rest=old.Where(x=>offers.All(y=>y.From!=x.Ref)).ToArray();var stick=link.Match(map,DeviceFamily.X56).Key;
        bool Held(BindingKey x)=>x.DeviceIndex==from.Index&&x.Device.Equals(from.Device,StringComparison.OrdinalIgnoreCase)&&link.Find(x.Device,x.Key)?.Input?.Part!=DevicePart.Main;
        bool IsThere(Spot x)=>stick!=null&&MapEditor.Uses(map,kept,x.Ref) is {Count:>0} uses&&uses.All(y=>new[]{SlotKind.Primary,SlotKind.Secondary,SlotKind.Axis}.Any(z=>z!=y.Id.Slot&&Value(kept,y.Id with{Slot=z}) is {IsEmpty:false} other&&other.Device.Equals(stick.Device,StringComparison.OrdinalIgnoreCase)&&other.DeviceIndex==stick.Index&&!other.Modifiers.Any(Held)));
        return new(old,offers,rest.Where(IsThere).ToArray(),rest.Where(x=>!IsThere(x)).ToArray());
    }
    OtherGroup OldStick(DeviceKey from,Swap swap,Func<Spot,string,OtherRow> row)
    {
        var (all,ready,left)=(swap.Old.Count,swap.Matches.Count,swap.Open.Count);
        var help="Elite sees the X52 stick and throttle as one device. These belong to the stick and need it plugged in."+(ready>0?$" {ready} of {all} match a control on the X56 stick.":"")+(left>0?(ready>0?$" Choose a place for the other {left} yourself":$" {(left==1?"1 has":left+" have")} no match. Choose a place yourself")+": pick one, then Move to another control.":"");
        return new("On the X52 stick",help,ready>0?$"Move {ready} of {all} to the X56 stick…":"",
        [
            ..swap.Open.Select(x=>row(x,"Choose a place")),
            ..swap.Old.SelectMany(x=>swap.Matches.Where(y=>y.From==x.Ref).Select(y=>row(x,"Matches "+Says(SpotOf(y.To))))),
            ..swap.There.Select(x=>row(x,"The X56 stick does it already"))
        ],from);
    }
    /// <summary>To swap with a control of the old stick would hand an action to a stick that may be gone. Within the X52 itself nothing is old.</summary>
    bool FromOldStick(InputDraft draft)=>draft is {Task:InputTask.Move,Pairs.Count:>0}&&OnOldStick(draft.Pairs[0].From)&&draft.Spot.Device?.Id==InputDevices.X56Stick.Id;
    /// <summary>A whole stick at once.</summary>
    static bool IsSwap(InputDraft draft)=>draft is {Task:InputTask.Move,Batch:true};
    /// <summary>What moves, what has no match, what stays and what has to be settled first.</summary>
    string SwapLead(InputDraft draft,Outcome work)
    {
        var from=draft.Pairs[0].From.Ref.Device;var swap=SwapOf(from);var stays=link.Inputs(map,kept,from).Count(x=>x.Input is {Drawn:true,Part:DevicePart.Main});var clashes=work.Findings.Count(x=>x.Blocks);
        var elsewhere=draft.Pairs.SelectMany(x=>MapEditor.Uses(map,kept,x.From.Ref)).Where(x=>!x.Editable).Select(x=>Action(x.Id.ActionId)?.Preset).OfType<string>().Where(x=>x!=map.PresetName).Distinct().ToArray();
        return $"{draft.Pairs.Count} of {swap.Old.Count} controls of the old stick match one on the X56 stick. Each moves with everything it does."
            +(swap.Open.Count==0?"":$" Without a match: {string.Join(", ",swap.Open.Select(Says))}. You choose their places next.")
            +(stays==0?"":$" The throttle keeps {(stays==1?"its control":$"all {stays} of its controls")}.")
            +(elsewhere.Length==0?"":$" What {string.Join(" and ",elsewhere)} gives them stays there. Open that preset to move it.")
            +(clashes==0?"":clashes==1?" 1 conflict to settle first.":$" {clashes} conflicts to settle first.");
    }
    void Offers_Click(object sender,RoutedEventArgs e)
    {
        if(((FrameworkElement)sender).DataContext is not OtherGroup {From:{} from})return;
        var offers=link.Offers(map,kept,from);if(offers.Count==0)return;
        // The answer belongs to the first place it fills, so it waits there like any other.
        var first=SpotOf(offers[0].To);family=link.Family(first.Device!);others=false;Match();at=first;opened=true;var said=Replaces(first);var draft=open[first.Ref]=new(first){Task=InputTask.Move,Batch=true,Pairs=offers.Select(x=>(SpotOf(x.From),SpotOf(x.To))).ToArray(),Step=InputStep.Effect};Settle(draft);if(said.Length>0)host.Say(said);
    }
    /// <summary>After each move the pilot is back at what the old stick still holds.</summary>
    bool BackToOldStick(InputDraft draft)
    {
        if(!FromOldStick(draft))return false;
        var left=SwapOf(draft.Pairs[0].From.Ref.Device);family=DeviceFamily.X52;part=DevicePart.Stick;at=null;Match();opened=false;others=left.Old.Count>0;Render();
        Tell(left.Open.Count+left.Matches.Count==0?"Everything the old stick did has a place now. Elite’s files are as they were.":$"Kept. {left.Open.Count+left.Matches.Count} of the old stick still need a place.");
        OtherList.UpdateLayout();if(others&&OtherList.Items.Count>0)((UIElement)OtherList.ItemContainerGenerator.ContainerFromIndex(0)).MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.First));else Drawing.Keys.Values.First().Focus();
        return true;
    }
}
