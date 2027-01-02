using System.Globalization;
using System.Windows;
using System.Windows.Media;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>Face: a side of the box. Recess: a hole or a frame. Line: a thin line. Printed: a line of the lettering. Part: what a hand moves. Raised: the end of a switch that stands out. Absent: a part whose place is not known.</summary>
internal enum PanelTone { Front, Top, Side, Grip, Recess, Line, Printed, Part, Raised, Absent }
internal sealed record PanelShape(PanelTone Tone,Geometry Shape);
/// <summary>Look: how the plate lies there, so that the lettering lies on it.</summary>
internal sealed record PanelWord(Point At,double Size,string Text,Matrix Look);

/// <summary>
/// An original drawing of the PZ55: a case with a flat top whose face leans back. It is turned a little to the right, so that its left wall shows and its long edges rise to the right. One small camera looks at every part, so they agree with each other.
/// The plate is 645 by 192 units, in the proportions of the maker’s layout diagram. Depth counts towards the eye.
/// </summary>
internal static class PanelArt
{
    public const double Width=645,Height=192;
    const double turn=24*Math.PI/180,above=10*Math.PI/180,lean=16*Math.PI/180,far=2300,back=84,upper=45.5,lower=143,dialX=85,dialY=92;
    /// <summary>A point of the room: to the right, up, and towards the pilot, from the middle of the plate.</summary>
    static Point Room(double right,double up,double front)
    {
        double near=front*Math.Cos(turn)-right*Math.Sin(turn),grow=far/(far-near*Math.Cos(above)-up*Math.Sin(above));
        return new((right*Math.Cos(turn)+front*Math.Sin(turn))*grow+Width/2,(near*Math.Sin(above)-up*Math.Cos(above))*grow+Height/2);
    }
    /// <summary>A point of the plate, or over it by z.</summary>
    public static Point See(double x,double y,double z=0)=>Room(x-Width/2,(Height/2-y)*Math.Cos(lean)+z*Math.Sin(lean),(y-Height/2)*Math.Sin(lean)+z*Math.Cos(lean));
    /// <summary>A point of the case behind the plate: along it, down from its top edge, and back from there.</summary>
    static Point Case(double x,double down,double behind)=>Room(x-Width/2,(Height/2-down)*Math.Cos(lean),-Height/2*Math.Sin(lean)-behind);
    /// <summary>The plate around a point, as a matrix: where one step to the right and one step down lead on the page.</summary>
    static Matrix Look(double x,double y){var (at,right,down)=(See(x,y),See(x+1,y),See(x,y+1));return new(right.X-at.X,right.Y-at.Y,down.X-at.X,down.Y-at.Y,0,0);}
    /// <summary>The whole case as it stands on the page.</summary>
    public static IReadOnlyList<Point> Outline{get;}=Hull([See(0,0),See(Width,0),See(Width,Height),See(0,Height),Case(0,0,back),Case(Width,0,back),Case(0,Height,back)]);
    public static Rect Bounds{get;}=new(new Point(Outline.Min(x=>x.X)-3,Outline.Min(x=>x.Y)-10),new Point(Outline.Max(x=>x.X)+3,Outline.Max(x=>x.Y)+3));

    static readonly Dictionary<string,double> columns=new(){["BAT"]=213.5,["ALT"]=249,["AVIONICS"]=298,["FUEL_PUMP"]=338.7,["DE_ICE"]=379.3,["PITOT_HEAT"]=420,["COWL"]=153,["PANEL"]=216.5,["BEACON"]=257,["NAV"]=297.5,["STROBE"]=338,["TAXI"]=378.5,["LANDING"]=419};
    public static readonly string[] Above=["BAT","ALT","AVIONICS","FUEL_PUMP","DE_ICE","PITOT_HEAT"],Below=["COWL","PANEL","BEACON","NAV","STROBE","TAXI","LANDING"];
    static readonly Dictionary<string,(double Turn,Point Word,string Print)> stops=new(){["IGNITION.OFF"]=(-146,new(17,51),"OFF"),["IGNITION.R"]=(-118,new(49,22),"R"),["IGNITION.L"]=(-90,new(85,14),"L"),["IGNITION.BOTH"]=(-61,new(146,22),"BOTH/ ALL"),["IGNITION.START"]=(-30,new(163,58),"START")};
    public static string Printed(string stop)=>stops[stop].Print;
    public static Matrix LookOf(string stop)=>Look(stops[stop].Word.X,stops[stop].Word.Y);

    static Rect Field(string id)
    {
        var (x,y,w,h)=id switch
        {
            "GEAR"=>(530d,13d,78d,172d),"IGNITION.OFF"=>(0d,38d,41d,27d),"IGNITION.R"=>(33d,9d,35d,28d),"IGNITION.L"=>(69.5,2d,31d,29d),"IGNITION.BOTH"=>(103d,8d,84d,28.5),"IGNITION.START"=>(133d,44d,57d,27d),
            "BAT" or "ALT"=>(columns[id]-17.1,1d,34.2,102d),_=>(columns[id]-19.4,Above.Contains(id)?1:104.5,38.8,Above.Contains(id)?102:86.5)
        };
        return new(x,y,w,h);
    }
    /// <summary>The plate around one control, as its four corners on the page. No two share a place, and the words of the selector are inside theirs. What stands out of the plate goes before it.</summary>
    public static Point[] Hit(string id)=>Corners(Field(id));
    static Point[] Corners(Rect at)=>[See(at.Left,at.Top),See(at.Right,at.Top),See(at.Right,at.Bottom),See(at.Left,at.Bottom)];
    /// <summary>A point of a control: 0 to 1 from left to right and from top to bottom.</summary>
    public static Point Within(string id,double across,double down){var at=Field(id);return See(at.X+at.Width*across,at.Y+at.Height*down);}
    /// <summary>A frame around what moves, clear of the lettering.</summary>
    public static Geometry Around(string id,double room)=>id=="GEAR"?Rounded(533-room,62-room,604+room,134+room,4,0):Rounded(columns[id]-15.4-room,Center(id)-31-room,columns[id]+15.4+room,Center(id)+32.4+room,3.5,0);
    static double Center(string id)=>Above.Contains(id)?upper:lower;
    /// <summary>The place of the mark for an unsaved change, on the corner of the printed frame and clear of its word.</summary>
    public static Point Corner(string id)=>id=="GEAR"?See(601,58):See(columns[id]+(id=="BAT"?-18.5:18.4),Above.Contains(id)?7:106.5);
    /// <summary>Where the line of an action ends: in the middle of its control, outside the box and clear of the lettering.</summary>
    public static Point Anchor(string id)=>id.StartsWith("IGNITION",StringComparison.Ordinal)?See(dialX,0):id=="GEAR"?See(568.5,Height):See(columns[id],Above.Contains(id)?0:Height);

    // ---- Shapes

    static Geometry Path(IEnumerable<Point> points,bool closed=true)
    {
        var all=points.ToArray();var shape=new StreamGeometry();using(var pen=shape.Open()){pen.BeginFigure(all[0],closed,closed);pen.PolyLineTo(all[1..],true,true);}shape.Freeze();return shape;
    }
    static Geometry Box(double x0,double y0,double x1,double y1,double top,double bottom)=>Path([See(x0,y0,top),See(x1,y0,top),See(x1,y1,bottom),See(x0,y1,bottom)]);
    static Point Turned(double x,double y,double radius,double angle,double z)=>See(x+radius*Math.Cos(angle*Math.PI/180),y+radius*Math.Sin(angle*Math.PI/180),z);
    static Geometry Disc(double x,double y,double radius,double z)=>Path(Enumerable.Range(0,60).Select(i=>Turned(x,y,radius,i*6,z)));
    static Geometry Rounded(double x0,double y0,double x1,double y1,double radius,double z)=>Path(new[]{(x1-radius,y0+radius,-90),(x1-radius,y1-radius,0),(x0+radius,y1-radius,90),(x0+radius,y0+radius,180)}.SelectMany(c=>Enumerable.Range(0,6).Select(i=>Turned(c.Item1,c.Item2,radius,c.Item3+i*18,z))));
    /// <summary>A round part that stands out of the plate: its foot, its face and the wall between them.</summary>
    static Geometry Drum(double x,double y,double radius,double from,double to)=>Path(Hull([..Enumerable.Range(0,48).SelectMany(i=>new[]{Turned(x,y,radius,i*7.5,from),Turned(x,y,radius,i*7.5,to)})]));
    /// <summary>The outline around a set of points.</summary>
    static Point[] Hull(Point[] all)
    {
        static double Turn(Point a,Point b,Point c)=>(b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X);
        Point[] Side(IEnumerable<Point> way){var side=new List<Point>();foreach(var point in way){while(side.Count>1&&Turn(side[^2],side[^1],point)<=0)side.RemoveAt(side.Count-1);side.Add(point);}return [..side.SkipLast(1)];}
        var sorted=all.OrderBy(x=>x.X).ThenBy(x=>x.Y).ToArray();return [..Side(sorted),..Side(sorted.Reverse())];
    }
    static Geometry Rule(double x0,double y0,double x1,double y1,double z=0)=>Path([See(x0,y0,z),See(x1,y1,z)],false);
    static Geometry Frame(double x0,double x1,double y0,double y1,double word){var middle=(x0+x1)/2;return Path([See(middle-word,y0),See(x0,y0),See(x0,y1),See(x1,y1),See(x1,y0),See(middle+word,y0)],false);}

    public static IReadOnlyList<PanelShape> Body{get;}=MakeBody();
    static PanelShape[] MakeBody()
    {
        var all=new List<PanelShape>();void Add(PanelTone tone,Geometry shape)=>all.Add(new(tone,shape));
        // The left wall. Its back edge has the two cut-outs of the bracket.
        Add(PanelTone.Side,Path([Case(0,0,0),Case(0,0,back),Case(0,44,back),Case(0,52,back-17),Case(0,112,back-17),Case(0,120,back),Case(0,Height-22,back),Case(0,Height,back-26),See(0,Height)]));
        // The flat top, set back between its two ends.
        Add(PanelTone.Top,Path([See(0,0),Case(0,0,back),Case(66,0,back),Case(76,0,back-20),Case(Width-76,0,back-20),Case(Width-66,0,back),Case(Width,0,back),See(Width,0)]));
        foreach(var x in new[]{34d,150,Width-150,Width-34})Add(PanelTone.Line,Path(Enumerable.Range(0,24).Select(i=>Case(x+5*Math.Cos(i*Math.PI/12),0,38+4*Math.Sin(i*Math.PI/12)))));
        foreach(var y in new[]{38d,148})Add(PanelTone.Line,Path(Enumerable.Range(0,24).Select(i=>Case(0,y+5*Math.Sin(i*Math.PI/12),back-28+4*Math.Cos(i*Math.PI/12)))));
        // Two thumbscrews stand on it.
        Point On(double x,double angle,double wide,double high)=>Room(x-Width/2+wide*Math.Cos(angle),Height/2*Math.Cos(lean)+high,-Height/2*Math.Sin(lean)-36+wide*Math.Sin(angle));
        foreach(var x in new[]{258d,352})foreach(var (wide,low,high) in new[]{(3.5,0d,5d),(6.5,5,16)})
        {
            var ring=Enumerable.Range(0,24).Select(i=>i*Math.PI/12).ToArray();Add(PanelTone.Side,Path(Hull([..ring.SelectMany(a=>new[]{On(x,a,wide,low),On(x,a,wide,high)})])));if(wide>4)Add(PanelTone.Grip,Path(ring.Select(a=>On(x,a,wide,high))));
        }
        Add(PanelTone.Front,Rounded(0,0,Width,Height,5,0));Add(PanelTone.Line,Rounded(3.5,3.5,Width-3.5,Height-3.5,3.5,0));
        // Screws with round heads hold the corners of the plate.
        foreach(var (x,y) in new[]{(9.5,9.5),(9.5,Height-9.5),(Width-9.5,9.5),(Width-9.5,Height-9.5)}){Add(PanelTone.Side,Drum(x,y,6,0,7));Add(PanelTone.Grip,Disc(x,y,6,7));Add(PanelTone.Line,Path(Enumerable.Range(0,6).Select(i=>Turned(x,y,2.8,i*60,7))));}
        Add(PanelTone.Printed,Frame(columns["BAT"]-18.5,columns["ALT"]+18.5,7,85,17.5));foreach(var id in Above.Skip(2))Add(PanelTone.Printed,Frame(columns[id]-18.2,columns[id]+18.2,7,85,7.5));
        foreach(var id in Below)Add(PanelTone.Printed,Frame(columns[id]-18.2,columns[id]+18.2,106.5,180,id=="COWL"?13.5:7.5));
        // The lights are one group, and the plate ties them together.
        for(var i=1;i<Below.Length;i++)Add(PanelTone.Printed,Rule(i==1?190:columns[Below[i-1]]+18.2,lower,columns[Below[i]]-18.2,lower));
        Add(PanelTone.Printed,Rule(119,29.4,173,29.4));foreach(var (a,b,c,d) in new[]{(485d,46d,485d,68d),(551,38.5,568.5,38.5),(568.5,31,568.5,46),(568.5,151,568.5,167)})Add(PanelTone.Printed,Rule(a,b,c,d));
        Add(PanelTone.Printed,Path([See(474,68),See(496,68),See(520,113),See(514,126),See(456,126),See(450,113)]));foreach(var (x,y) in new[]{(485d,80d),(465.5,114),(504.5,114)})Add(PanelTone.Recess,Disc(x,y,7.4,1));
        Add(PanelTone.Recess,Rounded(554,48,583,148,8,0));Add(PanelTone.Line,Rounded(559,52,578,144,5,0));return [..all];
    }
    /// <summary>The three lamps of the gear. The console does not switch them, so they stay dark.</summary>
    public static Point[] Lamps{get;}=Corners(new(450,66,70,62));
    public static IReadOnlyList<PanelWord> Words{get;}=MakeWords();
    static PanelWord[] MakeWords()
    {
        var all=new List<PanelWord>();void Say(double x,double y,double size,string text)=>all.Add(new(See(x,y),size,text,Look(x,y)));
        Say(231.25,7,8.4,"MASTER");Say(columns["BAT"],92,8.4,"BAT.");Say(columns["ALT"],92,8.4,"ALT.");foreach(var id in Above.Skip(2))Say(columns[id],7,8.4,"ON");
        foreach(var (id,a,b) in new[]{("AVIONICS","AVIONICS","MASTER"),("FUEL_PUMP","FUEL","PUMP"),("PITOT_HEAT","PITOT","HEAT")}){Say(columns[id],90.2,7.9,a);Say(columns[id],97.2,7.9,b);}Say(columns["DE_ICE"],92,8.4,"DE-ICE");
        foreach(var id in Below){Say(columns[id],106.5,8.4,id=="COWL"?"CLOSE":"ON");Say(columns[id],186.6,8.4,id=="NAV"?"NAV.":id);}
        for(var i=0;i<6;i++)Say(184.5,lower-20+8*i,7.9,"LIGHTS"[i].ToString());
        Say(485,93.5,8.4,"N");Say(478,114.5,8.4,"L");Say(492.3,114.5,8.4,"R");Say(509,38.5,10,"LANDING GEAR");Say(568.5,24,10,"GEAR UP");Say(568.5,175,10,"GEAR DOWN");return [..all];
    }

    static readonly Dictionary<(string,Position),PanelShape[]> made=[];
    public static IReadOnlyList<PanelShape> Of(string id,Position position)=>made.TryGetValue((id,position),out var shapes)?shapes:made[(id,position)]=id=="GEAR"?Lever(position):Rocker(columns[id],Above.Contains(id)?upper:lower,position);
    /// <summary>On is pressed in at the top, so the lower end stands out. Without a report the face is even and leans neither way. The side shows how far each end stands out.</summary>
    static PanelShape[] Rocker(double x,double y,Position position)
    {
        double a=x-10.6,b=x+10.6,top=y-28,bottom=y+28;PanelShape[] well=[new(PanelTone.Recess,Rounded(x-14.6,y-31,x+14.6,y+32,2.5,0)),new(PanelTone.Recess,Box(a-1.2,top-1.2,b+1.2,bottom+1.2,0,0))];
        // The side of the rocker, from one end to the other along its edge.
        PanelShape Flank(params (double Y,double Z)[] edge)=>new(PanelTone.Side,Path([See(a,top),..edge.Select(p=>See(a,p.Y,p.Z)),See(a,bottom)]));
        return position switch
        {
            Position.On=>[..well,Flank((top,2),(y-2,8),(bottom-8,25),(bottom,15)),new(PanelTone.Part,Path([See(a,top,2),See(b,top,2),See(b,y-2,8),See(b,bottom-8,25),See(a,bottom-8,25),See(a,y-2,8)])),new(PanelTone.Raised,Box(a,bottom-8,b,bottom,25,15)),new(PanelTone.Line,Rule(a,y-2,b,y-2,8))],
            Position.Off=>[..well,Flank((top,15),(top+8,25),(y+2,8),(bottom,2)),new(PanelTone.Raised,Box(a,top,b,top+8,15,25)),new(PanelTone.Part,Path([See(a,top+8,25),See(b,top+8,25),See(b,y+2,8),See(b,bottom,2),See(a,bottom,2),See(a,y+2,8)])),new(PanelTone.Line,Rule(a,y+2,b,y+2,8))],
            _=>[..well,Flank((top,11),(bottom,11)),new(PanelTone.Part,Box(a,top,b,bottom,11,11))]
        };
    }
    /// <summary>A drum on its side at the end of a stem that runs in a slot. Down is on.</summary>
    static PanelShape[] Lever(Position position)
    {
        if(position==Position.Unknown)return [new(PanelTone.Absent,Path([See(541,74),See(596,74),See(596,122),See(541,122)]))];
        // The drum turns around a line that runs across the plate. The eye sees its round end on the left.
        var y=position==Position.On?116:80;Point Rim(double x,double angle)=>See(x,y+22*Math.Sin(angle*Math.PI/180),30+22*Math.Cos(angle*Math.PI/180));
        var round=Enumerable.Range(0,60).Select(i=>i*6d).ToArray();
        return [new(PanelTone.Side,Path(Hull([..new[]{562d,575}.SelectMany(x=>new[]{-9d,9}.SelectMany(d=>new[]{See(x,y+d,1),See(x,y+d,14)}))]))),new(PanelTone.Part,Path(Hull([..round.SelectMany(x=>new[]{Rim(541,x),Rim(592,x)})]))),new(PanelTone.Grip,Path(round.Select(x=>Rim(541,x)))),..new[]{549d,555,573,579,586}.Select(x=>new PanelShape(PanelTone.Line,Path(Enumerable.Range(0,28).Select(i=>Rim(x,-76+i*6)),false)))];
    }
    /// <summary>Whether a point of the page lies on a control as it is drawn.</summary>
    public static bool Covers(string id,Position position,Point point)=>Of(id,position).Any(x=>x.Tone!=PanelTone.Line&&x.Shape.FillContains(point));
    /// <summary>The selector without its positions.</summary>
    public static bool OnDial(Point point)=>disc.Concat(knob).Any(x=>x.Tone!=PanelTone.Line&&x.Shape.FillContains(point));
    public static Geometry Mark(string stop)=>marks[stop];
    static readonly Dictionary<string,Geometry> marks=stops.ToDictionary(x=>x.Key,x=>Bar(x.Value.Turn,53,60,1.9,0));
    static Geometry Bar(double turn,double from,double to,double half,double z){double c=Math.Cos(turn*Math.PI/180),s=Math.Sin(turn*Math.PI/180);Point At(double r,double w)=>See(dialX+c*r-s*w,dialY+s*r+c*w,z);return Path([At(from,half),At(to,half),At(to,-half),At(from,-half)]);}
    static readonly PanelShape[] disc=[new(PanelTone.Side,Drum(dialX,dialY,44,0,9)),new(PanelTone.Grip,Disc(dialX,dialY,44,9)),new(PanelTone.Line,Disc(dialX,dialY,41,9))];
    static readonly PanelShape[] knob=
    [
        new(PanelTone.Side,Drum(dialX,dialY,28,9,31)),
        // The grooves run down the wall that the eye sees.
        ..new[]{135,180,225}.SelectMany(x=>new[]{x-8d,x+8}).Concat([98,262]).Select(x=>new PanelShape(PanelTone.Line,Path([Turned(dialX,dialY,28,x,9),Turned(dialX,dialY,28,x,31)],false))),
        new(PanelTone.Grip,Path(Enumerable.Range(0,8).SelectMany(i=>new[]{(-15d,28d),(-8,28),(-6,23),(0,19.6),(6,23),(8,28),(15,28),(22.5,28)}.Select(x=>Turned(dialX,dialY,x.Item2,45*i-90+x.Item1,31))))),new(PanelTone.Line,Disc(dialX,dialY,15,31))
    ];
    /// <summary>The selector. Its pointer is there only when the panel said where it stands.</summary>
    public static IReadOnlyList<PanelShape> Dial(string? stop)=>stop==null?[..disc,..knob]:[..disc,new(PanelTone.Part,Bar(stops[stop].Turn,27,51,4.4,13)),..knob];
}
