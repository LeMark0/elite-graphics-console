using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using EliteGraphics.Core.Cockpit;

namespace EliteGraphics.App.Cockpit;

/// <summary>One selectable control on the panel. Selecting it changes what is shown and nothing else.</summary>
public sealed class PanelKey : RadioButton
{
    public static readonly DependencyProperty PositionProperty=DependencyProperty.Register(nameof(Position),typeof(Position),typeof(PanelKey),new PropertyMetadata(Position.Unknown));
    public static readonly DependencyProperty AssignedProperty=DependencyProperty.Register(nameof(Assigned),typeof(bool),typeof(PanelKey),new PropertyMetadata(false));
    public static readonly DependencyProperty UnsavedProperty=DependencyProperty.Register(nameof(Unsaved),typeof(bool),typeof(PanelKey),new PropertyMetadata(false));
    public required PanelControl Control{get;init;}
    public string Label=>Control.Label;
    public ControlKind Kind=>Control.Kind;
    public bool Red=>Control.Id is "BAT" or "ALT";
    public Position Position{get=>(Position)GetValue(PositionProperty);set=>SetValue(PositionProperty,value);}
    public bool Assigned{get=>(bool)GetValue(AssignedProperty);set=>SetValue(AssignedProperty,value);}
    public bool Unsaved{get=>(bool)GetValue(UnsavedProperty);set=>SetValue(UnsavedProperty,value);}
}

/// <summary>The Logitech switch panel, laid out as the real one: selector, two rows, gear lever and its lamps.</summary>
public sealed class PanelDrawing : Border
{
    readonly Dictionary<string,PanelKey> keys=[];
    readonly Line needle=new(){StrokeThickness=5,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
    static readonly double[] Angles=[215,250,290,325,360];
    const double DialX=92,DialY=80,DialR=30;
    public event Action<PanelControl>? Picked;
    public IReadOnlyDictionary<string,PanelKey> Keys=>keys;

    public void Build(DeviceType device)
    {
        keys.Clear();Child=null;
        SetResourceReference(BackgroundProperty,"PanelMetal");SetResourceReference(BorderBrushProperty,"Amber");BorderThickness=new Thickness(0,2,0,2);Padding=new Thickness(8,4,12,4);
        AutomationProperties.SetName(this,device.Name+" controls");
        var grid=new Grid();Child=grid;
        var rows=device.Controls.Where(x=>x.Kind==ControlKind.Switch).GroupBy(x=>x.Row).OrderBy(x=>x.Key).Select(x=>x.OrderBy(c=>c.Column).ToArray()).ToArray();
        var columns=rows.Max(x=>x.Length);
        grid.ColumnDefinitions.Add(new(){Width=new GridLength(188)});
        for(var i=0;i<columns;i++)grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new(){Width=new GridLength(112)});
        foreach(var _ in rows)grid.RowDefinitions.Add(new());
        AddDial(grid,device.Controls.Where(x=>x.Kind==ControlKind.Detent).OrderBy(x=>x.Column).ToArray(),rows.Length);
        // The shorter top row lines up with the right end of the lower one, as on the panel.
        for(var row=0;row<rows.Length;row++)foreach(var (control,index) in rows[row].Select((x,i)=>(x,i)))
        {
            var key=Add(control,"PanelSwitch");Grid.SetRow(key,row);Grid.SetColumn(key,1+columns-rows[row].Length+index);grid.Children.Add(key);
        }
        AddGear(grid,device.Controls.Where(x=>x.Kind==ControlKind.Lever),columns+1,rows.Length);
    }
    PanelKey Add(PanelControl control,string style)
    {
        var key=new PanelKey{Control=control,GroupName="PanelControl"};key.SetResourceReference(StyleProperty,style);
        key.Click+=(_,_)=>Picked?.Invoke(control);keys[control.Id]=key;return key;
    }
    void AddDial(Grid grid,PanelControl[] detents,int span)
    {
        var area=new Canvas{Width=184,Height=146,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};Grid.SetRowSpan(area,span);grid.Children.Add(area);
        var dial=new Ellipse{Width=DialR*2,Height=DialR*2,StrokeThickness=1.5};dial.SetResourceReference(Shape.FillProperty,"PanelDial");dial.SetResourceReference(Shape.StrokeProperty,"PanelMark");
        Canvas.SetLeft(dial,DialX-DialR);Canvas.SetTop(dial,DialY-DialR);area.Children.Add(dial);
        needle.SetResourceReference(Shape.StrokeProperty,"PanelMark");area.Children.Add(needle);
        for(var i=0;i<detents.Length;i++)
        {
            var (x,y)=Point(Angles[i],DialR+27);
            var key=Add(detents[i],"PanelDetent");key.Width=50;key.Height=26;Canvas.SetLeft(key,x-25);Canvas.SetTop(key,y-13);area.Children.Add(key);
        }
        var name=new TextBlock{Text="IGNITION",Width=90,TextAlignment=TextAlignment.Center,FontSize=11.5};name.SetResourceReference(TextBlock.ForegroundProperty,"TextMuted");
        Canvas.SetLeft(name,DialX-45);Canvas.SetTop(name,DialY+DialR+18);area.Children.Add(name);PointNeedle(-1);
    }
    static (double X,double Y) Point(double angle,double radius)=>(DialX+Math.Cos(angle*Math.PI/180)*radius*1.12,DialY+Math.Sin(angle*Math.PI/180)*radius);
    void PointNeedle(int detent)
    {
        needle.Visibility=detent<0?Visibility.Hidden:Visibility.Visible;if(detent<0)return;
        var (x,y)=Point(Angles[detent],DialR-10);needle.X1=DialX;needle.Y1=DialY;needle.X2=x;needle.Y2=y;
    }
    void AddGear(Grid grid,IEnumerable<PanelControl> levers,int column,int span)
    {
        foreach(var lever in levers)
        {
            var stack=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right};Grid.SetColumn(stack,column);Grid.SetRowSpan(stack,span);grid.Children.Add(stack);
            var lamps=new Canvas{Width=32,Height=30,Margin=new Thickness(0,0,4,20),ToolTip="Gear lights. The console does not switch them."};
            foreach(var (x,y) in new[]{(11d,0d),(0d,16d),(22d,16d)}){var lamp=new Ellipse{Width=9,Height=9,StrokeThickness=1,Fill=Brushes.Transparent};lamp.SetResourceReference(Shape.StrokeProperty,"PanelMark");Canvas.SetLeft(lamp,x);Canvas.SetTop(lamp,y);lamps.Children.Add(lamp);}
            stack.Children.Add(lamps);var key=Add(lever,"PanelLever");stack.Children.Add(key);
        }
    }
    /// <summary>Shows what the panel reported. A control without a report stays unmarked.</summary>
    public void ShowPositions(DeviceType device,Func<string,Position> read)
    {
        foreach(var (id,key) in keys)key.Position=read(id);
        var detents=device.Controls.Where(x=>x.Kind==ControlKind.Detent).OrderBy(x=>x.Column).ToArray();
        PointNeedle(Array.FindIndex(detents,x=>read(x.Id)==Position.On));
    }
}
