using System.Text.Json.Serialization;

namespace EliteGraphics.Core.Cockpit;

[JsonConverter(typeof(JsonStringEnumConverter<RouteKind>))]
public enum RouteKind { Joystick, Keyboard }
/// <summary>TooManyButtons: Windows reads back 32 buttons, so a larger device could hold one down unseen. NotChecked: nobody has answered yet, so nothing is missing and nothing is ready.</summary>
public enum VJoyState { NotInstalled, Disabled, VersionMismatch, NoDevice, Busy, Ambiguous, Ready, TooManyButtons, NotChecked }
public sealed record VJoyInfo(VJoyState State,int Device,int Buttons)
{
    public const int Readable=32;
    internal bool IsReady=>State==VJoyState.Ready&&Buttons<=Readable;
}
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record JoystickButton(int Device,int Button);
[JsonConverter(typeof(JsonStringEnumConverter<PressMode>))]
public enum PressMode { WhenNeeded, EveryFlip, Hold }
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record Assignment(string ActionId,PressMode Mode,RouteKind Route,KeyChord? Keys);

/// <summary>
/// HeldBinding: the press mode and Elite's hold or toggle setting disagree. ControllerMismatch: the saved button is not on the vJoy device found now.
/// NotInShip: a vehicle or on foot action, which a ship panel can never reach. GeneralNotRead: Elite takes its general keys from another preset, and that one could not be read.
/// VJoyTooMany: the device, or the saved number, is beyond the buttons that can be read back.
/// </summary>
public enum IssueKind { NoState, HeldBinding, NoKeys, UnsupportedKey, KeyTaken, KeyOverlaps, ModifierTaken, NoVJoy, VJoyBusy, VJoyAmbiguous, NoFreeButton, ButtonTaken, ControllerMismatch, ActionMissing, OnOtherControl, BindingsNotRead, NotInShip, GeneralNotRead, VJoyTooMany, VJoyNotChecked }
/// <summary>OtherId is an action ID, or a control ID for OnOtherControl.</summary>
public sealed record RouteIssue(IssueKind Kind,bool Blocks,string? OtherId);
/// <summary>OnDetent: the ship may report this action, but a selector position only acts when it is entered.</summary>
public enum SuggestionReason { ReportsState, NoReport, HeldInElite, AlreadyInElite, FreeButton, NoVJoy, NeedsKey, OnDetent }
public sealed record Suggestion(Assignment Value,SuggestionReason ModeReason,SuggestionReason RouteReason);

/// <summary>One vJoy button for each game action, shared by every profile. New numbers stay in memory until a profile that uses them is saved.</summary>
public sealed class JoystickMap
{
    readonly Lock gate=new();
    readonly Dictionary<string,JoystickButton> reserved=[];
    ValueMap<JoystickButton> saved=ValueMap<JoystickButton>.Of([]);
    bool readable=true;
    /// <summary>Reads the saved numbers again. Another copy of the app may have added some.</summary>
    internal Action? Refresh{get;set;}

    public IReadOnlyDictionary<string,JoystickButton> Saved{get{lock(gate)return saved;}}

    public JoystickButton? ButtonFor(string actionId,BindingsSnapshot bindings,VJoyInfo vjoy)
    {
        lock(gate)
        {
            if(saved.TryGetValue(actionId,out var known))return known;
            if(!vjoy.IsReady||bindings.State!=ReadState.Ready)return reserved.GetValueOrDefault(actionId);
            Refresh?.Invoke();
            if(saved.TryGetValue(actionId,out known))return known;
            // Without the saved numbers nobody can tell which button is free.
            if(!readable)return null;
            var ours=saved.Values.Concat(reserved.Where(x=>x.Key!=actionId).Select(x=>x.Value)).Where(x=>x.Device==vjoy.Device).Select(x=>x.Button).ToHashSet();
            bool Fits(int number)=>number>=1&&number<=vjoy.Buttons&&!ours.Contains(number);
            var bound=bindings.Actions.FirstOrDefault(x=>x.Id==actionId)?.Slots.Where(x=>x.Main.IsOn(vjoy.Device)&&x.Modifiers.Count==0&&!x.Hold).Select(x=>x.JoystickButton).FirstOrDefault(x=>x is {} n&&Fits(n));
            // How Elite numbers a second vJoy device is unproven, so a new button avoids the numbers of all of them.
            var used=bindings.All.SelectMany(action=>action.Slots.SelectMany(slot=>action.Id==actionId?slot.Modifiers:slot.Modifiers.Append(slot.Main))).Where(x=>x.IsVJoy).Select(x=>x.JoystickButton).ToHashSet();
            // An unsaved number holds only while nothing has overtaken it since it was offered.
            if(reserved.Remove(actionId,out known)&&known.Device==vjoy.Device&&Fits(known.Button)&&(known.Button==bound||!used.Contains(known.Button)))return reserved[actionId]=known;
            var number=bound??Enumerable.Range(1,Math.Max(0,vjoy.Buttons)).Where(x=>Fits(x)&&!used.Contains(x)).Select(x=>(int?)x).FirstOrDefault();
            return number is {} free?reserved[actionId]=new(vjoy.Device,free):null;
        }
    }

    /// <summary>Forgets a number no saved profile uses yet. A saved number stays.</summary>
    public void Release(string actionId){lock(gate)reserved.Remove(actionId);}

    internal IReadOnlyDictionary<string,JoystickButton> Unsaved(IEnumerable<string> actionIds)
    {
        lock(gate)return actionIds.Where(x=>reserved.ContainsKey(x)&&!saved.ContainsKey(x)).Distinct().ToDictionary(x=>x,x=>reserved[x]);
    }
    /// <summary>Null when the file cannot be read: no new number is given out.</summary>
    internal void Load(IReadOnlyDictionary<string,JoystickButton>? buttons)
    {
        lock(gate)
        {
            readable=buttons!=null;saved=ValueMap<JoystickButton>.Of(buttons);
            foreach(var id in saved.Keys)reserved.Remove(id);
        }
    }
}

sealed record RouteAnswer(bool There,string[] Others){public bool Works=>There&&Others.Length==0;}

public static class Advisor
{
    public static IReadOnlyList<PressMode> Modes(PanelControl control,GameAction action)
    {
        if(action.ToggleOn==false)return [PressMode.Hold];
        var modes=new List<PressMode>();
        if(action.State!=null&&control.Kind!=ControlKind.Detent)modes.Add(PressMode.WhenNeeded);
        modes.Add(PressMode.EveryFlip);
        // Holding makes sense for thrust or fire, not for something Elite or the ship treats as a toggle.
        if(action.State==null&&action.ToggleOn==null)modes.Add(PressMode.Hold);
        return modes;
    }

    /// <summary>May reserve a joystick button for the action. Release it when the draft is dropped.</summary>
    public static Suggestion Suggest(PanelControl control,GameAction action,BindingsSnapshot bindings,VJoyInfo vjoy,JoystickMap map)
    {
        var (mode,why)=action.ToggleOn==false?(PressMode.Hold,SuggestionReason.HeldInElite):
            action.State==null?(PressMode.EveryFlip,SuggestionReason.NoReport):
            control.Kind==ControlKind.Detent?(PressMode.EveryFlip,SuggestionReason.OnDetent):(PressMode.WhenNeeded,SuggestionReason.ReportsState);
        // Pilots set the secondary slot aside for a panel. A chord that something else would hear is never suggested.
        var keys=bindings.GeneralState!=ReadState.Ready?null:action.Slots.Reverse().Where(x=>!x.Hold).Select(x=>x.Chord).OfType<KeyChord>().Where(EliteKeys.Supported).FirstOrDefault(x=>!Clashes(action.Id,x,bindings).Any(y=>y.Blocks));
        if(keys!=null)return new(new(action.Id,mode,RouteKind.Keyboard,keys),why,SuggestionReason.AlreadyInElite);
        if(vjoy.IsReady&&map.ButtonFor(action.Id,bindings,vjoy) is {} button)
            return new(new(action.Id,mode,RouteKind.Joystick,null),why,action.Slots.Any(x=>Sends(x,button))?SuggestionReason.AlreadyInElite:SuggestionReason.FreeButton);
        return new(new(action.Id,mode,RouteKind.Keyboard,null),why,SuggestionReason.NeedsKey);
    }

    /// <summary>True when the active preset has exactly this route on this action. A joystick route needs its saved number.</summary>
    public static bool IsSetUp(Assignment assignment,BindingsSnapshot bindings,JoystickMap map)=>bindings.State==ReadState.Ready&&
        bindings.Actions.FirstOrDefault(x=>x.Id==assignment.ActionId)?.Slots.Any(x=>Fits(x,assignment,map.Saved.GetValueOrDefault(assignment.ActionId)))==true;
    /// <summary>True when this slot fires on exactly what the assignment sends, and at once.</summary>
    internal static bool Fits(BindingSlot? slot,Assignment assignment,JoystickButton? button)=>slot is{IsEmpty:false,Hold:false}&&
        (assignment.Route==RouteKind.Keyboard?assignment.Keys!=null&&assignment.Keys.Equals(slot.Chord):button!=null&&Sends(slot,button));
    static bool Sends(BindingSlot slot,JoystickButton button)=>!slot.Hold&&slot.Main.IsOn(button.Device)&&slot.JoystickButton==button.Button&&slot.Modifiers.Count==0;

    public static IReadOnlyList<RouteIssue> Check(PanelControl control,Assignment assignment,CockpitProfile profile,BindingsSnapshot bindings,VJoyInfo vjoy,JoystickMap map)
    {
        var issues=new List<RouteIssue>();
        void Add(IssueKind kind,string? other=null,bool blocks=true)=>issues.Add(new(kind,blocks,other));
        var others=profile.Assignments.Where(x=>x.Key!=control.Id).ToArray();
        foreach(var other in others.Where(x=>x.Value.ActionId==assignment.ActionId))Add(IssueKind.OnOtherControl,other.Key);

        var bound=bindings.Actions.FirstOrDefault(x=>x.Id==assignment.ActionId);
        var action=bound??ActionCatalogue.Describe(assignment.ActionId);
        // General controls can come from a preset this snapshot did not read.
        if(bindings.State!=ReadState.Ready||bindings.OtherPresetsInUse&&action.Context!=ActionContext.Ship)Add(IssueKind.BindingsNotRead);
        else if(bound==null)Add(IssueKind.ActionMissing);
        if(action.Context is ActionContext.Vehicle or ActionContext.OnFoot)Add(IssueKind.NotInShip);
        if(!Modes(control,action).Contains(assignment.Mode))Add(assignment.Mode==PressMode.WhenNeeded&&action.ToggleOn!=false?IssueKind.NoState:IssueKind.HeldBinding);

        if(assignment.Route==RouteKind.Keyboard)
        {
            if(assignment.Keys is not {} keys)Add(IssueKind.NoKeys);
            else
            {
                if(!EliteKeys.Supported(keys))Add(IssueKind.UnsupportedKey);
                if(bindings.State==ReadState.Ready&&bindings.GeneralState!=ReadState.Ready)Add(IssueKind.GeneralNotRead);
                if(assignment.Mode!=PressMode.Hold&&action.Slots.Any(x=>x.Hold&&keys.Equals(x.Chord))&&!action.Slots.Any(x=>!x.Hold&&keys.Equals(x.Chord)))Add(IssueKind.HeldBinding);
                foreach(var other in others.Where(x=>x.Value.ActionId!=assignment.ActionId&&x.Value.Route==RouteKind.Keyboard&&keys.Equals(x.Value.Keys)))Add(IssueKind.KeyTaken,other.Value.ActionId);
                issues.AddRange(Clashes(assignment.ActionId,keys,bindings));
            }
        }
        else
        {
            var button=map.ButtonFor(assignment.ActionId,bindings,vjoy);
            if(vjoy.State==VJoyState.Busy)Add(IssueKind.VJoyBusy);
            else if(vjoy.State==VJoyState.Ambiguous)Add(IssueKind.VJoyAmbiguous);
            else if(vjoy.State==VJoyState.TooManyButtons||vjoy.Buttons>VJoyInfo.Readable||button?.Button>VJoyInfo.Readable)Add(IssueKind.VJoyTooMany);
            else if(vjoy.State==VJoyState.NotChecked)Add(IssueKind.VJoyNotChecked);
            else if(vjoy.State!=VJoyState.Ready)Add(IssueKind.NoVJoy);
            else if(button==null){if(bindings.State==ReadState.Ready)Add(IssueKind.NoFreeButton);}
            else if(button.Device!=vjoy.Device||button.Button>vjoy.Buttons)Add(IssueKind.ControllerMismatch);
            if(button!=null)issues.AddRange(Clashes(assignment.ActionId,button,bindings));
        }
        // The same action can clash through both of its slots. One line is enough, the blocking one.
        return issues.GroupBy(x=>(x.Kind,x.OtherId)).Select(x=>x.OrderByDescending(y=>y.Blocks).First()).ToArray();
    }

    /// <summary>What a flight refuses a route for. Setup asks the same about the copy it would write. What is wrong with vJoy itself belongs to the joystick gate.</summary>
    internal static RouteIssue[] Refusals(PanelControl control,Assignment assignment,CockpitProfile profile,BindingsSnapshot bindings,VJoyInfo vjoy,JoystickMap map)=>
        [..Check(control,assignment,profile,bindings,vjoy,map).Where(x=>x.Blocks&&x.Kind is not(IssueKind.NoVJoy or IssueKind.VJoyNotChecked or IssueKind.VJoyBusy or IssueKind.VJoyAmbiguous or IssueKind.VJoyTooMany or IssueKind.ControllerMismatch))];
    /// <summary>Another action would hear this route.</summary>
    internal static bool IsConflict(RouteIssue issue)=>issue is{OtherId:not null,Kind:IssueKind.KeyTaken or IssueKind.KeyOverlaps or IssueKind.ModifierTaken or IssueKind.ButtonTaken};

    /// <summary>Output only happens in the ship, so only actions known to be vehicle or on foot may share a key or button. Anything unclassified counts as live.</summary>
    static bool LiveInShip(GameAction action)=>action.Context is not(ActionContext.Vehicle or ActionContext.OnFoot);

    static IEnumerable<RouteIssue> Clashes(string actionId,KeyChord keys,BindingsSnapshot bindings)
    {
        foreach(var other in bindings.All.Where(x=>x.Id!=actionId))foreach(var slot in other.Slots)
        {
            var live=LiveInShip(other);
            if(slot.Chord is {} chord)
            {
                if(chord.Equals(keys))yield return new(IssueKind.KeyTaken,live,other.Id);
                else if(chord.Key==keys.Key&&chord.Modifiers.All(keys.Modifiers.Contains))yield return new(IssueKind.KeyOverlaps,live,other.Id);
                else if(keys.Modifiers.Contains(chord.Key)&&chord.Modifiers.All(keys.Modifiers.Contains))yield return new(IssueKind.ModifierTaken,live,other.Id);
            }
            if(slot.Modifiers.Any(x=>x.IsKeyboard&&x.Key==keys.Key))yield return new(IssueKind.ModifierTaken,live,other.Id);
        }
    }

    static IEnumerable<RouteIssue> Clashes(string actionId,JoystickButton button,BindingsSnapshot bindings)
    {
        bool Same(BindingKey key)=>key.IsOn(button.Device)&&key.JoystickButton==button.Button;
        foreach(var other in bindings.All)foreach(var slot in other.Slots)
        {
            if(other.Id!=actionId&&Same(slot.Main))yield return new(IssueKind.ButtonTaken,LiveInShip(other),other.Id);
            if(slot.Modifiers.Any(Same))yield return new(IssueKind.ModifierTaken,LiveInShip(other),other.Id);
        }
    }

    /// <summary>The flight's question about a route alone, whoever presses it and how: is it on its action, and which others would hear it.</summary>
    internal static RouteAnswer Ask(Assignment route,JoystickButton? button,BindingsSnapshot bindings)=>new(
        bindings.Actions.FirstOrDefault(x=>x.Id==route.ActionId)?.Slots.Any(x=>Fits(x,route,button))==true,
        [..(route.Keys is {} keys?Clashes(route.ActionId,keys,bindings):button!=null?Clashes(route.ActionId,button,bindings):[]).Where(x=>x.Blocks).Select(x=>x.OtherId!).Distinct()]);

    /// <summary>Chords no binding live in the ship touches. Empty when the bindings were not read, because then nothing is known to be free.</summary>
    public static IReadOnlyList<KeyChord> FreeKeys(BindingsSnapshot bindings,int count)=>bindings.State!=ReadState.Ready||bindings.GeneralState!=ReadState.Ready?[]:
        EliteKeys.Suggestions.Where(x=>EliteKeys.Supported(x)&&!Clashes("",x,bindings).Any(y=>y.Blocks)).Take(Math.Max(0,count)).ToArray();
}
