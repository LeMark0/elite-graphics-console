using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using EliteGraphics.App.Cockpit;
using EliteGraphics.Core;

namespace EliteGraphics.App;

/// <summary>Undo, redo and history of the document on screen. The same three, in the same order, in every editor's header.</summary>
public sealed class HistoryTools : StackPanel
{
    internal Button UndoButton{get;}
    internal Button RedoButton{get;}
    internal Button HistoryButton{get;}
    internal event Action? Undo,Redo,History;

    /// <summary>The height of the other buttons in the same header.</summary>
    public double ButtonHeight{set{foreach(var button in Children.OfType<Button>())button.Height=button.MinWidth=value;}}

    public HistoryTools()
    {
        Orientation=Orientation.Horizontal;
        UndoButton=Make("undo",()=>Undo?.Invoke());RedoButton=Make("redo",()=>Redo?.Invoke());HistoryButton=Make("history",()=>History?.Invoke(),"History");
        AutomationProperties.SetName(HistoryButton,"History");HistoryButton.ToolTip="Saved versions: compare them, restore one or copy it";Show(null,null);
    }
    Button Make(string kind,Action act,string label="")
    {
        var face=new StackPanel{Orientation=Orientation.Horizontal,Children={new Symbol{Kind=kind,Width=18,Height=18}}};
        if(label.Length>0)face.Children.Add(new TextBlock{Text=label,Margin=new Thickness(7,0,0,0),VerticalAlignment=VerticalAlignment.Center});
        var button=new Button{MinWidth=34,Height=34,Padding=new Thickness(label.Length>0?10:0,0,label.Length>0?11:0,0),Margin=new Thickness(0,0,label.Length>0?8:4,0),VerticalAlignment=VerticalAlignment.Top,Content=face};
        ToolTipService.SetShowOnDisabled(button,true);button.Click+=(_,_)=>act();Children.Add(button);return button;
    }
    /// <summary>Takes the names of the next steps. Null: there is none.</summary>
    internal void Show(string? undo,string? redo)
    {
        var leaves=UndoButton.IsKeyboardFocused&&undo==null||RedoButton.IsKeyboardFocused&&redo==null;
        Say(UndoButton,"Undo",undo,"Ctrl+Z");Say(RedoButton,"Redo",redo,"Ctrl+Y");
        // A button that has just run out would drop the keyboard focus.
        if(leaves)(UndoButton.IsEnabled?UndoButton:RedoButton.IsEnabled?RedoButton:HistoryButton).Focus();
    }
    static void Say(Button button,string verb,string? step,string keys)
    {
        button.IsEnabled=step!=null;button.ToolTip=step==null?$"Nothing to {verb.ToLowerInvariant()}  ({keys})":$"{verb}: {step}  ({keys})";AutomationProperties.SetName(button,step==null?verb:$"{verb}: {step}");
    }
}

internal static class Steps
{
    /// <summary>The name of the next step, or null. A step counts only while the document is in the state the step was made for.</summary>
    public static string? CanUndo<T>(this EditHistory<T> steps,T now,IEqualityComparer<T>? same=null) where T:class=>steps.Undo is {} step&&(same??EqualityComparer<T>.Default).Equals(step.After,now)?step.Title:null;
    public static string? CanRedo<T>(this EditHistory<T> steps,T now,IEqualityComparer<T>? same=null) where T:class=>steps.Redo is {} step&&(same??EqualityComparer<T>.Default).Equals(step.Before,now)?step.Title:null;
}
