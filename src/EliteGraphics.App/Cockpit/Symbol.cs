using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace EliteGraphics.App.Cockpit;

/// <summary>A line symbol drawn for this app on a 24 unit grid. It takes the colour of the text around it and stands beside a label. Only undo and redo stand alone, with their names for the pointer and the screen reader.</summary>
public sealed class Symbol : FrameworkElement
{
    static readonly Dictionary<string,Geometry> shapes=new Dictionary<string,string>
    {
        ["ToggleCargoScoop"]="M3,5 H21 M5.5,5 L8.5,12 H15.5 L18.5,5 M12,12 V20.5 M8.5,17 L12,20.5 L15.5,17",
        ["ToggleFlightAssist"]="M12,3 A9,9 0 1 1 11.99,3 M2,12 H8.5 M15.5,12 H22 M12,8.5 V15.5 M8.5,12 H15.5",
        ["DeployHardpointToggle"]="M7,21 V9 M7,9 L5,3 M7,9 L9,3 M17,21 V9 M17,9 L15,3 M17,9 L19,3 M4,15 H20",
        ["LandingGearToggle"]="M4,4 H20 M12,4 V14 M12,9 L17,4 M8.5,14 H15.5 M9,18 A2.5,2.5 0 1 1 8.99,18 M15,18 A2.5,2.5 0 1 1 14.99,18",
        ["NightVisionToggle"]="M2,12 C6,5.5 18,5.5 22,12 C18,18.5 6,18.5 2,12 Z M12,8.8 A3.2,3.2 0 1 1 11.99,8.8",
        ["ShipSpotLightToggle"]="M3,8 H9 C12,8 13,10 13,12 C13,14 12,16 9,16 H3 Z M16.5,12 H22 M16,7.5 L20.5,5 M16,16.5 L20.5,19",
        ["ToggleButtonUpInput"]="M4,9 V15 M8,6 V18 M12,10 V14 M16,8 V16 M20,11 V13 M3,21 L21,3",
        ["PlayerHUDModeToggle"]="M3,8 V3 H8 M16,3 H21 V8 M21,16 V21 H16 M8,21 H3 V16 M12,7 V17 M7,12 H17",
        ["press"]="M3,12 H10 M7,8.5 L10.5,12 L7,15.5 M21,12 H14 M17,8.5 L13.5,12 L17,15.5 M12,4 V20",
        ["key"]="M3,5 H21 V19 H3 Z M7,8 H17 V15 H7 Z",
        ["joystick"]="M12,14 V6 M12,2.5 A1.8,1.8 0 1 1 11.99,2.5 M5,14 H19 V20 H5 Z M15.5,17 H17",
        ["switch"]="M8,2.5 H16 V21.5 H8 Z M10.5,6.5 H13.5 M10.5,17.5 H13.5",
        ["try"]="M5,2.5 H13 V21.5 H5 Z M7.5,6.5 H10.5 M7.5,17.5 H10.5 M18,10 V4 M15.8,6.2 L18,4 L20.2,6.2 M18,14 V20 M15.8,17.8 L18,20 L20.2,17.8",
        ["save"]="M4,4 H17 L20,7 V20 H4 Z M8,4 V9 H15 V4 M7,20 V13 H17 V20",
        ["fly"]="M12,3 L20,19 L12,15 L4,19 Z",
        ["change"]="M4,8 H17 M14,5 L17,8 L14,11 M20,16 H7 M10,13 L7,16 L10,19",
        ["clear"]="M5,5 L19,19 M19,5 L5,19",
        ["graphics"]="M3,4 H21 V17 H3 Z M3,13.5 L8,9 L12,12.5 L16,8 L21,12.5 M9,20.5 H15",
        ["performance"]="M3,3.5 V20.5 H21 M6.5,15.5 L10.5,10 L14,13 L19.5,6",
        ["add"]="M12,4 V20 M4,12 H20",
        ["undo"]="M8.5,4.5 L4,9 L8.5,13.5 M4,9 H14.5 A5,5 0 0 1 14.5,19 H9",
        ["redo"]="M15.5,4.5 L20,9 L15.5,13.5 M20,9 H9.5 A5,5 0 0 0 9.5,19 H15",
        ["history"]="M4.2,9 A8.5,8.5 0 1 1 3.5,12 M4,4 V9 H9 M12,7.5 V12.5 L15.5,14.5"
    }.ToDictionary(x=>x.Key,x=>{var shape=Geometry.Parse(x.Value);shape.Freeze();return shape;});
    public static readonly DependencyProperty KindProperty=DependencyProperty.Register(nameof(Kind),typeof(string),typeof(Symbol),new FrameworkPropertyMetadata("",FrameworkPropertyMetadataOptions.AffectsRender));
    static readonly DependencyProperty InkProperty=TextElement.ForegroundProperty.AddOwner(typeof(Symbol),new FrameworkPropertyMetadata(Brushes.White,FrameworkPropertyMetadataOptions.Inherits|FrameworkPropertyMetadataOptions.AffectsRender));
    public string Kind{get=>(string)GetValue(KindProperty);set=>SetValue(KindProperty,value);}
    internal static bool Knows(string kind)=>shapes.ContainsKey(kind);

    protected override void OnRender(DrawingContext draw)
    {
        var size=Math.Min(ActualWidth,ActualHeight);if(size<4||!shapes.TryGetValue(Kind,out var shape))return;
        draw.PushTransform(new TranslateTransform((ActualWidth-size)/2,(ActualHeight-size)/2));draw.PushTransform(new ScaleTransform(size/24,size/24));
        draw.DrawGeometry(null,new Pen((Brush)GetValue(InkProperty),1.5),shape);draw.Pop();draw.Pop();
    }
}
