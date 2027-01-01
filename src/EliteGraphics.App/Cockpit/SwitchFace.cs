using System.Windows;
using System.Windows.Media;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>One physical control as it sits on the panel. The same drawing is used in the overview, the example and the practice.</summary>
public sealed class SwitchFace : FrameworkElement
{
    static readonly Brush Body=Frozen("#060707"),Edge=Frozen("#8C8A85"),Raised=Frozen("#63666A"),Pressed=Frozen("#33363A"),Flat=Frozen("#45484C"),Mark=Frozen("#F4F0E8");
    static readonly Brush RedRaised=Frozen("#D8674A"),RedPressed=Frozen("#7C2F1E"),RedFlat=Frozen("#A8462F");
    public static readonly DependencyProperty PositionProperty=Register(nameof(Position),Position.Unknown);
    public static readonly DependencyProperty KindProperty=Register(nameof(Kind),ControlKind.Switch);
    public static readonly DependencyProperty RedProperty=Register(nameof(Red),false);
    public Position Position{get=>(Position)GetValue(PositionProperty);set=>SetValue(PositionProperty,value);}
    public ControlKind Kind{get=>(ControlKind)GetValue(KindProperty);set=>SetValue(KindProperty,value);}
    public bool Red{get=>(bool)GetValue(RedProperty);set=>SetValue(RedProperty,value);}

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
        draw.DrawRoundedRectangle(Body,new Pen(Edge,line),new Rect(line/2,line/2,w-line,h-line),w*.08,w*.08);
        var face=new Rect(pad,pad,w-2*pad,h-2*pad);
        // A switch that has not reported has no mark: an even face, never "down".
        if(Position==Position.Unknown){draw.DrawRectangle(Red?RedFlat:Flat,null,face);return;}
        var up=Position==Position.On;var split=face.Height*.42;
        draw.DrawRectangle(Red?RedPressed:Pressed,null,face);
        draw.DrawRectangle(Red?RedRaised:Raised,null,up?new Rect(face.X,face.Bottom-split,face.Width,split):new Rect(face.X,face.Y,face.Width,split));
        var mark=new Size(face.Width*.46,Math.Max(1.6,h*.035));
        draw.DrawRectangle(Mark,null,new Rect(face.X+(face.Width-mark.Width)/2,up?face.Y+h*.06:face.Bottom-h*.06-mark.Height,mark.Width,mark.Height));
    }
    void DrawLever(DrawingContext draw,double w,double h)
    {
        var line=Math.Max(1,w/28);var slot=w*.26;
        draw.DrawRoundedRectangle(Body,new Pen(Edge,line),new Rect((w-slot)/2,line/2,slot,h-line),slot/2,slot/2);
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
