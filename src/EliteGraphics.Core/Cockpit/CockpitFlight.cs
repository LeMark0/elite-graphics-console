namespace EliteGraphics.Core.Cockpit;

/// <summary>Window: the app's window has answered within two seconds, so it can take Stop. Only a flight in use needs it.</summary>
public enum Gate { Panel, FirstReport, Mappers, Bindings, Routes, Confirmed, Joystick, Game, Focus, Session, Ship, Keys, Window }
/// <summary>Subject is a device, control or action ID, or a process name.</summary>
public sealed record GateState(Gate Gate,bool Ok,string? Subject);
/// <summary>Stopping: nothing new is pressed, but a release or a device is not confirmed yet.</summary>
public enum FlightState { Off, Watching, Starting, On, Stopping, Stopped }
public enum StopCause { None, User, PanelLost, MapperStarted, OutputFailed, JoystickLost, GameClosed, BindingsChanged, ProfileChanged, Suspended, Closing, Failed }

/// <summary>
/// Position is the last stop the control is known to have reached, which is what a flip is judged by. Reported is what the latest report says: Unknown before the first one and between two stops.
/// ShipReason says why Ship is null: Unknown or Stale. LastAt is Unix time in milliseconds, 0 before the first step.
/// </summary>
public sealed record ControlReading(string ControlId,Position Position,bool? Ship,bool Waiting,Step Last,long LastAt,HeldReason ShipReason,Position Reported=Position.Unknown);

public sealed record FlightSnapshot
{
    public FlightState State{get;init;}
    /// <summary>Why the last flight ended. Kept with StoppedAt until the next Use.</summary>
    public StopCause Cause{get;init;}
    public DateTimeOffset? StoppedAt{get;init;}
    public bool PanelPresent{get;init;}
    public int PanelsFound{get;init;}
    /// <summary>When PanelsFound was counted. Null before the first count that answered. Only the first one raises Changed: a later time alone is no news.</summary>
    public DateTimeOffset? PanelsLookedAt{get;init;}
    public IReadOnlyList<GateState> Gates{get;init=>field=ValueList<GateState>.Of(value);}=ValueList<GateState>.Of([]);
    /// <summary>Every gate is open: a flip now would be sent if the flight is On.</summary>
    public bool Ready{get;init;}
    public IReadOnlyDictionary<string,ControlReading> Controls{get;init=>field=ValueMap<ControlReading>.Of(value);}=ValueMap<ControlReading>.Of([]);
    public string? LastMoved{get;init;}
    /// <summary>A driver or Windows has not answered for two seconds, so the rest is as it was then. Only Now knows this: it raises no Changed, and ends by itself.</summary>
    public bool Stalled{get;init;}
    /// <summary>While Stopping or Stalled: keys, or JOY n, that may be down. After a stop nothing can be used until this is empty.</summary>
    public IReadOnlyList<string> Held{get;init=>field=ValueList<string>.Of(value);}=ValueList<string>.Of([]);
}

/// <summary>
/// Joins the panel, the ship and one output. Watch only reads. Use is the only way to send.
/// Work happens in short steps under one lock. Three ideas keep a press honest: a press and Stop compete for one permission,
/// every panel report has a time and only one from after Use or the last pause can press, and the output lists all that may be down.
/// Two clocks: what the app measures runs on the steady one. The time of day is for Elite's files and for the pilot.
/// </summary>
public sealed class CockpitFlight : IDisposable
{
    static readonly TimeSpan stepEvery=TimeSpan.FromMilliseconds(10),shipEvery=TimeSpan.FromMilliseconds(100),slowEvery=TimeSpan.FromSeconds(1),pulse=TimeSpan.FromMilliseconds(50),
        steadyFocus=TimeSpan.FromMilliseconds(500),freshFor=TimeSpan.FromSeconds(15),answerWithin=TimeSpan.FromSeconds(5),asleep=TimeSpan.FromSeconds(3),
        // A flip this old was made before the pilot could see what the console now shows.
        flipLasts=TimeSpan.FromMilliseconds(500),stopWithin=TimeSpan.FromMilliseconds(850),
        // Held keys and focus must be true together, and there is no single question for both.
        lastLook=TimeSpan.FromMilliseconds(25),wallMoves=TimeSpan.FromMilliseconds(500),
        beatEvery=TimeSpan.FromMilliseconds(100),stallsAfter=TimeSpan.FromSeconds(2),windowWithin=TimeSpan.FromSeconds(2);
    const int lastLooks=3;
    static readonly Step nothing=new(StepKind.None,HeldReason.None,null);

    sealed class Wire(PanelControl control,Assignment assignment,JoystickButton? button)
    {
        public PanelControl Control=>control;
        public Assignment Assignment=>assignment;
        public JoystickButton? Button=>button;
        public ShipStateSource? State{get;}=ActionCatalogue.Describe(assignment.ActionId).State;
        public SwitchEngine Engine{get;}=new(control,assignment,answerWithin);
        public TimeSpan? ReleaseAt{get;set;}
        /// <summary>Starts paused, so the first unpaused step gives the engine its baseline.</summary>
        public bool Paused{get;set;}=true;
        /// <summary>When the last pause ended. Reports read before it never press.</summary>
        public TimeSpan Since{get;set;}
    }

    readonly CockpitPorts ports;
    readonly CockpitStore store;
    readonly Func<BindingsSnapshot> readBindings;
    readonly ITimer timer,beat;
    readonly Lock gate=new(),showing=new();
    readonly FlightOutput output;
    volatile FlightSnapshot current=new();
    volatile bool closing,finished,settling,beating;
    readonly PressPermission permission=new();
    int askedCause;
    long shownStops,served,startedAt;
    // Steps finished so far, and the count at which they stalled. The three after them belong to the beat alone.
    long stepsDone,stalledAt=-1,stepsSeen;
    TimeSpan quiet,lastBeat;
    // When the window answered last, and how often it had been silent for too long before. 0: it never answered. The steps only read these.
    long windowAt,windowGaps;

    FlightState state;
    StopCause cause;
    DateTimeOffset? stoppedAt,panelsLookedAt;
    TimeSpan lastStep,nextShip=TimeSpan.MinValue,nextSlow=TimeSpan.MinValue,nextRelease,usedAt;
    DateTimeOffset? steadyStart;
    bool wallMoved;
    long distrusted=long.MinValue,gapsSeen;
    DeviceType? device;
    AppliedProfile? used;
    string usedFingerprint="";
    int usedProcess;
    IPanelConnection? panel;
    bool firstReport,wrongPanel;
    string? lastMoved;
    readonly Dictionary<string,Position> positions=[];
    /// <summary>For the screen only. Nothing is decided by it.</summary>
    IReadOnlyDictionary<string,Position> reported=new Dictionary<string,Position>();
    readonly Dictionary<string,(Step Step,long At)> steps=[];
    IReadOnlyList<Wire> wires=[];

    // What the ports said last. A port that throws counts as a closed gate.
    CockpitProfile? profile;
    int panels;
    bool panelsKnown,mappersKnown,confirmedAll,routesFit,joystickReady,keyHeld,portFailed;
    string? mapper,badRoute,unconfirmed;
    VJoyInfo vjoy=new(VJoyState.NotChecked,0,0),owned=new(VJoyState.NotChecked,0,0);
    BindingsSnapshot bindings=new();
    GameReading game=new(false,false,0,null);
    TimeSpan? focusedSince;
    ShipReport ship=new(0,null,null,false,null,false,null,false,null);

    public CockpitFlight(CockpitPorts ports,CockpitStore store,Func<BindingsSnapshot> bindings)
    {
        this.ports=ports;this.store=store;readBindings=bindings;output=new(ports.Keyboard,ports.Joystick,ports.Clock);
        timer=ports.Clock.CreateTimer(_=>Tick(),null,Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
        beat=ports.Clock.CreateTimer(_=>Beat(),null,Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
    }

    /// <summary>Never waits, whatever a driver does.</summary>
    public FlightSnapshot Now
    {
        get
        {
            var now=current;
            return IsLive(now.State)&&Volatile.Read(ref stalledAt)==Volatile.Read(ref stepsDone)?now with{Stalled=true,Ready=false,Held=output.NamesNow(permission)}:now;
        }
    }
    static bool IsLive(FlightState state)=>state is FlightState.Starting or FlightState.On or FlightState.Stopping;
    /// <summary>
    /// Counts the time without a finished step, beside the steps and without their lock. The steady clock runs on while the PC sleeps,
    /// so one beat counts for two at most.
    /// </summary>
    void Beat()
    {
        if(!beating)return;
        var now=Steady(ports.Clock.GetTimestamp());var done=Volatile.Read(ref stepsDone);var passed=now-lastBeat;lastBeat=now;
        if(done!=stepsSeen){stepsSeen=done;quiet=TimeSpan.Zero;}
        else quiet+=passed<beatEvery*2?passed:beatEvery*2;
        if(quiet>=stallsAfter)Volatile.Write(ref stalledAt,done);
        beat.Change(beatEvery,Timeout.InfiniteTimeSpan);
    }
    /// <summary>
    /// Call it from the window's own thread, a few times a second while a flight is live. Without it nothing is pressed: output needs a window that can take Stop.
    /// Nothing else counts as an answer, not even Use: that may reach its worker long after the click. It never waits.
    /// </summary>
    public void WindowAnswers()
    {
        var now=ports.Clock.GetTimestamp();
        // Counted here, so that a silence during a hanging step is not missed.
        if(Volatile.Read(ref windowGaps)==0||Steady(now)-Steady(Volatile.Read(ref windowAt))>windowWithin)Interlocked.Increment(ref windowGaps);
        Volatile.Write(ref windowAt,now);
    }
    bool WindowOpen(Instant now)=>Volatile.Read(ref windowGaps)>0&&now.Steady-Steady(Volatile.Read(ref windowAt))<=windowWithin&&Volatile.Read(ref windowGaps)==gapsSeen;
    /// <summary>Raised outside the lock, on whichever thread made the change.</summary>
    public event Action? Changed;
    bool InUse=>state is FlightState.Starting or FlightState.On;
    /// <summary>
    /// The only place a step reads the time. When the time of day moved against the steady clock, reports from before no longer compare with it,
    /// so the ship counts as silent until it says something new.
    /// </summary>
    Instant Time()
    {
        var now=new Instant(Steady(ports.Clock.GetTimestamp()),ports.Clock.GetUtcNow());var start=now.Wall-now.Steady;
        if(steadyStart is {} before&&(start-before).Duration()>wallMoves){wallMoved=true;distrusted=ship.Sequence;}
        steadyStart=start;return now;
    }
    TimeSpan Steady(long stamp)=>ports.Clock.GetElapsedTime(0,stamp);

    /// <summary>Checks what is present for the applied profile, without opening the panel or taking the joystick.</summary>
    public void Refresh()=>Call(()=>{if(state is FlightState.Off or FlightState.Stopped)Look(Time(),true);});

    /// <summary>Shows switch positions. Sends nothing. Ignored while a profile is in use or stopping.</summary>
    public void Watch(string deviceTypeId)=>Call(()=>
    {
        if(InUse||state==FlightState.Stopping||DeviceTypes.Find(deviceTypeId) is not {} found)return;
        if(device!=found)ClosePanel();
        device=found;state=FlightState.Watching;lastStep=Time().Steady;nextSlow=TimeSpan.MinValue;Advance();
    });

    /// <summary>
    /// The only way to send. Replaces a profile already in use. Starts once every gate that would stop a flight is open. Ignored while an earlier one is still stopping.
    /// The panel must report once after this, so the pilot moves any switch. Reopening it instead is no help: on the bench a short reopen stayed silent until a switch moved.
    /// </summary>
    public void Use(AppliedProfile applied)
    {
        var found=DeviceTypes.Find(applied.Profile.DeviceTypeId)??throw new ArgumentException("Unknown device type.");
        if(current.State is FlightState.Starting or FlightState.On)Stop(StopCause.ProfileChanged);
        var stops=permission.Stops;
        if(!Call(()=>{if(!InUse&&state!=FlightState.Stopping&&stops==permission.Stops)Start(applied,found,stops);}))return;
        // Starting is public by now and Stop works. Only after that the first step asks the drivers.
        Call(()=>{if(state==FlightState.Starting&&startedAt==stops)Advance();});
    }
    /// <summary>Asks no port.</summary>
    void Start(AppliedProfile applied,DeviceType found,long stops)
    {
        wrongPanel|=device!=found;gapsSeen=Volatile.Read(ref windowGaps);
        startedAt=stops;device=found;used=applied;state=FlightState.Starting;cause=StopCause.None;stoppedAt=null;firstReport=false;usedAt=lastStep=Time().Steady;wires=[];steps.Clear();nextSlow=TimeSpan.MinValue;
    }

    /// <summary>
    /// No press can be submitted once this is called. One already with a driver may still land, and its release follows.
    /// It returns within a second whatever a driver does: the state is then Stopping, Held names what may be down, the release goes on in the background,
    /// and Stopped follows when everything is up. Calling it again tries a refused release again.
    /// </summary>
    public void Stop(StopCause cause=StopCause.User)
    {
        if(finished)return;
        Volatile.Write(ref askedCause,(int)cause);var mine=permission.Stop();
        // The work has its own thread, because any driver call in it may hang. The time is real time: it is the caller who waits.
        var work=Task.Factory.StartNew(()=>
        {
            var waited=System.Diagnostics.Stopwatch.StartNew();
            for(Run(Advance);settling&&waited.Elapsed<stopWithin;Run(Advance))Thread.Sleep(5);
        },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
        if(Task.WaitAny([work],stopWithin)==0)return;
        lock(showing)
        {
            if(shownStops>=mine||current.State is not(FlightState.Starting or FlightState.On or FlightState.Stopping))return;
            current=current with{State=FlightState.Stopping,Cause=cause,StoppedAt=ports.Clock.GetUtcNow(),Ready=false,Held=output.NamesNow(permission)};
        }
        Changed?.Invoke();
    }

    /// <summary>Stops for good. A release that is still refused is tried on in the background while the app lives.</summary>
    public void Dispose(){if(closing)return;closing=true;Stop(StopCause.Closing);}

    /// <summary>A call from the app. It gives up when a step hangs, so it cannot freeze the window.</summary>
    bool Call(Action step)
    {
        if(closing||!gate.TryEnter(stopWithin))return false;
        bool changed;
        try{changed=Locked(step);}finally{gate.Exit();}
        if(changed)Changed?.Invoke();
        return true;
    }
    /// <summary>A step that is still going on takes the place of this one. Waiting for it would hold one more thread every time.</summary>
    void Tick()
    {
        if(!gate.TryEnter()){timer.Change(stepEvery,Timeout.InfiniteTimeSpan);return;}
        bool changed;
        try{changed=Locked(Advance);}finally{gate.Exit();}
        if(changed)Changed?.Invoke();
    }
    void Run(Action step)
    {
        bool changed;
        lock(gate)changed=Locked(step);
        if(changed)Changed?.Invoke();
    }
    /// <summary>One step. A request to stop is honoured before and after it, and any failure releases everything.</summary>
    bool Locked(Action step)
    {
        if(finished)return false;
        EndIfAsked();
        try{step();}catch(Exception){End(StopCause.Failed);}
        EndIfAsked();
        settling=state==FlightState.Stopping&&output.Settling;
        if(state is FlightState.Off or FlightState.Stopped){if(closing){finished=true;timer.Dispose();beat.Dispose();}}
        else timer.Change(stepEvery,Timeout.InfiniteTimeSpan);
        if(beating!=IsLive(state)&&!finished){beating=!beating;beat.Change(beating?beatEvery:Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);}
        var next=Snapshot();
        lock(showing){var changed=!next.Equals(current.PanelsLookedAt==null?current:current with{PanelsLookedAt=next.PanelsLookedAt});current=next;shownStops=served;Interlocked.Increment(ref stepsDone);return changed;}
    }
    bool StopAsked=>permission.Stops!=served;
    void EndIfAsked()
    {
        var asked=permission.Stops;
        if(asked==served)return;
        served=asked;End((StopCause)Volatile.Read(ref askedCause));
    }

    /// <summary>The first cause is kept. Asked again while Stopping, it tries the release again.</summary>
    void End(StopCause why)
    {
        if(InUse){state=FlightState.Stopping;cause=why;stoppedAt=Time().Wall;}
        else if(state==FlightState.Watching)state=FlightState.Off;
        used=null;wires=[];
        output.ReleaseAll();nextRelease=Time().Steady+slowEvery;
        ClosePanel();Finish();
    }
    void Finish()
    {
        if(state!=FlightState.Stopping)return;
        output.Observe();
        if(output.Any){if(!output.Settling)cause=StopCause.OutputFailed;return;}
        output.GiveJoystickBack();state=FlightState.Stopped;
    }
    void ClosePanel()
    {
        var mine=panel;panel=null;firstReport=wrongPanel=false;positions.Clear();reported=new Dictionary<string,Position>();
        try{mine?.Dispose();}catch(Exception){}
    }

    void Advance()
    {
        if(state==FlightState.Stopping){if(Time().Steady>=nextRelease){output.ReleaseAll();nextRelease=Time().Steady+slowEvery;}Finish();return;}
        if(state is not(FlightState.Watching or FlightState.Starting or FlightState.On))return;
        var now=Time();var slept=now.Steady-lastStep>asleep;lastStep=now.Steady;
        // Whatever the panel reported across a sleep is old. A flight ends, a watch starts over.
        if(slept){if(InUse){End(StopCause.Suspended);return;}ClosePanel();}
        if(wrongPanel)ClosePanel();
        if(!output.Up(wires.Where(x=>x.ReleaseAt<=now.Steady).Select(x=>{x.ReleaseAt=null;return x.Assignment.ActionId;}))){End(StopCause.OutputFailed);return;}
        var arrived=new List<PanelReport>();
        while(arrived.Count<PanelQueue.Limit&&panel?.Next() is {} report)arrived.Add(report);
        Look(now,now.Steady>=nextSlow);

        if(state==FlightState.On)
        {
            if(StopReason() is {} why){End(why);return;}
            Pause();
            foreach(var report in arrived){if(state!=FlightState.On||StopAsked)return;Handle(report);}
            if(state!=FlightState.On)return;
            Baselines();
            foreach(var wire in wires.Where(x=>!x.Paused)){now=Time();Note(wire,wire.Engine.Observe(Reading(wire.State,now),now));}
            return;
        }
        foreach(var report in arrived)Take(report);
        // Stopped while a port was answering: nothing more is opened or taken.
        if(panel is null or{Lost:true}){ClosePanel();if(panels==1&&!StopAsked)try{panel=ports.Panel.Open(device!);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception){}}
        // Nothing can be pressed before On, so a silence up to now needs no pause.
        if(state==FlightState.Starting){gapsSeen=Volatile.Read(ref windowGaps);TryBegin();}
    }

    void TryBegin()
    {
        if(StopAsked||used==null||bindings.State!=ReadState.Ready||StopReason() is not null)return;
        if(UsesJoystick&&!output.HasJoystick)
        {
            // Asked again once it is ours: the last look can be a second old.
            var taken=false;try{taken=output.TakeJoystick(vjoy.Device)&&ports.Joystick.Find()==vjoy;}catch(Exception){}
            if(!taken){output.GiveJoystickBack();joystickReady=false;return;}
            owned=vjoy;
        }
        wires=Assigned.Select(x=>new Wire(x.Control,x.Value,x.Value.Route==RouteKind.Joystick?store.Joystick.Saved[x.Value.ActionId]:null)).ToArray();
        usedFingerprint=bindings.Fingerprint;usedProcess=game.ProcessId;state=FlightState.On;
        Pause();Baselines();
    }

    /// <summary>Takes in a report and returns the controls that moved from one known stop to another.</summary>
    HashSet<string> Take(PanelReport report)
    {
        var moved=new HashSet<string>();reported=report.Positions;
        foreach(var control in device!.Controls)
        {
            if(report.Positions.GetValueOrDefault(control.Id) is var position&&position==Position.Unknown)continue;
            if(positions.TryGetValue(control.Id,out var before)&&before!=position){moved.Add(control.Id);lastMoved=control.Id;}
            positions[control.Id]=position;
        }
        // A report the watch had already been sent says nothing about now.
        firstReport|=state==FlightState.Watching||Steady(report.At)>=usedAt;return moved;
    }

    /// <summary>Read after the last pause ended, and only just now.</summary>
    bool MayPress(Wire wire,PanelReport report,Instant now)=>!wire.Paused&&!report.AfterGap&&Steady(report.At)>=wire.Since&&now.Steady-Steady(report.At)<=flipLasts;

    void Handle(PanelReport report)
    {
        var moved=Take(report);
        bool Concerns(Wire x)=>moved.Contains(x.Control.Id)||x.Engine.Holding&&report.Positions.GetValueOrDefault(x.Control.Id)==Position.Unknown;
        var edges=wires.Where(x=>Concerns(x)||report.AfterGap&&!x.Paused).ToArray();
        // Every gate is asked again at this moment, not taken from the last poll.
        if(edges.Any(x=>MayPress(x,report,Time())))
        {
            Look(Time(),true,true);
            if(StopReason() is {} why){End(why);return;}
            Pause();
        }
        foreach(var wire in edges)
        {
            if(StopAsked||state!=FlightState.On)return;
            var now=Time();
            if(!MayPress(wire,report,now)){if(Concerns(wire))Note(wire,Dropped(wire));if(!Rebase(wire))return;continue;}
            var step=wire.Engine.Move(report.Positions.GetValueOrDefault(wire.Control.Id),Reading(wire.State,now),output.IsFree(Route(wire)),now);
            Note(wire,step);
            if(!Act(wire,step,report))return;
        }
    }

    /// <summary>False when the flight has ended.</summary>
    bool Act(Wire wire,Step step,PanelReport report)
    {
        if(step.Kind==StepKind.Up&&!output.Up(wire.Assignment.ActionId)){End(StopCause.OutputFailed);return false;}
        if(step.Kind is not(StepKind.Press or StepKind.Down))return true;
        var ready=output.Prepare(wire.Assignment.ActionId,Route(wire));
        if(ready==null){End(StopCause.OutputFailed);return false;}
        var sent=LastLook(wire,step,report);
        var pressed=sent!=null?output.Submit(ready,permission,startedAt):Pressed.NotAllowed;
        if(pressed==Pressed.Failed){End(StopCause.OutputFailed);return false;}
        if(pressed==Pressed.NotAllowed)
        {
            wire.Engine.NotSent();Note(wire,new(StepKind.Held,HeldReason.Blocked,step.Wanted));Pause();
            return state==FlightState.On&&Rebase(wire);
        }
        wire.Engine.Sent(sent!.Value);
        if(step.Kind==StepKind.Press)wire.ReleaseAt=Time().Steady+pulse;
        return true;
    }
    /// <summary>
    /// The last look, after all the work: the ship, then held keys, then focus, all inside one short window. A slow answer makes the others old, so then all are asked again.
    /// Returns the moment the press may go out, or null.
    /// </summary>
    Instant? LastLook(Wire wire,Step step,PanelReport report)
    {
        for(var look=0;look<lastLooks;look++)
        {
            var from=Time();
            ship=Ask(ports.Ship.Read,ship with{Good=false});
            var read=Time();
            if(StopAsked||!MayPress(wire,report,read)||!IsOpen(Gate.Session)||!StillWanted(wire,step,read))return null;
            if(wire.Assignment.Route==RouteKind.Keyboard&&(keyHeld=Ask(()=>ports.Keyboard.AnyKeyHeld(output.OwnKeys()),true)))return null;
            if(!Ask(ports.Game.IsFocused,false)){focusedSince=null;return null;}
            var now=Time();
            if(now.Steady-from.Steady<=lastLook)return FreshAt(now)&&WindowOpen(now)&&MayPress(wire,report,now)?now:null;
        }
        return null;
    }
    bool StillWanted(Wire wire,Step step,Instant now)=>wire.Assignment.Mode!=PressMode.WhenNeeded||Reading(wire.State,now).Value is {} value&&value!=step.Wanted;
    /// <summary>Lets go and forgets the edge. The position as it is now becomes the baseline.</summary>
    bool Rebase(Wire wire)
    {
        wire.ReleaseAt=null;wire.Engine.Reset();
        if(output.Up(wire.Assignment.ActionId))return true;
        End(StopCause.OutputFailed);return false;
    }
    void Baselines()
    {
        foreach(var wire in wires.Where(x=>!x.Paused&&x.Engine.Last==Position.Unknown&&positions.ContainsKey(x.Control.Id))){var now=Time();wire.Engine.Move(positions[wire.Control.Id],Reading(wire.State,now),false,now);}
    }
    static FlightRoute Route(Wire wire)=>new(wire.Button?.Button,wire.Assignment.Keys);

    Step Dropped(Wire wire)=>new(StepKind.Held,!IsOpen(Gate.Ship)&&Reading(wire.State,Time()).Reason==HeldReason.Stale?HeldReason.Stale:HeldReason.Blocked,null);
    void Note(Wire wire,Step step){if(step.Kind!=StepKind.None&&step.Reason!=HeldReason.NoChange)steps[wire.Control.Id]=(step,Time().Wall.ToUnixTimeMilliseconds());}

    /// <summary>Window, focus, session, ship and keys pause. A pause releases and resets. Its end makes the known position the next baseline.</summary>
    void Pause()
    {
        var gaps=Volatile.Read(ref windowGaps);var all=!IsOpen(Gate.Window)||!IsOpen(Gate.Focus)||!IsOpen(Gate.Session)||!IsOpen(Gate.Ship);gapsSeen=gaps;
        if(wallMoved)
        {
            wallMoved=false;
            foreach(var wire in wires){if(wire.Engine.Waiting)Note(wire,new(StepKind.Held,HeldReason.Unknown,null));wire.Engine.WallMoved(Time());}
        }
        foreach(var wire in wires)
        {
            var paused=all||wire.Assignment.Route==RouteKind.Keyboard&&!IsOpen(Gate.Keys);
            if(paused==wire.Paused)continue;
            wire.Paused=paused;
            if(!paused)wire.Since=Time().Steady;else if(!Rebase(wire))return;
        }
    }

    StopCause? StopReason()
    {
        if(portFailed)return state==FlightState.On?StopCause.Failed:StopCause.None;
        if(state==FlightState.On)
        {
            if(bindings.Fingerprint!=usedFingerprint)return StopCause.BindingsChanged;
            if(profile==null||!profile.Equals(used!.Profile))return StopCause.ProfileChanged;
            if(game.ProcessId!=usedProcess)return StopCause.GameClosed;
        }
        foreach(var (closed,why) in new[]{(Gate.Panel,StopCause.PanelLost),(Gate.FirstReport,StopCause.PanelLost),(Gate.Mappers,StopCause.MapperStarted),(Gate.Bindings,StopCause.BindingsChanged),(Gate.Routes,StopCause.BindingsChanged),
            (Gate.Confirmed,StopCause.BindingsChanged),(Gate.Joystick,StopCause.JoystickLost),(Gate.Game,StopCause.GameClosed)})if(!IsOpen(closed))return why;
        return null;
    }

    T Ask<T>(Func<T> port,T otherwise,bool stops=false){try{return port();}catch(Exception){portFailed|=stops;return otherwise;}}

    void Look(Instant now,bool everything,bool pressing=false)
    {
        if(everything)
        {
            nextSlow=now.Steady+slowEvery;portFailed=false;
            // A flight follows the store as well as its own copy, so applying another profile ends it.
            profile=device==null?DeviceTypes.All.Select(x=>store.Applied(x.Id)).FirstOrDefault(x=>x!=null)?.Profile:store.Applied(device.Id)?.Profile;
            var type=device??DeviceTypes.Find(profile?.DeviceTypeId??"")??DeviceTypes.Pz55;
            // A count that failed leaves the last number and its time as they were, and closes the gate.
            panelsKnown=Ask(()=>{panels=ports.Panel.Count(type);panelsLookedAt=Time().Wall;return true;},false,true);
            var running=Ask<IReadOnlyList<string>?>(ports.Mappers.Running,null,true);mappersKnown=running!=null;mapper=running?.FirstOrDefault();
            bindings=Ask(readBindings,new(),true);
            game=Ask(ports.Game.Read,new(false,false,0,null),true);
            CheckRoutes(type);
        }
        if(everything||now.Steady>=nextShip){ship=Ask(ports.Ship.Read,ship with{Good=false});nextShip=now.Steady+shipEvery;}
        focusedSince=Ask(ports.Game.IsFocused,false)?focusedSince??Time().Steady:null;
        // Right after our own release Windows may still show it. No press is allowed then, so only a press asks.
        if(pressing||!output.KeysSettling)keyHeld=UsesKeyboard&&Ask(()=>ports.Keyboard.AnyKeyHeld(output.OwnKeys()),true);
        // Holding it is not enough. The last look must still find the same one device.
        if(output.HasJoystick)joystickReady=vjoy==owned&&Ask(output.Healthy,false);
    }

    IEnumerable<(PanelControl Control,Assignment Value)> Assigned=>Flying is {} flying&&DeviceTypes.Find(flying.DeviceTypeId) is {} type?type.Controls.Where(x=>flying.Assignments.ContainsKey(x.Id)).Select(x=>(x,flying.Assignments[x.Id])):[];
    CockpitProfile? Flying=>used?.Profile??profile;
    bool UsesKeyboard=>Assigned.Any(x=>x.Value.Route==RouteKind.Keyboard);
    bool UsesJoystick=>Assigned.Any(x=>x.Value.Route==RouteKind.Joystick);

    void CheckRoutes(DeviceType type)
    {
        var all=Assigned.ToArray();vjoy=UsesJoystick?Ask(ports.Joystick.Find,new(VJoyState.NotInstalled,0,0)):new(VJoyState.NotChecked,0,0);
        bool Works((PanelControl Control,Assignment Value) x)=>Advisor.IsSetUp(x.Value,bindings,store.Joystick)&&Advisor.Refusals(x.Control,x.Value,Flying!,bindings,vjoy,store.Joystick).Length==0;
        badRoute=all.Where(x=>!Works(x)).Select(x=>x.Value.ActionId).FirstOrDefault();routesFit=all.Length>0&&badRoute==null;
        unconfirmed=all.Where(x=>RouteConfirmation.For(x.Value,bindings,store.Joystick) is not {} route||!store.IsConfirmed(route)).Select(x=>x.Value.ActionId).FirstOrDefault();confirmedAll=all.Length>0&&unconfirmed==null;
        if(!output.HasJoystick)joystickReady=!UsesJoystick||vjoy.IsReady&&all.All(x=>x.Value.Route==RouteKind.Keyboard||store.Joystick.Saved.GetValueOrDefault(x.Value.ActionId) is not {} saved||saved.Device==vjoy.Device&&saved.Button<=vjoy.Buttons);
    }

    bool FreshAt(Instant now)=>ship.Good&&ship.Sequence>distrusted&&ship.SessionOpen&&ship.WrittenAt is {} at&&at>=ship.SessionStartedAt&&at<=now.Wall&&now.Wall-at<=freshFor;
    /// <summary>The journal keeps whole seconds and starts after the process does. An older session belongs to a game that has closed.</summary>
    bool SessionIsThisGame=>ship.Good&&ship.SessionOpen&&ship.SessionStartedAt is {} session&&game.StartedAt is {} start&&session>=start-TimeSpan.FromSeconds(2);

    ShipReading Reading(ShipStateSource? source,Instant now)=>source==null||ship.Flags is not {} flags||!ship.InMainShip||!SessionIsThisGame?new(null,ship.Sequence,HeldReason.Unknown,WrittenAt,ship.SavedAt):
        FreshAt(now)?new(source.IsOn(flags),ship.Sequence,HeldReason.None,WrittenAt,ship.SavedAt):new(null,ship.Sequence,HeldReason.Stale,WrittenAt,ship.SavedAt);
    DateTimeOffset WrittenAt=>ship.WrittenAt??DateTimeOffset.MinValue;

    bool IsOpen(Gate which)=>which switch
    {
        Gate.Panel=>panelsKnown&&panels==1&&(state is FlightState.Off or FlightState.Stopping or FlightState.Stopped||panel is{Lost:false}),
        Gate.FirstReport=>firstReport,
        Gate.Mappers=>mappersKnown&&mapper==null,
        Gate.Bindings=>bindings.State==ReadState.Ready,
        Gate.Routes=>routesFit,
        Gate.Confirmed=>confirmedAll,
        Gate.Joystick=>joystickReady,
        Gate.Game=>game is{Running:true,Expected:true},
        Gate.Focus=>focusedSince is {} since&&Time().Steady-since>=steadyFocus,
        Gate.Session=>SessionIsThisGame&&ship.InMainShip&&ship.GuiFocus==0,
        Gate.Ship=>FreshAt(Time()),
        Gate.Window=>!InUse||WindowOpen(Time()),
        _=>!keyHeld
    };
    string? Subject(Gate which)=>which switch
    {
        Gate.Mappers=>mapper,Gate.Routes=>badRoute,Gate.Confirmed=>unconfirmed,Gate.Game when game is{Running:true,Expected:false}=>"EliteDangerous64",_=>null
    };

    FlightSnapshot Snapshot()
    {
        var gates=Enum.GetValues<Gate>().Select(x=>(x,IsOpen(x))).Select(x=>new GateState(x.x,x.Item2,x.Item2?null:Subject(x.x))).ToArray();
        var assigned=Assigned.ToDictionary(x=>x.Control.Id,x=>x.Value);var now=Time();
        return new()
        {
            State=state,Cause=cause,StoppedAt=stoppedAt,PanelPresent=panels>0,PanelsFound=panels,PanelsLookedAt=panelsLookedAt,Gates=gates,Ready=state!=FlightState.Stopping&&gates.All(x=>x.Ok),LastMoved=lastMoved,Held=state==FlightState.Stopping?output.Names:[],
            Controls=(device??DeviceTypes.Find(profile?.DeviceTypeId??"")??DeviceTypes.Pz55).Controls.ToDictionary(x=>x.Id,x=>
            {
                var reading=Reading(assigned.TryGetValue(x.Id,out var value)?ActionCatalogue.Describe(value.ActionId).State:null,now);var (step,at)=steps.GetValueOrDefault(x.Id,(nothing,0));
                return new ControlReading(x.Id,positions.GetValueOrDefault(x.Id),reading.Value,wires.FirstOrDefault(y=>y.Control==x)?.Engine.Waiting==true,step,at,reading.Reason,reported.GetValueOrDefault(x.Id));
            })
        };
    }
}
