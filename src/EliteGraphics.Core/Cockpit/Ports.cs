namespace EliteGraphics.Core.Cockpit;

public interface IPanelPort
{
    /// <summary>Panels of this type that are present. Opens nothing.</summary>
    int Count(DeviceType device);
    IPanelConnection Open(DeviceType device);
}
public interface IPanelConnection : IDisposable
{
    bool Lost{get;}
    /// <summary>The next report in order, or null when none is waiting.</summary>
    PanelReport? Next();
}
/// <summary>At is when the port read it, as GetTimestamp of the flight's clock. That clock only moves forward, unlike the time of day. A lever or selector between stops is Unknown. AfterGap: older reports were lost just before this one.</summary>
public sealed record PanelReport(long At,IReadOnlyDictionary<string,Position> Positions,bool AfterGap=false);

/// <summary>Holds what the panel said until a step takes it. A slow step loses the oldest reports, never the newest.</summary>
sealed class PanelQueue
{
    internal const int Limit=64;
    readonly Lock gate=new();
    readonly Queue<PanelReport> reports=[];
    bool gap;
    public void Add(long at,IReadOnlyDictionary<string,Position> positions)
    {
        lock(gate){if(reports.Count==Limit){reports.Dequeue();gap=true;}reports.Enqueue(new(at,positions));}
    }
    public PanelReport? Next()
    {
        lock(gate){if(!reports.TryDequeue(out var report))return null;var after=gap;gap=false;return report with{AfterGap=after};}
    }
}

public interface IJoystickPort
{
    /// <summary>Looks without taking the device. A device this app holds is Ready. Any thread may ask. It throws when an earlier question is stuck.</summary>
    VJoyInfo Find();
    IJoystickConnection Open(int device);
    /// <summary>Buttons Windows shows as down on a device this app may no longer hold. Null when it cannot be read.</summary>
    IReadOnlySet<int>? Down(int device);
}
/// <summary>Dispose gives the device back.</summary>
public interface IJoystickConnection : IDisposable
{
    bool Owned{get;}
    /// <summary>Buttons Windows shows as down. Null when it cannot be read.</summary>
    IReadOnlySet<int>? Down();
    bool Set(int button,bool down);
}

public readonly record struct KeyEvent(string Key,bool Down);
public interface IKeyboardPort
{
    /// <summary>True when any key other than these is held, or when Windows cannot tell. Mouse buttons do not count: they cannot change a chord.</summary>
    bool AnyKeyHeld(IReadOnlyCollection<string> except);
    /// <summary>Returns how many events were accepted, counted from the first.</summary>
    int Send(IReadOnlyList<KeyEvent> events);
    /// <summary>Does everything that can fail or take time, and returns the bare call. A press runs it as its very last step.</summary>
    Func<int> Prepare(IReadOnlyList<KeyEvent> events)=>()=>Send(events);
}

/// <summary>Expected: exactly one Elite process, started from the folder set in the app.</summary>
public sealed record GameReading(bool Running,bool Expected,int ProcessId,DateTimeOffset? StartedAt);
public interface IGamePort { GameReading Read(); bool IsFocused(); }

/// <summary>What Status.json and the current journal said last. Good is false when the latest read failed: the rest is then only what was last known. Sequence grows with each new report.
/// WrittenAt is the time inside the file, in whole seconds. SavedAt is when Windows saved it, null when unknown or in the future.</summary>
public sealed record ShipReport(long Sequence,DateTimeOffset? WrittenAt,DateTimeOffset? SessionStartedAt,bool SessionOpen,long? Flags,bool InMainShip,int? GuiFocus,bool Good,DateTimeOffset? SavedAt);
public interface IShipPort { ShipReport Read(); }

/// <summary>What one controller's own report says, in Elite's words. Down: buttons, and the directions of the hat. Axes run from 0 to 1. At is GetTimestamp of the port's clock. AfterGap: older reports were lost just before this one.</summary>
public sealed record InputReport(long At,IReadOnlySet<string> Down,IReadOnlyDictionary<string,double> Axes,bool AfterGap=false);
public sealed record FoundInput(string DeviceId,string Path);
/// <summary>Reads a controller. It cannot send anything to one.</summary>
public interface IInputPort
{
    /// <summary>The joystick parts of this model that are present, never its mouse or keyboard part. Starts no reading.</summary>
    IReadOnlyList<FoundInput> Find(InputDevice device);
    /// <summary>For reading only, and shared, so Elite keeps hearing it.</summary>
    IInputConnection Open(FoundInput found);
}
/// <summary>Dispose gives the controller back, and returns only when it has.</summary>
public interface IInputConnection : IDisposable
{
    bool Lost{get;}
    /// <summary>The next report in order, or null when none is waiting. Windows sends one when something changes, so there may be none until then.</summary>
    InputReport? Next();
}

/// <summary>Names of running programs that also read the panel or feed vJoy.</summary>
public interface IMapperPort { IReadOnlyList<string> Running(); }

public sealed class CockpitPorts
{
    static readonly Nothing nothing=new();
    public IPanelPort Panel{get;init;}=nothing;
    public IJoystickPort Joystick{get;init;}=nothing;
    public IKeyboardPort Keyboard{get;init;}=nothing;
    public IGamePort Game{get;init;}=nothing;
    public IShipPort Ship{get;init;}=nothing;
    public IMapperPort Mappers{get;init;}=nothing;
    /// <summary>For InputFinder only. A flight never asks it.</summary>
    public IInputPort Input{get;init;}=nothing;
    public TimeProvider Clock{get;init;}=TimeProvider.System;

    /// <summary>Nothing present, nothing sent.</summary>
    public static CockpitPorts None{get;}=new();
    /// <summary>Creating these opens nothing. Anywhere but 64-bit Windows this is None.</summary>
    public static CockpitPorts Windows(string gameFolder)=>!OperatingSystem.IsWindows()||!Environment.Is64BitProcess?None:new()
    {
        Panel=new WindowsPanel(TimeProvider.System),Joystick=new WindowsJoystick(),Keyboard=new WindowsKeyboard(),Game=new WindowsGame(gameFolder),Ship=new WindowsShip(),Mappers=new WindowsMappers(),Input=new WindowsInput(TimeProvider.System)
    };

    sealed class Nothing : IPanelPort,IJoystickPort,IKeyboardPort,IGamePort,IShipPort,IMapperPort,IInputPort
    {
        public int Count(DeviceType device)=>0;
        IPanelConnection IPanelPort.Open(DeviceType device)=>throw new IOException("No panel.");
        VJoyInfo IJoystickPort.Find()=>new(VJoyState.NotInstalled,0,0);
        IJoystickConnection IJoystickPort.Open(int device)=>throw new IOException("No joystick.");
        IReadOnlySet<int>? IJoystickPort.Down(int device)=>null;
        public bool AnyKeyHeld(IReadOnlyCollection<string> except)=>false;
        public int Send(IReadOnlyList<KeyEvent> events)=>0;
        GameReading IGamePort.Read()=>new(false,false,0,null);
        public bool IsFocused()=>false;
        ShipReport IShipPort.Read()=>new(0,null,null,false,null,false,null,false,null);
        public IReadOnlyList<string> Running()=>[];
        IReadOnlyList<FoundInput> IInputPort.Find(InputDevice device)=>[];
        IInputConnection IInputPort.Open(FoundInput found)=>throw new IOException("No controller.");
    }
}
