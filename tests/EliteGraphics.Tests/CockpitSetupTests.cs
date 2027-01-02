using System.Diagnostics;
using System.Text;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

static partial class CockpitTests
{
    /// <summary>A made-up Elite folder with one pilot preset, a console data folder and a profile.</summary>
    sealed class Hangar
    {
        public readonly string Data,Bindings;
        public readonly CockpitStore Store;
        public bool? Running=false;
        public CockpitProfile Profile;
        public Hangar(string body,params (string Control,Assignment Value)[] all):this(Folder(),Path.Combine(Folder(),"Frontier Developments","Elite Dangerous","Options","Bindings"),body)
            =>Profile=Fill(all);
        Hangar(string data,string bindings,string body){Data=data;Bindings=bindings;Store=new(data);Profile=null!;Directory.CreateDirectory(bindings);Put("Pilot.4.2.binds",Preset("Pilot",body));Select("Pilot");}
        /// <summary>The same Elite folder so deep that a long preset name no longer fits.</summary>
        public static Hangar Deep(string body,params (string Control,Assignment Value)[] all)
        {
            var root=Folder();var rest=Path.Combine("Frontier Developments","Elite Dangerous","Options","Bindings");var hangar=new Hangar(Folder(),Path.Combine(root,new string('d',Math.Max(1,190-root.Length-rest.Length)),rest),body);hangar.Profile=hangar.Fill(all);return hangar;
        }
        public BindingsSnapshot Active=>new BindingsReader(Bindings,Game).Read();
        public string Game="";
        public BindingsSetup Setup=>new(Data,Bindings,()=>Running??throw new InvalidOperationException(),()=>Active,x=>new BindingsReader(Bindings,Game).ReadMap(x));
        public string At(string file)=>Path.Combine(Bindings,file);
        public void Put(string file,string text)=>File.WriteAllText(At(file),text);
        public string Text(string file)=>File.ReadAllText(At(file));
        public void Select(string name)=>Put("StartPreset.4.start",string.Join('\n',Enumerable.Repeat(name,4)));
        public SetupPlan Plan(string name="Panel")=>Setup.Plan(Profile,Active,vjoy,Store.Joystick,name);
        public SetupReceipt Write(string name="Panel",params string[] agreed){var plan=Plan(name);return Setup.Write(plan,plan.Rows.Where(x=>agreed.Contains(x.ActionId)).ToArray());}
        public const string Lock=".egc-transaction.lock";
        /// <summary>A second console with its own data folder and the same Elite.</summary>
        public Hangar Beside(params (string Control,Assignment Value)[] all)=>new(Folder(),Bindings,all);
        Hangar(string data,string bindings,(string Control,Assignment Value)[] all){Data=data;Bindings=bindings;Store=new(data);Profile=Fill(all);}
        CockpitProfile Fill((string Control,Assignment Value)[] all)
        {
            foreach(var (_,value) in all)if(value.Route==RouteKind.Joystick)Store.Joystick.ButtonFor(value.ActionId,Active,vjoy);
            return Store.Save(Store.Create("pz55","A").Id,1,all.ToDictionary(x=>x.Control,x=>(Assignment?)x.Value));
        }
        public void Add(params (string Control,Assignment? Value)[] all)=>Profile=Store.Save(Profile.Id,Profile.Revision,Change(all));
        /// <summary>Everything in Elite's folder with its bytes, to show that nothing moved.</summary>
        public string Everything=>string.Join('\n',Directory.GetFiles(Bindings).Where(x=>Path.GetFileName(x)!=Lock).Order(StringComparer.Ordinal).Select(x=>Path.GetFileName(x)+" "+FileSet.Hash(File.ReadAllBytes(x))));
        /// <summary>All presets, without temporary files.</summary>
        public string Bytes=>string.Join('\n',Everything.Split('\n').Where(x=>!x.Contains(".tmp ")));
        public string Marker=>File.Exists(At(Lock))?Text(Lock):"";
        public string Names=>string.Join(' ',Directory.GetFiles(Bindings).Select(x=>Path.GetFileName(x)).Where(x=>x!=Lock).Order(StringComparer.Ordinal));
        public SetupProblem Refused(Action act){try{act();}catch(SetupException ex){return ex.Problem;}return SetupProblem.None;}
    }
    const string both="Panel.4.2.binds Pilot.4.2.binds StartPreset.4.start",joy1="""<Secondary Device="vJoy" DeviceIndex="1" Key="Joy_1" />""";
    static string Rows(SetupPlan plan)=>string.Join(' ',plan.Rows.Select(x=>x.ActionId+":"+x.State));
    static Hangar Simple(string primary=none,string secondary=none)=>new(Pair(scoop,primary,secondary)+Pair(vision),("COWL",Joy(scoop)));
    static string Expect(string text,string after)=>text.Replace("PresetName=\"Pilot\"","PresetName=\"Panel\"").Replace(Slot("Secondary",none),after);

    /// <summary>Runs in a second process, which kills itself after the named step.</summary>
    public static bool Child(string[] args)
    {
        if(args is not["--cockpit-crash",var data,var bindings,var step,var undo])return false;
        var store=new CockpitStore(data);BindingsSnapshot Read()=>new BindingsReader(bindings,"").Read();var maps=new BindingsReader(bindings,Path.Combine(data,"game"));var setup=new BindingsSetup(data,bindings,()=>false,Read,x=>maps.ReadMap(x)){AfterStep=at=>{if(at==step)Process.GetCurrentProcess().Kill();}};
        if(undo.Length>0)setup.Undo(undo);else if(store.Hotas.Setups is [{Draft:var draft}])setup.WriteMap(setup.PlanMap(maps.ReadMap(),draft,[],"Panel"));else setup.Write(setup.Plan(store.Profiles("pz55").Single(),Read(),vjoy,store.Joystick,"Panel"),[]);
        return true;
    }
    static void Crash(Hangar hangar,string step,string undo="")
    {
        var start=new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false,CreateNoWindow=true};
        if(Path.GetFileNameWithoutExtension(Environment.ProcessPath)=="dotnet")start.ArgumentList.Add(typeof(CockpitTests).Assembly.Location);
        foreach(var arg in new[]{"--cockpit-crash",hangar.Data,hangar.Bindings,step,undo})start.ArgumentList.Add(arg);
        using var child=Process.Start(start)!;True(child.WaitForExit(20_000),"child did not stop");True(child.ExitCode!=0,"child was not killed at "+step);
    }

    static void Setup(Action<string,Action> test)
    {
        test("Cockpit: rewriting a preset changes its name and the chosen slots, byte for byte",()=>
        {
            var chord=new BindingSlot("Keyboard",null,"Key_F5",[new("Keyboard",null,"Key_LeftShift"),new("Keyboard",null,"Key_LeftControl")]);var button=new BindingSlot("vJoy",1,"Joy_6",[]);
            foreach(var line in new[]{"\n","\r\n","\r"})foreach(var mark in new[]{"","\uFEFF"})
            {
                string Text(string name,string one,string two)=>mark+$"""
                    <?xml version="1.0" encoding="UTF-8" ?>
                    <!-- PresetName="decoy" <Secondary/> ü 🚀 -->
                    <Root  MajorVersion='4' PresetName = '{name}'   MinorVersion="2"  >
                    	<KeyboardLayout>en-GB</KeyboardLayout><Future odd = "a > b &amp; c"><Secondary Deep="1"/></Future>
                    	<{scoop}>
                    		<Primary Device="{"{NoDevice}"}" Key="" /><!-- keep -->
                    		{one}
                    		<ToggleOn Value="1" />
                    	</{scoop}  >
                    	<{vision}><Primary Device='Stick' Key="Joy_6"><Modifier Device="Stick" Key="Joy_1"/></Primary>{two}</{vision}>
                    </Root>
                    <!-- end -->
                    """.ReplaceLineEndings(line);
                var before=Encoding.UTF8.GetBytes(Text("Pilot","<Secondary Device=\"{NoDevice}\" Key=\"\" />","<Secondary\n Device = 'a>b' Key=\"\"><Modifier Device=\"x\" Key=\"y\"/></Secondary  >"));
                var after=PresetText.Rewrite(before,"My panel",new Dictionary<string,BindingSlot>{[scoop]=button,[vision]=chord});
                Is(Encoding.UTF8.GetString(after),Text("My panel","""<Secondary Device="vJoy" DeviceIndex="1" Key="Joy_6" />""","""<Secondary Device="Keyboard" Key="Key_F5"><Modifier Device="Keyboard" Key="Key_LeftControl" /><Modifier Device="Keyboard" Key="Key_LeftShift" /></Secondary>"""));
                Is(Encoding.UTF8.GetString(PresetText.Rewrite(before,"Pilot",new Dictionary<string,BindingSlot>())),Encoding.UTF8.GetString(before));
            }
        });
        test("Cockpit: a preset that cannot be rewritten exactly is refused",()=>
        {
            var button=new Dictionary<string,BindingSlot>{[scoop]=new("vJoy",1,"Joy_1",[])};void Bad(byte[] text)=>Throws<Exception>(()=>PresetText.Rewrite(text,"X",button));
            Bad(Encoding.UTF8.GetBytes(Preset("Pilot",Pair(vision))));Bad(Encoding.UTF8.GetBytes(Preset("Pilot",Pair(scoop)+Pair(scoop))));Bad(Encoding.UTF8.GetBytes("<Root>"+Pair(scoop)+"</Root>"));
            Bad(Encoding.Unicode.GetBytes(Preset("Pilot",Pair(scoop))));Bad(Encoding.Latin1.GetBytes(Preset("Pilot","<!--ü-->"+Pair(scoop))));Bad(Encoding.UTF8.GetBytes(Preset("Pilot",Pair(scoop)).Replace("UTF-8","ISO-8859-1")));
            Bad(Encoding.UTF8.GetBytes("<!DOCTYPE Root [<!ENTITY x \"y\">]>"+Preset("Pilot",Pair(scoop))[39..]));
        });
        test("Cockpit: setup refuses every folder but Elite's own",()=>
        {
            var elite=new Elite().Start("Pilot").Own("Pilot.4.2.binds",Preset("Pilot",Pair(scoop)));var setup=new BindingsSetup(Folder(),elite.Bindings,()=>false,elite.Read);
            var plan=setup.Plan(new(){DeviceTypeId="pz55",Assignments=new Dictionary<string,Assignment>{["COWL"]=Key(scoop,"Key_F5")}},elite.Read(),vjoy,new(),"Panel");
            Is(plan.Problem,SetupProblem.PathNotAllowed);Throws<SetupException>(()=>setup.Write(plan with{Problem=SetupProblem.None},[]));True(setup.Last()==null);Is(Directory.GetFiles(elite.Bindings).Length,2);
            Is(setup.Plan(new(){DeviceTypeId="pz55"},new(),vjoy,new(),"Panel").Problem,SetupProblem.BindingsNotRead);
        });
        test("Cockpit: setup creates a copy, leaves the pilot's files alone, and undo removes it",()=>
        {
            WindowsOnly();var hangar=Simple(Keyboard("Key_Home"));var pilot=hangar.Text("Pilot.4.2.binds");var plan=hangar.Plan();
            Is(plan.Problem,SetupProblem.None);Is(Rows(plan),scoop+":Fills");Is(plan.TargetFile,"Panel.4.2.binds");Is(plan.SourcePreset,"Pilot");True(plan.AssumedDevice&&!plan.UpdatesCopy);Is(hangar.Names,"Pilot.4.2.binds StartPreset.4.start","planning writes nothing");
            var receipt=hangar.Setup.Write(plan,[]);
            Is(hangar.Names,both);Is(hangar.Text("Pilot.4.2.binds"),pilot);
            var first=pilot.IndexOf(Slot("Secondary",none));Is(hangar.Text("Panel.4.2.binds"),(pilot[..first]+joy1+pilot[(first+Slot("Secondary",none).Length)..]).Replace("\"Pilot\"","\"Panel\""));
            Is(receipt.State,ReceiptState.Written);Is(hangar.Setup.Last(),receipt);True(!receipt.IsActive(hangar.Active));True(!Advisor.IsSetUp(Joy(scoop),hangar.Active,hangar.Store.Joystick),"the active preset has no route yet");
            hangar.Select("Panel");True(receipt.IsActive(hangar.Active));True(Advisor.IsSetUp(Joy(scoop),hangar.Active,hangar.Store.Joystick));Is(Find(hangar.Active,scoop).Primary!.Label,"Home");
            Is(hangar.Refused(()=>hangar.Setup.Undo(receipt.Id)),SetupProblem.CopyInUse);hangar.Select("Pilot");hangar.Setup.Undo(receipt.Id);Is(hangar.Names,"Pilot.4.2.binds StartPreset.4.start");True(hangar.Setup.Last()==null);Throws<ArgumentException>(()=>hangar.Setup.Undo(receipt.Id));
        });
        test("Cockpit: an occupied secondary is replaced only with consent, even beside a free primary",()=>
        {
            WindowsOnly();var hangar=new Hangar(Pair(scoop,none,Keyboard("Key_End"))+Pair(vision),("COWL",Joy(scoop)),("BAT",Joy(vision)));
            Is(Rows(hangar.Plan()),$"{vision}:Fills {scoop}:Replaces");hangar.Write();hangar.Select("Panel");Is(Find(hangar.Active,scoop).Secondary!.Label,"End","left as it was");True(Find(hangar.Active,scoop).Primary!.IsEmpty);
            hangar.Select("Pilot");Is(Rows(hangar.Plan()),$"{vision}:AlreadyThere {scoop}:Replaces");Is(hangar.Refused(()=>hangar.Write()),SetupProblem.NothingToDo);
            True(hangar.Write("Panel",scoop).BeforeHash!=null);hangar.Select("Panel");Is(Find(hangar.Active,scoop).Secondary!.Main.Key,"Joy_1");Is(Find(hangar.Active,vision).Secondary!.Main.Key,"Joy_2");True(Find(hangar.Active,scoop).Primary!.IsEmpty,"primary stays free");
            hangar.Select("Pilot");Is(hangar.Plan().Problem,SetupProblem.NothingToDo,"consent stands while the pilot's slot is the same");
            hangar.Put("Pilot.4.2.binds",hangar.Text("Pilot.4.2.binds").Replace("Key_End","Key_Delete"));var seen=hangar.Plan();Is(Rows(seen),$"{vision}:AlreadyThere {scoop}:Replaces","a new occupant asks again");
            // Consent is the row as it was seen. The same action with another occupant, route or primary is another row.
            var row=seen.Rows.Single(x=>x.ActionId==scoop);var slot=new BindingSlot("Keyboard",null,"Key_Z",[]);
            foreach(var other in new[]{row with{Before=slot},row with{After=slot},row with{Primary=slot},row with{ActionId=vision}}){True(hangar.Refused(()=>hangar.Setup.Write(hangar.Plan(),[other])) is SetupProblem.None or SetupProblem.NothingToDo);True(!hangar.Text("Panel.4.2.binds").Contains("\"Joy_1\"")&&hangar.Text("Panel.4.2.binds").Contains("\"Key_Delete\""),"the pilot's new key stays");}
            Is(hangar.Refused(()=>hangar.Setup.Write(seen,[row])),SetupProblem.ChangedSince,"the first plan is used up");hangar.Setup.Write(hangar.Plan(),[row with{}]);True(hangar.Text("Panel.4.2.binds").Contains("\"Joy_1\"")&&!hangar.Text("Panel.4.2.binds").Contains("\"Key_Delete\""));
        });
        test("Cockpit: an update keeps what other profiles set and follows the pilot's own changes",()=>
        {
            WindowsOnly();var hangar=Simple();var created=hangar.Write();var one=hangar.Text("Panel.4.2.binds");
            hangar.Profile=hangar.Store.Save(hangar.Store.Create("pz55","B").Id,1,Change(("BAT",Key(vision,"Key_F5","Key_LeftControl"))));
            hangar.Put("Pilot.4.2.binds",hangar.Text("Pilot.4.2.binds").Replace("</Root>",Pair(heat,Keyboard("Key_V"))+"</Root>"));
            var plan=hangar.Plan();Is(Rows(plan),$"{vision}:Fills {scoop}:AlreadyThere");True(plan.UpdatesCopy);var updated=hangar.Setup.Write(plan,[]);Is(updated.Rows.Count,2);
            hangar.Select("Panel");var read=hangar.Active;Is(Find(read,scoop).Secondary!.Main.Key,"Joy_1");Is(Find(read,vision).Secondary!.Label,"Ctrl+F5");Is(Find(read,heat).Primary!.Label,"V");
            hangar.Select("Pilot");hangar.Setup.Undo(updated.Id);Is(hangar.Text("Panel.4.2.binds"),one);Is(hangar.Setup.Last()!.Id,created.Id);

        });
        test("Cockpit: a copy Elite uses on any of its four lines is never written or undone",()=>
        {
            WindowsOnly();var hangar=Simple(Keyboard("Key_Home"));var first=hangar.Write();hangar.Add(("BAT",Key(vision,"Key_F5")));var second=hangar.Write();
            foreach(var line in new[]{0,1,2,3})
            {
                var lines=new[]{"Pilot","Pilot","Pilot","Pilot"};lines[line]="Panel";hangar.Put("StartPreset.4.start",string.Join('\n',lines));var before=hangar.Everything;
                Is(hangar.Plan().Problem,SetupProblem.CopyInUse,"line "+line);Is(hangar.Refused(()=>hangar.Setup.Write(hangar.Plan() with{Problem=SetupProblem.None},[])),SetupProblem.CopyInUse);Is(hangar.Refused(()=>hangar.Setup.Undo(second.Id)),SetupProblem.CopyInUse);Is(hangar.Everything,before);
            }
        });
        test("Cockpit: a new copy made from ours starts with its slots, and the one in use stays as it was",()=>
        {
            WindowsOnly();var hangar=new Hangar(Pair(scoop)+Pair(vision)+Pair(gear),("COWL",Joy(scoop)));hangar.Write();hangar.Select("Panel");var used=hangar.Text("Panel.4.2.binds");
            hangar.Add(("BAT",Key(vision,"Key_F5")));var name=hangar.Setup.SuggestName(hangar.Active);Is(name,"Panel 2");var plan=hangar.Plan(name);Is(Rows(plan),$"{vision}:Fills {scoop}:AlreadyThere");Is(plan.SourcePreset,"Panel");
            var next=hangar.Setup.Write(plan,[]);Is(next.Rows.Count,2,"the receipt knows both");Is(hangar.Text("Panel.4.2.binds"),used);hangar.Select("Panel 2");Is(Find(hangar.Active,scoop).Secondary!.Main.Key,"Joy_1");Is(Find(hangar.Active,vision).Secondary!.Label,"F5");
            Is(hangar.Setup.SuggestName(hangar.Active),"Panel 3");hangar.Select("Pilot");Is(hangar.Setup.SuggestName(hangar.Active),"Panel 2","not in use, so it is updated");Is(hangar.Plan("Panel 2").Problem,SetupProblem.NothingToDo);
        });
        test("Cockpit: the start file, the active file or a newer version changing after the plan stops the write",()=>
        {
            WindowsOnly();
            foreach(var (what,change) in new (string,Action<Hangar>)[]
            {
                ("another selection",h=>h.Select("Other")),("a newer version",h=>h.Put("Pilot.4.3.binds",Preset("Pilot",Pair(scoop),"MajorVersion=\"4\" MinorVersion=\"3\""))),("other bytes",h=>h.Put("Pilot.4.2.binds",h.Text("Pilot.4.2.binds")+" ")),
                ("another general preset",h=>h.Put("StartPreset.4.start","Other\nPilot\nPilot\nPilot")),("no start file",h=>File.Delete(h.At("StartPreset.4.start")))
            })foreach(var late in new[]{false,true})
            {
                var hangar=Simple();hangar.Put("Other.4.2.binds",Preset("Other",Pair(scoop)));var plan=hangar.Plan();var setup=hangar.Setup;
                if(late)setup.AfterStep=step=>{if(step=="staged")change(hangar);};else change(hangar);
                Is(hangar.Refused(()=>setup.Write(plan,[])),SetupProblem.ChangedSince,what);True(!File.Exists(hangar.At("Panel.4.2.binds"))&&!hangar.Names.Contains(".tmp"),what);
            }
            var chosen=Simple();var ready=chosen.Setup;ready.AfterStep=step=>{if(step=="staged")chosen.Put("StartPreset.4.start","Pilot\nPilot\nPanel\nPilot");};Is(chosen.Refused(()=>ready.Write(chosen.Plan(),[])),SetupProblem.CopyInUse,"the target became Elite's choice");True(!File.Exists(chosen.At("Panel.4.2.binds")));
        });
        test("Cockpit: names suggested are free, and our own copies are known",()=>
        {
            WindowsOnly();var hangar=Simple();Is(hangar.Setup.SuggestName(new()),"");Is(hangar.Setup.SuggestName(hangar.Active),"Pilot Console");True(!hangar.Setup.IsOurs(hangar.Active));
            hangar.Put("Pilot Console.4.2.binds",Preset("Pilot Console",Pair(scoop)));Is(hangar.Setup.SuggestName(hangar.Active),"Pilot Console 2","never the pilot's own");Is(hangar.Plan("Pilot Console 2").Problem,SetupProblem.None);
            hangar.Write("Pilot Console 2");Is(hangar.Setup.SuggestName(hangar.Active),"Pilot Console 2");hangar.Select("Pilot Console 2");True(hangar.Setup.IsOurs(hangar.Active));Is(hangar.Setup.SuggestName(hangar.Active),"Pilot Console 3");
            hangar.Put("Pilot Console 2.4.3.binds",Preset("Pilot Console 2",Pair(scoop),"MajorVersion=\"4\" MinorVersion=\"3\""));True(hangar.Setup.IsOurs(hangar.Active),"saved again by Elite");Is(hangar.Setup.SuggestName(hangar.Active),"Pilot Console 3");
            hangar.Select("Pilot");Is(hangar.Setup.SuggestName(hangar.Active),"Pilot Console 3","the edited copy is left alone");Is(hangar.Plan("Pilot Console 3").Problem,SetupProblem.None);
            foreach(var (preset,name) in new[]{("Кастом","Console"),("My \u0026 preset!","My  preset Console"),("Kit 2","Kit 2 Console"),(new string('x',70)[..30],new string('x',30)+" Console")})
            {var odd=Simple();odd.Put("Odd.4.2.binds",Preset(preset.Replace("&","&amp;"),Pair(scoop)));File.Move(odd.At("Odd.4.2.binds"),odd.At(preset+".4.2.binds"));odd.Select(preset);var said=odd.Setup.SuggestName(odd.Active);True(said.Length>0&&name.StartsWith(said),"our test folder is deep, so a long one may be cut: "+said);Is(odd.Plan(said).Problem,SetupProblem.None);}
        });
        test("Cockpit: only the latest write of a file can be undone, even when older bytes come back",()=>
        {
            WindowsOnly();var hangar=Simple();var first=hangar.Write();var one=hangar.Text("Panel.4.2.binds");hangar.Add(("BAT",Key(vision,"Key_F5")));var second=hangar.Write();
            hangar.Put("Panel.4.2.binds",one);Is(hangar.Refused(()=>hangar.Setup.Undo(first.Id)),SetupProblem.ChangedSince);Is(hangar.Text("Panel.4.2.binds"),one);
            hangar.Setup.Undo(second.Id);Is(hangar.Text("Panel.4.2.binds"),one,"already back");hangar.Setup.Undo(first.Id);Is(hangar.Names,"Pilot.4.2.binds StartPreset.4.start");
        });
        test("Cockpit: a change during undo is kept, and the write stands as it did",()=>
        {
            WindowsOnly();
            foreach(var updating in new[]{false,true})foreach(var (problem,change) in new (SetupProblem,Action<Hangar>)[]{(SetupProblem.CopyInUse,h=>h.Select("Panel")),(SetupProblem.GameRunning,h=>h.Running=true),(SetupProblem.ChangedSince,h=>h.Put("Panel.4.2.binds","mine"))})
            {
                var hangar=Simple();var receipt=hangar.Write();if(updating){hangar.Add(("BAT",Key(vision,"Key_F5")));receipt=hangar.Write();}
                var setup=hangar.Setup;var at=updating?"restaged":"undoing";setup.AfterStep=step=>{if(step==at)change(hangar);};var before=hangar.Text("Panel.4.2.binds");
                Is(hangar.Refused(()=>setup.Undo(receipt.Id)),problem);Is(hangar.Names,both);Is(hangar.Text("Panel.4.2.binds"),problem==SetupProblem.ChangedSince?"mine":before);
                if(problem==SetupProblem.ChangedSince)continue;
                hangar.Running=false;hangar.Select("Pilot");Is(hangar.Setup.Last(),receipt);hangar.Setup.Undo(receipt.Id);Is(hangar.Setup.Last()==null,!updating);
            }
        });
        test("Cockpit: one folder has one owner at a time, across data folders and after a crash",()=>
        {
            WindowsOnly();
            foreach(var step in new[]{"journal","marked","staged","moved","saved","cleared"})
            {
                var first=Simple();var second=first.Beside(("BAT",Key(vision,"Key_F5")));Crash(first,step);var blocked=step is "marked" or "staged" or "moved" or "saved";
                Is(second.Plan("Other").Problem,blocked?SetupProblem.OtherLibrary:SetupProblem.None,step);
                if(blocked){var before=first.Everything;Is(second.Refused(()=>second.Setup.Write(second.Plan("Other") with{Problem=SetupProblem.None},[])),SetupProblem.OtherLibrary,step);Is(first.Everything,before);True(second.Setup.Last()==null);}
                var kept=first.Bytes;_=first.Setup.Last();Is(first.Bytes,kept);
                var theirs=second.Write("Other");Is(first.Plan("Other").Problem,SetupProblem.NameTaken,"not ours");Throws<ArgumentException>(()=>first.Setup.Undo(theirs.Id));second.Setup.Undo(theirs.Id);
            }
            var a=Simple();var b=a.Beside(("BAT",Key(vision,"Key_F5")));var ready=b.Plan("Other");var busy=a.Setup;var seen=new List<SetupProblem>();
            busy.AfterStep=step=>{if(step!="staged")return;seen.Add(b.Plan("Other").Problem);seen.Add(b.Refused(()=>b.Setup.Write(ready,[])));};busy.Write(a.Plan(),[]);Is(string.Join(' ',seen),"Busy Busy");
            b.Write("Other");Is(a.Names,"Other.4.2.binds "+both);Is(string.Join(' ',Directory.GetFiles(a.Bindings).Select(Path.GetFileName).Where(x=>!x!.EndsWith("binds")).Order(StringComparer.Ordinal)),Hangar.Lock+" StartPreset.4.start","one lock file and nothing else");
        });
        test("Cockpit: names that exist, belong to Elite or cannot be files are refused",()=>
        {
            WindowsOnly();var hangar=Simple();hangar.Put("Taken.4.1.binds",Preset("Taken",Pair(scoop)));hangar.Put("Odd.binds",Preset("Hidden",Pair(scoop)));
            foreach(var name in new[]{"Pilot","pilot","Taken","Hidden","Odd"})Is(hangar.Plan(name).Problem,SetupProblem.NameTaken,name);
            foreach(var name in new[]{""," ","Custom","CON","com1","a/b","..\\x","a.b","x ","é",new string('x',61)})Is(hangar.Plan(name).Problem,SetupProblem.NameNotAllowed,name);
            var plan=hangar.Plan();hangar.Put("Panel.4.2.binds","mine");Is(hangar.Refused(()=>hangar.Setup.Write(plan,[])),SetupProblem.NameTaken);Is(hangar.Text("Panel.4.2.binds"),"mine");Is(hangar.Plan().Problem,SetupProblem.NameTaken);
        });
        test("Cockpit: a change to the source or the copy stops the write, and an edited copy is never undone",()=>
        {
            WindowsOnly();var hangar=Simple();var plan=hangar.Plan();hangar.Put("Pilot.4.2.binds",hangar.Text("Pilot.4.2.binds")+" ");
            Is(hangar.Refused(()=>hangar.Setup.Write(plan,[])),SetupProblem.ChangedSince);Is(hangar.Names,"Pilot.4.2.binds StartPreset.4.start");
            var late=hangar.Setup;late.AfterStep=step=>{if(step=="staged")hangar.Put("Pilot.4.2.binds",hangar.Text("Pilot.4.2.binds")+" ");};Is(hangar.Refused(()=>late.Write(hangar.Plan(),[])),SetupProblem.ChangedSince,"during the write");Is(hangar.Names,"Pilot.4.2.binds StartPreset.4.start");
            var receipt=hangar.Write();var edited=hangar.Text("Panel.4.2.binds")+" ";hangar.Put("Panel.4.2.binds",edited);Is(hangar.Plan().Problem,SetupProblem.ChangedSince);Is(hangar.Refused(()=>hangar.Setup.Undo(receipt.Id)),SetupProblem.ChangedSince);Is(hangar.Text("Panel.4.2.binds"),edited);
            File.Move(hangar.At("Panel.4.2.binds"),hangar.At("Panel.4.3.binds"));Is(hangar.Plan().Problem,SetupProblem.ChangedSince,"Elite saved a newer version");File.Delete(hangar.At("Panel.4.3.binds"));Is(hangar.Plan().Problem,SetupProblem.None,"removed by the pilot");
        });
        test("Cockpit: the game running or unknown stops write and undo",()=>
        {
            WindowsOnly();var hangar=Simple();var plan=hangar.Plan();
            foreach(var (state,problem) in new[]{((bool?)true,SetupProblem.GameRunning),(null,SetupProblem.GameUnknown)}){hangar.Running=state;var shown=hangar.Plan();Is(shown.Problem,problem);Is(Rows(shown),scoop+":Fills");Is(hangar.Refused(()=>hangar.Setup.Write(plan,[])),problem);}
            hangar.Running=false;var starts=hangar.Setup;starts.AfterStep=step=>{if(step=="staged")hangar.Running=true;};Is(hangar.Refused(()=>starts.Write(plan,[])),SetupProblem.GameRunning);Is(hangar.Names,"Pilot.4.2.binds StartPreset.4.start","started during the write");
            hangar.Running=false;var receipt=hangar.Write();hangar.Running=true;Is(hangar.Refused(()=>hangar.Setup.Undo(receipt.Id)),SetupProblem.GameRunning);Is(hangar.Names,both);
        });
        test("Cockpit: after a crash at any step the next look finishes the work, and undo still puts everything back",()=>
        {
            WindowsOnly();
            foreach(var updating in new[]{false,true})foreach(var step in new[]{"journal","marked","staged","moved","saved","cleared"})
            {
                var hangar=Simple();var before=hangar.Everything;var old=0;
                if(updating){hangar.Write();old=1;hangar.Add(("BAT",Key(vision,"Key_F5")));before=hangar.Everything;}
                Crash(hangar,step);var written=step is "moved" or "saved" or "cleared";var bytes=hangar.Bytes;
                var last=hangar.Setup.Last();Is(hangar.Bytes,bytes,step+": finishing changes no preset");Is(hangar.Marker,"",step);True(!hangar.Names.Contains(".tmp"),step);
                if(written)Is(last!.State,ReceiptState.Written,step);else{Is(last==null,old==0,step);Is(hangar.Everything,before,step);}
                Is(hangar.Plan().Problem,written?SetupProblem.NothingToDo:SetupProblem.None,step);
                if(!written)last=hangar.Write();hangar.Setup.Undo(last!.Id);Is(hangar.Everything,before,step+", undone");
            }
        });
        test("Cockpit: after a crash at any step of undo the next look finishes the work",()=>
        {
            WindowsOnly();
            foreach(var updating in new[]{false,true})foreach(var step in new[]{"undoing","restaged","restored","undone","cleared"})
            {
                if(step=="restaged"&&!updating)continue;
                var hangar=Simple();var without=hangar.Everything;var receipt=hangar.Write();if(updating){without=hangar.Everything;hangar.Add(("BAT",Key(vision,"Key_F5")));receipt=hangar.Write();}
                Crash(hangar,step,receipt.Id);var bytes=hangar.Bytes;var back=step is "restored" or "undone" or "cleared";
                if(step=="restored")hangar.Setup.Undo(receipt.Id);
                var last=hangar.Setup.Last();Is(hangar.Bytes,bytes,step+": bytes that were right stay");Is(hangar.Marker,"",step);if(back)Is(hangar.Everything,without,step);
                if(!back){Is(last,receipt,step+": the write stands");hangar.Setup.Undo(receipt.Id);Is(hangar.Everything,without);}
            }
        });
        test("Cockpit: a file changed after a crash is left alone, and undo lets go of the folder",()=>
        {
            WindowsOnly();var hangar=Simple();Crash(hangar,"moved");hangar.Put("Panel.4.2.binds","mine");var second=hangar.Beside(("BAT",Key(vision,"Key_F5")));
            var last=hangar.Setup.Last()!;Is(last.State,ReceiptState.Unfinished);Is(hangar.Plan().Problem,SetupProblem.UnfinishedWrite);Is(second.Plan("Other").Problem,SetupProblem.OtherLibrary);
            Is(hangar.Refused(()=>hangar.Setup.Undo(last.Id)),SetupProblem.ChangedSince);Is(hangar.Text("Panel.4.2.binds"),"mine");True(hangar.Setup.Last()==null);Is(hangar.Plan().Problem,SetupProblem.NameTaken);second.Write("Other");
        });
        test("Cockpit: a marker left without any open receipt is cleared by its own data folder, never by another",()=>
        {
            WindowsOnly();
            foreach(var state in new[]{ReceiptState.Written,ReceiptState.Undone})
            {
                var hangar=Simple();var receipt=hangar.Write();if(state==ReceiptState.Undone)hangar.Setup.Undo(receipt.Id);var second=hangar.Beside(("BAT",Key(vision,"Key_F5")));
                File.WriteAllText(hangar.At(Hangar.Lock),Path.Combine(hangar.Data,"cockpit","setup").ToUpperInvariant());var bytes=hangar.Bytes;
                Is(second.Plan("Other").Problem,SetupProblem.OtherLibrary);True(second.Setup.Last()==null);True(hangar.Marker.Length>0,"not another's to clear");
                _=hangar.Setup.Last();Is(hangar.Marker,"");Is(hangar.Bytes,bytes);second.Write("Other");
            }
        });
        test("Cockpit: of two reviewed plans for one copy only the first is written, and a new plan keeps both",()=>
        {
            WindowsOnly();
            // Two windows on one data folder. The second plan is as old as the first.
            var hangar=new Hangar(Pair(scoop)+Pair(vision)+Pair(gear),("COWL",Joy(scoop)));
            CockpitProfile Other(string name,string control,Assignment value)=>hangar.Store.Save(hangar.Store.Create("pz55",name).Id,1,Change((control,value)));
            var one=Other("One","BAT",Key(vision,"Key_F5"));var two=Other("Two","NAV",Key(gear,"Key_F6"));SetupPlan Plan(CockpitProfile profile)=>hangar.Setup.Plan(profile,hangar.Active,vjoy,hangar.Store.Joystick,"Panel");
            foreach(var exists in new[]{false,true})
            {
                if(exists)hangar.Write();
                var first=Plan(one);var second=Plan(two);Is(first.UpdatesCopy,exists);hangar.Setup.Write(first,[]);var before=hangar.Everything;
                Is(hangar.Refused(()=>hangar.Setup.Write(second,[])),SetupProblem.ChangedSince,"the copy the pilot reviewed is gone");Is(hangar.Everything,before);True(hangar.Text("Panel.4.2.binds").Contains("Key_F5"));
                var again=Plan(two);True(again.Rows.Any(x=>x.ActionId==vision&&x.State==SetupState.AlreadyThere),"it shows what the other window added");hangar.Setup.Write(again,[]);foreach(var key in new[]{"Key_F5","Key_F6"})True(hangar.Text("Panel.4.2.binds").Contains(key),key);
                while(hangar.Setup.Last() is {} last)hangar.Setup.Undo(last.Id);
            }
            // The same bytes again are still another write: undone and written anew, or removed and made again.
            hangar.Write();var old=Plan(one);hangar.Setup.Undo(hangar.Setup.Last()!.Id);hangar.Write();Is(hangar.Refused(()=>hangar.Setup.Write(old,[])),SetupProblem.ChangedSince);
            var free=Plan(one);File.Delete(hangar.At("Panel.4.2.binds"));Is(hangar.Refused(()=>hangar.Setup.Write(free,[])),SetupProblem.ChangedSince,"it was there when reviewed");
            // Undo names the write the pilot saw.
            var mine=hangar.Write();hangar.Setup.Write(Plan(one),[]);Is(hangar.Refused(()=>hangar.Setup.Undo(mine.Id)),SetupProblem.ChangedSince);True(hangar.Text("Panel.4.2.binds").Contains("Key_F5"));
        });
        test("Cockpit: a stock general preset is part of the plan, the write and the next one",()=>
        {
            WindowsOnly();var hangar=Simple();hangar.Game=Folder();var stock=Path.Combine(hangar.Game,"ControlSchemes","Desk.binds");Directory.CreateDirectory(Path.GetDirectoryName(stock)!);File.WriteAllText(stock,Preset("Desk",Pair("Pause",Keyboard("Key_P")),""));
            hangar.Put("StartPreset.4.start","Desk\nPilot\nPilot\nPilot");Is(hangar.Active.GeneralState,ReadState.Ready);var pilot=hangar.Text("Pilot.4.2.binds");var start=hangar.Text("StartPreset.4.start");
            var receipt=hangar.Write();hangar.Add(("BAT",Key(vision,"Key_F5")));var plan=hangar.Plan();Is(plan.Problem,SetupProblem.None);
            File.WriteAllText(stock,Preset("Desk",Pair("Pause",Keyboard("Key_F5")),""));Is(hangar.Refused(()=>hangar.Setup.Write(plan,[])),SetupProblem.ChangedSince,"the general keys changed");Is(Rows(hangar.Plan()),$"{vision}:Blocked {scoop}:AlreadyThere","and the new plan knows them");
            File.WriteAllText(stock,Preset("Desk",Pair("Pause",Keyboard("Key_P")),""));var second=hangar.Write();hangar.Setup.Undo(second.Id);hangar.Setup.Undo(receipt.Id);Is(hangar.Text("Pilot.4.2.binds"),pilot);Is(hangar.Text("StartPreset.4.start"),start);
            // A reader that fails says nothing about what is in use, so nothing is written.
            var ready=hangar.Plan();var broken=new BindingsSetup(hangar.Data,hangar.Bindings,()=>false,()=>throw new IOException());Is(hangar.Refused(()=>broken.Write(ready,[])),SetupProblem.BindingsNotRead);Is(hangar.Text("Pilot.4.2.binds"),pilot);
        });
        test("Cockpit: a locked copy, a second writer and a damaged receipt change nothing",()=>
        {
            WindowsOnly();var hangar=Simple();var receipt=hangar.Write();var before=hangar.Text("Panel.4.2.binds");
            using(File.Open(hangar.At("Panel.4.2.binds"),FileMode.Open,FileAccess.Read,FileShare.Read))Throws<IOException>(()=>hangar.Setup.Undo(receipt.Id));Is(hangar.Text("Panel.4.2.binds"),before);
            var folder=Path.Combine(hangar.Data,"cockpit","setup");using(File.Open(hangar.At(Hangar.Lock),FileMode.Open,FileAccess.ReadWrite,FileShare.None))Is(hangar.Refused(()=>hangar.Setup.Undo(receipt.Id)),SetupProblem.Busy);
            File.WriteAllText(Path.Combine(folder,receipt.Id,"receipt.json"),"{");True(hangar.Setup.Last()==null);Is(hangar.Plan().Problem,SetupProblem.NameTaken);Is(hangar.Text("Panel.4.2.binds"),before);
        });
        test("Cockpit: a locked copy during an update is put back",()=>
        {
            WindowsOnly();var hangar=Simple();hangar.Write();var before=hangar.Text("Panel.4.2.binds");hangar.Profile=hangar.Store.Save(hangar.Profile.Id,hangar.Profile.Revision,Change(("BAT",Key(vision,"Key_F5"))));
            FileStream? other=null;var setup=hangar.Setup;setup.AfterStep=step=>{if(step=="staged")other=File.Open(hangar.At("Panel.4.2.binds"),FileMode.Open,FileAccess.Read,FileShare.Read);};
            try{setup.Write(hangar.Plan(),[]);throw new Exception("Expected a failure");}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}finally{other?.Dispose();}
            Is(hangar.Text("Panel.4.2.binds"),before);Is(hangar.Names,both,"no leftovers");Is(hangar.Setup.Last()!.State,ReceiptState.Written);
        });
        test("Cockpit: a junction anywhere in the path is refused",()=>
        {
            WindowsOnly();var hangar=Simple();var options=Path.GetDirectoryName(hangar.Bindings)!;var elite=Path.GetDirectoryName(options)!;var link=Path.Combine(Folder(),"Frontier Developments");
            using(var make=Process.Start(new ProcessStartInfo("cmd.exe"){ArgumentList={"/c","mklink","/J",link,Path.GetDirectoryName(elite)!},UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})!){make.WaitForExit();Is(make.ExitCode,0,"mklink");}
            var linked=Path.Combine(link,"Elite Dangerous","Options","Bindings");True(Directory.Exists(linked));var setup=new BindingsSetup(hangar.Data,linked,()=>false,()=>new BindingsReader(linked,"").Read());
            Is(setup.Plan(hangar.Profile,new BindingsReader(linked,"").Read(),vjoy,hangar.Store.Joystick,"Panel").Problem,SetupProblem.PathNotAllowed);Is(hangar.Refused(()=>setup.Write(hangar.Plan(),[])),SetupProblem.PathNotAllowed);Is(hangar.Names,"Pilot.4.2.binds StartPreset.4.start");Directory.Delete(link);
        });
        test("Cockpit: a name too long for its folder is refused before anything is written",()=>
        {
            WindowsOnly();var hangar=Hangar.Deep(Pair(scoop),("COWL",Joy(scoop)));var before=hangar.Everything;var name=new string('x',40);Is(hangar.Plan(name).Problem,SetupProblem.NameNotAllowed);var said=hangar.Setup.SuggestName(hangar.Active);True(said.Length>0&&said.Length<40);Is(hangar.Plan(said).Problem,SetupProblem.None);
            Is(hangar.Refused(()=>hangar.Setup.Write(hangar.Plan(name) with{Problem=SetupProblem.None},[])),SetupProblem.NameNotAllowed);Is(hangar.Everything,before);Is(hangar.Marker,"");True(hangar.Setup.Last()==null);
            hangar.Setup.Undo(hangar.Write("P").Id);Is(hangar.Everything,before,"a short one works there");
        });
        test("Cockpit: a saved button is planned the same way while vJoy has not answered or is away",()=>
        {
            WindowsOnly();
            foreach(var body in new[]{Pair(scoop)+Pair(heat),Pair(scoop)+Pair(heat,Joystick(9))})
            {
                var hangar=new Hangar(body,("COWL",Joy(scoop)));var ready=hangar.Plan();Is(ready.Problem,SetupProblem.None);Is(ready.Rows.Single().After.DeviceIndex,body.Contains("Joy_9")?null:1);
                foreach(var state in new[]{VJoyState.NotChecked,VJoyState.NotInstalled,VJoyState.Disabled,VJoyState.Ambiguous})Is(hangar.Setup.Plan(hangar.Profile,hangar.Active,new(state,0,0),hangar.Store.Joystick,"Panel"),ready,state.ToString());
            }
        });
        // Scoop is saved on vJoy device 1 and heat on device 2, as after a change in vJoy's own settings.
        static Hangar TwoDevices()
        {
            var hangar=new Hangar(Pair(scoop)+Pair(heat)+Pair(vision),("COWL",Joy(scoop)));hangar.Store.Joystick.ButtonFor(heat,hangar.Active,vjoy with{Device=2});hangar.Add(("BAT",Joy(heat,PressMode.EveryFlip)));
            Is(hangar.Store.Joystick.Saved[scoop].Device,1);Is(hangar.Store.Joystick.Saved[heat].Device,2);return hangar;
        }
        static SetupPlan PlanWith(Hangar hangar,VJoyInfo found)=>hangar.Setup.Plan(hangar.Profile,hangar.Active,found,hangar.Store.Joystick,"Panel");
        static string InCopy(Hangar hangar,string action){var slot=System.Xml.Linq.XDocument.Parse(hangar.Text("Panel.4.2.binds")).Root!.Element(action)!.Element("Secondary")!;return slot.Attribute("Device")!.Value+slot.Attribute("DeviceIndex")?.Value+" "+slot.Attribute("Key")!.Value;}
        static string Saved(Hangar hangar,string action){var button=hangar.Store.Joystick.Saved[action];return $"vJoy{button.Device} Joy_{button.Button}";}
        test("Cockpit: buttons saved on two vJoy devices are written only for the one that is ready, and otherwise not at all",()=>
        {
            WindowsOnly();
            foreach(var away in new VJoyInfo[]{new(VJoyState.NotChecked,0,0),new(VJoyState.NotInstalled,0,0),new(VJoyState.Disabled,0,0),new(VJoyState.Busy,1,20),new(VJoyState.Busy,2,20),new(VJoyState.Ambiguous,0,0)})
            {
                var hangar=TwoDevices();var all=hangar.Everything;var plan=PlanWith(hangar,away);Is(plan.Problem,SetupProblem.MixedVJoy,away.ToString());Is(plan.VJoyDevice,null);Is(plan.Rows.Count,2);True(plan.Rows.All(x=>x.State==SetupState.Blocked));
                foreach(var row in plan.Rows)Is(row.After.DeviceIndex,hangar.Store.Joystick.Saved[row.ActionId].Device);
                Is(hangar.Refused(()=>hangar.Setup.Write(plan,plan.Rows)),SetupProblem.MixedVJoy);Is(hangar.Everything,all,"nothing at all was written");
            }
            foreach(var (device,mine,other) in new[]{(1,scoop,heat),(2,heat,scoop)})
            {
                var hangar=TwoDevices();var pilot=hangar.Text("Pilot.4.2.binds");var start=hangar.Text("StartPreset.4.start");var plan=PlanWith(hangar,vjoy with{Device=device});Is(plan.Problem,SetupProblem.None);Is(plan.VJoyDevice,device);
                Is(plan.Rows.Single(x=>x.ActionId==mine).State,SetupState.Fills);Is(plan.Rows.Single(x=>x.ActionId==other).State,SetupState.Blocked);hangar.Setup.Write(plan,plan.Rows);
                Is(InCopy(hangar,mine),Saved(hangar,mine));Is(InCopy(hangar,other),"{NoDevice} ","left empty");Is(hangar.Text("Pilot.4.2.binds"),pilot);Is(hangar.Text("StartPreset.4.start"),start);
            }
            var third=TwoDevices();Is(PlanWith(third,vjoy with{Device=3}).Problem,SetupProblem.NothingToDo);
        });
        test("Cockpit: one saved device counts whatever a busy vJoy reports, and a keyboard row never picks it",()=>
        {
            WindowsOnly();
            foreach(var found in new VJoyInfo[]{new(VJoyState.NotChecked,0,0),new(VJoyState.NotInstalled,0,0),new(VJoyState.Busy,1,20),new(VJoyState.Busy,2,20),new(VJoyState.Ambiguous,0,0),vjoy with{Device=2}})
            {
                // Scoop now goes by a key, but keeps its saved button on device 1.
                var hangar=TwoDevices();hangar.Add(("COWL",Key(scoop,"Key_F5")));var pilot=hangar.Text("Pilot.4.2.binds");var start=hangar.Text("StartPreset.4.start");var plan=PlanWith(hangar,found);
                Is(plan.Problem,SetupProblem.None,found.ToString());Is(plan.VJoyDevice,2);True(plan.Rows.All(x=>x.State==SetupState.Fills));hangar.Setup.Write(plan,plan.Rows);
                Is(InCopy(hangar,heat),Saved(hangar,heat),found.ToString());Is(InCopy(hangar,scoop),"Keyboard Key_F5");Is(hangar.Text("Pilot.4.2.binds"),pilot);Is(hangar.Text("StartPreset.4.start"),start);
            }
        });
        test("Cockpit: what an earlier write gave the copy keeps its own vJoy device",()=>
        {
            WindowsOnly();
            // Both actions in one profile, set up one device after the other.
            var hangar=TwoDevices();var first=PlanWith(hangar,vjoy);hangar.Setup.Write(first,[]);var one=hangar.Bytes;var second=PlanWith(hangar,vjoy with{Device=2});Is(second.Problem,SetupProblem.None);Is(second.Rows.Single(x=>x.ActionId==scoop).State,SetupState.Blocked);
            var receipt=hangar.Setup.Write(second,[]);Is(InCopy(hangar,scoop),Saved(hangar,scoop),"still there");Is(InCopy(hangar,heat),Saved(hangar,heat));
            foreach(var device in new[]{1,2})Is(PlanWith(hangar,vjoy with{Device=device}).Problem,SetupProblem.NothingToDo,"device "+device);hangar.Setup.Undo(receipt.Id);Is(hangar.Bytes,one);
            // Two profiles, with vJoy away for the second.
            hangar=TwoDevices();hangar.Setup.Write(PlanWith(hangar,vjoy),[]);hangar.Profile=hangar.Store.Save(hangar.Store.Create("pz55","B").Id,1,Change(("NAV",Joy(heat,PressMode.EveryFlip))));
            hangar.Setup.Write(PlanWith(hangar,new(VJoyState.NotChecked,0,0)),[]);Is(InCopy(hangar,scoop),Saved(hangar,scoop));Is(InCopy(hangar,heat),Saved(hangar,heat));
        });
        static string Pairs(SetupPlan plan)=>string.Join(' ',plan.Conflicts.Select(x=>string.Join('+',new[]{x.ActionId,x.OtherId}.Order(StringComparer.Ordinal))).Order(StringComparer.Ordinal));
        test("Cockpit: a kept button without a device number and a new one that answer to the same press stop the plan",()=>
        {
            WindowsOnly();
            foreach(var numbered in new[]{false,true})
            {
                // The first write copies how the preset names vJoy. Then the preset loses that unrelated button.
                string Body(string extra)=>Pair(scoop)+Pair(heat)+Pair(gear,extra);
                var hangar=new Hangar(Body(Joystick(9,index:numbered?1:null)),("COWL",Joy(scoop)));hangar.Store.Joystick.ButtonFor(heat,hangar.Active,vjoy with{Device=2});hangar.Add(("BAT",Joy(heat,PressMode.EveryFlip)));
                Is(hangar.Store.Joystick.Saved[scoop],new(1,1));Is(hangar.Store.Joystick.Saved[heat],new(2,1));hangar.Setup.Write(PlanWith(hangar,vjoy),[]);hangar.Put("Pilot.4.2.binds",Preset("Pilot",Body(none)));
                var all=hangar.Everything;var plan=PlanWith(hangar,vjoy with{Device=2});Is(hangar.Everything,all);
                if(numbered){Is(plan.Problem,SetupProblem.None);Is(plan.Conflicts.Count,0);hangar.Setup.Write(plan,[]);hangar.Select("Panel");foreach(var x in new[]{"COWL","BAT"})Is(Refused(hangar.Profile,x,hangar.Active,hangar.Store.Joystick),"");continue;}
                Is(plan.Problem,SetupProblem.CopyConflict);Is(Pairs(plan),heat+"+"+scoop);Is(plan.Conflicts.Single().Unnumbered,scoop);True(plan.AnotherNameHelps);Is(hangar.Refused(()=>hangar.Setup.Write(plan,plan.Rows)),SetupProblem.CopyConflict);Is(hangar.Everything,all,"the copy and everything else");
                // The bytes are asked again, whatever the plan says.
                Is(hangar.Refused(()=>hangar.Setup.Write(plan with{Problem=SetupProblem.None,Conflicts=[]},plan.Rows)),SetupProblem.CopyConflict);Is(hangar.Everything,all);
                // Another name starts without the kept button.
                var fresh=hangar.Setup.Plan(hangar.Profile,hangar.Active,vjoy with{Device=2},hangar.Store.Joystick,"Panel 2");Is(fresh.Problem,SetupProblem.None);hangar.Setup.Write(fresh,[]);hangar.Select("Panel 2");Is(Refused(hangar.Profile,"BAT",hangar.Active,hangar.Store.Joystick),"");Is(hangar.Active.Actions.Single(x=>x.Id==scoop).Secondary!.IsEmpty,true);
            }
        });
        test("Cockpit: a kept button whose press mode no longer fits stays in the copy, and the plan still ends",()=>
        {
            WindowsOnly();var hangar=TwoDevices();hangar.Setup.Write(PlanWith(hangar,vjoy),[]);
            // The pilot tells Elite to hold this action from now on. The slots themselves are as they were.
            hangar.Put("Pilot.4.2.binds",Preset("Pilot",Pair(scoop,extra:"<ToggleOn Value=\"0\"/>")+Pair(heat)+Pair(vision)));var work=Task.Run(()=>PlanWith(hangar,vjoy with{Device=2}));True(work.Wait(20_000),"the plan never ends");
            Is(work.Result.Problem,SetupProblem.None);Is(work.Result.Rows.Single(x=>x.ActionId==scoop).State,SetupState.Blocked);hangar.Setup.Write(work.Result,[]);Is(InCopy(hangar,scoop),Saved(hangar,scoop));Is(InCopy(hangar,heat),Saved(hangar,heat));
        });
        test("Cockpit: overlapping chords of one profile, or of two profiles in one copy, stop the plan",()=>
        {
            WindowsOnly();var ctrl=Key(heat,"Key_F5","Key_LeftControl") with{Mode=PressMode.EveryFlip};
            var hangar=new Hangar(Pair(scoop)+Pair(heat)+Pair(vision),("COWL",Key(scoop,"Key_F5")),("BAT",ctrl),("NAV",Key(vision,"Key_F7")));var all=hangar.Everything;var plan=hangar.Plan();
            Is(plan.Problem,SetupProblem.CopyConflict);Is(Pairs(plan),heat+"+"+scoop,"once, and not the third");Is(hangar.Refused(()=>hangar.Setup.Write(plan,plan.Rows)),SetupProblem.CopyConflict);Is(hangar.Everything,all);
            hangar.Add(("BAT",Key(heat,"Key_F6","Key_LeftControl") with{Mode=PressMode.EveryFlip}));hangar.Write();hangar.Select("Panel");foreach(var x in new[]{"COWL","BAT","NAV"})Is(Refused(hangar.Profile,x,hangar.Active,hangar.Store.Joystick),"");
            // The second profile knows nothing of the first, but shares its copy.
            hangar=new Hangar(Pair(scoop)+Pair(heat),("COWL",Key(scoop,"Key_F5")));hangar.Write();all=hangar.Everything;hangar.Profile=hangar.Store.Save(hangar.Store.Create("pz55","B").Id,1,Change(("BAT",ctrl)));plan=hangar.Plan();
            Is(plan.Problem,SetupProblem.CopyConflict);Is(Pairs(plan),heat+"+"+scoop);Is(hangar.Everything,all);hangar.Write("Second");
            // The very same key is a conflict too, named once, and not a reason to drop what the first profile has.
            hangar=new Hangar(Pair(scoop)+Pair(heat)+Pair(vision,Keyboard("Key_F8")),("COWL",Key(scoop,"Key_F5")));hangar.Write();all=hangar.Everything;hangar.Profile=hangar.Store.Save(hangar.Store.Create("pz55","B").Id,1,Change(("BAT",Key(heat,"Key_F5") with{Mode=PressMode.EveryFlip})));plan=hangar.Plan();
            Is(plan.Problem,SetupProblem.CopyConflict);Is(Pairs(plan),heat+"+"+scoop);Is(plan.Conflicts.Count,1);Is(hangar.Refused(()=>hangar.Setup.Write(plan,plan.Rows)),SetupProblem.CopyConflict);Is(hangar.Everything,all);
            // A row that is blocked anyway takes nothing from the copy.
            hangar=new Hangar(Pair(scoop)+Pair(heat)+Pair(vision),("COWL",Key(scoop,"Key_F5")));hangar.Write();hangar.Profile=hangar.Store.Save(hangar.Store.Create("pz55","B").Id,1,Change(("BAT",Key(heat,"Key_F5") with{Mode=PressMode.WhenNeeded}),("NAV",Key(vision,"Key_F7"))));hangar.Write();Is(InCopy(hangar,scoop),"Keyboard Key_F5");Is(InCopy(hangar,vision),"Keyboard Key_F7");
            // Not even when it is for the same action.
            hangar=new Hangar(Pair(scoop)+Pair(heat)+Pair(vision,Keyboard("Key_F8")),("COWL",Key(scoop,"Key_F5")));hangar.Write();hangar.Profile=hangar.Store.Save(hangar.Store.Create("pz55","B").Id,1,Change(("COWL",Key(scoop,"Key_F8")),("BAT",Key(heat,"Key_F7") with{Mode=PressMode.EveryFlip})));
            plan=hangar.Plan();Is(plan.Rows.Single(x=>x.ActionId==scoop).State,SetupState.Blocked);hangar.Write();Is(InCopy(hangar,scoop),"Keyboard Key_F5");Is(InCopy(hangar,heat),"Keyboard Key_F7");
            // Occupied slots count as if the pilot agreed to replace them, so the conflict shows before the write.
            hangar=new Hangar(Pair(scoop,Keyboard("Key_1"),Keyboard("Key_2"))+Pair(heat,Keyboard("Key_3"),Keyboard("Key_4")),("COWL",Key(scoop,"Key_F5")),("BAT",ctrl));plan=hangar.Plan();True(plan.Rows.All(x=>x.State==SetupState.Replaces));Is(plan.Problem,SetupProblem.CopyConflict);
        });
        test("Cockpit: Preview names every slot the copy would lose, and only those",()=>
        {
            WindowsOnly();static string Gone(Hangar h,SetupPlan plan,params SetupRow[] agreed)=>string.Join(' ',h.Setup.Preview(plan,agreed).Leaves.Select(x=>x.ActionId+":"+x.After.Label));
            Hangar Written(){var h=new Hangar(Pair(scoop)+Pair(heat)+Pair(vision),("COWL",Key(scoop,"Key_F5")));Is(h.Setup.Preview(h.Plan(),[]),new(),"a new copy loses nothing");h.Write();return h;}
            void Other(Hangar h,params (string,Assignment?)[] all)=>h.Profile=h.Store.Save(h.Store.Create("pz55","B").Id,1,Change(all));void Body(Hangar h,string body)=>h.Put("Pilot.4.2.binds",Preset("Pilot",body));
            // Another profile sets the same action another way.
            var hangar=Written();var row=hangar.Setup.Last()!.Rows.Single();Other(hangar,("COWL",Key(scoop,"Key_F6")));var plan=hangar.Plan();Is(Gone(hangar,plan),scoop+":F5");Is(hangar.Setup.Preview(plan,[]).Leaves.Single(),row,"as it was");True(plan.KeptBy(row)==null);hangar.Setup.Write(plan,[]);Is(InCopy(hangar,scoop),"Keyboard Key_F6");
            // The pilot's preset needs the key now.
            hangar=Written();Body(hangar,Pair(scoop)+Pair(heat)+Pair(vision,Keyboard("Key_F5")));Other(hangar,("BAT",Key(heat,"Key_F7") with{Mode=PressMode.EveryFlip}));plan=hangar.Plan();Is(Gone(hangar,plan),scoop+":F5");hangar.Setup.Write(plan,plan.Rows);Is(InCopy(hangar,scoop),"{NoDevice} ");
            // The pilot changed the action. Agreeing again keeps the slot, not agreeing loses it.
            hangar=Written();Body(hangar,Pair(scoop,none,Keyboard("Key_F9"))+Pair(heat)+Pair(vision));Other(hangar,("BAT",Key(heat,"Key_F7") with{Mode=PressMode.EveryFlip}));plan=hangar.Plan();Is(Gone(hangar,plan),scoop+":F5");var tick=plan.Rows.Single(x=>x.ActionId==scoop);Is(plan.KeptBy(hangar.Setup.Preview(plan,[]).Leaves[0]),tick);Is(Gone(hangar,plan,tick),"");
            hangar.Setup.Write(plan,plan.Rows);Is(InCopy(hangar,scoop),"Keyboard Key_F5");hangar.Setup.Undo(hangar.Setup.Last()!.Id);hangar.Setup.Write(hangar.Plan(),[]);Is(InCopy(hangar,scoop),"Keyboard Key_F9");
            // Quiet: the pilot's own preset has it now, on either side. So does a slot that only gets its device number.
            foreach(var own in new[]{Pair(scoop,Keyboard("Key_F5")),Pair(scoop,none,Keyboard("Key_F5"))}){hangar=Written();Body(hangar,own+Pair(heat)+Pair(vision));Other(hangar,("BAT",Key(heat,"Key_F7") with{Mode=PressMode.EveryFlip}));plan=hangar.Plan();Is(plan.Problem,SetupProblem.None);Is(Gone(hangar,plan),"");}
            hangar=new Hangar(Pair(scoop)+Pair(heat,Joystick(9)),("COWL",Joy(scoop)));hangar.Write();Body(hangar,Pair(scoop)+Pair(heat));plan=hangar.Plan();Is(plan.Problem,SetupProblem.None);Is(Gone(hangar,plan),"","the same button, now with its device");
            // Nothing is updated, or nothing can be.
            void Quiet(SetupProblem problem,string name="Panel"){plan=hangar.Plan(name);Is(hangar.Setup.Preview(plan,[]),new(){Problem=problem});}
            hangar=Written();Quiet(SetupProblem.NothingToDo);Other(hangar,("COWL",Key(scoop,"Key_F6")));Quiet(SetupProblem.None,"Second");hangar.Running=true;Quiet(SetupProblem.GameRunning);
        });
        test("Cockpit: a plan whose button sits on another vJoy device than the plan's is not written",()=>
        {
            WindowsOnly();var hangar=Simple();var all=hangar.Everything;var plan=hangar.Plan();var row=plan.Rows.First(x=>x.After.Main.IsVJoy&&x.State!=SetupState.Blocked);
            foreach(var bad in new[]{plan with{VJoyDevice=2},plan with{VJoyDevice=null},plan with{Rows=plan.Rows.Select(x=>x==row?x with{After=x.After with{DeviceIndex=2}}:x).ToArray()}})Is(hangar.Refused(()=>hangar.Setup.Write(bad,bad.Rows)),SetupProblem.ChangedSince);
            Is(hangar.Everything,all);hangar.Setup.Write(plan,plan.Rows);
        });
        test("Cockpit: the vJoy name comes from the preset, and disagreement stops the plan",()=>
        {
            WindowsOnly();SetupPlan With(string extra)=>new Hangar(Pair(scoop)+extra,("COWL",Joy(scoop))).Plan();
            var known=With(Pair(heat,Joystick(9,"1234BEAD")));True(!known.AssumedDevice);Is(known.Rows.Single().After,new BindingSlot("1234BEAD",null,"Joy_1",[]));
            Is(With(Pair(heat,Joystick(9),Joystick(8,"vJoy",1))).Problem,SetupProblem.NoVJoyIdentity);Is(With(Pair(heat,Joystick(9,"vJoy",2))).Problem,SetupProblem.NoVJoyIdentity,"another vJoy device");Is(With("<YawAxisRaw><Binding Device=\"vJoy\" DeviceIndex=\"2\" Key=\"Joy_XAxis\"/></YawAxisRaw>").Problem,SetupProblem.NoVJoyIdentity);
        });
        test("Cockpit: rows that cannot work are blocked, and a preset without a version is refused",()=>
        {
            WindowsOnly();var hangar=new Hangar(Pair(scoop)+Pair(vision,Keyboard("Key_F5"))+Pair(gear,Keyboard("Key_L")),("COWL",Key(scoop,"Key_F5")),("BAT",new(assist,PressMode.WhenNeeded,RouteKind.Keyboard,null)),("GEAR",Key(gear,"Key_L")));
            Is(Rows(hangar.Plan()),$"{assist}:Blocked {scoop}:Blocked {gear}:AlreadyThere");Is(hangar.Plan().Problem,SetupProblem.NothingToDo);
            hangar=Simple();File.Delete(hangar.At("Pilot.4.2.binds"));hangar.Put("Pilot.binds",Preset("Pilot",Pair(scoop),""));Is(hangar.Plan().Problem,SetupProblem.SourceNotVersioned);
        });
    }
}
