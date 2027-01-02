using System.Windows;
using System.Windows.Media;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>One physical control as it sits on the panel. Used in the example and the practice. The whole panel is drawn by PanelDrawing.</summary>
public sealed class SwitchFace : FrameworkElement
{
    static readonly Brush body=Frozen("#150E07"),edge=Frozen("#C6955D"),raised=Frozen("#6B4620"),pressed=Frozen("#2B1C0C"),flat=Frozen("#3D2913"),mark=Frozen("#D8CCBB"),assigned=Frozen("#63CCE3");
    static readonly Brush amber=Frozen("#FF9600"),amberPressed=Frozen("#B86C00"),amberFlat=Frozen("#DB8100"),ink=Frozen("#160E00"),halo=Frozen("#73FF9600");
    Brush Edge=>Chosen?amber:edge;
    Brush Raised=>Chosen?amber:raised;
    Brush Pressed=>Chosen?amberPressed:pressed;
    Brush Flat=>Chosen?amberFlat:flat;
    Brush Mark=>Chosen?ink:Assigned?assigned:mark;
    public static readonly DependencyProperty PositionProperty=Register(nameof(Position),Position.Unknown);
    public static readonly DependencyProperty KindProperty=Register(nameof(Kind),ControlKind.Switch);
    public static readonly DependencyProperty AssignedProperty=Register(nameof(Assigned),false);
    public static readonly DependencyProperty ChosenProperty=Register(nameof(Chosen),false);
    public Position Position{get=>(Position)GetValue(PositionProperty);set=>SetValue(PositionProperty,value);}
    public ControlKind Kind{get=>(ControlKind)GetValue(KindProperty);set=>SetValue(KindProperty,value);}
    public bool Assigned{get=>(bool)GetValue(AssignedProperty);set=>SetValue(AssignedProperty,value);}
    public bool Chosen{get=>(bool)GetValue(ChosenProperty);set=>SetValue(ChosenProperty,value);}

    static DependencyProperty Register<T>(string name,T value)=>DependencyProperty.Register(name,typeof(T),typeof(SwitchFace),new FrameworkPropertyMetadata(value,FrameworkPropertyMetadataOptions.AffectsRender));
    static Brush Frozen(string colour){var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(colour));brush.Freeze();return brush;}

    protected override void OnRender(DrawingContext draw)
    {
        double w=ActualWidth,h=ActualHeight;if(w<8||h<8)return;
        if(Kind==ControlKind.Lever)DrawLever(draw,w,h);else if(Kind==ControlKind.Detent)DrawDial(draw,w,h);else DrawRocker(draw,w,h);
    }
    void DrawRocker(DrawingContext draw,double w,double h)
    {
        var line=Math.Max(1,w/28);var pad=Math.Max(3,w*.12);
        if(Chosen)draw.DrawRoundedRectangle(null,new Pen(halo,8),new Rect(line/2,line/2,w-line,h-line),w*.08,w*.08);
        draw.DrawRoundedRectangle(body,new Pen(Edge,line),new Rect(line/2,line/2,w-line,h-line),w*.08,w*.08);
        var face=new Rect(pad,pad,w-2*pad,h-2*pad);
        // A switch that has not reported has no mark: an even face, never "down".
        if(Position==Position.Unknown){draw.DrawRectangle(Flat,null,face);return;}
        var up=Position==Position.On;var split=face.Height*.42;
        draw.DrawRectangle(Pressed,null,face);
        draw.DrawRectangle(Raised,null,up?new Rect(face.X,face.Bottom-split,face.Width,split):new Rect(face.X,face.Y,face.Width,split));
        var mark=new Size(face.Width*.46,Math.Max(1.6,h*.035));
        draw.DrawRectangle(Mark,null,new Rect(face.X+(face.Width-mark.Width)/2,up?face.Y+h*.06:face.Bottom-h*.06-mark.Height,mark.Width,mark.Height));
    }
    void DrawLever(DrawingContext draw,double w,double h)
    {
        var line=Math.Max(1,w/28);var slot=w*.26;
        draw.DrawRoundedRectangle(body,new Pen(Edge,line),new Rect((w-slot)/2,line/2,slot,h-line),slot/2,slot/2);
        var grip=new Size(w*.86,h*.3);
        // The gear lever is on when it is down.
        var y=Position switch{Position.On=>h-grip.Height-line,Position.Off=>line,_=>(h-grip.Height)/2};
        draw.DrawRoundedRectangle(Position==Position.Unknown?Flat:Raised,new Pen(Edge,line),new Rect((w-grip.Width)/2,y,grip.Width,grip.Height),w*.06,w*.06);
    }
    void DrawDial(DrawingContext draw,double w,double h)
    {
        var r=Math.Min(w,h)/2-1;var centre=new Point(w/2,h/2);
        draw.DrawEllipse(Pressed,new Pen(Edge,Math.Max(1,w/28)),centre,r,r);
        if(Position==Position.Unknown)return;
        var tip=Position==Position.On?new Point(w/2,h/2-r*.8):new Point(w/2+r*.7,h/2+r*.4);
        draw.DrawLine(new Pen(Mark,Math.Max(2,w/14)),centre,tip);
    }
}
