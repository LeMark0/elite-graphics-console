using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>What the pilot reads on the way to flight: setup problems, gates and why the switches stopped.</summary>
internal static class FlightWords
{
    public static string Problem(SetupProblem problem)=>problem switch
    {
        SetupProblem.GameRunning=>"Close Elite first. It keeps its bindings open while it runs.",
        SetupProblem.GameUnknown=>"The console could not check whether Elite is running, so nothing is written.",
        SetupProblem.BindingsNotRead=>"Your Elite bindings could not be read, so there is nothing to copy.",
        SetupProblem.PathNotAllowed=>"This is not Elite’s own bindings folder, or it is a linked folder. Nothing is written there.",
        SetupProblem.NameTaken=>"Elite already has a preset with this name. Pick another.",
        SetupProblem.NameNotAllowed=>"Use a short name with letters, digits, spaces, - or _, and not one Elite keeps for itself.",
        SetupProblem.NoVJoyIdentity=>"Your preset names vJoy in more than one way, so the console cannot tell which one Elite hears. Use a keyboard key for this action.",
        SetupProblem.MixedVJoy=>"These switches use buttons of more than one vJoy device, and the console sends to one. Start vJoy, then open each switch to see which one does not fit. Keyboard keys work too.",
        SetupProblem.SourceNotVersioned=>"This is one of Elite’s own presets. Save it under a new name in Elite once, then come back.",
        SetupProblem.CopyInUse=>"Elite is set to use this copy, so the console leaves it alone. Use another name, or choose another preset in Elite first.",
        SetupProblem.Busy=>"Another window of this console is working in this folder. Try again in a moment.",
        SetupProblem.OtherLibrary=>"Another console with its own data folder did not finish a write here. Open Cockpit in that console once.",
        SetupProblem.UnfinishedWrite=>"An earlier write did not finish, and its copy was changed since. Undo leaves that file as it is and lets you write again.",
        SetupProblem.ChangedSince=>"The files changed since they were read. Look at the new values and try again.",
        SetupProblem.MapConflict=>"Solve the conflict above first, or take one of the changes back.",
        SetupProblem.StaleChange=>"Elite’s preset changed since you made this. Look at the change above, take it back, or make it again.",
        SetupProblem.DevicePlanned=>"Some changes are for a device that this preset does not have yet, so nothing is written. Plug it in, bind any one of its controls in Elite, then come back. Your changes stay here.",
        SetupProblem.SignalUnknown=>"The console does not know which signal one of these controls sends, so nothing is written. Find by pressing shows it. Your changes stay here.",
        SetupProblem.DeviceElsewhere=>"Some changes are for a controller that this preset does not name. It names another one of the same kind, so nothing is written until you say which one is meant.",
        SetupProblem.DeviceNotListed=>"Elite’s list of controllers does not name this one. Elite refuses a preset with a name it does not know, so nothing is written.",
        SetupProblem.SourceNotInUse=>"Elite does not use this preset now. Choose one that it uses.",
        SetupProblem.NothingToDo=>"The copy already has all of this.",
        SetupProblem.ReviewStale=>"Another window of this console changed something here, so nothing was written. It was read again. Look at it once more.",
        SetupProblem.SectionNotRead=>"Elite takes some of its controls from a preset that cannot be read, so a conflict could go unseen. Nothing is written until that preset is there and whole.",
        _=>""
    };
    public static string Gate(Gate gate)=>gate switch
    {
        Core.Cockpit.Gate.Panel=>"Panel",Core.Cockpit.Gate.FirstReport=>"First report",Core.Cockpit.Gate.Mappers=>"Other mappers",Core.Cockpit.Gate.Bindings=>"Elite bindings",Core.Cockpit.Gate.Routes=>"Keys and buttons",
        Core.Cockpit.Gate.Confirmed=>"Checked by you",Core.Cockpit.Gate.Joystick=>"vJoy",Core.Cockpit.Gate.Game=>"Elite",Core.Cockpit.Gate.Focus=>"Elite in front",Core.Cockpit.Gate.Session=>"In your ship",Core.Cockpit.Gate.Ship=>"Ship report",Core.Cockpit.Gate.Window=>"This window",_=>"Held keys"
    };
    /// <summary>What a gate still waits for.</summary>
    public static string State(GateState gate,string title)=>gate.Gate switch
    {
        Core.Cockpit.Gate.Panel=>"Not found, or more than one is connected",
        Core.Cockpit.Gate.FirstReport=>"Move any switch once. That movement sends nothing.",
        Core.Cockpit.Gate.Mappers=>gate.Subject is {Length:>0} name?name.Equals("EliteGraphicsConsole",StringComparison.OrdinalIgnoreCase)?"Close the other Elite Console first":$"Close {name} first":"Could not be checked",
        Core.Cockpit.Gate.Bindings=>"The active preset could not be read",
        Core.Cockpit.Gate.Routes=>title.Length>0?$"{title} is not set up in the active preset":"Something is not set up in the active preset",
        Core.Cockpit.Gate.Confirmed=>title.Length>0?$"{title} is not checked yet":"Not checked yet",
        Core.Cockpit.Gate.Joystick=>"Not available, or another program uses it",
        Core.Cockpit.Gate.Game=>gate.Subject is {Length:>0}?"Another copy of Elite is running, not the one in Paths":"Not running",
        Core.Cockpit.Gate.Focus=>"Waiting for Elite to be in front",
        Core.Cockpit.Gate.Session=>"Waiting for the ship, with no map or panel open",
        Core.Cockpit.Gate.Ship=>"Waiting for a fresh report",
        Core.Cockpit.Gate.Window=>"Busy, or a question is open in front of it",
        _=>"Waiting until no key is held"
    };
    /// <summary>The same words as one sentence, without the gate's name when they already say it.</summary>
    public static string Reason(GateState gate,string title)
    {
        var text=State(gate,title).TrimEnd('.');
        return (gate.Gate is Core.Cockpit.Gate.Panel or Core.Cockpit.Gate.Joystick||gate is {Gate:Core.Cockpit.Gate.Mappers or Core.Cockpit.Gate.Game,Subject:null or ""}?Gate(gate.Gate)+": "+char.ToLowerInvariant(text[0])+text[1..]:text)+".";
    }
    public static string Stopped(StopCause cause)=>cause switch
    {
        StopCause.PanelLost=>"The panel was disconnected.",StopCause.MapperStarted=>"Another mapper started.",StopCause.OutputFailed=>"A key or button did not come up at once. It is up now.",
        StopCause.JoystickLost=>"vJoy is no longer available.",StopCause.GameClosed=>"Elite closed.",StopCause.BindingsChanged=>"Elite’s bindings changed.",StopCause.ProfileChanged=>"Another profile was applied.",
        StopCause.Suspended=>"The PC slept, or a driver did not answer in time.",StopCause.Failed=>"Something unexpected happened.",_=>""
    };
    /// <summary>Something is being sent, or may still be down. Stop stays on every screen while this holds.</summary>
    public static bool IsLive(FlightSnapshot now)=>now.State is FlightState.Starting or FlightState.On or FlightState.Stopping||now.Held.Count>0;
    public static string StillDown(FlightSnapshot now)=>$"{string.Join(", ",now.Held)} may still be down. The console keeps trying to let go. You can also press and release it yourself. The switches stay off until it is up.";
    public static string NotAnswering(FlightSnapshot now)=>"A driver or Windows is holding the console up. No new key or button is sent."+(now.Held.Count>0?$" {string.Join(", ",now.Held)} may be down.":"")+" Stop the switches. If that does not help, restart the console and check your keys.";
    public static string Short(FlightSnapshot now)=>now.Stalled?"Not answering":now.Held.Count>0?"May still be down: "+string.Join(", ",now.Held):now.State switch
    {
        FlightState.Stopping=>"Switches stopping",
        FlightState.On=>now.Ready?"Switches on":"Switches waiting",FlightState.Starting=>"Switches starting",FlightState.Stopped=>"Switches stopped",_=>"Switches off"
    };
}
