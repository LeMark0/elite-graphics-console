using EliteGraphics.Core.Cockpit;

static partial class CockpitTests
{
    static void Ports(Action<string,Action> test)
    {
        test("Cockpit: the PZ55 report decodes every switch, detent and lever stop",()=>
        {
            static byte[] Frame(int switches,int selector=1,int lever=1){var bits=switches|selector<<13|lever<<18;return [0,(byte)bits,(byte)(bits>>8),(byte)(bits>>16)];}
            var controls=DeviceTypes.Pz55.Controls;
            for(var i=0;i<13;i++){var read=PanelReports.Decode(Frame(1<<i))!;Is(read.Count,19);Is(controls.Where(x=>x.Kind==ControlKind.Switch&&read[x.Id]==Position.On).Single().Id,controls[i].Id);}
            for(var i=0;i<5;i++)Is(controls.Where(x=>x.Kind==ControlKind.Detent&&PanelReports.Decode(Frame(0,1<<i))![x.Id]==Position.On).Single().Id,controls[13+i].Id);
            Is(PanelReports.Decode(Frame(0))!["GEAR"],Position.Off,"lever up");Is(PanelReports.Decode(Frame(0,1,2))!["GEAR"],Position.On,"lever down");
            foreach(var selector in new[]{0,3})True(controls.Where(x=>x.Kind==ControlKind.Detent).All(x=>PanelReports.Decode(Frame(1,selector))![x.Id]==Position.Unknown),"between detents");
            foreach(var lever in new[]{0,3})Is(PanelReports.Decode(Frame(1,1,lever))!["GEAR"],Position.Unknown);
            foreach(var bad in new byte[][]{[],[0,1,0x20],[1,1,0x20,4],[0,1,0x20,0x14],[0,0,0,0]})True(PanelReports.Decode(bad)==null);
        });
        test("Cockpit: every key the app can name has its own scan code",()=>
        {
            Is(EliteKeys.Known.Select(EliteKeys.Scan).Distinct().Count(),EliteKeys.Known.Count);
            foreach(var (key,code) in new[]{("A",0x1E),("Z",0x2C),("0",0x0B),("F1",0x3B),("F10",0x44),("F12",0x58),("Numpad_0",0x52),("Numpad_5",0x4C),("RightControl",0xE01D),("Home",0xE047)})Is(EliteKeys.Scan("Key_"+key),(ushort)code,key);
        });
        test("Cockpit: the keyboard scan sees the other side of a modifier and leaves out what is not a key",()=>
        {
            const int leftShift=0xA0,rightShift=0xA1;bool Held(int[] down,params int[] ours)=>WindowsKeyboard.AnyOther(down.Contains,ours.ToHashSet());
            True(!Held([]));True(Held([0x74]));True(!Held([0x74],0x74));True(!Held([0x10,leftShift],leftShift),"Windows adds the plain modifier");True(Held([0x10,leftShift,rightShift],leftShift));True(!Held([1,2,4,5,6]),"mouse");True(!Held([0xC3,0xDA]),"gamepad");
        });
        test("Cockpit: one vJoy device with at most 32 buttons is ready",()=>
        {
            string Of(params (int,int,int)[] found){var x=WindowsJoystick.Choose(found);return $"{x.State} {x.Device} {x.Buttons}";}
            Is(Of(),"NoDevice 0 0");Is(Of((1,1,32)),"Ready 1 32");Is(Of((3,0,8)),"Ready 3 8","our own");Is(Of((1,2,8)),"Busy 1 8");Is(Of((1,1,33)),"TooManyButtons 1 33");Is(Of((1,1,20),(2,1,33)),"Ambiguous 0 0");
        });
        test("Cockpit: two threads never ask vJoy at once, and a stuck question makes the next one fail instead of wait",()=>
        {
            var turns=new OneAtATime(TimeSpan.FromSeconds(5));var inside=0;var most=0;var answers=0;
            Parallel.For(0,8,_=>{for(var i=0;i<50;i++)turns.Ask(()=>{most=Math.Max(most,Interlocked.Increment(ref inside));Thread.SpinWait(200);Interlocked.Decrement(ref inside);return ++answers;});});Is(most,1);Is(answers,400);
            turns=new(TimeSpan.FromMilliseconds(100));using var there=new ManualResetEventSlim();using var go=new ManualResetEventSlim();var stuck=Task.Run(()=>turns.Ask(()=>{there.Set();return go.Wait(10_000);}));True(there.Wait(5000));
            var watch=System.Diagnostics.Stopwatch.StartNew();Throws<IOException>(()=>turns.Ask(()=>1));True(watch.ElapsedMilliseconds<2000);go.Set();True(stuck.Wait(5000)&&stuck.Result);Is(turns.Ask(()=>2),2);Throws<InvalidOperationException>(()=>turns.Ask<int>(()=>throw new InvalidOperationException()));Is(turns.Ask(()=>3),3,"a failed question gives its turn back");
        });
        test("Cockpit: a library is loaded once, given back when a function is missing, and not retried until it changes",()=>
        {
            var path=Path.Combine(Folder(),"a.dll");var log=new List<string>();var trusted=true;var missing="";
            var library=new TrustedLibrary(path,["One","Two"]){IsTrusted=_=>{log.Add("check");return trusted;},Open=_=>{log.Add("open");return 7;},Find=(_,name)=>name==missing?0:5,Free=x=>log.Add("free "+x)};
            string Log(){var text=string.Join(' ',log);log.Clear();return text;}void Touch(string text){File.WriteAllText(path,text);}
            True(library.Get()==null);Is(Log(),"","absent");trusted=false;Touch("1");True(library.Get()==null&&library.Get()==null);Is(Log(),"check","rejected once");
            trusted=true;missing="Two";Touch("22");True(library.Get()==null&&library.Get()==null);Is(Log(),"check open free 7","missing function");missing="";Touch("333");Is(library.Get()!.Count,2);_=library.Get();Is(Log(),"check open");
            var throwing=new TrustedLibrary(path,[]){IsTrusted=_=>true,Open=_=>{log.Add("open");throw new BadImageFormatException();}};True(throwing.Get()==null&&throwing.Get()==null);Is(Log(),"open");True(new TrustedLibrary("",[]).Get()==null);
        });
        test("Cockpit: the save time comes with the content, finer than a second, and never from the future",()=>
        {
            var folder=Folder();var file=Path.Combine(folder,"Status.json");File.WriteAllText(Path.Combine(folder,"Journal.3300-01-01T120000.01.log"),"{\"timestamp\":\"3300-01-01T12:00:00Z\",\"event\":\"Fileheader\"}\n");
            void Write(int focus)=>File.WriteAllText(file,$$"""{"timestamp":"3300-01-01T12:00:01Z","event":"Status","Flags":16777216,"GuiFocus":{{focus}}}""");
            var before=DateTimeOffset.UtcNow.AddMilliseconds(-20);Write(0);var ship=new ShipFiles(folder);var read=ship.Read();True(read.Good&&read.SavedAt>=before&&read.SavedAt<=DateTimeOffset.UtcNow,"as Windows wrote it: "+read.SavedAt);
            var fine=new DateTime(2026,1,2,3,4,5,678,DateTimeKind.Utc);Write(1);File.SetLastWriteTimeUtc(file,fine);read=ship.Read();Is(read.SavedAt,new DateTimeOffset(fine));Is(read.WrittenAt!.Value.Millisecond,0);
            // The old content keeps its own time while the new one cannot be read.
            File.WriteAllText(file,"{");File.SetLastWriteTimeUtc(file,fine.AddSeconds(1));True(ship.Read() is{Good:false} bad&&bad.SavedAt==fine);
            Write(2);File.SetLastWriteTimeUtc(file,DateTime.UtcNow.AddMinutes(5));True(ship.Read() is{Good:true,GuiFocus:2,SavedAt:null},"in the future");
        });
        test("Cockpit: a status saved again while it is read is read again, not given the wrong time",()=>
        {
            var folder=Folder();var file=Path.Combine(folder,"Status.json");File.WriteAllText(Path.Combine(folder,"Journal.3300-01-01T120000.01.log"),"{\"timestamp\":\"3300-01-01T12:00:00Z\",\"event\":\"Fileheader\"}\n");
            var at=new DateTime(2026,1,2,3,4,5,DateTimeKind.Utc);var count=0;void Write(){File.WriteAllText(file,$$"""{"timestamp":"3300-01-01T12:00:01Z","event":"Status","Flags":16777216,"GuiFocus":{{++count}}}""");File.SetLastWriteTimeUtc(file,at.AddSeconds(count));}
            Write();var ship=new ShipFiles(folder){WhileReading=()=>{if(count==1)Write();}};True(ship.Read() is{Good:true,GuiFocus:2} read&&read.SavedAt==at.AddSeconds(2),"old content never gets the new time");
            var restless=new ShipFiles(folder){WhileReading=Write};True(restless.Read() is{Good:false,Flags:null},"never at rest, never good");
        });
        test("Cockpit: mapper names match whole programs and known families",()=>
        {
            foreach(var name in new[]{"SPAD.neXt","spad.next","JoystickGremlin","joystick_gremlin".Replace("_",""),"reWASDEngine","DCSFlightpanels"})True(Mappers.IsOne(name),name);
            foreach(var name in new[]{"EliteDangerous64","EliteGraphicsConsole","explorer","JoyToKeyHelperX","vJoy"})True(!Mappers.IsOne(name),name);
        });
        test("Cockpit: another copy of this app counts as a mapper, and this one does not",()=>
        {
            string Of(params (string,int)[] all)=>string.Join(' ',Mappers.Among(all,("EliteGraphicsConsole",5)));
            Is(Of(("EliteGraphicsConsole",5),("explorer",6)),"");Is(Of(("EliteGraphicsConsole",5),("elitegraphicsconsole",9)),"elitegraphicsconsole");Is(Of(("JoyToKey",1),("EliteGraphicsConsole",5)),"JoyToKey");
        });
        test("Cockpit: creating the Windows ports opens nothing, and elsewhere they are None",()=>
        {
            var ports=CockpitPorts.Windows("");Is(ReferenceEquals(ports,CockpitPorts.None),!OperatingSystem.IsWindows());
        });
        test("Cockpit: one journal read that failed does not keep the session closed",()=>
        {
            var folder=Path.Combine(Folder(),"a");Directory.CreateDirectory(folder);var clock=new ManualTime();File.WriteAllText(Path.Combine(folder,"Status.json"),$$"""{"timestamp":"{{clock.GetUtcNow():yyyy-MM-ddTHH:mm:ssZ}}","event":"Status","Flags":16777216,"GuiFocus":0}""");
            File.WriteAllText(Path.Combine(folder,"Journal.3300-01-01T110000.01.log"),"""{"timestamp":"3300-01-01T11:00:00Z","event":"Fileheader"}"""+"\n");var ship=new ShipFiles(folder,clock);True(ship.Read() is{Good:true,SessionOpen:true});
            Directory.Move(folder,folder+"b");True(!ship.Read().Good,"not there for a moment");Directory.Move(folder+"b",folder);True(ship.Read() is{Good:true,SessionOpen:true},"the same files as before");
        });
        test("Cockpit: status and journal give a session, a sequence and nothing else",()=>
        {
            var folder=Folder();var ship=new ShipFiles(folder,new ManualTime());void Status(string text)=>File.WriteAllText(Path.Combine(folder,"Status.json"),text);void Journal(string name,string text)=>File.WriteAllText(Path.Combine(folder,name),text);
            static string Line(string name,string at="3300-01-01T12:00:00Z",string more="")=>$$"""{"timestamp":"{{at}}","event":"{{name}}"{{more}}}""";
            True(new ShipFiles(Path.Combine(folder,"none")).Read() is{Flags:null,SessionOpen:false,Good:false});True(ship.Read() is{Flags:null,SessionOpen:false,Sequence:0,WrittenAt:null,Good:false,SavedAt:null});
            Status(Line("Status","3300-01-01T12:10:00Z",",\"Flags\":16777732,\"Flags2\":0,\"GuiFocus\":0,\"Private\":\"x\""));Journal("Journal.3300-01-01T120000.01.log",Line("Fileheader")+"\r\n"+Line("LoadGame")+"\r\n");Journal("Journal.old.log",Line("Shutdown")+"\n");
            var read=ship.Read();True(read.SavedAt!=null);Is(read with{SavedAt=null},new(1,new(3300,1,1,12,10,0,TimeSpan.Zero),new(3300,1,1,12,0,0,TimeSpan.Zero),true,16777732,true,0,true,null));Is(ship.Read(),read,"same file, same sequence");
            foreach(var bad in new[]{"","{","[]",Line("Status"),Line("Other",more:",\"Flags\":1"),Line("Status",more:",\"Flags\":-1"),Line("Status",more:",\"Flags\":4294967296"),Line("Status",more:",\"Flags\":\"1\""),Line("Status","soon",",\"Flags\":1"),new string(' ',70_000)+Line("Status",more:",\"Flags\":1")}){Status(bad);Is(ship.Read(),read with{Good=false},"what was known stays, and is not good: "+bad[..Math.Min(30,bad.Length)]);}
            Status(Line("Status","3300-01-01T12:10:01Z",",\"Flags\":16777220"));True(ship.Read() is{Sequence:2,Flags:16777220,GuiFocus:null,InMainShip:true,Good:true},"good again");
            foreach(var (flags,other,main) in new[]{(1L<<24,0,true),(0L,0,false),(3L<<24,0,false),(1L<<24|1L<<26,0,false),(1L<<24,1,false),(1L<<24,2,false),(1L<<24,4,false),(1L<<24,8,true)}){Status(Line("Status",more:$",\"Flags\":{flags},\"Flags2\":{other},\"GuiFocus\":0"));Is(ship.Read().InMainShip,main,$"{flags} {other}");}
            var log=Path.Combine(folder,"Journal.3300-01-01T120000.01.log");File.AppendAllText(log,Line("Shutdown"));True(ship.Read().SessionOpen,"line not finished");File.AppendAllText(log,"\r\n");True(ship.Read() is{SessionOpen:false,Good:true});
            foreach(var bad in new[]{"{\"event\":","[]","{\"timestamp\":\"3300-01-01T12:20:00Z\"}"}){File.AppendAllText(log,bad+"\n");True(ship.Read() is{Good:false,Flags:not null},"last whole line: "+bad);}File.AppendAllText(log,Line("Music")+"\n");True(ship.Read() is{SessionOpen:true,Good:true});
            Journal("Journal.3300-01-01T130000.01.log",Line("Fileheader","3300-01-01T13:00:00Z")+"\n");Directory.SetLastWriteTimeUtc(folder,DateTime.UtcNow.AddSeconds(5));True(ship.Read() is{SessionOpen:true} next&&next.SessionStartedAt!.Value.Hour==13,"a new session");
            Journal("Journal.3300-01-01T140000.01.log","not json\n");Directory.SetLastWriteTimeUtc(folder,DateTime.UtcNow.AddSeconds(9));True(ship.Read() is{SessionOpen:false,SessionStartedAt:null,Good:false});
            File.Delete(Path.Combine(folder,"Status.json"));True(ship.Read() is{Good:false});
        });
        test("Cockpit: files Elite holds open for writing can be read, and locked ones are not good",()=>
        {
            var folder=Folder();var ship=new ShipFiles(folder);var log=Path.Combine(folder,"Journal.3300-01-01T120000.01.log");var status=Path.Combine(folder,"Status.json");File.WriteAllText(status,"{\"timestamp\":\"3300-01-01T12:00:01Z\",\"event\":\"Status\",\"Flags\":16777216,\"GuiFocus\":0}");
            using(var writer=new StreamWriter(new FileStream(log,FileMode.CreateNew,FileAccess.Write,FileShare.Read))){writer.Write("{\"timestamp\":\"3300-01-01T12:00:00Z\",\"event\":\"Fileheader\"}\n");writer.Flush();if(OperatingSystem.IsWindows())True(ship.Read().Good);}
            foreach(var file in new[]{log,status}){File.AppendAllText(log,"{\"timestamp\":\"3300-01-01T12:00:02Z\",\"event\":\"Music\"}\n");using(File.Open(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None))True(!ship.Read().Good,file);True(ship.Read() is{Good:true,SessionOpen:true});}
        });
    }
}
