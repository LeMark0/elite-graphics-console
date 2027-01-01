namespace EliteGraphics.Core.Cockpit;

public enum HeldReason { None, Baseline, NoChange, Unknown, Stale, Waiting, Blocked, TimedOut }
public enum StepKind { None, Aligned, Press, Down, Up, Held }
/// <summary>A reason is given exactly when the step is Held. Wanted is the state the switch asks for, when it asks for one.</summary>
public sealed record Step(StepKind Kind,HeldReason Reason,bool? Wanted);
/// <summary>Sequence grows with every report and never goes back while an engine lives. WrittenAt is the report's own time in whole seconds, SavedAt the finer time it was saved, if known. A null value means Unknown or Stale.</summary>
public sealed record ShipReading(bool? Value,long Sequence,HeldReason Reason,DateTimeOffset WrittenAt,DateTimeOffset? SavedAt=null);

/// <summary>
/// One moment on two clocks. Steady counts from some fixed point and only moves forward: all that the app measures itself uses it.
/// Wall is the time of day. Windows can set it either way, so it is only for what Elite or Windows wrote with it.
/// </summary>
public readonly record struct Instant(TimeSpan Steady,DateTimeOffset Wall);

/// <summary>Decides what one control movement asks for. It sends nothing itself and never repeats or queues a request.</summary>
public sealed class SwitchEngine
{
    static readonly Step nothing=new(StepKind.None,HeldReason.None,null);
    readonly ControlKind kind;
    readonly PressMode mode;
    readonly TimeSpan answerWithin;
    bool wanted;
    Instant pressed;
    long seen=long.MinValue,mustExceed=long.MinValue;
    HeldReason owed;

    public SwitchEngine(PanelControl control,Assignment assignment,TimeSpan answerWithin)
    {
        if(control.Kind==ControlKind.Detent&&assignment.Mode==PressMode.WhenNeeded)throw new ArgumentException("A selector position cannot follow a ship state.");
        kind=control.Kind;mode=assignment.Mode;this.answerWithin=answerWithin;
    }

    public bool Waiting{get;private set;}
    /// <summary>Hold mode: the output is down and must be released before the engine is reset or dropped.</summary>
    public bool Holding{get;private set;}
    public Position Last{get;private set;}

    static Step Held(HeldReason reason,bool? wanted=null)=>new(StepKind.Held,reason,wanted);

    /// <summary>Call with an unchanged position and allowed=false to release a held output when a gate is lost.</summary>
    public Step Move(Position position,ShipReading ship,bool allowed,Instant now)
    {
        var news=Observe(ship,now);
        if(position==Position.Unknown||position==Last)
        {
            if(Holding&&(position==Position.Unknown||!allowed))return LetGo();
            return news.Kind!=StepKind.None?news:Held(Last==Position.Unknown?HeldReason.Unknown:HeldReason.NoChange);
        }
        var first=Last==Position.Unknown;Last=position;
        if(first)return Held(HeldReason.Baseline);
        var on=position==Position.On;
        return mode switch
        {
            PressMode.Hold=>on?PressDown(allowed):Holding?LetGo():nothing,
            PressMode.EveryFlip=>kind==ControlKind.Detent&&!on?nothing:allowed?new(StepKind.Press,HeldReason.None,null):Held(HeldReason.Blocked),
            _=>Match(on,ship,allowed,now)
        };
    }

    Step PressDown(bool allowed)
    {
        if(!allowed)return Held(HeldReason.Blocked,true);
        Holding=true;return new(StepKind.Down,HeldReason.None,true);
    }
    Step LetGo(){Holding=false;return new(StepKind.Up,HeldReason.None,false);}

    Step Match(bool on,ShipReading ship,bool allowed,Instant now)
    {
        if(!allowed)return Held(HeldReason.Blocked,on);
        if(Waiting)return Held(HeldReason.Waiting,on);
        if(Known(ship) is not {} value)return Held(ship.Sequence<seen||ship.Reason==HeldReason.Stale?HeldReason.Stale:HeldReason.Unknown,on);
        if(owed!=HeldReason.None)return Held(owed,on);
        if(value==on)return new(StepKind.Aligned,HeldReason.None,on);
        Waiting=true;wanted=on;pressed=now;mustExceed=seen;
        return new(StepKind.Press,HeldReason.None,on);
    }

    bool? Known(ShipReading ship)=>ship.Reason==HeldReason.None&&ship.Sequence>=seen?ship.Value:null;

    /// <summary>The press went out at this moment, a little after it was decided. Answers and the time limit count from here.</summary>
    public void Sent(Instant at){if(Waiting)pressed=at;}
    /// <summary>The press never went out, so there is no answer to wait for and nothing to distrust.</summary>
    public void NotSent()=>Waiting=false;
    /// <summary>The time of day was set. What the ship saved before and after cannot be compared, so a press still waiting stays without an answer.</summary>
    public void WallMoved(Instant now)
    {
        if(Waiting){Waiting=false;Owe(HeldReason.Unknown);}
        pressed=now;
    }

    /// <summary>
    /// Written after the press, and not merely read after it. The save time tells within a second.
    /// Without one the ship's own whole seconds must do, and a report from the second of the press may be older than the press.
    /// </summary>
    bool IsAnswer(ShipReading ship,Instant now)=>ship.Sequence>mustExceed&&
        (ship.SavedAt is {} saved&&saved<=now.Wall?saved>pressed.Wall:ship.WrittenAt.ToUnixTimeSeconds()>pressed.Wall.ToUnixTimeSeconds());

    /// <summary>Takes in a ship report. It can confirm or time out a press, and never asks for one.</summary>
    public Step Observe(ShipReading ship,Instant now)
    {
        if(mode!=PressMode.WhenNeeded)return nothing;
        var value=Known(ship);
        seen=Math.Max(seen,ship.Sequence);
        var answer=IsAnswer(ship,now)?value:null;
        if(Waiting)
        {
            if(answer==wanted){Waiting=false;return Agrees(wanted);}
            if(now.Steady-pressed.Steady<answerWithin)return nothing;
            Waiting=false;Owe(HeldReason.TimedOut);return Held(HeldReason.TimedOut,wanted);
        }
        if(owed==HeldReason.None||answer is not {} late)return nothing;
        owed=HeldReason.None;return Agrees(late);
    }

    Step Agrees(bool value)=>Last==(value?Position.On:Position.Off)?new(StepKind.Aligned,HeldReason.None,value):nothing;
    /// <summary>The ship may still act on that press, so older reports no longer count.</summary>
    void Owe(HeldReason reason){owed=reason;mustExceed=seen;}

    /// <summary>The next position is a baseline. Release a held output first.</summary>
    public void Reset()
    {
        if(Waiting)Owe(HeldReason.Stale);
        Waiting=Holding=false;Last=Position.Unknown;
    }
}

/// <summary>A pretend switch and ship on the real engine. It has no port, store or path, so it cannot reach a device, the game or a flight.</summary>
public sealed class PracticeShip
{
    static readonly TimeSpan answerWithin=TimeSpan.FromSeconds(5);
    readonly SwitchEngine engine;
    readonly bool reports;
    bool actual,lost,sawOn,sawOff;
    long sequence;
    DateTimeOffset clock=DateTimeOffset.UnixEpoch;
    Instant Now=>new(clock-DateTimeOffset.UnixEpoch,clock);

    public PracticeShip(PanelControl control,Assignment assignment,bool startsOn=false)
    {
        engine=new(control,assignment,answerWithin);reports=ActionCatalogue.Describe(assignment.ActionId).State!=null;
        actual=startsOn&&assignment.Mode!=PressMode.Hold;Switch=startsOn?Position.On:Position.Off;
        engine.Move(Switch,Reading,true,Now);
    }

    public Position Switch{get;private set;}
    /// <summary>What the ship reports. Null when the report is lost or the game has none for this action.</summary>
    public bool? Ship=>reports&&!lost?actual:null;
    public int Presses{get;private set;}
    /// <summary>Both directions were tried and neither of those flips was held back.</summary>
    public bool SawBoth=>sawOn&&sawOff;
    public bool Waiting=>engine.Waiting;
    /// <summary>False: the ship ignores a press, which leaves it unanswered until Wait.</summary>
    public bool Answers{get;set;}=true;
    ShipReading Reading=>new(Ship,sequence,Ship==null?HeldReason.Unknown:HeldReason.None,clock);

    public Step Flip()
    {
        clock+=TimeSpan.FromSeconds(1);Switch=Switch==Position.On?Position.Off:Position.On;
        var step=engine.Move(Switch,Reading,true,Now);
        if(step.Kind is StepKind.Press or StepKind.Down)Presses++;
        if(step.Kind!=StepKind.Held){sawOn|=Switch==Position.On;sawOff|=Switch==Position.Off;}
        if(Answers&&step.Kind is StepKind.Press or StepKind.Down or StepKind.Up){actual=step.Kind==StepKind.Press?!actual:step.Kind==StepKind.Down;Report();}
        return step;
    }
    void Report(){clock+=TimeSpan.FromSeconds(1);sequence++;engine.Observe(Reading,Now);}
    public void ChangeOnShip(){actual=!actual;Report();}
    public void LoseReport(){lost=true;Report();}
    public void ReportAgain(){lost=false;Report();}
    /// <summary>Lets the time for an answer run out.</summary>
    public Step Wait(){clock+=answerWithin;return engine.Observe(Reading,Now);}
}
