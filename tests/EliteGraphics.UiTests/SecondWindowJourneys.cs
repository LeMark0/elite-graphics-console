using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Xml.Linq;
using EliteGraphics.App;
using EliteGraphics.App.Cockpit;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

/// <summary>What another copy of the console, a damaged file or a failed write does to an open window. A second store stands for the other copy.</summary>
internal sealed partial class Journeys
{
    void SecondWindow()
    {
        OpenHotas(MixedSet);var before=GameFiles();
        void Two(){Take("MOUSE");Hit("AddButton");Seek("cargo");Hit("ActionList","Cargo scoop");Hit("KeepButton");Take("MFD.FUNCTION");Hit("AddButton");Seek("heat sink");Hit("ActionList","Heat sink");Hit("KeepButton");}
        Two();assert(KeptChanges.Length==2,"Two changes are kept: "+string.Join(" ",KeptChanges));Tap("ReviewButton");
        // The other window takes one of them back. This one still shows both.
        void TakeScoopBack(){var other=Saved;var memory=other.Hotas;var draft=memory.Draft("Synthetic");other.SaveHotas(memory.With(draft with{Changes=draft.Changes.Where(x=>x.Id.ActionId!="ToggleCargoScoop").ToArray()}));}
        TakeScoopBack();Press(SetupHead.UndoButton);
        assert(Text("StatusText").StartsWith("Another copy of this console changed these controls")&&Reads("ReviewCount")=="1 change for Elite"&&See("Review"),"A refused step reads the review again: "+Reads("ReviewCount")+" / "+Text("StatusText"));
        Hit("WriteButton");var copy=XDocument.Parse(PresetFile("Synthetic Console")).Root!;assert(!copy.Element("ToggleCargoScoop")!.ToString().Contains("SaitekX52Pro")&&copy.Element("DeployHeatSink")!.Element("Secondary")!.ToString().Contains("SaitekX52Pro"),"The copy has what the review showed, and nothing else");
        Hit("UndoButton");Hit("ReviewBack");
        // The other window is faster than Write.
        Take("MOUSE");Hit("AddButton");Seek("cargo");Hit("ActionList","Cargo scoop");Hit("KeepButton");Tap("ReviewButton");TakeScoopBack();var was=GameFiles();Hit("WriteButton");
        assert(Same(was)&&Reads("ReviewCount")=="1 change for Elite"&&See("WriteButton"),"Nothing is written from an old review, and the new one is on screen: "+Text("StatusText"));
        // Another setup became the active one.
        var store2=Saved;var setup=store2.Hotas.Setup("Synthetic").Id;var kept=store2.KeepVersion(store2.Hotas,setup,"",VersionOrigin.Saved);store2.ForkVersion(kept,setup,1,"Other");Hit("WriteButton");
        assert(Same(was)&&Sees("SetupPart"),"A setup that is no longer the active one is not written either: "+Text("StatusText"));
        // A panel profile was applied meanwhile.
        var panel=Saved.Create("pz55","Other panel");Saved.Apply(panel.Id,1);Hit("WriteButton");assert(Same(was),"Nor is a plan that did not know the applied panel: "+Text("StatusText"));
        Hit("WriteButton");assert(!Same(was)&&before.All(x=>GameFiles().GetValueOrDefault(x.Key)==x.Value),"Looked at again, it is written");Close();

        // Two sticks of one kind, and the other window says that it is the second one. Nothing else changed.
        Directory.Delete(Path.Combine(root,"cockpit"),true);string On2(string action,int index)=>Bind(action,On("Primary",X56,"Joy_6",index));WriteHotas(KeyboardSet());OpenCockpit(bound:false);Device("X56Device");Give("TRIGGER","primary fire","Primary fire");
        WriteHotas(KeyboardSet(On2("LandingGearToggle",0)+On2("SystemMapOpen",1)));Reread();UiTests.Pump();Press(UiTests.Visuals<Button>(In<ItemsControl>("Cards")).First());Tap("ReviewButton");assert(In<Button>("WriteButton").IsEnabled,"The plan is for the first stick");
        var third=Saved;third.SaveHotas(third.Hotas with{Picked=new Dictionary<string,DeviceKey>{["x56-stick"]=new(X56,1)}});was=GameFiles();Hit("WriteButton");assert(Same(was)&&See("WriteButton"),"A review for the stick that is no longer meant is not written: "+Text("StatusText"));
        Hit("WriteButton");assert(PresetFile("Synthetic Console 2").Contains($"<Secondary Device=\"{X56}\" DeviceIndex=\"1\" Key=\"Joy_1\" />"),"Looked at again, it is written for the second one: "+Text("StatusText"));Close();
    }

    /// <summary>Runs in a second process, which kills itself in the middle of a write, as a power cut would.</summary>
    public static bool Killed(string[] args)
    {
        if(args is not["--killed",var data,var bindings,var game,var step])return false;
        var reader=new BindingsReader(bindings,game);var setup=new BindingsSetup(data,bindings,()=>false,()=>reader.Read(),x=>reader.ReadMap(x));
        typeof(BindingsSetup).GetProperty("AfterStep",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(setup,new Action<string>(at=>{if(at==step)System.Diagnostics.Process.GetCurrentProcess().Kill();}));
        var map=reader.ReadMap();setup.WriteMap(setup.PlanMap(map,MapEditor.Open(map,new CockpitStore(data).Hotas.Draft("Synthetic")),[],"Synthetic Console"));return true;
    }
    void UnfinishedWrite()
    {
        foreach(var step in new[]{"staged","moved"})
        {
            if(Directory.Exists(Path.Combine(root,"cockpit")))Directory.Delete(Path.Combine(root,"cockpit"),true);if(Directory.Exists(Path.Combine(Options,"Bindings")))Directory.Delete(Path.Combine(Options,"Bindings"),true);
            OpenHotas(MixedSet);Take("MOUSE");Hit("AddButton");Seek("cargo");Hit("ActionList","Cargo scoop");Hit("KeepButton");Close();
            var start=new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false,CreateNoWindow=true};foreach(var x in new[]{"--killed",root,Path.Combine(Options,"Bindings"),game,step})start.ArgumentList.Add(x);
            using(var child=System.Diagnostics.Process.Start(start)!){assert(child.WaitForExit(20000)&&child.ExitCode!=0,$"A write was cut off after it was {step}");}
            var left=GameFiles();assert(left.Count>3,"It left something in Elite’s folder: "+string.Join(", ",left.Keys.Select(Path.GetFileName)));
            Open();Nav("CockpitNav");Device("X52Device");var head=SetupHead;
            Take("D");Hit("MoveButton");Take("I");Hit("EffectFindings","Swap");Hit("KeepButton");assert(Same(left),$"Keeping a change leaves it alone, {step}");
            Press(head.UndoButton);Press(head.RedoButton);assert(Same(left),$"So do undo and redo, {step}");
            InHistory(head,at=>{Answer("Save",check:x=>UiTests.Visuals<TextBox>(x).Single().Text="One");Press(Of<Button>(at,"ExtraButton"));});Press(head.UndoButton);InHistory(head,at=>{Pick(at,"r001");Press(Of<Button>(at,"RestoreButton"));});assert(Same(left),$"Keeping and restoring a version, {step}");
            InHistory(head,at=>{Pick(at,"r001");Answer("Save",check:x=>UiTests.Visuals<TextBox>(x).Single().Text="Two");Press(Of<Button>(at,"CopyButton"));});Answer("ConfirmCockpit");Tap("SetupPart","Remove this setup");
            InHistory(head,at=>{var part=Of<RadioButton>(at,"RemovedPart");part.IsChecked=true;part.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));UiTests.Pump();Press(Of<Button>(at,"BringBackButton"));});assert(Same(left),$"Copying, removing and bringing back, {step}");
            Tap("ReviewButton");assert(Same(left),$"And looking at the review, {step}: "+Reads("WriteTitle"));
            Hit("WriteButton");assert(!Same(left)&&Reads("WriteTitle")=="Choose Synthetic Console in Elite"&&left.Where(x=>x.Key.EndsWith("Synthetic.4.2.binds")).All(x=>GameFiles()[x.Key]==x.Value),$"Only writing settles it, {step}: "+Reads("WriteTitle")+" / "+Reads("WriteWarning")+" / "+Text("StatusText"));Close();
        }
    }
    void SectionNotRead()
    {
        WriteHotas(MixedSet,start:"Gone\nSynthetic\nSynthetic\nSynthetic");OpenCockpit(bound:false);Device("X52Device");var before=GameFiles();
        assert(Says("PresetNote").Contains("Not readable: the preset for general."),"The page says which part is missing: "+Says("PresetNote"));
        Take("MOUSE");Hit("AddButton");Seek("cargo");Hit("ActionList","Cargo scoop");Hit("KeepButton");Tap("ReviewButton");
        assert(KeptChanges.Length==1&&!In<Button>("WriteButton").IsEnabled&&Reads("WriteWarning").Contains("preset for general cannot be read"),"A change can be kept and not written: "+Reads("WriteWarning"));Shoot("hotas-section-missing");
        WriteHotas(MixedSet,name:"Gone",start:"Gone\nSynthetic\nSynthetic\nSynthetic");Reread();UiTests.Pump();assert(In<Button>("WriteButton").IsEnabled,"Once it is there, the copy can be written: "+Reads("WriteWarning"));
        assert(before.All(x=>GameFiles()[x.Key]==x.Value),"Nothing else changed");Close();
    }

    void SecondPanelWindow()
    {
        cockpit=new();OpenCockpit();MakeProfile("Exploration");var head=PanelHead;Assign("COWL","cargo scoop","Cargo scoop");
        var other=Saved;var profile=SavedProfile("Exploration");other.Save(profile.Id,profile.Revision,new Dictionary<string,Assignment?>{["COWL"]=new("LandingGearToggle",PressMode.EveryFlip,RouteKind.Keyboard,new("Key_L",[]))});
        Press(head.UndoButton);assert(Cockpit.UnsavedCount==0&&!head.UndoButton.IsEnabled&&Says("SentenceText").Contains("Landing gear")&&SavedProfile("Exploration").Assignments["COWL"].ActionId=="LandingGearToggle","A step made for an older state is not replayed: "+Says("SentenceText")+" / "+Text("StatusText"));
        // Save comes first this time. It is refused, the answer stays unsaved, and the steps from before are gone with what they stood on.
        void Elsewhere(string action,string key){var store=Saved;var at=SavedProfile("Exploration");store.Save(at.Id,at.Revision,new Dictionary<string,Assignment?>{["PANEL"]=new(action,PressMode.EveryFlip,RouteKind.Keyboard,new(key,[]))});}
        SelectControl("PANEL");Tap("RestMain");Find("night vision");Tap("ActionResults","Night vision");assert(head.UndoButton.IsEnabled,"There is a step to take back");Elsewhere("ToggleCargoScoop","Key_K");Tap("SaveButton");
        assert(Text("StatusText").Contains("your change is still unsaved")&&Cockpit.UnsavedCount==1&&!head.UndoButton.IsEnabled&&!head.RedoButton.IsEnabled&&SavedProfile("Exploration").Assignments["PANEL"].ActionId=="ToggleCargoScoop","A late save keeps the answer and ends the steps: "+Text("StatusText")+" / "+Tip(head.UndoButton));
        Cockpit.Step(true);Cockpit.Step(false);assert(Says("SentenceText").Contains("night vision",StringComparison.OrdinalIgnoreCase)&&Cockpit.UnsavedCount==1,"The keys find nothing to replay either: "+Says("SentenceText"));
        Call(Cockpit,"Reset_Click");
        // The same number with other values, as after a library came back from a backup.
        SelectControl("BEACON");Tap("RestMain");Find("night vision");Tap("ActionResults","Night vision");var file=Path.Combine(root,"cockpit","profiles",profile.Id+".json");File.WriteAllText(file,File.ReadAllText(file).Replace("ToggleCargoScoop","ShipSpotLightToggle"));
        Press(head.UndoButton);assert(!head.UndoButton.IsEnabled&&SavedProfile("Exploration").Assignments["PANEL"].ActionId=="ShipSpotLightToggle"&&Text("StatusText").StartsWith("Another copy"),"The number alone does not prove what a step stands on: "+Text("StatusText"));
        Call(Cockpit,"Reset_Click");assert(Cockpit.UnsavedCount==0,"Given up");
        // To choose the first value again is an edit, not an undo.
        void Mode(string card){Tap("HowFacts","Change: Presses");Tap("ModeList",card);}
        SelectControl("NAV");Tap("RestMain");Find("cargo scoop");Tap("ActionResults","Cargo scoop");Mode("On every flip");Mode("Only when needed");
        assert(!head.RedoButton.IsEnabled&&Tip(head.UndoButton).Contains("only when needed"),"Going back by hand is a step of its own and ends redo: "+Tip(head.UndoButton));Press(head.UndoButton);assert(Says("SentenceText").Contains("Each flip"),"Undo goes to the value in between: "+Says("SentenceText"));Press(head.RedoButton);
        // A question on another switch stays where it was.
        Tap("SaveButton");SelectControl("STROBE");Tap("RestMain");Find("landing");Tap("ActionResults","Landing gear");Tap("MoveButton");Tap("HowFacts","Change: Presses");assert(Sees("WhenStep"),"STROBE waits in the middle of a question");
        SelectControl("TAXI");Tap("RestMain");Find("night vision");Tap("ActionResults","Night vision");Press(head.UndoButton);SelectControl("STROBE");assert(Sees("WhenStep"),"An undo on TAXI leaves the open question on STROBE alone");Close();
    }

    void ForkBeforeRestore()
    {
        Open();Select("VR Balanced");var first=store.History(balanced.Id).Single(x=>x.Number==1);store.Update(balanced.Id,"VR",Files("1.4",1,2,3),Definitions,"4.0.0-test","Synthetic");Call("RefreshLibrary",new object?[]{null});UiTests.Pump();Select("VR Balanced");
        InHistory(GraphicsHead,at=>{Pick(at,"r002");Press(Of<Button>(at,"ExtraButton"));});assert(Text("ProfileSubtitle").StartsWith("Revision 002, an earlier version"),"An earlier version is open");Edit("HMD image quality","1.7");
        InHistory(GraphicsHead,at=>
        {
            Pick(at,"r001");
            // The question on the way saves the draft as another preset, and only then the restore is reviewed.
            Answer("SaveAndContinue",check:x=>UiTests.Visuals<TextBox>(x).Single(y=>y.Name=="UnsavedPresetName").Text="VR Draft");
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>{Answer("ConfirmChanges");Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>Answer("ConfirmChanges")));}));
            Press(Of<Button>(at,"RestoreButton"));
        });
        var draft=store.Heads().Single(x=>x.Name=="VR Draft");var head=store.Heads().Single(x=>x.Name=="VR Balanced");
        assert(draft.Number==1&&GraphicsModel.Quality(store.Files(draft.Id),"HMDRenderTargetMultiplier")=="1.7"&&store.History(draft.Id).Count==1,"The draft is a preset of its own");
        assert(head.Number==4&&store.Files(head.Id).Fingerprint()==store.Files(first.Id).Fingerprint()&&Text("ProfileTitle")=="VR Balanced"&&Text("StatusText").Contains("r001 is restored as r004"),"The restore went to the preset whose history was open: "+Text("StatusText"));Close();
    }

    void DamagedVersion()
    {
        store.Update(balanced.Id,"VR",Files("1.4",1,2,3),Definitions,"4.0.0-test","Synthetic");var all=store.History(balanced.Id);string Folder(int number)=>Path.Combine(store.Profiles,all.Single(x=>x.Number==number).Id);
        // The newest one's neighbour has broken files.
        File.WriteAllText(Path.Combine(Folder(2),"Graphics","Settings.xml"),"<broken");Open();Select("VR Balanced");
        InHistory(GraphicsHead,at=>
        {
            var rows=Versions(at);assert(rows.Length==3&&rows[1].Summary.StartsWith("Damaged")&&rows[0].Summary=="The one before it is damaged."&&Differences(at).Length>0&&Of<ComboBox>(at,"AgainstBox").SelectedItem?.ToString()=="r001","Two whole versions are compared although one between them is damaged: "+string.Join(" / ",rows.Select(x=>x.Spoken)));ShootHistory(at,"history-damaged-preset");
            Pick(at,"r002");assert(!Of<Button>(at,"RestoreButton").IsEnabled&&!Of<Button>(at,"CopyButton").IsEnabled&&Of<TextBlock>(at,"Consequence").Text.Contains("damaged"),"The damaged one offers nothing");
            Pick(at,"r001");assert(Of<Button>(at,"RestoreButton").IsEnabled&&Of<Button>(at,"CopyButton").IsEnabled,"The others can be restored and copied");Answer("ConfirmChanges");Press(Of<Button>(at,"RestoreButton"));
        });
        assert(store.Heads().Single(x=>x.Name=="VR Balanced").Number==4&&File.ReadAllText(Path.Combine(Folder(2),"Graphics","Settings.xml"))=="<broken","Restoring works, and the damaged files are as they were");Close();
        // Broken metadata hides that one version only.
        File.WriteAllText(Path.Combine(Folder(1),"revision.json"),"{");Open();Select("VR Balanced");InHistory(GraphicsHead,at=>{assert(Versions(at).Select(x=>x.Title).SequenceEqual(["r004","r003","r002"])&&Of<TextBlock>(at,"DamagedText").Text.StartsWith("1 version in the library could not be read"),"It is named and the rest is listed: "+Of<TextBlock>(at,"DamagedText").Text);});
        assert(File.ReadAllText(Path.Combine(Folder(1),"revision.json"))=="{","It was not touched");Close();
    }

    void DeleteFails()
    {
        cockpit=new();OpenCockpit();MakeProfile("Exploration");Assign("COWL","cargo scoop","Cargo scoop");SelectControl("NAV");Tap("RestMain");Find("landing");Tap("ActionResults","Landing gear");
        var other=Saved.Create("pz55","Applied meanwhile");Saved.Apply(other.Id,1);var file=Path.Combine(root,"cockpit","profiles",SavedProfile("Exploration").Id+".json");
        using(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){Answer("ConfirmCockpit");Call(Cockpit,"DeleteProfile_Click");}
        assert(Saved.Profiles("pz55").Count==2&&Says("Title")=="PZ55 / Exploration"&&Cockpit.UnsavedCount==1&&Saved.Applied("pz55")!.Profile.Id==other.Id,"A removal that fails loses neither the unsaved change nor the applied profile: "+Text("StatusText"));Close();
    }

    void PressAxis()
    {
        cockpit=new();var pads=cockpit.Inputs;pads.Connected["x52pro-throttle"]=1;OpenHotas(MixedSet);bool Title(string text)=>Until(()=>Reads("PressTitle")==text,14);
        pads.Turn("Joy_ZAxis",0.1);Hit("PressButton");assert(Title("Press the control."),"It listens");pads.Turn("Joy_ZAxis",0.9);
        assert(Until(()=>Reads("PressText")=="It moved.")&&Reads("PressPreset").Contains("Throttle"),"An axis moves and is not pressed: "+Reads("PressTitle")+" / "+Reads("PressText")+" / "+Reads("PressPreset"));Shoot("press-axis");Close();
        // Two of them in the preset: what Windows saw is clear, what the preset says is not.
        cockpit=new();cockpit.Inputs.Connected["x52pro-throttle"]=1;WriteHotas(MixedSet.Replace("Device=\"SaitekX52Pro\" Key=\"Joy_7\"","Device=\"SaitekX52Pro\" DeviceIndex=\"1\" Key=\"Joy_7\""));Open();Nav("CockpitNav");Device("X52Device");
        Hit("PressButton");assert(Title("Press the control."),"It listens without knowing which one the preset means");cockpit.Inputs.Press("Joy_7");
        assert(Title("That is button D.")&&Reads("PressWindows")=="Button 7"&&Reads("PressPreset").StartsWith("Not known. This preset names more than one")&&!See("PressMain"),"The signal is named, and no binding is claimed for it: "+Reads("PressTitle")+" / "+Reads("PressPreset"));Shoot("press-which");Close();
    }

    void PressReleasing()
    {
        cockpit=new();var pads=cockpit.Inputs;pads.Connected["x52pro-throttle"]=1;pads.Connected["x56-stick"]=1;OpenHotas(MixedSet);bool Title(string text)=>Until(()=>Reads("PressTitle")==text,14);
        pads.Answering.Reset();
        try
        {
            Hit("PressButton");assert(Until(()=>pads.Opened==1,14),"The first controller is open, and its driver is silent");Hit("PressStop");Device("X56Device");Hit("PressButton");
            assert(Title("Still letting go.")&&pads.Opened==1,"No second controller while the first one is not let go: "+Reads("PressTitle"));Shoot("press-releasing");Hit("PressStop");assert(!See("PressStop"),"Stopping works at once");Hit("PressButton");assert(Title("Still letting go.")&&pads.Opened==1,"Asking again opens nothing either");
        }
        finally{pads.Answering.Set();}
        assert(Title("Press the control.")&&pads.Opened==2&&pads.Closed>=1,"It goes on by itself when the driver answers: "+Reads("PressTitle"));pads.Press("Joy_1");assert(Title("That is Trigger."),"And it listens: "+Reads("PressTitle"));Close();
    }

    [DllImport("user32.dll")] static extern bool GetKeyboardState(byte[] keys);[DllImport("user32.dll")] static extern bool SetKeyboardState(byte[] keys);
    /// <summary>A real key event through WPF's own routing, with the modifier set in this thread's key table only. Nothing is sent to Windows.</summary>
    void Combo(Key key,params byte[] held)
    {
        var was=new byte[256];GetKeyboardState(was);var now=(byte[])was.Clone();foreach(var x in held)now[x]=0x80;SetKeyboardState(now);
        try{foreach(var press in new[]{Keyboard.PreviewKeyDownEvent,Keyboard.KeyDownEvent}){var e=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(window)!,Environment.TickCount,key){RoutedEvent=press};InputManager.Current.ProcessInput(e);if(e.Handled)break;}}
        finally{SetKeyboardState(was);}
        UiTests.Pump();
    }
    void RealKeys()
    {
        const byte control=0x11,left=0xA2,shift=0x10,leftShift=0xA0;
        Open();Select("VR Quality");Edit("HMD image quality","1.1");window.Activate();Keyboard.Focus(Get<RadioButton>("GraphicsNav"));assert(Keyboard.FocusedElement!=null,"Something has the keyboard");
        Combo(Key.Z);assert(Setting("HMD image quality").Entry.Value=="1.1","A plain Z does nothing");
        Combo(Key.Z,control,left);assert(Setting("HMD image quality").Entry.Value=="1.2"&&Text("StatusText").StartsWith("Undone"),"Ctrl+Z reaches the editor through the window: "+Setting("HMD image quality").Entry.Value);
        Combo(Key.Y,control,left);assert(Setting("HMD image quality").Entry.Value=="1.1","Ctrl+Y as well");Combo(Key.Z,control,left);Combo(Key.Z,control,left,shift,leftShift);assert(Setting("HMD image quality").Entry.Value=="1.1","And Ctrl+Shift+Z");
        var search=Get<TextBox>("SettingsSearch");Keyboard.Focus(search);search.SelectedText="bloom";UiTests.Pump();assert(search.Text=="bloom"&&search.CanUndo,"A search was typed");
        Combo(Key.Z,control,left);assert(search.Text==""&&Setting("HMD image quality").Entry.Value=="1.1","The field takes its own text back first: "+search.Text);
        Close();
    }

    /// <summary>The whole copy against a text written by hand, so that a lost number, modifier or setting shows.</summary>
    void ExactCopy()
    {
        const string rest="<ToggleOn Value=\"1\" /><Future Kind=\"x\">kept</Future>";
        string Body(string scoop,string assist,string boost,string extra)=>$"<MouseXMode Value=\"\" /><ToggleCargoScoop>{scoop}{rest}</ToggleCargoScoop><ToggleFlightAssist>{assist}</ToggleFlightAssist><UseBoostJuice>{boost}</UseBoostJuice>{extra}";
        const string nothing="<Secondary Device=\"{NoDevice}\" Key=\"\" />",i="<Primary Device=\"SaitekX52Pro\" DeviceIndex=\"0\" Key=\"Joy_31\"><Modifier Device=\"Keyboard\" Key=\"Key_LeftShift\" /><Hold Value=\"1\" /></Primary>",d="<Primary Device=\"SaitekX52Pro\" DeviceIndex=\"0\" Key=\"Joy_7\" />",
            lever="<ThrottleAxis><Binding Device=\"SaitekX52Pro\" DeviceIndex=\"0\" Key=\"Joy_ZAxis\" /><Inverted Value=\"1\" /><Deadzone Value=\"0.03000000\" /></ThrottleAxis>";
        WriteHotas(Body("<Primary Device=\"Keyboard\" Key=\"Key_Home\" />"+nothing,i+nothing,d+nothing,lever));OpenCockpit(bound:false);Device("X52Device");
        Take("MOUSE");Hit("AddButton");Seek("cargo");Hit("ActionList","Cargo scoop");Hit("KeepButton");Take("I");Hit("MoveButton");Take("E");Hit("KeepButton");Press(SetupHead.UndoButton);assert(Remembered.Draft("Synthetic").Changes.Count==1,"One change is left");Press(SetupHead.RedoButton);assert(Remembered.Draft("Synthetic").Changes.Count==2,"Two slots change");
        Tap("ReviewButton");Hit("WriteButton");
        var hand="<Root PresetName=\"Synthetic Console\" MajorVersion=\"4\" MinorVersion=\"2\"><KeyboardLayout>en-US</KeyboardLayout>"+Body("<Primary Device=\"Keyboard\" Key=\"Key_Home\" /><Secondary Device=\"SaitekX52Pro\" DeviceIndex=\"0\" Key=\"Joy_16\" />","<Primary Device=\"SaitekX52Pro\" DeviceIndex=\"0\" Key=\"Joy_8\"><Modifier Device=\"Keyboard\" Key=\"Key_LeftShift\" /><Hold Value=\"1\" /></Primary>"+nothing,d+nothing,lever)+"</Root>";
        var made=XDocument.Parse(PresetFile("Synthetic Console")).Root!;assert(XNode.DeepEquals(XElement.Parse(hand),made),"Every slot, number, modifier and unknown part is where it belongs: "+made.ToString(SaveOptions.DisableFormatting));
        assert(!XNode.DeepEquals(XElement.Parse(hand.Replace("DeviceIndex=\"0\" Key=\"Joy_8\"","DeviceIndex=\"1\" Key=\"Joy_8\"")),made)&&!XNode.DeepEquals(XElement.Parse(hand.Replace("<Modifier Device=\"Keyboard\" Key=\"Key_LeftShift\" />","")),made),"The comparison sees a wrong number and a lost modifier");Close();
    }
}
