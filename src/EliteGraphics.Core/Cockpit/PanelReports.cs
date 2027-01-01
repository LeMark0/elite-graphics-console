namespace EliteGraphics.Core.Cockpit;

/// <summary>The PZ55 input report: a zero, then 13 switches, five selector contacts and two lever contacts from the lowest bit up.</summary>
static class PanelReports
{
    static readonly string[] order=DeviceTypes.Pz55.Controls.Where(x=>x.Kind!=ControlKind.Lever).Select(x=>x.Id).ToArray();
    const int switches=13,detents=5,leverUp=1<<18,leverDown=1<<19;

    /// <summary>Null for a report that is not a PZ55 position. An all-zero one is a gap in the data, not every switch going off.</summary>
    public static IReadOnlyDictionary<string,Position>? Decode(ReadOnlySpan<byte> report)
    {
        if(report.Length!=4||report[0]!=0)return null;
        var bits=report[1]|report[2]<<8|report[3]<<16;
        if(bits==0||bits>>20!=0)return null;
        var positions=new Dictionary<string,Position>();
        static Position Is(bool on)=>on?Position.On:Position.Off;
        for(var i=0;i<switches;i++)positions[order[i]]=Is((bits>>i&1)==1);
        // Between stops no contact, or two, may be closed. That is not a position yet.
        var selector=bits>>switches&31;var settled=int.PopCount(selector)==1;
        for(var i=0;i<detents;i++)positions[order[switches+i]]=settled?Is(selector==1<<i):Position.Unknown;
        positions["GEAR"]=(bits&(leverUp|leverDown)) switch{leverDown=>Position.On,leverUp=>Position.Off,_=>Position.Unknown};
        return positions;
    }
}
