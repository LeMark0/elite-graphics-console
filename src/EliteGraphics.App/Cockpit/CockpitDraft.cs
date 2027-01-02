using System.Windows.Controls;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>One question at a time. Rest is the control as it is, without a question.</summary>
internal enum EditStep { Rest, What, Move, How, When, Sent, Key, Try, Keep }

/// <summary>An unsaved change to one control. Each control keeps its own, with the place where the pilot left it.</summary>
internal sealed class SwitchDraft
{
    public EditStep Step{get;set;}=EditStep.What;
    /// <summary>Where a side question returns to: the example or the summary.</summary>
    public EditStep Origin{get;set;}=EditStep.How;
    public GameAction? Action{get;set;}
    public Assignment? Value{get;set;}
    public bool Cleared{get;set;}
    public PanelControl? TakenFrom{get;set;}
    /// <summary>An action another control holds, waiting for the pilot to move it here or pick again.</summary>
    public (GameAction Action,PanelControl Owner)? Offer{get;set;}
    /// <summary>A search and a pressed key wait here while the pilot looks at another control.</summary>
    public string Search{get;set;}="";
    public KeyChord? Key{get;set;}
    public PracticeShip? Practice{get;set;}
    public Step? Practised{get;set;}
    public bool HasAnswer=>Cleared||Value!=null;
}

internal sealed record ProfileRow(CockpitProfile Profile,string Applied,string Pending)
{
    public string Name=>Profile.Name;
    public string Meta=>Profile.Assignments.Count switch{0=>"Nothing assigned",1=>"1 control assigned",var n=>$"{n} controls assigned"};
    public string Spoken=>string.Join(", ",new[]{Name,Applied,Meta,Pending}.Where(x=>x.Length>0));
    public override string ToString()=>Spoken;
}
internal sealed record ActionRow(GameAction Action,string Note){public string Title=>Action.Title;public string Spoken=>Note.Length>0?Title+", "+Note:Title;}
internal sealed record ExampleRow(ControlKind Kind,Position Position,string Where,string Result);
internal sealed record FactRow(string Label,string Value,string Was,bool Changed,bool Missing,EditStep Target,string Symbol){public string ChangeName=>"Change: "+Label+", "+Value;}
internal sealed record ChoiceCard(string Title,string Help,string Reason,string State,bool Chosen,bool Enabled,object Choice){public string Spoken=>string.Join(". ",new[]{Title,State,Help,Reason}.Where(x=>x.Length>0));}

/// <summary>What the module needs from the window. Tests pass their own.</summary>
internal sealed record CockpitHost(Func<string,string,string,string?> Prompt,Func<string,string,string,bool> Confirm,Action<string> Say,Action Changed,Action<string> ShowFile);
/// <summary>Read-only facts from outside the module: Elite's bindings and the virtual joystick.</summary>
internal sealed record CockpitSources(Func<BindingsSnapshot> Bindings,Func<VJoyInfo> VJoy,Func<string?,ControlMap> Map,IInputPort Inputs);
/// <summary>The parts that can write a preset copy or send. Only the flight page gets them.</summary>
internal sealed record CockpitLink(CockpitFlight Flight,BindingsSetup Setup);

internal static class Lists
{
    /// <summary>Replaces the rows only when they differ, so a repeated drawing keeps keyboard focus where it is.</summary>
    public static void Fill<T>(this ItemsControl list,IReadOnlyList<T> rows){if(list.ItemsSource is not IEnumerable<T> shown||!shown.SequenceEqual(rows))list.ItemsSource=rows;}
}
