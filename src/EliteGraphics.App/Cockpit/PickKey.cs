using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace EliteGraphics.App.Cockpit;

/// <summary>
/// One control on a drawing. A pointer click shows as the chosen control and nothing more. The frame is for the keyboard, which needs to see where it stands.
/// </summary>
public abstract class PickKey : RadioButton
{
    public static readonly DependencyProperty RingedProperty=DependencyProperty.Register(nameof(Ringed),typeof(bool),typeof(PickKey),new PropertyMetadata(false,(at,_)=>((PickKey)at).Ring()));
    /// <summary>The keyboard is here, and the pilot is using it.</summary>
    public bool Ringed{get=>(bool)GetValue(RingedProperty);private set=>SetValue(RingedProperty,value);}
    /// <summary>The last thing the pilot used was the mouse or a finger.</summary>
    internal static bool ByPointer{get;set;}
    static PickKey()
    {
        EventManager.RegisterClassHandler(typeof(Window),Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler((_,_)=>{if(Keyboard.FocusedElement is PickKey here)here.Pointed();else ByPointer=true;}),true);
        EventManager.RegisterClassHandler(typeof(Window),Keyboard.PreviewKeyDownEvent,new KeyEventHandler((_,_)=>{ByPointer=false;if(Keyboard.FocusedElement is PickKey here)here.Ringed=true;}),true);
    }
    /// <summary>Chosen with the pointer, also by way of something that belongs to it. It may have had the keyboard already.</summary>
    internal void Pointed(){ByPointer=true;Ringed=false;}
    protected virtual void Ring(){}
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e){base.OnGotKeyboardFocus(e);Ringed=!ByPointer;}
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e){base.OnLostKeyboardFocus(e);Ringed=false;}
    protected override void OnPreviewMouseDown(MouseButtonEventArgs e){Pointed();base.OnPreviewMouseDown(e);}
}
