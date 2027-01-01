using System.Windows.Input;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>Turns a key pressed in this window into Elite's name for it. Keys that move with the keyboard layout are left out.</summary>
internal static class KeyNames
{
    static readonly Dictionary<Key,string> Named=new()
    {
        [Key.Space]="Key_Space",[Key.Return]="Key_Enter",[Key.Back]="Key_Backspace",[Key.Tab]="Key_Tab",[Key.Insert]="Key_Insert",[Key.Delete]="Key_Delete",[Key.Home]="Key_Home",[Key.End]="Key_End",
        [Key.PageUp]="Key_PageUp",[Key.PageDown]="Key_PageDown",[Key.Up]="Key_UpArrow",[Key.Down]="Key_DownArrow",[Key.Left]="Key_LeftArrow",[Key.Right]="Key_RightArrow",
        [Key.Add]="Key_Numpad_Add",[Key.Subtract]="Key_Numpad_Subtract",[Key.Multiply]="Key_Numpad_Multiply",[Key.Divide]="Key_Numpad_Divide",[Key.Decimal]="Key_Numpad_Decimal"
    };
    public static bool IsModifier(Key key)=>key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;
    public static string? Name(Key key)=>key switch
    {
        >=Key.A and <=Key.Z=>"Key_"+key,
        >=Key.D0 and <=Key.D9=>"Key_"+(key-Key.D0),
        >=Key.F1 and <=Key.F24=>"Key_"+key,
        >=Key.NumPad0 and <=Key.NumPad9=>"Key_Numpad_"+(key-Key.NumPad0),
        _=>Named.GetValueOrDefault(key)
    };
    public static IReadOnlyList<string> Held(ModifierKeys held)
    {
        var names=new List<string>();
        if(held.HasFlag(ModifierKeys.Control))names.Add("Key_LeftControl");
        if(held.HasFlag(ModifierKeys.Alt))names.Add("Key_LeftAlt");
        if(held.HasFlag(ModifierKeys.Shift))names.Add("Key_LeftShift");
        return names;
    }
}
