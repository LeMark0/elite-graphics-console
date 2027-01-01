using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

internal enum Tint { Text, Muted, Control, Action, Warn }
internal readonly record struct Piece(string Text,Tint Tint=Tint.Text);

/// <summary>Every sentence the pilot reads about a switch. The core gives facts, the words live here.</summary>
internal static class CockpitWords
{
    public static string On(PanelControl control)=>control.Kind switch{ControlKind.Lever=>"Down",ControlKind.Detent=>"Turned here",_=>"Up"};
    public static string Off(PanelControl control)=>control.Kind switch{ControlKind.Lever=>"Up",ControlKind.Detent=>"Turned away",_=>"Down"};
    public static string Name(PanelControl control)=>control.Kind==ControlKind.Detent?"IGNITION "+control.Label:control.Label;

    public static IReadOnlyList<Piece> Sentence(PanelControl control,Assignment? value,GameAction? action)
    {
        var name=new Piece(Name(control),Tint.Control);
        if(value==null||action==null)return [name,new(" does nothing yet.")];
        var title=new Piece(action.Title,Tint.Action);string on=On(control).ToLowerInvariant(),off=Off(control);
        return (value.Mode,control.Kind) switch
        {
            (PressMode.WhenNeeded,_) when action is {OnPhrase:string yes,OffPhrase:string no}=>[name,new($" {on} "),new(yes+".",Tint.Action),new($" {off} "),new(no+".",Tint.Action)],
            (PressMode.Hold,ControlKind.Detent)=>[name,new(" holds "),title,new(" until you turn away.")],
            (PressMode.Hold,_)=>[name,new($" {on} holds "),title,new($". {off} lets go.")],
            (_,ControlKind.Detent)=>[new("Turning to "),name,new(" presses "),title,new(" once.")],
            _=>[new("Each flip of "),name,new(" presses "),title,new(" once.")]
        };
    }
    public static string Plain(IEnumerable<Piece> pieces)=>string.Concat(pieces.Select(x=>x.Text));

    public static string Mode(PanelControl control,PressMode mode)=>mode switch{PressMode.WhenNeeded=>"Only when needed",PressMode.Hold=>control.Kind switch{ControlKind.Detent=>"While turned here",ControlKind.Lever=>"While it is down",_=>"While it is up"},_=>control.Kind==ControlKind.Detent?"When turned here":"On every flip"};
    public static string ModeHelp(PanelControl control,GameAction action,PressMode mode)=>mode switch
    {
        PressMode.WhenNeeded=>$"{On(control)} means {action.State!.OnWord.ToLowerInvariant()}, {Off(control).ToLowerInvariant()} means {action.State.OffWord.ToLowerInvariant()}. Already there? No press.",
        PressMode.Hold=>control.Kind==ControlKind.Detent?"The button stays pressed until you turn away.":$"The button stays pressed while the {(control.Kind==ControlKind.Lever?"lever":"switch")} is {On(control).ToLowerInvariant()}.",
        _=>control.Kind==ControlKind.Detent?"One press each time you turn to this position.":$"Up or down, one press. It reverses whatever the ship has now."
    };
    public static string? ModeReason(SuggestionReason reason)=>reason switch
    {
        SuggestionReason.ReportsState=>"Suggested: the switch and the ship stay in step.",
        SuggestionReason.NoReport=>"Suggested: Elite does not report this one, so the console cannot check it.",
        SuggestionReason.OnDetent=>"Suggested: a selector position acts when you turn to it.",
        SuggestionReason.HeldInElite=>"Suggested: Elite is set to hold this control, not to toggle it.",
        _=>null
    };
    public static string? RouteReason(SuggestionReason reason)=>reason switch
    {
        SuggestionReason.AlreadyInElite=>"Suggested: there is nothing to set up.",
        SuggestionReason.FreeButton=>"Suggested: it takes up no key.",
        SuggestionReason.NeedsKey=>"Suggested: it works without vJoy.",
        _=>null
    };
    public static string Route(Assignment value,JoystickButton? button)=>value.Route==RouteKind.Joystick
        ?button==null?"Joystick button, no number yet":$"JOY {button.Button} · vJoy {button.Device}"
        :value.Keys==null?"Pick a key":"Key "+value.Keys.Label;

    public const string TooManyButtons="vJoy has more than 32 buttons, and the console can only check 32. Set it to 32 or fewer in vJoy’s own settings, or use a keyboard key.";
    public static string Issue(RouteIssue issue,Func<string,string> title)=>issue.Kind switch
    {
        IssueKind.NoState=>"Elite does not report this action, so “only when needed” cannot check it.",
        IssueKind.HeldBinding=>"This does not fit how Elite is set up. Elite holds this action, or needs a long press.",
        IssueKind.NoKeys=>"Pick a key first.",
        IssueKind.UnsupportedKey=>"The console cannot send this key. Pick another.",
        IssueKind.KeyTaken=>$"Elite already uses this key for {title(issue.OtherId!)}.",
        IssueKind.KeyOverlaps=>$"Elite may also react with {title(issue.OtherId!)}. It uses part of this chord.",
        IssueKind.ModifierTaken=>$"Elite uses one of these held keys for {title(issue.OtherId!)}.",
        IssueKind.VJoyNotChecked=>"vJoy has not answered yet. The assignment is kept, and nothing is sent.",
        IssueKind.NoVJoy=>"vJoy was not found. The assignment is kept, and nothing is sent.",
        IssueKind.VJoyTooMany=>TooManyButtons,
        IssueKind.VJoyBusy=>"Another program is using vJoy.",
        IssueKind.VJoyAmbiguous=>"More than one vJoy device is set up, so the console cannot tell which one Elite hears.",
        IssueKind.NoFreeButton=>"Every vJoy button is taken. Use a keyboard key, or add buttons in vJoy.",
        IssueKind.ButtonTaken=>$"Elite now uses this joystick button for {title(issue.OtherId!)}.",
        IssueKind.ControllerMismatch=>"The saved button belongs to a different vJoy device.",
        IssueKind.ActionMissing=>"Your current Elite bindings do not list this action.",
        IssueKind.OnOtherControl=>"Another control in this profile already does this.",
        IssueKind.GeneralNotRead=>"Elite’s general bindings were not read, so this key was not checked against them.",
        IssueKind.BindingsNotRead=>"Your Elite bindings were not read, so conflicts were not checked.",
        IssueKind.NotInShip=>"This action does not work in the ship, and the panel does.",
        _=>"This route needs attention."
    };
    public static string Bindings(BindingsSnapshot bindings)=>bindings.State switch
    {
        ReadState.Ready=>"Actions from your Elite preset "+bindings.PresetName+".",
        ReadState.Missing=>"Elite bindings were not found. These are common ship actions.",
        ReadState.Ambiguous=>"The console cannot tell which Elite preset is active. These are common ship actions.",
        _=>"Your Elite bindings could not be read. These are common ship actions."
    };
    /// <summary>What just happened in practice, in the words used for the real thing.</summary>
    public static string Practice(PanelControl control,GameAction action,Assignment value,Step step,bool? ship)
    {
        string Word(bool? on)=>action.State==null?"":on==true?action.State.OnWord.ToLowerInvariant():action.State.OffWord.ToLowerInvariant();
        return step switch
        {
            {Kind:StepKind.Press} when value.Mode==PressMode.WhenNeeded=>$"Pressed once. The ship reports {Word(ship)}.",
            {Kind:StepKind.Press}=>"Pressed once.",
            {Kind:StepKind.Down}=>"Pressed and held.",
            {Kind:StepKind.Up}=>"Let go.",
            {Kind:StepKind.Aligned}=>$"Already {Word(ship)}. Nothing was pressed.",
            {Reason:HeldReason.Unknown or HeldReason.Stale}=>"The ship has not reported. Nothing was pressed.",
            {Reason:HeldReason.Waiting}=>"Still waiting for the ship. Nothing more was pressed.",
            {Reason:HeldReason.TimedOut}=>"The ship did not answer. The console does not try again by itself.",
            _=>value.Mode==PressMode.EveryFlip&&control.Kind==ControlKind.Detent?"Turned away. Nothing is pressed.":"Nothing was pressed."
        };
    }
}
