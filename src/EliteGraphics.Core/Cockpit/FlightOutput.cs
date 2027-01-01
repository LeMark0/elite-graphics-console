namespace EliteGraphics.Core.Cockpit;

/// <summary>
/// The permission to press: one number that a press and Stop both change in one step, so exactly one of them comes first.
/// The low bit says that a press is submitted. The rest counts the stops, and a flight may press only in the count it started with.
/// </summary>
sealed class PressPermission
{
    long word;
    public long Stops=>Volatile.Read(ref word)>>1;
    public bool Submitted=>(Volatile.Read(ref word)&1)==1;
    /// <summary>Takes the permission back. Returns the new count.</summary>
    public long Stop()=>Interlocked.Add(ref word,2)>>1;
    public bool TrySubmit(long stops)=>Interlocked.CompareExchange(ref word,(stops<<1)+1,stops<<1)==stops<<1;
    public void Done()=>Interlocked.Decrement(ref word);
}

/// <summary>One of the two: a vJoy button or a key chord.</summary>
readonly record struct FlightRoute(int? Button,KeyChord? Keys);
enum Pressed { Sent, NotAllowed, Failed }

/// <summary>
/// One list of everything that may be down. An item leaves it only when a key-up was accepted, or when Windows shows the button up.
/// A press that might have landed is on the list. All calls but NamesNow come from the flight's own steps.
/// </summary>
sealed class FlightOutput(IKeyboardPort keyboard,IJoystickPort joysticks,TimeProvider clock)
{
    /// <summary>Windows shows a change of a button or key a little late.</summary>
    static readonly TimeSpan settles=TimeSpan.FromMilliseconds(250);
    internal sealed class Item(string action,string name,TimeSpan downAt)
    {
        public string Action=>action;
        public string Name=>name;
        public TimeSpan DownAt=>downAt;
        public int? Button{get;init;}
        public string? Key{get;init;}
        /// <summary>A button's release was accepted and Windows has yet to show it.</summary>
        public TimeSpan? ReleasedAt{get;set;}
    }

    TimeSpan Steady=>clock.GetElapsedTime(0,clock.GetTimestamp());
    readonly List<Item> items=[];
    volatile string[] names=[],submitting=[];
    IJoystickConnection? joystick;
    int device;
    TimeSpan keysFreeAt=TimeSpan.MinValue;

    /// <summary>Labels of what may be down.</summary>
    public IReadOnlyList<string> Names=>names;
    /// <summary>The same from another thread, with a press that a driver has not returned from. The permission is asked first: once it says done, the list is complete.</summary>
    public IReadOnlyList<string> NamesNow(PressPermission permission)=>permission.Submitted?names.Concat(submitting).Distinct().ToArray():names;
    public bool Any=>items.Count>0;
    /// <summary>Only waiting for Windows to show an accepted release.</summary>
    public bool Settling=>Any&&items.All(x=>x.ReleasedAt is {} at&&Steady-at<settles);
    public bool HasJoystick=>joystick!=null;
    public bool KeysSettling=>Steady<keysFreeAt;
    public IReadOnlyCollection<string> OwnKeys()=>items.Select(x=>x.Key).OfType<string>().ToHashSet();
    void Listed()=>names=items.Select(x=>x.Name).Distinct().ToArray();

    /// <summary>Takes the device only if every button reads as up.</summary>
    public bool TakeJoystick(int number)
    {
        device=number;joystick=joysticks.Open(number);
        if(joystick.Owned&&joystick.Down() is{Count:0})return true;
        GiveJoystickBack();return false;
    }
    public void GiveJoystickBack(){var mine=joystick;joystick=null;Try(()=>{mine?.Dispose();return true;});}

    /// <summary>Still ours, readable, and nothing is down that we did not press or just let go.</summary>
    public bool Healthy()
    {
        if(joystick is not{Owned:true}||joystick.Down() is not {} down)return false;
        Shown(down);
        return down.All(x=>items.Any(y=>y.Button==x&&(y.ReleasedAt==null||Steady-y.ReleasedAt<settles)));
    }
    void Shown(IReadOnlySet<int> down){if(items.RemoveAll(x=>x.ReleasedAt!=null&&!down.Contains(x.Button!.Value))>0)Listed();}

    /// <summary>Two chords at once would mix their modifiers, and a key just let go may still read as down.</summary>
    public bool IsFree(FlightRoute route)=>route.Button is {} button?items.All(x=>x.Button!=button)&&joystick?.Down()?.Contains(button)==false:items.All(x=>x.Key==null)&&!KeysSettling;

    /// <summary>A press that is ready to go: its place on the list and the bare driver call.</summary>
    public sealed class Ready
    {
        internal required Item[] Items{get;init;}
        /// <summary>Returns how many of the items went down.</summary>
        internal required Func<int> Call{get;init;}
    }
    /// <summary>All the work before a press. Sends nothing. Null when the route has nothing to send.</summary>
    public Ready? Prepare(string action,FlightRoute route)
    {
        var now=Steady;Ready ready;
        if(route.Button is {} button)
        {
            if(joystick is not {} mine)return null;
            ready=new(){Items=[new(action,"JOY "+button,now){Button=button}],Call=()=>mine.Set(button,true)?1:0};
        }
        else
        {
            if(route.Keys is not {} chord)return null;
            string[] all=[..chord.Modifiers,chord.Key];
            ready=new(){Items=all.Select(x=>new Item(action,EliteKeys.Label(x),now){Key=x}).ToArray(),Call=keyboard.Prepare(all.Select(x=>new KeyEvent(x,true)).ToArray())};
        }
        submitting=ready.Items.Select(x=>x.Name).ToArray();return ready;
    }
    /// <summary>The last step. Between winning the permission and the driver call there is nothing. When Stop came first, nothing is sent and nothing is listed.</summary>
    public Pressed Submit(Ready ready,PressPermission permission,long stops)
    {
        var down=-1;
        if(!permission.TrySubmit(stops)){submitting=[];return Pressed.NotAllowed;}
        try{down=ready.Call();}catch(Exception){}
        // A button refused, or a call that threw, may still have landed. Keys are taken in order, so the count tells.
        var landed=down<0||ready.Items[0].Button!=null?ready.Items:ready.Items.Take(Math.Min(down,ready.Items.Length)).ToArray();
        items.AddRange(landed);Listed();submitting=[];permission.Done();
        return down==ready.Items.Length?Pressed.Sent:Pressed.Failed;
    }

    /// <summary>Sends only up events. True when none was refused.</summary>
    public bool Up(string action)
    {
        foreach(var item in items.Where(x=>x.Action==action&&x is{Button:not null,ReleasedAt:null}).ToArray())
            if(Try(()=>joystick?.Set(item.Button!.Value,false)==true)||Try(()=>joystick?.Set(item.Button!.Value,false)==true))item.ReleasedAt=Steady;
        for(var attempt=0;attempt<2;attempt++)
        {
            var held=items.Where(x=>x.Action==action&&x.Key!=null).Reverse().ToArray();
            if(held.Length==0)break;
            var sent=0;Try(()=>{sent=Math.Clamp(keyboard.Send(held.Select(x=>new KeyEvent(x.Key!,false)).ToArray()),0,held.Length);return true;});
            if(sent>0)keysFreeAt=Steady+settles;
            foreach(var item in held.Take(sent))items.Remove(item);
        }
        Listed();
        if(joystick!=null&&items.Any(x=>x.ReleasedAt!=null)&&Read(()=>joystick.Down()) is {} down)Shown(down);
        return items.All(x=>x.Action!=action||x.ReleasedAt!=null);
    }
    public bool Up(IEnumerable<string> actions)=>actions.ToArray().Aggregate(true,(good,x)=>Up(x)&&good);

    /// <summary>Lets go of everything. What is refused stays listed.</summary>
    public void ReleaseAll()=>Up(items.Where(x=>x.ReleasedAt==null).Select(x=>x.Action).Distinct());

    /// <summary>Clears buttons Windows shows as up, or whose device is gone. This is how a lost joystick ends.</summary>
    public void Observe()
    {
        if(items.All(x=>x.Button==null))return;
        var gone=Read(joysticks.Find) is{State:VJoyState.NotInstalled or VJoyState.Disabled or VJoyState.NoDevice};
        var down=Read(()=>joysticks.Down(device));var now=Steady;
        items.RemoveAll(x=>x.Button is {} button&&(gone||down?.Contains(button)==false&&(x.ReleasedAt!=null||now-x.DownAt>=settles)));Listed();
    }

    static T? Read<T>(Func<T?> port) where T:class{try{return port();}catch(Exception){return null;}}
    static bool Try(Func<bool> act){try{return act();}catch(Exception){return false;}}
}
