namespace EliteGraphics.Core.Cockpit;

/// <summary>
/// HeldAtStart: something was down when the finder began to listen, and Held names it. Let it go and press it to find it. A mode switch stays down for good, which is no harm.
/// NoSignal: ten seconds without a find. It still listens. SeveralAtOnce: two new inputs in one report, so neither is taken. Refused: Windows did not let the controller be read.
/// Off also follows two minutes after Start, whatever the controller's driver does. A driver that never answers keeps the controller open until it does, and it is given back then.
/// Releasing: the driver of an earlier search has not answered yet. This one opens nothing before it has, and goes on by itself then, if that is within its two minutes.
/// </summary>
public enum FinderState { Off, Opening, NotFound, Several, Refused, HeldAtStart, Listening, Seen, SeveralAtOnce, NoSignal, Lost, Releasing }
/// <summary>
/// What Windows reported, and nothing about Elite. Token is what Elite should call it, which is an inference. WindowsButton is the button's number in the device's own description, null for an axis or the hat.
/// Found counts controllers of this model. InTable: the device's table has this token.
/// </summary>
public sealed record FinderSnapshot
{
    public FinderState State{get;init;}
    public string DeviceId{get;init;}="";
    public int Found{get;init;}
    public IReadOnlyList<string> Held{get;init=>field=ValueList<string>.Of(value);}=ValueList<string>.Of([]);
    public string? Token{get;init;}
    public int? WindowsButton{get;init;}
    public bool StillDown{get;init;}
    public bool InTable{get;init;}
}

/// <summary>Helps the pilot find a control by pressing it. It reads one controller, only after Start, and holds no output, store or path, so it can change nothing. No call waits for a driver.</summary>
public sealed class InputFinder(IInputPort port,TimeProvider clock) : IDisposable
{
    static readonly TimeSpan every=TimeSpan.FromMilliseconds(15),quietAfter=TimeSpan.FromSeconds(10),endsAfter=TimeSpan.FromMinutes(2);
    const double quarter=0.25-1e-9;
    readonly Lock gate=new();
    Session? session;
    /// <summary>The one search that may ask the port, from before its first question until its controller is given back. So two are never open, however slow a driver is.</summary>
    Session? holder;
    InputDevice? last;
    /// <summary>More than the port holds back. Reports that come faster than they are read wait for the next step.</summary>
    const int atOnce=512;
    FinderSnapshot now=new();
    bool disposed;

    public FinderSnapshot Now{get{lock(gate)return now;}}
    /// <summary>Raised outside the lock, on whichever thread made the change.</summary>
    public event Action? Changed;

    public void Start(InputDevice device)
    {
        var next=new Session(this,device);Session? old;bool waits;
        lock(gate){if(disposed)return;old=session;session=next;last=device;waits=holder is{Asking:true};}
        old?.End();Say(next,new(){State=waits?FinderState.Releasing:FinderState.Opening,DeviceId=device.Id});next.Begin();
    }
    /// <summary>True when this search may ask the port now. Slow: the one that holds it is waiting for a driver.</summary>
    bool Take(Session from,out bool slow){lock(gate){holder??=from;slow=holder is{Asking:true};return holder==from;}}
    void Free(Session from){lock(gate)if(holder==from)holder=null;}
    /// <summary>Starts again with the same device.</summary>
    public void Retry(){InputDevice? device;lock(gate)device=last;if(device!=null)Start(device);}
    public void Stop()
    {
        Session? old;bool told;
        lock(gate){old=session;session=null;var off=new FinderSnapshot{DeviceId=now.DeviceId};told=!now.Equals(off);now=off;}
        old?.End();if(told)Changed?.Invoke();
    }
    public void Dispose(){lock(gate)disposed=true;Stop();}

    /// <summary>Only the running session is heard. One that a driver kept says nothing any more.</summary>
    void Say(Session from,FinderSnapshot next,bool final=false)
    {
        lock(gate){if(session!=from||from.Done)return;from.Done=final;if(now.Equals(next))return;now=next;}
        Changed?.Invoke();
    }
    /// <summary>The time is up. What was found stays.</summary>
    void End(Session from)
    {
        lock(gate){if(session!=from||from.Done)return;from.Done=true;now=now with{State=FinderState.Off};}
        from.End();Changed?.Invoke();
    }

    /// <summary>One Start. Its port calls run on its own timer, so a call that hangs holds up this session alone. The end of its time comes from another one, which calls no driver.</summary>
    sealed class Session(InputFinder owner,InputDevice device)
    {
        readonly Lock busy=new();
        /// <summary>The last word is said. Only under the owner's lock.</summary>
        public bool Done;
        ITimer? timer,limit;
        volatile bool ended,asking;
        /// <summary>A question to the port has not been answered yet.</summary>
        public bool Asking=>asking;
        bool closed;
        IInputConnection? connection;
        int found;
        long opened;
        HashSet<string>? down;
        HashSet<string> held=[];
        readonly Dictionary<string,double> rest=[];
        string? token;
        bool several,still;

        public void Begin()
        {
            timer=owner.Clock.CreateTimer(_=>Step(),null,Timeout.InfiniteTimeSpan,Timeout.InfiniteTimeSpan);
            limit=owner.Clock.CreateTimer(_=>owner.End(this),null,endsAfter,Timeout.InfiniteTimeSpan);Wake(TimeSpan.Zero);
        }
        void Wake(TimeSpan after){try{timer?.Change(after,Timeout.InfiniteTimeSpan);}catch(ObjectDisposedException){}}
        /// <summary>Never waits. The next step, or the one under way, closes the controller.</summary>
        public void End(){ended=true;limit?.Dispose();Wake(TimeSpan.Zero);}

        void Step()
        {
            if(!busy.TryEnter())return;
            try{if(!ended)Work();if(ended)Close();}finally{busy.Exit();}
            if(closed)timer!.Dispose();else Wake(ended?TimeSpan.Zero:every);
        }
        void Close(){if(closed)return;closed=true;try{Ask(()=>{connection?.Dispose();return true;});}catch(Exception){}owner.Free(this);}
        T Ask<T>(Func<T> question){asking=true;try{return question();}finally{asking=false;}}
        void Finish(FinderSnapshot last){ended=true;limit?.Dispose();owner.Say(this,last,true);}
        FinderSnapshot At(FinderState state)=>new(){State=state,DeviceId=device.Id,Found=found};

        void Work()
        {
            if(connection==null)
            {
                if(!owner.Take(this,out var slow)){if(slow)owner.Say(this,At(FinderState.Releasing));return;}
                owner.Say(this,At(FinderState.Opening));IReadOnlyList<FoundInput> all;
                try{all=Ask(()=>owner.Port.Find(device));found=all.Count;if(found==1&&!ended)connection=Ask(()=>owner.Port.Open(all[0]));}catch(Exception){Finish(At(FinderState.Refused));return;}
                if(connection==null){Finish(At(found==0?FinderState.NotFound:FinderState.Several));return;}
                opened=owner.Clock.GetTimestamp();
            }
            var lost=false;
            try{for(var i=0;i<atOnce&&!ended&&Ask(connection.Next) is {} report;i++)Take(report);lost=Ask(()=>connection.Lost);}catch(Exception){lost=true;}
            if(ended)return;
            if(lost){Finish(Say(FinderState.Lost));return;}
            var passed=owner.Clock.GetElapsedTime(opened);
            owner.Say(this,Say(several?FinderState.SeveralAtOnce:token!=null?FinderState.Seen:passed>=quietAfter?FinderState.NoSignal:held.Count>0?FinderState.HeldAtStart:FinderState.Listening));
        }
        FinderSnapshot Say(FinderState state)=>At(state) with
        {
            Held=[..held.Order(StringComparer.Ordinal)],Token=token,WindowsButton=token!=null&&new BindingKey("",null,token).JoystickButton is {} number?number:null,StillDown=still,InTable=token!=null&&device.ByToken(token)!=null
        };

        void Take(InputReport report)
        {
            if(down==null||report.AfterGap)
            {
                // Nobody saw how it came to this, so nothing in it is a new press. What was found before stays found.
                down=[..report.Down];held=[..down.Where(x=>x!=token)];still=token!=null&&down.Contains(token);foreach(var (axis,at) in report.Axes)rest[axis]=at;return;
            }
            var fresh=report.Down.Except(down).ToList();fresh.RemoveAll(x=>device.ByToken(x) is{Id:var id}&&id.StartsWith("POVBUTTON.",StringComparison.Ordinal)&&device.Input("POV."+id[10..]) is {} same&&fresh.Contains(same.Token));
            foreach(var (axis,at) in report.Axes)if(!rest.TryAdd(axis,at)&&Math.Abs(at-rest[axis])>=quarter)fresh.Add(axis);
            down=[..report.Down];held.IntersectWith(down);
            if(fresh.Count>0){several=fresh.Count>1;token=several?null:fresh[0];foreach(var (axis,at) in report.Axes)rest[axis]=at;}
            still=token!=null&&down.Contains(token);
        }
    }
    IInputPort Port=>port;
    TimeProvider Clock=>clock;
}
