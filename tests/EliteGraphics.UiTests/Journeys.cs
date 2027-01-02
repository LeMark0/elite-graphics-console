using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using EliteGraphics.App;
using EliteGraphics.Core;

/// <summary>Pilot journeys over a generated library. Every name, value and run is synthetic.</summary>
internal sealed partial class Journeys
{
    public static readonly (string Name,Action<Journeys> Run)[] All=
    [
        ("steps",x=>x.GraphicsSteps()),("versions",x=>x.GraphicsVersions()),("removed",x=>x.RemovedPreset()),("panel-steps",x=>x.PanelSteps()),("panel-versions",x=>x.PanelVersions()),("hotas-steps",x=>x.SetupSteps()),("hotas-versions",x=>x.SetupVersions()),("step-keys",x=>x.StepKeys()),("history-live",x=>x.HistoryInFlight()),("second-window",x=>x.SecondWindow()),("unfinished",x=>x.UnfinishedWrite()),("not-read",x=>x.SectionNotRead()),("second-panel",x=>x.SecondPanelWindow()),("fork-first",x=>x.ForkBeforeRestore()),("damaged-preset",x=>x.DamagedVersion()),("delete-fails",x=>x.DeleteFails()),("x52-stick",x=>x.OldStickDrawn()),("press-axis",x=>x.PressAxis()),("press-releasing",x=>x.PressReleasing()),("planned",x=>x.Planned()),("plan-moves",x=>x.PlanMoves()),("lost-signal",x=>x.LostSignal()),("open-answers",x=>x.OpenAnswers()),("held-controls",x=>x.HeldControls()),("moving-ground",x=>x.MovingGround()),("same-slot",x=>x.SameSlot()),("open-meanwhile",x=>x.OpenMeanwhile()),("another-preset",x=>x.AnotherPreset()),("two-models",x=>x.TwoModels()),("other-controller",x=>x.OtherController()),("steps-stay",x=>x.StepsStay()),("plan-versions",x=>x.PlanVersions()),("pick-anywhere",x=>x.PickAnywhere()),("panel-frames",x=>x.PanelFrames()),("real-keys",x=>x.RealKeys()),("exact-copy",x=>x.ExactCopy()),
        ("orient",x=>x.Orient()),("draft",x=>x.KeepDraft()),("outside",x=>x.OutsideChange()),("evidence",x=>x.Evidence()),
        ("compare",x=>x.CompareAndApply()),("notes",x=>x.RunNotes()),("builtin",x=>x.BuiltInPreset()),("damaged",x=>x.DamagedDefinitions()),("first",x=>x.FirstLaunchBesideGame()),("measured",x=>x.MeasuredFiles()),("link",x=>x.RecordingLink()),("trouble",x=>x.Trouble()),("empty",x=>x.EmptyLibrary()),
        ("cockpit",x=>x.CockpitAssign()),("cockpit-drafts",x=>x.CockpitDrafts()),("cockpit-offline",x=>x.CockpitOffline()),("cockpit-setup",x=>x.CockpitSetup()),("cockpit-flight",x=>x.CockpitFlying()),("selector",x=>x.Selector()),("panel-map",x=>x.PanelMap()),("raised-parts",x=>x.RaisedParts()),("type",x=>x.TypeAndNames()),
        ("hotas-look",x=>x.HotasLook()),("hotas-assign",x=>x.HotasAssign()),("hotas-clash",x=>x.HotasClash()),("hotas-old-stick",x=>x.HotasOldStick()),("hotas-find",x=>x.HotasFind()),("hotas-pressing",x=>x.HotasPressing()),("hotas-write",x=>x.HotasWrite()),("hotas-back",x=>x.HotasBack()),("hotas-keyboard",x=>x.HotasKeyboard()),("unnumbered",x=>x.Unnumbered()),("hotas-places",x=>x.HotasPlaces()),("hotas-states",x=>x.HotasStates()),
        ("dash",x=>x.DashboardEmpty()),("dash-start",x=>x.DashboardStart()),("keep-stop",x=>x.KeepStop()),("two-vjoys",x=>x.TwoVJoys()),("ticks",x=>x.TicksDecide()),("setup-live",x=>x.SetupInFlight()),("dash-facts",x=>x.DashboardFacts()),("dash-flight",x=>x.DashboardFlight())
    ];
    static readonly byte[] Definitions=Encoding.UTF8.GetBytes("<GraphicsConfig>"+
        "<Environment>"+string.Concat(new[]{"Low","Medium","High","Ultra"}.Select((x,i)=>$"<{x}><LocalisationName>$QUALITY_{x.ToUpperInvariant()};</LocalisationName><Item><Feature>Planets</Feature><QualitySetting>{i}</QualitySetting></Item><Item><Feature>GalaxyBackground</Feature><QualitySetting>{i}</QualitySetting></Item></{x}>"))+"</Environment>"+
        string.Concat(new[]{"Planets","GalaxyBackground"}.Select(f=>$"<{f}><Low><TextureSize>512</TextureSize></Low><Medium><TextureSize>1024</TextureSize></Medium><High><TextureSize>2048</TextureSize></High><Ultra><TextureSize>4096</TextureSize></Ultra></{f}>"))+
        "<GalaxyMap><Low><LocalisationName>$QUALITY_LOW;</LocalisationName><StarInstanceCount>2000</StarInstanceCount></Low><High><LocalisationName>$QUALITY_HIGH;</LocalisationName><StarInstanceCount>8000</StarInstanceCount></High></GalaxyMap>"+
        string.Concat(new[]{"Terrain","Volumetrics","Bloom","Materials","FX"}.Select(f=>$"<{f}>"+string.Concat(new[]{"Low","Medium","High","Ultra"}.Select(x=>$"<{x}><LocalisationName>$QUALITY_{x.ToUpperInvariant()};</LocalisationName></{x}>"))+$"</{f}>"))+
        "<HBAO><Off><LocalisationName>$QUALITY_OFF;</LocalisationName></Off><Low><LocalisationName>$QUALITY_LOW;</LocalisationName></Low><High><LocalisationName>$QUALITY_HIGH;</LocalisationName></High></HBAO></GraphicsConfig>");

    readonly string root,game,graphics;readonly Action<bool,string> assert;
    readonly ProfileStore store;readonly BenchmarkStore benchmarks;
    readonly ProfileRevision balanced,quality,flat;
    MainWindow window=null!;bool running;

    public Journeys(string root,Action<bool,string> assert)
    {
        this.root=root;this.assert=assert;game=Path.Combine(root,"game");graphics=Path.Combine(root,"Frontier Developments","Elite Dangerous","Options","Graphics");
        Directory.CreateDirectory(game);Directory.CreateDirectory(graphics);
        File.WriteAllText(Path.Combine(game,"VersionInfo.txt"),"{\"Version\":\"4.0.0-test\"}");File.WriteAllBytes(Path.Combine(game,"GraphicsConfiguration.xml"),Definitions);
        store=new ProfileStore(root);benchmarks=new BenchmarkStore(root);
        store.Update(store.Fork("VR Balanced","VR",Files("0.9",1,1,3),Definitions,"4.0.0-test","Synthetic").Id,"VR",Files("1.0",1,2,3),Definitions,"4.0.0-test","Synthetic");
        balanced=store.Heads().Single();quality=store.Fork("VR Quality","VR",Files("1.2",4,3,3),Definitions,"4.0.0-test","Synthetic");flat=store.Fork("Flat Ultra","FLAT",Files("1.0",4,3,0),Definitions,"4.0.0-test","Synthetic");
        Write(store.Files(balanced.Id));
        JsonIO.Save(Path.Combine(root,"settings.json"),new LocalSettings{LastModule="Graphics",Paths=new AppPaths{Game=game,Graphics=graphics,Legacy=""}});
    }
    static FileSet Files(string hmd,int aa,int tier,int stereo)=>new()
    {
        ["Settings.xml"]=Encoding.UTF8.GetBytes($"<GraphicsOptions><PresetName>Custom</PresetName><StereoscopicMode>{stereo}</StereoscopicMode><FOV>56.2</FOV></GraphicsOptions>"),
        ["DisplaySettings.xml"]=Encoding.UTF8.GetBytes("<DisplayConfig><ScreenWidth>2560</ScreenWidth><ScreenHeight>1440</ScreenHeight><FullScreen>2</FullScreen><MaxFramesPerSecond>120</MaxFramesPerSecond><VSync>false</VSync><LimitFrameRate>false</LimitFrameRate></DisplayConfig>"),
        ["Custom.4.4.fxcfg"]=Encoding.UTF8.GetBytes($"<Root MajorVersion='4' MinorVersion='4'><EnvironmentQuality>{tier}</EnvironmentQuality><TerrainQuality>2</TerrainQuality><AOQuality>1</AOQuality><BloomQuality>2</BloomQuality><MaterialQuality>3</MaterialQuality><FXQuality>2</FXQuality><VolumetricsQuality>1</VolumetricsQuality><HMDRenderTargetMultiplier>{hmd}</HMDRenderTargetMultiplier><SSAAMultiplier>1</SSAAMultiplier><LODDistanceScale>0.7</LODDistanceScale><GpuSchedulerMultiplier>0.7</GpuSchedulerMultiplier><DirectionalShadowQuality>3</DirectionalShadowQuality><SpotShadowQuality>2</SpotShadowQuality><AAMode>{aa}</AAMode><UpscalingQuality>0</UpscalingQuality><TextureFilterQuality>4</TextureFilterQuality><GalaxyMapQuality>1</GalaxyMapQuality></Root>"),
        ["GraphicsConfigurationOverride.xml"]=Encoding.UTF8.GetBytes("<GraphicsConfig><GUIColour><Default><LocalisationName>Standard</LocalisationName><MatrixRed>0.4, 0.2, 1</MatrixRed></Default></GUIColour></GraphicsConfig>")
    };
    void Write(FileSet files){foreach(var (name,bytes) in files)File.WriteAllBytes(Path.Combine(graphics,name),bytes);}
    BenchmarkRun Run(ProfileRevision revision,string scenario,int day,double?[] memory,bool inGame=true,bool finished=true,FrameSummary? frames=null,string overlay="")
    {
        var started=new DateTimeOffset(2026,1,day,12,0,0,TimeSpan.Zero);
        var run=new BenchmarkRun{RevisionId=revision.Id,ProfileName=revision.DisplayName,Mode=revision.Mode,Scenario=scenario,GameBuild="4.0.0-test",ActualHashes=new(revision.Hashes),Started=started,Ended=finished?started.AddMinutes(2):null,GameRunningAtStart=inGame,Hardware="Synthetic GPU",TelemetryStatus="Complete · 1 Hz whole-GPU telemetry",Frames=frames,OverlayObservations=overlay};
        benchmarks.Save(run);
        File.WriteAllLines(Path.Combine(benchmarks.Folder(run.Id),"gpu.csv"),memory.Select((x,i)=>FormattableString.Invariant($"{i},{x},80,60,1900,220")).Prepend("seconds,gpu_memory_mib,gpu_utilisation_percent,gpu_temperature_c,gpu_clock_mhz,gpu_power_w"));
        return run;
    }
    void SeedRuns()
    {
        Run(balanced,"Orbital approach",10,[7200,7400,7600],overlay:"72 Hz steady, no spacewarp seen");Run(balanced,"Station approach",11,[8000,8200]);Run(balanced,"Orbital approach",12,[7300,7500,7710]);
        Run(quality,"orbital approach ",13,[9800,10100,10240],overlay:"Spacewarp on for the last minute");Run(quality,"Asteroid rings",13,[null,null]);
        Run(quality,"Station approach",14,[4000],inGame:false);
        Run(flat,"Orbital approach",15,[6400,6600],frames:new(9000,118.4,10.9,14.2,3,"Synthetic"));
    }

    object? Call(string name,params object?[] args)=>typeof(MainWindow).GetMethods(BindingFlags.Instance|BindingFlags.NonPublic).Single(x=>x.Name==name&&x.GetParameters().Length==args.Length).Invoke(window,args);
    T Get<T>(string name)=>(T)typeof(MainWindow).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!;
    string Shows(string name){var block=Get<TextBlock>(name);return new System.Windows.Documents.TextRange(block.ContentStart,block.ContentEnd).Text;}
    string Text(string name)=>Get<object>(name) is TextBlock block?block.Text:((System.Windows.Documents.Run)Get<object>(name)).Text;
    bool Shown(string name)=>Get<FrameworkElement>(name).IsVisible;
    void Open(){window=UiTests.Open(root,()=>running||cockpit?.Running==true,cockpit==null?null:_=>cockpit.Ports);window.Width=1440;window.Height=940;UiTests.Pump();}
    void Close()=>UiTests.Abandon(window);
    void Click(string name){Get<ButtonBase>(name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));UiTests.Pump();}
    void Nav(string name){Get<RadioButton>(name).IsChecked=true;Click(name);if(name=="CockpitNav"&&cockpit?.VJoyAnswering.IsSet!=false)Until(()=>Get<object?>("askedVJoy")==null);}
    void Select(string preset){var list=Get<ListBox>("ProfilesList");list.SelectedItem=list.Items.OfType<PresetRow>().Single(x=>x.Name==preset);UiTests.Pump();}
    PresetRow Preset(string name)=>Get<IReadOnlyList<PresetRow>>("presetRows").Single(x=>x.Name==name);
    PresetRow? Highlighted=>Get<ListBox>("ProfilesList").SelectedItem as PresetRow;
    TerminalSetting Setting(string name)=>Get<List<TerminalSetting>>("terminalRows").Single(x=>x.Entry.Setting==name);
    bool Edit(string name,string value){var row=Setting(name);row.Input=value;var done=(bool)Call("CommitInline",row)!;UiTests.Pump();return done;}
    void Refresh(){Call("RefreshLive");UiTests.Pump();}
    string GameFingerprint=>FileSet.Read(graphics).Fingerprint();
    void Shoot(string name)
    {
        // Two places on one screen never say opposite things about Elite.
        var words=UiTests.Visuals<TextBlock>(window).Where(x=>x.IsVisible).Select(x=>x.Text).ToArray();
        assert(!(Text("FlightGame")=="Elite is closed"&&words.Any(x=>x.Contains("Close Elite first")||x.StartsWith("Elite is running")))&&!(Text("FlightGame")=="Elite is running"&&words.Any(x=>x=="Not running")),name+": one answer on whether Elite runs");
        UiTests.Capture(window,Path.Combine(root,name+".png"),1440,940);Apart(name);UiTests.Capture(window,Path.Combine(root,name+"-small.png"),1120,760);Apart(name+"-small");
        window.Width=1440;window.Height=940;UiTests.Pump();
    }
    /// <summary>No words lie over other words.</summary>
    void Apart(string name)
    {
        var words=UiTests.Visuals<TextBlock>(window).Where(x=>x.IsVisible&&x.ActualWidth>1&&x.Opacity>0&&new System.Windows.Documents.TextRange(x.ContentStart,x.ContentEnd).Text.Trim().Length>0).Select(x=>(Text:new System.Windows.Documents.TextRange(x.ContentStart,x.ContentEnd).Text.Trim(),At:Seen(x))).Where(x=>!x.At.IsEmpty&&x.At is {Width:>2,Height:>4}).ToArray();
        var over=words.SelectMany((a,i)=>words.Skip(i+1).Where(b=>Rect.Intersect(a.At,b.At) is {IsEmpty:false,Width:>2,Height:>4}).Select(b=>$"“{a.Text}” over “{b.Text}”")).Distinct().ToArray();
        assert(over.Length==0,$"{name}: no words lie over others: {string.Join(", ",over.Take(5))}");
        // What a scroll viewer or another clip hides does not count.
        Rect Seen(FrameworkElement part)
        {
            var at=part.TransformToAncestor(window).TransformBounds(new Rect(part.RenderSize));
            for(DependencyObject? up=System.Windows.Media.VisualTreeHelper.GetParent(part);up is not(null or Window);up=System.Windows.Media.VisualTreeHelper.GetParent(up))if(up is ScrollViewer or ScrollContentPresenter||up is FrameworkElement{ClipToBounds:true}){var box=(FrameworkElement)up;at.Intersect(box.TransformToAncestor(window).TransformBounds(new Rect(box.RenderSize)));if(at.IsEmpty)return at;}
            return at;
        }
    }
    /// <summary>Queues one press in the next modal dialog, found by its button name.</summary>
    void Answer(string button,string? shot=null,Action<Window>? check=null)=>Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>
    {
        var dialog=Application.Current.Windows.OfType<Window>().Last(x=>x!=window&&x.IsVisible);check?.Invoke(dialog);
        if(shot!=null)UiTests.Capture(dialog,Path.Combine(root,shot+".png"),(int)dialog.ActualWidth,(int)dialog.ActualHeight);
        UiTests.Visuals<Button>(dialog).Single(x=>x.Name==button||x.Content as string==button).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        if(dialog.IsVisible&&UiTests.Visuals<Button>(dialog).Any(x=>(x.Name==button||x.Content as string==button)&&x.IsCancel))dialog.DialogResult=false;
    }));

    void Orient()
    {
        SeedRuns();var before=GameFingerprint;var saved=store.List().Select(x=>x.Id).ToArray();Open();
        assert(Shown("GraphicsModule")&&!Shown("PerformanceModule")&&Get<RadioButton>("GameFilesButton").IsChecked==true,"Launch opens Graphics on the game files");
        assert(Text("FlightName")=="VR Balanced"&&Text("FlightRevision").Trim()=="r002"&&Text("FlightGame")=="Elite is closed","Next flight names the preset whose files match");
        assert(Text("FlightSummary").Contains("VR  ·  HMD 1.0×  ·  FXAA  ·  Planets 2048 px"),"Next flight reads its values from the game files");
        assert(Text("LiveStatus").StartsWith("Same as VR Balanced r002.")&&Text("AppliedLabel")=="READ-ONLY","Game files view says which preset it equals");
        assert(!Shown("HeaderApplyButton")&&!Shown("PresetActions")&&Shown("EditCopyButton"),"Game files view offers a copy, not Apply or Save");
        assert(Get<DataGrid>("SettingsGrid").Items.OfType<TerminalSetting>().ToArray() is {Length:>20} rows&&rows.All(x=>!x.Editable)&&rows.Any(x=>x.Entry.Setting=="Planet texture size"&&x.Entry.DisplayValue=="2048 px"),"Every game value is listed and none can be edited");
        assert(Preset("VR Balanced").Applied=="Applied"&&Preset("VR Quality").Applied==""&&Highlighted==null,"Applied is separate from the highlight");
        Shoot("game-files");
        Select("VR Quality");
        assert(Highlighted?.Name=="VR Quality"&&Text("AppliedLabel")=="NOT APPLIED"&&Preset("VR Balanced").Applied=="Applied"&&Text("FlightName")=="VR Balanced","Opening a preset changes neither the game files nor the next flight");
        assert(Setting("HMD image quality") is {GameValue:"1.0×",GameDiffers:true}&&Setting("Terrain quality") is {GameDiffers:false},"Editor rows show the game value and mark differences");
        Shoot("preset");
        Get<TextBox>("SettingsSearch").Text="planet texture size";UiTests.Pump();Click("GameFilesButton");
        assert(Get<DataGrid>("SettingsGrid").Items.OfType<TerminalSetting>().Any(x=>x.Entry.Setting=="Planet texture size")&&Get<DataGrid>("SettingsGrid").Columns[1].Visibility==Visibility.Collapsed,"Search also works in the game files view");
        Get<TextBox>("SettingsSearch").Text="";
        window.Activate();Keyboard.Focus(Get<RadioButton>("GraphicsNav"));var order=new List<string>();
        for(var i=0;i<7;i++){order.Add(((FrameworkElement)Keyboard.FocusedElement).Name);((FrameworkElement)Keyboard.FocusedElement).MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));}
        assert(order.SequenceEqual(["GraphicsNav","CockpitNav","PerformanceNav","PathsButton","CheckButton","FlightStrip","GameFilesButton"]),"Tab order follows the screen: "+string.Join(", ",order));
        Keyboard.Focus(Get<Button>("FlightStrip"));Shoot("focus");
        Keyboard.Focus(Get<RadioButton>("FilterAll"));UiTests.Capture(window,Path.Combine(root,"focus-filter.png"),1440,940);var grid=Get<DataGrid>("SettingsGrid");grid.SelectedIndex=1;UiTests.Pump();Keyboard.Focus(UiTests.Visuals<DataGridCell>(grid).First(x=>x.DataContext==grid.SelectedItem));UiTests.Pump();
        assert(Keyboard.FocusedElement is DataGridCell,"The settings table takes keyboard focus");UiTests.Capture(window,Path.Combine(root,"focus-row.png"),1440,940);Keyboard.Focus(Get<TabItem>("ConfigureTab"));UiTests.Capture(window,Path.Combine(root,"focus-tab.png"),1440,940);
        Click("FlightStrip");assert(Shown("FlightDetails")&&!Shown("GraphicsModule")&&Get<ItemsControl>("DetailsSettings").Items.Count==6&&Get<ItemsControl>("DetailsRuns").Items.Count==2,"The dashboard keeps the settings and the runs of the next flight");
        InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(window)!,0,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent});UiTests.Pump();
        assert(!Shown("FlightDetails")&&Shown("GraphicsModule"),"Escape closes the dashboard");
        assert(GameFingerprint==before&&store.List().Select(x=>x.Id).SequenceEqual(saved),"Looking around writes no game file and no revision");
        store.Fork("VR Copy","VR",store.Files(balanced.Id),Definitions,"4.0.0-test","Synthetic");Call("RefreshLibrary",new object?[]{null});UiTests.Pump();
        assert(Preset("VR Copy").Applied=="Applied"&&Text("FlightNote").Contains("+1 with the same files"),"Two presets with the same files are both applied");
        Write(Files("0.9",1,1,3));Refresh();
        assert(Text("FlightRevision").Trim()=="r001"&&Text("FlightNote").Contains("older version")&&Preset("VR Balanced") is {Applied:"",Pending:"Newer save not applied"},"An older applied version is named as older");
        Write(Files("1.0",1,2,2));Refresh();assert(Text("FlightSummary").Contains("Headset mode 2"),"An unrecognised headset mode is not called VR");Close();
    }

    void KeepDraft()
    {
        SeedRuns();Open();Select("VR Quality");
        assert(Edit("HMD image quality","1.35")&&Preset("VR Quality").Pending=="Unsaved changes"&&Shown("UnsavedMark")&&Text("FlightUnsaved")=="1 unsaved not included","A draft is marked in the list, the module tab and the next flight");
        Shoot("unsaved");
        Nav("PerformanceNav");Nav("GraphicsNav");assert(Setting("HMD image quality").Entry.Value=="1.35"&&Highlighted?.Name=="VR Quality","Changing module keeps the draft");
        Click("GameFilesButton");assert(Text("ProfileTitle")=="Game files"&&Preset("VR Quality").Pending=="Unsaved changes","The game files can be read beside a draft");
        Select("VR Quality");assert(Setting("HMD image quality").Entry.Value=="1.35"&&Text("ProfileTitle")=="VR Quality *","Going back to the preset returns to the draft without a question");
        Nav("FilterFlat");
        assert(Get<ListBox>("ProfilesList").Items.Count==1&&Text("ProfileTitle")=="VR Quality *"&&Setting("HMD image quality").Entry.Value=="1.35","A filter never replaces the open editor");
        assert(Get<RadioButton>("FilterFlat").IsChecked==true&&Text("FilterNote")=="1 of 3 shown. VR Quality is still open.","The filter is visible and says the open preset is hidden");Shoot("filtered");
        Nav("FilterAll");assert(Highlighted?.Name=="VR Quality"&&Text("FilterNote")=="","Showing all presets restores the highlight");
        assert(!Edit("HMD image quality","fast"),"An invalid value is refused");
        Nav("PerformanceNav");Refresh();Nav("GraphicsNav");Click("GameFilesButton");
        assert(Text("ProfileTitle")=="Game files"&&Get<TextBox>("SettingsSearch").IsEnabled,"A pending edit does not lock the game files view");
        Get<TextBox>("SettingsSearch").Text="bloom";Select("VR Quality");
        assert(Setting("HMD image quality") is {Input:"fast",Error.Length:>0}&&Get<DataGrid>("SettingsGrid").Items.OfType<TerminalSetting>().Any(x=>x.Pending)&&Text("AppliedLabel")=="FINISH EDITING"&&!Get<Button>("HeaderApplyButton").IsEnabled,"An invalid edit survives every move, stays in sight and blocks Apply");Shoot("invalid");
        Get<TextBox>("SettingsSearch").Text="";var pending=Setting("HMD image quality");Get<DataGrid>("SettingsGrid").SelectedItem=pending;
        Write(Files("0.7",1,2,3));Refresh();assert(ReferenceEquals(Setting("HMD image quality"),pending)&&pending is {Input:"fast",Error.Length:>0,GameValue:"0.7×",GameDiffers:true}&&Text("DetailGame")=="0.7×","An outside change reaches the game column beside a pending edit");
        Directory.Move(graphics,graphics+"-away");Refresh();assert(pending.GameValue=="Unknown"&&Text("DetailGame")=="Unknown","Files that cannot be read turn the game value unknown beside a pending edit");
        Directory.Move(graphics+"-away",graphics);Write(store.Files(balanced.Id));Refresh();
        pending.Input=pending.Entry.Value;Call("RefreshDirty");assert(pending.Entry.Value=="1.35"&&pending.GameValue=="1.0×"&&Text("ProfileTitle")=="VR Quality *","Cancelling the edit keeps the draft and the current game value");
        Answer("KeepEditing",check:x=>assert(x.Title=="Unsaved changes","Leaving a draft asks first"));Select("Flat Ultra");
        assert(Highlighted?.Name=="VR Quality"&&Setting("HMD image quality").Entry.Value=="1.35","Keep editing returns to the same preset");
        Answer("DiscardAndContinue");Select("Flat Ultra");assert(Highlighted?.Name=="Flat Ultra"&&Preset("VR Quality").Pending=="","Discard opens the other preset and clears the mark");
        assert(store.List().Count==4&&GameFingerprint==store.Files(balanced.Id).Fingerprint(),"No revision and no game file was written");Close();
    }

    void OutsideChange()
    {
        SeedRuns();Open();Select("VR Balanced");Edit("HMD image quality","1.1");
        Answer("ConfirmChanges","apply-review-draft");Call("Apply_Click",window,new RoutedEventArgs());UiTests.Pump();
        assert(Text("AppliedLabel")=="APPLIED"&&Preset("VR Balanced") is {Applied:"",Pending:"Unsaved changes, applied"},"An applied draft is still marked unsaved");
        assert(Text("FlightNote").Contains("unsaved changes applied")&&Text("FlightUnsaved")==""&&Shown("OutcomeBar"),"Next flight says the unsaved values are the ones in the game");Shoot("applied");
        assert(Get<ItemsControl>("EvidenceList").Items.Count==0&&Text("EvidenceEmpty").StartsWith("No runs with these settings"),"Edited values inherit no runs from their preset");
        Answer("DiscardAndContinue");Select("VR Quality");Answer("ConfirmChanges");Call("Apply_Click",window,new RoutedEventArgs());UiTests.Pump();
        assert(JsonIO.Load<LocalSettings>(Path.Combine(root,"settings.json")).LastAppliedRevisionId==quality.Id&&Text("FlightName")=="VR Quality","A saved preset is remembered as the last applied one");
        Edit("Supersampling","1.1");Write(Files("0.8",1,2,3));Refresh();
        assert(Setting("Supersampling").Entry.Value=="1.1"&&Setting("HMD image quality").GameValue=="0.8×"&&Text("LiveStatus").Contains("changed outside the console"),"An outside change updates the game column and keeps the draft");
        Click("GameFilesButton");assert(Text("FlightName")=="No matching preset"&&Text("LiveStatus").Contains("after VR Quality r001 was applied")&&Shown("GameFilesActions")&&!Shown("OutcomeBar"),"The game files view says what changed and offers the last applied preset");assert(Text("StatusText").StartsWith("The game files changed"),"The status bar drops an apply message that is no longer true");Shoot("changed-outside");
        running=true;Refresh();
        assert(Text("FlightGame")=="Elite is running"&&!Get<Button>("EditCopyButton").IsEnabled&&!Get<Button>("ReviewLastButton").IsEnabled,"A running game blocks copying and applying");assert(Text("StatusText").StartsWith("Elite is running"),"The status bar follows the game");
        Select("VR Quality");assert(!Get<Button>("HeaderApplyButton").IsEnabled&&Text("LiveStatus").Contains("Close Elite to apply"),"Apply explains that Elite must be closed");Shoot("running");
        running=false;Refresh();Answer("DiscardAndContinue");
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>Answer("ConfirmChanges")));Click("ReviewLastButton");
        assert(GameFingerprint==store.Files(quality.Id).Fingerprint(),"Review last applied writes the saved revision, not the draft");
        Answer("Restore saved files");Call("Restore_Click",window,new RoutedEventArgs());UiTests.Pump();
        assert(GameFingerprint!=store.Files(quality.Id).Fingerprint()&&Text("OutcomeText").StartsWith("Previous files restored"),"Restore brings the outside version back");
        Directory.Move(graphics,graphics+"-away");Refresh();
        assert(Text("AppliedLabel")=="STATUS UNKNOWN"&&Text("FlightName")=="Game files could not be read"&&!Get<Button>("HeaderApplyButton").IsEnabled&&Setting("Bloom").GameValue=="Unknown","Unreadable files are unknown, not different");
        Directory.Move(graphics+"-away",graphics);Refresh();assert(Text("AppliedLabel")=="NOT APPLIED","Status returns when the files can be read again");Close();
    }

    void Evidence()
    {
        SeedRuns();Open();Select("VR Balanced");
        ScenarioEvidence[] Strip()=>Get<ItemsControl>("EvidenceList").Items.OfType<ScenarioEvidence>().ToArray();
        assert(Strip() is [{Scenario:"Orbital approach",Headline:"7,710 MiB",Unit:"peak GPU memory",Runs:2},{Scenario:"Station approach",Headline:"8,200 MiB"},{Scenario:"Asteroid rings",Headline:"Not run"}],"A VR preset shows its latest run per scenario and what was not run");
        assert(Text("EvidenceNote").Contains("Headset FPS not measured")&&Strip().All(x=>!x.Headline.Contains("FPS")),"VR evidence never shows FPS");
        Select("VR Quality");assert(Strip().Any(x=>x is {Scenario:"Asteroid rings",Headline:"No GPU samples"})&&Strip().Any(x=>x is {Headline:"Telemetry check",IsEvidence:false}),"Missing samples and a telemetry check are not figures");
        Select("Flat Ultra");assert(Strip()[0] is {Headline:"118.4 FPS",Unit:"average"}&&Strip()[0].Detail.Contains("P99 14.2 ms"),"Imported flat-screen frames show their average and P99");
        Select("VR Quality");UiTests.Visuals<Button>(Get<StackPanel>("EvidencePanel")).Single().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));UiTests.Pump();
        assert(Get<ComboBox>("TestedA").SelectedItem?.ToString()=="VR Balanced · r002"&&Get<ComboBox>("TestedB").SelectedItem?.ToString()=="VR Quality · r001","Compare runs sets the game files against the open preset");Nav("GraphicsNav");
        File.WriteAllText(Path.Combine(game,"VersionInfo.txt"),"{\"Version\":\"4.1.0-test\"}");Refresh();assert(Text("EvidenceNote").Contains("another game build"),"Runs from another game build say so");
        File.WriteAllText(Path.Combine(game,"VersionInfo.txt"),"{\"Version\":\"4.0.0-test\"}");Refresh();assert(!Text("EvidenceNote").Contains("another game build"),"The build note goes when the builds agree");
        var zero=Run(flat,"Idle",16,[0,0]);assert(((IReadOnlyList<ScenarioEvidence>)Call("EvidenceFor",flat.Hashes)!).Count==1&&RunEvidence.Scenarios([zero],x=>benchmarks.Samples(x.Id).Max(s=>s.MemoryMiB))[0].Headline=="0 MiB","A measured zero stays zero");
        var open=Run(quality,"Cut short",17,[9000],finished:false);assert(RunEvidence.Scenarios([open],_=>9000)[0] is {Headline:"Unfinished run",IsEvidence:false,Unit:""},"An unfinished run is not evidence");
        var legacy=new BenchmarkRun{RevisionId=balanced.Id,ProfileName="VR Balanced",Scenario="Old"};assert(RunEvidence.For([legacy],balanced.Hashes).Count==0,"A run without file hashes is not linked by name");
        var moved=new BenchmarkRun{RevisionId=balanced.Id,ProfileName="VR Balanced",ActualHashes=new(quality.Hashes)};assert(RunEvidence.For([moved],balanced.Hashes).Count==0&&RunEvidence.Tested([moved],store.List())[0].Revision?.Id==quality.Id,"File hashes outrank the recorded name");
        assert(Text("RecordTarget").Contains("linked to VR Balanced r002")&&Text("RecordTarget").Contains("VR Quality r001 is open in Graphics but is not in the game files"),"A new run is linked to the preset in the game files, whichever is open");
        var twin=store.Fork("VR Copy","VR",store.Files(balanced.Id),Definitions,"4.0.0-test","Synthetic");Call("RefreshLibrary",new object?[]{null});
assert(Text("RecordTarget").Contains("so the run counts there too"),"The other preset with the same files is named");
        Select("VR Copy");assert(Text("RecordTarget").Contains("linked to VR Copy r001")&&Text("RecordTarget").Contains("saved as VR Balanced r002"),"The open preset wins among presets with the same files");
        Nav("PerformanceNav");Get<TabControl>("PerformanceTabs").SelectedIndex=1;UiTests.Pump();Shoot("record-same-files");Get<TabControl>("PerformanceTabs").SelectedIndex=0;UiTests.Pump();assert(new[]{Text("TestedASame"),Text("TestedBSame")}.Any(x=>x.StartsWith("Same files as")),"Compare names presets with the same files");Nav("GraphicsNav");
        Write(Files("0.8",1,2,3));Refresh();assert(Text("RecordTarget").Contains("match no saved preset"),"Recording needs a saved preset in the game files");
        Nav("PerformanceNav");Get<TabControl>("PerformanceTabs").SelectedIndex=1;UiTests.Pump();assert(!Get<Button>("RecordButton").IsEnabled&&Shown("OpenGameFiles")&&Text("RecordingText")=="","Capture is off while nothing matches, with a way to the game files");Shoot("record-no-match");
        Get<TabControl>("PerformanceTabs").SelectedIndex=0;UiTests.Pump();assert(Text("RunsWarning").Contains("The game files match no tested settings"),"Compare says that its runs describe other settings");Get<TabControl>("PerformanceTabs").SelectedIndex=1;UiTests.Pump();
        Click("OpenGameFiles");assert(Text("ProfileTitle")=="Game files"&&Shown("GraphicsModule"),"Open game files goes there");Write(store.Files(balanced.Id));Refresh();assert(Get<Button>("RecordButton").IsEnabled&&!Shown("OpenGameFiles")&&Text("RecordingText")=="Ready.","Capture returns when the files match again");Close();
    }

    void CompareAndApply()
    {
        SeedRuns();Open();Select("VR Quality");Click("GameFilesButton");
        UiTests.Visuals<Button>(Get<StackPanel>("EvidencePanel")).Single().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));UiTests.Pump();
        RunPlace[] Places()=>Get<ItemsControl>("RunPlaces").Items.OfType<RunPlace>().ToArray();
        assert(Shown("PerformanceModule")&&Get<ComboBox>("TestedA").SelectedItem?.ToString()=="VR Balanced · r002"&&Text("TestedAState")=="Applied","Compare starts from the settings in the game files");
        var pick=Get<ComboBox>("TestedB");assert(pick.SelectedItem is TestedSettings{Mode:"VR"},"The second column prefers the same mode, although a flat run is newer");pick.SelectedItem=pick.Items.OfType<TestedSettings>().Single(x=>x.Revision?.Id==quality.Id);UiTests.Pump();
        assert(Places().Length==3&&Places()[0] is {Scenario:"Orbital approach",A.Headline:"7,710 MiB",B.Headline:"10,240 MiB"}&&Places().Single(x=>x.Scenario=="Asteroid rings").A.Headline=="Not run","Runs line up by scenario and gaps stay visible");
        assert(Places()[0].B!.Observation=="Your note: Spacewarp on for the last minute"&&Text("RunsCaption").Contains("not headset FPS")&&Places().All(x=>x.A.BarVisibility==Visibility.Collapsed),"Notes are quoted and VR load gets no FPS bar");
        assert(Get<ItemsControl>("TestedDifferences").Items.OfType<TestedDifference>().Any(x=>x is {Setting:"HMD image quality",A:"1.0×",B:"1.2×"})&&Text("NotRunText")=="","Differing settings come from the two saved revisions");
        Shoot("compare-runs");
        pick.SelectedItem=pick.Items.OfType<TestedSettings>().Single(x=>x.Mode=="FLAT");UiTests.Pump();
        assert(Text("RunsWarning").Contains("not comparable")&&Places()[0].B!.BarVisibility==Visibility.Visible,"VR against flat is called out");Shoot("compare-runs-mixed");
        pick.SelectedItem=pick.Items.OfType<TestedSettings>().Single(x=>x.Revision?.Id==quality.Id);UiTests.Pump();
        var before=GameFingerprint;Answer("Cancel","apply-review-runs",x=>
        {
            var grid=UiTests.Visuals<StackPanel>(x).Single(p=>p.Name=="RunReview").Children.OfType<Grid>().Single();
            string At(int row,int column){var block=grid.Children.OfType<TextBlock>().Single(c=>Grid.GetRow(c)==row&&Grid.GetColumn(c)==column);return new System.Windows.Documents.TextRange(block.ContentStart,block.ContentEnd).Text;}
            var rows=Enumerable.Range(1,grid.RowDefinitions.Count-1).ToDictionary(r=>At(r,0),r=>(At(r,1),At(r,2)));
            assert(At(0,1)=="CURRENT GAME"&&At(0,2)=="DISPLAYED VALUES"&&rows["Orbital approach"] is ("7,710 MiB  peak GPU memory","10,240 MiB  peak GPU memory")&&rows["Station approach"] is ("8,200 MiB  peak GPU memory","Telemetry check")&&rows["Asteroid rings"] is ("Not run","No GPU samples"),"The apply review puts each past run on its own side");
            var before=benchmarks.List().Count;Call("ToggleRecording");assert(benchmarks.List().Count==before&&Get<object?>("recorder")==null&&Text("StatusText").Contains("open dialog"),"A capture cannot start behind a review");
        });Click("ApplyB");
        assert(GameFingerprint==before&&Shown("GraphicsModule")&&Highlighted?.Name=="VR Quality","Cancelling the review writes nothing and shows the preset it opened");
        Edit("HMD image quality","1.25");UiTests.Visuals<Button>(Get<StackPanel>("EvidencePanel")).Single().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));UiTests.Pump();
        assert(Text("RunsWarning").Contains("VR Quality with unsaved changes has no runs yet"),"Compare says when the open values were never tested");Nav("GraphicsNav");Call("DiscardPreset_Click",window,new RoutedEventArgs());
        Get<TabControl>("PerformanceTabs").SelectedIndex=1;var recorded=Get<ListBox>("RunsList");recorded.SelectedItem=recorded.Items.OfType<BenchmarkRun>().First(x=>x.Mode=="FLAT");Click("RunCompareButton");
        assert(Get<ComboBox>("TestedB").SelectedItem is TestedSettings{Mode:"FLAT"}&&Text("RunsWarning").StartsWith("One side is VR"),"A run can be compared from Record");pick.SelectedItem=pick.Items.OfType<TestedSettings>().Single(x=>x.Revision?.Id==quality.Id);UiTests.Pump();
        Answer("ConfirmChanges");Click("ApplyB");assert(GameFingerprint==store.Files(quality.Id).Fingerprint()&&store.List().Count==4,"Review and apply writes the tested revision and saves nothing");
        Nav("PerformanceNav");Close();Open();assert(Shown("PerformanceModule")&&Get<RadioButton>("PerformanceNav").IsChecked==true,"The console reopens on the last module");
        Get<TabControl>("PerformanceTabs").SelectedIndex=1;UiTests.Pump();Shoot("record");Get<TabControl>("PerformanceTabs").SelectedIndex=2;UiTests.Pump();Shoot("checklist");Close();
        var saved=JsonIO.Load<LocalSettings>(Path.Combine(root,"settings.json"));saved.LastModule="Retired";JsonIO.Save(Path.Combine(root,"settings.json"),saved);Open();
        assert(Shown("FlightDetails"),"An unknown saved module opens the dashboard");Nav("GraphicsNav");Get<TabControl>("MainTabs").SelectedIndex=2;UiTests.Pump();Shoot("compare-presets");Close();
    }

    void RunNotes()
    {
        SeedRuns();Open();Nav("PerformanceNav");Get<TabControl>("PerformanceTabs").SelectedIndex=1;UiTests.Pump();
        var list=Get<ListBox>("RunsList");var visual=Get<TextBox>("VisualBox");list.SelectedIndex=0;var first=(BenchmarkRun)list.SelectedItem;visual.Text="Sharper rings";
        assert(Text("RunNotesStatus").StartsWith("Unsaved notes"),"Typed run notes are marked unsaved");
        list.SelectedIndex=1;UiTests.Pump();assert(visual.Text==""&&Text("RunNotesStatus")=="","Another run shows its own notes");
        Nav("GraphicsNav");Nav("PerformanceNav");list.SelectedIndex=0;UiTests.Pump();assert(visual.Text=="Sharper rings","Typed notes return with their run");
        Answer("KeepRunNotesOpen","run-notes");assert(!(bool)Call("ConfirmRunNotes")!,"Closing with unsaved notes asks first");
        using(new FileStream(Path.Combine(benchmarks.Folder(first.Id),"run.json"),FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            var refused=false;try{Call("SaveRunNotes",list.SelectedItem,new RunNotes("Dock","","","Sharper rings"));}catch(TargetInvocationException ex) when(ex.InnerException is IOException or UnauthorizedAccessException){refused=true;}
            assert(refused&&((BenchmarkRun)list.SelectedItem).VisualNotes=="","A failed write leaves the run as it is on disk");
            list.SelectedIndex=1;UiTests.Pump();list.SelectedIndex=0;UiTests.Pump();assert(visual.Text=="Sharper rings"&&Text("RunNotesStatus").StartsWith("Unsaved notes"),"Notes that could not be saved stay unsaved");
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{var dialog=window.OwnedWindows.OfType<Window>().Last();UiTests.Visuals<Button>(dialog).Single(x=>x.Name=="SaveRunNotes").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));assert(dialog.IsVisible&&UiTests.Visuals<TextBlock>(dialog).Single(x=>x.Name=="RunNotesError").Text.StartsWith("Could not save"),"Closing stays open when the notes cannot be saved");dialog.DialogResult=false;}));
            assert(!(bool)Call("ConfirmRunNotes")!,"A failed save cannot close the console");
        }
        Answer("SaveRunNotes");assert((bool)Call("ConfirmRunNotes")!&&benchmarks.List().Single(x=>x.Id==first.Id).VisualNotes=="Sharper rings","Notes can be saved while closing");Close();
    }

    void Trouble()
    {
        SeedRuns();var bad=Path.Combine(benchmarks.Root,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(bad);File.WriteAllText(Path.Combine(bad,"run.json"),"{");
        Open();Select("VR Balanced");assert(Text("EvidenceEmpty").StartsWith("Run history could not be read")&&Edit("HMD image quality","1.1"),"Damaged run history leaves Graphics working");
        Nav("PerformanceNav");assert(Text("RunsEmptyText").StartsWith("Run history could not be read"),"Performance names the failure instead of an empty history");Close();
        Directory.Delete(bad,true);
        var desired=store.Files(quality.Id);var service=new ApplyService(root,()=>false);
        try{service.Apply(graphics,desired,GameFingerprint,Definitions,Definitions,"4.0.0-test","4.0.0-test",n=>{if(n==1){File.WriteAllText(Path.Combine(graphics,"Settings.xml"),"<GraphicsOptions><PresetName>Custom</PresetName><Outside/></GraphicsOptions>");throw new IOException("Synthetic interruption");}});}catch(Exception ex) when(ex is IOException or InvalidOperationException){}
        Open();assert(Text("FlightNote").Contains("Interrupted apply"),"Next flight warns about an interrupted apply in every module");Nav("GraphicsNav");assert(Get<bool>("recoveryNeeded")&&Shown("OutcomeBar")&&Shown("OutcomeRestore"),"An interrupted apply stays visible with its recovery action");Shoot("interrupted");
        assert(Text("OutcomeText").Contains("interrupted. Restore the previous files"),"Recovery does not ask to close a closed game");running=true;Refresh();assert(Text("OutcomeText").Contains("Close Elite, then restore"),"Recovery asks to close a running game");Close();
    }

    void Wait(double seconds)
    {
        var frame=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(seconds)};timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);
    }
    void DamagedDefinitions()
    {
        SeedRuns();var path=Path.Combine(game,"GraphicsConfiguration.xml");File.WriteAllText(path,"<GraphicsConfig><Environment>");Open();
        assert(Text("ProfileTitle")=="Game files"&&Text("DirtyStatus").Contains("definitions file is damaged")&&Get<List<TerminalSetting>>("gameRows").Any(x=>x.Entry is {Setting:"HMD image quality",DisplayValue:"1.0×"})&&Text("FlightSummary").Contains("Planets Unavailable")==false,"Damaged definitions keep the saved values readable");
        Select("VR Quality");Edit("HMD image quality","1.1");Click("CheckButton");
        assert(Setting("HMD image quality") is {Entry.Value:"1.1",GameValue:"1.0×"}&&Setting("Planet texture size").GameValue is "Not in files" or "Unavailable"&&Text("AppliedLabel")=="NOT APPLIED","Checking again keeps the draft and marks resolved values as missing");
        running=true;Wait(3.6);assert(Text("FlightGame")=="Elite is running","The timer notices the game while definitions are damaged");
        var dialog=(Window)Call("CreateUnsavedDialog")!;dialog.Loaded+=(_,_)=>{running=false;Wait(3.6);dialog.DialogResult=false;};dialog.ShowDialog();
        assert(Text("FlightGame")=="Elite is closed"&&Setting("HMD image quality").Entry.Value=="1.1","The timer works behind a dialog and keeps the draft");
        File.WriteAllBytes(path,Definitions);Click("CheckButton");Click("GameFilesButton");
        assert(!Text("DirtyStatus").Contains("damaged")&&Text("FlightSummary").Contains("Planets 2048 px"),"A repaired definitions file is read again");
        using(new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
        {
            Click("CheckButton");
            assert(Text("DirtyStatus").Contains("could not be read")&&Text("FlightName")=="VR Balanced"&&Preset("VR Balanced").Applied=="Applied"&&Text("FlightSummary").Contains("HMD 1.0×")&&Text("FlightSummary").Contains("Planets Unknown"),"A locked definitions file hides neither the match nor the saved values");assert(Text("StatusText").Contains("definitions file could not be read"),"The status bar does not claim that the game files changed");
            assert(Get<ItemsControl>("EvidenceList").Items.OfType<ScenarioEvidence>().Any(x=>x.Headline=="7,710 MiB")&&Get<Button>("RecordButton").IsEnabled&&Text("RecordTarget").Contains("linked to VR Balanced r002"),"Runs and recording do not depend on the definitions file");Click("GameFilesButton");Shoot("definitions-unreadable");
        }
        Click("CheckButton");assert(!Text("DirtyStatus").Contains("definitions")&&Text("FlightSummary").Contains("Planets 2048 px"),"The next check after the lock is gone reads it again");
        var doubled=XmlIO.Read(Definitions);var tier=doubled.Root!.Element("Environment")!.Elements().ElementAt(2);tier.Add(new System.Xml.Linq.XElement(tier.Elements("Item").First()));File.WriteAllBytes(path,XmlIO.Write(doubled));Click("CheckButton");
        assert(Text("FlightSummary").Contains("Planets Unknown")&&Text("FlightName")=="VR Balanced","Conflicting definitions are unknown, and the match still stands");Close();
    }
    void FirstLaunchBesideGame()
    {
        Directory.Delete(store.Profiles,true);Directory.CreateDirectory(store.Profiles);running=true;Open();
        assert(Text("FlightGame")=="Elite is running"&&Text("ProfileTitle")=="Game files"&&store.List().Count==0&&Text("StatusText").StartsWith("Exit Elite normally"),"A first launch beside the running game starts and saves nothing");
        running=false;Wait(3.6);assert(Text("FlightGame")=="Elite is closed"&&store.List().Count==0,"The game check runs after that start");Close();Open();
        assert(store.List().Any(x=>x.Protected)&&Text("FlightName").Contains("Baseline"),"The next start with Elite closed captures the baseline");Close();
    }
    void RecordingLink()
    {
        // An unusable nvidia-smi beside the test program is found first, so no capture here touches real hardware.
        var stub=Path.Combine(AppContext.BaseDirectory,"nvidia-smi.exe");File.WriteAllText(stub,"not a program");
        try
        {
            SeedRuns();var twin=store.Fork("VR Copy","VR",store.Files(balanced.Id),Definitions,"4.0.0-test","Synthetic");
            var saved=JsonIO.Load<LocalSettings>(Path.Combine(root,"settings.json"));saved.LastAppliedRevisionId=balanced.Id;saved.LastModule="Performance";JsonIO.Save(Path.Combine(root,"settings.json"),saved);running=true;Open();
            BenchmarkRun Record(){Call("ToggleRecording");UiTests.Pump();var id=Get<GpuRecorder>("recorder").Run.Id;Call("ToggleRecording");UiTests.Pump();return benchmarks.List().Single(x=>x.Id==id);}
            assert(Get<ProfileRevision>("selected").Id==twin.Id&&Text("FlightName")=="VR Balanced"&&Text("RecordTarget").Contains("linked to VR Balanced r002")&&!Text("RecordTarget").Contains("is open in Graphics"),"A preset loaded behind the game files at start does not count as open");
            var first=Record();assert(first.RevisionId==balanced.Id&&RunEvidence.SameFiles(first.ActualHashes,balanced.Hashes)&&first.TelemetryStatus.Contains("unavailable"),"The first run after a restart is stored with the last applied preset");
            Write(Files("0.8",1,2,3));Refresh();assert(!Get<Button>("RecordButton").IsEnabled,"Nothing matches the changed files");
            Write(store.Files(balanced.Id));assert(Record().RevisionId==balanced.Id,"A capture resolves the files it has just read, not the last check");assert(Text("FlightName")=="VR Balanced","The screen follows the files a capture has read");
            Nav("GraphicsNav");Select("VR Copy");Nav("PerformanceNav");assert(Text("RecordTarget").Contains("linked to VR Copy r001")&&Text("RecordTarget").Contains("saved as VR Balanced r002")&&Record().RevisionId==twin.Id,"A preset the pilot opened wins the tie");
            Get<TabControl>("PerformanceTabs").SelectedIndex=1;UiTests.Pump();var list=Get<ListBox>("RunsList");var old=list.Items.OfType<BenchmarkRun>().First(x=>x.Scenario=="Station approach"&&x.GameRunningAtStart);list.SelectedItem=old;UiTests.Pump();
            Get<TextBox>("ScenarioBox").Text="New route";Get<TextBox>("OverlayBox").Text="Typed for the old run";
            var next=Record();assert(next.Scenario=="New route"&&next.OverlayObservations==""&&benchmarks.List().Single(x=>x.Id==old.Id).Scenario=="Station approach","The typed scenario starts the new run and leaves the old one as saved");
            list.SelectedItem=list.Items.OfType<BenchmarkRun>().Single(x=>x.Id==old.Id);UiTests.Pump();assert(Get<TextBox>("ScenarioBox").Text=="Station approach"&&Get<TextBox>("OverlayBox").Text=="Typed for the old run","Notes typed for the old run wait there unsaved");Close();
        }
        finally{File.Delete(stub);}
    }
    void MeasuredFiles()
    {
        var older=Run(flat,"Dock",1,[5000],frames:new(9000,90,12,16,0,"Synthetic"));Run(flat,"Dock",2,[5000],inGame:false,frames:new(9000,200,4,6,0,"Synthetic"));Run(flat,"Dock",3,[5000],finished:false,frames:new(9000,300,3,5,0,"Synthetic"));
        var evidence=RunEvidence.Scenarios(RunEvidence.For(benchmarks.List(),flat.Hashes),_=>5000);
        assert(evidence is [{Headline:"90 FPS",Runs:1}]&&evidence[0].Run!.Id==older.Id,"Imported frames do not make a telemetry check or an unfinished run count");
        assert(RunEvidence.Scenarios([benchmarks.List().Single(x=>!x.GameRunningAtStart)],_=>null)[0] is {Headline:"Telemetry check",AverageFps:null} check&&check.Detail.Contains("imported frames are in the run"),"The frames stay with their run");
        BenchmarkRun Odd(int day,string id,Dictionary<string,string> hashes){var run=new BenchmarkRun{RevisionId=id,ProfileName="Odd",Mode="VR",Scenario="Odd "+day,ActualHashes=hashes,Started=new DateTimeOffset(2026,2,day,12,0,0,TimeSpan.Zero),Ended=DateTimeOffset.UtcNow,GameRunningAtStart=true};benchmarks.Save(run);return run;}
        var bare=Odd(1,balanced.Id,[]);var crossed=Odd(2,balanced.Id,new(quality.Hashes));var lost=Odd(3,Guid.NewGuid().ToString("N"),new(){["Settings.xml"]="00"});var exact=Odd(4,quality.Id,new(quality.Hashes));
        Open();Nav("PerformanceNav");Get<TabControl>("PerformanceTabs").SelectedIndex=1;UiTests.Pump();
        bool Pick(BenchmarkRun run){var list=Get<ListBox>("RunsList");list.SelectedItem=list.Items.OfType<BenchmarkRun>().Single(x=>x.Id==run.Id);UiTests.Pump();return Get<Button>("RunPresetButton").IsEnabled;}
        assert(!Pick(bare)&&!Pick(lost),"A run without known files offers no preset");
        assert(Pick(crossed),"A run with known files offers its preset");Click("RunPresetButton");assert(Highlighted?.Name=="VR Quality","The files decide which preset opens, not the recorded ID");
        Edit("HMD image quality","1.3");Nav("PerformanceNav");Pick(exact);Answer("KeepEditing");Click("RunPresetButton");
        assert(Setting("HMD image quality").Entry.Value=="1.3","Keeping the draft keeps it");Nav("PerformanceNav");Answer("DiscardAndContinue");Click("RunPresetButton");
        assert(Shown("GraphicsModule")&&Text("ProfileTitle")=="VR Quality"&&((FileSet)Call("Edited")!).Fingerprint()==store.Files(quality.Id).Fingerprint(),"Open preset ends on the measured files, not on a draft of them");Close();
    }

    void BuiltInPreset()
    {
        var files=store.Files(balanced.Id);GraphicsModel.Set(files,"Settings.xml","PresetName","Ultra");Write(files);
        store.Save("VR Unusable","VR",files,Definitions,"4.0.0-test",protect:true);Open();
        assert(Text("ProfileTitle")=="Game files"&&Get<DataGrid>("SettingsGrid").Items.Count>5&&Text("DirtyStatus").Contains("built-in Ultra preset")&&Text("FlightName")=="VR Unusable"&&Text("StatusText").Contains("could not be opened"),"A built-in game preset can be read and does not block the start");Shoot("built-in");
        Select("VR Quality");Edit("HMD image quality","1.1");assert(Setting("HMD image quality").Entry.Value=="1.1"&&Text("AppliedLabel")=="NOT APPLIED","Other presets still open and edit");
        try{Call("LoadProfile",store.Heads().Single(x=>x.Name=="VR Unusable"),null,null);assert(false,"An uneditable revision must be refused");}catch(TargetInvocationException){}
        assert(Highlighted?.Name=="VR Quality"&&Setting("HMD image quality").Entry.Value=="1.1"&&!Get<bool>("loading"),"A refused revision leaves the open draft untouched");Close();
    }

    void EmptyLibrary()
    {
        foreach(var preset in store.Heads())store.Delete(preset.Id);Open();
        assert(Text("ProfileTitle")=="Game files"&&Text("FilterNote")=="No presets yet."&&Shown("EditCopyButton")&&!Shown("PresetActions"),"An empty library still shows the game files and a way forward");Shoot("empty");
        Call("LoadCurrentState");UiTests.Pump();assert(Text("ProfileTitle")=="Current game settings"&&Shown("WorkspaceButton")&&Get<RadioButton>("WorkspaceButton").IsChecked==true&&Shown("SaveCurrentButton"),"Edit a copy opens an unsaved workspace");
        Edit("HMD image quality","1.1");Click("GameFilesButton");Click("WorkspaceButton");assert(Setting("HMD image quality").Entry.Value=="1.1"&&Text("WorkspaceNote")=="Unsaved changes","The workspace keeps its edits beside the game files");Shoot("workspace");
        Nav("PerformanceNav");assert(Text("RunsEmptyText").StartsWith("No runs recorded yet")&&Shown("RunsEmpty")&&!Shown("RunsComparison"),"Performance explains an empty history");Shoot("runs-empty");Close();
    }
}
