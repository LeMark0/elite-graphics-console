using System.Collections.Concurrent;
using EliteGraphics.Core.Cockpit;

/// <summary>Pretend sticks and throttles. Nothing is opened, and there is nothing it could send.</summary>
internal sealed class FakeInputs : IInputPort
{
    readonly ConcurrentQueue<InputReport> reports=[];
    readonly HashSet<string> down=[];
    public readonly ConcurrentDictionary<string,int> Connected=new();
    /// <summary>As when another program holds the controller.</summary>
    public volatile bool Refuses;public int Opened,Closed;
    /// <summary>A driver that does not come back from a read until this is set.</summary>
    public readonly System.Threading.ManualResetEventSlim Answering=new(true);
    public IReadOnlyList<FoundInput> Find(InputDevice device)=>Enumerable.Range(1,Connected.GetValueOrDefault(device.Id)).Select(x=>new FoundInput(device.Id,"pretend-"+x)).ToArray();
    public IInputConnection Open(FoundInput found){if(Refuses)throw new System.IO.IOException("Pretend refusal.");Interlocked.Increment(ref Opened);Report();return new Connection(this,found.DeviceId);}
    public void Press(string token){lock(down)down.Add(token);Report();}
    public void Release(string token){lock(down)down.Remove(token);Report();}
    readonly Dictionary<string,double> axes=[];
    public void Turn(string axis,double to){lock(down)axes[axis]=to;Report();}
    void Report(){lock(down)reports.Enqueue(new(TimeProvider.System.GetTimestamp(),new HashSet<string>(down),new Dictionary<string,double>(axes)));}
    sealed class Connection(FakeInputs owner,string device) : IInputConnection
    {
        public bool Lost=>owner.Connected.GetValueOrDefault(device)==0;
        public InputReport? Next(){owner.Answering.Wait();return owner.reports.TryDequeue(out var report)?report:null;}
        public void Dispose()=>Interlocked.Increment(ref owner.Closed);
    }
}
