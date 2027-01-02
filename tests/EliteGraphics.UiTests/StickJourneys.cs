using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using EliteGraphics.App.Cockpit;
using EliteGraphics.Core.Cockpit;

/// <summary>The stick of an X52: a drawing of its own, and still one device with its throttle.</summary>
internal sealed partial class Journeys
{
    void Part52(string part)=>Choose(In<RadioButton>(part));
    /// <summary>What the throttle does, kept or not.</summary>
    string[] OnThrottle=>KeptChanges.Where(x=>x.StartsWith("ThrottleAxis.")||x.StartsWith("UseBoostJuice.")||x.StartsWith("HyperSuperCombination.")||x.StartsWith("ToggleFlightAssist.")).ToArray();
    /// <summary>The six sides of the three switches in the base, pressed from the window at real points: near the edges of every side and close to both sides of the slanted axis between them.</summary>
    void Switches(string name)
    {
        if(See("AllButton"))Hit("AllButton");string[] ids=["S.T1.UP","S.T1.DOWN","S.T2.UP","S.T2.DOWN","S.T3.UP","S.T3.DOWN"];
        foreach(var (width,height) in new[]{(1120,760),(1440,940)})
        {
            window.Width=width;window.Height=height;UiTests.Pump();var map=Map;var top=(UIElement)window.Content;var tried=0;
            for(var i=0;i<6;i++)
            {
                var all=map.CornersOf(ids[i]);Point At(double across,double down){var upper=all[0]+(all[1]-all[0])*across;var lower=all[3]+(all[2]-all[3])*across;return upper+(lower-upper)*down;}
                foreach(var across in new[]{.04,.2,.5,.8,.96})foreach(var down in new[]{.06,.5,.94})
                {
                    var point=At(across,down);assert(ReferenceEquals(top.InputHitTest(map.TranslatePoint(point,top)),map),$"{name}: nothing lies over T{i+1} at {width}");map.Press(point);UiTests.Pump();
                    assert(Reads("RestName")=="T"+(i+1)&&Map.Chosen==ids[i],$"{name}: T{i+1} pressed at {across:0.00}, {down:0.00} is T{i+1} at {width}: {Reads("RestName")}");tried++;Hit("AllButton");map=Map;
                }
            }
            assert(tried==90,"Every side was pressed");
        }
        Map.Press(Map.Middle("S.T2.DOWN"));UiTests.Pump();foreach(var (width,height) in new[]{(1120,760),(1440,940)}){window.Width=width;window.Height=height;UiTests.Pump();assert(Map.Alone&&Map.Air>=22,$"The two views stand apart beside an open control at {width}: {Map.Air:0}");}Shoot("x52-stick-switch"+(name=="X52"?"-standard":""));
    }
    void OldStickDrawn()
    {
        foreach(var (model,name) in new[]{(Pro,"X52 Pro"),("SaitekX52","X52")})
        {
            var pro=model==Pro;var set=OldSet.Replace(Pro,model);if(!pro)set=set.Replace("Joy_31","Joy_30");
            cockpit=new();OpenHotas(set);var before=GameFiles();var tag=pro?"":"-standard";
            assert(Reads("Title")==name&&In<RadioButton>("ThrottlePart").IsChecked==true&&Map.Keys.ContainsKey("THROTTLE")&&(In<RadioButton>("StickPart").Content as string)=="Stick  11","The throttle comes first, and the stick says how much it does: "+In<RadioButton>("StickPart").Content);
            Part52("StickPart");assert(Reads("Title")==name&&Map.Keys.Keys.All(x=>x.StartsWith("S."))&&Map.Keys["S.TRIGGER"].Does=="Primary fire"&&Map.Keys["S.TRIGGER"].More=="+1"&&Map.Keys["S.FIRE"].Does=="Heat sink"&&Map.Keys["S.C_BUTTON"].Does=="Chaff launcher"&&Map.Keys["S.STICK.Y"].Does.StartsWith("Pitch"),"The stick shows what each of its controls does: "+string.Join(", ",Map.Keys.Select(x=>x.Key+"="+x.Value.Does)));
            assert(Map.Keys["S.MODE.1"].Unsure!=pro&&Map.Keys["S.HAT.UP"].Unsure!=pro,"What is not certain belongs to the model");
            Free();Shoot("x52-stick"+tag);foreach(var (width,height) in new[]{(1120,760),(1440,940)}){window.Width=width;window.Height=height;UiTests.Pump();var cut=CutShort().ToArray();assert(cut.Length==0,$"Nothing is cut at {width}: {string.Join(", ",cut)}");var shy=Map.Keys.Values.Where(x=>{var text=UiTests.Visuals<TextBlock>(x).Single(y=>y.Name=="Name");var free=new TextBlock{Text=text.Text,FontFamily=text.FontFamily,FontSize=text.FontSize};free.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));return free.DesiredSize.Width>text.ActualWidth+1.5;}).Select(x=>x.Does).ToArray();assert(shy.Length==0,$"Every action is there in full at {width}: {string.Join(", ",shy)}");}
            PressAll(name+" stick","RestName");foreach(var id in new[]{"S.STICK","S.C","S.T2.UP","S.T3.DOWN","S.TRIGGER"})Lit(name+" stick",id);
            // The side that is pressed counts.
            Hit("AllButton");void Side(string id,Vector off,string says){Map.Press(Map.Middle(id)+off);UiTests.Pump();assert(Reads("RestName")==says,$"{id} pressed at {off} is {says}: {Reads("RestName")}");Hit("AllButton");}
            Side("S.TRIGGER",new(5,-6),"Trigger");Side("S.TRIGGER",new(-7,6),"Trigger, second stage");Side("S.HAT",new(9,0),"Hat right");Side("S.POV",new(0,9),"POV down");Side("S.MODE",new(0,12),"Mode 1");Side("S.MODE",new(0,-12),"Mode 3");
            Switches(name);
            Take("S.TRIGGER");assert(In<WrapPanel>("Siblings").Children.OfType<RadioButton>().Select(x=>x.Content as string).SequenceEqual(["First stage","Second stage"])&&Reads("RestPlace").Contains("inside the guard")&&Reads("RestPlace").Contains("JOY 1"),"Both stages of the trigger stand beside each other: "+Reads("RestPlace"));Shoot("x52-stick-trigger"+tag);
            // An action on a switch of the base, and another one that is taken already.
            Take("S.T2.UP");assert(Reads("RestName")=="T3"&&Reads("RestPlace").Contains("JOY 11"),"T3 is the upper side of the second switch: "+Reads("RestPlace"));Hit("AddButton");Seek("landing gear");Hit("ActionList","Landing gear");assert(Lines("EffectLines").Any(x=>x.Contains($"Nothing  →  {name} stick T3")),"The effect names the part: "+string.Join(" / ",Lines("EffectLines")));Hit("KeepButton");
            assert(KeptChanges.SequenceEqual([$"LandingGearToggle.Secondary={model} Joy_11"]),"The same device is written as for the throttle: "+string.Join(" ",KeptChanges));
            Take("S.A");Hit("MoveButton");assert(Reads("Title")==name&&See("PickBar")&&See("PartTabs")&&Map.Keys.ContainsKey("S.B"),"A move starts on the stick it comes from");Take("S.B");assert(Lines("EffectFindings").Any(x=>x.Contains("already does"))&&!In<Button>("KeepButton").IsEnabled,"A conflict on the stick holds the change back: "+string.Join(" / ",Lines("EffectFindings")));Shoot("x52-stick-clash"+tag);
            Hit("EffectFindings","Swap the two");Hit("KeepButton");assert(KeptChanges.Contains($"SecondaryFire.Primary={model} Joy_4")&&KeptChanges.Contains($"CycleFireGroupNext.Primary={model} Joy_3")&&Map.Chosen=="S.B"&&OnThrottle.Length==0,"Two controls of the stick change places, and the throttle is not touched: "+string.Join(" ",KeptChanges));
            // A search leads to the part its control is on.
            In<TextBox>("FindBox").Text="engine boost";UiTests.Pump();Hit("ActionList","Engine boost");assert(In<RadioButton>("ThrottlePart").IsChecked==true&&Map.Chosen=="D","An action on the throttle turns the page to it");
            In<TextBox>("FindBox").Text="chaff";UiTests.Pump();Hit("ActionList","Chaff");assert(In<RadioButton>("StickPart").IsChecked==true&&Map.Chosen=="S.C","And one on the stick back again");
            // Kept changes, undo and history belong to the one device.
            var head=In<EliteGraphics.App.HistoryTools>("SetupTools");Part52("ThrottlePart");Press(head.UndoButton);assert(In<RadioButton>("StickPart").IsChecked==true&&KeptChanges.Length==1&&Map.Keys["S.A"].Does=="Secondary fire","Undo shows the part it changed: "+string.Join(" ",KeptChanges));Press(head.RedoButton);assert(KeptChanges.Length==3,"And redo brings it back");
            Close();Open();Nav("CockpitNav");Device("X52Device");Part52("StickPart");assert(Map.Keys["S.T2.UP"].Does=="Landing gear"&&Map.Keys["S.T2.UP"].Unsaved&&Map.Keys["S.B"].Does=="Secondary fire","All of it is there after a restart");
            Tap("ReviewButton");Hit("WriteButton");var made=System.Xml.Linq.XDocument.Parse(PresetFile("Synthetic Console")).Root!;string At(string action,string slot)=>made.Element(action)!.Element(slot)!.Attribute("Device")!.Value+" "+made.Element(action)!.Element(slot)!.Attribute("Key")!.Value;
            assert(At("LandingGearToggle","Secondary")==model+" Joy_11"&&At("SecondaryFire","Primary")==model+" Joy_4"&&At("UseBoostJuice","Primary")==model+" Joy_7"&&At("ThrottleAxis","Binding")==model+" Joy_ZAxis"&&before.All(x=>GameFiles().GetValueOrDefault(x.Key)==x.Value),"The copy has the stick as it was set up and the throttle as it was, and the preset is untouched");Close();Directory.Delete(Path.Combine(root,"cockpit"),true);File.Delete(Path.Combine(Options,"Bindings","Synthetic Console.4.2.binds"));
        }
        // Without the device, without a list, and the move to another stick from the drawing.
        cockpit=new();WriteHotas(Bind("LandingGearToggle",Keyed("Primary","Key_L"))+Bind("ToggleCargoScoop"));File.Delete(Path.Combine(game,"ControlSchemes","DeviceMappings.xml"));OpenCockpit(bound:false);Device("X52Device");Part52("StickPart");
        assert(See("StateBar")&&Map.Keys.ContainsKey("S.TRIGGER"),"The stick is there before the model is known");Map.Press(Map.Spotted("S.FIRE")!.Value);UiTests.Pump();assert(Reads("LookName")=="Fire"&&!Reads("LookPlace").Contains("JOY"),"A press answers: "+Reads("LookName"));Hit("Cards","X52 Pro");assert(Map.Chosen=="S.FIRE"&&See("RestStep"),"And the choice stays once the model is said");
        Hit("AddButton");Seek("cargo");Hit("ActionList","Cargo scoop");Hit("KeepButton");assert(Remembered.Draft("Synthetic").Changes.Single().After.Key=="Joy_2"&&new DeviceKey(Remembered.Draft("Synthetic").Changes.Single().After.Device,null).PlannedId=="x52pro-throttle","It is planned on the one X52: "+string.Join(" ",KeptChanges));Hit("AllButton");Shoot("x52-stick-planned");Close();Directory.Delete(Path.Combine(root,"cockpit"),true);
        // Find by pressing turns to the part that was pressed.
        cockpit=new();var pads=cockpit.Inputs;pads.Connected["x52pro-throttle"]=1;OpenHotas(MixedSet);Hit("PressButton");Until(()=>Reads("PressTitle")=="Press the control.",14);pads.Press("Joy_15");assert(Until(()=>Reads("PressTitle")=="That is Trigger, second stage.",14)&&Map.Chosen=="S.TRIGGER"&&In<RadioButton>("StickPart").IsChecked==true,"The pressed trigger lights up on the stick: "+Reads("PressTitle"));Shoot("x52-stick-pressed");pads.Release("Joy_15");pads.Press("Joy_7");assert(Until(()=>Reads("PressTitle")=="That is button D.",14)&&In<RadioButton>("ThrottlePart").IsChecked==true&&Map.Chosen=="D","And the throttle when something there is pressed");pads.Release("Joy_7");Close();
        // The other preset has the other model. A search that runs is over, and nothing it still says is read with the wrong table.
        if(Directory.Exists(Path.Combine(root,"cockpit")))Directory.Delete(Path.Combine(root,"cockpit"),true);cockpit=new();pads=cockpit.Inputs;pads.Connected["x52pro-throttle"]=1;pads.Connected["x52-throttle"]=1;WriteHotas(MixedSet.Replace(Pro,"SaitekX52"),"Walker");WriteHotas(MixedSet,start:"Synthetic\nSynthetic\nSynthetic\nWalker");OpenCockpit(bound:false);Device("X52Device");
        Hit("PressButton");Until(()=>Reads("PressTitle")=="Press the control.",14);pads.Press("Joy_24");Part<ComboBox>("PresetBox").SelectedIndex=Part<ComboBox>("PresetBox").Items.Count-1;UiTests.Pump();Until(()=>false,.3);
        assert(Reads("Title")=="X52"&&!See("PressStep")&&Map.Chosen==null&&In<RadioButton>("ThrottlePart").IsChecked==true,"Another model ends the search: "+Reads("Title")+" / "+Map.Chosen);assert(Until(()=>pads.Closed==pads.Opened),"And lets go of the controller");
        pads.Release("Joy_24");Hit("PressButton");Until(()=>Reads("PressTitle")=="Press the control.",14);pads.Press("Joy_24");assert(Until(()=>Reads("PressTitle")=="That is Mode 1.",14)&&Map.Chosen=="S.MODE","A new search reads the new model");pads.Release("Joy_24");
        Part<ComboBox>("PresetBox").SelectedIndex=0;UiTests.Pump();assert(Reads("Title")=="X52 Pro"&&!See("PressStep"),"Back again the search is over as well");Close();
        // A signal that belongs to the other part after all: the page goes there.
        if(Directory.Exists(Path.Combine(root,"cockpit")))Directory.Delete(Path.Combine(root,"cockpit"),true);cockpit=new();OpenHotas(MixedSet.Replace(Pro,"SaitekX52")+Button("ExplorationSAAEnter","SaitekX52","Joy_27"));
        foreach(var (from,to,card,part) in new[]{("MFD.FUNCTION","S.MODE.1","Mode 1","StickPart"),("S.MODE.2","MFD.START","Start / Stop","ThrottlePart")})
        {
            Part52(part=="StickPart"?"ThrottlePart":"StickPart");Take(from);Hit("RestPlaceLink");Hit("Cards",card);
            assert(In<RadioButton>(part).IsChecked==true&&Reads("RestName")==card&&Map.Chosen is {} lit&&(lit==to||to.StartsWith(lit))&&Keyboard.FocusedElement is Button,$"{from} is {card}: tab, words, drawing and keyboard agree: {Reads("RestName")} / {Map.Chosen}");
        }
        Close();
    }
}
