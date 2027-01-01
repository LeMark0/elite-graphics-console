using System.Text;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

static partial class CockpitTests
{
    const string none="""Device="{NoDevice}" Key="" """;
    static string Slot(string name,string attributes,params string[] modifiers)=>$"<{name} {attributes}>{string.Concat(modifiers.Select(x=>$"<Modifier {x}/>"))}</{name}>";
    static string Keyboard(string key)=>$"""Device="Keyboard" Key="{key}" """;
    static string Joystick(int button,string device="vJoy",int? index=null)=>$"""Device="{device}" {(index==null?"":$"DeviceIndex=\"{index}\"")} Key="Joy_{button}" """;
    static string Pair(string id,string primary=none,string secondary=none,string extra="")=>$"<{id}>{Slot("Primary",primary)}{Slot("Secondary",secondary)}{extra}</{id}>";
    static string Preset(string name,string body,string version="MajorVersion=\"4\" MinorVersion=\"2\"")=>$"<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Root PresetName=\"{name}\" {version}>{body}</Root>";

    sealed class Elite
    {
        public readonly string Bindings=Folder(),Game=Folder();
        public Elite Start(string text,string file="StartPreset.4.start"){File.WriteAllText(Path.Combine(Bindings,file),text);return this;}
        public Elite Own(string file,string text){File.WriteAllText(Path.Combine(Bindings,file),text);return this;}
        public Elite Stock(string file,string text){var folder=Path.Combine(Game,"ControlSchemes");Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,file),text);return this;}
        public BindingsSnapshot Read()=>new BindingsReader(Bindings,Game).Read();
    }
    static BindingsSnapshot Snapshot(params string[] pairs)
    {
        var read=new Elite().Start("Pilot\nPilot\nPilot\nPilot").Own("Pilot.4.2.binds",Preset("Pilot",string.Concat(pairs))).Read();
        Is(read.State,ReadState.Ready,read.Detail);return read;
    }
    static GameAction Find(BindingsSnapshot from,string id)=>from.Actions.Single(x=>x.Id==id);

    static void Bindings(Action<string,Action> test)
    {
        test("Cockpit: the ship line picks the preset and the newest version wins numerically",()=>
        {
            var elite=new Elite().Start("Common\r\nPilot\r\nRover\r\nBoots\r\n").Own("Pilot.4.2.binds",Preset("Pilot",Pair("OldOne")))
                .Own("Pilot.4.10.binds",Preset("Pilot",Pair("NewOne"),"MajorVersion=\"4\" MinorVersion=\"10\"")).Own("Common.4.2.binds",Preset("Common",Pair("WrongOne")));
            var read=elite.Read();
            Is(read.State,ReadState.Ready);Is(read.PresetName,"Pilot");Is(Path.GetFileName(read.File),"Pilot.4.10.binds");Is(read.Actions.Single().Id,"NewOne");True(read.Editable);True(read.OtherPresetsInUse);
            Is(elite.Read(),read);var plain=Snapshot(Pair("A"));Is(plain.Fingerprint,FileSet.Hash(File.ReadAllBytes(plain.File)));
            elite.Own("Pilot.4.10.binds",Preset("Pilot",Pair("NewOne",Keyboard("Key_A")),"MajorVersion=\"4\" MinorVersion=\"10\""));
            True(elite.Read().Fingerprint!=read.Fingerprint);
            True(!Snapshot().OtherPresetsInUse);
        });
        test("Cockpit: the older start file is used only when the newer one is absent",()=>
        {
            var elite=new Elite().Start("Old","StartPreset.start").Own("Old.binds",Preset("Old",Pair("A"),"")).Own("New.4.2.binds",Preset("New",Pair("B")));
            Is(elite.Read().PresetName,"Old");
            Is(elite.Start("New\nNew\nNew\nNew").Read().PresetName,"New");
            Is(elite.Start("").Read().State,ReadState.Unreadable);
            Is(elite.Start("One\nTwo").Read().State,ReadState.Ambiguous);
            Is(elite.Start("New\n\nNew\nNew").Read().State,ReadState.Ambiguous);
        });
        test("Cockpit: stock presets are readable and not editable",()=>
        {
            var elite=new Elite().Start("Stock").Stock("Stock.binds",Preset("Stock",Pair(scoop),""));
            var read=elite.Read();Is(read.State,ReadState.Ready);True(!read.Editable);
            Is(elite.Own("Stock.4.2.binds",Preset("Stock",Pair(scoop))).Read().State,ReadState.Ambiguous);
        });
        test("Cockpit: two equal versions and disagreeing names are ambiguous",()=>
        {
            var elite=new Elite().Start("Pilot").Own("Pilot.4.2.binds",Preset("Pilot",Pair("A"))).Own("Pilot.binds",Preset("Pilot",Pair("B")));
            var read=elite.Read();Is(read.State,ReadState.Ambiguous);Is(read.Detail,"Pilot.4.2.binds, Pilot.binds");Is(read.Actions.Count,0);Is(read.Fingerprint,"");
            Is(elite.Own("Pilot.binds",Preset("Pilot",Pair("B"),"MajorVersion=\"4\" MinorVersion=\"1\"")).Read().State,ReadState.Ready);
            Is(elite.Own("Backup.4.2.binds",Preset("Pilot",Pair("B"))).Read().State,ReadState.Ambiguous);
            Is(new Elite().Start("Pilot").Own("Pilot.4.2.binds",Preset("Other",Pair("A"))).Read().State,ReadState.Ambiguous);
            Is(new Elite().Start("Pilot").Own("Pilot.4.2.binds",Preset("Pilot",Pair("A"))).Own("Else.4.2.binds",Preset("Mismatch",Pair("A"))).Read().State,ReadState.Ready,"unrelated mismatch");
        });
        test("Cockpit: missing folders and files are Missing and never throw",()=>
        {
            var gone=Path.Combine(Folder(),"absent");
            Is(new BindingsReader("","").Read().State,ReadState.Missing);Is(new BindingsReader(gone,gone).Read().State,ReadState.Missing);Is(new BindingsReader("\0","\0").Read().State,ReadState.Missing);
            var read=new Elite().Start("Pilot").Read();Is(read.State,ReadState.Missing);Is(read.Detail,"Pilot");
        });
        test("Cockpit: damaged, oversized and DTD files are Unreadable and never throw",()=>
        {
            foreach(var text in new[]{"","<Root","<Other PresetName=\"Pilot\"/>","<Root/>","<!DOCTYPE Root [<!ENTITY x \"y\">]><Root PresetName=\"Pilot\">&x;</Root>",string.Concat(Enumerable.Repeat("<a>",200_000)),"<Root PresetName=\"Pilot\"><!--"+new string('x',4_000_001)+"--></Root>"})
            {
                var read=new Elite().Start("Pilot").Own("Pilot.4.2.binds",text).Read();
                Is(read.State,ReadState.Unreadable,text[..Math.Min(40,text.Length)]);Is(read.Detail,"Pilot.4.2.binds");
            }
            var elite=new Elite().Start("Pilot").Own("Pilot.4.2.binds",Preset("Pilot",Pair("A"))).Own("Pilot.4.1.binds","<broken").Own("Else.binds","<broken");
            Is(elite.Read().State,ReadState.Ready,"older and unrelated damage");
            Is(elite.Own("Pilot.4.3.binds","<broken").Read().State,ReadState.Unreadable,"newest damaged");
            Is(new Elite().Start(new string('x',4_000_001)).Read().State,ReadState.Unreadable);
        });
        test("Cockpit: any truncated or altered preset gives a state, and deep nesting is refused at once",()=>
        {
            var elite=new Elite().Start("Pilot");var whole=Encoding.UTF8.GetBytes(Preset("Pilot",Pair(scoop,Keyboard("Key_Home"),Joystick(3,"vJoy",1),"<ToggleOn Value=\"1\"/>")));var file=Path.Combine(elite.Bindings,"Pilot.4.2.binds");
            for(var i=0;i<whole.Length;i++)
            {
                File.WriteAllBytes(file,whole[..i]);Is(elite.Read().State,ReadState.Unreadable,"cut at "+i);
                foreach(byte value in new byte[]{0,(byte)'<',(byte)'"',0xFF}){var changed=whole.ToArray();changed[i]=value;File.WriteAllBytes(file,changed);var read=elite.Read();True(read.State==ReadState.Ready||read.Actions.Count==0);}
            }
            string Nested(int depth)=>Preset("Pilot",string.Concat(Enumerable.Repeat("<a>",depth))+string.Concat(Enumerable.Repeat("</a>",depth))+Pair(scoop));
            Is(elite.Own("Pilot.4.2.binds",Nested(200_000)).Read().State,ReadState.Unreadable);Is(elite.Own("Pilot.4.2.binds",Nested(20)).Read().Actions.Single().Id,scoop);
        });
        test("Cockpit: actions are every paired element, unknown IDs included, and nothing else",()=>
        {
            var read=Snapshot(Pair(scoop,Keyboard("Key_Home"),Joystick(3),"<ToggleOn Value=\"0\"/>"),Pair("SomeFutureThing"),Pair(assist,none,none,"<ToggleOn Value=\"1\"/>"),
                "<YawAxisRaw><Binding Device=\"vJoy\" Key=\"Joy_XAxis\"/><Inverted Value=\"0\"/></YawAxisRaw><MouseGUI Value=\"1\"/><MouseGUI Value=\"1\"/><Half><Primary Device=\"Keyboard\" Key=\"Key_A\"/></Half>");
            Is(string.Join(' ',read.Actions.Select(x=>x.Id)),$"{scoop} SomeFutureThing {assist}");
            var unknown=Find(read,"SomeFutureThing");Is(unknown.Title,"Some future thing");Is(unknown.Context,ActionContext.Other);True(unknown.InBindings&&unknown.State==null&&unknown.ToggleOn==null&&unknown.Primary!.IsEmpty&&unknown.Secondary!.IsEmpty);
            Is(Find(read,scoop).ToggleOn,false);Is(Find(read,assist).ToggleOn,true);
            True(read.Actions.All(x=>x.Id!=gear),"no stock ID is merged in");
            Is(new Elite().Start("Pilot").Own("Pilot.4.2.binds",Preset("Pilot",Pair(scoop)+Pair(scoop))).Read().State,ReadState.Ambiguous,"repeated action");
        });
        test("Cockpit: both slots keep device, index, modifiers and long press",()=>
        {
            var read=Snapshot($"<{scoop}>{Slot("Primary",Keyboard("Key_F5"),Keyboard("Key_LeftShift"),Keyboard("Key_LeftControl"))}{Slot("Secondary",Joystick(6,"vJoy",1),Joystick(2,"Stick"))}</{scoop}>",
                Pair(heat,"Device=\"Pad\" Key=\"Pad_X\" Hold=\"1\"","Device=\"Mouse\" Key=\"Mouse_1\""));
            var (first,second)=(Find(read,scoop).Primary!,Find(read,scoop).Secondary!);
            True(first.IsKeyboard);Is(first.Chord,new KeyChord("Key_F5",["Key_LeftControl","Key_LeftShift"]));Is(first.Label,"Ctrl+Shift+F5");True(first.JoystickButton==null);
            True(!second.IsKeyboard&&second.Chord==null);Is(second.DeviceIndex,1);Is(second.JoystickButton,6);Is(second.Modifiers.Single(),new BindingKey("Stick",null,"Joy_2"));Is(second.Label,"Stick Joy 2+vJoy Joy 6");
            var held=Find(read,heat).Primary!;True(held.Hold&&held.JoystickButton==null);Is(Find(read,heat).Secondary!.Label,"Mouse Mouse 1");
        });
        test("Cockpit: only the eight reported actions have a state, whatever ToggleOn says",()=>
        {
            var expected=new[]{gear,assist,"DeployHardpointToggle","ShipSpotLightToggle",scoop,"ToggleButtonUpInput","PlayerHUDModeToggle",vision};
            Is(string.Join(' ',ActionCatalogue.Offline.Where(x=>x.State!=null).Select(x=>x.Id).Order()),string.Join(' ',expected.Order()));
            Is(string.Join(' ',expected.Select(x=>ActionCatalogue.Describe(x).State!.Flag)),"2 5 6 8 9 10 27 28");
            True(expected.All(x=>ActionCatalogue.Describe(x) is{OnPhrase.Length:>0,OffPhrase.Length:>0}));
            True(Find(Snapshot(Pair("DisableRotationCorrectToggle",none,none,"<ToggleOn Value=\"1\"/>")),"DisableRotationCorrectToggle").State==null);
        });
        test("Cockpit: flight assist is on when its flag is clear, the others when set",()=>
        {
            var on=ActionCatalogue.Describe(assist).State!;True(on.IsOn(0));True(!on.IsOn(1L<<5));True(on.IsOn(~(1L<<5)&0xFFFFFFFF));
            foreach(var action in ActionCatalogue.Offline.Where(x=>x.State!=null&&x.Id!=assist)){var state=action.State!;True(state.IsOn(1L<<state.Flag),action.Id);True(!state.IsOn(0)&&!state.IsOn(~(1L<<state.Flag)&0xFFFFFFFF),action.Id);}
        });
        test("Cockpit: titles, contexts and phrases",()=>
        {
            foreach(var (id,title,context) in new[]{("GalaxyMapOpen","Galaxy map",ActionContext.Ship),("GalaxyMapOpen_Buggy","Galaxy map open buggy",ActionContext.Vehicle),("HumanoidSelectEMPGrenade","Humanoid select EMP grenade",ActionContext.OnFoot),
                ("UI_Up","UI up",ActionContext.General),("SetSpeedMinus100","Set speed minus 100",ActionContext.Ship),("HMDReset","HMD reset",ActionContext.General),("UpThrustButton_Landing","Up thrust button landing",ActionContext.Other),("_","_",ActionContext.Other)})
            {var action=ActionCatalogue.Describe(id);Is(action.Title,title);Is(action.Context,context,id);}
            Is(ActionCatalogue.Describe(scoop).OnPhrase,"deploys the cargo scoop");Is(ActionCatalogue.Describe(scoop).OffPhrase,"retracts it");Is(ActionCatalogue.Describe(scoop).State!.OnWord,"Deployed");
            True(ActionCatalogue.Offline.All(x=>!x.InBindings&&x.Context==ActionContext.Ship&&x.Primary==null&&x.Title.Length>0&&x.Aliases.Any(y=>y.Any(z=>z>='а'&&z<='я'))&&x.Aliases.Any(y=>y.Any(char.IsAsciiLetter))),"offline list");
        });
        test("Cockpit: search needs every word, in a title, alias or raw ID, ship first",()=>
        {
            var all=Snapshot(Pair("ToggleCargoScoop_Buggy"),Pair(scoop),Pair(vision),Pair("HumanoidToggleNightVisionButton"),Pair("EjectAllCargo")).Actions;
            string Ids(string text)=>string.Join(' ',ActionCatalogue.Search(all,text).Select(x=>x.Id));
            Is(Ids("SCOOP cargo"),scoop+" ToggleCargoScoop_Buggy");Is(Ids("ковш"),scoop);Is(Ids("КОВШ грузовой"),scoop);Is(Ids("nightvisiontoggle"),vision);Is(Ids("night"),vision+" HumanoidToggleNightVisionButton");
            Is(Ids("cargo zebra"),"");Is(ActionCatalogue.Search(all,"  ").Count,5);Is(ActionCatalogue.Search(ActionCatalogue.Offline,"полете").Single().Id,assist);
        });
    }
}
