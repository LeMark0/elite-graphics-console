using System.Text;
using EliteGraphics.Core.Cockpit;

/// <summary>Whole presets before and after, both written by hand. Nothing here is worked out by the code under test.</summary>
static partial class CockpitTests
{
    /// <summary>Two modifiers that are not in the order of their names, an index, a long press, an inverted axis with a deadzone, and parts no reader knows.</summary>
    static string Full(string name,string gearSlot,string scoopSlot,string yawSlot,string heatSlot)=>$"""
        <?xml version="1.0" encoding="UTF-8" ?>
        <Root PresetName="{name}" MajorVersion="4" MinorVersion="2">
          <KeyboardLayout>en-GB</KeyboardLayout>
          <LandingGearToggle>
            {gearSlot}
            <Secondary Device="{"{NoDevice}"}" Key="" />
            <ToggleOn Value="1" />
          </LandingGearToggle>
          <ToggleCargoScoop>
            <Primary Device="{"{NoDevice}"}" Key="" />
            {scoopSlot}
          </ToggleCargoScoop>
          <YawAxisRaw>
            {yawSlot}
            <Inverted Value="1" />
            <Deadzone Value="0.05000000" />
          </YawAxisRaw>
          <DeployHeatSink>
            {heatSlot}
            <Secondary Device="{"{NoDevice}"}" Key="" />
          </DeployHeatSink>
        </Root>
        """;
    const string gearBefore="""
        <Primary Device="SaitekX52Pro" DeviceIndex="1" Key="Joy_3" Future="slot">
              <Modifier Device="SaitekX52Pro" DeviceIndex="1" Key="Joy_4" Future="four" />
              <Modifier Device="SaitekX52Pro" DeviceIndex="1" Key="Joy_31" Future="switch" />
              <Hold Value="1" />
              <Future Value="kept"><Deep Value="1" /></Future>
            </Primary>
        """,scoopBefore="""
        <Secondary Device="Keyboard" Key="Key_Home" Future="slot">
              <Modifier Device="Keyboard" Key="Key_LeftShift" Future="shift" />
              <Future Value="kept" />
            </Secondary>
        """,yawBefore="""<Binding Device="SaitekX52Pro" DeviceIndex="1" Key="Joy_RZAxis" Future="slot" />""",heatBefore="""<Primary Device="SaitekX52Pro" DeviceIndex="1" Key="Joy_4" />""";
    static string Before_=>Full("Pilot",gearBefore,scoopBefore,yawBefore,heatBefore);
    // All of the old stick's inputs to the new one, one after the other. The new names sort the other way round than the old ones.
    const string gearMoved="""
        <Primary Device="SaitekX56Joystick" DeviceIndex="0" Key="Joy_1" Future="slot">
              <Modifier Device="SaitekX56Joystick" DeviceIndex="0" Key="Joy_9" Future="four" />
              <Modifier Device="SaitekX56Joystick" DeviceIndex="0" Key="Joy_2" Future="switch" />
              <Hold Value="1" />
              <Future Value="kept"><Deep Value="1" /></Future>
            </Primary>
        """,yawMoved="""<Binding Device="SaitekX56Joystick" DeviceIndex="0" Key="Joy_RZAxis" Future="slot" />""",heatMoved="""<Primary Device="SaitekX56Joystick" DeviceIndex="0" Key="Joy_9" />""";
    static MapDraft AllMoved(ControlMap map)=>new[]{("Joy_4","Joy_9"),("Joy_31","Joy_2"),("Joy_3","Joy_1"),("Joy_RZAxis","Joy_RZAxis")}.Aggregate(new MapDraft{Preset="Pilot"},(draft,x)=>Done(MapEditor.Move(map,draft,In(pro,x.Item1,1),In(x56,x.Item2,0))));
    // The trigger and the switch change places.
    const string gearSwapped="""
        <Primary Device="SaitekX52Pro" DeviceIndex="1" Key="Joy_31" Future="slot">
              <Modifier Device="SaitekX52Pro" DeviceIndex="1" Key="Joy_4" Future="four" />
              <Modifier Device="SaitekX52Pro" DeviceIndex="1" Key="Joy_3" Future="switch" />
              <Hold Value="1" />
              <Future Value="kept"><Deep Value="1" /></Future>
            </Primary>
        """;
    // Cleared or replaced: the modifiers and the long press were part of the old input. What nobody knows was not.
    const string gearCleared="""
        <Primary Device="{NoDevice}" Key="" Future="slot">
              <Future Value="kept"><Deep Value="1" /></Future>
            </Primary>
        """,scoopAssigned="""
        <Secondary Device="SaitekX56Joystick" DeviceIndex="0" Key="Joy_5" Future="slot">
              <Future Value="kept" />
            </Secondary>
        """,scoopShift="""
        <Secondary Device="Keyboard" Key="Key_F5" Future="slot">
              <Modifier Device="Keyboard" Key="Key_LeftShift" Future="shift" />
              <Future Value="kept" />
            </Secondary>
        """,scoopControl="""
        <Secondary Device="Keyboard" Key="Key_F5" Future="slot">
              <Future Value="kept" />
            <Modifier Device="Keyboard" Key="Key_LeftControl" /></Secondary>
        """;
    static IEnumerable<(string What,Func<ControlMap,MapDraft> Draft,string After)> Exact()
    {
        var empty=new MapDraft{Preset="Pilot"};
        yield return ("move",AllMoved,Full("Panel",gearMoved,scoopBefore,yawMoved,heatMoved));
        yield return ("swap",map=>Done(MapEditor.Move(map,empty,In(pro,"Joy_3",1),In(pro,"Joy_31",1),null,true)),Full("Panel",gearSwapped,scoopBefore,yawBefore,heatBefore));
        yield return ("clear",map=>Done(MapEditor.Clear(map,empty,[First(gear)])),Full("Panel",gearCleared,scoopBefore,yawBefore,heatBefore));
        yield return ("assign",map=>Done(MapEditor.Assign(map,empty,In(x56,"Joy_5",0),scoop,SlotKind.Secondary)),Full("Panel",gearBefore,scoopAssigned,yawBefore,heatBefore));
    }

    static void HotasExact(Action<string,Action> test)
    {
        static ControlMap Before_Map()=>Ready(Map(Listed(new Elite()).Start("Pilot").Own("Pilot.4.2.binds",Before_)));
        static string Made(IEnumerable<SlotChange> changes)=>Encoding.UTF8.GetString(PresetText.Rewrite(Encoding.UTF8.GetBytes(Before_),"Panel",changes.ToDictionary(x=>x.Id,x=>new PresetText.Value(x.After,x.Moved))));
        test("HOTAS exact: a move, a swap, a clear and a new input give this preset and no other",()=>{foreach(var (what,draft,after) in Exact())Is(Made(draft(Before_Map()).Changes),after,what);});
        test("HOTAS exact: a panel key in an occupied slot keeps what nobody knows there",()=>
        {
            string Panel(params string[] held)=>Encoding.UTF8.GetString(PresetText.Rewrite(Encoding.UTF8.GetBytes(Before_),"Panel",new Dictionary<string,BindingSlot>{[scoop]=new("Keyboard",null,"Key_F5",[..held.Select(x=>new BindingKey("Keyboard",null,x))])}));
            Is(Panel("Key_LeftShift"),Full("Panel",gearBefore,scoopShift,yawBefore,heatBefore));Is(Panel("Key_LeftControl"),Full("Panel",gearBefore,scoopControl,yawBefore,heatBefore));
        });
        test("HOTAS exact: a modifier is followed through several moves, and a way back leaves nothing",()=>
        {
            var map=Before_Map();var empty=new MapDraft{Preset="Pilot"};static string Went(MapDraft x)=>string.Join(' ',x.Changes.Single(y=>y.Id==First(gear)).Moved?.Select(y=>y.From.Key+">"+y.To.Key)??[]);
            var all=AllMoved(map);Is(Went(all),"Joy_31>Joy_2 Joy_4>Joy_9");Is(string.Join(' ',all.Changes.Where(x=>x.Moved!=null).Select(x=>x.Id.ActionId)),gear,"only where a modifier moved");
            var round=Done(MapEditor.Move(map,Done(MapEditor.Move(map,empty,In(pro,"Joy_4",1),In(x56,"Joy_6",0))),In(x56,"Joy_6",0),In(pro,"Joy_4",1)));Is(round,empty);
            // The two modifiers change places while the trigger moves: the slot has the same two, each with the other's part.
            var crossed=Done(MapEditor.Move(map,Done(MapEditor.Move(map,empty,In(pro,"Joy_4",1),In(pro,"Joy_31",1),null,true)),In(pro,"Joy_3",1),In(pro,"Joy_7",1)));
            Is(Went(Done(MapEditor.Move(map,Done(MapEditor.Move(map,empty,In(pro,"Joy_3",1),In(pro,"Joy_7",1))),In(pro,"Joy_4",1),In(pro,"Joy_31",1),null,true))),"Joy_31>Joy_4 Joy_4>Joy_31");
            Is(Made([crossed.Changes.Single(x=>x.Id==First(gear))]),Made([crossed.Changes.Single(x=>x.Id==First(gear)) with{Moved=null}]),"a swap of two that were held together is no change, so it leaves no trace");
            // A step back turns it round, and the book keeps it.
            var back=MapEditor.Revert(map,all,[First(gear)]).Steps.Single();Is(string.Join(' ',back.Moved!.Select(x=>x.From.Key+">"+x.To.Key)),"Joy_2>Joy_31 Joy_9>Joy_4");var root=Folder();var store=new CockpitStore(root);store.SaveHotas(store.Hotas.With(all));Is(new CockpitStore(root).Hotas.Draft("Pilot"),all);
            var file=At(root,"hotas.json");var whole=File.ReadAllText(file);foreach(var bad in new[]{whole.Replace("\"From\": {","\"From\": null, \"Gone\": {"),whole.Replace("\"Moved\": [","\"Moved\": [null,")}){True(bad!=whole);File.WriteAllText(file,bad);Is(string.Join(' ',store.Unreadable),"hotas.json");}
            Throws<ArgumentException>(()=>new SlotChange(First(gear),BindingSlot.Empty,BindingSlot.Empty,[new(new(pro,1,"Joy_4"),new(x56,0,"Joy_1")),new(new(pro,1,"Joy_31"),new(x56,0,"Joy_1"))]));
        });
        test("HOTAS exact: what cannot be carried over safely is refused",()=>
        {
            var odd=Before_.Replace("<Root ","<Root xmlns:x=\"made-up\" ").Replace("Future=\"slot\"","x:Future=\"slot\"");Throws<System.Xml.XmlException>(()=>PresetText.Rewrite(Encoding.UTF8.GetBytes(odd),"Panel",new Dictionary<SlotId,PresetText.Value>{[First(gear)]=new(BindingSlot.Empty)}));
        });
        test("HOTAS exact: both writers give these presets on disk, alone and one after the other",()=>
        {
            WindowsOnly();
            foreach(var (what,draft,after) in Exact()){var hangar=Joined(Pair(gear));hangar.Put("Pilot.4.2.binds",Before_);Put(hangar,draft(MapOf(hangar)));Is(hangar.Text("Panel.4.2.binds"),after,what);Is(hangar.Text("Pilot.4.2.binds"),Before_);}
            foreach(var panelFirst in new[]{true,false})
            {
                var hangar=Joined(Before_Body,("COWL",Key(scoop,"Key_F5","Key_LeftShift")));hangar.Put("Pilot.4.2.binds",Before_);var draft=AllMoved(MapOf(hangar));
                if(panelFirst)hangar.Write("Panel",scoop);else Put(hangar,draft);Is(hangar.Text("Panel.4.2.binds"),panelFirst?Full("Panel",gearBefore,scoopShift,yawBefore,heatBefore):Full("Panel",gearMoved,scoopBefore,yawMoved,heatMoved));
                if(panelFirst)Put(hangar,draft);else hangar.Write("Panel",scoop);Is(hangar.Text("Panel.4.2.binds"),Full("Panel",gearMoved,scoopShift,yawMoved,heatMoved));
            }
        });
    }
    const string Before_Body="<ToggleCargoScoop><Primary Device=\"{NoDevice}\" Key=\"\"/><Secondary Device=\"{NoDevice}\" Key=\"\"/></ToggleCargoScoop>";
}
