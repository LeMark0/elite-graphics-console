using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using EliteGraphics.Core.Cockpit;
using InputDevice=EliteGraphics.Core.Cockpit.InputDevice;

namespace EliteGraphics.App.Cockpit;

/// <summary>One input as a row beside the drawing: which way the control goes and what that does in Elite.</summary>
public sealed class InputKey : PickKey
{
    static DependencyProperty Register<T>(string name,T value)=>DependencyProperty.Register(name,typeof(T),typeof(InputKey),new PropertyMetadata(value));
    public static readonly DependencyProperty AssignedProperty=Register(nameof(Assigned),false),UnsavedProperty=Register(nameof(Unsaved),false),HotProperty=Register(nameof(Hot),false),DoesProperty=Register(nameof(Does),""),MoreProperty=Register(nameof(More),"");
    public required DeviceInput Input{get;init;}
    public required string Way{get;init;}
    /// <summary>Stands left of the device, so it reads towards it.</summary>
    public required bool Mirrored{get;init;}
    public Geometry? Glyph=>InputWays.Glyph(Way);
    public string Word=>InputWays.Word(Way);
    public string Does{get=>(string)GetValue(DoesProperty);set=>SetValue(DoesProperty,value);}
    public string More{get=>(string)GetValue(MoreProperty);set=>SetValue(MoreProperty,value);}
    /// <summary>The pointer or the keyboard is on this row or on its control. Both light up together.</summary>
    public bool Hot{get=>(bool)GetValue(HotProperty);set=>SetValue(HotProperty,value);}
    public bool Assigned{get=>(bool)GetValue(AssignedProperty);set=>SetValue(AssignedProperty,value);}
    public bool Unsaved{get=>(bool)GetValue(UnsavedProperty);set=>SetValue(UnsavedProperty,value);}
    public bool Unsure=>Input.Certainty==Certainty.Unsure;
}

/// <summary>The ways one control can go.</summary>
internal static class InputWays
{
    static readonly Dictionary<string,Geometry> glyphs=new(){["up"]=Shape("M 5,1 L 10,9 0,9 Z"),["right"]=Shape("M 1,0 L 9,5 1,10 Z"),["down"]=Shape("M 0,1 L 10,1 5,9 Z"),["left"]=Shape("M 9,0 L 9,10 1,5 Z"),["across"]=Shape("M 4,1 L 4,9 0,5 Z M 7,1 L 11,5 7,9 Z"),["along"]=Shape("M 1,4 L 5,0 9,4 Z M 1,7 L 9,7 5,11 Z"),["turn"]=Shape("M 9.6,5.6 A 4.6,4.6 0 1 1 7.6,1.8 L 6.7,3.1 A 3,3 0 1 0 8,5.6 Z M 5.9,0 L 10.6,1.1 7.2,4.6 Z")};
    static Geometry Shape(string path){var shape=Geometry.Parse(path);shape.Freeze();return shape;}
    public static Geometry? Glyph(string way)=>glyphs.GetValueOrDefault(way);
    public static string Name(string way)=>way switch{"up"=>"Up","right"=>"Right","down"=>"Down","left"=>"Left","across"=>"Left and right","along"=>"Forward and back","turn"=>"Twist","press"=>"Press","first"=>"First stage","second"=>"Second stage","1" or "2" or "3"=>"Mode "+way,_=>Printed(way)?way:""};
    /// <summary>A way without an arrow is written out.</summary>
    public static string Word(string way)=>way switch{"press"=>"press","first"=>"1st","second"=>"2nd","1" or "2" or "3"=>way,_=>Printed(way)?way:""};
    /// <summary>The two sides of a switch in the base of an X52 stick have their own printed names.</summary>
    public static bool Printed(string way)=>way is ['T',>='1' and <='6'];
}

internal enum Side { Left, Right, CloseUp }
/// <summary>One physical control and everything it can send. Without a name it is a row of switches whose sides have names of their own, and each side is drawn and pressed on its own.</summary>
internal sealed record Station(string Id,string Name,Side Side,params (string Input,string Way)[] Inputs);

/// <summary>
/// The device as a pilot sees it, with a line from every control to what it does. A close-up shows the side that faces away.
/// Beside an open question only the device stays, with one line to the chosen control.
/// </summary>
public sealed class DeviceMap : Panel
{
    static (string,string)[] Hat(string id)=>[(id+".UP","up"),(id+".RIGHT","right"),(id+".DOWN","down"),(id+".LEFT","left")];
    static (string,string)[] Roller(string up,string press,string down)=>[(up,"up"),(press,"press"),(down,"down")];
    static readonly Station[] stick=
    [
        new("A","A",Side.Left,("A","")),new("POV","POV",Side.Left,Hat("POV")),new("C","C mini stick",Side.Left,("C","press"),("C.X","across"),("C.Y","along")),new("STICK","Whole stick",Side.Left,("STICK.X","across"),("STICK.Y","along"),("TWIST","turn")),
        new("H1","H1",Side.Right,Hat("H1")),new("B","B",Side.Right,("B","")),new("H2","H2",Side.Right,Hat("H2")),
        new("TRIGGER","Trigger",Side.CloseUp,("TRIGGER","")),new("D","D",Side.CloseUp,("D","")),new("LEVER","Pinky lever",Side.CloseUp,("LEVER",""))
    ];
    static readonly Station[] throttle=
    [
        new("SLIDER","Slider",Side.Left,("SLIDER","")),new("THROTTLE","Whole handle",Side.Left,("THROTTLE","")),new("MOUSE","Mouse button",Side.Left,("MOUSE","")),
        new("MFD.START","Start / Stop",Side.Left,("MFD.START","")),new("MFD.FUNCTION","Function",Side.Left,Roller("MFD.PGUP","MFD.FUNCTION","MFD.PGDN")),new("MFD.RESET","Reset",Side.Left,("MFD.RESET","")),new("MFD.SELECT","Select",Side.Left,Roller("MFD.UP","MFD.SELECT","MFD.DOWN")),
        new("E","E",Side.Right,("E","")),new("ROTARY.E","E rotary",Side.Right,("ROTARY.E","")),new("D","D",Side.Right,("D","")),new("ROTARY.I","i rotary",Side.Right,("ROTARY.I","")),new("I","i",Side.Right,("I","")),
        new("HAT","Hat",Side.CloseUp,Hat("HAT")),new("WHEEL","Wheel",Side.CloseUp,Roller("WHEEL.UP","WHEEL.PRESS","WHEEL.DOWN"))
    ];
    static readonly string[] plainKeys=["MFD.FUNCTION","MFD.START","MFD.RESET"];
    static readonly Station[] oldStick=
    [
        new("S.FIRE","Fire",Side.Left,("S.FIRE","")),new("S.HAT","Hat",Side.Left,Hat("S.HAT")),new("S.C","C",Side.Left,("S.C_BUTTON","")),new("S.STICK","Whole stick",Side.Left,("S.STICK.X","across"),("S.STICK.Y","along"),("S.TWIST","turn")),
        new("S.T","",Side.Left,("S.T1.UP","T1"),("S.T1.DOWN","T2"),("S.T2.UP","T3"),("S.T2.DOWN","T4"),("S.T3.UP","T5"),("S.T3.DOWN","T6")),
        new("S.A","A",Side.Right,("S.A","")),new("S.MODE","Mode",Side.Right,("S.MODE.1","1"),("S.MODE.2","2"),("S.MODE.3","3")),new("S.B","B",Side.Right,("S.B","")),new("S.POV","POV",Side.Right,Hat("S.POV")),
        new("S.TRIGGER","Trigger, two stages",Side.CloseUp,("S.TRIGGER","first"),("S.TRIGGER2","second")),new("S.LEVER","Pinky switch",Side.CloseUp,("S.LEVER",""))
    ];
    /// <summary>These cover most of the drawing, so a control near the pointer goes first.</summary>
    static readonly string[] whole=["STICK","S.STICK","THROTTLE"];
    /// <summary>What is drawn for one part of a device. Upright: a stick, higher than wide. Beside: the share of the width the right labels and the close-up get. Words: what the labels of the close-up need of it, in both text sizes. Free: how far the close-up may reach over the left edge of the main drawing.</summary>
    sealed record View(DeviceArt Main,DeviceArt Near,string NearName,IReadOnlyList<Station> Stations,bool Upright,double Beside,(double Small,double Large) Words,double Free);
    static View ViewOf(InputDevice device,DevicePart part)
    {
        var pro=device.Id==InputDevices.X52ProThrottle.Id;
        if(device.Id==InputDevices.X56Stick.Id)return new(DeviceArt.X56,DeviceArt.X56Right,"From the right",stick,true,.29,(146,184),190);
        if(part==DevicePart.Stick)return new(pro?DeviceArt.X52ProStick:DeviceArt.X52Stick,pro?DeviceArt.X52ProStickRight:DeviceArt.X52StickRight,"From the right",oldStick,true,.34,(174,206),58);
        // The three keys of the standard X52 stand in another order, and so do their labels.
        return new(pro?DeviceArt.X52Pro:DeviceArt.X52,DeviceArt.X52Fingers,"Finger side",pro?throttle:throttle.OrderBy(x=>Array.IndexOf(plainKeys,x.Id)).ToArray(),false,.31,default,0);
    }
    internal const string Nub="NUB";

    readonly Dictionary<string,InputKey> keys=[];
    IReadOnlyList<Station> stations=[];View view=ViewOf(InputDevices.X56Stick,DevicePart.Main);DeviceArt main=>view.Main;DeviceArt near=>view.Near;bool alone;string? hot;
    /// <summary>Where each control’s name stands and where its line starts.</summary>
    readonly Dictionary<string,(Point Name,bool Mirrored,double Width)> names=[];
    Matrix mainAt,nearAt;
    public event Action<DeviceInput>? Picked;
    public event Action? NubPressed;
    public IReadOnlyDictionary<string,InputKey> Keys=>keys;
    internal string CloseUpName=>view.NearName;
    public string? Chosen{get;private set;}
    /// <summary>Only the device, for when a question is open beside it.</summary>
    public bool Alone{get=>alone;set{if(alone==value)return;alone=value;foreach(var key in keys.Values)key.Visibility=value?Visibility.Collapsed:Visibility.Visible;InvalidateMeasure();InvalidateVisual();}}
    internal Station? StationOf(string input)=>stations.FirstOrDefault(x=>x.Inputs.Any(y=>y.Input==input));

    public void Build(InputDevice device,DevicePart part=DevicePart.Main)
    {
        keys.Clear();Children.Clear();Chosen=hot=null;view=ViewOf(device,part);
        // A control the sources do not know on this model is not shown.
        stations=view.Stations.Select(x=>x with{Inputs=x.Inputs.Where(y=>device.Input(y.Input) is {Drawn:true}).ToArray()}).Where(x=>x.Inputs.Length>0).ToArray();
        AutomationProperties.SetName(this,device.Name+" controls");
        foreach(var station in stations)foreach(var (id,way) in station.Inputs)
        {
            var input=device.Input(id)!;var key=new InputKey{Input=input,Way=station.Inputs.Length>1?way:"",Mirrored=station.Side==Side.Left,GroupName="DeviceInput",HorizontalAlignment=station.Side==Side.Left?HorizontalAlignment.Right:HorizontalAlignment.Left,Visibility=alone?Visibility.Collapsed:Visibility.Visible};
            key.SetResourceReference(StyleProperty,"InputKeyStyle");key.Click+=(_,_)=>Picked?.Invoke(input);var drawn=Drawn(station,id);key.MouseEnter+=(_,_)=>Heat(drawn);key.MouseLeave+=(_,_)=>Heat(null);key.IsKeyboardFocusedChanged+=(_,e)=>Heat((bool)e.NewValue?drawn:null);keys[id]=key;Children.Add(key);
        }
        InvalidateVisual();
    }
    /// <summary>What is drawn for an input: its own shape, or that of its whole control.</summary>
    string Drawn(Station station,string input)=>Shape(input)!=null?input:station.Id;
    /// <summary>The control a shape belongs to.</summary>
    Station? Owner(string? shape)=>shape==null?null:stations.FirstOrDefault(x=>x.Id==shape||x.Inputs.Any(y=>y.Input==shape));
    /// <summary>An input of the device, or the mouse nub.</summary>
    public void Choose(string? input){Chosen=input is null or Nub?input:StationOf(input) is {} station?Drawn(station,input):null;InvalidateVisual();}

    // ---- Where everything stands

    sealed record Scale(double Text,double Name,double Row){public double Block(Station x)=>(x.Name.Length>0?Name+5:0)+Row*x.Inputs.Length;}
    Scale scale=new(13,12,20);
    protected override Size MeasureOverride(Size room)
    {
        var size=new Size(double.IsInfinity(room.Width)?815:room.Width,double.IsInfinity(room.Height)?462:room.Height);scale=size.Width>=1000?new(15,14,24):new(13,12,20);Plan(size);
        foreach(InputKey key in Children){key.FontSize=scale.Text;key.Measure(rows.TryGetValue(key.Input.Id,out var row)?row.Size:new Size());}
        return size;
    }
    protected override Size ArrangeOverride(Size size){Plan(size);foreach(InputKey key in Children)key.Arrange(rows.GetValueOrDefault(key.Input.Id));return size;}
    readonly Dictionary<string,Rect> rows=[];
    void Plan(Size room)
    {
        names.Clear();rows.Clear();double w=room.Width,h=room.Height;if(w<40||h<40)return;
        static Matrix At(double k,double x,double y)=>new(k,0,0,k,x,y);
        if(alone)
        {
            var k=view.Upright?Math.Min((w-60)/main.Width,(h-8)/main.Height):Math.Min((w-44)/main.Width,(h-50)/main.Height);mainAt=At(k,w-main.Width*k-16,h-main.Height*k-4);
            nearAt=At(view.Upright?Math.Min(h*.4/near.Height,(w-main.Width*k+view.Free*k)/near.Width):w*.48/near.Width,2,20);return;
        }
        var column=Math.Clamp(w*.186,136,240);var beside=w*view.Beside;
        var size=Math.Min((w-column-beside-26)/main.Width,(h-(view.Upright?6:20))/main.Height);mainAt=At(size,column+26+Math.Max(0,(w-column-beside-26-main.Width*size)/2),view.Upright?(h-main.Height*size)/2:16);
        var right=w-beside+18;double nearSize,nearX,nearY;
        IReadOnlyList<Station> Of(Side side)=>stations.Where(x=>x.Side==side).ToArray();
        if(view.Upright)
        {
            var used=Of(Side.Right).Sum(scale.Block)+Of(Side.Right).Count*10;var words=scale.Text>13?view.Words.Large:view.Words.Small;nearSize=Math.Min((beside-words)/near.Width,(h-used-26)/near.Height);nearX=right;nearY=h-near.Height*nearSize-2;
            Stack(Of(Side.CloseUp),nearX+near.Width*nearSize+20,w,false,nearY,h,nearAt=At(nearSize,nearX,nearY));
        }
        else
        {
            var under=Of(Side.CloseUp).Max(scale.Block)+12;nearSize=Math.Min((beside-12)/near.Width,(h-under-Of(Side.Right).Sum(x=>scale.Block(x)+10)-26)/near.Height);nearX=right-4;nearY=h-under-near.Height*nearSize;nearAt=At(nearSize,nearX,nearY);
            var x=right;foreach(var (station,part) in Of(Side.CloseUp).Zip([.46,.54])){var span=(w-right)*part;Put(station,x,x+span-6,false,nearY+near.Height*nearSize+10);x+=span;}
        }
        Stack(Of(Side.Left),0,column,true,2,h,mainAt);Stack(Of(Side.Right),right,w,false,2,nearY-scale.Name-14,mainAt);
    }
    /// <summary>Puts a column of labels as near to their controls as the room allows. The order is fixed, so that lines do not cross.</summary>
    void Stack(IReadOnlyList<Station> column,double from,double to,bool mirrored,double top,double bottom,Matrix at)
    {
        var gap=Math.Clamp((bottom-top-column.Sum(scale.Block))/Math.Max(1,column.Count-1),2,12);var y=new double[column.Count];var next=top;
        for(var i=0;i<y.Length;i++){y[i]=Math.Max(next,at.Transform(Anchor(column[i])).Y-(column[i].Name.Length>0?scale.Name+3:scale.Row));next=y[i]+scale.Block(column[i])+gap;}
        for(var i=y.Length-1;i>=0;i--){var limit=(i==y.Length-1?bottom:y[i+1]-gap)-scale.Block(column[i]);y[i]=Math.Max(top,Math.Min(y[i],limit));}
        for(var i=0;i<y.Length;i++)Put(column[i],from,to,mirrored,y[i]);
    }
    void Put(Station station,double from,double to,bool mirrored,double y)
    {
        names[station.Id]=(new(mirrored?to:from,y),mirrored,to-from);if(station.Name.Length>0)y+=scale.Name+5;
        foreach(var (id,_) in station.Inputs){rows[id]=new(mirrored?from:from-6,y,Math.Max(0,to-from+6),scale.Row);y+=scale.Row;}
    }
    ArtShape? Shape(string id)=>Find(main,id)??Find(near,id);
    static ArtShape? Find(DeviceArt art,string id)=>art.Shapes.FirstOrDefault(x=>x.Kind==ArtKind.Control&&x.Id==id);
    Point Anchor(Station x)=>Spot(x).Shape.Via;
    /// <summary>A control and where it stands. The far side is in the close-up.</summary>
    (ArtShape Shape,Matrix At) Spot(Station x)=>x.Side==Side.CloseUp?(Find(near,x.Id)!,nearAt):((Find(main,x.Id)??Find(main,x.Inputs[0].Input))!,mainAt);
    /// <summary>The line to a control. It stops short of it, so that nothing covers the control or what is printed on it.</summary>
    Point[] Way(Station station,params Point[] from){var (shape,at)=Spot(station);return shape.Via==shape.At?[..from,at.Transform(shape.At)]:[..from,at.Transform(shape.Via),at.Transform(shape.At)];}
    /// <summary>The controls a line runs over or touches, its own included.</summary>
    IEnumerable<string> Crossed(Point[] way)
    {
        foreach(var (art,at) in new[]{(main,mainAt),(near,nearAt)})
        {
            var back=at;back.Invert();
            foreach(var shape in art.Shapes.Where(x=>x.Kind==ArtKind.Control&&!whole.Contains(x.Id)))
                if(Enumerable.Range(1,way.Length-1).Any(i=>Enumerable.Range(0,81).Any(x=>shape.Shape!.FillContains(back.Transform(way[i-1]+(way[i]-way[i-1])*(x/80d)),2.5/at.M11,ToleranceType.Absolute))))yield return shape.Id;
        }
    }

    // ---- Drawing

    Brush Tone(string name)=>(Brush)FindResource(name);
    protected override void OnRender(DrawingContext draw)
    {
        draw.DrawRectangle(Brushes.Transparent,null,new(RenderSize));if(ActualWidth<40)return;
        Paint(draw,main,mainAt);Paint(draw,near,nearAt);
        Write(draw,CloseUpName,nearAt.Transform(new Point(0,0))+new Vector(0,-scale.Name-8),false,Tone("TextLabel"));
        if(!alone)
        {
            foreach(var station in stations.OrderBy(x=>x==Owner(Chosen)))Lead(draw,station);
        }
        // Beside a question there is one line, and only where it can reach its control freely.
        else if(Owner(Chosen) is {Side:Side.Right} station&&Way(station,new(ActualWidth,12),new(ActualWidth-18,12)) is var way&&!Crossed(way).Any())Line(draw,Tone("Amber"),1.8,way);
    }
    /// <summary>The line of one label, from its name to its control.</summary>
    Point[] Leader(Station station,double width)
    {
        var (name,mirrored,_)=names[station.Id];var y=name.Y+scale.Name+3.5;
        if(station.Name.Length==0){var middle=name.Y+scale.Row*station.Inputs.Length/2;return Way(station,new(name.X+(mirrored?5:-5),middle),new(name.X+(mirrored?10:-10),middle));}
        // Under the finger side there is no room beside the name, so its line starts on top.
        return !view.Upright&&station.Side==Side.CloseUp?Way(station,new Point(name.X+4,name.Y-1)):Way(station,new(name.X+(mirrored?-width:width),y),new(name.X+(mirrored?10:-10),y));
    }
    string NameOf(Station station)=>station.Name.Length==0?"":station.Name+(station.Inputs.All(x=>keys[x.Input].Unsure)?"  ·  not certain":"");
    void Lead(DrawingContext draw,Station station)
    {
        if(!names.TryGetValue(station.Id,out var label))return;
        var on=station==Owner(Chosen);var warm=station==Owner(hot);var tone=Tone(on?"Amber":warm?"Text":"TextMuted");
        var thick=on||warm?1.8:1.1;
        // Ways with printed names of their own are held together by a bracket.
        if(station.Name.Length==0){var (x,top,end)=(label.Name.X+(label.Mirrored?5:-5),label.Name.Y+4,label.Name.Y+scale.Row*station.Inputs.Length-4);var lip=label.Mirrored?-3:3;var clamp=new StreamGeometry();using(var pen=clamp.Open()){pen.BeginFigure(new(x+lip,top),false,false);pen.PolyLineTo([new(x,top),new(x,end),new(x+lip,end)],true,true);}draw.DrawGeometry(null,new Pen(tone,thick),clamp);}
        Line(draw,tone,thick,Leader(station,Write(draw,NameOf(station),label.Name,label.Mirrored,tone)));
    }
    /// <summary>Every line that touches a control or another line. There should be none.</summary>
    internal IReadOnlyList<string> Touching
    {
        get
        {
            if(alone)return [];
            var lines=stations.Where(x=>names.ContainsKey(x.Id)).Select(x=>(x.Id,Way:Leader(x,Words(NameOf(x),scale.Name,Brushes.White).Width))).ToArray();
            static double Turn(Point a,Point b,Point c)=>(b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X);
            static bool Cross(Point a,Point b,Point c,Point d)=>Turn(a,b,c)*Turn(a,b,d)<0&&Turn(c,d,a)*Turn(c,d,b)<0;
            static IEnumerable<(Point,Point)> Parts(Point[] way)=>way.Skip(1).Zip(way,(to,from)=>(from,to));
            return [..lines.SelectMany(x=>Crossed(x.Way).Select(y=>x.Id+" over "+y)),..lines.SelectMany((x,i)=>lines.Skip(i+1).Where(y=>Parts(x.Way).Any(a=>Parts(y.Way).Any(b=>Cross(a.Item1,a.Item2,b.Item1,b.Item2)))).Select(y=>x.Id+" across "+y.Id))];
        }
    }
    void Line(DrawingContext draw,Brush tone,double width,params Point[] way)
    {
        var line=new StreamGeometry();using(var pen=line.Open()){pen.BeginFigure(way[0],false,false);pen.PolyLineTo(way[1..],true,true);}line.Freeze();
        draw.PushOpacity(.8);draw.DrawGeometry(null,new Pen(Tone("Ink"),width+3){LineJoin=PenLineJoin.Round},line);draw.Pop();
        draw.DrawGeometry(null,new Pen(tone,width){LineJoin=PenLineJoin.Round},line);draw.DrawEllipse(tone,null,way[^1],2.2,2.2);
    }
    FormattedText Words(string text,double size,Brush tone)=>new(text,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(System.Windows.Documents.TextElement.GetFontFamily(this),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),size,tone,VisualTreeHelper.GetDpi(this).PixelsPerDip);
    double Write(DrawingContext draw,string text,Point at,bool mirrored,Brush tone){var words=Words(text,scale.Name,tone);draw.DrawText(words,new(mirrored?at.X-words.Width:at.X,at.Y));return words.Width;}

    /// <summary>Scan lines of the light. The panel is drawn with the same.</summary>
    internal static readonly Brush Scan=MakeScan();
    static Brush MakeScan(){var row=new DrawingBrush(new GeometryDrawing(new SolidColorBrush(Color.FromArgb(128,0,0,0)),null,new RectangleGeometry(new(0,0,6,1.3)))){TileMode=TileMode.Tile,Viewport=new(0,0,6,3.2),ViewportUnits=BrushMappingMode.Absolute,Viewbox=new(0,0,6,3.2),ViewboxUnits=BrushMappingMode.Absolute};row.Freeze();return row;}
    /// <summary>A dark body in scan lines, one bright outline around all of it, dim lines inside, and the controls lit.</summary>
    void Paint(DrawingContext draw,DeviceArt art,Matrix at)
    {
        var thin=Math.Max(1,.72/at.M11);Pen Edge(string tone,double width){var pen=new Pen(Tone(tone),width*thin){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};pen.Freeze();return pen;}
        var faces=art.Shapes.Where(x=>x.Kind is ArtKind.Body or ArtKind.Control).ToArray();draw.PushTransform(new MatrixTransform(at));
        foreach(var (width,light) in new[]{(15d,.05),(10,.07),(6,.13),(3.2,1)}){var rim=Edge("HoloRim",width);draw.PushOpacity(light);foreach(var face in faces)draw.DrawGeometry(null,rim,face.Shape);draw.Pop();}
        Pen line=Edge("HoloLine",1),faint=Edge("HoloFaint",.9),control=Edge("HoloControl",1.7),bright=Edge("Text",2),detail=Edge("HoloDetail",.9),dark=Edge("OnAmber",.9),strong=Edge("Amber",3);Brush body=Tone("HoloBody"),lit=Tone("HoloLit");Brush[] tones=[Tone("HoloTop"),Tone("HoloSide"),Tone("HoloGrip"),Tone("HoloRecess")];
        var on=false;var small=false;var letters=new List<(ArtShape Shape,bool On)>();
        foreach(var shape in art.Shapes)
            switch(shape.Kind)
            {
                case ArtKind.Line:draw.DrawGeometry(null,faint,shape.Shape);break;
                case ArtKind.Detail:draw.DrawGeometry(null,on?dark:small?detail:faint,shape.Shape);break;
                // What is printed comes last, so that no light lies over it.
                case ArtKind.Print or ArtKind.Letter:letters.Add((shape,on));break;
                default:
                    var single=shape.Kind==ArtKind.Control&&!whole.Contains(shape.Id);small=single&&shape.Id!=Nub;on=single&&shape.Id==Chosen;
                    draw.DrawGeometry(on?Tone("Amber"):body,null,shape.Shape);
                    var held=!single&&shape.Id.Length>0&&shape.Id==Chosen;if(on||held)foreach(var (width,light) in new[]{(14d,.08),(9,.12),(5,.2)}){draw.PushOpacity(held?light/2:light);draw.DrawGeometry(null,Glow(width),shape.Shape);draw.Pop();}if(!on){draw.DrawGeometry(small||held?lit:tones[shape.Tone],null,shape.Shape);draw.DrawGeometry(Scan,null,shape.Shape);}
                    // A whole handle is too big to fill, so it gets the light of a control and a strong edge.
                    draw.DrawGeometry(null,held?strong:on?control:small?shape.Id==hot?bright:control:shape.Id.Length>0&&shape.Id==hot?control:line,shape.Shape);break;
            }
        foreach(var (shape,solid) in letters)if(shape.Kind==ArtKind.Print)draw.DrawGeometry(Tone("HoloLetter"),null,shape.Shape);else Letters(draw,shape,at.M11,Tone(solid?"OnAmber":"HoloLetter"));
        draw.Pop();
        Pen Glow(double width){var pen=new Pen(Tone("Amber"),width/at.M11){LineJoin=PenLineJoin.Round};pen.Freeze();return pen;}
    }

    /// <summary>What is printed on the unit. It never gets smaller than can be read, and is left out where that would not fit.</summary>
    void Letters(DrawingContext draw,ArtShape shape,double size,Brush tone)
    {
        var print=shape.Print!;var words=Words(shape.Id,Math.Max(print.Size,(print.Ring?7:8)/size),tone);if(print.Limit>0&&words.Width>print.Limit)return;
        draw.PushTransform(new RotateTransform(print.Angle,shape.At.X,shape.At.Y));draw.DrawText(words,new(shape.At.X-words.Width/2,shape.At.Y-words.Height/2));
        if(print.Ring){var r=Math.Max(words.Width,words.Height*.72)/2+2;draw.DrawEllipse(null,new Pen(tone,.8/size),shape.At,r,r);}draw.Pop();
    }

    // ---- Pressing the drawing

    const double Reach=13;
    /// <summary>The control under the pointer. A small one may be missed by a little, unless the pointer is on another.</summary>
    (string Id,Matrix At,ArtShape Shape)? Under(Point point)
    {
        (string,Matrix,ArtShape)? found=null;var best=Reach;
        foreach(var (art,at) in new[]{(near,nearAt),(main,mainAt)})
        {
            if(!at.HasInverse)continue;var back=at;back.Invert();var inside=back.Transform(point);
            foreach(var shape in art.Shapes.Reverse())
            {
                if(shape.Kind!=ArtKind.Control||shape.Id!=Nub&&Owner(shape.Id)==null)continue;
                var big=whole.Contains(shape.Id);if(shape.Shape!.FillContains(inside)){if(!big)return(shape.Id,at,shape);if(best==Reach)found=(shape.Id,at,shape);continue;}
                if(big)continue;
                var bounds=shape.Shape.Bounds;var far=(new Point(Math.Clamp(inside.X,bounds.Left,bounds.Right),Math.Clamp(inside.Y,bounds.Top,bounds.Bottom))-inside).Length*at.M11;
                if(far<best){best=far;found=(shape.Id,at,shape);}
            }
        }
        return found;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);var under=Under(e.GetPosition(this));Cursor=under==null?null:Cursors.Hand;if(under?.Id==hot)return;
        Heat(under?.Id);ToolTip=hot==Nub?"Mouse nub":Owner(hot) is {} station?string.Join("\n",station.Inputs.Where(x=>station.Id==hot||x.Input==hot).Select(x=>(InputWays.Name(x.Way) is {Length:>0} way&&station.Inputs.Length>1?way+": ":"")+keys[x.Input].Does).Prepend(station.Name).Where(x=>x.Length>0)):null;
    }
    protected override void OnMouseLeave(MouseEventArgs e){base.OnMouseLeave(e);Heat(null);}
    void Heat(string? station){if(hot==station)return;hot=station;foreach(var one in stations)foreach(var (id,_) in one.Inputs)keys[id].Hot=one.Id==station||id==station;InvalidateVisual();}
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){base.OnMouseLeftButtonUp(e);if(!e.Handled&&Press(e.GetPosition(this)))e.Handled=true;}
    /// <summary>Presses the drawing at a point. On a hat or a roller the side that is pressed counts.</summary>
    internal bool Press(Point point)
    {
        if(Under(point) is not {} under)return false;PickKey.ByPointer=true;if(under.Id==Nub){NubPressed?.Invoke();return true;}
        var station=Owner(under.Id)!;if(station.Id!=under.Id){Picked?.Invoke(keys[under.Id].Input);return true;}var middle=under.At.Transform(new Point(under.Shape.Shape!.Bounds.X+under.Shape.Shape.Bounds.Width/2,under.Shape.Shape.Bounds.Y+under.Shape.Shape.Bounds.Height/2));var off=point-middle;
        var index=Math.Max(0,Array.FindIndex(station.Inputs,x=>x.Way==WayOf(station,off,under.Shape.Shape.Bounds.Height*under.At.M11,under.At==nearAt)));
        Picked?.Invoke(keys[station.Inputs[index].Input].Input);return true;
    }
    /// <summary>Which way of a control is meant by a press so far off its middle.</summary>
    static string WayOf(Station station,Vector off,double height,bool close)
    {
        bool Has(string way)=>station.Inputs.Any(x=>x.Way==way);
        // The second stage is the trigger deeper in the grip, which only the close-up shows.
        if(Has("first"))return close&&off.X<0?"second":"first";
        // The ring turns upwards from mode 1 to mode 3.
        if(Has("1"))return off.Y<-height/6?"3":off.Y>height/6?"1":"2";
        if(Has("press")&&Math.Abs(off.Y)<height/5)return "press";
        return Math.Abs(off.X)>Math.Abs(off.Y)&&Has("left")?off.X>0?"right":"left":off.Y>0?"down":"up";
    }
    /// <summary>Every control that is drawn, the nub included.</summary>
    internal IReadOnlyList<string> Pressable=>[..new[]{main,near}.SelectMany(x=>x.Shapes).Where(x=>x.Kind==ArtKind.Control).Select(x=>x.Id).Distinct()];
    /// <summary>A point where the pointer gets this control, as near to its middle as another one in front of it allows.</summary>
    internal Point? Spotted(string id)
    {
        var (shape,at)=Find(near,id) is {} there&&Find(main,id)==null?(there,nearAt):(Find(main,id)!,mainAt);var box=shape.Shape!.Bounds;var middle=new Point(box.X+box.Width/2,box.Y+box.Height/2);
        return Enumerable.Range(0,21*21).Select(i=>new Point(box.X+box.Width*(i%21)/20,box.Y+box.Height*(i/21)/20)).OrderBy(x=>(x-middle).Length).Where(x=>shape.Shape.FillContains(x)).Select(x=>at.Transform(x)).Where(x=>Under(x)?.Id==id).Select(x=>(Point?)x).FirstOrDefault();
    }
    /// <summary>Where the light of a control may reach. Some controls can be seen from both sides.</summary>
    internal IReadOnlyList<Rect> Around(string id)=>[..new[]{(main,mainAt),(near,nearAt)}.Select(x=>(Shape:Find(x.Item1,id),At:x.Item2)).Where(x=>x.Shape!=null).Select(x=>Rect.Inflate(Rect.Transform(x.Shape!.Shape!.Bounds,x.At),12,12))];
    /// <summary>How far the close-up stands from the device, from outline to outline.</summary>
    internal double Air
    {
        get
        {
            static Point[] Edge(DeviceArt art,Matrix at)=>[..art.Shapes.Where(x=>x.Kind is ArtKind.Body or ArtKind.Control).SelectMany(x=>x.Shape!.GetFlattenedPathGeometry(.5,ToleranceType.Absolute).Figures).SelectMany(x=>{var all=x.Segments.SelectMany(y=>y is PolyLineSegment many?many.Points.ToArray():[((LineSegment)y).Point]).Prepend(x.StartPoint).Append(x.StartPoint).ToArray();return all.Skip(1).Zip(all,(b,a)=>(a,b)).SelectMany(y=>Enumerable.Range(0,1+(int)((y.b-y.a).Length/6)) is var steps?steps.Select(i=>at.Transform(y.a+(y.b-y.a)*(i/(1+Math.Floor((y.b-y.a).Length/6))))):[]);})];
            var (one,two)=(Edge(near,nearAt),Edge(main,mainAt));return one.Min(a=>two.Min(b=>(a-b).Length));
        }
    }
    /// <summary>The four corners of a side of a switch on the page.</summary>
    internal Point[] CornersOf(string id){var figure=PathGeometry.CreateFromGeometry(Find(main,id)!.Shape!).Figures[0];return [..new[]{figure.StartPoint}.Concat(figure.Segments.SelectMany(x=>x is PolyLineSegment many?many.Points.ToArray():x is LineSegment one?[one.Point]:[])).Take(4).Select(mainAt.Transform)];}
    /// <summary>The middle of a control on the drawing.</summary>
    internal Point Middle(string id){var (shape,at)=Owner(id) is {} station&&station.Id==id?Spot(station):(Find(main,id)!,mainAt);var box=shape.Shape!.Bounds;return at.Transform(new Point(box.X+box.Width/2,box.Y+box.Height/2));}
}
