namespace EliteGraphics.Core.Cockpit;

/// <summary>One value in a HID description, as Windows gives it. A device can spread its controls over several reports, each with an ID, and over several collections.</summary>
readonly record struct HidPart(int Page,int Usage,int LastUsage,int Bits,int Min,int Max,int Report=0,int Collection=0);
/// <summary>An axis with Elite's word for it, or the hat, which has no word of its own.</summary>
readonly record struct HidAxis(int Usage,string Token,int Bits,long Min,long Max,int Report=0,int Collection=0);
/// <summary>Buttons by their numbers in the description, in one report.</summary>
readonly record struct HidButtons(int First,int Last,int Report=0,int Collection=0);

/// <summary>One report of a device, read through Windows. Null: Windows refuses the question, which says nothing about the control.</summary>
interface INativeReport
{
    int Id{get;}
    IReadOnlyList<ushort>? Buttons(int collection);
    uint? Value(int usage,int collection);
}

/// <summary>Turns a controller's description and reports into Elite's words. Which word Elite uses for a usage follows from how Windows passes joysticks to games. It is an inference, not something read from Elite.</summary>
static class InputReports
{
    internal const int Hat=0x39;
    const int desktop=1;
    static readonly Dictionary<int,string> axes=new(){[0x30]="Joy_XAxis",[0x31]="Joy_YAxis",[0x32]="Joy_ZAxis",[0x33]="Joy_RXAxis",[0x34]="Joy_RYAxis",[0x35]="Joy_RZAxis"};
    static readonly string[] sliders=["Joy_UAxis","Joy_VAxis"];

    /// <summary>Joystick, gamepad or multi-axis controller. Never a mouse, a keyboard or a vendor's own part.</summary>
    public static bool IsJoystick(int page,int usage)=>page==desktop&&usage is 4 or 5 or 8;
    /// <summary>vid_xxxx&amp;pid_xxxx for every raw ID of the model.</summary>
    public static IEnumerable<string> Hardware(InputDevice device)=>device.EliteNames.Where(x=>x.Length==8&&x.All(char.IsAsciiHexDigit)).Select(x=>$"vid_{x[..4]}&pid_{x[4..]}".ToLowerInvariant());

    public static IReadOnlyList<HidAxis> Parts(IReadOnlyList<HidPart> described)
    {
        var found=new List<HidAxis>();var slider=0;
        foreach(var part in described.Where(x=>x.Page==desktop))for(var usage=part.Usage;usage<=part.LastUsage;usage++)
        {
            // Sliders, dials and wheels fill the two slider places in turn, also two of one kind in two places of the device. Of anything else the first one counts.
            var slides=usage is 0x36 or 0x37 or 0x38;
            if(part.Bits is <1 or >32||found.Any(x=>x.Usage==usage&&(!slides||x.Report==part.Report&&x.Collection==part.Collection)))continue;
            var token=usage==Hat?"":slides?slider<sliders.Length?sliders[slider++]:null:axes.GetValueOrDefault(usage);if(token==null)continue;
            // Some devices describe the top of an unsigned value as -1.
            long min=part.Min,max=part.Max;if(max<=min){min=0;max=(1L<<part.Bits)-1;}
            found.Add(new(usage,token,part.Bits,min,max,part.Report,part.Collection));
        }
        return found;
    }

    static long Signed(HidAxis part,uint raw)=>part.Min<0&&(raw>>(part.Bits-1)&1)==1?raw-(1L<<part.Bits):raw;
    /// <summary>From 0 to 1.</summary>
    public static double Place(HidAxis part,uint raw)=>Math.Clamp((Signed(part,raw)-part.Min)/(double)(part.Max-part.Min),0,1);
    /// <summary>Clockwise from up. Outside its range the hat is centred. Between two directions both count.</summary>
    public static IEnumerable<string> Directions(HidAxis part,uint raw)
    {
        var now=Signed(part,raw);if(now<part.Min||now>part.Max)yield break;
        var angle=(now-part.Min)*360/(part.Max-part.Min+1);
        if(angle is >270 or <90)yield return "Joy_POV1Up";if(angle is >0 and <180)yield return "Joy_POV1Right";if(angle is >90 and <270)yield return "Joy_POV1Down";if(angle>180)yield return "Joy_POV1Left";
    }
}

/// <summary>Puts a device's reports together into what it holds as a whole. A report says nothing about the controls of the others, so those keep what they said last.</summary>
sealed class InputReader(IReadOnlyList<HidAxis> axes,IReadOnlyList<HidButtons> buttons)
{
    // By button group or hat: what was down when it was heard last.
    readonly Dictionary<object,string[]> down=[];
    /// <summary>Parts that were not heard yet, or not since a report was lost. An axis that was never heard has no place to have moved from, so it is not one of them.</summary>
    readonly HashSet<object> unsure=[..buttons.Cast<object>(),..axes.Where(x=>x.Usage==InputReports.Hat).Cast<object>()];
    readonly Dictionary<string,double> places=[];

    /// <summary>Null for a report with none of the known controls. AfterGap: a part is heard for the first time, or again after something was missed, so what it says is no new press or move.</summary>
    public InputReport? Take(long at,INativeReport report)
    {
        var groups=buttons.Where(x=>x.Report==report.Id).ToArray();var parts=axes.Where(x=>x.Report==report.Id).ToArray();if(groups.Length+parts.Length==0)return null;
        var gap=false;
        bool Heard(object part,bool answered){if(answered)gap|=unsure.Remove(part);else unsure.Add(part);return answered;}
        foreach(var group in groups){var now=report.Buttons(group.Collection);if(Heard(group,now!=null))down[group]=[..now!.Where(x=>x>=group.First&&x<=group.Last).Select(x=>"Joy_"+x)];}
        foreach(var part in parts)
        {
            var raw=report.Value(part.Usage,part.Collection);if(!Heard(part,raw!=null))continue;
            if(part.Usage==InputReports.Hat)down[part]=[..InputReports.Directions(part,raw!.Value)];else places[part.Token]=InputReports.Place(part,raw!.Value);
        }
        return new(at,down.Values.SelectMany(x=>x).ToHashSet(),new Dictionary<string,double>(places),gap);
    }
    /// <summary>Reports were lost, so nothing is known until each is heard again.</summary>
    public void Lost(){unsure.UnionWith(buttons.Cast<object>());unsure.UnionWith(axes.Cast<object>());}
}

/// <summary>Holds reports until they are taken. A slow reader loses the oldest, never the newest.</summary>
sealed class InputQueue
{
    internal const int Limit=256;
    readonly Lock gate=new();
    readonly Queue<InputReport> reports=[];
    bool gap;
    public void Add(InputReport report){lock(gate){if(reports.Count==Limit){reports.Dequeue();gap=true;}reports.Enqueue(report);}}
    public InputReport? Next(){lock(gate){if(!reports.TryDequeue(out var report))return null;var after=gap||report.AfterGap;gap=false;return report with{AfterGap=after};}}
}

/// <summary>From a device's raw reports to one whole state at a time. Windows' part is only to read the bytes.</summary>
sealed class InputFeed(IReadOnlyList<HidAxis> axes,IReadOnlyList<HidButtons> buttons)
{
    readonly InputReader state=new(axes,buttons);
    readonly InputQueue reports=new();
    /// <summary>Null: a report came that cannot be used.</summary>
    public void Hear(long at,INativeReport? report){if(report==null)state.Lost();else if(state.Take(at,report) is {} whole)reports.Add(whole);}
    public InputReport? Next()=>reports.Next();
}
