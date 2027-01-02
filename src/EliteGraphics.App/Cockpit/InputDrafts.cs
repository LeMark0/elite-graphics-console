using System.Windows;
using System.Windows.Media;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>A slot and the words the page had for it at that time.</summary>
internal sealed record Read(BindingSlot? Slot,string Words,string Held);
/// <summary>One thing that is different since the pilot answered.</summary>
internal sealed record SinceLine(string Title,string Before,string Now){public Visibility WaysShown=>Before.Length>0?Visibility.Visible:Visibility.Collapsed;}
/// <summary>A way out and the conflict it was chosen for. Two conflicts can offer the same one, and a cleared slot belongs to the change of its own conflict.</summary>
internal sealed record Chosen(Finding For,Fix Fix)
{
    public bool IsFor(Finding x)=>Name(x)==Name(For)&&x.Fixes.Contains(Fix);
    static (FindingKind,string,SlotKind?,string?,SlotKind?,string?,DeviceKey?) Name(Finding x)=>(x.Kind,x.One.ActionId,x.One.Slot,x.Two?.ActionId,x.Two?.Slot,x.One.PanelControl,x.Device);
}
internal enum InputStep { Rest, What, Slot, Effect }
internal enum InputTask { Assign, Move, Clear }

/// <summary>An input the pilot looks at. Input is null when the console knows the signal but not the control.</summary>
internal sealed record Spot(InputDevice? Device,DeviceInput? Input,InputRef Ref);

/// <summary>
/// An unfinished answer about one input. It keeps what the pilot wants, not its result, so every look works it out again on everything that is kept.
/// </summary>
internal sealed class InputDraft(Spot spot)
{
    public Spot Spot=>spot;
    public InputStep Step{get;set;}=InputStep.What;
    public InputTask Task{get;set;}
    public string Search{get;set;}="";
    public InputArea Area{get;set;}=InputArea.Ship;
    public string? ActionId{get;set;}
    public SlotKind? Slot{get;set;}
    /// <summary>The use this answer takes the place of.</summary>
    public SlotId? Instead{get;set;}
    public IReadOnlyList<SlotId> Slots{get;set;}=[];
    public IReadOnlyList<(Spot From,Spot To)> Pairs{get;set;}=[];
    /// <summary>A whole stick at once.</summary>
    public bool Batch{get;init;}
    /// <summary>Empty for a whole axis, else the one way of it that works like a button.</summary>
    public string Way{get;set;}="";
    /// <summary>What the pilot unticked. It stays where it is.</summary>
    public HashSet<SlotId> Left{get;}=[];
    public List<Chosen> Fixes{get;}=[];
    /// <summary>The slots this answer names, with exactly what they had. Once one of them has anything else, the pilot did not mean that.</summary>
    public Dictionary<SlotId,BindingSlot> Saw{get;}=[];
    /// <summary>The effect as the pilot last saw it. Overtaken: it is another one since, and nobody asked for that.</summary>
    public IReadOnlyList<object?>? Told{get;set;}
    public bool Overtaken{get;set;}
    /// <summary>When the pilot last answered: what every slot of these actions had, and what it would get. The page says what is different since.</summary>
    public IReadOnlyDictionary<SlotId,(Read Had,Read Gets)>? Looked{get;set;}
    /// <summary>The same answer for the control as it is known now. Under another signal or name its fixes go, because they were worked out for the old one.</summary>
    public InputDraft For(Spot now,IReadOnlyList<(Spot From,Spot To)> pairs,bool moved)
    {
        var same=new InputDraft(now){Step=Step,Task=Task,Search=Search,Area=Area,ActionId=ActionId,Slot=Slot,Instead=Instead,Slots=Slots,Pairs=pairs,Batch=Batch,Way=Way,Told=Told,Overtaken=Overtaken,Looked=Looked};same.Left.UnionWith(Left);foreach(var x in Saw)same.Saw[x.Key]=x.Value;if(!moved)same.Fixes.AddRange(Fixes);return same;
    }
}
internal enum InputArea { Ship, Srv, OnFoot, Menus, All }

/// <summary>What an answer would do to the kept changes.</summary>
internal sealed record Outcome(MapDraft Draft,EditProblem Problem,IReadOnlyList<SlotKind> Choices,IReadOnlyList<SlotChange> Steps,IReadOnlyList<Finding> Findings){public bool Blocked=>Findings.Any(x=>x.Blocks&&!x.Inherited);}

internal sealed record UseLine(SlotId Id,string Title,string Note,bool CanChange,string ClearName){public Visibility ClearShown=>CanChange?Visibility.Visible:Visibility.Collapsed;public string Spoken=>Title+", "+Note+(CanChange?". Change":"");}
internal sealed record LineGroup<T>(string Name,IReadOnlyList<T> Rows);
internal sealed record ChangeLine(SlotId Id,string Title,string Where,string Before,string After,string Kept="",bool CanSkip=false,bool Included=true,string Head="",bool Paired=false)
{
    /// <summary>Under the heading of its pair a line does not say the way again, unless it stays behind.</summary>
    public Visibility RouteShown=>Paired&&Included?Visibility.Collapsed:Visibility.Visible;
    public Visibility TickShown=>CanSkip?Visibility.Visible:Visibility.Collapsed;
    public string Spoken=>$"{Title}{Where}, {Before} to {After}";
    public string BackName=>"Take back "+Title+Where;
}
internal sealed record FixCard(Finding Finding,Fix? Fix,string Title,string Help){public string Spoken=>Help.Length>0?Title+". "+Help:Title;}
internal sealed record FindingCard(string Title,string Text,Brush Edge,IReadOnlyList<FixCard> Fixes);
internal sealed record ActionLine(MapAction Action,string Note,bool Enabled,Spot? At){public string Title=>InputWords.Title(Action.Title);public string Spoken=>Title+", "+Note;}
/// <summary>Another controller than the one on the page, and the control on it the pilot asked for. Holds: what led there is still on that control.</summary>
internal sealed record Apart(Spot Spot,string Title,object Show,string Name,Func<bool> Holds);
internal sealed record PlainCard(string Title,string Help,string State,bool Enabled,object Choice){public string Spoken=>string.Join(". ",new[]{Title,State,Help}.Where(x=>x.Length>0));}
internal sealed record OtherRow(Spot Spot,string Name,string Does,string Token,bool Chosen,string Next=""){public string Spoken=>Name+", "+Token+", "+Does+(Next.Length>0?". "+Next:"");}
internal sealed record OtherGroup(string Name,string Help,string MoveText,IReadOnlyList<OtherRow> Rows,DeviceKey? From=null){public Visibility MoveShown=>MoveText.Length>0?Visibility.Visible:Visibility.Collapsed;}
/// <summary>A kept change in the rail. Choosing it shows its control.</summary>
internal sealed record KeptRow(SlotId Id,string Title,string Note,Spot? At){public string Spoken=>Title+", "+Note;public override string ToString()=>Spoken;}
