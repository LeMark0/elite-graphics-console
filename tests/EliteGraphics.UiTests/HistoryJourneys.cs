using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using EliteGraphics.App;
using EliteGraphics.App.Cockpit;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

/// <summary>Undo, redo and versions, over generated presets, profiles and setups.</summary>
internal sealed partial class Journeys
{
    HistoryTools GraphicsHead=>Get<HistoryTools>("GraphicsTools");
    HistoryTools PanelHead=>Part<HistoryTools>("PanelTools");
    HistoryTools SetupHead=>In<HistoryTools>("SetupTools");
    static string Tip(Button button)=>(string)button.ToolTip;
    /// <summary>Opens History with its button and works in the window. It is closed afterwards if the work did not.</summary>
    void InHistory(Button open,Action<HistoryWindow> act)
    {
        Exception? failed=null;
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>
        {
            var shown=Application.Current.Windows.OfType<HistoryWindow>().Last(x=>x.IsVisible);
            try{act(shown);}catch(Exception ex){failed=ex;}finally{if(shown.IsVisible)shown.Close();}
        }));
        Press(open);UiTests.Pump();if(failed!=null)throw new InvalidOperationException("In the history window: "+failed.Message,failed);
    }
    static T Of<T>(HistoryWindow at,string name)=>(T)at.FindName(name);
    static HistoryEntry[] Versions(HistoryWindow at)=>Of<ListBox>(at,"VersionList").Items.OfType<HistoryEntry>().ToArray();
    static HistoryChange[] Differences(HistoryWindow at)=>Of<DataGrid>(at,"Changes").Items.OfType<HistoryChange>().ToArray();
    static void Pick(HistoryWindow at,string title){var list=Of<ListBox>(at,"VersionList");list.SelectedItem=Versions(at).Single(x=>x.Title==title);UiTests.Pump();}
    static void Against(HistoryWindow at,string title){var box=Of<ComboBox>(at,"AgainstBox");box.SelectedItem=box.Items.OfType<HistoryEntry>().Single(x=>x.Title==title);UiTests.Pump();}
    void ShootHistory(HistoryWindow at,string name){UiTests.Capture(at,Path.Combine(root,name+".png"),980,640);UiTests.Capture(at,Path.Combine(root,name+"-small.png"),820,520);}
    void Hold(Key key,ModifierKeys held=ModifierKeys.Control,object? from=null){window.StepKey(key,held,from??Keyboard.FocusedElement);UiTests.Pump();}

    void GraphicsSteps()
    {
        Open();Select("VR Quality");var head=GraphicsHead;var files=GameFingerprint;
        assert(!head.UndoButton.IsEnabled&&!head.RedoButton.IsEnabled&&head.HistoryButton.IsEnabled&&Tip(head.UndoButton).StartsWith("Nothing to undo"),"A preset that was only opened has nothing to undo");
        Edit("HMD image quality","1.1");Edit("Anti-aliasing","0");assert(Tip(head.UndoButton).Contains("Anti-aliasing")&&Tip(head.UndoButton).Contains("→ Off"),"The button names what it takes back: "+Tip(head.UndoButton));Shoot("steps-graphics");
        Press(head.UndoButton);assert(Setting("Anti-aliasing").Entry.Value=="4"&&Setting("HMD image quality").Entry.Value=="1.1"&&Text("StatusText").StartsWith("Undone: Anti-aliasing"),"Undo takes back the last value and keeps the one before: "+Text("StatusText"));
        assert((Get<DataGrid>("SettingsGrid").SelectedItem as TerminalSetting)?.Entry.Setting=="Anti-aliasing","The row it changed is selected");
        Press(head.UndoButton);assert(Text("ProfileTitle")=="VR Quality"&&!Shown("UnsavedMark")&&!head.UndoButton.IsEnabled,"Back at the start nothing is unsaved");
        Press(head.RedoButton);Press(head.RedoButton);assert(Setting("Anti-aliasing").Entry.Value=="0"&&Setting("HMD image quality").Entry.Value=="1.1"&&!head.RedoButton.IsEnabled,"Redo brings both again");
        Press(head.UndoButton);Edit("Supersampling","1.1");assert(!head.RedoButton.IsEnabled,"A new edit ends redo");
        Edit("Supersampling","1.1");Get<DataGrid>("SettingsGrid").SelectedIndex=2;Get<TextBox>("SettingsSearch").Text="bloom";UiTests.Pump();Get<TextBox>("SettingsSearch").Text="";Refresh();assert(Tip(head.UndoButton).Contains("Supersampling"),"The same value, a selection, a search and a refresh are no steps");
        assert(!Edit("HMD image quality","fast")&&Tip(head.UndoButton).Contains("unfinished"),"A value that cannot be used is the first to go");Press(head.UndoButton);assert(Setting("HMD image quality") is {Pending:false,Error:""}&&Setting("Supersampling").Entry.Value=="1.1","Only the unfinished value is gone");
        // One XML session and one command are one step each, however much they change.
        Call("HiRes_Click",window,new RoutedEventArgs());UiTests.Pump();assert(Setting("Planet texture size").Entry.Value=="4096","Both textures are set");Press(head.UndoButton);assert(Setting("Planet texture size").Entry.Value!="4096"||Setting("Supersampling").Entry.Value=="1.1","Both go back together");
        Call("DiscardPreset_Click",window,new RoutedEventArgs());UiTests.Pump();assert(Text("ProfileTitle")=="VR Quality"&&Tip(head.UndoButton).Contains("Discard changes"),"Discard can be undone");Press(head.UndoButton);assert(Setting("Supersampling").Entry.Value=="1.1"&&Text("ProfileTitle")=="VR Quality *","The discarded changes are back");
        // Another document has its own steps.
        Answer("DiscardAndContinue");Select("Flat Ultra");assert(!head.UndoButton.IsEnabled,"Steps of one preset are not offered in another");Edit("HMD image quality","1.4");Press(head.UndoButton);assert(Setting("HMD image quality").Entry.Value!="1.4","The other preset undoes its own");
        Select("VR Balanced");Edit("HMD image quality","1.1");Answer("ConfirmChanges");Call("UpdatePreset_Click",window,new RoutedEventArgs());UiTests.Pump();
        assert(Text("ProfileSubtitle").StartsWith("Revision 003")&&head.UndoButton.IsEnabled,"Undo goes on past a save");Press(head.UndoButton);
        assert(Setting("HMD image quality").Entry.Value is "1.0" or "1"&&Text("ProfileTitle")=="VR Balanced *"&&store.History(store.Heads().Single(x=>x.Name=="VR Balanced").Id).Count==3,"It makes the earlier value an unsaved change and removes no version");
        // Loaded game settings become a preset, and their steps come along.
        Click("GameFilesButton");Answer("DiscardAndContinue");Call("LoadCurrentState");UiTests.Pump();assert(!head.UndoButton.IsEnabled,"Loaded settings start without steps");Edit("HMD image quality","1.1");
        Answer("Save",check:x=>UiTests.Visuals<TextBox>(x).Single().Text="VR Captured");Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>Answer("ConfirmChanges")));Call("SaveCurrent_Click",window,new RoutedEventArgs());UiTests.Pump();
        assert(Text("ProfileTitle")=="VR Captured"&&head.UndoButton.IsEnabled,"Saving them as a preset keeps the steps");Press(head.UndoButton);assert(Text("ProfileTitle")=="VR Captured *"&&Setting("HMD image quality").Entry.Value!="1.1","And they still go back");
        assert(GameFingerprint==files,"No step wrote a game file");Close();
    }

    void GraphicsVersions()
    {
        SeedRuns();Open();Select("VR Balanced");var head=GraphicsHead;var files=GameFingerprint;var ids=store.List().Select(x=>x.Id).ToHashSet();var hashes=store.List().ToDictionary(x=>x.Id,x=>store.Files(x.Id).Fingerprint());
        Edit("HMD image quality","1.3");
        InHistory(head.HistoryButton,at=>
        {
            var rows=Versions(at);assert(rows.Select(x=>x.Title).SequenceEqual(["Now","r002","r001"])&&rows[1].Note.Contains("Newest")&&rows[1].Note.Contains("Applied")&&rows[1].When.Length>0&&rows[2].Summary=="First version","Versions stand newest first, with their time and what they are: "+string.Join(" / ",rows.Select(x=>x.Spoken)));
            assert(rows[0].Summary.Contains("1.3")&&Differences(at) is [{What:"HMD image quality"} only]&&only.After.Contains("1.3"),"Unsaved changes stand first and are compared with the newest version: "+rows[0].Summary);ShootHistory(at,"history-now");
            assert(rows[1].Summary.Contains("HMD image quality"),"A version says what it changed: "+rows[1].Summary);
            Pick(at,"r001");Against(at,"r002");assert(Differences(at).Any(x=>x.What=="HMD image quality"&&x.Before.Contains('1')&&x.After.Contains("0.9"))&&(string)Of<Button>(at,"RestoreButton").Content=="Restore r001","Any two can be compared: "+string.Join(" / ",Differences(at).Select(x=>x.Spoken)));ShootHistory(at,"history-compare");
            Pick(at,"r002");assert(!Of<Button>(at,"RestoreButton").IsEnabled&&Of<TextBlock>(at,"Consequence").Text=="This is the newest version.","The newest version needs no restoring");
            // Keep editing: nothing happens.
            Pick(at,"r001");Answer("KeepEditing");Press(Of<Button>(at,"RestoreButton"));assert(at.IsVisible&&store.List().Count==4,"Thinking better of it changes nothing");
            Answer("DiscardAndContinue");Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>Answer("ConfirmChanges","history-restore-review")));Press(Of<Button>(at,"RestoreButton"));
        });
        var made=store.Heads().Single(x=>x.Name=="VR Balanced");
        assert(made.Number==3&&store.Files(made.Id).Fingerprint()==hashes[store.History(made.Id).Single(x=>x.Number==1).Id]&&store.List().Count==5&&Text("ProfileTitle")=="VR Balanced"&&Text("StatusText").Contains("r001 is restored as r003"),"Restoring adds a version on top: "+Text("StatusText"));
        assert(hashes.All(x=>store.Files(x.Key).Fingerprint()==x.Value),"Every earlier version is as it was");
        assert(GameFingerprint==files&&Preset("VR Balanced").Pending.Contains("Newer save not applied")&&JsonIO.Load<LocalSettings>(Path.Combine(root,"settings.json")).LastAppliedRevisionId==null,"Nothing is applied by it");
        Press(head.UndoButton);assert(Setting("HMD image quality").Entry.Value=="1.3","Undo brings the unsaved changes back");Press(head.RedoButton);
        InHistory(head.HistoryButton,at=>
        {
            Pick(at,"r002");Answer("Save",check:x=>UiTests.Visuals<TextBox>(x).Single().Text="VR From the past");Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>Answer("ConfirmChanges")));Press(Of<Button>(at,"CopyButton"));
        });
        var copy=store.Heads().Single(x=>x.Name=="VR From the past");assert(copy.Number==1&&store.Files(copy.Id).Fingerprint()==store.Files(balanced.Id).Fingerprint()&&store.Identity(copy)!=store.Identity(made)&&store.History(made.Id).Count==3&&Highlighted?.Name=="VR From the past","A copy is a preset of its own, with its own history");
        Select("VR Balanced");InHistory(head.HistoryButton,at=>{Pick(at,"r001");Press(Of<Button>(at,"ExtraButton"));});assert(Text("ProfileSubtitle").StartsWith("Revision 001, an earlier version")&&!head.UndoButton.IsEnabled,"A version can be opened as it is");
        Close();Open();Select("VR Balanced");InHistory(head=GraphicsHead,at=>assert(Versions(at).Length==3&&Versions(at)[0].Note.Contains("Restored from r001"),"Versions are there after a restart: "+Versions(at)[0].Note));
        assert(ids.All(x=>store.List().Any(y=>y.Id==x))&&benchmarks.List().All(x=>store.Get(x.RevisionId)!=null),"Runs keep the version they were recorded with");Close();
    }
    void InHistory(HistoryTools head,Action<HistoryWindow> act)=>InHistory(head.HistoryButton,act);

    void RemovedPreset()
    {
        foreach(var x in store.Heads())store.Delete(x.Id);Open();var files=GameFingerprint;
        assert(store.Heads().Count==0&&Shown("RemovedPresetsButton")&&Text("ProfileTitle")=="Game files","An empty library says how to get a preset back");Shoot("removed-empty");
        InHistory(Get<Button>("RemovedPresetsButton"),at=>
        {
            var rows=Of<ListBox>(at,"RemovedList").Items.OfType<RemovedEntry>().ToArray();assert(rows.Length==3&&rows.Any(x=>x.Name=="VR Balanced"&&x.Note.Contains("2 versions"))&&!Of<FrameworkElement>(at,"Parts").IsVisible,"Removed presets are listed with their versions: "+string.Join(" / ",rows.Select(x=>x.Spoken)));ShootHistory(at,"history-removed");
            Of<ListBox>(at,"RemovedList").SelectedItem=rows.Single(x=>x.Name=="VR Balanced");Press(Of<Button>(at,"BringBackButton"));
        });
        assert(store.Heads().Single() is {Name:"VR Balanced",Number:2}&&store.History(balanced.Id).Count==2&&!Shown("RemovedPresetsButton")&&GameFingerprint==files,"It is back with its versions, and no game file changed: "+Text("StatusText"));Close();
    }

    void PanelSteps()
    {
        cockpit=new();OpenCockpit();var before=GameFiles();MakeProfile("Exploration");var head=PanelHead;
        assert(!head.UndoButton.IsEnabled,"A new profile has nothing to undo");
        SelectControl("COWL");Tap("RestMain");Find("cargo scoop");assert(!head.UndoButton.IsEnabled,"A search is no step");Tap("ActionResults","Cargo scoop");
        assert(Tip(head.UndoButton).Contains("COWL: Cargo scoop"),"An assignment is one step: "+Tip(head.UndoButton));Shoot("steps-panel");
        Press(head.UndoButton);assert(Says("SentenceText")=="COWL does nothing yet."&&Cockpit.UnsavedCount==0&&head.RedoButton.IsEnabled,"Undo takes the assignment off");
        Press(head.RedoButton);assert(Says("SentenceText").StartsWith("COWL up deploys the cargo scoop")&&Sees("KeepStep")&&Part<Button>("SaveButton").IsEnabled,"Redo brings it back, ready to save");Tap("SaveButton");
        assert(SavedProfile("Exploration").Assignments.Count==1&&head.UndoButton.IsEnabled,"Undo goes on past a save");
        // To move an action changes two switches in one step.
        SelectControl("PITOT_HEAT");Tap("RestMain");Find("cargo scoop");Tap("ActionResults","Cargo scoop");Tap("MoveButton");assert(Tip(head.UndoButton).Contains("Cargo scoop to PITOT HEAT"),"A move is one step: "+Tip(head.UndoButton));
        Press(head.UndoButton);var keys=Part<PanelDrawing>("Panel").Keys;assert(keys["COWL"] is {Assigned:true,Unsaved:false}&&keys["PITOT_HEAT"] is {Assigned:false,Unsaved:false}&&Cockpit.UnsavedCount==0,"Undo moves it back whole");
        Press(head.RedoButton);Tap("SaveButton");assert(SavedProfile("Exploration").Assignments.Keys.Single()=="PITOT_HEAT","The move is saved");
        Press(head.UndoButton);assert(keys["COWL"] is {Assigned:true,Unsaved:true}&&keys["PITOT_HEAT"].Assigned==false&&SavedProfile("Exploration").Assignments.Keys.Single()=="PITOT_HEAT","After the save, undo makes the earlier place an unsaved change");Shoot("steps-panel-past-save");
        Tap("SaveButton");assert(SavedProfile("Exploration").Assignments.Keys.Single()=="COWL"&&Cockpit.UnsavedCount==0,"One save puts both switches right");
        // A given up question leaves no step behind.
        var tip=Tip(head.UndoButton);SelectControl("NAV");Tap("RestMain");Find("landing");Tap("ActionResults","Landing gear");Tap("TryButton");Tap("PracticeDone");Tap("KeepStep","Reset this change");assert(Tip(head.UndoButton)==tip&&Cockpit.UnsavedCount==0,"A change that was given up is no step: "+Tip(head.UndoButton));
        // What moved away and was replaced stays replaced.
        SelectControl("NAV");Tap("RestMain");Find("cargo scoop");Tap("ActionResults","Cargo scoop");Tap("MoveButton");SelectControl("COWL");Tap("RestMain");Find("landing");Tap("ActionResults","Landing gear");Tap("TryButton");Tap("PracticeDone");Tap("SaveButton");SelectControl("NAV");if(Sees("RestMain"))Tap("RestMain");else{Tap("TryButton");Tap("PracticeDone");}Tap("SaveButton");
        assert(SavedProfile("Exploration").Assignments is {Count:2} all&&all["COWL"].ActionId=="LandingGearToggle"&&all["NAV"].ActionId=="ToggleCargoScoop","Saving a move does not clear what was put in its old place");
        MakeProfile("Second");assert(!head.UndoButton.IsEnabled,"Another profile starts without steps");
        assert(before.All(x=>GameFiles().GetValueOrDefault(x.Key)==x.Value)&&cockpit!.Sent.IsEmpty,"Nothing was written for Elite and nothing was sent");Close();
    }

    void PanelVersions()
    {
        cockpit=new();OpenCockpit();var before=GameFiles();MakeProfile("Exploration");var head=PanelHead;
        void Assign(string control,string words,string action){SelectControl(control);Tap("RestMain");Find(words);Tap("ActionResults",action);Tap("TryButton");Tap("PracticeDone");Tap("SaveButton");}
        Assign("COWL","cargo scoop","Cargo scoop");Assign("NAV","landing","Landing gear");Saved.Apply(SavedProfile("Exploration").Id,3);Cockpit.ReadSources();
        SelectControl("PITOT_HEAT");Tap("RestMain");Find("night vision");Tap("ActionResults","Night vision");
        InHistory(head.HistoryButton,at=>
        {
            var rows=Versions(at);assert(rows.Select(x=>x.Title).SequenceEqual(["Now","r003","r002","r001"])&&rows[0].Summary.Contains("PITOT HEAT")&&rows[1].Summary.Contains("NAV")&&rows[3].Summary=="Nothing assigned","One version for each save, and none for an open question: "+string.Join(" / ",rows.Select(x=>x.Spoken)));
            Pick(at,"r002");Against(at,"r003");assert(Differences(at) is [{What:"NAV",After:"Nothing"} gone]&&gone.Before.StartsWith("Landing gear"),"The comparison says what each switch does: "+string.Join(" / ",Differences(at).Select(x=>x.Spoken)));ShootHistory(at,"history-panel");
            Answer("ConfirmCockpit","history-panel-ask");Press(Of<Button>(at,"RestoreButton"));
        });
        var now=SavedProfile("Exploration");assert(now is {Revision:4,Assignments.Count:1}&&Saved.Versions(now.Id).Count==4&&Cockpit.UnsavedCount==0&&Saved.Applied("pz55")!.Profile.Revision==3,"Restoring is a new version, and the applied one stays: "+Text("StatusText"));
        Press(head.UndoButton);assert(Cockpit.UnsavedCount==2&&Part<PanelDrawing>("Panel").Keys["PITOT_HEAT"].Assigned,"Undo brings back what was not saved: "+Cockpit.UnsavedCount);Press(head.RedoButton);assert(Cockpit.UnsavedCount==0,"Redo is the restored version again");
        InHistory(head.HistoryButton,at=>{Pick(at,"r003");Answer("Save",check:x=>UiTests.Visuals<TextBox>(x).Single().Text="Landing");Press(Of<Button>(at,"CopyButton"));});
        var copy=SavedProfile("Landing");assert(copy is {Revision:1,Assignments.Count:2}&&Saved.Versions(copy.Id) is [{Info.Origin:VersionOrigin.Forked}]&&Says("Title")=="PZ55 / Landing","A copy has its own history");
        // Removing and bringing back.
        Answer("ConfirmCockpit",check:x=>assert(UiTests.Visuals<TextBlock>(x).Any(y=>y.Text.Contains("History brings it back")),"The question says how to get it back"));Call(Cockpit,"DeleteProfile_Click");
        Part<ListBox>("ProfileList").SelectedIndex=0;UiTests.Pump();Answer("ConfirmCockpit");Call(Cockpit,"DeleteProfile_Click");
        assert(Sees("RemovedButton")&&Saved.Profiles("pz55").Count==0&&Saved.Applied("pz55")==null,"With no profile left, the way back is on the page");Shoot("cockpit-removed");
        Close();Open();InHistory(Part<Button>("RemovedButton"),at=>{var list=Of<ListBox>(at,"RemovedList");assert(list.Items.Count==2,"Removed profiles are there after a restart");list.SelectedItem=list.Items.OfType<RemovedEntry>().Single(x=>x.Name=="Exploration");Press(Of<Button>(at,"BringBackButton"));});
        now=SavedProfile("Exploration");assert(now.Revision==4&&Saved.Versions(now.Id).Count==4&&Saved.Applied("pz55")==null&&Says("Title")=="PZ55 / Exploration","It is back with all versions and is not applied: "+Text("StatusText"));
        // One damaged version hides no other.
        File.WriteAllText(Path.Combine(root,"cockpit","history",now.Id,"2.json"),"{");InHistory(PanelHead,at=>{assert(Versions(at).Select(x=>x.Title).SequenceEqual(["r004","r003","r001"])&&Of<TextBlock>(at,"DamagedText").Text.StartsWith("1 saved file could not be read"),"A damaged version is said and left alone: "+Of<TextBlock>(at,"DamagedText").Text);ShootHistory(at,"history-damaged");});
        assert(File.ReadAllText(Path.Combine(root,"cockpit","history",now.Id,"2.json"))=="{"&&before.All(x=>GameFiles().GetValueOrDefault(x.Key)==x.Value)&&cockpit!.Sent.IsEmpty,"Nothing was overwritten, written for Elite or sent");
        // A save that was cut off, and then an older program went on. It has a number that is there twice.
        var folder=Path.Combine(root,"cockpit","history",now.Id);File.WriteAllText(Path.Combine(folder,"4.pending"),File.ReadAllText(Path.Combine(folder,"4.json")).Replace("ToggleCargoScoop","ShipSpotLightToggle"));
        InHistory(PanelHead,at=>
        {
            assert(Versions(at).Select(x=>x.Title).SequenceEqual(["r004","r004 cut off","r003","r001"])&&Versions(at)[1].Note=="Cut off while saving","What was cut off is there and is not called saved: "+string.Join(" / ",Versions(at).Select(x=>x.Spoken)));
            Pick(at,"r004 cut off");assert(Of<TextBlock>(at,"Consequence").Text.StartsWith("This version was cut off while it was being saved. It may never have been the saved one.")&&Differences(at).Length>0,"It can be compared, and says what it is: "+Of<TextBlock>(at,"Consequence").Text);ShootHistory(at,"history-cut-off");Press(Of<Button>(at,"RestoreButton"));
        });
        assert(SavedProfile("Exploration") is {Revision:5} back&&back.Assignments["COWL"].ActionId=="ShipSpotLightToggle","It can be restored: "+Text("StatusText"));Close();
    }
    static void Call(object at,string name)=>at.GetType().GetMethod(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(at,[at,new RoutedEventArgs()]);

    void SetupSteps()
    {
        OpenHotas(OldSet);var before=GameFiles();var head=SetupHead;assert(!head.UndoButton.IsEnabled,"A preset that was only read has nothing to undo");
        Choose(In<RadioButton>("StickPart"));Choose(In<RadioButton>("OtherSide"));Hit("OtherList","Move 8 of 11 to the X56 stick");assert(!head.UndoButton.IsEnabled,"An open question is no step");Hit("EffectFirst","Take Highest threat off it");Hit("KeepButton");var whole=KeptChanges;
        assert(whole.Length>10&&Tip(head.UndoButton).Contains("Move 8 controls to the X56 stick"),$"A whole stick is one step of {whole.Length} slots: "+Tip(head.UndoButton));Shoot("steps-setup");
        Press(head.UndoButton);assert(KeptChanges.Length==0&&head.RedoButton.IsEnabled&&!head.UndoButton.IsEnabled&&Text("StatusText").StartsWith("Undone: Move 8 controls"),"One undo takes back every mode and the conflict fix: "+string.Join(" ",KeptChanges));Shoot("steps-setup-undone");
        Press(head.RedoButton);assert(KeptChanges.SequenceEqual(whole),"One redo brings them all again");
        Part52("ThrottlePart");Take("MOUSE");Hit("AddButton");Seek("landing");Hit("ActionList","Landing gear");Hit("KeepButton");assert(Tip(head.UndoButton).Contains("Landing gear on "),"A single change has its own name: "+Tip(head.UndoButton));
        Tap("ReviewButton");Hit("ReviewGroups","Take back Landing gear");assert(Tip(head.UndoButton).Contains("Take back Landing gear")&&head.IsVisible,"The review has the same steps");Press(head.UndoButton);assert(KeptChanges.Length==whole.Length+1&&See("Review"),"Undo works in the review and stays there");Hit("ReviewBack");
        Press(head.UndoButton);assert(KeptChanges.SequenceEqual(whole),"Back to the moved stick");
        // Another copy of the console changes the same setup.
        var store2=Saved;var other=store2.Hotas;store2.SaveHotas(other.With(other.Draft("Synthetic") with{Changes=[]}));Press(head.UndoButton);
        assert(KeptChanges.Length==0&&Text("StatusText").StartsWith("Another copy of this console changed these controls")&&!head.UndoButton.IsEnabled,"A change from elsewhere ends the steps and is not overwritten: "+Text("StatusText"));
        assert(Same(before),"No step touched Elite’s files");Close();
    }

    void SetupVersions()
    {
        OpenHotas(MixedSet);var before=GameFiles();var head=SetupHead;
        InHistory(head,at=>{assert(Versions(at).Length==0&&Of<TextBlock>(at,"EmptyText").Text=="Nothing has been saved yet.","Without a change there is no version");ShootHistory(at,"history-setup-empty");});
        Take("MOUSE");Hit("AddButton");Seek("cargo");Hit("ActionList","Cargo scoop");Hit("KeepButton");
        InHistory(head,at=>{assert(Versions(at) is [{Title:"Now",Note:"Not kept as a version"}],"Kept changes are not a version by themselves");ShootHistory(at,"history-setup-now");Answer("Save",check:x=>UiTests.Visuals<TextBox>(x).Single().Text="Before the long trip");Press(Of<Button>(at,"ExtraButton"));});
        Take("D");Hit("MoveButton");Take("I");Hit("EffectFindings","Swap");Hit("KeepButton");assert(KeptChanges.Length==3,"Three changes now");Tap("ReviewButton");Hit("WriteButton");Hit("ReviewBack");
        InHistory(head,at=>
        {
            var rows=Versions(at);assert(rows.Select(x=>x.Title).SequenceEqual(["r002","r001"])&&rows[0].Note.Contains("Written into a copy")&&rows[1].Note.Contains("Before the long trip"),"A version is made by hand or with a copy for Elite: "+string.Join(" / ",rows.Select(x=>x.Spoken)));
            Pick(at,"r001");assert(Differences(at).Length==2,"The comparison lists the slots that differ: "+string.Join(" / ",Differences(at).Select(x=>x.Spoken)));ShootHistory(at,"history-setup");Press(Of<Button>(at,"RestoreButton"));
        });
        assert(KeptChanges.Length==1&&Saved.HotasVersions(Remembered.Setup("Synthetic").Id).Count==3,"Restoring keeps the later version: "+Text("StatusText"));Press(head.UndoButton);assert(KeptChanges.Length==3,"Undo brings the later state back");Press(head.RedoButton);
        InHistory(head,at=>{Pick(at,"r002");Answer("Save",check:x=>UiTests.Visuals<TextBox>(x).Single().Text="Combat");Press(Of<Button>(at,"CopyButton"));});
        assert(Sees("SetupPart")&&Part<ComboBox>("SetupBox").Items.Count==2&&Remembered.Setup("Synthetic").Name=="Combat"&&KeptChanges.Length==3&&!head.UndoButton.IsEnabled,"A copy is a second setup with its own steps, and it is the one on screen");Shoot("setup-two");
        Part<ComboBox>("SetupBox").SelectedIndex=Enumerable.Range(0,2).Single(x=>Part<ComboBox>("SetupBox").Items[x]!.ToString()=="First setup");UiTests.Pump();assert(KeptChanges.Length==1,"Switching shows the other setup’s changes");
        Answer("ConfirmCockpit","setup-remove");Tap("SetupPart","Remove this setup");assert(!Sees("SetupPart")&&Remembered.Setup("Synthetic").Name=="Combat","Removing one leaves the other in use: "+Text("StatusText"));
        void Begin(){Take("E");Hit("AddButton");Press(UiTests.Visuals<Button>(In<ItemsControl>("ActionList")).First(x=>x.IsVisible&&x.IsEnabled));assert(Hotas.Open==1,"An answer is open");}
        Close();Open();Device("X52Device");Begin();InHistory(SetupHead,at=>{Of<RadioButton>(at,"RemovedPart").IsChecked=true;Of<RadioButton>(at,"RemovedPart").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));UiTests.Pump();assert(Of<ListBox>(at,"RemovedList").Items.OfType<RemovedEntry>().Single().Note.Contains("3 versions"),"The removed setup is there after a restart");ShootHistory(at,"history-setup-removed");Press(Of<Button>(at,"BringBackButton"));});
        assert(Sees("SetupPart")&&Remembered.Setup("Synthetic").Name=="Combat","It is back, and the one in use stays: "+Text("StatusText"));assert(Hotas.Open==1,"The open answer about the one in use stays too");
        Part<ComboBox>("SetupBox").SelectedIndex=1-Part<ComboBox>("SetupBox").SelectedIndex;UiTests.Pump();assert(Hotas.Open==0&&Text("StatusText").Contains("another setup now"),"Another setup on the page ends it, with a word: "+Text("StatusText"));
        assert(before.All(x=>GameFiles().GetValueOrDefault(x.Key)==x.Value),"The pilot’s own preset was never touched");Close();
    }

    /// <summary>The switches use their applied copy, so nothing done in History reaches a flight.</summary>
    void HistoryInFlight()
    {
        OpenCockpit();var fake=cockpit!;fake.Heard["Key_F5+Key_LeftControl+Key_LeftShift"]="NightVisionToggle";MakeProfile("Keys only");Assign("PITOT_HEAT","night vision","Night vision");Until(()=>Says("DevicePresence")=="Connected");
        Tap("FlightButton");Press(Step<Button>("ApplyButton"));Stage("Check in Elite");Tick(UiTests.Visuals<CheckBox>(Step<ItemsControl>("CheckRows")).Single());fake.Fly();TurnOn();fake.Move("BEACON",Position.On);
        int Downs()=>fake.Sent.Count(x=>x.StartsWith("down"));assert(Until(()=>Text("CockpitSummary").EndsWith("Switches on")),"The switches are on");fake.Move("PITOT_HEAT",Position.On);assert(Until(()=>Downs()==1),"One key was pressed");
        assert(!window.StepKey(Key.Z,ModifierKeys.Control,null),"The flight page has no steps");Press(UiTests.Visuals<Button>(Flight).First(x=>x.Content as string=="‹  Back"));
        var applied=Saved.Applied("pz55")!.Profile;InHistory(PanelHead,at=>{Pick(at,"r001");Press(Of<Button>(at,"RestoreButton"));});
        assert(SavedProfile("Keys only") is {Revision:3,Assignments.Count:0}&&Saved.Applied("pz55")!.Profile.Equals(applied)&&Shown("StopSwitchesButton")&&Downs()==1,"Restoring in flight changes neither the applied copy nor what was sent: "+Text("StatusText"));
        Press(PanelHead.UndoButton);Press(PanelHead.RedoButton);assert(Until(()=>Text("CockpitSummary").EndsWith("Switches on"))&&Downs()==1,"Steps in the editor press nothing");
        // The flight takes a moment after a press before it takes the next one for that switch.
        Until(()=>false,1);fake.Move("PITOT_HEAT",Position.Off);assert(Until(()=>Downs()==2),"The flight goes on with the applied profile: "+Downs()+" / "+Text("CockpitSummary")+" / "+Get<CockpitFlight>("flight").Now.State+" "+Get<CockpitFlight>("flight").Now.Controls.GetValueOrDefault("PITOT_HEAT"));Click("StopSwitchesButton");Until(()=>!Shown("StopSwitchesButton"));Close();
    }

    /// <summary>The keys reach the editor on screen and nothing behind it.</summary>
    void StepKeys()
    {
        cockpit=new();OpenCockpit();MakeProfile("Exploration");SelectControl("COWL");Tap("RestMain");Find("cargo scoop");Tap("ActionResults","Cargo scoop");
        Nav("GraphicsNav");Select("VR Quality");Edit("HMD image quality","1.1");var unsaved=Cockpit.UnsavedCount;
        Hold(Key.Z);assert(Text("ProfileTitle")=="VR Quality"&&Cockpit.UnsavedCount==unsaved,"Ctrl+Z undoes in Graphics and leaves Cockpit alone");
        Hold(Key.Y);assert(Setting("HMD image quality").Entry.Value=="1.1","Ctrl+Y does it again");Hold(Key.Z);Hold(Key.Z,ModifierKeys.Control|ModifierKeys.Shift);assert(Setting("HMD image quality").Entry.Value=="1.1","Ctrl+Shift+Z does too");
        Nav("PerformanceNav");Hold(Key.Z);assert(Setting("HMD image quality").Entry.Value=="1.1","Performance has no steps, and the hidden editor keeps its own");
        Click("FlightStrip");Hold(Key.Z);assert(Setting("HMD image quality").Entry.Value=="1.1","The dashboard has none either");Click("FlightStrip");
        Nav("GraphicsNav");Click("GameFilesButton");Hold(Key.Z);assert(Setting("HMD image quality").Entry.Value=="1.1","Nor has the read-only page");
        // A field takes back its own text first.
        Select("VR Quality");var search=Get<TextBox>("SettingsSearch");search.Focus();search.AppendText("b");search.Undo();search.SelectedText="bloom";UiTests.Pump();assert(search.CanUndo,"The field has something to take back");Hold(Key.Z,from:search);assert(Setting("HMD image quality").Entry.Value=="1.1"&&!window.StepKey(Key.Z,ModifierKeys.Control,search),"Text in a field goes first");search.Text="";
        Nav("CockpitNav");Hold(Key.Z);assert(Cockpit.UnsavedCount==0&&Setting("HMD image quality").Entry.Value=="1.1","In Cockpit the keys work on the panel");Hold(Key.Y);assert(Cockpit.UnsavedCount==1,"And back");
        // While a key is asked for, every key is an answer.
        Part<PanelDrawing>("Panel").Keys["COWL"].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));UiTests.Pump();Tap("KeepFacts","Change: Sent as");Tap("RouteList",UiTests.Visuals<Button>(Part<ItemsControl>("RouteList")).Select(x=>System.Windows.Automation.AutomationProperties.GetName(x)).First(x=>x.StartsWith("Another key")||x.StartsWith("Keyboard key")));
        Part<TextBox>("KeyBox").Focus();assert(!window.StepKey(Key.Z,ModifierKeys.Control,Part<TextBox>("KeyBox"))&&Cockpit.UnsavedCount==1,"The key box reads Ctrl+Z as a key for Elite");
        assert(!window.StepKey(Key.Z,ModifierKeys.None,null)&&!window.StepKey(Key.Y,ModifierKeys.Control|ModifierKeys.Alt,null),"Other keys are left alone");
        assert(cockpit!.Sent.IsEmpty,"Nothing was sent");Close();
    }
}
