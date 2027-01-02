using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EliteGraphics.App.Cockpit;
using EliteGraphics.Core.Cockpit;

/// <summary>A click on a control always shows that it was heard, whatever the preset knows about the device.</summary>
internal sealed partial class Journeys
{
    static int[] Pixels(FrameworkElement part,Window window,out int width)
    {
        var content=(FrameworkElement)window.Content;content.IsHitTestVisible=false;Mouse.Synchronize();UiTests.Pump();
        var shot=new RenderTargetBitmap((int)content.ActualWidth,(int)content.ActualHeight,96,96,PixelFormats.Pbgra32);shot.Render(window);content.IsHitTestVisible=true;
        var at=part.TransformToAncestor(window).TransformBounds(new Rect(part.RenderSize));var box=Int32Rect.Empty;box=new((int)at.X,(int)at.Y,Math.Min((int)at.Width,shot.PixelWidth-(int)at.X),Math.Min((int)at.Height,shot.PixelHeight-(int)at.Y));
        var raw=new int[box.Width*box.Height];shot.CopyPixels(box,raw,box.Width*4,0);width=box.Width;return raw;
    }
    static bool IsAmber(int p)=>((p>>16)&255)>235&&((p>>8)&255) is >130 and <170&&(p&255)<40;
    /// <summary>Every control of the device on the page, pressed where it is drawn. Name: where the page says which one it is.</summary>
    void PressAll(string state,string name)
    {
        foreach(var (width,height) in new[]{(1120,760),(1440,940)})
        {
            window.Width=width;window.Height=height;UiTests.Pump();if(See("AllButton"))Hit("AllButton");
            var map=Map;var seen=new HashSet<string>();var drawn=map.Pressable;
            // First from the whole device, then from one control to the next while one is open.
            foreach(var id in drawn.Concat(drawn.Reverse()))
            {
                var point=map.Spotted(id);assert(point!=null,$"{state}: {id} can be reached with the pointer at {width}");
                var above=(UIElement)window.Content;assert(ReferenceEquals(above.InputHitTest(map.TranslatePoint(point!.Value,above)),map),$"{state}: nothing lies over {id} at {width}");
                map.Press(point.Value);UiTests.Pump();
                assert(map.Chosen==id&&See("Side")&&Reads(name).Length>0,$"{state}: a press on {id} chooses it and says what it is at {width}: {map.Chosen} / {Reads(name)}");seen.Add(Reads(name));
                assert(!map.Keys.Values.Any(x=>x.Ringed),"A press leaves no keyboard frame");
            }
            assert(seen.Count>=Math.Min(drawn.Count,7),$"{state}: they are told apart: {string.Join(", ",seen)}");
        }
    }
    /// <summary>The chosen control is lit on the drawing and nowhere else.</summary>
    void Lit(string state,string id)
    {
        var map=Map;map.Choose(null);UiTests.Pump();var before=Pixels(map,window,out _);map.Press(map.Spotted(id)!.Value);UiTests.Pump();var after=Pixels(Map,window,out var width);
        if(before.Length!=after.Length)return;
        var box=map.Around(id);var changed=Enumerable.Range(0,after.Length).Where(x=>before[x]!=after[x]).ToArray();var amber=changed.Count(x=>IsAmber(after[x]));var outside=changed.Count(x=>!box.Any(y=>y.Contains(x%width,x/width)));
        assert(amber>=20,$"{state}: {id} is filled, {amber} pixels");assert(outside==0,$"{state}: the light of {id} ends near it, {outside} pixels do not");
    }
    void PickAnywhere()
    {
        var mappings=Path.Combine(game,"ControlSchemes","DeviceMappings.xml");var plain=Bind("LandingGearToggle",Keyed("Primary","Key_L"))+Bind("ToggleCargoScoop");
        void Unlisted(string device){WriteHotas(plain);File.Delete(mappings);OpenCockpit(bound:false);Device(device);}
        cockpit=new();
        // A preset without the device, and no list of controllers in the game folder.
        Unlisted("X56Device");var before=GameFiles();Shoot("pick-none-stick");assert(See("StateBar")&&Reads("StateText").StartsWith("The X56 stick is not in this preset yet."),"It says what is missing: "+Reads("StateText"));Free();
        PressAll("no stick in the preset","RestName");Lit("no stick in the preset","TRIGGER");Lit("no stick in the preset","A");
        Map.Press(Map.Spotted("TRIGGER")!.Value);UiTests.Pump();assert(Reads("RestName")=="Trigger"&&Reads("RestPlace").Contains("JOY 1")&&!See("LookPart")&&See("AddButton"),"What it is, and what can be done: "+Reads("RestPlace"));Shoot("pick-none-stick-chosen");
        // The keyboard has the same way: the whole device, a row, and back.
        Hit("AllButton");assert(!See("Side")&&Map.Keys.Values.All(x=>x.IsEnabled&&x.IsVisible),"The whole device is there");
        Map.Keys["B"].Focus();Strike(Key.Space);assert(Map.Chosen=="B"&&Reads("RestName")=="Button B"&&See("Side"),"Space on a row chooses it: "+Reads("RestName"));
        assert(Keyboard.FocusedElement is Button,"The keyboard moves on to what opened: "+Keyboard.FocusedElement);Strike(Key.Escape);assert(!See("Side")&&Map.Keys["B"].IsKeyboardFocused&&Map.Keys["B"].Ringed,"Escape goes back to the row, and the frame shows where the keyboard is");Close();
        // Which X52 it is makes a difference.
        Unlisted("X52Device");PressAll("throttle not chosen","LookName");Map.Press(Map.Spotted("D")!.Value);UiTests.Pump();assert(Reads("LookName")=="Button D"&&!Reads("LookPlace").Contains("JOY")&&Reads("CardTitle")=="Which X52 do you have?","No number before the model is known: "+Reads("LookPlace"));Shoot("pick-model");
        Map.Press(Map.Spotted("NUB")!.Value);UiTests.Pump();assert(Map.Chosen=="NUB"&&Reads("LookName")=="Mouse nub"&&Reads("LookText").Contains("as a mouse"),"The mouse nub answers too");Shoot("pick-nub");
        Map.Press(Map.Spotted("D")!.Value);UiTests.Pump();Hit("Cards","X52 Pro");assert(Map.Chosen=="D"&&Reads("RestPlace").Contains("JOY 7")&&!See("LookPart"),"The choice stays when the model is known, and it can be worked with: "+Reads("RestPlace"));
        PressAll("Pro not in the preset","RestName");assert(Same(before)||GameFiles().Count==before.Count,"Nothing is written");Close();
        // Elite lists it, so it can be worked with at once. The standard model has its own set of known numbers.
        Directory.Delete(Path.Combine(root,"cockpit"),true);WriteHotas(plain);OpenCockpit(bound:false);Device("X52Device");Map.Press(Map.Spotted("E")!.Value);UiTests.Pump();Hit("Cards","X52");assert(Map.Chosen=="E"&&See("RestStep")&&!See("LookPart")&&Reads("RestName")=="Button E","Once it is clear which one it is, the same control is open for work: "+Reads("RestName"));
        PressAll("standard X52",See("LookPart")?"LookName":"RestName");Close();
        // Two of one kind.
        OpenHotas(Button("PrimaryFire",X56,"Joy_1").Replace("Key=\"Joy_1\"","DeviceIndex=\"0\" Key=\"Joy_1\"")+Button("SecondaryFire",X56,"Joy_3").Replace("Key=\"Joy_3\"","DeviceIndex=\"1\" Key=\"Joy_3\""),"X56Device");
        PressAll("two sticks","LookName");Map.Press(Map.Spotted("TRIGGER")!.Value);UiTests.Pump();assert(Reads("LookText")=="What it does is not known until you say which one is meant."&&Reads("CardTitle")=="Which X56 stick?","Unknown is not unassigned: "+Reads("LookText"));Shoot("pick-several");
        Hit("AllButton");assert(Map.Keys["TRIGGER"].Does=="not known"&&See("StateBar"),"Nor on the whole device: "+Map.Keys["TRIGGER"].Does);Choose(Map.Keys["TRIGGER"]);Press(UiTests.Visuals<Button>(In<ItemsControl>("Cards")).First());assert(Map.Chosen=="TRIGGER"&&See("RestStep")&&Lines("RestGroups").Contains("Primary fire"),"Once it is said, the trigger has its action: "+string.Join(" / ",Lines("RestGroups")));Close();
        // No preset at all.
        WriteHotas(MixedSet);File.Delete(Path.Combine(Options,"Bindings","StartPreset.4.start"));OpenCockpit(bound:false);
        foreach(var device in new[]{"X56Device","X52Device"}){Device(device);assert(See("Unread")&&See("Drawing"),"The device is there without a preset");PressAll("no preset, "+device,"LookName");assert(Reads("LookText")=="What it does in Elite is not known."&&See("Unread")&&!See("RestActions")&&!In<Button>("PressButton").IsVisible,"It says so, and offers no change: "+Reads("LookText"));}
        Map.Press(Map.Spotted("D")!.Value);UiTests.Pump();Shoot("pick-unread");Close();
        // And with everything known, without the choice between two sticks from above.
        Directory.Delete(Path.Combine(root,"cockpit"),true);OpenHotas(MixedSet);PressAll("everything known",See("LookPart")?"LookName":"RestName");Lit("everything known","MOUSE");Lit("everything known","THROTTLE");Device("X56Device");PressAll("everything known","RestName");
        Map.Press(Map.Spotted("A")!.Value);UiTests.Pump();Shoot("pick-known");Close();
    }

    /// <summary>One sign for the chosen control, and a frame only for the keyboard.</summary>
    void PanelFrames()
    {
        cockpit=new();OpenCockpit();var panel=Part<PanelDrawing>("Panel");
        // Without a profile a switch still says which one it is.
        panel.Keys["NAV"].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));UiTests.Pump();assert(panel.Keys["NAV"].IsChecked==true&&Says("NoProfileControl").StartsWith("NAV"),"A press without a profile is answered: "+Says("NoProfileControl"));Shoot("pick-no-profile");
        MakeProfile("Exploration");Assign("BEACON","cargo scoop","Cargo scoop");Assign("IGNITION.L","heat sink","Heat sink");
        foreach(var (width,height) in new[]{(1120,760),(1440,940)})
        {
            window.Width=width;window.Height=height;UiTests.Pump();
            int Inked(int[] shot,int wide,Geometry place){var ink=0;var box=place.Bounds;for(var y=(int)box.Top;y<(int)box.Bottom;y++)for(var x=(int)box.Left;x<(int)box.Right;x++){if(!place.FillContains(new Point(x+.5,y+.5)))continue;var p=shot[y*wide+x];if(((p>>16)&255)>190&&((p>>8)&255)>150&&(p&255)>90)ink++;}return ink;}
            SelectControl("GEAR");var far=Pixels(panel,window,out var row);SelectControl("COWL");var near=Pixels(panel,window,out _);
            foreach(var id in panel.Keys.Keys.ToArray())
            {
                // With the pointer there is the fill and its light. The printed words stay as they were.
                SelectControl(id);panel.Keys[id].Focus();UiTests.Pump();assert(panel.Keys[id].IsKeyboardFocused&&panel.Keys[id].IsChecked==true&&panel.Keys.Values.All(x=>!x.Ringed),$"{id}: a press leaves no frame at {width}");var pointer=Pixels(panel,window,out var wide);
                assert(pointer.Count(IsAmber)>=20,$"{id} is filled at {width}: {pointer.Count(IsAmber)}");
                foreach(var (word,box) in panel.Printed.Where(x=>!id.StartsWith("IGNITION")||x.Text!=PanelArt.Printed(id)))
                {
                    var plain=Inked(box.Bounds.X>panel.Face.X+panel.Face.Width/2?near:far,row,box);assert(Inked(pointer,wide,box)>=plain*.7,$"{word} can be read with {id} chosen at {width}: {Inked(pointer,wide,box)} of {plain}");
                }
                // With the keyboard there is a frame as well, and the words are clear of it.
                Strike(Key.LeftShift);assert(panel.Keys[id].Ringed,$"{id}: the keyboard has its frame at {width}");var keyboard=Pixels(panel,window,out _);
                var framed=Enumerable.Range(0,keyboard.Length).Where(x=>keyboard[x]!=pointer[x]).ToArray();assert(framed.Length>20,$"{id}: the frame can be seen at {width}");
                var over=panel.Printed.Where(x=>!id.StartsWith("IGNITION")||x.Text!=PanelArt.Printed(id)).Where(x=>framed.Any(p=>x.Place.FillContains(new Point(p%wide+.5,p/wide+.5)))).Select(x=>x.Text).ToArray();assert(over.Length==0,$"{id}: the frame crosses no words at {width}: {string.Join(", ",over)}");
            }
        }
        SelectControl("BEACON");panel.Keys["BEACON"].Focus();Shoot("panel-pointer");Strike(Key.LeftShift);Shoot("panel-keyboard");SelectControl("IGNITION.L");panel.Keys["IGNITION.L"].Focus();Shoot("panel-pointer-stop");SelectControl("GEAR");panel.Keys["GEAR"].Focus();Shoot("panel-pointer-gear");Close();
    }
}
