using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

/// <summary>Controller drafts in the same copy as the panel's routes.</summary>
static partial class CockpitTests
{
    /// <summary>The device list sits in the data folder, where a second process finds it too.</summary>
    static Hangar Joined(string body,params (string Control,Assignment Value)[] all)
    {
        var hangar=new Hangar(body,all);hangar.Game=Path.Combine(hangar.Data,"game");Directory.CreateDirectory(Path.Combine(hangar.Game,"ControlSchemes"));
        File.Copy(Path.Combine(Listed(new Elite()).Game,"ControlSchemes","DeviceMappings.xml"),Path.Combine(hangar.Game,"ControlSchemes","DeviceMappings.xml"));return hangar;
    }
    static ControlMap MapOf(Hangar hangar,string? preset=null)=>Ready(new BindingsReader(hangar.Bindings,hangar.Game).ReadMap(preset));
    static MapPlan Joins(Hangar hangar,MapDraft draft,string name="Panel",params PanelUse[] panel)=>hangar.Setup.PlanMap(MapOf(hangar),draft,panel,name);
    static SetupReceipt Put(Hangar hangar,MapDraft draft,string name="Panel",params PanelUse[] panel){var plan=Joins(hangar,draft,name,panel);Is(plan.Problem,SetupProblem.None,string.Join("; ",plan.Findings.Select(Say)));return hangar.Setup.WriteMap(plan);}
    static MapDraft To(Hangar hangar,params (string Token,string Action,SlotKind Slot)[] all)=>all.Aggregate(new MapDraft{Preset="Pilot"},(draft,x)=>Done(MapEditor.Assign(MapOf(hangar),draft,In(x56,x.Token),x.Action,x.Slot)));
    /// <summary>A slot as the file has it, without the app's reader.</summary>
    static string Raw(string text,string action,string side="Secondary"){var x=XDocument.Parse(text).Root!.Element(action)!.Element(side)!;return (string)x.Attribute("Device")!+(string?)x.Attribute("DeviceIndex")+" "+(string)x.Attribute("Key")!;}
    static string Slots(IEnumerable<SlotChange> all)=>string.Join(' ',all.Select(x=>$"{x.Id.ActionId}.{x.Id.Slot}:{x.After.Key}"));
    static readonly (string,string,SlotKind) one=("Joy_7",gear,SlotKind.Primary);

    /// <summary>Answers that are counted until they are given back.</summary>
    sealed class Yes
    {
        public int Out;public Action? OnBack;
        public IDisposable Give(){Out++;return new One(this);}
        sealed class One(Yes owner) : IDisposable{public void Dispose(){owner.Out--;owner.OnBack?.Invoke();}}
    }
    /// <summary>A reviewed write from one side.</summary>
    static (Action<Func<IDisposable?>?> Write,object Plan) Writers(Hangar hangar,bool byPanel)
    {
        if(byPanel){var panel=hangar.Plan();Is(panel.Problem,SetupProblem.None);return (still=>hangar.Setup.Write(panel,[],still),panel);}
        var stick=Joins(hangar,To(hangar,one));Is(stick.Problem,SetupProblem.None);return (still=>hangar.Setup.WriteMap(stick,still),stick);
    }

    static void HotasCopies(Action<string,Action> test)
    {
        test("HOTAS: rewriting a slot changes its input and nothing else, byte for byte",()=>
        {
            foreach(var line in new[]{"\n","\r\n","\r"})foreach(var mark in new[]{"","\uFEFF"})
            {
                string Text(string name,string a,string b,string c,string d)=>mark+$"""
                    <?xml version="1.0" encoding="UTF-8" ?>
                    <Root PresetName="{name}" MajorVersion="4" MinorVersion="2"><!-- ü -->
                    	<{gear}>
                    		{a}
                    		{b}
                    		<ToggleOn Value="1" />
                    	</{gear}>
                    	<{yaw}>{c}<Inverted Value="1" /><Deadzone Value="0.05" /></{yaw}>
                    	<{scoop}>{d}<Secondary Device='{"{NoDevice}"}'   Key="" /></{scoop}>
                    </Root>
                    """.ReplaceLineEndings(line);
                string A(string device,string key,string held)=>$"<Primary Device=\"{device}\" Key=\"{key}\" Odd=\"a &gt; b\">\n\t\t\t<Modifier Device=\"{held}\" Key=\"Joy_31\" Old=\"1\" />\n\t\t\t<Future Value=\"2\" />\n\t\t\t<Hold Value=\"1\" />\n\t\t</Primary>";
                var before=Encoding.UTF8.GetBytes(Text("Pilot",A(pro,"Joy_7",pro),"<Secondary Device=\"Keyboard\" Key=\"Key_L\" Hold=\"1\" />",$"<Binding Device=\"{pro}\" Key=\"Joy_RZAxis\" />","<Primary Device=\"{NoDevice}\" Key=\"\" />"));
                PresetText.Value Keep(BindingSlot slot,params ModifierMove[] moved)=>new(slot,moved);
                var after=PresetText.Rewrite(before,"Next",new Dictionary<SlotId,PresetText.Value>{[First(gear)]=Keep(new(x56,null,"Joy_3",[new(x56,null,"Joy_5")],true),new ModifierMove(new(pro,null,"Joy_31"),new(x56,null,"Joy_5"))),[Second(gear)]=Keep(new(x56,null,"Joy_4",[],true)),[AxisSlot(yaw)]=Keep(new(x56,0,"Joy_RXAxis",[])),[First(scoop)]=Keep(new(x56,null,"Joy_9",[]))});
                Is(Encoding.UTF8.GetString(after),Text("Next",A(x56,"Joy_3",x56).Replace("Joy_31","Joy_5"),$"<Secondary Device=\"{x56}\" Key=\"Joy_4\" Hold=\"1\" />",$"<Binding Device=\"{x56}\" DeviceIndex=\"0\" Key=\"Joy_RXAxis\" />",$"<Primary Device=\"{x56}\" Key=\"Joy_9\" />"),line.Length+mark);
                // An assigned input has no modifiers and no long press. What this app does not know stays.
                var plain=Encoding.UTF8.GetString(PresetText.Rewrite(before,"Next",new Dictionary<SlotId,PresetText.Value>{[First(gear)]=Keep(new(x56,null,"Joy_3",[])),[Second(gear)]=Keep(BindingSlot.Empty)}));
                True(plain.Contains("<Future Value=\"2\" />")&&!plain.Contains("Hold")&&!plain.Contains("Modifier"));True(plain.Contains("<Secondary Device=\"{NoDevice}\" Key=\"\" />"));Is(string.Join(' ',Regex.Matches(plain,"\r\n|\r|\n").Select(x=>x.Value).Distinct()),line);
            }
            var twice=Encoding.UTF8.GetBytes(Preset("Pilot",Pair(gear)+Pair(gear)));Throws<InvalidDataException>(()=>PresetText.Rewrite(twice,"X",new Dictionary<SlotId,PresetText.Value>{[First(gear)]=new(new(x56,null,"Joy_1",[]))}));
        });
        test("HOTAS: a draft goes into a copy of its own, the pilot's files stay, and undo removes the copy and keeps the draft",()=>
        {
            WindowsOnly();var hangar=Joined(Pair(gear,Keyboard("Key_L"))+Pair(scoop)+AxisOf(yaw,On(pro,"Joy_RZAxis"),"1","0.05"));var all=hangar.Everything;var pilot=hangar.Text("Pilot.4.2.binds");
            var draft=To(hangar,one,("Joy_RZAxis",yaw,SlotKind.Axis));hangar.Store.SaveHotas(hangar.Store.Hotas.With(draft));var plan=Joins(hangar,draft);Is(hangar.Everything,all,"planning writes nothing");
            Is(plan.Problem,SetupProblem.None);Is(plan.Changes,draft.Changes);Is(plan.SourcePreset,"Pilot");Is(plan.TargetFile,"Panel.4.2.binds");True(!plan.UpdatesCopy&&plan.Leaves.Count+plan.PanelLeaves.Count+plan.Conflicts.Count==0);Is(hangar.Setup.SuggestNameFor(MapOf(hangar)),"Pilot Console");
            var receipt=hangar.Setup.WriteMap(plan);Is(hangar.Text("Pilot.4.2.binds"),pilot);
            Is(hangar.Text("Panel.4.2.binds"),pilot.Replace("\"Pilot\"","\"Panel\"").Replace(Slot("Primary",Keyboard("Key_L")),$"<Primary Device=\"{x56}\" Key=\"Joy_7\" />").Replace($"<Binding {On(pro,"Joy_RZAxis")}/>",$"<Binding Device=\"{x56}\" Key=\"Joy_RZAxis\" />"));
            Is(receipt.MapChanges,draft.Changes);Is(receipt.Rows.Count,0);Is(hangar.Setup.Last(),receipt);True(!receipt.IsActive(MapOf(hangar)));Is(Joins(hangar,draft).Problem,SetupProblem.NothingToDo,"written and waiting for Elite");
            hangar.Select("Panel");True(receipt.IsActive(MapOf(hangar))&&hangar.Setup.IsOurs(hangar.Active));Is(Held(MapOf(hangar),new(){Preset="Panel"},First(gear)),x56+" Joy_7");Is(hangar.Setup.SuggestNameFor(MapOf(hangar)),"Panel 2");Is(hangar.Refused(()=>hangar.Setup.Undo(receipt.Id)),SetupProblem.CopyInUse);
            hangar.Select("Pilot");hangar.Setup.Undo(receipt.Id);Is(hangar.Everything,all);True(hangar.Setup.Last()==null);Is(hangar.Store.Hotas.Draft("Pilot"),draft);
        });
        test("HOTAS: a receipt with controller changes is not one an older version reads",()=>
        {
            WindowsOnly();var hangar=Joined(Pair(gear)+Pair(scoop),("COWL",Key(scoop,"Key_F5")));string Schema(SetupReceipt x)=>Regex.Match(File.ReadAllText(Path.Combine(hangar.Data,"cockpit","setup",x.Id,"receipt.json")),"\"Schema\": ([0-9]+)").Groups[1].Value;
            Is(Schema(hangar.Write()),"1","a panel's copy stays readable for both");Is(Schema(Put(hangar,To(hangar,one))),"2");hangar.Add(("COWL",Key(scoop,"Key_F6")));Is(Schema(hangar.Write()),"2","also when the panel writes next");
            var file=Path.Combine(hangar.Data,"cockpit","setup",hangar.Setup.Last()!.Id,"receipt.json");File.WriteAllText(file,File.ReadAllText(file).Replace("\"Schema\": 2","\"Schema\": 1"));Is(hangar.Plan().Problem,SetupProblem.ChangedSince,"a receipt that does not say what it holds counts for nothing");
        });
        test("HOTAS: the panel and a controller share one copy, whichever writes first, and undo and a new write keep both",()=>
        {
            WindowsOnly();
            foreach(var panelFirst in new[]{true,false})
            {
                var hangar=Joined(Pair(gear)+Pair(scoop)+Pair(heat)+AxisOf(yaw,On(pro,"Joy_RZAxis")),("COWL",Key(scoop,"Key_F5")));var draft=To(hangar,one,("Joy_8",scoop,SlotKind.Primary),("Joy_RZAxis",yaw,SlotKind.Axis));
                void Panel(){var plan=hangar.Plan();Is(plan.Problem,SetupProblem.None);Is(hangar.Setup.Preview(plan,[]),new());hangar.Setup.Write(plan,[]);}void Stick(){var plan=Joins(hangar,draft);True(plan.Leaves.Count+plan.PanelLeaves.Count==0);Put(hangar,draft);}
                string Copy()=>hangar.Text("Panel.4.2.binds");void Both(){Is($"{Raw(Copy(),gear,"Primary")}, {Raw(Copy(),scoop,"Primary")}, {Raw(Copy(),scoop)}, {Raw(Copy(),yaw,"Binding")}",$"{x56} Joy_7, {x56} Joy_8, Keyboard Key_F5, {x56} Joy_RZAxis");Is(hangar.Setup.Last()!.MapChanges.Count,3);Is(hangar.Setup.Last()!.Rows.Single().ActionId,scoop);}
                if(panelFirst)Panel();else Stick();var first=Copy();if(panelFirst)Stick();else Panel();Both();var second=Copy();
                Is(hangar.Plan().Problem,SetupProblem.NothingToDo);Is(Joins(hangar,draft).Problem,SetupProblem.NothingToDo,"both see the whole copy");
                hangar.Setup.Undo(hangar.Setup.Last()!.Id);Is(Copy(),first);if(panelFirst)Stick();else Panel();Is(Copy(),second,"the same again");
                // And once more around, each with something new.
                hangar.Add(("BAT",Flip(heat,"Key_F6")));Panel();draft=Done(MapEditor.Assign(MapOf(hangar),draft,In(x56,"Joy_9"),heat,SlotKind.Primary));Stick();Is(Raw(Copy(),heat)+", "+Raw(Copy(),heat,"Primary"),$"Keyboard Key_F6, {x56} Joy_9");Is(Raw(Copy(),scoop),"Keyboard Key_F5");Is(Raw(Copy(),gear,"Primary"),x56+" Joy_7");
                hangar.Select("Panel");foreach(var x in new[]{"COWL","BAT"})Is(Refused(hangar.Profile,x,hangar.Active,hangar.Store.Joystick),"");Is(Say(MapOf(hangar),new(){Preset="Panel"}),"");
            }
            static Assignment Flip(string action,string key)=>Key(action,key) with{Mode=PressMode.EveryFlip};
        });
        test("HOTAS: what one side takes from the other is named before the write",()=>
        {
            WindowsOnly();
            // The draft takes the slot the panel filled.
            var hangar=Joined(Pair(gear)+Pair(scoop,Keyboard("Key_1")),("COWL",Key(scoop,"Key_F5")));var row=hangar.Write().Rows.Single();var draft=To(hangar,("Joy_8",scoop,SlotKind.Secondary));var plan=Joins(hangar,draft);
            Is(plan.Problem,SetupProblem.None);Is(plan.PanelLeaves.Single(),row);hangar.Setup.WriteMap(plan);Is(Raw(hangar.Text("Panel.4.2.binds"),scoop),x56+" Joy_8");Is(hangar.Setup.Last()!.Rows.Count,0);
            // The panel takes it back. It looks occupied, so it needs a tick.
            var panel=hangar.Plan();Is(Rows(panel),scoop+":Replaces");Is(panel.Rows[0].Before!.Key,"Joy_8");Is(hangar.Setup.Preview(panel,[]).Problem,SetupProblem.NothingToDo);var told=hangar.Setup.Preview(panel,panel.Rows);Is(told,new(){MapLeaves=draft.Changes});
            hangar.Setup.Write(panel,panel.Rows);Is(Raw(hangar.Text("Panel.4.2.binds"),scoop),"Keyboard Key_F5");Is(hangar.Setup.Last()!.MapChanges.Count,0);
            // The draft gives something up.
            var two=To(hangar,one,("Joy_9",gear,SlotKind.Secondary));Put(hangar,two);var less=Done(MapEditor.Revert(MapOf(hangar),two,[Second(gear)]));plan=Joins(hangar,less);Is(Slots(plan.Leaves),gear+".Secondary:Joy_9");Is(plan.PanelLeaves.Count,0);hangar.Setup.WriteMap(plan);Is(Raw(hangar.Text("Panel.4.2.binds"),gear),"{NoDevice} ");
            plan=Joins(hangar,Done(MapEditor.Revert(MapOf(hangar),less,[First(gear)])));Is(plan.Problem,SetupProblem.None,"an empty draft can take the rest out");Is(Slots(plan.Leaves),gear+".Primary:Joy_7");hangar.Setup.WriteMap(plan);Is(Raw(hangar.Text("Panel.4.2.binds"),scoop),"Keyboard Key_F5");
            Is(Joins(hangar,new(){Preset="Pilot"},"Fresh").Problem,SetupProblem.NothingToDo);
        });
        test("HOTAS: when the pilot's preset moved on, the panel's write keeps what still fits and names the rest",()=>
        {
            WindowsOnly();string Body(string gearKey,string heatKey)=>Pair(gear,gearKey)+Pair(scoop)+Pair(heat,heatKey)+Pair(vision);
            var hangar=Joined(Body(none,none),("COWL",Key(scoop,"Key_F5")));var draft=To(hangar,one,("Joy_8",scoop,SlotKind.Primary));Put(hangar,draft);
            void Pilot(string body)=>hangar.Put("Pilot.4.2.binds",Preset("Pilot",body));string Told(){var plan=hangar.Plan();var preview=hangar.Setup.Preview(plan,[]);Is(preview.Problem,SetupProblem.None);return Slots(preview.MapLeaves);}
            Pilot(Body(none,Keyboard("Key_V")));Is(Told(),"","an unrelated change");
            Pilot(Body(Keyboard("Key_L"),none));Is(Told(),gear+".Primary:Joy_7","another input is there now");Is(Joins(hangar,draft).Problem,SetupProblem.StaleChange);
            Pilot(Body(none,On(x56,"Joy_7")));Is(Told(),gear+".Primary:Joy_7","it would clash now");Is(Joins(hangar,draft).Problem,SetupProblem.MapConflict);
            hangar.Write();Is(Raw(hangar.Text("Panel.4.2.binds"),gear,"Primary"),"{NoDevice} ");Is(Raw(hangar.Text("Panel.4.2.binds"),heat,"Primary"),x56+" Joy_7");Is(Slots(hangar.Setup.Last()!.MapChanges),scoop+".Primary:Joy_8");
            // The pilot filled the panel's slot. A controller's write leaves their key there and names the route.
            hangar.Put("Pilot.4.2.binds",Preset("Pilot",Pair(gear)+Pair(scoop,none,Keyboard("Key_V"))+Pair(heat)+Pair(vision)));var over=Joins(hangar,To(hangar,("Joy_1",vision,SlotKind.Primary)));Is(over.Problem,SetupProblem.None);Is(over.PanelLeaves.Single().ActionId,scoop);var written=hangar.Setup.WriteMap(over);Is(Raw(hangar.Text("Panel.4.2.binds"),scoop),"Keyboard Key_V");hangar.Setup.Undo(written.Id);
            Pilot(Body(On(x56,"Joy_7"),none));hangar.Add(("NAV",Key(vision,"Key_F9")));Is(Told(),"","the pilot has it in their own preset");
            File.Delete(Path.Combine(hangar.Game,"ControlSchemes","DeviceMappings.xml"));Pilot(Body(none,none));Is(Told(),scoop+".Primary:Joy_8","Elite's list lost the name");Is(Joins(hangar,draft).Problem,SetupProblem.DeviceNotListed);
            var blind=new BindingsSetup(hangar.Data,hangar.Bindings,()=>false,()=>hangar.Active);Is(blind.Plan(hangar.Profile,hangar.Active,vjoy,hangar.Store.Joystick,"Panel").Problem,SetupProblem.BindingsNotRead,"without the map nobody can tell, so nothing is dropped");
        });
        test("HOTAS: the next copy starts from the one in use and knows what both sides gave it",()=>
        {
            WindowsOnly();var hangar=Joined(Pair(gear)+Pair(scoop)+Pair(heat),("COWL",Key(scoop,"Key_F5")));hangar.Write();Put(hangar,To(hangar,one));hangar.Select("Panel");var used=hangar.Text("Panel.4.2.binds");
            var draft=Done(MapEditor.Assign(MapOf(hangar),new(){Preset="Panel"},In(x56,"Joy_9"),heat));Is(Joins(hangar,draft).Problem,SetupProblem.CopyInUse);var next=Put(hangar,draft,"Panel 2");Is(hangar.Text("Panel.4.2.binds"),used);Is(Slots(next.MapChanges),$"{heat}.Primary:Joy_9 {gear}.Primary:Joy_7");Is(next.Rows.Single().ActionId,scoop);
            // Taking the panel's slot in the copy in use is named too.
            var takes=Joins(hangar,Done(MapEditor.Assign(MapOf(hangar),new(){Preset="Panel"},In(x56,"Joy_3"),scoop,SlotKind.Secondary)),"Panel 3");Is(takes.PanelLeaves.Single().ActionId,scoop);
            hangar.Add(("BAT",Key(heat,"Key_F6") with{Mode=PressMode.EveryFlip}));var plan=hangar.Plan("Panel 2");Is(hangar.Setup.Preview(plan,[]),new());hangar.Setup.Write(plan,[]);var made=hangar.Text("Panel 2.4.2.binds");Is($"{Raw(made,gear,"Primary")}, {Raw(made,heat,"Primary")}, {Raw(made,heat)}, {Raw(made,scoop)}",$"{x56} Joy_7, {x56} Joy_9, Keyboard Key_F6, Keyboard Key_F5");
        });
        test("HOTAS: a plan that cannot be written says why, and nothing moves",()=>
        {
            WindowsOnly();var hangar=Joined(Pair(gear,none,Keyboard("Key_L"))+Pair(scoop,On(x56,"Joy_8"))+Pair("Pause"),("GEAR",Key(gear,"Key_L")));hangar.Put("Other.4.2.binds",Preset("Other",Pair(gear)));var all=hangar.Everything;var map=MapOf(hangar);var good=To(hangar,one);var used=Panel(true,hangar.Store.Joystick.Saved,("GEAR",Key(gear,"Key_L")));
            void Stops(MapDraft draft,SetupProblem why,string said="",string name="Panel",ControlMap? from=null,params PanelUse[] panel)
            {
                var plan=hangar.Setup.PlanMap(from??MapOf(hangar),draft,panel,name);Is(plan.Problem,why);if(said.Length>0)True(plan.Findings.Any(x=>x.Kind.ToString()==said&&x.Blocks==(x.Kind!=FindingKind.DeviceNotListed)),said);Is(hangar.Refused(()=>hangar.Setup.WriteMap(plan)),why);
                // Whatever a plan claims, the files and the draft are asked again.
                True(hangar.Refused(()=>hangar.Setup.WriteMap(plan with{Problem=SetupProblem.None,Findings=[],Conflicts=[]}))!=SetupProblem.None,why.ToString());Is(hangar.Everything,all);
            }
            Stops(To(hangar,("Joy_8",gear,SlotKind.Primary)),SetupProblem.MapConflict,"Clash");Stops(To(hangar,("Joy_7",gear,SlotKind.Secondary)),SetupProblem.MapConflict,"PanelLoses",panel:used);
            Stops(new(){Preset="Pilot",Changes=[new(First(gear),new("Keyboard",null,"Key_Q",[]),new(x56,null,"Joy_7",[]))]},SetupProblem.StaleChange,"Stale");Stops(Done(MapEditor.Assign(map,blank,In("231D0200","Joy_1"),gear,SlotKind.Primary)),SetupProblem.DeviceNotListed,"DeviceNotListed");
            Stops(good,SetupProblem.NameTaken,name:"Other");Stops(good,SetupProblem.NameNotAllowed,name:"CON");Stops(new(){Preset="Pilot"},SetupProblem.NothingToDo);Stops(new(),SetupProblem.BindingsNotRead,from:new());
            var away=MapOf(hangar,"Other");True(!away.InUse);Stops(Done(MapEditor.Assign(away,blank,In(x56,"Joy_7"),gear)),SetupProblem.SourceNotInUse,from:away);
            hangar.Running=true;Stops(good,SetupProblem.GameRunning);hangar.Running=null;Stops(good,SetupProblem.GameUnknown);hangar.Running=false;
            var linked=new BindingsSetup(hangar.Data,Folder(),()=>false,()=>hangar.Active,x=>MapOf(hangar,x));Is(linked.PlanMap(map,good,[],"Panel").Problem,SetupProblem.PathNotAllowed);Put(hangar,good);
        });
        test("HOTAS: anything that changes between the review and the move stops the write",()=>
        {
            WindowsOnly();
            foreach(var (what,why,change) in new (string,SetupProblem,Action<Hangar>)[]
            {
                ("other bytes",SetupProblem.ChangedSince,h=>h.Put("Pilot.4.2.binds",h.Text("Pilot.4.2.binds")+" ")),("another selection",SetupProblem.ChangedSince,h=>h.Select("Other")),("another preset on foot",SetupProblem.ChangedSince,h=>h.Put("StartPreset.4.start","Pilot\nPilot\nPilot\nOther")),
                ("Elite's device list",SetupProblem.ChangedSince,h=>File.WriteAllText(Path.Combine(h.Game,"ControlSchemes","DeviceMappings.xml"),"<Root/>")),("the copy is chosen before it is there",SetupProblem.SectionNotRead,h=>h.Put("StartPreset.4.start","Pilot\nPilot\nPilot\nPanel")),("the game",SetupProblem.GameRunning,h=>h.Running=true)
            })foreach(var late in new[]{false,true})
            {
                var hangar=Joined(Pair(gear)+Pair(jump));hangar.Put("Other.4.2.binds",Preset("Other",Pair(gear)));var plan=Joins(hangar,To(hangar,one));var setup=hangar.Setup;if(late)setup.AfterStep=step=>{if(step=="staged")change(hangar);};else change(hangar);
                Is(hangar.Refused(()=>setup.WriteMap(plan)),why,what);True(!File.Exists(hangar.At("Panel.4.2.binds"))&&!hangar.Names.Contains(".tmp"),what);hangar.Running=false;Is(hangar.Marker,"");
            }
            // Another window wrote the copy in between, from either side.
            foreach(var byPanel in new[]{false,true}){var hangar=Joined(Pair(gear)+Pair(scoop),("COWL",Key(scoop,"Key_F5")));var stick=Joins(hangar,To(hangar,one));var panel=hangar.Plan();if(byPanel)hangar.Setup.Write(panel,[]);else hangar.Setup.WriteMap(stick);var all=hangar.Everything;Is(hangar.Refused(()=>{if(byPanel)hangar.Setup.WriteMap(stick);else hangar.Setup.Write(panel,[]);}),SetupProblem.ChangedSince);Is(hangar.Everything,all);}
        });
        test("HOTAS: after a crash at any step the copy is the old one or the new one, and both sides go on from there",()=>
        {
            WindowsOnly();
            foreach(var updating in new[]{false,true})foreach(var step in new[]{"journal","marked","staged","moved","saved","cleared"})
            {
                var hangar=Joined(Pair(gear)+Pair(scoop),("COWL",Key(scoop,"Key_F5")));if(updating)hangar.Write();var before=hangar.Everything;var draft=To(hangar,one);hangar.Store.SaveHotas(hangar.Store.Hotas.With(draft));
                Crash(hangar,step);var written=step is "moved" or "saved" or "cleared";var last=hangar.Setup.Last();Is(hangar.Marker,"",step);True(!hangar.Names.Contains(".tmp"),step);if(!written)Is(hangar.Everything,before,step);Is(last==null,!written&&!updating,step);
                if(!written)last=Put(hangar,draft);Is(Joins(hangar,draft).Problem,SetupProblem.NothingToDo,step);if(!updating)hangar.Write();var made=hangar.Text("Panel.4.2.binds");Is(Raw(made,gear,"Primary")+", "+Raw(made,scoop),x56+" Joy_7, Keyboard Key_F5",step);
                while(hangar.Setup.Last() is {} top&&hangar.Everything!=before)hangar.Setup.Undo(top.Id);Is(hangar.Everything,before,step+", undone");
            }
        });
        test("HOTAS: looking, planning and naming change nothing in Elite's folder, whatever a crash left there",()=>
        {
            WindowsOnly();
            // Names, bytes and times, the lock file and the history included.
            static string Still(Hangar h)=>string.Join('\n',new[]{h.Bindings,Path.Combine(h.Data,"cockpit","setup")}.SelectMany(x=>Directory.GetFileSystemEntries(x,"*",SearchOption.AllDirectories)).Order(StringComparer.Ordinal).Select(x=>$"{x} {File.GetLastWriteTimeUtc(x).Ticks} {(File.Exists(x)?FileSet.Hash(File.ReadAllBytes(x)):"")}"));
            foreach(var updating in new[]{false,true})foreach(var step in new[]{"journal","marked","staged","moved","saved","cleared","changed","undoing","restored"})
            {
                var hangar=Joined(Pair(gear)+Pair(scoop),("COWL",Key(scoop,"Key_F5")));if(updating)hangar.Write();var draft=To(hangar,one);hangar.Store.SaveHotas(hangar.Store.Hotas.With(draft));
                if(step is "undoing" or "restored"){var made=Put(hangar,draft);Crash(hangar,step,made.Id);}else Crash(hangar,step=="changed"?"moved":step);if(step=="changed")hangar.Put("Panel.4.2.binds",hangar.Text("Panel.4.2.binds")+" ");
                var all=Still(hangar);var setup=hangar.Setup;var looked=setup.Look();var map=MapOf(hangar);var plan=setup.PlanMap(map,draft,[],"Panel");var other=setup.PlanMap(map,draft,[],"Other");var name=setup.SuggestNameFor(map);_=setup.SuggestName(hangar.Active);_=setup.IsOurs(hangar.Active);_=setup.Look();Is(Still(hangar),all,step);
                // Last settles, and says the same.
                var last=hangar.Setup.Last();Is(looked,last,step);Is(hangar.Setup.Look(),last,step);Is(hangar.Setup.SuggestNameFor(map),name,step);Is(plan.Problem,step=="changed"?SetupProblem.UnfinishedWrite:step is "moved" or "saved" or "cleared" or "undoing"?SetupProblem.NothingToDo:SetupProblem.None,step);
                if(step=="changed"){Is(looked!.State,ReceiptState.Unfinished);Is(other.Problem,SetupProblem.UnfinishedWrite);continue;}
                Is(hangar.Setup.PlanMap(map,draft,[],"Panel"),plan,step);if(plan.Problem==SetupProblem.None)Is(hangar.Setup.WriteMap(plan).State,ReceiptState.Written,step);Is(Raw(hangar.Text("Panel.4.2.binds"),gear,"Primary"),x56+" Joy_7",step);
            }
            // Someone else is at work: it stays as it is written, and nothing waits.
            var shared=Joined(Pair(gear));var busy=shared.Setup;var seen="";busy.AfterStep=x=>{if(x=="staged")seen=shared.Setup.Look()?.State+" "+shared.Setup.PlanMap(MapOf(shared),To(shared,one),[],"Other").Problem;};busy.WriteMap(Joins(shared,To(shared,one)));Is(seen,"Unfinished Busy");True(Joined(Pair(gear)).Setup.Look()==null);
        });
        test("HOTAS: a review that this app's own data has overtaken is not written, from either side",()=>
        {
            WindowsOnly();
            foreach(var byPanel in new[]{false,true})foreach(var no in new Func<int,bool>[]{x=>false,x=>x<2,x=>x<2?true:throw new IOException("unreadable")})
            {
                var hangar=Joined(Pair(gear)+Pair(scoop),("COWL",Key(scoop,"Key_F5")));var all=hangar.Everything;var (write,_)=Writers(hangar,byPanel);var yes=new Yes();var asked=0;
                Is(hangar.Refused(()=>write(()=>no(++asked)?yes.Give():null)),SetupProblem.ReviewStale);Is(hangar.Everything,all);Is(hangar.Marker,"");True(hangar.Setup.Look()==null);Is(yes.Out,0,"every answer is given back");
                // The first answer is let go at once. The last one comes when everything is ready but the move, is held until the copy is there, and nobody else can write here meanwhile.
                asked=0;var late=false;yes.OnBack=()=>late&=File.Exists(hangar.At("Panel.4.2.binds"))==(asked==2);write(()=>{Is(yes.Out,0);if(++asked==2)late=hangar.Names.Contains(".tmp")&&!File.Exists(hangar.At("Panel.4.2.binds"))&&hangar.Beside().Plan("Other").Problem==SetupProblem.Busy;return yes.Give();});True(asked==2&&late&&yes.Out==0);
            }
        });
        test("HOTAS: what changes during the last answer stops the write, and the copy keeps its bytes",()=>
        {
            WindowsOnly();
            foreach(var byPanel in new[]{false,true})foreach(var updating in new[]{false,true})foreach(var (what,why,change) in new (string,SetupProblem,Action<Hangar>)[]
            {
                ("the game starts",SetupProblem.GameRunning,h=>h.Running=true),("nobody knows about the game",SetupProblem.GameUnknown,h=>h.Running=null),("another preset is chosen",SetupProblem.ChangedSince,h=>h.Select("Other")),("the pilot's preset is saved again",SetupProblem.ChangedSince,h=>h.Put("Pilot.4.2.binds",h.Text("Pilot.4.2.binds")+" ")),
                ("the copy itself is chosen",SetupProblem.ChangedSince,h=>h.Select("Panel")),("the copy is changed or there",updating?SetupProblem.ChangedSince:SetupProblem.NameTaken,h=>h.Put("Panel.4.2.binds",Preset("Panel",Pair(gear,Keyboard("Key_Z")))))
            })
            {
                var hangar=Joined(Pair(gear)+Pair(scoop)+Pair(heat),("COWL",Key(scoop,"Key_F5")));hangar.Put("Other.4.2.binds",Preset("Other",Pair(gear)));if(updating){if(byPanel)Put(hangar,To(hangar,one));else hangar.Write();}var (write,_)=Writers(hangar,byPanel);var yes=new Yes();var asked=0;var all="";
                Is(hangar.Refused(()=>write(()=>{if(++asked==2){change(hangar);all=hangar.Bytes;}return yes.Give();})),why,$"{what}, panel {byPanel}, update {updating}");Is(asked,2);Is(hangar.Bytes,all,what);True(!hangar.Names.Contains(".tmp"));Is(yes.Out,0);
            }
            // The same while the last whole preset is being read. What is quick to ask is asked after it.
            foreach(var byPanel in new[]{false,true})foreach(var (why,change) in new (SetupProblem,Action<Hangar>)[]{(SetupProblem.GameRunning,h=>h.Running=true),(SetupProblem.CopyInUse,h=>h.Select("Panel")),(SetupProblem.ChangedSince,h=>h.Put("Panel.4.2.binds",Preset("Panel",Pair(gear,Keyboard("Key_Z")))))})
            {
                var hangar=Joined(Pair(gear)+Pair(scoop),("COWL",Key(scoop,"Key_F5")));if(byPanel)Put(hangar,To(hangar,one));else hangar.Write();var left=-1;var all="";BindingsSnapshot Read(){var read=hangar.Active;if(left>0&&--left==0){change(hangar);all=hangar.Bytes;}return read;}
                var setup=new BindingsSetup(hangar.Data,hangar.Bindings,()=>hangar.Running==true,Read,x=>MapOf(hangar,x));var asked=0;var yes=new Yes();IDisposable Still(){if(++asked==2)left=byPanel?2:1;return yes.Give();}
                var (panel,stick)=(byPanel?hangar.Plan():null,byPanel?null:Joins(hangar,To(hangar,one)));Is(hangar.Refused(()=>{if(panel!=null)setup.Write(panel,[],Still);else setup.WriteMap(stick!,Still);}),why,byPanel.ToString());Is(left,0);Is(hangar.Bytes,all);Is(yes.Out,0);
            }
        });
        test("HOTAS: while the last answer is held no window can save, and afterwards every one can",()=>
        {
            WindowsOnly();
            foreach(var byPanel in new[]{false,true})
            {
                var hangar=Joined(Pair(gear)+Pair(scoop),("COWL",Key(scoop,"Key_F5")));var store=hangar.Store;var memory=store.SaveHotas(store.Hotas.With(To(hangar,one)));var other=new CockpitStore(hangar.Data);var (write,plan)=Writers(hangar,byPanel);if(plan is SetupPlan made){Is(made.Profile,hangar.Profile);Is(made.Buttons,store.Joystick.Saved);}
                var asked=0;Task<string>? rival=null;var seen=false;
                IDisposable? Still()
                {
                    var held=store.Hold();asked++;if(asked==2)rival=Task.Run(()=>{try{other.SaveHotas(other.Hotas with{X52Model=InputDevices.X52Throttle.Id});return File.Exists(hangar.At("Panel.4.2.binds"))?"after":"before";}catch(IOException){return "refused";}});
                    if(asked==2)Thread.Sleep(100);if(store.Hotas.Equals(memory)&&store.Profiles("pz55").Contains(hangar.Profile)){seen=true;return held;}held.Dispose();return null;
                }
                write(Still);True(asked==2&&seen);True(rival!.Wait(5000));True(rival.Result is "after" or "refused",rival.Result);store.Create("pz55","B");other.Create("pz55","C");
                // A change that got in before the answer is seen by it.
                memory=store.Hotas;if(!byPanel){var again=hangar.Setup.PlanMap(MapOf(hangar),To(hangar,one,("Joy_9",gear,SlotKind.Secondary)),[],"Panel");asked=0;seen=false;other.SaveHotas(other.Hotas.With(To(hangar,("Joy_8",gear,SlotKind.Primary))));Is(hangar.Refused(()=>hangar.Setup.WriteMap(again,Still)),SetupProblem.ReviewStale);True(asked==1&&!seen);other.Create("pz55","D");}
            }
        });
        test("HOTAS: while a part of the selection cannot be read no copy is written, and the part is named",()=>
        {
            string Shared(string key)=>Preset("Shared",Pair("GalnetAudio_Play_Pause",On(x56,key)));
            foreach(var (what,hide) in new (string,Action<Hangar>)[]
            {
                ("missing",h=>File.Delete(h.At("Shared.4.2.binds"))),("damaged",h=>h.Put("Shared.4.2.binds","<Root PresetName=\"Shared\"><Cut")),("two files of one version",h=>h.Put("Shared again.4.2.binds",Shared("Joy_9"))),("names that do not agree",h=>h.Put("Shared.4.2.binds",Shared("Joy_9").Replace("\"Shared\"","\"Else\""))),
                ("an action written twice",h=>h.Put("Shared.4.2.binds",Preset("Shared",Pair("GalnetAudio_Play_Pause",On(x56,"Joy_9"))+Pair("GalnetAudio_Play_Pause",On(x56,"Joy_7"))))),("no name on its line",h=>h.Put("StartPreset.4.start","\nPilot\nPilot\nPilot"))
            })
            {
                var hangar=Joined(Pair(gear)+Pair(scoop),("COWL",Joy(scoop)));hangar.Put("Shared.4.2.binds",Shared("Joy_9"));hangar.Put("StartPreset.4.start","Shared\nPilot\nPilot\nPilot");var whole=MapOf(hangar,"Pilot");Is(whole.NotRead.Count,0);
                var draft=Done(MapEditor.Assign(whole,blank,In(x56,"Joy_7"),gear));hide(hangar);var map=MapOf(hangar,"Pilot");Is(string.Join(' ',map.NotRead),"General",what);Is(Done(MapEditor.Assign(map,blank,In(x56,"Joy_7"),gear)),draft,"editing goes on");
                var plan=hangar.Setup.PlanMap(map,draft,[],"Panel");Is(plan.Problem,SetupProblem.SectionNotRead,what);Is(string.Join(' ',plan.NotRead),"General");Is(plan.Changes,draft.Changes);if(!OperatingSystem.IsWindows())continue;
                var all=hangar.Everything;Is(hangar.Refused(()=>hangar.Setup.WriteMap(plan)),SetupProblem.SectionNotRead);Is(hangar.Refused(()=>hangar.Setup.WriteMap(plan with{Problem=SetupProblem.None})),SetupProblem.SectionNotRead);Is(hangar.Everything,all);
                // Readable again, and now with the very input.
                if(what.StartsWith("two"))File.Delete(hangar.At("Shared again.4.2.binds"));hangar.Put("StartPreset.4.start","Shared\nPilot\nPilot\nPilot");hangar.Put("Shared.4.2.binds",Shared("Joy_7"));Is(hangar.Refused(()=>hangar.Setup.WriteMap(plan with{Problem=SetupProblem.None,NotRead=[]})),SetupProblem.ChangedSince);var again=hangar.Setup.PlanMap(MapOf(hangar,"Pilot"),draft,[],"Panel");Is(again.Problem,SetupProblem.MapConflict);True(again.Findings.Any(x=>x is{Kind:FindingKind.OtherPreset,Blocks:true}));
                // It goes between the review and the move. Then the panel's side, which carries the changes along.
                hangar.Put("Shared.4.2.binds",Shared("Joy_9"));var good=hangar.Setup.PlanMap(MapOf(hangar,"Pilot"),draft,[],"Panel");Is(good.Problem,SetupProblem.None);var setup=hangar.Setup;setup.AfterStep=x=>{if(x=="staged")hide(hangar);};Is(hangar.Refused(()=>setup.WriteMap(good)),SetupProblem.SectionNotRead,what);True(!File.Exists(hangar.At("Panel.4.2.binds"))&&!hangar.Names.Contains(".tmp"));
                if(what.StartsWith("two"))File.Delete(hangar.At("Shared again.4.2.binds"));hangar.Put("StartPreset.4.start","Shared\nPilot\nPilot\nPilot");hangar.Put("Shared.4.2.binds",Shared("Joy_9"));hangar.Setup.WriteMap(hangar.Setup.PlanMap(MapOf(hangar,"Pilot"),draft,[],"Panel"));Is(hangar.Plan().Problem,SetupProblem.None);hide(hangar);Is(hangar.Plan().Problem,SetupProblem.SectionNotRead,what);
            }
            // The part on foot counts for a ship draft as well, because the copy has all parts.
            var feet=Joined(Pair(gear));feet.Put("StartPreset.4.start","Pilot\nPilot\nPilot\nBoots");Is(string.Join(' ',MapOf(feet,"Pilot").NotRead),"OnFoot");Is(feet.Setup.PlanMap(MapOf(feet,"Pilot"),To(feet,one),[],"Panel").Problem,SetupProblem.SectionNotRead);
            var twice=Joined(Pair(gear)+Pair(scoop)+Pair(scoop));Is(string.Join(' ',MapOf(twice).NotRead),"Ship");Is(twice.Setup.PlanMap(MapOf(twice),To(twice,one),[],"Panel").Problem,SetupProblem.SectionNotRead);
        });
        test("HOTAS: the old stick set goes through the writer, and its untouched slots come out byte for byte",()=>
        {
            WindowsOnly();
            string[] parts=[Pair(fire,On(pro,"Joy_1",0)),$"<SelectTarget>\r\n\t<Primary Device='{pro}' DeviceIndex=\"0\" Key=\"Joy_3\" Odd=\"1\">\r\n\t\t<Hold Value=\"1\" />\r\n\t</Primary >{Slot("Secondary",none)}</SelectTarget>",Pair(heat,On(pro,"Joy_7",0)),Chorded(scoop,On(pro,"Joy_9",0),On(pro,"Joy_31",0)),AxisOf(roll,On(pro,"Joy_XAxis",0),"1","0.05"),AxisOf("ThrottleAxis",On(pro,"Joy_ZAxis",0)),Pair("DeployHardpointToggle",On(x56,"Joy_3")),Pair(gear,On(x56,"Joy_7"))];
            foreach(var order in new[]{parts,[..parts.Reverse()]})
            {
                var hangar=Joined(string.Concat(order));var pilot=hangar.Text("Pilot.4.2.binds");var map=MapOf(hangar);var offer=MapEditor.Offers(map,blank,InputDevices.X52ProThrottle,new(pro,0),InputDevices.X56Stick,new(x56,null)).Single(x=>x.FromInput=="S.TRIGGER");
                var draft=Done(MapEditor.Move(map,blank,offer.From,offer.To));Put(hangar,draft);var made=hangar.Text("Panel.4.2.binds");
                Is(made,pilot.Replace("PresetName=\"Pilot\"","PresetName=\"Panel\"").Replace(Slot("Primary",On(pro,"Joy_1",0)),$"<Primary Device=\"{x56}\" Key=\"Joy_1\" />"));foreach(var part in order.Skip(order[0]==parts[0]?1:0).Take(parts.Length-1))True(made.Contains(part),part);
                hangar.Select("Panel");var after=MapOf(hangar);Is(Say(after,new(){Preset="Panel"}),"");Is(string.Join(' ',MapEditor.Uses(after,new(){Preset="Panel"},In(pro,"Joy_3",0)).Select(x=>x.Id.ActionId)),"SelectTarget","the old stick's own use of 3");Is(MapEditor.Uses(after,new(){Preset="Panel"},In(x56,"Joy_3")).Single().Id.ActionId,"DeployHardpointToggle");
            }
        });
        test("HOTAS: a preset for one line of the start file gets a copy of its own",()=>
        {
            WindowsOnly();var hangar=Joined(Pair(gear)+Pair(jump),("GEAR",Key(gear,"Key_L")));hangar.Put("Boots.4.2.binds",Preset("Boots",Pair(gear)+Pair(jump)));hangar.Put("StartPreset.4.start","Pilot\nPilot\nPilot\nBoots");var map=MapOf(hangar,"Boots");var draft=Done(MapEditor.Assign(map,blank,In(x56,"Joy_2"),jump));
            var plan=hangar.Setup.PlanMap(map,draft,[],"Boots Console");Is(plan.Problem,SetupProblem.None);var receipt=hangar.Setup.WriteMap(plan);Is(Raw(hangar.Text("Boots Console.4.2.binds"),jump,"Primary"),x56+" Joy_2");hangar.Put("StartPreset.4.start","Pilot\nPilot\nPilot\nBoots Console");True(receipt.IsActive(MapOf(hangar,"Boots Console")));True(!receipt.IsActive(hangar.Active));Is(hangar.Refused(()=>hangar.Setup.Undo(receipt.Id)),SetupProblem.CopyInUse);
        });
        test("HOTAS: after any random history of both sides every earlier choice is in the copy or was named",()=>
        {
            WindowsOnly();var counts=new SortedDictionary<string,int>();RandomJoins(911,70,x=>counts[x]=counts.GetValueOrDefault(x)+1);var report=string.Join(", ",counts.Select(x=>x.Key+" "+x.Value));Console.WriteLine("     random joins: "+report);
            foreach(var (what,least) in new[]{("panel written",40),("stick written",40),("undone",15),("stick slot kept by the panel",30),("stick slot named by the panel",5),("panel route kept by the stick",15),("panel route named by the stick",5),("stick slot named by the stick",5)})True(counts.GetValueOrDefault(what)>=least,$"too few: {what}. {report}");
        });
    }

    /// <summary>The book of what was given is kept here, on plain text. Only the panel's own question "does it work" is asked of Hears, written for the panel's random test.</summary>
    static void RandomJoins(int seed,int cases,Action<string> count)
    {
        var dice=new Random(seed);T Of<T>(params T[] all)=>all[dice.Next(all.Length)];bool Chance(double part)=>dice.NextDouble()<part;string[] pool=[gear,scoop,heat,vision,lights];
        for(var number=0;number<cases;number++)
        {
            string Side()=>Chance(0.6)?none:Chance(0.5)?Keyboard(Of("Key_1","Key_2","Key_F5")):On(Of(pro,x56),"Joy_"+dice.Next(1,5));string Body()=>string.Concat(pool.Select(x=>Pair(x,Side(),Side())));
            var hangar=Joined(Body());var sticks=new Dictionary<string,string>();var routes=new HashSet<Promise>();var past=new Stack<(string Id,string? Text,Dictionary<string,string> Sticks,HashSet<Promise> Routes)>();
            string? Copy()=>File.Exists(hangar.At("Panel.4.2.binds"))?hangar.Text("Panel.4.2.binds"):null;static string Slot_(string text,string slot){var x=slot.Split('.');return Raw(text,x[0],x[1]);}
            static string Shown(SlotChange x)=>x.After.IsEmpty?"{NoDevice} ":x.After.Device+x.After.DeviceIndex+" "+x.After.Key;static string Name(SlotChange x)=>x.Id.ActionId+"."+x.Id.Slot;
            for(var step=0;step<8;step++)
            {
                var where=$"case {number} step {step}";if(Chance(0.25)){var id=Of(pool);hangar.Put("Pilot.4.2.binds",Regex.Replace(hangar.Text("Pilot.4.2.binds"),$"<{id}>.*?</{id}>",_=>Pair(id,Side(),Side())));}
                if(past.Count>0&&Chance(0.15)){var back=past.Pop();hangar.Setup.Undo(back.Id);Is(Copy(),back.Text,where);sticks=back.Sticks;routes=back.Routes;count("undone");continue;}
                var old=Copy();var pilot=hangar.Text("Pilot.4.2.binds");var worked=old==null?[]:routes.Where(x=>Sheet(old)[x.Action].Any(y=>Gives(y,x.Route))&&Hears(x,Sheet(old)).Length==0).ToArray();SetupReceipt receipt;Dictionary<string,string> named;HashSet<Promise> gone;
                var nextSticks=new Dictionary<string,string>();var nextRoutes=new HashSet<Promise>();
                if(Chance(0.5))
                {
                    hangar.Profile=hangar.Store.Save(hangar.Store.Create("pz55","P"+step).Id,1,Change((Of("COWL","BAT"),Key(Of(pool[..4]),Of("Key_F5","Key_F6","Key_F7")) with{Mode=PressMode.EveryFlip})));
                    var plan=hangar.Plan();var agreed=plan.Rows.Where(_=>Chance(0.5)).ToArray();var all=hangar.Everything;var said=hangar.Setup.Preview(plan,agreed);if(said.Problem!=SetupProblem.None){True(hangar.Refused(()=>hangar.Setup.Write(plan,agreed))!=SetupProblem.None);Is(hangar.Everything,all);count("panel refused");continue;}
                    receipt=hangar.Setup.Write(plan,agreed);count("panel written");named=said.MapLeaves.ToDictionary(Name,Shown);gone=[..said.Leaves.Select(x=>new Promise(x.ActionId,RouteIn(x.After,x.ActionId,hangar.Store.Joystick)))];foreach(var x in receipt.Rows)nextRoutes.Add(new(x.ActionId,RouteIn(x.After,x.ActionId,hangar.Store.Joystick)));
                    foreach(var x in sticks){var now=Slot_(Copy()!,x.Key);Is(now==x.Value,!named.ContainsKey(x.Key),$"{where}: {x.Key}");count(now==x.Value?"stick slot kept by the panel":"stick slot named by the panel");if(now==x.Value)nextSticks[x.Key]=x.Value;}
                }
                else
                {
                    var map=MapOf(hangar);var draft=new MapDraft{Preset="Pilot"};for(var i=dice.Next(1,4);i>0;i--)draft=Chance(0.2)?MapEditor.Clear(map,draft,[new(Of(pool),Of(SlotKind.Primary,SlotKind.Secondary))]).Draft:MapEditor.Assign(map,draft,In(Of(pro,x56),"Joy_"+dice.Next(1,7)),Of(pool),Of(SlotKind.Primary,SlotKind.Secondary)).Draft;
                    var plan=Joins(hangar,draft);var all=hangar.Everything;if(plan.Problem!=SetupProblem.None){if(plan.Problem==SetupProblem.MapConflict)True(plan.Findings.Any(x=>x.Blocks),where);Is(hangar.Refused(()=>hangar.Setup.WriteMap(plan)),plan.Problem);Is(hangar.Everything,all);count("stick "+plan.Problem);continue;}
                    receipt=hangar.Setup.WriteMap(plan);count("stick written");named=plan.Leaves.ToDictionary(Name,Shown);gone=[..plan.PanelLeaves.Select(x=>new Promise(x.ActionId,RouteIn(x.After,x.ActionId,hangar.Store.Joystick)))];foreach(var x in receipt.Rows)nextRoutes.Add(new(x.ActionId,RouteIn(x.After,x.ActionId,hangar.Store.Joystick)));
                    foreach(var x in draft.Changes){Is(Slot_(Copy()!,Name(x)),Shown(x),where);nextSticks[Name(x)]=Shown(x);}
                    foreach(var x in sticks.Where(x=>!nextSticks.ContainsKey(x.Key))){var now=Slot_(Copy()!,x.Key);Is(now==x.Value,!named.ContainsKey(x.Key),$"{where}: {x.Key}");if(now!=x.Value)count("stick slot named by the stick");else nextSticks[x.Key]=x.Value;}
                }
                var made=Copy()!;True(named.All(x=>sticks.GetValueOrDefault(x.Key)==x.Value),where+": names what was never there");Is(hangar.Text("Pilot.4.2.binds"),pilot);
                foreach(var x in worked){var stays=Sheet(made)[x.Action].Any(y=>Gives(y,x.Route));Is(!stays,gone.Contains(x),$"{where}: {x}");if(stays)Is(string.Join(' ',Hears(x,Sheet(made))),"",$"{where}: {x} no longer works");count(stays?(receipt.MapChanges.Count>0?"panel route kept by the stick":"panel route kept"):"panel route named by the stick");}
                // Whatever differs from the pilot's preset is on record.
                foreach(var id in pool)foreach(var side in new[]{"Primary","Secondary"})if(Raw(made,id,side)!=Raw(pilot,id,side))True(receipt.MapChanges.Any(x=>Name(x)==id+"."+side)||side=="Secondary"&&receipt.Rows.Any(x=>x.ActionId==id),$"{where}: {id}.{side} is on no record");
                hangar.Select("Panel");Is(string.Join("; ",MapCheck.Check(MapOf(hangar),new(){Preset="Panel"},[]).Where(x=>x is{Together:Together.Yes,Kind:FindingKind.Clash}).Select(Part)),string.Join("; ",Inherited()),where+": a clash of its own");hangar.Select("Pilot");
                string[] Inherited()=>[..MapCheck.Check(MapOf(hangar),new(){Preset="Panel"},[]).Where(x=>x is{Together:Together.Yes,Kind:FindingKind.Clash}).Where(x=>Shares(pilot,x.One.ActionId,x.Two!.ActionId)).Select(Part)];static string Part(Finding x)=>x.One.ActionId+"+"+x.Two!.ActionId;
                bool Shares(string text,string a,string b)=>new[]{"Primary","Secondary"}.Any(x=>new[]{"Primary","Secondary"}.Any(y=>Raw(text,a,x)==Raw(text,b,y)&&!Raw(text,a,x).StartsWith("{NoDevice}")));
                past.Push((receipt.Id,old,sticks,routes));sticks=nextSticks;routes=nextRoutes;
            }
        }
    }
}
