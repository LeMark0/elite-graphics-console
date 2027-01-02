using System.Collections.Concurrent;
using EliteGraphics.Core.Cockpit;

/// <summary>A pretend panel, joystick, keyboard, game and ship. It records what would have been sent and can reach nothing real.</summary>
internal sealed class FakeCockpit : IPanelPort,IJoystickPort,IKeyboardPort,IGamePort,IShipPort,IMapperPort
{
    readonly ConcurrentQueue<PanelReport> reports=[];
    readonly Dictionary<string,Position> positions=DeviceTypes.Pz55.Controls.ToDictionary(x=>x.Id,x=>x.Id=="IGNITION.OFF"?Position.On:Position.Off);
    readonly HashSet<int> down=[];
    readonly DateTimeOffset started=DateTimeOffset.UtcNow.AddMinutes(-5);
    long sequence=1,saved=DateTimeOffset.UtcNow.UtcTicks;
    public ConcurrentQueue<string> Sent{get;}=new();
    public volatile int Panels=1;public VJoyInfo VJoy=new(VJoyState.Ready,1,20);
    public volatile bool Running,Focused,Answers=true,HasReport=true,Sticks,OtherElite;public volatile string? Mapper;
    /// <summary>Journal flags the pretend ship reports, by action.</summary>
    public ConcurrentDictionary<string,bool> Ship{get;}=new(new Dictionary<string,bool>{["ToggleCargoScoop"]=false,["NightVisionToggle"]=false});
    public Dictionary<string,string> Heard{get;}=[];

    public CockpitPorts Ports=>new(){Panel=this,Joystick=this,Keyboard=this,Game=this,Ship=this,Mappers=this,Input=Inputs};
    public FakeInputs Inputs{get;}=new();
    /// <summary>The selector between two stops, where no contact is closed.</summary>
    public void Between(){foreach(var x in positions.Keys.Where(x=>x.StartsWith("IGNITION")).ToArray())positions[x]=Position.Unknown;reports.Enqueue(new(TimeProvider.System.GetTimestamp(),new Dictionary<string,Position>(positions)));}
    public void Move(string control,Position to)
    {
        if(control.StartsWith("IGNITION"))foreach(var x in positions.Keys.Where(x=>x.StartsWith("IGNITION")).ToArray())positions[x]=Position.Off;
        positions[control]=to;reports.Enqueue(new(TimeProvider.System.GetTimestamp(),new Dictionary<string,Position>(positions)));
    }
    public void Fly(){Running=Focused=true;}

    public int Looks;
    public int Count(DeviceType device){Interlocked.Increment(ref Looks);return Panels;}
    IPanelConnection IPanelPort.Open(DeviceType device)=>new Panel(this);
    sealed class Panel(FakeCockpit owner):IPanelConnection
    {
        public bool Lost=>owner.Panels!=1;
        public PanelReport? Next()=>owner.reports.TryDequeue(out var report)?report:null;
        public void Dispose(){}
    }
    /// <summary>A vJoy driver that does not come back until this is set.</summary>
    public readonly ManualResetEventSlim VJoyAnswering=new(true);
    VJoyInfo IJoystickPort.Find(){VJoyAnswering.Wait(20000);return VJoy;}
    IReadOnlySet<int>? IJoystickPort.Down(int device)=>down.ToHashSet();
    IJoystickConnection IJoystickPort.Open(int device)=>new Joystick(this);
    sealed class Joystick(FakeCockpit owner):IJoystickConnection
    {
        public bool Owned=>owner.VJoy.State==VJoyState.Ready;
        public IReadOnlySet<int>? Down()=>owner.down.ToHashSet();
        public bool Set(int button,bool down){if(owner.Sticks&&!down)return false;if(down)owner.down.Add(button);else owner.down.Remove(button);owner.Hear("JOY "+button,down);return true;}
        public void Dispose(){}
    }
    public bool AnyKeyHeld(IReadOnlyCollection<string> except)=>false;
    public int Send(IReadOnlyList<KeyEvent> events){Hear(string.Join("+",events.Select(x=>x.Key).Order()),events[0].Down);return events.Count;}
    void Hear(string what,bool pressed)
    {
        Sent.Enqueue((pressed?"down ":"up ")+what);
        if(pressed&&Answers&&Heard.TryGetValue(what,out var action)){Ship[action]=!Ship[action];Interlocked.Exchange(ref saved,DateTimeOffset.UtcNow.UtcTicks);Interlocked.Increment(ref sequence);}
    }
    GameReading IGamePort.Read()=>Running?new(true,!OtherElite,4242,started):new(false,false,0,null);
    public bool IsFocused()=>Running&&Focused;
    /// <summary>A driver that does not come back until this is set.</summary>
    public readonly ManualResetEventSlim Answering=new(true);
    ShipReport IShipPort.Read()
    {
        Answering.Wait(20000);
        long flags=1L<<24;foreach(var (action,on) in Ship)if(ActionCatalogue.Describe(action).State is {} state&&on==state.OnWhenSet)flags|=1L<<state.Flag;
        return Running&&HasReport?new(Interlocked.Read(ref sequence),DateTimeOffset.UtcNow.AddMilliseconds(-20),started.AddSeconds(30),true,flags,true,0,true,new DateTimeOffset(Interlocked.Read(ref saved),TimeSpan.Zero)):new(Interlocked.Read(ref sequence),null,null,false,null,false,null,true,null);
    }
    IReadOnlyList<string> IMapperPort.Running()=>Mapper is {} name?[name]:[];
}
