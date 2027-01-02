using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>One selectable control on the panel. Selecting it changes what is shown and nothing else.</summary>
public sealed class PanelKey : PickKey
{
    static DependencyProperty Register<T>(string name,T value)=>DependencyProperty.Register(name,typeof(T),typeof(PanelKey),new PropertyMetadata(value,(at,_)=>((PanelKey)at).Redraw()));
    public static readonly DependencyProperty PositionProperty=Register(nameof(Position),Position.Unknown),AssignedProperty=Register(nameof(Assigned),false),UnsavedProperty=Register(nameof(Unsaved),false),DoesProperty=Register(nameof(Does),""),MarkedProperty=Register(nameof(Marked),false);
    public required PanelControl Control{get;init;}
    public Position Position{get=>(Position)GetValue(PositionProperty);set=>SetValue(PositionProperty,value);}
    public bool Assigned{get=>(bool)GetValue(AssignedProperty);set=>SetValue(AssignedProperty,value);}
    public bool Unsaved{get=>(bool)GetValue(UnsavedProperty);set=>SetValue(UnsavedProperty,value);}
    /// <summary>The action, as it stands beside the panel.</summary>
    public string Does{get=>(string)GetValue(DoesProperty);set=>SetValue(DoesProperty,value);}
    /// <summary>Assigned, in a view without the names of the actions.</summary>
    public bool Marked{get=>(bool)GetValue(MarkedProperty);set=>SetValue(MarkedProperty,value);}
    /// <summary>A position of the selector has its word in the key, so that it can light up.</summary>
    public string Word=>Control.Kind==ControlKind.Detent?PanelArt.Printed(Control.Id):"";
    /// <summary>The word lies on the plate like everything that is printed there.</summary>
    public Transform Lie=>Control.Kind==ControlKind.Detent?new MatrixTransform(PanelArt.LookOf(Control.Id)):Transform.Identity;
    void Redraw()=>(VisualTreeHelper.GetParent(this) as PanelDrawing)?.Renew();
    /// <summary>The boxes of slanted controls overlap, so the panel says whose place it is.</summary>
    protected override HitTestResult? HitTestCore(PointHitTestParameters at)=>VisualTreeHelper.GetParent(this) is PanelDrawing panel&&panel.Owner(TranslatePoint(at.HitPoint,panel))==Control.Id?new PointHitTestResult(this,at.HitPoint):null;
    protected override void Ring()=>Redraw();
    protected override void OnChecked(RoutedEventArgs e){base.OnChecked(e);Redraw();}
    protected override void OnUnchecked(RoutedEventArgs e){base.OnUnchecked(e);Redraw();}
}

/// <summary>
/// The Logitech switch panel as a device. Three things never stand for each other: amber is the control that is being edited, the shape shows what the panel reported, and cyan is what is assigned.
/// With room around it every action stands beside the panel on a line to its control. Beside a question only the panel is there.
/// </summary>
public sealed class PanelDrawing : Panel
{
    readonly Dictionary<string,PanelKey> keys=[];
    readonly Border lamps=new(){Background=Brushes.Transparent,ToolTip="Gear lights. The console does not switch them."};
    public event Action<PanelControl>? Picked;
    /// <summary>The knob itself was pressed, which is none of its positions.</summary>
    public event Action? DialPressed;
    public IReadOnlyDictionary<string,PanelKey> Keys=>keys;
    bool alone;string? hot;double size=1;Point corner;
    /// <summary>The panel without the actions around it, because a control is open below.</summary>
    public bool Alone{get=>alone;set{if(alone==value)return;alone=value;Renew();}}
    /// <summary>The position the selector was reported in. Null: it is not known.</summary>
    internal string? Stop=>keys.Values.FirstOrDefault(x=>x.Control.Kind==ControlKind.Detent&&x.Position==Position.On)?.Control.Id;

    public void Build(DeviceType device)
    {
        keys.Clear();Children.Clear();Children.Add(lamps);AutomationProperties.SetName(this,device.Name+" controls");
        foreach(var control in device.Controls.OrderBy(x=>x.Kind==ControlKind.Detent?0:x.Kind==ControlKind.Switch?1+x.Row:9).ThenBy(x=>x.Column))
        {
            var key=new PanelKey{Control=control,GroupName="PanelControl"};key.SetResourceReference(StyleProperty,"PanelKeyStyle");
            key.Click+=(_,_)=>Picked?.Invoke(control);key.MouseEnter+=(_,_)=>Heat(control.Id);key.MouseLeave+=(_,_)=>Heat(null);keys[control.Id]=key;Children.Add(key);
        }
    }
    /// <summary>Shows what the panel reported. A control without a report stays unmarked.</summary>
    public void ShowPositions(DeviceType device,Func<string,Position> read){foreach(var (id,key) in keys)key.Position=read(id);}
    internal void Renew(){foreach(var key in keys.Values)key.Marked=alone&&key.Assigned;InvalidateMeasure();InvalidateVisual();}

    // ---- Where things stand

    /// <summary>An action beside the panel: the line from its control and the place of its words.</summary>
    internal sealed record Callout(string Id,Point[] Line,Rect Words,string Lead,bool Cut);
    readonly List<Callout> callouts=[];
    internal IReadOnlyList<Callout> Callouts=>callouts;
    double Text=>big?15:13;double Row=>big?25:20;double Gap=>big?19:14;bool big;
    FormattedText Write(string text,double points,Brush tone,double room=double.PositiveInfinity){var words=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(TextElement.GetFontFamily(this),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),points,tone,VisualTreeHelper.GetDpi(this).PixelsPerDip);if(room<words.Width){words.MaxTextWidth=Math.Max(1,room);words.MaxLineCount=1;words.Trimming=TextTrimming.CharacterEllipsis;}return words;}
    double Wide(string text)=>Write(text,Text,Brushes.White).Width;

    static double ScaleAlone(double width)=>Math.Min(width>=1000?1.3:.92,Math.Max(.2,(width-130)/PanelArt.Bounds.Width));
    /// <summary>How much earlier the panel ends at this place than at its lowest corner, when a control is open below it. Its lower edge rises to the right.</summary>
    internal static double Rise(double width,double from)
    {
        var (face,scale)=(PanelArt.Bounds,ScaleAlone(width));var (low,end)=(PanelArt.See(0,PanelArt.Height),PanelArt.See(PanelArt.Width,PanelArt.Height));var x=(from-2)/scale+face.X;
        return x<=low.X?0:(low.Y-(x>=end.X?end.Y:low.Y+(end.Y-low.Y)*(x-low.X)/(end.X-low.X)))*scale;
    }
    protected override Size MeasureOverride(Size room)
    {
        var all=new Size(double.IsInfinity(room.Width)?815:room.Width,double.IsInfinity(room.Height)?0:room.Height);big=all.Width>=1000;var face=PanelArt.Bounds;
        if(alone||all.Height==0){size=ScaleAlone(all.Width);corner=new(2-face.X*size,4-face.Y*size);callouts.Clear();all.Height=face.Height*size+14;}
        else Plan(all);
        foreach(UIElement child in Children){if(child is PanelKey key)key.FontSize=Math.Max(11,10.4*size);child.Measure(Place(child).Size);}return all;
    }
    protected override Size ArrangeOverride(Size room){if(!alone)Plan(room);foreach(UIElement child in Children)child.Arrange(Place(child));return room;}
    /// <summary>Whose control a press at this point is: the one that is drawn there, and beside them the one whose part of the plate it is. Dial: the knob of the selector, which is none of its positions.</summary>
    internal string? Owner(Point at)
    {
        var point=new Point((at.X-corner.X)/size,(at.Y-corner.Y)/size);
        foreach(var (id,key) in Painted.Reverse())if(PanelArt.Covers(id,key.Position,point))return id;
        if(PanelArt.OnDial(point))return Dial;
        foreach(var id in keys.Keys){var all=PanelArt.Hit(id);if(Enumerable.Range(0,4).All(i=>Vector.CrossProduct(all[(i+1)%4]-all[i],point-all[i])>=0))return id;}
        return null;
    }
    internal const string Dial="IGNITION";
    /// <summary>The switches and the lever, from back to front.</summary>
    IEnumerable<KeyValuePair<string,PanelKey>> Painted=>keys.Where(x=>x.Value.Control.Kind!=ControlKind.Detent).OrderBy(x=>x.Value.IsChecked==true);
    /// <summary>Whether a point of the page lies on the front of the panel.</summary>
    internal bool OnFront(Point point)=>PanelArt.Body.First(x=>x.Tone==PanelTone.Front).Shape.FillContains(new Point((point.X-corner.X)/size,(point.Y-corner.Y)/size));
    /// <summary>Whether words of the page lie over the case.</summary>
    internal bool OnCase(Rect words)
    {
        var shape=new StreamGeometry();using(var pen=shape.Open()){var at=PanelArt.Outline.Select(To).ToArray();pen.BeginFigure(at[0],true,true);pen.PolyLineTo(at[1..],true,false);}
        return shape.FillContainsWithDetail(new RectangleGeometry(words))!=IntersectionDetail.Empty;
    }
    /// <summary>The box of the panel on the page.</summary>
    internal Rect Face=>new(To(PanelArt.Bounds.TopLeft),To(PanelArt.Bounds.BottomRight));
    Point To(Point point)=>new(corner.X+point.X*size,corner.Y+point.Y*size);
    Point[] Corners(UIElement child)=>[..(child is PanelKey key?PanelArt.Hit(key.Control.Id):PanelArt.Lamps).Select(To)];
    Rect Place(UIElement child)
    {
        var at=Corners(child);var box=new Rect(new Point(at.Min(x=>x.X),at.Min(x=>x.Y)),new Point(at.Max(x=>x.X),at.Max(x=>x.Y)));
        if(child is PanelKey {Control:{Kind:not ControlKind.Detent} control} key)foreach(var shape in PanelArt.Of(control.Id,key.Position)){var part=shape.Shape.Bounds;box.Union(new Rect(To(part.TopLeft),To(part.BottomRight)));}
        return box;
    }
    /// <summary>A point of a control on the page.</summary>
    internal Point Within(string id,double across,double down)=>To(PanelArt.Within(id,across,down));

    /// <summary>The panel takes the largest size at which every action still has a line of its own.</summary>
    void Plan(Size room)
    {
        if(room.Width<60||room.Height<60)return;
        var face=PanelArt.Bounds;var stops=keys.Values.Where(x=>x.Control.Kind==ControlKind.Detent&&x.Does.Length>0).ToArray();
        string[] right=["NAV","STROBE","TAXI","LANDING","GEAR"],left=["COWL","PANEL","BEACON"];
        for(size=Math.Min(1.75,room.Width*.97/face.Width);;size-=.01)
        {
            corner=new((room.Width-face.Width*size)/2-face.X*size,0);callouts.Clear();stem=[];
            Point At(string id)=>To(PanelArt.Anchor(id));
            Ladder(PanelArt.Above,-1,1);Ladder(right,1,1);Ladder(left,1,-1);if(stops.Length>0)Group();
            var top=Math.Min(face.Top*size,callouts.Select(x=>x.Words.Top).DefaultIfEmpty(0).Min());var bottom=Math.Max(face.Bottom*size,callouts.Select(x=>x.Words.Bottom).DefaultIfEmpty(0).Max());
            if(bottom-top>room.Height&&size>.5)continue;
            var down=Math.Max(0,(room.Height-(bottom-top))*.4)-top;corner.Y=down;
            for(var i=0;i<callouts.Count;i++)callouts[i]=callouts[i] with{Line=[..callouts[i].Line.Select(x=>x+new Vector(0,down))],Words=Rect.Offset(callouts[i].Words,0,down)};
            stem=[..stem.Select(x=>x+new Vector(0,down))];return;
            // Way: 1 runs to the right of its line, -1 to the left. Side: -1 stands above the panel, 1 below it.
            void Ladder(string[] ids,int side,int way)
            {
                foreach(var id in ids.Where(x=>keys[x].Does.Length>0).OrderByDescending(x=>At(x).X*way))
                {
                    var end=At(id)+new Vector(0,side*5);var wide=Wide(keys[id].Does);var width=Math.Min(wide,way>0?room.Width-end.X-12:end.X-12);
                    Rect Words(double y)=>new(way>0?end.X+12:end.X-12-width,y-Row/2,width,Row);
                    var y=Clear(way>0?end.X:end.X-12-width,way>0?end.X+12+width:end.X,side)+side*(Gap+Row/2);while(Taken(Words(y),end.X,end.Y,y))y+=side*Row/4;
                    callouts.Add(new(id,[new(end.X+way*9,y),new(end.X,y),end],Words(y),"",width<wide));
                }
            }
            // The positions of the selector are one group on one line. Where it would run into another line it starts further left.
            void Group()
            {
                var dial=At("IGNITION.L");var lead=stops.Max(x=>Wide(x.Word))+9;var span=12+lead+stops.Max(x=>Wide(x.Does))+12;var lines=callouts.Where(x=>x.Line[0].Y<dial.Y).Select(x=>x.Line[1].X).ToArray();
                var from=lines.Any(x=>x<dial.X+span)?Math.Max(6,Math.Min(dial.X,lines.Min()-span)):dial.X;var height=stops.Length*Row;
                var low=Clear(from,from+span,-1)-Gap;while(Taken(new(from+12,low-height,span-24,height),from,dial.Y-5,low-height))low-=Row/4;
                for(var i=0;i<stops.Length;i++){var does=Wide(stops[i].Does);var width=Math.Min(does,room.Width-from-12-lead);var y=low-height+Row*(i+.5);callouts.Add(new(stops[i].Control.Id,[new(from+9,y),new(from,y)],new(from+12,y-Row/2,width+lead,Row),stops[i].Word,width<does));}
                stem=[new(from,low-height+Row/2),..from<dial.X?new Point[]{new(from,dial.Y-9),new(dial.X,dial.Y-9)}:[],dial+new Vector(0,-5)];
            }
            // Words need air to each other, and no line runs through any.
            bool Taken(Rect words,double x,double from,double to)=>callouts.Any(o=>Rect.Inflate(o.Words,10,-1).IntersectsWith(words)||Across(words,o.Line[1].X,o.Line[^1].Y,o.Line[1].Y)||Across(o.Words,x,from,to));
            static bool Across(Rect words,double x,double a,double b)=>x>words.Left-5&&x<words.Right+5&&Math.Max(Math.Min(a,b),words.Top+1)<Math.Min(Math.Max(a,b),words.Bottom-1);
            // The highest or lowest point of the case over a stretch of the page.
            double Clear(double a,double b,int side)
            {
                var all=PanelArt.Outline.Select(To).ToArray();var best=side<0?double.MaxValue:double.MinValue;
                for(var i=0;i<all.Length;i++)
                {
                    var (p,q)=(all[i],all[(i+1)%all.Length]);if(p.X>q.X)(p,q)=(q,p);var (l,h)=(Math.Max(a,p.X),Math.Min(b,q.X));if(l>h)continue;
                    foreach(var x in new[]{l,h}){var y=q.X-p.X<.01?p.Y:p.Y+(q.Y-p.Y)*(x-p.X)/(q.X-p.X);best=side<0?Math.Min(best,y):Math.Max(best,y);}
                }
                return Math.Abs(best)>1e9?(side<0?face.Top:face.Bottom)*size:best;
            }
        }
    }
    Point[] stem=[];

    // ---- Drawing

    Brush Tone(string name)=>(Brush)FindResource(name);
    protected override void OnRender(DrawingContext draw)
    {
        draw.DrawRectangle(Brushes.Transparent,null,new(RenderSize));if(ActualWidth<60||ActualHeight<60||keys.Count==0)return;
        draw.PushTransform(new MatrixTransform(size,0,0,size,corner.X,corner.Y));
        Pen Edge(string tone,double width){var pen=new Pen(Tone(tone),width/size){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};pen.Freeze();return pen;}
        foreach(var (width,light) in new[]{(13d,.05),(8,.08),(4.5,.14)}){var rim=Edge("HoloRim",width);draw.PushOpacity(light);foreach(var side in PanelArt.Body.Take(2))draw.DrawGeometry(null,rim,side.Shape);draw.Pop();}
        Pen edge=Edge("HoloRim",1.3),line=Edge("HoloLine",.9),printed=Edge("HoloLetter",1.1),control=Edge("HoloControl",1.5),bright=Edge("Text",1.8),dark=Edge("OnAmber",1),gone=new(Tone("HoloLine"),1.2/size){DashStyle=new([4,3],0)};
        Brush body=Tone("HoloBody"),letter=Tone("HoloLetter");
        void Shape(PanelShape shape,bool on=false,bool near=false)
        {
            switch(shape.Tone)
            {
                case PanelTone.Line:draw.DrawGeometry(null,on?dark:line,shape.Shape);return;
                case PanelTone.Printed:draw.PushOpacity(.85);draw.DrawGeometry(null,printed,shape.Shape);draw.Pop();return;
                case PanelTone.Absent:draw.DrawGeometry(on?Tone("PanelGlow"):null,on?new(Tone("Amber"),1.6/size){DashStyle=new([4,3],0)}:gone,shape.Shape);return;
            }
            var moves=shape.Tone is PanelTone.Part or PanelTone.Raised;draw.DrawGeometry(on&&moves?Tone("Amber"):body,null,shape.Shape);
            if(!on||!moves)
            {
                draw.DrawGeometry(Tone(shape.Tone switch{PanelTone.Top=>"HoloTop",PanelTone.Front or PanelTone.Side=>"HoloSide",PanelTone.Grip=>"HoloGrip",PanelTone.Recess=>"HoloRecess",PanelTone.Raised=>"PanelRaised",_=>"HoloLit"}),null,shape.Shape);
                if(shape.Tone is not(PanelTone.Recess or PanelTone.Raised))draw.DrawGeometry(DeviceMap.Scan,null,shape.Shape);
            }
            draw.DrawGeometry(null,moves?on?Edge("HoloRim",1.2):near?bright:control:shape.Tone is PanelTone.Front or PanelTone.Top?edge:line,shape.Shape);
        }
        foreach(var shape in PanelArt.Body)Shape(shape);
        // The chosen control shines a little. The light ends close around it.
        void Shine(string id,PanelKey key)
        {
            var part=key.Control.Kind==ControlKind.Detent?PanelArt.Mark(id):Part(id,key);var near=key.Control.Kind==ControlKind.Detent?new RectangleGeometry(Rect.Inflate(part.Bounds,7,7),5,5):PanelArt.Around(id,6);draw.PushClip(new CombinedGeometry(GeometryCombineMode.Union,near,new RectangleGeometry(Rect.Inflate(part.Bounds,4,2))));
            foreach(var (width,light) in new[]{(17d,.13),(11,.19),(6,.28)}){draw.PushOpacity(light);draw.DrawGeometry(null,Edge("Amber",width),part);draw.Pop();}draw.Pop();
        }
        foreach(var shape in PanelArt.Dial(Stop))Shape(shape);
        foreach(var (id,key) in Painted)
        {
            var on=key.IsChecked==true;var lit=false;
            foreach(var shape in PanelArt.Of(id,key.Position)){if(on&&!lit&&shape.Tone!=PanelTone.Recess){Shine(id,key);lit=true;}Shape(shape,on,id==hot);}
        }
        // What is printed comes last, so that no light lies over it.
        // Words on one line never get too small to read. Two lines have no room for that.
        foreach(var word in PanelArt.Words){var text=Lettering(word,letter);draw.PushTransform(new MatrixTransform(Lie(word)));draw.DrawText(text,new(-text.Width/2,-text.Height/2));draw.Pop();}
        foreach(var key in keys.Values.Where(x=>x.Control.Kind==ControlKind.Detent)){if(key.IsChecked==true)Shine(key.Control.Id,key);draw.DrawGeometry(key.IsChecked==true?Tone("Amber"):letter,null,PanelArt.Mark(key.Control.Id));}
        // The frame of the keyboard stays around the part that moves and clear of its words.
        foreach(var (id,key) in keys.Where(x=>x.Value.Ringed&&x.Value.Control.Kind!=ControlKind.Detent))draw.DrawGeometry(null,Edge("Cool",1.5),PanelArt.Around(id,0));
        foreach(var (id,_) in keys.Where(x=>alone&&x.Value.Unsaved&&x.Value.Control.Kind!=ControlKind.Detent))draw.DrawEllipse(Tone("Attention"),null,PanelArt.Corner(id),3.5/size,3.5/size);
        draw.Pop();
        // Beside an open control a dot at the edge says that there is an action. The selector has its marks at its words.
        if(alone){foreach(var (id,key) in keys.Where(x=>x.Value.Marked&&x.Value.Control.Kind!=ControlKind.Detent)){var at=To(PanelArt.Anchor(id));draw.DrawEllipse(Tone(key.IsChecked==true?"Amber":"Cool"),null,new(at.X,at.Y+(PanelArt.Above.Contains(id)?-5:5)),2.8,2.8);}return;}
        // The actions. Only the line and the words that the pointer is on light up, together with their control.
        void Way(bool lit,params Point[] way){var path=new StreamGeometry();using(var pen=path.Open()){pen.BeginFigure(way[0],false,false);pen.PolyLineTo(way[1..],true,true);}path.Freeze();draw.DrawGeometry(null,new Pen(Tone(lit?"Text":"TextMuted"),lit?1.6:1){LineJoin=PenLineJoin.Round},path);}
        if(stem.Length>0){Way(hot?.StartsWith("IGNITION",StringComparison.Ordinal)==true,stem);draw.DrawEllipse(Tone("Cool"),null,stem[^1],2.6,2.6);}
        foreach(var one in callouts)
        {
            var key=keys[one.Id];var lit=one.Id==hot;var on=key.IsChecked==true&&key.IsKeyboardFocused;Way(lit,one.Line);if(one.Lead.Length==0)draw.DrawEllipse(Tone("Cool"),null,one.Line[^1],2.6,2.6);
            var first=one.Lead.Length==0?0:one.Words.Width-Math.Min(Wide(key.Does),one.Words.Width);if(one.Lead.Length>0)Put(one.Lead,Tone("TextMuted"),one.Words.X,double.PositiveInfinity);
            Put(key.Does,Tone(lit||on?"Text":"Cool"),one.Words.X+first,one.Words.Width-first+.5);if(key.Unsaved)draw.DrawEllipse(Tone("Attention"),null,new(one.Words.Right+8,one.Words.Y+one.Words.Height/2),3.5,3.5);
            void Put(string text,Brush tone,double x,double room){var words=Write(text,Text,tone,room);draw.DrawText(words,new(x,one.Words.Y+(one.Words.Height-words.Height)/2));}
        }
    }

    /// <summary>What moves.</summary>
    static Geometry Part(string id,PanelKey key)=>PanelArt.Of(id,key.Position).First(x=>x.Tone is PanelTone.Part or PanelTone.Absent).Shape;
    FormattedText Lettering(PanelWord word,Brush tone)=>Write(word.Text,word.Size<8?word.Size:Math.Max(word.Size,8.6/size),tone);
    static Matrix Lie(PanelWord word){var look=word.Look;look.OffsetX=word.At.X;look.OffsetY=word.At.Y;return look;}
    /// <summary>What is printed on the panel, and the place of its letters on the page.</summary>
    internal IReadOnlyList<(string Text,Geometry Place)> Printed=>[..PanelArt.Words.Select(x=>{var text=Lettering(x,Brushes.White);var lie=Lie(x);lie.Append(new Matrix(size,0,0,size,corner.X,corner.Y));return (x.Text,(Geometry)new RectangleGeometry(new(-text.Width/2,-text.Height*.3,text.Width,text.Height*.6)){Transform=new MatrixTransform(lie)});})];

    // ---- Pressing the words of an action

    void Heat(string? id){if(hot==id)return;hot=id;InvalidateVisual();}
    Callout? Under(Point point)=>callouts.FirstOrDefault(x=>Rect.Inflate(x.Words,6,0).Contains(point));
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(!ReferenceEquals(e.OriginalSource,this))return;var at=e.GetPosition(this);var under=Under(at);Cursor=under==null&&Owner(at)!=Dial?null:Cursors.Hand;Heat(under?.Id);}
    protected override void OnMouseLeave(MouseEventArgs e){base.OnMouseLeave(e);Heat(null);}
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){base.OnMouseLeftButtonUp(e);if(!e.Handled&&Press(e.GetPosition(this)))e.Handled=true;}
    internal bool Press(Point point)
    {
        if(Under(point) is {} under){var key=keys[under.Id];key.IsChecked=true;key.Pointed();key.Focus();Picked?.Invoke(key.Control);return true;}
        if(Owner(point)!=Dial)return false;DialPressed?.Invoke();return true;
    }
}
