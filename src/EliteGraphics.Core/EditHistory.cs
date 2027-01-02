namespace EliteGraphics.Core;

/// <summary>Before and After are whole states that compare by value. Title is the client's.</summary>
public sealed record EditStep<T>(string Title,T Before,T After);

/// <summary>
/// The steps of one open document, in memory only. They stand on one state, and every call says which state the document is in.
/// When the two differ, something else changed the document: the steps go, so nothing is ever replayed onto a state it was not made for.
/// </summary>
/// <param name="copy">For states that can change in place, such as a FileSet. Without it a state must not change once it was given here.</param>
public sealed class EditHistory<T>(int limit=100,IEqualityComparer<T>? same=null,Func<T,T>? copy=null) where T:class
{
    readonly IEqualityComparer<T> same=same??EqualityComparer<T>.Default;
    readonly Func<T,T> copy=copy??(x=>x);
    readonly List<EditStep<T>> steps=[];
    /// <summary>How many steps are done. The rest were taken back.</summary>
    int done;

    /// <summary>What the next call would take back. Null: nothing.</summary>
    public EditStep<T>? Undo=>done>0?Copied(steps[done-1]):null;
    /// <summary>What the next call would bring again. Null: nothing.</summary>
    public EditStep<T>? Redo=>done<steps.Count?Copied(steps[done]):null;
    EditStep<T> Copied(EditStep<T> step)=>step with{Before=copy(step.Before),After=copy(step.After)};
    bool StandsOn(T now)=>steps.Count==0||same.Equals(done>0?steps[done-1].After:steps[0].Before,now);

    /// <summary>One edit, however many values it changed. What was taken back before is gone with it.</summary>
    public void Did(string title,T before,T after)
    {
        if(same.Equals(before,after))return;
        if(!StandsOn(before))Clear();
        steps.RemoveRange(done,steps.Count-done);steps.Add(new(title,copy(before),copy(after)));
        if(steps.Count>Math.Max(1,limit))steps.RemoveAt(0);
        done=steps.Count;
    }
    /// <summary>The state to go back to. Null when there is none, or when now is not where the steps stand.</summary>
    public T? StepBack(T now)=>Step(now,-1);
    public T? StepForward(T now)=>Step(now,1);
    T? Step(T now,int by)
    {
        if(!StandsOn(now)){Clear();return null;}
        if(by<0?done==0:done==steps.Count)return null;
        done+=by;return copy(by<0?steps[done].Before:steps[done-1].After);
    }
    /// <summary>Every state means the same in new words, such as after the pilot said which control sends a signal. Steps that change nothing any more go, and the steps still stand where they stood.</summary>
    public void Map(Func<T,T> now)
    {
        var all=steps.Select((x,i)=>(Done:i<done,Step:x with{Before=copy(now(copy(x.Before))),After=copy(now(copy(x.After)))})).Where(x=>!same.Equals(x.Step.Before,x.Step.After)).ToArray();
        steps.Clear();steps.AddRange(all.Select(x=>x.Step));done=all.Count(x=>x.Done);
    }
    public void Clear(){steps.Clear();done=0;}
}
