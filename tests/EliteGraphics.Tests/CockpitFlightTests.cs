using EliteGraphics.Core.Cockpit;

static partial class CockpitTests
{
    /// <summary>Two clocks that only move when told, as in Windows: the steady one goes forward and fires timers, the time of day can be set.</summary>
    sealed class ManualTime(double hours=7) : TimeProvider
    {
        readonly List<Timer> timers=[];
        DateTimeOffset wall=new(3300,1,1,12,0,0,TimeSpan.Zero);
        TimeSpan now=TimeSpan.FromHours(hours);
        sealed class Timer(ManualTime owner,TimerCallback call,object? state) : ITimer
        {
            public TimeSpan? Due;
            public bool Change(TimeSpan due,TimeSpan period){Due=due==Timeout.InfiniteTimeSpan?null:owner.now+due;return true;}
            public void Fire(){Due=null;call(state);}
            public void Dispose()=>Due=null;
            public ValueTask DisposeAsync(){Due=null;return default;}
        }
        public Action? OnRead;
        public override DateTimeOffset GetUtcNow(){OnRead?.Invoke();return wall;}
        public override long TimestampFrequency=>TimeSpan.TicksPerSecond;
        public override long GetTimestamp(){OnRead?.Invoke();return now.Ticks;}
        void Pass(TimeSpan time){now+=time;wall+=time;}
        public override ITimer CreateTimer(TimerCallback callback,object? state,TimeSpan dueTime,TimeSpan period){var timer=new Timer(this,callback,state);timer.Change(dueTime,period);timers.Add(timer);return timer;}
        public void Advance(double milliseconds)
        {
            var end=now+TimeSpan.FromMilliseconds(milliseconds);
            while(timers.Where(x=>x.Due<=end).MinBy(x=>x.Due) is {} next){if(next.Due>now)Pass(next.Due!.Value-now);next.Fire();}
            if(end>now)Pass(end-now);
        }
        /// <summary>Time that passes while nothing of ours runs: in a slow answer, or asleep.</summary>
        public void Jump(double seconds)=>Pass(TimeSpan.FromSeconds(seconds));
        /// <summary>Someone sets the time of day. No time passes.</summary>
        public void Set(double seconds)=>wall+=TimeSpan.FromSeconds(seconds);
    }

    /// <summary>Every port as a fake. Log holds what was sent, in order.</summary>
    sealed class Cockpit : IPanelPort,IJoystickPort,IKeyboardPort,IGamePort,IShipPort,IMapperPort
    {
        public readonly ManualTime Clock=new();
        public readonly List<string> Log=[];
        public readonly HashSet<int> Buttons=[];
        public readonly HashSet<string> Keys=[];
        public readonly CockpitStore Store=new(Folder());
        public readonly CockpitFlight Flight;
        readonly Dictionary<string,Position> panel=DeviceTypes.Pz55.Controls.ToDictionary(x=>x.Id,x=>x.Id=="IGNITION.OFF"?Position.On:Position.Off);
        readonly Queue<PanelReport> reports=[];
        static readonly Lazy<BindingsSnapshot> standard=new(()=>Snapshot(Pair(scoop,none,Joystick(1)),Pair(heat,none,Joystick(2)),Pair("ChargeECM",none,Joystick(3)),
            $"<{vision}>{Slot("Primary",none)}{Slot("Secondary",Keyboard("Key_F5"),Keyboard("Key_LeftShift"),Keyboard("Key_LeftControl"))}</{vision}>",Pair("UseShieldCell",Keyboard("Key_H")),Pair(gear)));

        public BindingsSnapshot Bindings=standard.Value;
        public int Panels=1,OpenPanels,PanelOpens,OpenJoysticks,JoystickOpens,Accept=99,AcceptUp=99;
        public long Flags=1L<<24,Sequence=1;
        public int? GuiFocus=0;
        public bool PanelLost,Focus=true,SessionOpen=true,Answers=true,OtherKey,Owned=true,FailSet,FailRelease,Good=true,Unreadable,Late;
        public double Age;
        public GameReading Elite;
        public DateTimeOffset? Session;
        public List<string> Mapped=[];
        public VJoyInfo VJoy=vjoy;
        public Action<string>? OnSend;
        public Action? OnOpen;
        public Func<string,bool>? Throwing;
        /// <summary>Between the moment the ship files were read and the answer.</summary>
        public Action? AfterShip;
        /// <summary>A window that answers four times a second, whatever the flight does.</summary>
        public bool Window=true;
        readonly ITimer window;

        public Cockpit(params (string Control,Assignment Value)[] all)
        {
            Elite=new(true,true,7,Clock.GetUtcNow().AddMinutes(-10));Session=Clock.GetUtcNow().AddMinutes(-5);
            if(all.Length==0)all=[("COWL",Joy(scoop)),("BAT",Joy(heat,PressMode.EveryFlip)),("PITOT_HEAT",Key(vision,"Key_F5","Key_LeftControl","Key_LeftShift")),("LANDING",Joy("ChargeECM",PressMode.Hold))];
            foreach(var (_,value) in all)if(value.Route==RouteKind.Joystick)Store.Joystick.ButtonFor(value.ActionId,Bindings,vjoy);
            var id=Store.Create("pz55","A").Id;Store.Save(id,1,all.ToDictionary(x=>x.Control,x=>(Assignment?)x.Value));Store.Apply(id,2);ConfirmAll();
            Flight=new(new(){Panel=this,Joystick=this,Keyboard=this,Game=this,Ship=this,Mappers=this,Clock=Clock},Store,()=>{Ask("bindings");return Bindings;});
            var every=TimeSpan.FromMilliseconds(250);ITimer? mine=null;window=mine=Clock.CreateTimer(_=>{if(Window)Flight.WindowAnswers();mine!.Change(every,Timeout.InfiniteTimeSpan);},null,every,Timeout.InfiniteTimeSpan);
        }
        public AppliedProfile Applied=>Store.Applied("pz55")!;
        public void ConfirmAll(){foreach(var value in Applied.Profile.Assignments.Values)if(RouteConfirmation.For(value,Bindings,Store.Joystick) is {} route)Store.Confirm(route);}
        public string Sent{get{var text=string.Join(' ',Log);Log.Clear();return text;}}
        public FlightSnapshot Now=>Flight.Now;
        public string Closed=>string.Join(' ',Now.Gates.Where(x=>!x.Ok).Select(x=>x.Gate+(x.Subject==null?"":":"+x.Subject)));
        public string Last(string control){var step=Now.Controls[control].Last;return step.Kind==StepKind.Held?step.Reason.ToString():step.Kind.ToString();}

        public void Report(double ago=0,bool afterGap=false)=>reports.Enqueue(new(Clock.GetTimestamp()-TimeSpan.FromMilliseconds(ago).Ticks,new Dictionary<string,Position>(panel),afterGap));
        public int Unread=>reports.Count;
        public void Set(string control,Position position){panel[control]=position;}
        public void Flip(params string[] controls){foreach(var x in controls)Set(x,panel[x]==Position.On?Position.Off:Position.On);Report();Clock.Advance(10);}
        /// <summary>A click on Use: the window answers, then a worker starts the flight.</summary>
        public Cockpit Start(){Flight.WindowAnswers();Flight.Use(Applied);Report();Clock.Advance(1100);Is(Now.State,FlightState.On,Closed);Is(Closed,"");Is(Sent,"");return this;}

        void Ask(string port){if(Throwing?.Invoke(port)==true)throw new InvalidOperationException(port);}
        int IPanelPort.Count(DeviceType device){Ask("panel");return Panels;}
        IPanelConnection IPanelPort.Open(DeviceType device){PanelOpens++;Ask("panel open");OpenPanels++;PanelLost=false;reports.Clear();return new Reader(this);}
        sealed class Reader(Cockpit owner) : IPanelConnection
        {
            public bool Lost=>owner.PanelLost;
            public PanelReport? Next()=>owner.reports.TryDequeue(out var report)?report:null;
            public void Dispose(){owner.Ask("panel close");owner.OpenPanels--;}
        }
        VJoyInfo IJoystickPort.Find(){Ask("vjoy");return VJoy;}
        IReadOnlySet<int>? IJoystickPort.Down(int device)=>Unreadable?null:Late?new HashSet<int>():Buttons.ToHashSet();
        IJoystickConnection IJoystickPort.Open(int device){Is(device,1);OnOpen?.Invoke();OpenJoysticks++;JoystickOpens++;return new Stick(this);}
        sealed class Stick(Cockpit owner) : IJoystickConnection
        {
            public bool Owned=>owner.Owned;
            public IReadOnlySet<int>? Down()=>owner.Unreadable?null:owner.Late?new HashSet<int>():owner.Buttons.ToHashSet();
            public bool Set(int button,bool down)
            {
                owner.Log.Add((down?"+":"-")+button);owner.OnSend?.Invoke((down?"+":"-")+button);
                if(!owner.Owned||(down?owner.FailSet:owner.FailRelease))return false;
                if(down)owner.Buttons.Add(button);else owner.Buttons.Remove(button);
                if(down&&button==1&&owner.Answers)owner.Toggle(9);
                return true;
            }
            public void Dispose(){owner.Ask("vjoy close");owner.OpenJoysticks--;}
        }
        public void Toggle(int flag){Flags^=1L<<flag;Sequence++;if(Saves)Saved=Clock.GetUtcNow().AddMilliseconds(AnswerAfter);}
        bool IKeyboardPort.AnyKeyHeld(IReadOnlyCollection<string> except){Ask("keys");return OtherKey||Keys.Except(except).Any();}
        int IKeyboardPort.Send(IReadOnlyList<KeyEvent> events)
        {
            Log.Add(string.Join(',',events.Select(x=>(x.Down?"+":"-")+x.Key[4..])));OnSend?.Invoke(events[0].Down?"+keys":"-keys");
            if(!events[0].Down&&FailRelease)return 0;
            var taken=events.Take(events[0].Down?Accept:AcceptUp).ToArray();
            foreach(var x in taken)if(x.Down)Keys.Add(x.Key);else Keys.Remove(x.Key);
            if(taken.Length==3&&events[0].Down&&Answers)Toggle(28);
            return taken.Length;
        }
        GameReading IGamePort.Read(){Ask("game");return Elite;}
        public Func<bool>? FocusNow;
        bool IGamePort.IsFocused(){Ask("focus");return FocusNow?.Invoke()??Focus;}
        ShipReport IShipPort.Read(){Ask("ship");var read=new ShipReport(Sequence,Clock.GetUtcNow().AddSeconds(-Age),Session,SessionOpen,Flags,(Flags>>24&1)==1,GuiFocus,Good,Saved);AfterShip?.Invoke();return read;}
        /// <summary>When the last report was saved. Null, as from a file without a usable time, unless Saves is set.</summary>
        public DateTimeOffset? Saved;public bool Saves;public double AnswerAfter;public int KeyAsks;
        IReadOnlyList<string> IMapperPort.Running(){Ask("mappers");return Mapped;}
        public void AllUp(string what=""){Is(Buttons.Count+Keys.Count,0,"still down "+what);}
    }
    sealed class Counting(Action called) : IKeyboardPort
    {
        public bool AnyKeyHeld(IReadOnlyCollection<string> except)=>false;
        public int Send(IReadOnlyList<KeyEvent> events){called();return events.Count;}
    }
    const string chordDown="+LeftControl,+LeftShift,+F5",chordUp="-F5,-LeftShift,-LeftControl";

    static void Flight(Action<string,Action> test)
    {
        test("Cockpit flight: one flip is one press of 50 ms, by button or by keys, and none when the ship agrees",()=>
        {
            var c=new Cockpit().Start();
            c.Flip("COWL");Is(c.Sent,"+1");c.Clock.Advance(40);Is(c.Sent,"");c.Clock.Advance(20);Is(c.Sent,"-1");c.Clock.Advance(8000);Is(c.Sent,"","no repeat");Is(c.Now.Controls["COWL"].Ship,true);Is(c.Last("COWL"),"Aligned");
            c.Flip("PITOT_HEAT");Is(c.Sent,chordDown);c.Clock.Advance(60);Is(c.Sent,chordUp);c.Flip("COWL");c.Clock.Advance(100);Is(c.Sent,"+1 -1");
            c.Clock.Advance(1000);c.Toggle(9);c.Clock.Advance(200);Is(c.Sent,"","a change in the ship");c.Flip("COWL");Is(c.Sent,"");Is(c.Last("COWL"),"Aligned");c.AllUp();
            c.Flip("BAT","COWL");c.Clock.Advance(100);Is(c.Sent,"+2 +1 -1 -2".Replace("-1 -2","-2 -1"),"two switches in one report");Is(c.Now.LastMoved,"COWL");
        });
        test("Cockpit flight: hold presses while the switch is on",()=>
        {
            var c=new Cockpit().Start();c.Flip("LANDING");c.Clock.Advance(4000);Is(c.Sent,"+3");c.Flip("LANDING");Is(c.Sent,"-3");c.AllUp();
        });
        test("Cockpit flight: a stop gate that closes blocks the press and needs Use again",()=>
        {
            var closers=new Dictionary<Gate,(Action<Cockpit> Close,Action<Cockpit> Open,StopCause Cause)>
            {
                [Gate.Panel]=(c=>c.Panels=2,c=>c.Panels=1,StopCause.PanelLost),[Gate.Mappers]=(c=>c.Mapped=["JoyToKey"],c=>c.Mapped=[],StopCause.MapperStarted),
                [Gate.Bindings]=(c=>c.Bindings=c.Bindings with{State=ReadState.Ambiguous},c=>c.Bindings=c.Bindings with{State=ReadState.Ready},StopCause.BindingsChanged),
                [Gate.Joystick]=(c=>c.Owned=false,c=>c.Owned=true,StopCause.JoystickLost),[Gate.Game]=(c=>c.Elite=c.Elite with{Expected=false},c=>c.Elite=c.Elite with{Expected=true},StopCause.GameClosed)
            };
            foreach(var (gate,(close,open,cause)) in closers)
            {
                var c=new Cockpit().Start();close(c);c.Flip("COWL");Is(c.Sent,"",gate.ToString());Is(c.Now.State,FlightState.Stopped);Is(c.Now.Cause,cause);True(c.Now.StoppedAt!=null&&!c.Now.Ready);Is(c.OpenJoysticks+c.OpenPanels,0);
                open(c);c.Clock.Advance(3000);c.Flip("COWL");Is(c.Sent,"");Is(c.Now.State,FlightState.Stopped);c.Start();Is(c.Now.Cause,StopCause.None);True(c.Now.StoppedAt==null);c.Flip("COWL");Is(c.Sent,"+1");
            }
        });
        test("Cockpit flight: each stop gate on its own keeps a flight from starting",()=>
        {
            void Never(Gate gate,Action<Cockpit> close,string closed)
            {
                var c=new Cockpit();close(c);c.Flight.Use(c.Applied);if(gate!=Gate.FirstReport)c.Report();c.Clock.Advance(1100);
                Is(c.Closed,closed,gate.ToString());Is(c.Now.State,FlightState.Starting);True(!c.Now.Ready);if(gate!=Gate.FirstReport)c.Flip("COWL","PITOT_HEAT","BAT","LANDING");c.Clock.Advance(500);Is(c.Sent,"",gate.ToString());
            }
            Never(Gate.Panel,c=>c.Panels=2,"Panel FirstReport");Never(Gate.Panel,c=>c.Panels=0,"Panel FirstReport");Never(Gate.FirstReport,_=>{},"FirstReport");Never(Gate.Mappers,c=>c.Mapped=["SPAD.neXt"],"Mappers:SPAD.neXt");
            Never(Gate.Bindings,c=>c.Bindings=c.Bindings with{State=ReadState.Unreadable},"Bindings Routes:"+heat+" Confirmed:"+heat);
            Never(Gate.Routes,c=>{c.Bindings=c.Bindings with{Fingerprint="other",Actions=[..c.Bindings.Actions.Select(x=>x.Id==scoop?x with{Secondary=x.Primary}:x)]};c.ConfirmAll();},"Routes:"+scoop);
            Never(Gate.Routes,c=>{c.Bindings=c.Bindings with{Fingerprint="other",Actions=[..c.Bindings.Actions.Select(x=>x.Id==gear?x with{Secondary=Find(c.Bindings,scoop).Secondary}:x)]};c.ConfirmAll();},"Routes:"+scoop);
            Never(Gate.Confirmed,c=>c.Bindings=c.Bindings with{Fingerprint="other"},"Confirmed:"+heat);
            foreach(var state in Enum.GetValues<VJoyState>().Where(x=>x!=VJoyState.Ready))Never(Gate.Joystick,c=>c.VJoy=vjoy with{State=state},"Joystick");
            Never(Gate.Joystick,c=>c.VJoy=vjoy with{Buttons=1},"Joystick");Never(Gate.Joystick,c=>c.VJoy=vjoy with{Device=2},"Joystick");Never(Gate.Joystick,c=>c.Buttons.Add(9),"Joystick");Never(Gate.Joystick,c=>c.Owned=false,"Joystick");
            Never(Gate.Game,c=>c.Elite=new(false,false,0,c.Elite.StartedAt),"Game");Never(Gate.Game,c=>c.Elite=c.Elite with{Expected=false},"Game:EliteDangerous64");
        });
        test("Cockpit flight: a pause gate drops the flip, never replays it, and the next flip works",()=>
        {
            foreach(var (gate,close,open) in new (Gate,Action<Cockpit>,Action<Cockpit>)[]
            {
                (Gate.Focus,c=>c.Focus=false,c=>c.Focus=true),(Gate.Session,c=>c.GuiFocus=6,c=>c.GuiFocus=0),(Gate.Session,c=>c.GuiFocus=null,c=>c.GuiFocus=0),(Gate.Session,c=>c.Flags^=1L<<24,c=>c.Flags^=1L<<24),
                (Gate.Session,c=>c.Session=c.Elite.StartedAt!.Value.AddSeconds(-3),c=>c.Session=c.Elite.StartedAt!.Value.AddMinutes(5)),(Gate.Ship,c=>c.Age=15.2,c=>c.Age=0),(Gate.Ship,c=>c.Age=-0.5,c=>c.Age=0),(Gate.Ship,c=>c.Age=400,c=>c.Age=0),
                (Gate.Keys,c=>c.OtherKey=true,c=>c.OtherKey=false)
            })
            {
                var c=new Cockpit().Start();var control=gate==Gate.Keys?"PITOT_HEAT":"COWL";var down=gate==Gate.Keys?chordDown:"+1";
                close(c);c.Flip(control);Is(c.Sent,"",gate.ToString());Is(c.Now.State,FlightState.On);Is(c.Closed,gate.ToString());c.Clock.Advance(1000);
                open(c);c.Clock.Advance(3000);Is(c.Sent,"","replayed after "+gate);Is(c.Closed,"");
                c.Flip(control);Is(c.Sent,"","ship already agrees");c.Flip(control);Is(c.Sent,down);
            }
            var closed=new Cockpit().Start();closed.SessionOpen=false;closed.Flip("COWL");Is(closed.Sent,"");Is(closed.Closed,"Session Ship");Is(closed.Now.State,FlightState.On);
        });
        test("Cockpit flight: a held key pauses keyboard routes only, and stale is told from unknown",()=>
        {
            var c=new Cockpit().Start();c.OtherKey=true;c.Flip("COWL");Is(c.Sent,"+1");c.Flip("PITOT_HEAT");Is(c.Sent,"");Is(c.Last("PITOT_HEAT"),"Blocked");
            c=new Cockpit().Start();c.Age=20;c.Flip("COWL");Is(c.Last("COWL"),"Stale");True(c.Now.Controls["COWL"] is{Ship:null,ShipReason:HeldReason.Stale});Is(c.Now.Controls["BAT"].ShipReason,HeldReason.Unknown);
            c.Age=0;c.Flags^=1L<<24;c.Clock.Advance(200);Is(c.Now.Controls["COWL"].ShipReason,HeldReason.Unknown);
        });
        test("Cockpit flight: focus must be steady for 500 ms and is checked again right before the press",()=>
        {
            var c=new Cockpit().Start();c.Focus=false;c.Clock.Advance(20);c.Focus=true;c.Clock.Advance(480);Is(c.Closed,"Focus");c.Flip("COWL");Is(c.Sent,"");c.Clock.Advance(20);Is(c.Closed,"");
            // Focus goes away between the gate check and the output.
            var asked=0;c.FocusNow=()=>++asked<3;c.Flip("BAT");Is(c.Sent,"");Is(asked,3);Is(c.Now.State,FlightState.On);Is(c.Last("BAT"),"Blocked");c.FocusNow=null;c.Clock.Advance(1000);Is(c.Sent,"");c.Flip("BAT");Is(c.Sent,"+2");
        });
        test("Cockpit flight: starting, reconnecting, resuming and changing profile send nothing",()=>
        {
            var c=new Cockpit();foreach(var x in new[]{"COWL","BAT","PITOT_HEAT","LANDING"})c.Set(x,Position.On);c.Start();c.Clock.Advance(2000);Is(c.Sent,"","started with switches up");
            c.PanelLost=true;c.Flip("BAT");Is(c.Now.Cause,StopCause.PanelLost);Is(c.Sent,"");c.Start();Is(c.Sent,"","reconnected");
            c.Set("BAT",Position.On);c.Report();c.Clock.Jump(60);c.Clock.Advance(10);Is(c.Now.Cause,StopCause.Suspended);Is(c.Sent,"","woke up");c.Clock.Advance(1000);Is(c.Now.State,FlightState.Stopped);c.Start();
            foreach(var set in new[]{-0.02,0.02,-0.4,0.4}){c.Clock.Set(set);c.Clock.Advance(100);Is(c.Closed,"","time sync");}
            var other=c.Store.Create("pz55","B").Id;c.Store.Save(other,1,Change(("COWL",Joy(heat,PressMode.EveryFlip))));c.Store.Apply(other,2);c.Flip("COWL");Is(c.Sent,"");Is(c.Now.Cause,StopCause.ProfileChanged);c.Start();c.Flip("COWL");Is(c.Sent,"+2","the new profile");
        });
        test("Cockpit flight: Use over a running flight releases first and starts from a new baseline",()=>
        {
            var c=new Cockpit().Start();c.Flip("LANDING");Is(c.Sent,"+3");c.Flight.Use(c.Applied);Is(c.Sent,"-3");Is(c.Now.State,FlightState.Starting);Is(c.OpenPanels,1);c.Report();c.Clock.Advance(1000);Is(c.Now.State,FlightState.On);Is(c.Sent,"");c.Flip("LANDING");Is(c.Sent,"");c.Flip("LANDING");Is(c.Sent,"+3");
        });
        test("Cockpit flight: changed bindings, a restarted game and a lost confirmation stop it",()=>
        {
            var c=new Cockpit().Start();c.Bindings=c.Bindings with{Fingerprint="new"};c.ConfirmAll();c.Flip("COWL");Is(c.Sent,"");Is(c.Now.Cause,StopCause.BindingsChanged,"even when the new ones fit");
            c=new Cockpit().Start();c.Elite=c.Elite with{ProcessId=8};c.Clock.Advance(1100);Is(c.Now.Cause,StopCause.GameClosed);
            c=new Cockpit().Start();c.Buttons.Add(9);c.Clock.Advance(10);Is(c.Now.Cause,StopCause.JoystickLost,"a button we did not press");
            c=new Cockpit().Start();c.Store.ClearApplied("pz55");c.Clock.Advance(1100);Is(c.Now.Cause,StopCause.ProfileChanged);
        });
        test("Cockpit flight: no answer times out once, and a flip then needs a newer report",()=>
        {
            var c=new Cockpit{Answers=false}.Start();c.Flip("COWL");Is(c.Sent,"+1");c.Clock.Advance(100);Is(c.Sent,"-1");True(c.Now.Controls["COWL"].Waiting);c.Flip("COWL");Is(c.Last("COWL"),"Waiting");
            c.Clock.Advance(5000);Is(c.Last("COWL"),"TimedOut");True(!c.Now.Controls["COWL"].Waiting);c.Flip("COWL");Is(c.Sent,"");Is(c.Last("COWL"),"TimedOut");c.Sequence++;c.Flip("COWL");c.Flip("COWL");Is(c.Sent,"+1");
            c.Focus=false;c.Clock.Advance(100);True(!c.Now.Controls["COWL"].Waiting,"a pause ends the wait");c.Focus=true;c.Clock.Advance(600);c.Flip("COWL");Is(c.Last("COWL"),"Stale","the ship may still act on the old press");
        });
        test("Cockpit flight: everything is released after a loss, a failure or a pause between down and up",()=>
        {
            foreach(var (what,break_,cause) in new (string,Action<Cockpit>,StopCause)[]
            {
                ("lost panel",c=>c.PanelLost=true,StopCause.PanelLost),("game closed",c=>{c.Elite=new(false,false,0,null);c.Clock.Advance(1000);},StopCause.GameClosed),
                ("a port that throws",c=>{c.Throwing=x=>x=="mappers";c.Clock.Advance(1000);},StopCause.Failed),("bindings that throw",c=>{c.Throwing=x=>x=="bindings";c.Clock.Advance(1000);},StopCause.Failed),
                ("stop",c=>c.Flight.Stop(),StopCause.User),("closing",c=>c.Flight.Dispose(),StopCause.Closing)
            })
            {
                var c=new Cockpit().Start();c.Flip("LANDING","COWL");c.Flip("PITOT_HEAT");True(c.Buttons.Count==2&&c.Keys.Count==3,what);break_(c);c.Clock.Advance(10);c.AllUp(what);Is(c.Now.State,FlightState.Stopped,what);Is(c.Now.Cause,cause,what);Is(c.OpenJoysticks+c.OpenPanels,0,what);c.Sent.ToString();c.Clock.Advance(3000);Is(c.Sent,"");
            }
            foreach(var pause in new Action<Cockpit>[]{c=>c.Focus=false,c=>c.GuiFocus=2,c=>c.Age=60,c=>c.Throwing=x=>x=="focus",c=>c.Throwing=x=>x=="ship"})
            {
                var c=new Cockpit().Start();c.Flip("LANDING","COWL");pause(c);c.Clock.Advance(110);c.AllUp("pause");Is(c.Now.State,FlightState.On);
            }
        });
        test("Cockpit flight: an exception between down and up, and a refused press, release and stop",()=>
        {
            foreach(var (control,sent) in new[]{("COWL","+1"),("PITOT_HEAT","+keys")})
            {
                var c=new Cockpit().Start();c.OnSend=x=>{if(x==sent)throw new InvalidOperationException();};c.Flip(control);c.AllUp(control);Is(c.Now.Cause,StopCause.OutputFailed);Is(c.OpenJoysticks,0);Is(c.Now.State,FlightState.Stopped);True(c.Sent.Contains(control=="COWL"?"-1":"-F5"),"a press that may have landed is released");
            }
            var refused=new Cockpit{FailSet=true}.Start();refused.Flip("COWL");Is(refused.Sent,"+1 -1");Is(refused.Now.Cause,StopCause.OutputFailed);
        });
        test("Cockpit flight: a partial key press releases only what went down",()=>
        {
            foreach(var (accepted,released) in new[]{(0,""),(1," -LeftControl"),(2," -LeftShift,-LeftControl")})
            {
                var c=new Cockpit{Accept=accepted}.Start();c.Flip("PITOT_HEAT");Is(c.Sent,chordDown+released);c.AllUp();Is(c.Now.Cause,StopCause.OutputFailed);
            }
        });
        test("Cockpit flight: a failed release is reported whatever ended the flight",()=>
        {
            foreach(var (control,held,up) in new[]{("COWL","JOY 1","-1"),("PITOT_HEAT","Ctrl Shift F5",chordUp)})foreach(var end in new Action<Cockpit>[]{c=>c.Clock.Advance(100),c=>c.Flight.Stop(),c=>c.Focus=false,c=>c.PanelLost=true,c=>c.Flight.Dispose()})
            {
                var c=new Cockpit().Start();c.Flip(control);c.FailRelease=true;end(c);c.Clock.Advance(100);
                Is(c.Now.State,FlightState.Stopping);Is(c.Now.Cause,StopCause.OutputFailed);Is(string.Join(' ',c.Now.Held),held);True(!c.Now.Ready&&c.Buttons.Count+c.Keys.Count>0);
                c.Flight.Use(c.Applied);c.Flight.Watch("pz55");c.Report();c.Clock.Advance(500);c.Flip("BAT");Is(c.Now.State,FlightState.Stopping,"nothing starts while something may be down");True(c.Sent.Split(' ').Skip(1).All(x=>x[0]=='-'),"only up events");
                c.FailRelease=false;c.Clock.Advance(1100);Is(c.Sent,up,"tried again in the background");c.AllUp();Is(c.Now.State,FlightState.Stopped);Is(c.Now.Held.Count,0);Is(c.OpenJoysticks,0);
            }
        });
        test("Cockpit flight: Stop again releases what was refused before, also half of a chord",()=>
        {
            var c=new Cockpit().Start();c.Flip("PITOT_HEAT");c.FailRelease=true;c.Flight.Stop();Is(string.Join(' ',c.Now.Held),"Ctrl Shift F5");_=c.Sent;c.FailRelease=false;c.Flight.Stop();Is(c.Sent,chordUp);c.AllUp();Is(c.Now.State,FlightState.Stopped);
            c=new Cockpit().Start();c.Flip("PITOT_HEAT");_=c.Sent;c.AcceptUp=1;c.Flight.Stop();Is(c.Sent,chordUp+" -LeftShift,-LeftControl","each try sends what is left");Is(string.Join(' ',c.Now.Held),"Ctrl");c.Flight.Stop();Is(c.Sent,"-LeftControl");c.AllUp();Is(c.Now.State,FlightState.Stopped);
            c.Start();c.Flip("COWL");Is(c.Sent,"+1","a new flight after everything is up");
        });
        test("Cockpit flight: a lost joystick stays named until its button is seen up or the device is gone",()=>
        {
            foreach(var clears in new Action<Cockpit>[]{c=>c.Buttons.Clear(),c=>c.VJoy=new(VJoyState.NoDevice,0,0),c=>c.VJoy=new(VJoyState.NotInstalled,0,0)})
            {
                var c=new Cockpit().Start();c.Flip("LANDING");c.Clock.Advance(1000);c.Owned=false;c.Clock.Advance(100);Is(c.Now.State,FlightState.Stopping);Is(c.Now.Cause,StopCause.OutputFailed);Is(c.Now.Held.Single(),"JOY 3");
                c.Flight.Stop();Is(c.Now.State,FlightState.Stopping);clears(c);c.Clock.Advance(20);Is(c.Now.State,FlightState.Stopped);
            }
            var late=new Cockpit().Start();late.Flip("COWL");late.Late=true;late.FailRelease=true;late.Clock.Advance(60);Is(late.Now.Held.Single(),"JOY 1","Windows has not shown the press yet, so an empty answer proves nothing");late.Clock.Advance(300);Is(late.Now.State,FlightState.Stopped);
            var blind=new Cockpit().Start();blind.Flip("LANDING");blind.Clock.Advance(1000);blind.Unreadable=true;blind.Clock.Advance(2000);Is(blind.Now.State,FlightState.Stopping,"accepted, but nobody can see it");blind.Unreadable=false;blind.Clock.Advance(20);Is(blind.Now.State,FlightState.Stopped);
        });
        test("Cockpit flight: Stop from another thread releases, and a driver that hangs cannot hold it for long",()=>
        {
            var c=new Cockpit().Start();c.Flip("LANDING","COWL");True(Task.Run(()=>c.Flight.Stop()).Wait(2000));c.AllUp();Is(c.Now.Cause,StopCause.User);
            c=new Cockpit().Start();using var inside=new ManualResetEventSlim();using var go=new ManualResetEventSlim();c.OnSend=x=>{if(x=="+1"){inside.Set();go.Wait(10_000);}};
            var flip=Task.Run(()=>c.Flip("COWL"));True(inside.Wait(5000));var watch=System.Diagnostics.Stopwatch.StartNew();c.Flight.Stop();True(watch.ElapsedMilliseconds<1500,"took "+watch.ElapsedMilliseconds);Is(c.Now.State,FlightState.Stopping,"release not confirmed");
            Is(string.Join(' ',c.Now.Held),"JOY 1");go.Set();True(flip.Wait(5000));True(SpinWait.SpinUntil(()=>c.Now.State==FlightState.Stopped,5000));c.AllUp("after the driver came back");Is(c.Now.Cause,StopCause.User);
        });
        test("Cockpit flight: a focus answer that comes after Stop cannot press",()=>
        {
            foreach(var control in new[]{"BAT","PITOT_HEAT"})
            {
                using var asked=new ManualResetEventSlim();using var answer=new ManualResetEventSlim();var c=new Cockpit().Start();var reads=0;
                c.FocusNow=()=>{if(Interlocked.Increment(ref reads)==3){asked.Set();answer.Wait(10_000);}return true;};
                var flip=Task.Run(()=>c.Flip(control));True(asked.Wait(5000));var watch=System.Diagnostics.Stopwatch.StartNew();c.Flight.Stop();True(watch.ElapsedMilliseconds<1000,"took "+watch.ElapsedMilliseconds);
                Is(c.Now.State,FlightState.Stopping);answer.Set();True(flip.Wait(5000));True(SpinWait.SpinUntil(()=>c.Now.State==FlightState.Stopped,5000));Is(c.Sent,"",control);
                c.FocusNow=null;c.Start();if(control!="BAT")c.Flip(control);c.Flip(control);True(c.Sent.StartsWith('+'),"the next flight presses");
            }
        });
        test("Cockpit flight: Stop wins at every point before the press is submitted",()=>
        {
            // Holds the flight at each clock read and port call after the last focus answer, one at a time.
            foreach(var control in new[]{"BAT","PITOT_HEAT","LANDING"})
            {
                var points=0;for(var point=1;point<=20;point++)
                {
                    using var there=new ManualResetEventSlim();using var go=new ManualResetEventSlim();var c=new Cockpit().Start();var focus=0;var reads=0;var sent=false;var flight=0;
                    void Reached(){if(focus<3||sent||Environment.CurrentManagedThreadId!=flight||Interlocked.Increment(ref reads)!=point)return;there.Set();go.Wait(10_000);}
                    c.FocusNow=()=>{focus++;return true;};c.OnSend=_=>sent=true;c.Clock.OnRead=Reached;c.Throwing=_=>{Reached();return false;};
                    var flip=Task.Run(()=>{flight=Environment.CurrentManagedThreadId;c.Flip(control);});
                    if(!there.Wait(300)&&flip.IsCompleted)break;
                    if(!there.IsSet)True(there.Wait(5000)||flip.Wait(0),"stuck");if(!there.IsSet)break;
                    points++;c.Flight.Stop();Is(c.Sent,"",$"{control} at {point}, before Stop returned");True(c.Now.State is FlightState.Stopping);Is(c.Now.Held.Count,0,"a press that was never sent is not held");
                    go.Set();True(flip.Wait(5000));True(SpinWait.SpinUntil(()=>c.Now.State==FlightState.Stopped,5000));Is(c.Sent,"",$"{control} at {point}, after Stop returned");c.AllUp();
                }
                True(points>0,"no point was reached for "+control);
            }
        });
        test("Cockpit flight: of a press and a Stop at the same moment exactly one comes first",()=>
        {
            // Two threads meet as closely as they can. After Stop, a press is sent already, submitted, or never.
            var calls=0;var keyboard=new Counting(()=>Interlocked.Increment(ref calls));var route=new FlightRoute(null,new("Key_F5",[]));
            const int rounds=60_000;using var meet=new Barrier(2);var permission=new PressPermission();var output=new FlightOutput(keyboard,CockpitPorts.None.Joystick,TimeProvider.System);var ready=output.Prepare("a",route)!;var ways=new int[3];var wrong=0;
            var press=new Thread(()=>{for(var i=0;i<rounds;i++){meet.SignalAndWait();for(var spin=i%40;spin>0;spin--)Thread.SpinWait(1);output.Submit(ready,permission,0);meet.SignalAndWait();}});press.Start();
            for(var i=0;i<rounds;i++)
            {
                calls=0;permission=new();output=new(keyboard,CockpitPorts.None.Joystick,TimeProvider.System);ready=output.Prepare("a",route)!;meet.SignalAndWait();
                for(var spin=i/40%40;spin>0;spin--)Thread.SpinWait(1);
                permission.Stop();var submitted=permission.Submitted;var sent=Volatile.Read(ref calls);meet.SignalAndWait();
                if(submitted)ways[1]++;else if(sent==1)ways[0]++;else{ways[2]++;if(calls!=0)wrong++;}
            }
            press.Join();Is(wrong,0,"sent after Stop had won");True(ways[0]>0&&ways[2]>0,"both sides won some rounds: "+string.Join(' ',ways));
        });
        test("Cockpit flight: a report that expires during the last focus answer pauses and drops the flip",()=>
        {
            foreach(var (control,again) in new[]{("BAT","+2"),("PITOT_HEAT",chordDown)})
            {
                var c=new Cockpit().Start();c.Flip("LANDING");_=c.Sent;c.Age=14.99;var reads=0;c.FocusNow=()=>{if(++reads==3)c.Clock.Jump(0.02);return true;};c.Flip(control);
                Is(c.Sent,"-3","only what was down goes up");Is(c.Now.State,FlightState.On);True(c.Closed.Contains("Ship"));c.FocusNow=null;c.Age=0;c.Clock.Advance(600);Is(c.Sent,"","not replayed");
                c.Flip(control);if(control!="BAT")c.Flip(control);Is(c.Sent,again,"a fresh one works");
            }
            // The same for the flip itself: half a second passes while Windows answers.
            var old=new Cockpit().Start();var asked=0;old.FocusNow=()=>{if(++asked==3)old.Clock.Jump(0.6);return true;};old.Flip("BAT");Is(old.Sent,"");Is(old.Now.State,FlightState.On);old.FocusNow=null;old.Flip("BAT");Is(old.Sent,"+2");
        });
        test("Cockpit flight: setting the time of day pauses until the ship reports again, and replays nothing",()=>
        {
            foreach(var set in new[]{-0.6,0.6,-4,4,-3600,3600.0})
            {
                var c=new Cockpit{Saves=true}.Start();c.Flip("LANDING");_=c.Sent;c.Clock.Set(set);c.Clock.Advance(20);Is(c.Now.State,FlightState.On,"a pause, not a stop: "+set);True(c.Closed.Contains("Ship"));Is(c.Sent,"-3");c.Flip("BAT");c.Clock.Advance(1000);Is(c.Sent,"");
                c.Session=c.Clock.GetUtcNow().AddMinutes(-5);c.Elite=c.Elite with{StartedAt=c.Clock.GetUtcNow().AddMinutes(-10)};c.Sequence++;c.Clock.Advance(1200);Is(c.Closed,"","a new report settles it: "+set);Is(c.Sent,"");c.Flip("BAT");Is(c.Sent,"+2");
                // A press that waits for its answer cannot be judged any more.
                c=new Cockpit{Saves=true,Answers=false}.Start();c.Flip("COWL");c.Clock.Advance(100);_=c.Sent;c.Clock.Set(set);c.Toggle(9);c.Clock.Advance(20);Is(c.Last("COWL"),"Unknown");True(!c.Now.Controls["COWL"].Waiting);c.Clock.Advance(6000);Is(c.Last("COWL"),"Unknown","neither aligned nor timed out: "+set);Is(c.Sent,"");
                c.Session=c.Clock.GetUtcNow().AddMinutes(-5);c.Elite=c.Elite with{StartedAt=c.Clock.GetUtcNow().AddMinutes(-10)};c.Sequence++;c.Saved=c.Clock.GetUtcNow();c.Clock.Advance(1200);Is(c.Closed,"");c.Flip("COWL");Is(c.Last("COWL"),"Press","a later report counts again: "+set);
            }
        });
        test("Cockpit flight: moves queued during a pause stay dropped when the time of day is set at its end",()=>
        {
            foreach(var set in new[]{-0.2,0.2,-0.45,-2,2.0})
            {
                var c=new Cockpit().Start();c.GuiFocus=2;c.Clock.Advance(100);True(c.Closed.Contains("Session"));c.Clock.Advance(99);foreach(var to in new[]{Position.On,Position.Off}){c.Set("BAT",to);c.Report();}
                c.GuiFocus=0;var done=false;c.Throwing=x=>{if(x=="ship"&&!done){done=true;c.Clock.Set(set);c.Sequence++;}return false;};c.Clock.Advance(1);True(done);c.Clock.Advance(1000);Is(c.Sent,"",set+" s");c.Sequence++;c.Clock.Advance(200);Is(c.Closed,"");c.Flip("BAT");Is(c.Sent,"+2","a fresh flip");
            }
        });
        test("Cockpit flight: setting the time of day changes none of the app's own periods",()=>
        {
            foreach(var set in new[]{-0.45,0.45})
            {
                // A second old, so that it does not look like a report from the future when the time goes back.
                var c=new Cockpit{Age=1}.Start();c.Flip("BAT");c.Clock.Set(set);c.Clock.Advance(40);Is(c.Sent,"+2");c.Clock.Advance(20);Is(c.Sent,"-2","still 50 ms");
                c=new Cockpit{Age=1}.Start();c.Focus=false;c.Clock.Advance(20);c.Focus=true;c.Clock.Advance(10);c.Clock.Set(set);c.Clock.Advance(470);Is(c.Closed,"Focus","still 500 ms");c.Clock.Advance(30);Is(c.Closed,"");
                c=new Cockpit{Age=1,Answers=false}.Start();c.Flip("COWL");c.Clock.Set(set);c.Clock.Advance(4900);True(c.Now.Controls["COWL"].Waiting,"still five seconds");c.Clock.Advance(110);Is(c.Last("COWL"),"TimedOut");
                c=new Cockpit(("BAT",new("UseShieldCell",PressMode.EveryFlip,RouteKind.Keyboard,new("Key_H",[])))){Age=1}.Start();c.Flip("BAT");c.Clock.Advance(60);c.Clock.Set(set);_=c.Sent;c.Flip("BAT");Is(c.Sent,"","keys still settle for 250 ms");c.Clock.Advance(250);c.Flip("BAT");Is(c.Sent,"+H");
            }
        });
        test("Cockpit flight: held keys and focus are true together in one short look, or there is no press",()=>
        {
            // What happens during which answer of the last look, how long that answer takes, and whether a press may follow.
            void Look(string what,string during,Action<Cockpit> happens,double takes,string sent,string control="PITOT_HEAT")
            {
                var c=new Cockpit().Start();var focus=0;var done=false;
                void During(string port){if(port!=during||focus<(during=="focus"?3:2)||done)return;done=true;c.Clock.Jump(takes);happens(c);}
                c.FocusNow=()=>{focus++;During("focus");return c.Focus;};c.Throwing=x=>{if(x=="keys"&&focus>=2&&++c.KeyAsks>1)During("keys");return false;};
                c.Flip(control);True(done,what+": did not happen");Is(c.Sent,sent,what);Is(c.Now.State,FlightState.On);
                if(sent.Length>0)return;
                c.FocusNow=null;c.Throwing=null;c.Focus=true;c.Keys.Clear();c.Clock.Advance(1000);Is(c.Sent,"",what+": replayed");c.Flip(control);if(control!="BAT")c.Flip(control);Is(c.Sent,control=="BAT"?"+2":chordDown,what+": a fresh flip");
            }
            Look("focus lost during a slow key answer","keys",c=>c.Focus=false,0.15,"");Look("focus lost during a quick key answer","keys",c=>c.Focus=false,0,"");
            Look("key pressed during a slow focus answer","focus",c=>c.Keys.Add("Key_LeftAlt"),0.05,"");Look("focus lost during its own answer","focus",c=>c.Focus=false,0,"");
            Look("one slow key answer, then all well","keys",_=>{},0.1,chordDown);Look("one slow focus answer, then all well","focus",_=>{},0.1,chordDown);Look("a slow focus answer, then all well","focus",_=>{},0.1,"+2","BAT");Look("key pressed, joystick route","focus",c=>c.Keys.Add("Key_LeftAlt"),0.05,"+2","BAT");
            foreach(var port in new[]{"keys","focus"})
            {
                // Never quick enough: three tries, then the flip is dropped.
                var c=new Cockpit().Start();var focus=0;c.FocusNow=()=>{if(++focus>2&&port=="focus")c.Clock.Jump(0.03);return true;};c.Throwing=x=>{if(x=="keys"&&focus>=2&&port=="keys")c.Clock.Jump(0.03);return false;};c.Flip("PITOT_HEAT");Is(c.Sent,"",port);Is(focus,5,"two before and three last looks");Is(c.Last("PITOT_HEAT"),"Blocked");
            }
            var old=new Cockpit().Start();var asked=0;old.FocusNow=()=>{if(++asked>2)old.Clock.Jump(0.26);return true;};old.Flip("BAT");Is(old.Sent,"");Is(asked,4,"the flip is too old for a third look");
            old=new Cockpit().Start();asked=0;old.FocusNow=()=>{if(++asked==3)old.Clock.Jump(0.022);return true;};old.Set("BAT",Position.On);old.Report(ago:485);old.Clock.Advance(10);Is(old.Sent,"","it passed half a second inside a quick look");Is(asked,3);
        });
        test("Cockpit flight: what the ship says after the flip was weighed still stops the press",()=>
        {
            // The second focus answer comes after the ship was read for this flip, and before the last look.
            void After(string what,string control,Action<Cockpit> happens,string sent="")
            {
                var c=new Cockpit{Answers=false}.Start();var asked=0;c.FocusNow=()=>{if(++asked==2)happens(c);return true;};c.Flip(control);True(asked>=2,what);Is(c.Sent,sent,what+", "+control);Is(c.Now.State,FlightState.On);
                if(sent=="")Is(c.Last(control),"Blocked",what);
            }
            foreach(var control in new[]{"COWL","BAT","PITOT_HEAT","LANDING"})
            {
                After("a map opens",control,c=>c.GuiFocus=6);After("the pilot leaves the ship",control,c=>c.Flags^=1L<<24);After("the session ends",control,c=>c.SessionOpen=false);After("the report is old",control,c=>c.Age=16);After("the file cannot be read",control,c=>c.Throwing=x=>x=="ship");
            }
            After("the ship already did it","COWL",c=>c.Toggle(9));After("the ship already did it","PITOT_HEAT",c=>c.Toggle(28));After("something else changed","COWL",c=>c.Toggle(28),"+1");After("no state to match","BAT",c=>c.Toggle(9),"+2");
            var again=new Cockpit().Start();var reads=0;again.FocusNow=()=>{if(++reads==2)again.GuiFocus=6;return true;};again.Flip("BAT");again.GuiFocus=0;again.FocusNow=null;again.Clock.Advance(1000);Is(again.Sent,"","not replayed");again.Flip("BAT");Is(again.Sent,"+2","a fresh flip");
        });
        test("Cockpit flight: a driver that hangs shows as stalled after two seconds, names what may be down, and clears by itself",()=>
        {
            void Hang(string what,FlightState state,string held,Func<Cockpit,Action,Action> make,bool starting=false)
            {
                using var there=new ManualResetEventSlim();using var go=new ManualResetEventSlim();var c=new Cockpit();
                if(starting)c.Flight.Use(c.Applied);else{c.Start();c.Flip("LANDING");Is(c.Sent,"+3");}
                var act=make(c,()=>{if(there.IsSet)return;there.Set();go.Wait(10_000);});var events=0;var step=Task.Run(act);True(there.Wait(5000),what);c.Flight.Changed+=()=>events++;
                var before=c.Now;c.Clock.Advance(1900);Is(c.Now,before,what+": slow is not stalled");c.Clock.Advance(350);
                // Read on this thread while the step still holds the lock.
                var now=c.Now;True(now.Stalled&&!now.Ready,what);Is(now.State,state,what);Is(string.Join(' ',now.Held),held,what);Is(events,0,what);
                go.Set();True(step.Wait(5000),what);True(!c.Now.Stalled,what+": it goes on");Is(c.Now.State,state,what);c.Clock.Advance(3000);True(!c.Now.Stalled,what+": and stays so");
            }
            foreach(var port in new[]{"ship","mappers","bindings","panel","vjoy"})Hang(port+" in a look",FlightState.On,"JOY 3",(c,wait)=>{c.Throwing=x=>{if(x==port)wait();return false;};return ()=>c.Clock.Advance(1000);});
            Hang("mappers while starting",FlightState.Starting,"",(c,wait)=>{c.Throwing=x=>{if(x=="mappers")wait();return false;};return ()=>c.Clock.Advance(1000);},true);
            Hang("focus in the last look",FlightState.On,"JOY 3",(c,wait)=>{var asked=0;c.FocusNow=()=>{if(++asked==3)wait();return true;};return ()=>c.Flip("BAT");});
            Hang("a button press",FlightState.On,"JOY 3 JOY 2",(c,wait)=>{c.OnSend=x=>{if(x=="+2")wait();};return ()=>c.Flip("BAT");});
            Hang("a key press",FlightState.On,"JOY 3 Ctrl Shift F5",(c,wait)=>{c.OnSend=x=>{if(x=="+keys")wait();};return ()=>c.Flip("PITOT_HEAT");});
            Hang("a release",FlightState.On,"JOY 3",(c,wait)=>{c.OnSend=x=>{if(x=="-3")wait();};return ()=>c.Flip("LANDING");});
        });
        test("Cockpit flight: a hanging release after Stop stalls too, and sleep or an idle app never does",()=>
        {
            using var go=new ManualResetEventSlim();var c=new Cockpit().Start();c.Flip("LANDING");c.OnSend=x=>{if(x=="-3")go.Wait(10_000);};c.Flight.Stop();Is(c.Now.State,FlightState.Stopping);True(!c.Now.Stalled);
            // The next step waits for its turn on a thread of its own, as in Windows.
            var next=Task.Run(()=>c.Clock.Advance(10));Thread.Sleep(100);c.Clock.Advance(2250);True(c.Now.Stalled);Is(string.Join(' ',c.Now.Held),"JOY 3");go.Set();True(next.Wait(5000));True(SpinWait.SpinUntil(()=>{c.Clock.Advance(10);return c.Now.State==FlightState.Stopped;},5000));True(!c.Now.Stalled);c.Clock.Advance(5000);True(!c.Now.Stalled,"nothing is in use");
            // Asleep between two steps, and in the middle of one.
            c=new Cockpit().Start();c.Clock.Jump(3600);True(!c.Now.Stalled,"just awake");c.Clock.Advance(10);True(!c.Now.Stalled);Is(c.Now.Cause,StopCause.Suspended);
            using var there=new ManualResetEventSlim();using var on=new ManualResetEventSlim();c=new Cockpit().Start();c.Throwing=x=>{if(x=="ship"&&!there.IsSet){there.Set();on.Wait(10_000);}return false;};var step=Task.Run(()=>c.Clock.Advance(200));True(there.Wait(5000));
            c.Clock.Advance(300);c.Clock.Jump(3600);True(!c.Now.Stalled);c.Clock.Advance(1300);True(!c.Now.Stalled,"awake for less than two seconds");c.Clock.Advance(1000);True(c.Now.Stalled);on.Set();True(step.Wait(5000));True(!c.Now.Stalled);
            c=new Cockpit().Start();for(var i=0;i<50;i++){c.Clock.Advance(100);True(!c.Now.Stalled);}
            // In use again after a stop it still works.
            c.Flight.Stop();c.Clock.Advance(3000);c.Start();c.Clock.Advance(3000);True(!c.Now.Stalled&&c.Now.Ready);
        });
        test("Cockpit flight: Use shows Starting before it asks anything, stalls, and a Stop meanwhile is final",()=>
        {
            foreach(var port in new[]{"panel","mappers","bindings","game","vjoy","ship","focus","keys","panel open","panel close"})foreach(var stop in new[]{true,false})
            {
                var what=port+(stop?", stopped":"");using var there=new ManualResetEventSlim();using var go=new ManualResetEventSlim();var c=new Cockpit();
                if(port=="panel close"){c.Flight.Watch("pz55");c.Report();c.Clock.Advance(50);c.PanelLost=true;}
                c.Throwing=x=>{if(x==port&&!there.IsSet){there.Set();go.Wait(10_000);}return false;};var states=new List<FlightState>();c.Flight.Changed+=()=>{lock(states)states.Add(c.Now.State);};
                c.Flight.WindowAnswers();var use=Task.Run(()=>c.Flight.Use(c.Applied));True(there.Wait(5000),what);Is(c.Now.State,FlightState.Starting,what);True(c.Now.Gates.Single(x=>x.Gate==Gate.Window).Ok,what+": the click was an answer");True(!c.Now.Stalled&&!c.Now.Ready,what);lock(states)True(states.Contains(FlightState.Starting),what+": the window was told");
                c.Clock.Advance(2250);True(c.Now is{State:FlightState.Starting,Stalled:true,Ready:false},what);
                if(stop){var watch=System.Diagnostics.Stopwatch.StartNew();c.Flight.Stop();True(watch.ElapsedMilliseconds<1000,what);Is(c.Now.State,FlightState.Stopping,what);Is(c.Now.Held.Count,0);}
                c.Throwing=null;go.Set();True(use.Wait(5000),what);
                if(!stop){c.Report();c.Clock.Advance(1100);Is(c.Now.State,FlightState.On,what+": it goes on");c.Flip("BAT");Is(c.Sent,"+2",what);continue;}
                True(SpinWait.SpinUntil(()=>{c.Clock.Advance(10);return c.Now.State==FlightState.Stopped;},5000),what);Is(c.Now.Cause,StopCause.User);
                c.Report();c.Clock.Advance(3000);foreach(var x in new[]{"BAT","COWL","LANDING","PITOT_HEAT"})c.Flip(x);c.Clock.Advance(1000);
                Is(c.Sent,"",what);Is(c.JoystickOpens,0,what+": never armed");Is(c.PanelOpens,port=="panel open"||port=="panel close"?1:0,what+": nothing opened after Stop");Is(c.OpenPanels,0,what);lock(states)True(!states.Contains(FlightState.On),what);Is(c.Now.State,FlightState.Stopped);
                c.Start();c.Flip("BAT");c.Flip("BAT");True(c.Sent.StartsWith("+2"),what+": a new start works");
            }
        });
        test("Cockpit flight: a Stop in the very step that would have armed the flight takes no joystick",()=>
        {
            using var there=new ManualResetEventSlim();using var go=new ManualResetEventSlim();var c=new Cockpit();c.Flight.Use(c.Applied);c.Report();c.Throwing=x=>{if(x=="focus"&&!there.IsSet){there.Set();go.Wait(10_000);}return false;};
            var step=Task.Run(()=>c.Clock.Advance(10));True(there.Wait(5000));c.Flight.Stop();go.Set();True(step.Wait(5000));True(SpinWait.SpinUntil(()=>{c.Clock.Advance(10);return c.Now.State==FlightState.Stopped;},5000));Is(c.JoystickOpens,0);Is(c.OpenPanels,0);
            c=new Cockpit();c.Flight.Use(c.Applied);c.Report();c.Clock.Advance(10);Is(c.JoystickOpens,1,"without the Stop it is this step");
        });
        test("Cockpit flight: a timer that fires while a step is finishing does not end the steps",()=>
        {
            var c=new Cockpit().Start();var flight=Environment.CurrentManagedThreadId;var busy=false;c.Clock.OnRead=()=>{if(Environment.CurrentManagedThreadId!=flight||busy)return;busy=true;True(Task.Run(()=>c.Clock.Advance(10)).Wait(5000));busy=false;};
            c.Clock.Advance(10);c.Clock.OnRead=null;c.Clock.Advance(1000);Is(c.Sent,"");c.Flip("BAT");Is(c.Sent,"+2");c.Clock.Advance(100);Is(c.Sent,"-2");
        });
        test("Cockpit flight: a Stop while the joystick is being taken gives it back and never arms",()=>
        {
            using var there=new ManualResetEventSlim();using var go=new ManualResetEventSlim();var c=new Cockpit();c.OnOpen=()=>{there.Set();go.Wait(10_000);};var on=false;c.Flight.Changed+=()=>on|=c.Now.State==FlightState.On;c.Flight.Use(c.Applied);c.Report();
            var step=Task.Run(()=>c.Clock.Advance(1100));True(there.Wait(5000));c.Flight.Stop();Is(c.Now.State,FlightState.Stopping);go.Set();True(step.Wait(5000));True(SpinWait.SpinUntil(()=>{c.Clock.Advance(10);return c.Now.State==FlightState.Stopped;},5000));
            Is(c.JoystickOpens,1);Is(c.OpenJoysticks,0);True(!on);c.Flip("BAT");Is(c.Sent,"");
        });
        test("Cockpit flight: a menu that opens while the ship files are being read stops the press, in each of the three looks",()=>
        {
            foreach(var control in new[]{"BAT","PITOT_HEAT","COWL"})for(var opens=1;opens<=3;opens++)
            {
                // Each answer was read before the time passed. Two focus answers come before the last look.
                var c=new Cockpit().Start();var focus=0;var looks=0;c.FocusNow=()=>{focus++;return true;};var at=opens;
                c.AfterShip=()=>{if(focus<2)return;looks++;if(looks>at)return;c.Clock.Jump(0.1);if(looks==at)c.GuiFocus=2;};
                c.Flip(control);Is(c.GuiFocus,2);Is(c.Sent,"",$"{control}, look {opens}");Is(c.Now.State,FlightState.On);Is(c.Last(control),"Blocked");
                c.AfterShip=null;c.GuiFocus=0;c.Clock.Advance(1000);Is(c.Sent,"","not replayed");if(control!="BAT")c.Flip(control);c.Flip(control);True(c.Sent.StartsWith('+'),control+": a fresh flip");
            }
            // One slow answer and nothing wrong: the next look lets it through. Three slow ones do not.
            foreach(var (slow,sent) in new[]{(1,"+2"),(2,"+2"),(3,"")}){var c=new Cockpit().Start();var focus=0;var looks=0;c.FocusNow=()=>{focus++;return true;};c.AfterShip=()=>{if(focus>=2&&++looks<=slow)c.Clock.Jump(0.1);};c.Flip("BAT");Is(c.Sent,sent,slow+" slow");}
        });
        test("Cockpit flight: a window that stops answering pauses, lets go, and a fresh flip works after it answers",()=>
        {
            void Silent(string what,double quiet,int focusAt,double takes,string sent)
            {
                var c=new Cockpit().Start();c.Flip("LANDING");Is(c.Sent,"+3");c.Window=false;c.Flight.WindowAnswers();c.Clock.Advance(quiet);var focus=0;c.FocusNow=()=>{if(++focus==focusAt)c.Clock.Jump(takes);return true;};
                c.Flip("BAT");c.FocusNow=null;c.Clock.Advance(10);Is(c.Sent,sent,what);Is(c.Now.State,FlightState.On,what);if(sent!="-3")return;
                Is(c.Last("BAT"),"Blocked",what);Is(c.Closed,"Window",what);c.AllUp(what);c.Flip("BAT","PITOT_HEAT");c.Clock.Advance(3000);Is(c.Sent,"",what+": still silent");
                c.Window=true;c.Clock.Advance(1000);Is(c.Closed,"",what);Is(c.Sent,"",what+": not replayed");c.Flip("BAT");Is(c.Sent,"+2",what);c.Flip("LANDING");c.Flip("LANDING");True(c.Sent.EndsWith("+3"),what);
            }
            Silent("in time",1900,99,0,"+2");Silent("before the look",2100,99,0,"-3 ".Trim());Silent("between the looks",1900,2,0.15,"-3");Silent("during the last look",1980,3,0.015,"-3");
        });
        test("Cockpit flight: a silence nobody saw, because a step was hanging, still counts as a pause",()=>
        {
            using var there=new ManualResetEventSlim();using var go=new ManualResetEventSlim();var c=new Cockpit().Start();c.Flip("LANDING");Is(c.Sent,"+3");c.Throwing=x=>{if(x=="ship"&&!there.IsSet){there.Set();go.Wait(10_000);}return false;};
            var step=Task.Run(()=>c.Clock.Advance(200));True(there.Wait(5000));c.Window=false;c.Clock.Advance(2300);c.Set("BAT",Position.On);c.Report();c.Clock.Advance(50);c.Window=true;c.Clock.Advance(250);c.Throwing=null;go.Set();True(step.Wait(5000));c.Clock.Advance(30);
            Is(c.Sent,"-3");Is(c.Now.State,FlightState.On);c.Clock.Advance(1000);Is(c.Closed,"");Is(c.Sent,"");c.Flip("BAT");Is(c.Sent,"+2");
        });
        test("Cockpit flight: the half second of focus begins when Windows says so, not when the step began",()=>
        {
            var c=new Cockpit().Start();c.Focus=false;c.Clock.Advance(200);var slow=true;c.AfterShip=()=>{if(!slow)return;slow=false;c.Focus=true;c.Clock.Jump(0.45);};c.Clock.Advance(100);True(!slow);c.AfterShip=null;c.Clock.Advance(100);c.Flip("BAT");Is(c.Sent,"");True(c.Closed.Contains("Focus"));
            c.Clock.Advance(500);Is(c.Closed,"");c.Flip("BAT");Is(c.Sent,"+2");
        });
        test("Cockpit flight: only the window itself answers. A Use that comes late, or without any answer, sends nothing until it does",()=>
        {
            foreach(var answered in new[]{true,false})
            {
                var c=new Cockpit{Window=false};if(answered){c.Flight.WindowAnswers();c.Clock.Advance(2150);}
                c.Flight.Use(c.Applied);c.Report();c.Clock.Advance(1100);Is(c.Now.State,FlightState.On);Is(c.Closed,"Window");True(!c.Now.Ready);
                for(var i=0;i<4;i++)c.Flip("BAT","COWL","PITOT_HEAT","LANDING");c.Clock.Advance(3000);Is(c.Sent,"");Is(c.Last("BAT"),"Blocked");
                // Flipped while it was silent, and read only after it answered.
                c.Set("BAT",Position.On);c.Report();c.Flight.WindowAnswers();c.Clock.Advance(40);Is(c.Closed,"");Is(c.Sent,"","nothing is made up for");c.Flip("BAT");Is(c.Sent,"+2","a fresh flip");
            }
            // The click answers, and the start comes a moment later: the time left is what the click left.
            var late=new Cockpit{Window=false};late.Flight.WindowAnswers();late.Clock.Advance(900);late.Flight.Use(late.Applied);late.Report();late.Clock.Advance(1000);late.Flip("BAT");Is(late.Sent,"+2");late.Clock.Advance(200);Is(late.Sent,"-2");late.Flip("BAT");Is(late.Sent,"");Is(late.Closed,"Window");
            // Right after the PC started, no answer is not an answer at time zero.
            var boot=new ManualTime(0);var early=new CockpitFlight(new(){Clock=boot},late.Store,()=>late.Bindings);early.Use(late.Applied);True(!early.Now.Gates.Single(x=>x.Gate==Gate.Window).Ok);early.WindowAnswers();boot.Advance(20);True(early.Now.Gates.Single(x=>x.Gate==Gate.Window).Ok,"and a first answer is one");early.Dispose();
        });
        test("Cockpit flight: without another answer nothing is pressed after two seconds",()=>
        {
            var c=new Cockpit{Window=false}.Start();c.Flip("BAT");Is(c.Sent,"+2");c.Flip("LANDING");Is(c.Sent,"+3");c.Clock.Advance(1000);Is(c.Sent,"-2 -3","the pulse, then what was held");Is(c.Closed,"Window");True(!c.Now.Ready);
            for(var i=0;i<20;i++)c.Flip("BAT","COWL","PITOT_HEAT","LANDING");c.Clock.Advance(5000);Is(c.Sent,"");Is(c.Now.State,FlightState.On);c.AllUp();c.Flight.Stop();
            // Time set by the pilot is no silence, and watching needs no window.
            c=new Cockpit().Start();c.Clock.Set(-3600);c.Clock.Advance(20);True(!c.Closed.Contains("Window"));c=new Cockpit{Window=false};c.Flight.Watch("pz55");c.Report();c.Clock.Advance(5000);True(c.Now.Ready);
        });
        test("Cockpit flight: the time of the panel count belongs to a count that answered",()=>
        {
            var c=new Cockpit();True(c.Now.PanelsLookedAt==null);c.Throwing=x=>x=="panel";c.Flight.Refresh();True(c.Now.PanelsLookedAt==null,"a failed count");c.Clock.Advance(1000);c.Flight.Refresh();c.Throwing=null;c.Panels=0;var events=0;c.Flight.Changed+=()=>events++;
            var at=c.Clock.GetUtcNow();c.Flight.Refresh();Is(c.Now.PanelsLookedAt,at);Is(c.Now.PanelsFound,0);Is(events,1,"none found, and that is news");c.Panels=1;c.Flight.Refresh();events=0;c.Clock.Advance(5000);Is(c.Now.PanelsLookedAt,at,"nobody looked");c.Flight.Refresh();Is(c.Now.PanelsLookedAt,at.AddSeconds(5));Is(events,0,"a later time alone is no news");
            c.Throwing=x=>x=="panel";c.Panels=0;c.Clock.Advance(1000);c.Flight.Refresh();Is(c.Now.PanelsLookedAt,at.AddSeconds(5));Is(c.Now.PanelsFound,1,"the last count stays with its time");True(c.Closed.Contains("Panel"));
            c=new Cockpit().Start();c.FailRelease=true;c.Flip("LANDING");c.Flight.Stop();Is(c.Now.State,FlightState.Stopping);at=c.Now.PanelsLookedAt!.Value;c.Clock.Advance(3000);Is(c.Now.PanelsLookedAt,at,"stopping does not count");
        });
        test("Cockpit flight: a key the pilot presses during a slow last focus answer is still seen",()=>
        {
            var c=new Cockpit().Start();var reads=0;c.FocusNow=()=>{if(++reads==3){c.Clock.Jump(0.03);c.Keys.Add("Key_LeftAlt");}return true;};c.Flip("PITOT_HEAT");Is(c.Sent,"","it would have changed the chord");Is(c.Closed,"Keys");Is(c.Now.State,FlightState.On);
            c.FocusNow=null;c.Keys.Clear();c.Clock.Advance(100);Is(c.Sent,"");c.Flip("PITOT_HEAT");c.Flip("PITOT_HEAT");Is(c.Sent,chordDown);
            c=new Cockpit().Start();reads=0;c.FocusNow=()=>{if(++reads==3)c.Keys.Add("Key_LeftAlt");return true;};c.Flip("BAT");Is(c.Sent,"+2","a button does not care");
        });
        test("Cockpit flight: a Stop that comes while Use is waiting its turn wins",()=>
        {
            using var inside=new ManualResetEventSlim();using var go=new ManualResetEventSlim();var c=new Cockpit();c.Flight.Watch("pz55");c.Report();c.Clock.Advance(100);
            c.Throwing=x=>{if(x=="panel"&&!inside.IsSet){inside.Set();go.Wait(10_000);}return false;};var step=Task.Run(()=>c.Clock.Advance(1000));True(inside.Wait(5000));
            var use=Task.Run(()=>c.Flight.Use(c.Applied));Thread.Sleep(100);var stop=Task.Run(()=>c.Flight.Stop());Thread.Sleep(100);go.Set();True(Task.WaitAll([step,use,stop],5000));
            Is(c.Now.State,FlightState.Off);c.Report();c.Clock.Advance(1500);c.Flip("BAT");Is(c.Now.State,FlightState.Off);Is(c.Sent,"");Is(c.JoystickOpens,0);c.Start();c.Flip("BAT");c.Flip("BAT");True(c.Sent.StartsWith("+2"));
        });
        test("Cockpit flight: vJoy found differently while we own it stops the flight and gives it back",()=>
        {
            foreach(var found in new VJoyInfo[]{new(VJoyState.Ambiguous,1,20),new(VJoyState.TooManyButtons,1,33),new(VJoyState.Ready,1,33),new(VJoyState.Ready,2,20),new(VJoyState.Ready,1,8),new(VJoyState.Busy,1,20),new(VJoyState.NoDevice,0,0),new(VJoyState.Disabled,0,0)})
            {
                var c=new Cockpit().Start();c.VJoy=found;c.Flip("BAT");Is(c.Sent,"",found+" at a flip");c.Clock.Advance(50);Is(c.Now.Cause,StopCause.JoystickLost,found.ToString());Is(c.Now.State,FlightState.Stopped);Is(c.OpenJoysticks,0);True(c.Closed.Contains("Joystick"));
                c.VJoy=vjoy;c.Clock.Advance(2000);c.Flip("BAT");Is(c.Sent,"","needs Use again");c.Start();c.Flip("BAT");Is(c.Sent,"+2");
                c=new Cockpit().Start();c.Flip("LANDING");c.VJoy=found;c.Clock.Advance(1100);Is(c.Sent,"+3 -3",found+" in the once a second look");Is(c.Now.Cause,StopCause.JoystickLost);c.AllUp();
            }
            var keys=new Cockpit(("PITOT_HEAT",Key(vision,"Key_F5","Key_LeftControl","Key_LeftShift"))).Start();keys.VJoy=new(VJoyState.Ambiguous,0,0);keys.Flip("PITOT_HEAT");Is(keys.Sent,chordDown,"a keyboard profile does not care");
        });
        test("Cockpit flight: vJoy that changes while it is being taken is given back",()=>
        {
            var c=new Cockpit();c.OnOpen=()=>c.VJoy=new(VJoyState.Ambiguous,1,20);c.Flight.Use(c.Applied);c.Report();c.Clock.Advance(500);Is(c.Now.State,FlightState.Starting);Is(c.OpenJoysticks,0);c.OnOpen=null;c.VJoy=vjoy;c.Clock.Advance(1100);Is(c.Now.State,FlightState.On);
        });
        test("Cockpit flight: Stop returns within a second while a release or a device close hangs, and finishes later",()=>
        {
            foreach(var hang in new[]{"-3","-keys","panel close","vjoy close"})
            {
                using var go=new ManualResetEventSlim();var c=new Cockpit().Start();c.Flip("LANDING");c.Flip("PITOT_HEAT");
                c.OnSend=x=>{if(x==hang)go.Wait(10_000);};c.Throwing=x=>{if(x==hang)go.Wait(10_000);return false;};
                var watch=System.Diagnostics.Stopwatch.StartNew();c.Flight.Stop();True(watch.ElapsedMilliseconds<1000,hang+" took "+watch.ElapsedMilliseconds);Is(c.Now.State,FlightState.Stopping,hang);True(!c.Now.Ready);
                watch.Restart();c.Flight.Use(c.Applied);True(watch.ElapsedMilliseconds<1000,"Use gives up too");Is(c.Now.State,FlightState.Stopping);
                c.OnSend=null;go.Set();True(SpinWait.SpinUntil(()=>c.Now.State==FlightState.Stopped,5000),hang);c.AllUp(hang);Is(c.Now.Cause,StopCause.User,hang);Is(c.OpenJoysticks+c.OpenPanels,0,hang);
            }
        });
        test("Cockpit flight: Watch shows positions, comes back after a loss and never takes an output",()=>
        {
            var c=new Cockpit();c.Flight.Refresh();Is(c.OpenPanels,0);True(c.Now.PanelPresent);Is(c.Now.State,FlightState.Off);Is(c.Now.Controls.Count,19);Is(c.Closed,"FirstReport Focus");
            c.Flight.Watch("pz55");Is(c.Now.State,FlightState.Watching);Is(c.Now.Controls["COWL"].Position,Position.Unknown);c.Report();c.Clock.Advance(1000);Is(c.Now.Controls["COWL"].Position,Position.Off);True(c.Now.Ready);
            foreach(var x in new[]{"COWL","BAT","PITOT_HEAT","LANDING","GEAR"})c.Flip(x);Is(c.Now.Controls["GEAR"].Position,Position.On);Is(c.Now.LastMoved,"GEAR");c.Toggle(9);c.Clock.Advance(200);Is(c.Now.Controls["COWL"].Ship,true);
            c.PanelLost=true;c.Panels=0;c.Clock.Advance(1100);Is(c.Now.Controls["COWL"].Position,Position.Unknown);Is(c.Now.State,FlightState.Watching);c.Panels=1;c.Clock.Advance(1100);c.Report();c.Clock.Advance(10);Is(c.Now.Controls["COWL"].Position,Position.On);
            Is(c.Sent,"");Is(c.JoystickOpens,0);c.Flight.Stop();Is(c.Now.State,FlightState.Off);Is(c.OpenPanels,0);c.Flight.Watch("nothing");Is(c.Now.State,FlightState.Off);
        });
        test("Cockpit flight: what the latest report says stands beside the last stop, and moves nothing",()=>
        {
            static string Both(Cockpit c,string id)=>c.Now.Controls[id].Position+"/"+c.Now.Controls[id].Reported;
            var c=new Cockpit();c.Flight.Watch("pz55");Is(Both(c,"GEAR"),"Unknown/Unknown");void Turn(string? to){foreach(var x in DeviceTypes.Pz55.Controls.Where(x=>x.Kind==ControlKind.Detent))c.Set(x.Id,to==null?Position.Unknown:x.Id==to?Position.On:Position.Off);c.Report();c.Clock.Advance(20);}
            c.Set("GEAR",Position.On);Turn("IGNITION.L");Is(Both(c,"IGNITION.L"),"On/On");Is(Both(c,"GEAR"),"On/On");var told=0;c.Flight.Changed+=()=>told++;Turn(null);Is(Both(c,"IGNITION.L"),"On/Unknown");Is(Both(c,"IGNITION.R"),"Off/Unknown");True(told>0,"worth a new drawing");Is(c.Now.LastMoved,null);
            c.Set("GEAR",Position.Unknown);c.Report();c.Clock.Advance(20);Is(Both(c,"GEAR"),"On/Unknown");Turn("IGNITION.R");Is(Both(c,"IGNITION.L"),"Off/Off");Is(Both(c,"IGNITION.R"),"On/On");c.Set("GEAR",Position.Off);c.Report();c.Clock.Advance(20);Is(Both(c,"GEAR"),"Off/Off");
            c.PanelLost=true;c.Panels=0;c.Clock.Advance(1100);Is(Both(c,"IGNITION.R"),"Unknown/Unknown");
            // In use: the same words on the wire, with and without a report between the stops.
            string Sent(bool between){var f=new Cockpit(("IGNITION.L",Joy(heat,PressMode.EveryFlip)),("GEAR",Joy("ChargeECM",PressMode.Hold))).Start();var all="";void Go(string from,string to){f.Set(from,Position.Off);if(between){f.Set(from,Position.Unknown);f.Report();f.Clock.Advance(50);all+=f.Sent;Is(Both(f,from),"On/Unknown");f.Set(from,Position.Off);}f.Set(to,Position.On);f.Report();f.Clock.Advance(200);all+=f.Sent+";";}Go("IGNITION.OFF","IGNITION.L");Go("IGNITION.L","IGNITION.R");Go("IGNITION.R","IGNITION.L");return all;}
            Is(Sent(true),Sent(false));True(Sent(true).Contains('+'));
        });
        test("Cockpit flight: Use after Watch still waits for a report of its own",()=>
        {
            var c=new Cockpit();c.Flight.Watch("pz55");c.Report();c.Clock.Advance(1000);c.Flight.Use(c.Applied);c.Clock.Advance(1000);Is(c.Now.State,FlightState.Starting);Is(c.Closed,"FirstReport");c.Flip("COWL");Is(c.Sent,"");Is(c.Now.State,FlightState.On);c.Flip("COWL");Is(c.Sent,"");c.Flip("COWL");Is(c.Sent,"+1");
        });
        test("Cockpit flight: keyboard-only profiles never touch vJoy, and two chords never mix",()=>
        {
            var c=new Cockpit(("PITOT_HEAT",Key(vision,"Key_F5","Key_LeftControl","Key_LeftShift")),("BAT",new("UseShieldCell",PressMode.EveryFlip,RouteKind.Keyboard,new("Key_H",[])))){VJoy=new(VJoyState.NotInstalled,0,0)}.Start();
            c.Flip("PITOT_HEAT","BAT");c.Clock.Advance(100);Is(c.Sent,"+H -H","the second in one report is dropped");Is(c.Last("PITOT_HEAT"),"Blocked");c.Clock.Advance(300);c.Flip("PITOT_HEAT");c.Flip("PITOT_HEAT");c.Clock.Advance(100);Is(c.Sent,chordDown+" "+chordUp);Is(c.JoystickOpens,0);
        });
        test("Cockpit flight: a move queued during any pause is dropped when it ends, and a fresh flip presses once",()=>
        {
            foreach(var (name,close,open) in new (string,Action<Cockpit>,Action<Cockpit>)[]
            {
                ("focus",c=>c.Focus=false,c=>c.Focus=true),("panel in the game",c=>c.GuiFocus=2,c=>c.GuiFocus=0),("status",c=>c.Good=false,c=>c.Good=true),("stale",c=>c.Age=60,c=>c.Age=0),("not in the ship",c=>c.Flags^=1L<<24,c=>c.Flags^=1L<<24),("keys",c=>c.OtherKey=true,c=>c.OtherKey=false)
            })
            {
                var control=name=="keys"?"PITOT_HEAT":"BAT";var (down,up)=name=="keys"?(chordDown,chordUp):("+2","-2");
                var c=new Cockpit().Start();close(c);c.Clock.Advance(100);Is(c.Now.State,FlightState.On);Is(c.Closed,name switch{"focus"=>"Focus","panel in the game" or "not in the ship"=>"Session","status"=>"Session Ship","stale"=>"Ship",_=>"Keys"});
                // The step that sees the gate open finds reports that are already waiting.
                c.Clock.Advance(99);foreach(var to in new[]{Position.On,Position.Off,Position.On}){c.Set(control,to);c.Report();}open(c);c.Clock.Advance(1500);Is(c.Sent,"",name);Is(c.Now.Controls[control].Position,Position.On);
                c.Flip(control);if(name=="keys"){Is(c.Sent,"","back to what the ship shows");c.Flip(control);}c.Clock.Advance(100);Is(c.Sent,down+" "+up,name);c.AllUp();
            }
            // The same for a held output: the pause lets go, and only off and then on presses again.
            var hold=new Cockpit().Start();hold.Flip("LANDING");hold.GuiFocus=2;hold.Clock.Advance(100);Is(hold.Sent,"+3 -3");hold.Set("LANDING",Position.Off);hold.Report();hold.Set("LANDING",Position.On);hold.Report();hold.GuiFocus=0;hold.Clock.Advance(500);Is(hold.Sent,"");hold.Flip("LANDING");Is(hold.Sent,"");hold.Flip("LANDING");Is(hold.Sent,"+3");
        });
        test("Cockpit flight: a report from before Use, an old one and one after a gap only move the picture",()=>
        {
            var c=new Cockpit();c.Flight.Watch("pz55");c.Report();c.Clock.Advance(1000);c.Set("BAT",Position.On);c.Report();c.Clock.Jump(0.001);c.Flight.Use(c.Applied);c.Clock.Advance(1000);
            Is(c.Now.State,FlightState.Starting);Is(c.Closed,"FirstReport","read by the watch, taken after Use");Is(c.Now.Controls["BAT"].Position,Position.On);c.Flip("NAV");Is(c.Now.State,FlightState.On);Is(c.Sent,"");c.Flip("BAT");Is(c.Sent,"+2");
            c=new Cockpit().Start();c.Set("BAT",Position.On);c.Report(ago:501);c.Clock.Advance(10);Is(c.Sent,"","half a second late");Is(c.Last("BAT"),"Blocked");c.Flip("BAT");c.Clock.Advance(100);Is(c.Sent,"+2 -2");
            c=new Cockpit().Start();c.Flip("LANDING");c.Set("BAT",Position.On);c.Report(afterGap:true);c.Clock.Advance(10);Is(c.Sent,"+3 -3","a gap lets go and starts over");c.Flip("BAT");c.Clock.Advance(100);Is(c.Sent,"+2 -2");
        });
        test("Cockpit flight: a slow step loses the oldest reports, sends none of the backlog and works again",()=>
        {
            var queue=new PanelQueue();IReadOnlyDictionary<string,Position> At(int i)=>new Dictionary<string,Position>{["BAT"]=i%2==0?Position.On:Position.Off};
            for(var i=0;i<PanelQueue.Limit+5;i++)queue.Add(i,At(i));var first=queue.Next()!;Is(first.At,5);True(first.AfterGap);var count=1;while(queue.Next() is {} next){count++;True(!next.AfterGap);}Is(count,PanelQueue.Limit);
            queue.Add(0,At(0));True(queue.Next() is{AfterGap:false});True(queue.Next()==null);
            var c=new Cockpit().Start();for(var i=0;i<200;i++){c.Set("BAT",i%2==0?Position.On:Position.Off);c.Report(ago:600);}c.Clock.Advance(100);Is(c.Unread,0);Is(c.Sent,"");c.Flip("BAT");c.Clock.Advance(100);Is(c.Sent,"+2 -2");
        });
        test("Cockpit flight: a key just let go hides nothing, and an unreadable keyboard counts as held",()=>
        {
            var c=new Cockpit().Start();c.Flip("PITOT_HEAT");c.Clock.Advance(60);Is(c.Sent,chordDown+" "+chordUp);c.Keys.Add("Key_F5");c.Flip("PITOT_HEAT");Is(c.Sent,"","the pilot holds the same key");True(c.Closed.Contains("Keys"));
            c.Clock.Advance(1000);Is(c.Closed,"Keys");c.Keys.Clear();c.Clock.Advance(100);c.Flip("PITOT_HEAT");c.Flip("PITOT_HEAT");Is(c.Sent,chordDown);c.Clock.Advance(1200);_=c.Sent;
            c.Keys.Add("Key_RightShift");c.Clock.Advance(20);Is(c.Closed,"Keys","the other side of a modifier");c.Keys.Clear();c.Clock.Advance(20);Is(c.Closed,"");
            c.Throwing=x=>x=="keys";c.Clock.Advance(20);Is(c.Closed,"Keys");Is(c.Now.State,FlightState.On);
            // Nothing held, but the last release is still settling.
            c=new Cockpit(("PITOT_HEAT",Key(vision,"Key_F5","Key_LeftControl","Key_LeftShift")),("BAT",new("UseShieldCell",PressMode.EveryFlip,RouteKind.Keyboard,new("Key_H",[])))).Start();
            c.Flip("BAT");c.Clock.Advance(100);Is(c.Sent,"+H -H");c.Flip("BAT");Is(c.Sent,"");Is(c.Last("BAT"),"Blocked");c.Clock.Advance(300);c.Flip("BAT");Is(c.Sent,"+H");
        });
        test("Cockpit flight: more buttons than can be read back never arm",()=>
        {
            foreach(var info in new VJoyInfo[]{new(VJoyState.Ready,1,33),new(VJoyState.TooManyButtons,1,33)}){var c=new Cockpit{VJoy=info};c.Buttons.Add(33);c.Flight.Use(c.Applied);c.Report();c.Clock.Advance(2000);Is(c.Now.State,FlightState.Starting);Is(c.JoystickOpens,0);True(c.Closed.Contains("Joystick"));Is(c.Store.Joystick.Saved[scoop],new(1,1),"saved numbers stay");}
        });
        test("Cockpit flight: a report from the second of the press is not an answer yet",()=>
        {
            var c=new Cockpit().Start();c.Clock.Advance(1100-c.Clock.GetUtcNow().Millisecond);c.Flip("COWL");c.Clock.Advance(700);True(c.Now.Controls["COWL"].Waiting,"same second");c.Clock.Advance(300);True(!c.Now.Controls["COWL"].Waiting);Is(c.Last("COWL"),"Aligned");
        });
        test("Cockpit flight: a quick answer in the second of the press counts by its save time, an earlier or equal one does not",()=>
        {
            Cockpit Early(double after){var x=new Cockpit{Saves=true,AnswerAfter=after}.Start();x.Clock.Advance(1100-x.Clock.GetUtcNow().Millisecond);x.Flip("COWL");x.Clock.Advance(200);return x;}
            var c=Early(1);Is(c.Now.Controls["COWL"].Last.Kind,StepKind.Aligned);True(!c.Now.Controls["COWL"].Waiting);c.Clock.Advance(6000);Is(c.Last("COWL"),"Aligned","nothing more is written, and it does not time out");c.Flip("COWL");Is(c.Sent,"+1 -1 +1");
            foreach(var after in new[]{0,-1.0}){c=Early(after);True(c.Now.Controls["COWL"].Waiting,"saved "+after+" ms after the press");c.Clock.Advance(6000);Is(c.Last("COWL"),"TimedOut");Is(c.Sent,"+1 -1","no retry");}
        });
        test("Cockpit flight: a focus answer that takes a while moves the moment an answer counts from",()=>
        {
            var c=new Cockpit{Saves=true,Answers=false}.Start();c.Clock.Advance(1100-c.Clock.GetUtcNow().Millisecond);var asked=0;
            // The ship changes by itself while Windows is still answering the last focus question.
            c.FocusNow=()=>{if(++asked==3){c.Clock.Jump(0.01);c.Toggle(9);c.Clock.Jump(0.01);}return true;};c.Flip("COWL");Is(c.Sent,"+1");c.Clock.Advance(200);True(c.Now.Controls["COWL"].Waiting,"saved before the press went out");
        });
        test("Cockpit flight: a detent acts on entering, and a repeat of an earlier press is impossible",()=>
        {
            var c=new Cockpit(("IGNITION.L",Joy(heat,PressMode.EveryFlip))).Start();void Turn(string? to){foreach(var x in DeviceTypes.Pz55.Controls.Where(x=>x.Kind==ControlKind.Detent))c.Set(x.Id,to==null?Position.Unknown:x.Id==to?Position.On:Position.Off);c.Report();c.Clock.Advance(100);}
            Turn("IGNITION.R");Is(c.Sent,"");Turn(null);Turn("IGNITION.L");Is(c.Sent,"+2 -2");Turn(null);Turn("IGNITION.L");Is(c.Sent,"","bounced");Turn("IGNITION.BOTH");Is(c.Sent,"","leaving");Turn("IGNITION.L");Is(c.Sent,"+2 -2");
            c=new Cockpit(("IGNITION.L",Joy(heat,PressMode.EveryFlip)));Turn(null);c.Flight.Use(c.Applied);Turn(null);c.Clock.Advance(1000);Is(c.Now.State,FlightState.On);Turn("IGNITION.L");Is(c.Sent,"","first known stop is a baseline");Turn("IGNITION.R");Turn("IGNITION.L");Is(c.Sent,"+2 -2");
            c=new Cockpit(("IGNITION.L",Joy(heat,PressMode.EveryFlip)));Turn(null);c.Flight.Use(c.Applied);Turn(null);c.Clock.Advance(1000);Turn("IGNITION.R");Is(c.Sent,"");Turn("IGNITION.L");Is(c.Sent,"+2 -2","entered from the first known stop");
        });
        test("Cockpit flight: None is empty, sends nothing and is safe to use and dispose twice",()=>
        {
            var c=new Cockpit();var changes=0;var flight=new CockpitFlight(CockpitPorts.None,c.Store,()=>c.Bindings);flight.Changed+=()=>{changes++;_=flight.Now;};flight.Refresh();True(!flight.Now.PanelPresent&&!flight.Now.Ready);True(changes==1);flight.Refresh();Is(changes,1,"no news, no event");
            flight.Use(c.Applied);Is(flight.Now.State,FlightState.Starting);flight.Dispose();flight.Dispose();Is(flight.Now.Cause,StopCause.Closing);flight.Watch("pz55");flight.Use(c.Applied);Is(flight.Now.State,FlightState.Stopped);
            Is(CockpitPorts.None.Keyboard.Send([new("Key_A",true)]),0);
        });
        test("Cockpit flight: the system clock drives it too",()=>
        {
            var c=new Cockpit();using var flight=new CockpitFlight(new(){Panel=c},c.Store,()=>c.Bindings);flight.Watch("pz55");c.Report();
            True(SpinWait.SpinUntil(()=>flight.Now.Controls["COWL"].Position==Position.Off,5000));c.Set("COWL",Position.On);c.Report();True(SpinWait.SpinUntil(()=>flight.Now.Controls["COWL"].Position==Position.On,5000));
        });
    }
}
