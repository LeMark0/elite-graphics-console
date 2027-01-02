using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using EliteGraphics.App;
using EliteGraphics.Core;
using EliteGraphics.Core.Cockpit;

internal static class UiTests
{
    [STAThread]
    static int Main(string[] only)
    {
        if(Journeys.Killed(only))return 0;
        var root=Path.Combine(Path.GetTempPath(),"egc-ui-"+Guid.NewGuid().ToString("N")[..8]);Directory.CreateDirectory(root);
        var game=Path.Combine(root,"game");var graphics=Path.Combine(root,"Frontier Developments","Elite Dangerous","Options","Graphics");Directory.CreateDirectory(game);Directory.CreateDirectory(graphics);
        File.WriteAllText(Path.Combine(game,"VersionInfo.txt"),"{\"Version\":\"test\"}");
        var defs=Encoding.UTF8.GetBytes("<GraphicsConfig><Environment><Low><LocalisationName>L</LocalisationName><Item><Feature>Planets</Feature><QualitySetting>0</QualitySetting></Item><Item><Feature>GalaxyBackground</Feature><QualitySetting>0</QualitySetting></Item></Low></Environment><Planets><Low><TextureSize>1024</TextureSize></Low></Planets><GalaxyBackground><Low><TextureSize>1024</TextureSize></Low></GalaxyBackground><Terrain><Low><LocalisationName>L</LocalisationName></Low></Terrain><HBAO><Off><LocalisationName>O</LocalisationName></Off></HBAO><Volumetrics><Low><LocalisationName>L</LocalisationName></Low></Volumetrics></GraphicsConfig>");
        var starDefs=XmlIO.Read(defs);starDefs.Root!.Add(System.Xml.Linq.XElement.Parse("<GalaxyMap><Low><LocalisationName>$QUALITY_LOW;</LocalisationName><StarInstanceCount>2000</StarInstanceCount></Low></GalaxyMap>"));defs=XmlIO.Write(starDefs);
        File.WriteAllBytes(Path.Combine(game,"GraphicsConfiguration.xml"),defs);
        var files=new FileSet{
            ["Settings.xml"]=Encoding.UTF8.GetBytes("<GraphicsOptions><PresetName>Custom</PresetName><StereoscopicMode>3</StereoscopicMode></GraphicsOptions>"),
            ["DisplaySettings.xml"]=Encoding.UTF8.GetBytes("<DisplayConfig><ScreenWidth>1920</ScreenWidth><ScreenHeight>1080</ScreenHeight><MaxFramesPerSecond>60</MaxFramesPerSecond><VSync>false</VSync><LimitFrameRate>false</LimitFrameRate></DisplayConfig>"),
            ["Custom.4.4.fxcfg"]=Encoding.UTF8.GetBytes("<Root MajorVersion='4' MinorVersion='4'><EnvironmentQuality>0</EnvironmentQuality><TerrainQuality>0</TerrainQuality><AOQuality>0</AOQuality><VolumetricsQuality>0</VolumetricsQuality><HMDRenderTargetMultiplier>1</HMDRenderTargetMultiplier><SSAAMultiplier>1</SSAAMultiplier><LODDistanceScale>0.7</LODDistanceScale><GpuSchedulerMultiplier>0.7</GpuSchedulerMultiplier><DirectionalShadowQuality>3</DirectionalShadowQuality><SpotShadowQuality>2</SpotShadowQuality><AAMode>1</AAMode><NewUnknown>keep</NewUnknown></Root>"),
            ["GraphicsConfigurationOverride.xml"]=Encoding.UTF8.GetBytes("<GraphicsConfig><GUIColour><Default><MatrixRed>0.4, 0.2, 1</MatrixRed></Default></GUIColour></GraphicsConfig>")};
        GraphicsModel.Set(files,"Custom.4.4.fxcfg","UpscalingQuality","1");
        GraphicsModel.Set(files,"Custom.4.4.fxcfg","GalaxyMapQuality","0");
        var overrideXml=XmlIO.Read(files["GraphicsConfigurationOverride.xml"]);
        overrideXml.Root!.Element("GUIColour")!.Element("Default")!.Add(new System.Xml.Linq.XElement("LocalisationName","$QUALITY_ULTRA$"));
        files["GraphicsConfigurationOverride.xml"]=XmlIO.Write(overrideXml);
        foreach(var(file,bytes)in files)File.WriteAllBytes(Path.Combine(graphics,file),bytes);
        JsonIO.Save(Path.Combine(root,"settings.json"),new LocalSettings{LastModule="Graphics",Paths=new AppPaths{Game=game,Graphics=graphics,Legacy=""}});
        var store=new ProfileStore(root);var original=store.Fork("VR FXAA + 4096","VR",files,defs,"test","UI fixture");
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};app.Resources=new ResourceDictionary{Source=new Uri("/EliteGraphicsConsole;component/TerminalTheme.xaml",UriKind.Relative)};
        MainWindow? window=null;int failures=0,passes=0;
        void Assert(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);passes++;}
        try
        {
            window=Open(root,()=>false);
            object? Call(string name,params object?[] args)=>typeof(MainWindow).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(window,args);
            T Field<T>(string name)=>(T)typeof(MainWindow).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!;
            // The build says which version this is, apart from the program, so that both cannot lose the same part of it.
            var release=typeof(UiTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(x=>x.Key=="ReleaseVersion").Value!;
            Assert(release.Length>0&&Field<TextBlock>("AppVersionText").Text=="ELITE CONSOLE  /  "+release,"Status bar shows the whole version of the release: "+Field<TextBlock>("AppVersionText").Text);
            Assert(AppVersion.Text("2.0.0-rc.1+0123abcd",new(2,0,0,0))=="2.0.0-rc.1"&&AppVersion.Text("2.0.0",new(2,0,0,0))=="2.0.0"&&AppVersion.Text("2.0.0-rc.1",new(2,0,0,0))!=AppVersion.Text("2.0.0",new(2,0,0,0)),"A release candidate is not the release, and build metadata is left out");
            Assert(AppVersion.Text(null,new(2,0,0,0))=="2.0.0"&&AppVersion.Text("+0123abcd",new(2,0,0,0))=="2.0.0"&&AppVersion.Text(null,null)=="unknown version","Without a product version the numbers of the assembly are shown");
            foreach(var (width,height) in new[]{(1120,760),(1440,940)}){window.Width=width;window.Height=height;Pump();var label=Field<TextBlock>("AppVersionText");var status=Field<TextBlock>("StatusText");Assert(label.IsVisible&&label.TranslatePoint(new(label.ActualWidth,0),window).X<=window.ActualWidth&&label.TranslatePoint(new(0,0),window).X>=status.TranslatePoint(new(status.ActualWidth,0),window).X,$"The whole version fits at {width}");}
            Assert(window.Title=="Elite Console"&&Visuals<TextBlock>(window).Any(x=>x.Text=="ELITE  /  CONSOLE")&&typeof(MainWindow).Assembly.GetName().Name=="EliteGraphicsConsole","The visible name is Elite Console and the program file keeps its name");
            Assert(Field<TextBlock>("ProfileTitle").Text=="Game files"&&Field<ListBox>("ProfilesList").SelectedItem==null,"Launch shows the read-only game files, not an editor");
            Field<ListBox>("ProfilesList").SelectedIndex=0;Pump();
            TerminalSetting Row(string name)=>Field<List<TerminalSetting>>("terminalRows").Single(r=>r.Entry.Setting==name);
            bool Commit(TerminalSetting row)=>(bool)Call("CommitInline",row)!;
            void QueueReview(bool accept)=>Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{
                var dialog=app.Windows.OfType<Window>().Single(w=>w.Name=="ChangeReviewWindow");
                Assert(Visuals<DataGrid>(dialog).Single().IsReadOnly,"Change review is read-only");
                Capture(dialog,Path.Combine(root,"change-review.png"),1040,650);
                if(accept)Visuals<Button>(dialog).Single(b=>b.Name=="ConfirmChanges").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                else dialog.DialogResult=false;
            }));
            var hmd=Row("HMD image quality");hmd.Input="1.1";Assert(Commit(hmd),"Inline decimal commits from integer serialization");
            Assert(GraphicsModel.Quality((FileSet)Call("Edited")!,"HMDRenderTargetMultiplier")=="1.1","Shared draft retains inline multiplier");
            Assert(Field<Button>("UpdatePresetButton").IsEnabled&&Field<Button>("HeaderApplyButton").IsEnabled,"Dirty preset can update or apply directly");
            hmd=Row("HMD image quality");hmd.Input="invalid";Assert(!Commit(hmd)&&hmd.Error.Length>0,"Invalid inline edit remains visible");
            Assert(!Field<Button>("UpdatePresetButton").IsEnabled&&!Field<Button>("ForkPresetButton").IsEnabled,"Invalid edit blocks save and fork");
            Assert(!Field<Button>("HeaderApplyButton").IsEnabled,"Invalid edit blocks Apply");
            Call("UpdateInventory");Assert(Row("HMD image quality")==hmd&&hmd.Input=="invalid","Refresh does not discard invalid input");
            var ss=Row("Supersampling");ss.Input="1.2";Assert(!Commit(ss)&&hmd.Input=="invalid","Second edit cannot discard an invalid first edit");
            ss.Input=ss.Entry.Value;hmd.Input=hmd.Entry.Value;Call("RefreshDirty");Assert(Field<Button>("UpdatePresetButton").IsEnabled,"Cancelling pending values restores save availability");
            var aa=Row("Anti-aliasing");Assert(aa.Choices.Any(c=>c.Value=="4"&&c.Label=="SMAA"),"Inline AA offers SMAA");
            aa.Input="4";Assert(Commit(aa)&&Row("Anti-aliasing").Entry.DisplayValue=="SMAA","SMAA commits as raw mode 4");
            aa=Row("Anti-aliasing");aa.Input="0";Assert(Commit(aa)&&Row("Anti-aliasing").Entry.DisplayValue=="Off","Choice changes reach shared draft");
            Assert(Row("Anti-aliasing").Entry.Description.Contains("FXAA"),"Rows expose setting explanations");
            var planet=Row("Planet texture size");planet.Input="4096";Assert(Commit(planet),"Effective texture edits selected tier");
            var draft=(FileSet)Call("Edited")!;Assert(GraphicsModel.Texture(draft,defs,"Planets").Value=="4096"&&Encoding.UTF8.GetString(draft["GraphicsConfigurationOverride.xml"]).Contains("0.4, 0.2, 1"),"Texture edit preserves HUD");
            var stars=Row("Visible star count");Assert(stars.Entry.Value=="2000"&&stars.Editable,"Star count shows an editable inherited value without an override");
            stars.Input="180k";Assert(!Commit(stars)&&stars.Error.Length>0,"Invalid star count stays pending with an error");
            stars.Input="60000";Assert(Commit(stars)&&GraphicsModel.StarCount((FileSet)Call("Edited")!,defs).Value=="60000","Star count edit creates the selected tier override in the draft");
            QueueReview(false);Call("UpdatePreset_Click",window,new RoutedEventArgs());Assert(store.List().Count==1&&Row("Visible star count").Entry.Value=="60000","Cancelling save review preserves draft and creates no revision");
            QueueReview(true);Call("UpdatePreset_Click",window,new RoutedEventArgs());Assert(store.Heads().Single().Number==2,"Update saves revision under original identity");
            Assert(Row("Visible star count").Entry.Value=="60000","Star count survives saving and reloading the preset");
            Assert(Row("HMD image quality").Entry.Value=="1.1"&&Row("Anti-aliasing").Entry.Value=="0","Saved revision reloads edited values");
            Capture(window,Path.Combine(root,"settings.png"),1440,940);
            Capture(window,Path.Combine(root,"settings-small.png"),1120,760);
            // Windows opens no menu on a locked desktop, so the popup is opened here and not through the mouse.
            var more=Visuals<Menu>(window).Single().Items.OfType<MenuItem>().Single();var popup=(Popup)more.Template.FindName("PART_Popup",more);popup.SetCurrentValue(Popup.IsOpenProperty,true);Pump();
            Assert(popup.IsOpen&&more.Items.OfType<MenuItem>().Count()==4,"Terminal menu opens with all maintenance actions");
            CaptureElement((FrameworkElement)popup.Child,Path.Combine(root,"more-menu.png"));popup.SetCurrentValue(Popup.IsOpenProperty,false);Pump();
            var settingsGrid=Field<DataGrid>("SettingsGrid");Assert(settingsGrid.Columns.Select(c=>c.Header.ToString()).SequenceEqual(new[]{"SETTING","GAME FILES","EDITOR"})&&settingsGrid.Columns.Sum(c=>c.ActualWidth)<=settingsGrid.ActualWidth,"Setting, game and editor columns fit minimum window width");
            var labelRow=Field<List<TerminalSetting>>("terminalRows").Single(r=>r.Entry.Path.Contains("LocalisationName"));
            Assert(!labelRow.Editable&&labelRow.ReferenceVisibility==Visibility.Visible&&labelRow.TextVisibility==Visibility.Collapsed&&labelRow.Entry.DisplayValue=="Ultra","Localisation metadata displays a readable read-only value");
            Field<TextBox>("SettingsSearch").Text="spatial upscaling";Pump();
            Assert(settingsGrid.Items.OfType<TerminalSetting>().Single().Entry.Setting=="Upscaling","Search finds a setting by its description");
            Capture(window,Path.Combine(root,"upscaling-description.png"),1120,760);
            Field<TextBox>("SettingsSearch").Text="";Pump();
            Field<TextBox>("SettingsSearch").Text="Visible star count";Pump();Capture(window,Path.Combine(root,"star-count.png"),1120,760);Field<TextBox>("SettingsSearch").Text="";Pump();
            var tabs=Field<TabControl>("MainTabs");tabs.SelectedIndex=2;Pump();Capture(window,Path.Combine(root,"compare.png"),1440,940);
            var review=(Window)Call("CreateApplyReview",ChangeReview.Between(files,draft),files,draft)!;review.Show();Pump();Capture(review,Path.Combine(root,"apply-review.png"),1040,650);review.Close();
            QueueReview(false);Call("Apply_Click",window,new RoutedEventArgs());Assert(FileSet.Read(graphics).Fingerprint()==files.Fingerprint(),"Cancelling apply review leaves game files unchanged");
            Call("LoadCurrentState");Assert(Field<ListBox>("ProfilesList").SelectedItem==null&&Field<Button>("SaveCurrentButton").Visibility==Visibility.Visible,"Load current clears selection and offers save immediately");
            Assert(store.Heads().Count==1&&store.List().Count==2,"Load current creates no revision");
            hmd=Row("HMD image quality");hmd.Input="bad";Commit(hmd);Assert(!Field<Button>("SaveCurrentButton").IsEnabled,"Invalid current-state edit blocks save");
            hmd.Input=hmd.Entry.Value;Call("RefreshDirty");Assert(Field<Button>("SaveCurrentButton").IsEnabled,"Cancelling current edit restores save");
            Assert(FileSet.Read(graphics).Fingerprint()==files.Fingerprint(),"UI editing never writes game files");
            Assert(new TerminalChoice("1","FXAA").ToString()=="FXAA","Selector displays friendly label");
            hmd=Row("HMD image quality");hmd.Input="1.2";Commit(hmd);
            var unsaved=(Window)Call("CreateUnsavedDialog")!;
            var unsavedPanel=(StackPanel)unsaved.Content;var unsavedButtons=((WrapPanel)unsavedPanel.Children[^1]).Children.OfType<Button>().ToArray();
            Assert(unsavedButtons.Select(b=>b.Content.ToString()).SequenceEqual(new[]{"Keep editing","Discard changes and continue","Save as preset and continue"}),"Current workspace offers explicit leave actions");
            unsaved.Show();Pump();Capture(unsaved,Path.Combine(root,"unsaved-changes.png"),780,400);unsaved.Close();
            Assert(Row("HMD image quality").Entry.Value=="1.2"&&store.Heads().Count==1,"Closing unsaved dialog preserves the draft");
            unsaved=(Window)Call("CreateUnsavedDialog")!;unsavedPanel=(StackPanel)unsaved.Content;
            unsavedPanel.Children.OfType<TextBox>().Single().Text="Saved before leaving";
            var saveAction=((WrapPanel)unsavedPanel.Children[^1]).Children.OfType<Button>().Single(b=>b.Name=="SaveAndContinue");
            Dispatcher.CurrentDispatcher.BeginInvoke(new Action(()=>{QueueReview(true);saveAction.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}));
            Assert(unsaved.ShowDialog()==true&&store.Heads().Count==2,"Save and continue persists a named current-state preset");
            Assert(GraphicsModel.Quality(store.Files(store.Heads().Single(p=>p.Name=="Saved before leaving").Id),"HMDRenderTargetMultiplier")=="1.2","Saved leave action retains edited values");
            hmd=Row("HMD image quality");hmd.Input="invalid";Commit(hmd);unsaved=(Window)Call("CreateUnsavedDialog")!;
            Assert(!((WrapPanel)((StackPanel)unsaved.Content).Children[^1]).Children.OfType<Button>().Single(b=>b.Name=="SaveAndContinue").IsEnabled,"Unsaved dialog disables saving invalid input");
            hmd.Input=hmd.Entry.Value;Call("RefreshDirty");
            var scroll=new ScrollViewer{Width=400,Height=180,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=new Border{Width=1200,Height=900,Background=System.Windows.Media.Brushes.Black}};
            var scrollWindow=new Window{Width=460,Height=260,Content=scroll};scrollWindow.Show();Pump();
            var horizontal=(ScrollBar)scroll.Template.FindName("PART_HorizontalScrollBar",scroll);var vertical=(ScrollBar)scroll.Template.FindName("PART_VerticalScrollBar",scroll);
            Assert(horizontal.IsVisible&&vertical.IsVisible,"Both terminal scrollbars appear on overflowing content");
            var right=(RepeatButton)horizontal.Template.FindName("Increase",horizontal);((RoutedCommand)right.Command).Execute(null,right);Pump();
            var down=(RepeatButton)vertical.Template.FindName("Increase",vertical);((RoutedCommand)down.Command).Execute(null,down);Pump();
            Assert(scroll.HorizontalOffset>0&&scroll.VerticalOffset>0,"Triangle controls scroll on their respective axes");
            Capture(scrollWindow,Path.Combine(root,"scrollbars.png"),460,260);scrollWindow.Close();
            Call("LoadProfile",original,null,null); // Leave a clean workspace for Close.
            var revisionCount=store.List().Count;
            hmd=Row("HMD image quality");hmd.Input="1.3";Assert(Commit(hmd),"Preset draft accepts direct-apply edit");
            QueueReview(false);Call("Apply_Click",window,new RoutedEventArgs());
            Assert(FileSet.Read(graphics).Fingerprint()==files.Fingerprint()&&Row("HMD image quality").Entry.Value=="1.3","Cancelled draft apply preserves game and draft");
            QueueReview(true);Call("Apply_Click",window,new RoutedEventArgs());
            Assert(GraphicsModel.Quality(FileSet.Read(graphics),"HMDRenderTargetMultiplier")=="1.3"&&store.List().Count==revisionCount,"Draft Apply writes game without saving a revision");
            Assert(GraphicsModel.Quality(store.Files(original.Id),"HMDRenderTargetMultiplier")=="1","Direct Apply preserves source preset");
            Assert(Field<TextBlock>("AppliedLabel").Text=="APPLIED"&&!Field<Button>("HeaderApplyButton").IsEnabled&&Field<TextBlock>("ProfileTitle").Text.EndsWith(" *"),"Applied draft retains unsaved marker and disables redundant Apply");
            Call("LoadProfile",original,null,null);Call("LoadCurrentState");
            hmd=Row("HMD image quality");hmd.Input="1.4";Assert(Commit(hmd)&&Field<Button>("HeaderApplyButton").IsEnabled,"Current settings draft can Apply without a preset");
            QueueReview(true);Call("Apply_Click",window,new RoutedEventArgs());
            Assert(GraphicsModel.Quality(FileSet.Read(graphics),"HMDRenderTargetMultiplier")=="1.4"&&store.List().Count==revisionCount&&Field<ListBox>("ProfilesList").SelectedItem==null,"Current workspace Apply preserves empty selection and preset count");
            Assert(Field<Button>("SaveCurrentButton").IsEnabled&&Field<TextBlock>("AppliedLabel").Text=="APPLIED","Applied current settings can still be saved as a preset");
            new ApplyService(root,()=>false).RestorePrevious(graphics,FileSet.Read(graphics).Fingerprint());
            Assert(GraphicsModel.Quality(FileSet.Read(graphics),"HMDRenderTargetMultiplier")=="1.3","Direct workspace Apply retains rollback");
            Call("LoadProfile",original,null,null);
        }
        catch(Exception ex){failures++;Console.WriteLine("FAIL "+(ex.InnerException??ex));}
        finally{if(window!=null)Abandon(window);}
        foreach(var (name,journey) in Journeys.All.Where(x=>only.Length==0||only.Contains(x.Name)))
            try{journey(new Journeys(Path.Combine(root,name),Assert));}
            catch(Exception ex){failures++;Console.WriteLine($"FAIL {name}: "+(ex.InnerException??ex));}
        app.Shutdown();
        Console.WriteLine($"{passes} checks passed; {failures} failed. Artifacts: {root}");return failures==0?0:1;
    }
    internal static MainWindow Open(string root,Func<bool> running,Func<string,CockpitPorts>? ports=null)
    {
        var window=(MainWindow)Activator.CreateInstance(typeof(MainWindow),BindingFlags.Instance|BindingFlags.NonPublic,null,[root,running,ports],null)!;window.Show();Pump();return window;
    }
    /// <summary>Closes without the leave dialogs, so a failed journey cannot hang the run.</summary>
    internal static void Abandon(MainWindow window)
    {
        typeof(MainWindow).GetField("terminalRows",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(window,new List<TerminalSetting>());
        ((DispatcherTimer)typeof(MainWindow).GetField("gameWatch",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!).Stop();
        ((CockpitFlight?)typeof(MainWindow).GetField("flight",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window))?.Dispose();window.Hide();
    }
    internal static void Pump()
    {
        var frame=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));Dispatcher.PushFrame(frame);
    }
    internal static void Capture(Window window,string path,int width,int height)
    {
        // The real pointer may rest over the window and would light up whatever is under it.
        var content=(FrameworkElement)window.Content;content.IsHitTestVisible=false;Mouse.Synchronize();
        window.Width=width;window.Height=height;window.UpdateLayout();Pump();
        // The window chrome is not part of the visual, so size the image to the content.
        var bitmap=new RenderTargetBitmap((int)(content.ActualWidth+content.Margin.Left+content.Margin.Right),(int)(content.ActualHeight+content.Margin.Top+content.Margin.Bottom),96,96,PixelFormats.Pbgra32);bitmap.Render(window);content.IsHitTestVisible=true;
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(path);encoder.Save(stream);
    }
    /// <summary>Draws the window as a display with a larger scale would.</summary>
    internal static void Sharpen(Window window,string path,double scale)
    {
        var content=(FrameworkElement)window.Content;content.IsHitTestVisible=false;Mouse.Synchronize();Pump();var bitmap=new RenderTargetBitmap((int)(content.ActualWidth*scale),(int)(content.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);bitmap.Render(window);content.IsHitTestVisible=true;
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(path);encoder.Save(stream);
    }
    internal static IEnumerable<T> Visuals<T>(DependencyObject root) where T:DependencyObject
    {
        for(var i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var child=VisualTreeHelper.GetChild(root,i);if(child is T found)yield return found;foreach(var nested in Visuals<T>(child))yield return nested;}
    }
    internal static void CaptureElement(FrameworkElement element,string path)
    {
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth),(int)Math.Ceiling(element.ActualHeight),96,96,PixelFormats.Pbgra32);bitmap.Render(element);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(path);encoder.Save(stream);
    }
}
