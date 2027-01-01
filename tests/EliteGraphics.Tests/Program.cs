using System.Text;
using EliteGraphics.Core;

var root=Path.Combine(Path.GetTempPath(),"egc-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
var definitions=Encoding.UTF8.GetBytes("""
<GraphicsConfig><Planets><Low><TextureSize>512</TextureSize></Low><Medium><TextureSize>1024</TextureSize><WorkPerFrame>132</WorkPerFrame></Medium><High><TextureSize>2048</TextureSize></High><Ultra><TextureSize>2560</TextureSize></Ultra></Planets><GalaxyBackground><Low><TextureSize>512</TextureSize></Low><Medium><TextureSize>1024</TextureSize></Medium><High><TextureSize>2048</TextureSize></High></GalaxyBackground><Environment><Low><Item><Feature>Planets</Feature><QualitySetting>0</QualitySetting></Item><Item><Feature>GalaxyBackground</Feature><QualitySetting>0</QualitySetting></Item></Low><Medium><Item><Feature>Planets</Feature><QualitySetting>1</QualitySetting></Item><Item><Feature>GalaxyBackground</Feature><QualitySetting>1</QualitySetting></Item></Medium><High><Item><Feature>Planets</Feature><QualitySetting>2</QualitySetting></Item><Item><Feature>GalaxyBackground</Feature><QualitySetting>2</QualitySetting></Item></High><Ultra><Item><Feature>Planets</Feature><QualitySetting>3</QualitySetting></Item><Item><Feature>GalaxyBackground</Feature><QualitySetting>2</QualitySetting></Item></Ultra></Environment></GraphicsConfig>
""");
FileSet Baseline(string version="4.4")=>new(){["Settings.xml"]=Encoding.UTF8.GetBytes("<GraphicsOptions><PresetName>Custom</PresetName><StereoscopicMode>3</StereoscopicMode><TerrainCheckerboardRenderingEnabled>true</TerrainCheckerboardRenderingEnabled></GraphicsOptions>"),["Custom."+version+".fxcfg"]=Encoding.UTF8.GetBytes($"<Root MajorVersion='{version.Split('.')[0]}' MinorVersion='{version.Split('.')[1]}'><EnvironmentQuality>1</EnvironmentQuality><HMDRenderTargetMultiplier>1.250000</HMDRenderTargetMultiplier><TerrainCheckerboardRenderingEnabled>false</TerrainCheckerboardRenderingEnabled><NewField>preserve</NewField></Root>"),["GraphicsConfigurationOverride.xml"]=Encoding.UTF8.GetBytes("<GraphicsConfig><!-- keep --><GalaxyBackground><High><TextureSize>4096</TextureSize></High></GalaxyBackground><Planets><Ultra><TextureSize>4096</TextureSize></Ultra></Planets><GalaxyBackground><High><TextureSize>4096</TextureSize></High></GalaxyBackground><Envmap><High><TextureSize>1024</TextureSize><NumMips>10</NumMips></High></Envmap><GUIColour><Default><MatrixRed>0.4, 0.2, 1</MatrixRed></Default></GUIColour></GraphicsConfig>"),["StartPreset.start"]=Encoding.UTF8.GetBytes("High")};
void Assert(bool ok,string text="Assertion failed"){if(!ok)throw new Exception(text);}
void Throws(Action action){try{action();}catch(Exception){return;}throw new Exception("Expected failure, but action succeeded.");}
string NewFolder(){var p=Path.Combine(root,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(p);return p;}
string NewGraphicsFolder(){var p=Path.Combine(NewFolder(),"Frontier Developments","Elite Dangerous","Options","Graphics");Directory.CreateDirectory(p);return p;}
void Write(FileSet data,string folder){foreach(var(k,v)in data)File.WriteAllBytes(Path.Combine(folder,k),v);}
FileSet Enhanced(FileSet source){var data=source.Clone();GraphicsModel.SetTexture(data,definitions,"Planets",4096);GraphicsModel.SetTexture(data,definitions,"GalaxyBackground",4096);return data;}
if(args.Length==3&&args[0]=="--hold-transaction")
{
    var childService=new ApplyService(args[2],()=>false);
    var childDesired=Enhanced(FileSet.Read(args[1]));GraphicsModel.Set(childDesired,"Settings.xml","GammaOffset","0.25");
    childService.Apply(args[1],childDesired,FileSet.Read(args[1]).Fingerprint(),definitions,definitions,"b","b",n=>{
        if(File.ReadAllBytes(Path.Combine(args[1],"Settings.xml")).SequenceEqual(childDesired["Settings.xml"]))
        {Console.WriteLine("LOCKED");Console.Out.Flush();Thread.Sleep(Timeout.Infinite);}
    });
    return 0;
}
if(CockpitTests.Child(args))return 0;
var tests=new List<(string Name,Action Run)>();
void Test(string name,Action action)=>tests.Add((name,action));

Test("Legacy import has no personal default and retains explicit saved paths",()=>{
    Assert(new AppPaths().Legacy=="");
    var path=Path.Combine(NewFolder(),"paths.json");var saved=new AppPaths{Legacy=NewFolder()};JsonIO.Save(path,saved);
    Assert(JsonIO.Load<AppPaths>(path).Legacy==saved.Legacy);
});

Test("Medium selectors ignore dormant Ultra/High overrides",()=>{var b=Baseline();Assert(GraphicsModel.Texture(b,definitions,"Planets").Value=="1024");Assert(GraphicsModel.Texture(b,definitions,"GalaxyBackground").Value=="1024");});
Test("Combined hi-res changes only selected texture values",()=>{var b=Baseline();var e=Enhanced(b);Assert(GraphicsModel.Texture(e,definitions,"Planets").Value=="4096");Assert(GraphicsModel.Texture(e,definitions,"GalaxyBackground").Value=="4096");Assert(e.Where(x=>x.Key!="GraphicsConfigurationOverride.xml").All(x=>x.Value.SequenceEqual(b[x.Key])));var d=GraphicsModel.Diff(b,e);Assert(d.Count==2);Assert(d.All(x=>x.Path.Contains("Medium[1]/TextureSize[1]")));Assert(Encoding.UTF8.GetString(e["GraphicsConfigurationOverride.xml"]).Contains("<!-- keep -->"));});
Test("Unknown overrides, HUD and environment mapping survive",()=>{var e=Enhanced(Baseline());var doc=XmlIO.Read(e["GraphicsConfigurationOverride.xml"]);Assert(doc.Root!.Element("GUIColour")!.Element("Default")!.Element("MatrixRed")!.Value=="0.4, 0.2, 1");Assert(doc.Root.Elements("GalaxyBackground").Count()==2);Assert(doc.Root.Element("Envmap")!.Element("High")!.Element("NumMips")!.Value=="10");});
Test("Repeated sibling changes have distinct paths",()=>{var a=Baseline();var b=a.Clone();var doc=XmlIO.Read(b["GraphicsConfigurationOverride.xml"]);doc.Root!.Elements("GalaxyBackground").Last().Element("High")!.Element("TextureSize")!.Value="8192";b["GraphicsConfigurationOverride.xml"]=XmlIO.Write(doc);Assert(GraphicsModel.Diff(a,b).Single().Path.Contains("GalaxyBackground[2]"));});
Test("Conflicting active duplicate values are ambiguous",()=>{var a=Baseline();GraphicsModel.Set(a,GraphicsModel.ActiveFile(a),"EnvironmentQuality","3");var d=XmlIO.Read(a["GraphicsConfigurationOverride.xml"]);d.Root!.Elements("GalaxyBackground").Last().Element("High")!.Element("TextureSize")!.Value="2048";a["GraphicsConfigurationOverride.xml"]=XmlIO.Write(d);Assert(GraphicsModel.Texture(a,definitions,"GalaxyBackground").Value=="Ambiguous");});
Test("Quality .fxcfg changes appear in comparison",()=>{var a=Baseline();var b=a.Clone();GraphicsModel.Set(b,GraphicsModel.ActiveFile(b),"EnvironmentQuality","3");Assert(GraphicsModel.Diff(a,b).Single().File.EndsWith(".fxcfg"));});
Test("Versions sort numerically",()=>{var b=Baseline();b["Custom.4.10.fxcfg"]=Baseline("4.10")["Custom.4.10.fxcfg"];Assert(GraphicsModel.ActiveFile(b)=="Custom.4.10.fxcfg");});
Test("Schema mismatch rejected",()=>{var b=Baseline();b["Custom.4.5.fxcfg"]=b["Custom.4.4.fxcfg"];Throws(()=>GraphicsModel.ActiveFile(b));});
Test("Malformed XML and external entities rejected",()=>{var b=Baseline();b["Bad.xml"]=Encoding.UTF8.GetBytes("<bad>");Throws(b.Validate);b["Bad.xml"]=Encoding.UTF8.GetBytes("<!DOCTYPE x [<!ENTITY e SYSTEM 'file:///secret'>]><x>&e;</x>");Throws(b.Validate);});
Test("Unsafe paths and executable filenames rejected",()=>{foreach(var name in new[]{"../Settings.xml","C:\\Settings.xml","other/Settings.xml","run.bat","x:stream.xml"})Assert(!FileSet.Allowed(name));});
Test("Immutable revisions retain byte-exact original",()=>{var s=new ProfileStore(NewFolder());var b=Baseline();var p=s.Save("Baseline","VR",b,definitions,"build",protect:true);var e=Enhanced(b);var q=s.Save("Baseline","VR",e,definitions,"build",parentId:p.Id);Assert(p.Number==1&&q.Number==2);Assert(s.Files(p.Id).Fingerprint()==b.Fingerprint());Assert(s.Get(p.Id).Protected);Assert(q.ParentId==p.Id);});
Test("Revision tampering detected",()=>{var s=new ProfileStore(NewFolder());var p=s.Save("A","VR",Baseline(),definitions,"build");File.AppendAllText(Path.Combine(s.Profiles,p.Id,"Graphics","Settings.xml")," ");Throws(()=>s.Files(p.Id));});
Test("Definition tampering detected",()=>{var s=new ProfileStore(NewFolder());var p=s.Save("A","VR",Baseline(),definitions,"build");File.AppendAllText(Path.Combine(s.Profiles,p.Id,"Definitions.xml")," ");Throws(()=>s.Definitions(p.Id));});
Test("Apply and restore preserve unrelated files",()=>{var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);File.WriteAllText(Path.Combine(dir,"unrelated.txt"),"untouched");var service=new ApplyService(NewFolder(),()=>false);var e=Enhanced(b);service.Apply(dir,e,b.Fingerprint(),definitions,definitions,"build","build");Assert(FileSet.Read(dir).Fingerprint()==e.Fingerprint());service.RestorePrevious(dir,e.Fingerprint());Assert(FileSet.Read(dir).Fingerprint()==b.Fingerprint());Assert(File.ReadAllText(Path.Combine(dir,"unrelated.txt"))=="untouched");});
Test("Game running blocks apply without writing",()=>{var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);var s=new ApplyService(NewFolder(),()=>true);Throws(()=>s.Apply(dir,Enhanced(b),b.Fingerprint(),definitions,definitions,"b","b"));Assert(FileSet.Read(dir).Fingerprint()==b.Fingerprint());});
Test("Stale preview blocks overwriting external edits",()=>{var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);File.AppendAllText(Path.Combine(dir,"Settings.xml")," ");var changed=FileSet.Read(dir).Fingerprint();var s=new ApplyService(NewFolder(),()=>false);Throws(()=>s.Apply(dir,Enhanced(b),b.Fingerprint(),definitions,definitions,"b","b"));Assert(FileSet.Read(dir).Fingerprint()==changed);});
Test("Old schema cannot remove new .fxcfg",()=>{var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);var s=new ApplyService(NewFolder(),()=>false);Throws(()=>s.Apply(dir,Baseline("4.3"),b.Fingerprint(),definitions,definitions,"b","b"));Assert(File.Exists(Path.Combine(dir,"Custom.4.4.fxcfg")));});
Test("Changed game build/definitions block apply",()=>{var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);var s=new ApplyService(NewFolder(),()=>false);Throws(()=>s.Apply(dir,Enhanced(b),b.Fingerprint(),definitions,definitions,"old","new"));Throws(()=>s.Apply(dir,Enhanced(b),b.Fingerprint(),definitions,[],"b","b"));});
Test("Partial write failure restores exact baseline",()=>{var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);var s=new ApplyService(NewFolder(),()=>false);Throws(()=>s.Apply(dir,Enhanced(b),b.Fingerprint(),definitions,definitions,"b","b",n=>{if(n==2)throw new IOException("Simulated disk write failure");}));Assert(FileSet.Read(dir).Fingerprint()==b.Fingerprint());Assert(s.List().Single().State=="Restored");});
Test("Interrupted transaction recovers on next invocation",()=>{var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);var history=NewFolder();bool running=false;var s=new ApplyService(history,()=>running);Throws(()=>s.Apply(dir,Enhanced(b),b.Fingerprint(),definitions,definitions,"b","b",n=>{if(n==3){running=true;throw new IOException("Simulated interruption");}}));Assert(s.List().Single().State=="Prepared");new ApplyService(history,()=>false).RecoverPending(dir);Assert(FileSet.Read(dir).Fingerprint()==b.Fingerprint());});
Test("Rollback protects external changes",()=>{var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);var s=new ApplyService(NewFolder(),()=>false);s.Apply(dir,Enhanced(b),b.Fingerprint(),definitions,definitions,"b","b");File.AppendAllText(Path.Combine(dir,"Settings.xml")," ");var fingerprint=FileSet.Read(dir).Fingerprint();Throws(()=>s.RestorePrevious(dir,fingerprint));Assert(FileSet.Read(dir).Fingerprint()==fingerprint);});
Test("Rollback removes only files created by its transaction",()=>{var dir=NewGraphicsFolder();var b=Baseline();b.Remove("GraphicsConfigurationOverride.xml");Write(b,dir);var e=Enhanced(b);var s=new ApplyService(NewFolder(),()=>false);s.Apply(dir,e,b.Fingerprint(),definitions,definitions,"b","b");s.RestorePrevious(dir,e.Fingerprint());Assert(!File.Exists(Path.Combine(dir,"GraphicsConfigurationOverride.xml")));Assert(FileSet.Read(dir).Fingerprint()==b.Fingerprint());});
Test("Migration preserves current-only fields",()=>{var old=Baseline("4.3");var doc=XmlIO.Read(old["Custom.4.3.fxcfg"]);doc.Root!.Element("NewField")!.Remove();doc.Root.Element("EnvironmentQuality")!.Value="3";old["Custom.4.3.fxcfg"]=XmlIO.Write(doc);var m=GraphicsModel.Migrate(old,Baseline());Assert(GraphicsModel.ActiveFile(m)=="Custom.4.4.fxcfg");Assert(GraphicsModel.Quality(m,"EnvironmentQuality")=="3");Assert(GraphicsModel.Quality(m,"NewField")=="preserve");});
Test("PresentMon import filters process and calculates percentiles",()=>{var file=Path.Combine(NewFolder(),"frames.csv");File.WriteAllText(file,"Application,SwapChainAddress,MsBetweenPresents\nOther.exe,0,999\nEliteDangerous64.exe,1,10\nEliteDangerous64.exe,1,20\nEliteDangerous64.exe,1,60\n");var summary=PresentMonImport.Read(file,"FLAT");Assert(summary.Count==3&&summary.P99Ms==60&&summary.HitchesOver50Ms==1);Assert(Math.Abs(summary.AverageFps-1000d/30)<.001);Throws(()=>PresentMonImport.Read(file,"VR"));});
Test("PresentMon multiple swapchains rejected",()=>{var file=Path.Combine(NewFolder(),"frames.csv");File.WriteAllText(file,"Application,SwapChainAddress,FrameTime\nEliteDangerous64.exe,1,10\nEliteDangerous64.exe,2,20\n");Throws(()=>PresentMonImport.Read(file,"FLAT"));});
Test("Missing GPU counters remain unavailable",()=>{Assert(GpuRecorder.Number("[N/A]")==null);Assert(GpuRecorder.Number("NaN")==null);Assert(GpuRecorder.Number("4096")==4096);});
Test("Apply blocks a mixed profile when an extra managed graphics file exists",()=>{var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);File.WriteAllText(Path.Combine(dir,"DisplaySettings.xml"),"<DisplayConfig><ScreenWidth>1920</ScreenWidth></DisplayConfig>");var current=FileSet.Read(dir);var service=new ApplyService(NewFolder(),()=>false);Throws(()=>service.Apply(dir,Enhanced(b),current.Fingerprint(),definitions,definitions,"b","b"));Assert(FileSet.Read(dir).Fingerprint()==current.Fingerprint());Assert(service.List().Count==0);});
Test("Live benchmark CSV can be read while its writer remains open",()=>{var store=new BenchmarkStore(NewFolder());var run=new BenchmarkRun();store.Save(run);using var recorder=new GpuRecorder(store,run);Assert(store.Samples(run.Id).Count==0);var path=Path.Combine(store.Folder(run.Id),"other.csv");using var writer=new StreamWriter(path){AutoFlush=true};writer.WriteLine("seconds,memory,util,temp,clock,power");writer.WriteLine("1,1024,50,40,1000,100");var second=new BenchmarkRun();store.Save(second);var secondPath=Path.Combine(store.Folder(second.Id),"gpu.csv");using var stream=new FileStream(secondPath,FileMode.Create,FileAccess.Write,FileShare.Read);using var liveWriter=new StreamWriter(stream){AutoFlush=true};liveWriter.WriteLine("seconds,memory,util,temp,clock,power");liveWriter.WriteLine("1,1024,50,40,1000,100");Assert(store.Samples(second.Id).Single().MemoryMiB==1024);});

Test("Comparison detects differences unique to the third preset",()=>{var a=Baseline();var b=a.Clone();var c=Enhanced(a);var rows=PresetComparison.Build(new[]{new ComparisonSource("A",a,definitions),new ComparisonSource("B",b,definitions),new ComparisonSource("C",c,definitions)},false,true);Assert(rows.Count==2);Assert(rows.All(r=>!r.Cells[0].Different&&!r.Cells[1].Different&&r.Cells[2].Different));Assert(rows.All(r=>r.Cells[0].Value=="1024"&&r.Cells[2].Value=="4096"));});
Test("Raw comparison preserves duplicate paths and absent values",()=>{var a=Baseline();var b=a.Clone();var xml=XmlIO.Read(b["GraphicsConfigurationOverride.xml"]);xml.Root!.Elements("GalaxyBackground").Last().Element("High")!.Element("TextureSize")!.Value="2048";b["GraphicsConfigurationOverride.xml"]=XmlIO.Write(xml);b["Extra.xml"]=Encoding.UTF8.GetBytes("<Extra>new</Extra>");var rows=PresetComparison.Build(new[]{new ComparisonSource("A",a,definitions),new ComparisonSource("B",b,definitions)},true,true);Assert(rows.Any(r=>r.Setting.Contains("GalaxyBackground[2]")&&r.Cells[1].Value=="2048"));Assert(rows.Any(r=>r.Source=="Extra.xml"&&r.Cells[0].Value=="— absent"));});
Test("Resolved comparison aligns historical schemas and normalises numbers",()=>{var a=Baseline();var b=Baseline("4.3");GraphicsModel.Set(b,"Custom.4.3.fxcfg","HMDRenderTargetMultiplier","1.25");var sources=new[]{new ComparisonSource("A",a,definitions),new ComparisonSource("B",b,definitions)};Assert(PresetComparison.Build(sources,false,true).Count==0);Assert(PresetComparison.Build(sources,false,false).Count>0);Assert(PresetComparison.Build(sources,true,true).Count>0);});
Test("Comparison reports missing definitions and atmosphere ambiguity",()=>{var a=Baseline();var b=Enhanced(a);var xml=XmlIO.Read(b["GraphicsConfigurationOverride.xml"]);xml.Root!.Add(new System.Xml.Linq.XElement("Planets",new System.Xml.Linq.XElement("Medium",new System.Xml.Linq.XElement("AtmosphereSteps",5),new System.Xml.Linq.XElement("AtmosphereSteps",6))));b["GraphicsConfigurationOverride.xml"]=XmlIO.Write(xml);var rows=PresetComparison.Build(new[]{new ComparisonSource("A",a,Array.Empty<byte>()),new ComparisonSource("B",b,definitions)},false,true);Assert(rows.Single(r=>r.Setting=="Planet atmosphere steps").Cells[1].Value=="Ambiguous");Assert(rows.Single(r=>r.Setting=="Planet texture size").Cells[0].Value=="Unknown");Assert(PresetComparison.Build(new[]{new ComparisonSource("A",a,definitions)},false,true).Count==0);});
Test("Inventory includes unknown settings and conflicting sources without modifying files",()=>{var files=Baseline();var fingerprint=files.Fingerprint();var rows=SettingsInventory.Build(files,definitions,false,false);Assert(rows.Any(r=>r.Path.EndsWith("NewField[1]")&&r.Value=="preserve"));Assert(rows.Count(r=>r.Setting=="Terrain checkerboard rendering")==2);Assert(rows.Where(r=>r.Setting=="Terrain checkerboard rendering").All(r=>r.Note.Contains("unresolved")));Assert(rows.Any(r=>r.Path.Contains("GalaxyBackground[2]")));Assert(files.Fingerprint()==fingerprint);});
Test("Inventory separates historical schemas and optional shipped definitions",()=>{var files=Baseline();files["Custom.4.3.fxcfg"]=Baseline("4.3")["Custom.4.3.fxcfg"];var current=SettingsInventory.Build(files,definitions,false,false);Assert(!current.Any(r=>r.Source=="Custom.4.3.fxcfg"));var full=SettingsInventory.Build(files,definitions,true,true);Assert(full.Any(r=>r.Source=="Custom.4.3.fxcfg"&&r.Note.Contains("Older")));Assert(full.Any(r=>r.Source=="Installed defaults (snapshot).xml"&&r.Path.Contains("WorkPerFrame")));Assert(SettingsInventory.Build(files,[],false,true).Count==current.Count);});
Test("Inventory preserves unknown AA mode and display fields",()=>{var files=Baseline();GraphicsModel.Set(files,"Custom.4.4.fxcfg","AAMode","99");files["DisplaySettings.xml"]=Encoding.UTF8.GetBytes("<DisplayConfig><ScreenWidth>5120</ScreenWidth><FullScreen>2</FullScreen></DisplayConfig>");var rows=SettingsInventory.Build(files,definitions,false,false);Assert(rows.Single(r=>r.Setting=="Anti-aliasing").Value=="99");Assert(rows.Any(r=>r.Setting=="Display resolution width"&&r.Value=="5120"));Assert(rows.Any(r=>r.Setting=="Fullscreen / window mode"));});
Test("Readable settings retain raw values and units",()=>{var files=Baseline();GraphicsModel.Set(files,"Custom.4.4.fxcfg","AAMode","1");GraphicsModel.Set(files,"Custom.4.4.fxcfg","GpuSchedulerMultiplier","0.7");var rows=SettingsInventory.Build(files,definitions,false,false);Assert(rows.Single(r=>r.Setting=="Anti-aliasing").DisplayValue=="FXAA");Assert(rows.Single(r=>r.Setting=="HMD image quality").DisplayValue=="1.25×");Assert(rows.Single(r=>r.Setting=="Terrain work").DisplayValue=="70%");Assert(rows.Single(r=>r.Setting=="Terrain work").Value=="0.7");Assert(SettingsInventory.FormatValue("MaxFramesPerSecond","60")=="60 FPS");Assert(SettingsInventory.FormatValue("TextureSize","4096")=="4096 px");Assert(SettingsInventory.FormatValue("AAMode","99").Contains("Unverified"));});
Test("Readable qualities use saved definitions without decoding override internals",()=>{var defs=Encoding.UTF8.GetBytes("<GraphicsConfig><SurfaceMaterial><Low><LocalisationName>L</LocalisationName></Low><Medium><LocalisationName>M</LocalisationName></Medium><High><LocalisationName>H</LocalisationName></High></SurfaceMaterial></GraphicsConfig>");var rootXml=XmlIO.Read(defs).Root;Assert(SettingsInventory.FormatValue("SurfaceMaterialQuality","2",rootXml)=="High");Assert(SettingsInventory.FormatValue("SurfaceMaterialQuality","2",rootXml,false)=="2");Assert(SettingsInventory.FormatValue("BlurEnabled","false")=="Off");Assert(SettingsInventory.FormatValue("SurfaceSamplerQuality","2")=="High");});
Test("Update keeps identity and history; stale updates rejected",()=>{var s=new ProfileStore(NewFolder());var p=s.Fork("Pilot","VR",Baseline(),definitions,"build","");var q=s.Update(p.Id,"FLAT",Enhanced(Baseline()),definitions,"build","change");Assert(s.Identity(p)==s.Identity(q)&&q.Number==2);Assert(s.Heads().Single().Id==q.Id);Assert(s.History(q.Id).Count==2);Assert(s.Files(p.Id).Fingerprint()==Baseline().Fingerprint());Throws(()=>s.Update(p.Id,"VR",Baseline(),definitions,"build","stale"));});
Test("Same-name forks remain distinct; protected updates rejected",()=>{var s=new ProfileStore(NewFolder());var p=s.Save("Pilot","VR",Baseline(),definitions,"build",protect:true);Throws(()=>s.Update(p.Id,"VR",Enhanced(Baseline()),definitions,"build",""));var q=s.Fork("Pilot","VR",Baseline(),definitions,"build","",p.Id);Assert(s.Heads().Count==2&&q.Number==1&&s.Identity(p)!=s.Identity(q));});
Test("Default preset preserves HUD, stereo and unspecified fields without source changes",()=>{var b=Baseline();var before=b.Fingerprint();var result=PresetDefaults.Create(b,Encoding.UTF8.GetBytes("<RenderOptions><EnvironmentQuality>3</EnvironmentQuality><StereoscopicMode>0</StereoscopicMode></RenderOptions>"));Assert(GraphicsModel.Quality(result,"EnvironmentQuality")=="3");Assert(GraphicsModel.Quality(result,"NewField")=="preserve");Assert(GraphicsModel.General(result,"StereoscopicMode")=="3");var overrides=XmlIO.Read(result["GraphicsConfigurationOverride.xml"]);Assert(overrides.Root!.Elements().Single().Name=="GUIColour");Assert(b.Fingerprint()==before);Throws(()=>PresetDefaults.Create(b,Encoding.UTF8.GetBytes("<Invalid/>")));});
Test("Delete hides entire preset while preserving history and independent forks",()=>{var s=new ProfileStore(NewFolder());var p=s.Fork("A","VR",Baseline(),definitions,"build","");var q=s.Update(p.Id,"VR",Enhanced(Baseline()),definitions,"build","");var f=s.Fork("A","VR",Baseline(),definitions,"build","",q.Id);s.Delete(q.Id);Assert(s.List().Single().Id==f.Id);Assert(s.History(q.Id).Count==2&&s.Files(p.Id).Fingerprint()==Baseline().Fingerprint());s.RestoreDeleted(p.Id);Assert(s.Heads().Count==2);s.Delete(f.Id);s.Delete(q.Id);Assert(s.List().Count==0&&s.HasRevisions);});
Test("Inventory editor addresses exact duplicate leaf and keeps source immutable",()=>{var b=Baseline();var before=b.Fingerprint();var row=SettingsInventory.Build(b,definitions,false,false).Single(r=>r.Path.Contains("GalaxyBackground[2]")&&r.Path.EndsWith("TextureSize[1]"));var changed=SettingEditor.Change(b,row,"2048");Assert(GraphicsModel.Diff(b,changed).Single().Path.Contains("GalaxyBackground[2]"));Assert(b.Fingerprint()==before);Throws(()=>SettingEditor.Change(b,row,"NaN"));Throws(()=>SettingEditor.Change(b,row,"4.5"));});
Test("Inventory editor handles attributes and refuses definitions and schema version",()=>{var b=Baseline();GraphicsModel.Set(b,"Settings.xml","GammaOffset","0.5");var doc=XmlIO.Read(b["Settings.xml"]);doc.Root!.SetAttributeValue("Example","old");b["Settings.xml"]=XmlIO.Write(doc);var rows=SettingsInventory.Build(b,definitions,false,true);var attr=rows.Single(r=>r.Path.EndsWith("/@Example"));var changed=SettingEditor.Change(b,attr,"new");Assert(XmlIO.Read(changed["Settings.xml"]).Root!.Attribute("Example")!.Value=="new");Throws(()=>SettingEditor.Change(b,rows.First(r=>r.Source=="Installed defaults (snapshot).xml"),"1"));Throws(()=>SettingEditor.Change(b,rows.First(r=>r.Path.EndsWith("/@MajorVersion")),"9"));});
Test("Inline multiplier accepts decimals after integer serialization and enforces bounds",()=>{var files=Baseline();GraphicsModel.Set(files,GraphicsModel.ActiveFile(files),"HMDRenderTargetMultiplier","1");var row=SettingsInventory.Build(files,definitions,false,false).Single(r=>r.Setting=="HMD image quality");var changed=SettingEditor.Change(files,row,"1.1");Assert(GraphicsModel.Quality(changed,"HMDRenderTargetMultiplier")=="1.1");Assert(GraphicsModel.Quality(files,"HMDRenderTargetMultiplier")=="1");Throws(()=>SettingEditor.Change(files,row,"0.1"));Throws(()=>SettingEditor.Change(files,row,"3"));Throws(()=>SettingEditor.Change(files,row,"NaN"));});
Test("Inline percentage accepts fractions after whole serialization",()=>{var files=Baseline();GraphicsModel.Set(files,GraphicsModel.ActiveFile(files),"LODDistanceScale","1");var row=SettingsInventory.Build(files,definitions,false,false).Single(r=>r.Setting=="Model draw distance");Assert(GraphicsModel.Quality(SettingEditor.Change(files,row,"0.7"),"LODDistanceScale")=="0.7");Throws(()=>SettingEditor.Change(files,row,"70"));Throws(()=>SettingEditor.Change(files,row,"-0.1"));});
Test("AA choices include SMAA without inventing intermediate mode numbers",()=>{
    var row=new SettingEntry("Anti-aliasing","99","Custom.4.4.fxcfg","Root/AAMode[1]",""){DisplayValue="Unverified mode (99)"};
    var choices=SettingEditor.Choices(row,definitions);
    Assert(choices.Select(c=>c.Value).SequenceEqual(new[]{"0","1","4","99"}));
    Assert(choices.Single(c=>c.Value=="4").Label=="SMAA");
    Assert(choices.Last().Label.Contains("99"));
});
Test("Feature choices use localisation labels including DOF and every tier",()=>{
    var defs=Encoding.UTF8.GetBytes("<GraphicsConfig><DOF><Off><LocalisationName>$QUALITY_OFF;</LocalisationName></Off><Low><LocalisationName>$QUALITY_MEDIUM;</LocalisationName></Low><Medium><LocalisationName>$QUALITY_HIGH$</LocalisationName></Medium></DOF><Terrain>"+string.Concat(Enumerable.Range(0,18).Select(i=>$"<Tier{i}><LocalisationName>$QUALITY_TIER_{i};</LocalisationName></Tier{i}>"))+"</Terrain></GraphicsConfig>");
    var row=new SettingEntry("Depth of field","1","Custom.4.4.fxcfg","Root/DOFEnabled[1]","");
    Assert(SettingEditor.Choices(row,defs).Select(c=>c.Label).SequenceEqual(new[]{"Off","Medium","High"}));
    Assert(SettingsInventory.FormatValue("DOFEnabled","1",XmlIO.Read(defs).Root)=="Medium");
    Assert(SettingEditor.Choices(row with {Path="Root/TerrainQuality[1]"},defs).Count==18);
});
Test("Localisation metadata is readable and cannot rewrite engine identifiers",()=>{
    var files=Baseline();files["GraphicsConfigurationOverride.xml"]=Encoding.UTF8.GetBytes("<GraphicsConfig><Planets><Ultra><LocalisationName>$QUALITY_ULTRA$</LocalisationName></Ultra></Planets></GraphicsConfig>");
    var before=files["GraphicsConfigurationOverride.xml"].ToArray();
    var row=SettingsInventory.Build(files,definitions,false,false).Single(r=>r.Path.Contains("LocalisationName"));
    Assert(row.DisplayValue=="Ultra"&&row.Value=="$QUALITY_ULTRA$"&&!row.CanEdit);
    Throws(()=>SettingEditor.Change(files,row,"Ultra"));Assert(before.SequenceEqual(files["GraphicsConfigurationOverride.xml"]));
    Assert(SettingsInventory.FormatValue("LocalisationName","$QUALITY_ULTRAPLUS;")=="Ultra+");
});
Test("Descriptions explain controls and expose uncertainty for unknown fields",()=>{
    Assert(SettingReference.Describe("Root/AAMode[1]").Contains("FXAA"));
    Assert(SettingReference.Describe("Root/HMDRenderTargetMultiplier[1]").Contains("headset"));
    Assert(SettingReference.Describe("Root/UnknownEngineField[1]").Contains("not verified"));
    Assert(SettingsInventory.Build(Baseline(),definitions,true,true).All(r=>r.Description.Length>0));
});
Test("Explicit mode choices do not decode override internals",()=>{
    var row=new SettingEntry("Upscaling","0","Custom.4.4.fxcfg","Root/UpscalingQuality[1]","");
    Assert(SettingEditor.Choices(row,definitions).Count==3);
    Assert(SettingEditor.Choices(row with {Source="GraphicsConfigurationOverride.xml"},definitions).Count==0);
    Assert(SettingsInventory.FormatValue("UpscalingQuality","2",null,false)=="2");
    Assert(SettingEditor.Choices(row with {Path="Root/TextureFilterQuality[1]"},definitions).Count==5);
});
byte[] StarDefinitions()=>Encoding.UTF8.GetBytes("<GraphicsConfig><GalaxyMap><Low><LocalisationName>$QUALITY_LOW;</LocalisationName><StarInstanceCount>2000</StarInstanceCount></Low><Medium><LocalisationName>$QUALITY_MEDIUM;</LocalisationName><StarInstanceCount>2000</StarInstanceCount></Medium><High><LocalisationName>$QUALITY_HIGH;</LocalisationName><StarInstanceCount>4000</StarInstanceCount></High></GalaxyMap></GraphicsConfig>");
FileSet StarBaseline(){var files=Baseline();GraphicsModel.Set(files,GraphicsModel.ActiveFile(files),"GalaxyMapQuality","2");return files;}
Test("Star count resolves GalaxyMapQuality independently of EnvironmentQuality",()=>{
    var files=StarBaseline();var before=files.Fingerprint();Assert(GraphicsModel.StarCount(files,StarDefinitions()).Value=="4000");Assert(files.Fingerprint()==before);
    GraphicsModel.Set(files,GraphicsModel.ActiveFile(files),"GalaxyMapQuality","0");Assert(GraphicsModel.StarCount(files,StarDefinitions()).Value=="2000");
});
Test("Star count override creates only the selected tier field and preserves customisations",()=>{
    var files=StarBaseline();var previous=files.Clone();GraphicsModel.SetStarCount(files,StarDefinitions(),180000);
    var changes=GraphicsModel.Diff(previous,files);Assert(changes.Count==1&&changes[0].Path.EndsWith("/GalaxyMap[1]/High[1]/StarInstanceCount[1]"));
    Assert(GraphicsModel.StarCount(files,StarDefinitions()).Value=="180000");
    var rows=PresetComparison.Build([new("Before",previous,StarDefinitions()),new("After",files,StarDefinitions())],false,true);
    Assert(rows.Single(r=>r.Setting=="Visible star count").Cells.Select(c=>c.Value).SequenceEqual(new[]{"4000","180000"}));
});
Test("Star count reports conflicting duplicates and changes only selected star nodes",()=>{
    var files=StarBaseline();files["GraphicsConfigurationOverride.xml"]=Encoding.UTF8.GetBytes("<GraphicsConfig><!--keep--><GalaxyMap><Low><StarInstanceCount>2000</StarInstanceCount></Low><High><StarInstanceCount>5000</StarInstanceCount><NebulasCount>100</NebulasCount></High></GalaxyMap><GalaxyMap><High><StarInstanceCount>6000</StarInstanceCount><StarInstanceCount>7000</StarInstanceCount><LocalDustBrightness>0.05</LocalDustBrightness></High></GalaxyMap></GraphicsConfig>");
    Assert(GraphicsModel.StarCount(files,StarDefinitions()).Value=="Ambiguous");var previous=files.Clone();
    GraphicsModel.SetStarCount(files,StarDefinitions(),60000);Assert(GraphicsModel.StarCount(files,StarDefinitions()).Value=="60000");
    var changes=GraphicsModel.Diff(previous,files);Assert(changes.Count==3&&changes.All(c=>c.Path.Contains("/High[1]/StarInstanceCount[")));
    Assert(Encoding.UTF8.GetString(files["GraphicsConfigurationOverride.xml"]).Contains("<!--keep-->"));
});
Test("Star count validates unresolved tiers and numeric input without partial changes",()=>{
    var files=StarBaseline();var before=files.Fingerprint();Throws(()=>GraphicsModel.SetStarCount(files,StarDefinitions(),-1));Assert(files.Fingerprint()==before);
    GraphicsModel.Set(files,GraphicsModel.ActiveFile(files),"GalaxyMapQuality","99");before=files.Fingerprint();Throws(()=>GraphicsModel.SetStarCount(files,StarDefinitions(),60000));Assert(files.Fingerprint()==before);
    Throws(()=>GraphicsModel.StarCount(StarBaseline(),[]));
    files=StarBaseline();files.Remove("GraphicsConfigurationOverride.xml");GraphicsModel.SetStarCount(files,StarDefinitions(),60000);
    var row=SettingsInventory.Build(files,StarDefinitions(),false,false).Single(r=>r.Path.EndsWith("StarInstanceCount[1]"));
    foreach(var invalid in new[]{"-1","1.5","180k","2147483648","1e5"})Throws(()=>SettingEditor.Change(files,row,invalid));
    Assert(GraphicsModel.StarCount(files,StarDefinitions()).Value=="60000");
});
Test("Change review expands new and removed XML files into exact values",()=>{
    var before=Baseline();var after=before.Clone();after["DisplaySettings.xml"]=Encoding.UTF8.GetBytes("<DisplayConfig><ScreenWidth>1920</ScreenWidth><ScreenHeight>1080</ScreenHeight></DisplayConfig>");
    var rows=ChangeReview.Between(before,after);Assert(rows.Any(r=>r.Path.EndsWith("ScreenWidth[1]")&&r.Before=="— absent"&&r.After=="1920"));
    Assert(ChangeReview.Between(after,before).Any(r=>r.Path.EndsWith("ScreenWidth[1]")&&r.Before=="1920"&&r.After=="— absent"));Assert(ChangeReview.Between(before,before).Count==0);
});
Test("Write policy accepts only exact recognised filenames",()=>{
    foreach(var name in new[]{"Settings.xml","displaysettings.XML","GraphicsConfigurationOverride.xml","StartPreset.start","Custom.4.4.fxcfg","Custom.3.0.fxcfg"})Assert(ManagedGraphicsFiles.CanWrite(name),name);
    foreach(var name in new[]{"Unrelated.xml","Other.fxcfg","Other.start","Custom.x.4.fxcfg","Custom.4.4.fxcfg\n","../Settings.xml","Settings.xml:stream","Custom.4.4.fxcfg.xml"})Assert(!ManagedGraphicsFiles.CanWrite(name),name);
});
Test("Changed unknown XML cannot be applied and creates no journal",()=>{
    var dir=NewGraphicsFolder();var b=Baseline();b["Unrelated.xml"]=Encoding.UTF8.GetBytes("<Other>original</Other>");Write(b,dir);
    var desired=Enhanced(b);desired["Unrelated.xml"]=Encoding.UTF8.GetBytes("<Other>changed</Other>");
    var service=new ApplyService(NewFolder(),()=>false);
    Throws(()=>service.Apply(dir,desired,b.Fingerprint(),definitions,definitions,"b","b"));
    Assert(FileSet.Read(dir).Fingerprint()==b.Fingerprint()&&service.List().Count==0);
});
Test("Unknown files cannot be introduced by a snapshot",()=>{
    var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);var desired=Enhanced(b);desired["Other.start"]=Encoding.UTF8.GetBytes("High");
    var service=new ApplyService(NewFolder(),()=>false);Throws(()=>service.Apply(dir,desired,b.Fingerprint(),definitions,definitions,"b","b"));
    Assert(FileSet.Read(dir).Fingerprint()==b.Fingerprint()&&service.List().Count==0);
});
Test("Unchanged unknown snapshots are captured but excluded from transaction writes",()=>{
    var dir=NewGraphicsFolder();var b=Baseline();b["Unrelated.xml"]=Encoding.UTF8.GetBytes("<Other>original</Other>");Write(b,dir);
    var service=new ApplyService(NewFolder(),()=>false);service.Apply(dir,Enhanced(b),b.Fingerprint(),definitions,definitions,"b","b");
    Assert(!service.List().Single().Before.ContainsKey("Unrelated.xml"));
    File.WriteAllText(Path.Combine(dir,"Unrelated.xml"),"<Other>external edit</Other>");
    service.RestorePrevious(dir,FileSet.Read(dir).Fingerprint());
    Assert(File.ReadAllText(Path.Combine(dir,"Unrelated.xml"))=="<Other>external edit</Other>");
    Assert(File.ReadAllBytes(Path.Combine(dir,"GraphicsConfigurationOverride.xml")).SequenceEqual(b["GraphicsConfigurationOverride.xml"]));
});
Test("Unknown destination files absent from snapshot survive apply",()=>{
    var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);File.WriteAllText(Path.Combine(dir,"Unrelated.xml"),"<Other/>");
    var service=new ApplyService(NewFolder(),()=>false);service.Apply(dir,Enhanced(b),FileSet.Read(dir).Fingerprint(),definitions,definitions,"b","b");
    Assert(File.ReadAllText(Path.Combine(dir,"Unrelated.xml"))=="<Other/>");
});
Test("Old rollback containing unknown files fails before restoring any file",()=>{
    var dir=NewGraphicsFolder();var library=NewFolder();var b=Baseline();Write(b,dir);
    var service=new ApplyService(library,()=>false);service.Apply(dir,Enhanced(b),b.Fingerprint(),definitions,definitions,"b","b");
    var record=service.List().Single();record.Before["Unrelated.xml"]=null;record.After["Unrelated.xml"]=FileSet.Hash(Encoding.UTF8.GetBytes("<Other/>"));
    JsonIO.Save(Path.Combine(library,"transactions",record.Id,"transaction.json"),record);
    var fingerprint=FileSet.Read(dir).Fingerprint();Throws(()=>service.RestorePrevious(dir,fingerprint));
    Assert(FileSet.Read(dir).Fingerprint()==fingerprint&&service.List().Single().State=="Applied");
});
Test("Wrong directory structure and wrong Settings root cannot receive writes",()=>{
    var wrong=NewFolder();var b=Baseline();Write(b,wrong);var service=new ApplyService(NewFolder(),()=>false);
    Throws(()=>service.Apply(wrong,Enhanced(b),b.Fingerprint(),definitions,definitions,"b","b"));Assert(service.List().Count==0);
    var dir=NewGraphicsFolder();var bad=b.Clone();bad["Settings.xml"]=Encoding.UTF8.GetBytes("<Other><PresetName>Custom</PresetName></Other>");Write(bad,dir);
    Throws(()=>service.Apply(dir,Enhanced(b),bad.Fingerprint(),definitions,definitions,"b","b"));Assert(FileSet.Read(dir).Fingerprint()==bad.Fingerprint());
});
Test("Same-thread competing libraries cannot bypass target lock via path spelling",()=>{
    var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);var a=new ApplyService(NewFolder(),()=>false);var other=new ApplyService(NewFolder(),()=>false);
    a.Apply(dir,Enhanced(b),b.Fingerprint(),definitions,definitions,"b","b",n=>{if(n==1){
        var alias=Path.Combine(dir,".").ToUpperInvariant();
        Throws(()=>other.Apply(alias,Enhanced(b),FileSet.Read(dir).Fingerprint(),definitions,definitions,"b","b"));
        Throws(()=>other.RecoverPending(alias));Throws(()=>a.RestorePrevious(alias,FileSet.Read(dir).Fingerprint()));
    }});
    Assert(a.List().Single().State=="Applied"&&other.List().Count==0);
    other.Apply(dir,b,FileSet.Read(dir).Fingerprint(),definitions,definitions,"b","b");Assert(FileSet.Read(dir).Fingerprint()==b.Fingerprint());
});
Test("External edit between replacements is preserved and recovery pauses",()=>{
    var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);var service=new ApplyService(NewFolder(),()=>false);
    Throws(()=>service.Apply(dir,Enhanced(b),b.Fingerprint(),definitions,definitions,"b","b",n=>{if(n==1)File.AppendAllText(Path.Combine(dir,"Custom.4.4.fxcfg")," ");}));
    Assert(File.ReadAllText(Path.Combine(dir,"Custom.4.4.fxcfg")).EndsWith(" "));
    Assert(service.List().Single().State=="Prepared");
});
Test("Independent process crash releases lock but other library must wait for recovery",()=>{
    var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);var library=NewFolder();
    var start=new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};
    if(string.Equals(Path.GetFileNameWithoutExtension(Environment.ProcessPath),"dotnet",StringComparison.OrdinalIgnoreCase))start.ArgumentList.Add(System.Reflection.Assembly.GetExecutingAssembly().Location);
    start.ArgumentList.Add("--hold-transaction");start.ArgumentList.Add(dir);start.ArgumentList.Add(library);
    using var child=System.Diagnostics.Process.Start(start)!;
    try
    {
        var ready=child.StandardOutput.ReadLineAsync();Assert(ready.Wait(TimeSpan.FromSeconds(15))&&ready.Result=="LOCKED","Child did not acquire transaction lock");
        var other=new ApplyService(NewFolder(),()=>false);
        Assert(FileSet.Read(dir).Fingerprint()!=b.Fingerprint(),"Child must have changed a file before termination");
        Throws(()=>other.Apply(dir,b,FileSet.Read(dir).Fingerprint(),definitions,definitions,"b","b"));
        Throws(()=>other.RecoverPending(dir));
        child.Kill();Assert(child.WaitForExit(5000));
        Throws(()=>other.Apply(dir,b,FileSet.Read(dir).Fingerprint(),definitions,definitions,"b","b"));
        new ApplyService(library,()=>false).RecoverPending(dir);Assert(FileSet.Read(dir).Fingerprint()==b.Fingerprint());
        other.Apply(dir,Enhanced(b),b.Fingerprint(),definitions,definitions,"b","b");Assert(other.List().Single().State=="Applied");
    }
    finally {if(!child.HasExited){child.Kill();child.WaitForExit(5000);}}
});
Test("Interrupted restore is journalled and can recover",()=>{
    var dir=NewGraphicsFolder();var b=Baseline();Write(b,dir);var library=NewFolder();var service=new ApplyService(library,()=>false);
    var desired=Enhanced(b);GraphicsModel.Set(desired,"Settings.xml","GammaOffset","0.25");
    service.Apply(dir,desired,b.Fingerprint(),definitions,definitions,"b","b");
    int checks=0;var interrupted=new ApplyService(library,()=>++checks>=4);
    Throws(()=>interrupted.RestorePrevious(dir,FileSet.Read(dir).Fingerprint()));Assert(service.List().Single().State=="Prepared");
    Throws(()=>service.RestorePrevious(dir,FileSet.Read(dir).Fingerprint()));
    service.RecoverPending(dir);Assert(FileSet.Read(dir).Fingerprint()==b.Fingerprint());
});
Test("Junction ancestors in targets and libraries are rejected",()=>{
    var real=NewFolder();var linked=Path.Combine(NewFolder(),"linked");
    var start=new System.Diagnostics.ProcessStartInfo("powershell.exe"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
    start.ArgumentList.Add("-NoProfile");start.ArgumentList.Add("-Command");
    start.ArgumentList.Add("New-Item -ItemType Junction -Path '"+linked.Replace("'","''")+"' -Target '"+real.Replace("'","''")+"' -ErrorAction Stop | Out-Null");
    using(var process=System.Diagnostics.Process.Start(start)!){Assert(process.WaitForExit(10000)&&process.ExitCode==0,"Could not create isolated junction fixture");}
    Throws(()=>new ApplyService(linked,()=>false));Throws(()=>GraphicsTarget.ValidateDirectory(Path.Combine(linked,"Frontier Developments","Elite Dangerous","Options","Graphics")));
    Assert(!Directory.Exists(Path.Combine(real,"transactions")));
});
CockpitTests.Register(Test);
int failures=0,skipped=0;foreach(var (name,action) in tests){try{action();Console.WriteLine("PASS "+name);}catch(CockpitTests.Skipped e){skipped++;Console.WriteLine("SKIP "+name+" — "+e.Message);}catch(Exception e){failures++;Console.WriteLine("FAIL "+name+" — "+e.Message);}}
Console.WriteLine($"{tests.Count-failures-skipped}/{tests.Count} tests passed{(skipped>0?$", {skipped} skipped":"")}. Isolated fixtures: {root}");return failures==0?0:1;
