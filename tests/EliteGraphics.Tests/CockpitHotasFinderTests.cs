using EliteGraphics.Core.Cockpit;

/// <summary>Made-up controllers. No device is opened, and the descriptions only have the shape of real ones.</summary>
static partial class CockpitTests
{
    sealed class FakeInput : IInputPort
    {
        public int Present=1,Opened,Closed;
        public string Asked="";
        public Func<Exception?>? Refuses,Broken;
        public Action? OnFind,OnOpen,OnClose;
        /// <summary>The most that were open at one time.</summary>
        public int Most;
        public readonly Queue<InputReport> Reports=[];
        public bool Gone;
        public IReadOnlyList<FoundInput> Find(InputDevice device){Asked+=device.Id+" ";OnFind?.Invoke();return [..Enumerable.Range(1,Present).Select(x=>new FoundInput(device.Id,"made-up-"+x))];}
        public IInputConnection Open(FoundInput found){if(Refuses?.Invoke() is {} ex)throw ex;OnOpen?.Invoke();Most=Math.Max(Most,++Opened-Closed);return new Line(this);}
        sealed class Line(FakeInput owner) : IInputConnection
        {
            public bool Lost=>owner.Gone;
            public InputReport? Next()=>owner.Broken?.Invoke() is {} ex?throw ex:owner.Reports.TryDequeue(out var report)?report:null;
            public void Dispose(){owner.OnClose?.Invoke();owner.Closed++;}
        }
    }
    /// <summary>One report as Windows answers for it: nothing about what sits in another report or another collection. Collection 0 asks everywhere.</summary>
    sealed class Native(int id,(int Collection,ushort[] Down)[] groups,params (int Usage,int Collection,uint Raw)[] values) : INativeReport
    {
        public int Id=>id;
        public IReadOnlyList<ushort>? Buttons(int collection)=>groups.Where(x=>collection==0||x.Collection==collection).ToArray() is{Length:>0} all?[..all.SelectMany(x=>x.Down)]:null;
        public uint? Value(int usage,int collection)=>values.Where(x=>x.Usage==usage&&(collection==0||x.Collection==collection)).Select(x=>(uint?)x.Raw).FirstOrDefault();
    }
    /// <summary>A made-up controller of several reports behind a finder, with everything of the app in between but the reading of bytes.</summary>
    sealed class Spread : IInputPort,IInputConnection
    {
        readonly InputFeed feed;readonly ManualTime time=new();readonly InputFinder finder;
        public Spread(HidPart[] parts,params HidButtons[] buttons){feed=new(InputReports.Parts(parts),buttons);finder=new(this,time);finder.Start(InputDevices.X52ProThrottle);time.Advance(1);}
        public string Hears(params INativeReport?[] all){foreach(var x in all)feed.Hear(0,x);time.Advance(20);return Search.Show(finder.Now);}
        public IReadOnlyList<FoundInput> Find(InputDevice device)=>[new(device.Id,"made-up")];public IInputConnection Open(FoundInput found)=>this;public bool Lost=>false;public InputReport? Next()=>feed.Next();public void Dispose(){}
    }
    /// <summary>A finder on a made-up controller and a clock that only moves when told.</summary>
    sealed class Search
    {
        public readonly ManualTime Time=new();public readonly FakeInput Port=new();public readonly InputFinder Finder;public readonly List<string> Said=[];
        public Search(){Finder=new(Port,Time);Finder.Changed+=()=>Said.Add(Text);}
        public string Text=>Show(Finder.Now);
        public static string Show(FinderSnapshot x)=>$"{x.State}{(x.Held.Count>0?" held "+string.Join('+',x.Held):"")}{(x.Token==null?"":$" {x.Token}#{x.WindowsButton}{(x.StillDown?" down":"")}{(x.InTable?"":" unknown")}")}";
        public Search Start(InputDevice? device=null){Finder.Start(device??InputDevices.X52ProThrottle);Time.Advance(1);return this;}
        /// <summary>One report: what is down, then axes as Joy_ZAxis=0.5.</summary>
        public string Says(string all="",bool gap=false){var words=all.Split(' ',StringSplitOptions.RemoveEmptyEntries);Port.Reports.Enqueue(new(0,words.Where(x=>!x.Contains('=')).ToHashSet(),words.Where(x=>x.Contains('=')).Select(x=>x.Split('=')).ToDictionary(x=>x[0],x=>double.Parse(x[1],System.Globalization.CultureInfo.InvariantCulture)),gap));Time.Advance(20);return Text;}
        public string Wait(double seconds){Time.Advance(seconds*1000);return Text;}
    }

    static void HotasFinder(Action<string,Action> test)
    {
        test("HOTAS finder: nothing is looked for before Start, and only the chosen controller after it",()=>
        {
            var search=new Search();search.Wait(5);Is(search.Port.Asked,"");Is(search.Finder.Now,new());search.Finder.Retry();search.Finder.Stop();Is(search.Port.Asked,"");Is(search.Said.Count,0);
            search.Finder.Start(InputDevices.X56Stick);Is(search.Text,"Opening","before any port answers");search.Time.Advance(1);Is(search.Port.Asked,"x56-stick ");Is(search.Text,"Listening");Is(search.Finder.Now.DeviceId,"x56-stick");Is(search.Finder.Now.Found,1);Is(search.Port.Opened,1);
        });
        test("HOTAS finder: a new press is found, a release keeps it, and a later press takes its place",()=>
        {
            var search=new Search().Start();Is(search.Says(),"Listening");Is(search.Says("Joy_31"),"Seen Joy_31#31 down");Is(search.Finder.Now.InTable,true);Is(search.Says(),"Seen Joy_31#31");Is(search.Wait(30),"Seen Joy_31#31","a find does not turn into silence");
            Is(search.Says("Joy_7"),"Seen Joy_7#7 down");Is(search.Says("Joy_7 Joy_8"),"Seen Joy_8#8 down");Is(search.Says("Joy_7"),"Seen Joy_8#8","the one found is up");Is(search.Says("Joy_39"),"Seen Joy_39#39 down","beyond 32");Is(search.Says("Joy_60"),"Seen Joy_60#60 down unknown");Is(search.Says("Joy_POV1Up"),"Seen Joy_POV1Up# down");
            var before=search.Said.Count;search.Says("Joy_POV1Up");Is(search.Said.Count,before,"the same again is no news");
        });
        test("HOTAS finder: what is held at the start is named, is no find, and can be found after it was let go",()=>
        {
            var search=new Search().Start();Is(search.Says("Joy_28 Joy_7"),"HeldAtStart held Joy_28+Joy_7");Is(search.Says("Joy_28"),"HeldAtStart held Joy_28","a mode switch stays");Is(search.Says("Joy_28 Joy_7"),"Seen held Joy_28 Joy_7#7 down");Is(search.Says("Joy_7"),"Seen Joy_7#7 down");Is(search.Says("Joy_28"),"Seen Joy_28#28 down");
            search=new Search().Start();search.Says("Joy_28");Is(search.Wait(11),"NoSignal held Joy_28");Is(search.Says(),"NoSignal");
        });
        test("HOTAS finder: two new inputs in one report are not guessed between",()=>
        {
            var search=new Search().Start();search.Says();Is(search.Says("Joy_7 Joy_8"),"SeveralAtOnce");Is(search.Says("Joy_7"),"SeveralAtOnce");Is(search.Says("Joy_7 Joy_31"),"Seen Joy_31#31 down");Is(search.Says("Joy_7 Joy_31 Joy_POV1Up Joy_POV1Right"),"SeveralAtOnce","a hat between two directions");Is(search.Says("Joy_16 Joy_ZAxis=0.1"),"Seen Joy_16#16 down");Is(search.Says("Joy_17 Joy_ZAxis=0.9"),"SeveralAtOnce");
            var stick=new Search().Start(InputDevices.X56Stick);stick.Says();Is(stick.Says("Joy_POV1Left Joy_21"),"Seen Joy_POV1Left# down","one hat, told twice by the stick");Is(stick.Says(),"Seen Joy_POV1Left#");Is(stick.Says("Joy_21"),"Seen Joy_21#21 down");
        });
        test("HOTAS finder: an axis is found after a quarter of its way, counted from where it rested",()=>
        {
            var search=new Search().Start();search.Says("Joy_ZAxis=0.5 Joy_XAxis=0.49");for(var i=0;i<20;i++)Is(search.Says($"Joy_ZAxis=0.{(i%2==0?48:52)} Joy_XAxis=0.5"),"Listening","noise");Is(search.Says("Joy_ZAxis=0.74 Joy_XAxis=0.5"),"Listening");Is(search.Says("Joy_ZAxis=0.75 Joy_XAxis=0.5"),"Seen Joy_ZAxis#");
            Is(search.Says("Joy_ZAxis=0.9 Joy_XAxis=0.5"),"Seen Joy_ZAxis#");Is(search.Says("Joy_ZAxis=0.9 Joy_XAxis=0.2"),"Seen Joy_XAxis#");Is(search.Says("Joy_ZAxis=0.9 Joy_XAxis=0.2 Joy_UAxis=1"),"Seen Joy_XAxis#","an axis first heard of now");
        });
        test("HOTAS finder: ten quiet seconds are said and it listens on, two minutes end it",()=>
        {
            var search=new Search().Start();Is(search.Wait(9.9),"Listening","no report at all so far");Is(search.Wait(0.2),"NoSignal");search.Says();Is(search.Says("Joy_7"),"Seen Joy_7#7 down");Is(search.Port.Closed,0);Is(search.Wait(110),"Off Joy_7#7 down");Is(search.Port.Closed,1);var asked=search.Port.Asked;search.Wait(60);Is(search.Port.Asked,asked);
            search.Finder.Retry();search.Time.Advance(1);Is(search.Text,"Listening");Is(search.Port.Opened,2);Is(search.Wait(119),"NoSignal");Is(search.Wait(1),"Off");Is(search.Port.Closed,2);
        });
        test("HOTAS finder: no controller, two of them, a refusal and a loss each have a state, and Retry starts afresh",()=>
        {
            var search=new Search();search.Port.Present=0;Is(search.Start().Text,"NotFound");search.Port.Present=2;search.Finder.Retry();search.Time.Advance(1);Is(search.Text,"Several");Is(search.Finder.Now.Found,2);Is(search.Port.Opened,0,"neither is opened");
            search.Port.Present=1;search.Port.Refuses=()=>new System.ComponentModel.Win32Exception(5);search.Finder.Retry();search.Time.Advance(1);Is(search.Text,"Refused");search.Port.Refuses=null;search.Port.OnFind=()=>throw new IOException();search.Finder.Retry();search.Time.Advance(1);Is(search.Text,"Refused");search.Port.OnFind=null;
            search.Start();search.Says();search.Port.Reports.Enqueue(new(0,new HashSet<string>{"Joy_7"},new Dictionary<string,double>()));search.Port.Gone=true;search.Time.Advance(20);Is(search.Text,"Lost Joy_7#7 down","the last report still counts");Is(search.Port.Closed,1);search.Port.Gone=false;search.Finder.Retry();search.Time.Advance(1);Is(search.Text,"Listening","nothing of before");
            search.Port.Broken=()=>new InvalidOperationException();search.Time.Advance(20);Is(search.Text,"Lost");Is(search.Port.Closed,2);
        });
        test("HOTAS finder: Stop, Dispose and another Start give the controller back, and late reports say nothing",()=>
        {
            var search=new Search().Start();search.Says();search.Says("Joy_7");search.Finder.Stop();Is(search.Text,"Off");search.Port.Reports.Enqueue(new(0,new HashSet<string>{"Joy_8"},new Dictionary<string,double>()));search.Time.Advance(50);Is(search.Text,"Off");Is(search.Port.Closed,1);
            search.Start();search.Start(InputDevices.X56Stick);Is(search.Port.Opened-search.Port.Closed,1);Is(search.Finder.Now.DeviceId,"x56-stick");search.Finder.Dispose();search.Time.Advance(1);Is(search.Port.Opened,search.Port.Closed);search.Finder.Start(InputDevices.X56Stick);search.Finder.Retry();search.Time.Advance(100);Is(search.Text,"Off");Is(search.Port.Opened,search.Port.Closed);
            // Stop from inside the news itself.
            var nested=new Search();nested.Finder.Changed+=()=>{if(nested.Finder.Now.State==FinderState.Seen)nested.Finder.Stop();};nested.Start();nested.Says();nested.Says("Joy_7");nested.Time.Advance(50);Is(nested.Text,"Off");Is(nested.Port.Closed,1);
        });
        test("HOTAS finder: nothing else is opened before the driver of the search before has answered, and then the new one goes on by itself",()=>
        {
            foreach(var stuck in new[]{"find","refusal","open","next","dispose"})foreach(var ends in new[]{"start","stop","deadline"})
            {
                using var there=new ManualResetEventSlim();using var go=new ManualResetEventSlim();var search=new Search();var port=search.Port;var where=stuck+" "+ends;void Hang(){port.OnFind=port.OnOpen=port.OnClose=null;port.Broken=null;there.Set();go.Wait(10_000);}
                if(stuck=="find")port.OnFind=Hang;else if(stuck=="refusal")port.OnFind=()=>{Hang();throw new IOException();};else if(stuck=="open")port.OnOpen=Hang;else if(stuck=="next")port.Broken=()=>{Hang();return null;};else port.OnClose=Hang;
                search.Finder.Start(InputDevices.X56Stick);Task? driver=null;if(stuck!="dispose"){driver=Task.Run(()=>search.Time.Advance(1));True(there.Wait(5000));}else search.Time.Advance(1);
                var watch=System.Diagnostics.Stopwatch.StartNew();
                if(ends=="stop"){search.Finder.Stop();Is(search.Text,"Off",where);}else if(ends=="deadline"){if(stuck=="dispose"){driver=Task.Run(()=>search.Time.Advance(120_000));True(there.Wait(5000));}else search.Time.Advance(120_000);Is(search.Text,"Off",where);}
                if(stuck=="dispose"&&ends!="deadline"){if(ends=="start")search.Finder.Start(InputDevices.X56Stick);driver=Task.Run(()=>search.Time.Advance(1));True(there.Wait(5000));}
                if(stuck=="dispose"&&ends=="start"){search.Time.Advance(50);Is(search.Text,"Releasing","it began before the driver was slow");}
                var opened=port.Opened;search.Finder.Start(InputDevices.X52ProThrottle);Is(search.Text,"Releasing",where);Is(search.Finder.Now.DeviceId,"x52pro-throttle");search.Time.Advance(5000);Is(search.Text,"Releasing",where);Is(port.Opened,opened,where);var asked=port.Asked;
                // Again and again changes nothing, and Stop answers at once.
                search.Finder.Retry();search.Finder.Retry();search.Time.Advance(1000);Is(search.Text,"Releasing");search.Finder.Stop();Is(search.Text,"Off");search.Finder.Start(InputDevices.X56Stick);search.Time.Advance(1000);Is(search.Text,"Releasing");Is(port.Asked,asked,"no question to the port either");True(watch.ElapsedMilliseconds<5000);
                go.Set();True(driver!.Wait(5000));search.Time.Advance(50);Is(search.Text,"Listening",where);True(search.Said.All(x=>x!="Refused"),"what the old one is told is no news");Is(port.Opened-port.Closed,1,where);Is(search.Finder.Now.DeviceId,"x56-stick");search.Says();Is(search.Says("Joy_1"),"Seen Joy_1#1 down");
                search.Finder.Retry();search.Time.Advance(1);Is(search.Text,"Listening","a normal restart");Is(port.Opened-port.Closed,1);Is(port.Most,1,"never two");search.Finder.Dispose();search.Time.Advance(50);Is(port.Opened,port.Closed);
            }
            // The wait counts: after two minutes the new one is over too, and opens nothing when the driver answers at last.
            using var busy=new ManualResetEventSlim();using var free=new ManualResetEventSlim();var late=new Search();late.Port.OnOpen=()=>{late.Port.OnOpen=null;busy.Set();free.Wait(10_000);};late.Finder.Start(InputDevices.X56Stick);var held=Task.Run(()=>late.Time.Advance(1));True(busy.Wait(5000));late.Finder.Start(InputDevices.X52ProThrottle);late.Time.Advance(119_000);Is(late.Text,"Releasing");late.Time.Advance(1000);Is(late.Text,"Off");free.Set();True(held.Wait(5000));late.Time.Advance(1000);Is(late.Text,"Off");Is(late.Port.Opened,1);Is(late.Port.Closed,1);
        });
        test("HOTAS finder: with the clock of the system a hanging driver holds up nobody, and its late answer is thrown away",()=>
        {
            using var there=new ManualResetEventSlim();using var go=new ManualResetEventSlim();var port=new FakeInput();port.OnFind=()=>{there.Set();go.Wait(10_000);};var finder=new InputFinder(port,TimeProvider.System);
            finder.Start(InputDevices.X56Stick);True(there.Wait(5000));Is(finder.Now.State,FinderState.Opening);var watch=System.Diagnostics.Stopwatch.StartNew();finder.Stop();Is(finder.Now.State,FinderState.Off);port.OnFind=null;finder.Start(InputDevices.X52Throttle);Is(finder.Now.State,FinderState.Releasing);True(watch.ElapsedMilliseconds<1000);Thread.Sleep(200);Is(port.Opened,0);
            go.Set();True(SpinWait.SpinUntil(()=>finder.Now.State==FinderState.Listening,5000));Is(finder.Now.DeviceId,"x52-throttle");Is(port.Opened,1,"the late one is not opened");for(var i=0;i<20;i++)finder.Retry();True(SpinWait.SpinUntil(()=>finder.Now.State==FinderState.Listening,5000));Is(port.Most,1);finder.Dispose();True(SpinWait.SpinUntil(()=>port.Closed==port.Opened,5000));
        });
        test("HOTAS finder: two minutes after Start it is over, whatever the driver does, and the controller is given back when it answers",()=>
        {
            foreach(var stuck in new[]{"find","open","next"})
            {
                using var there=new ManualResetEventSlim();using var go=new ManualResetEventSlim();var search=new Search();void Hang(){there.Set();go.Wait(10_000);}if(stuck=="find")search.Port.OnFind=Hang;else if(stuck=="open")search.Port.OnOpen=Hang;else search.Port.Broken=()=>{Hang();return null;};
                search.Finder.Start(InputDevices.X56Stick);var driver=Task.Run(()=>search.Time.Advance(1));True(there.Wait(5000));search.Time.Advance(119_000);Is(search.Text,"Opening",stuck);search.Time.Advance(1100);Is(search.Text,"Off",stuck);Is(search.Port.Closed,0);
                go.Set();True(driver.Wait(5000));search.Time.Advance(50);Is(search.Text,"Off",stuck);Is(search.Port.Closed,stuck=="find"?0:1,stuck);Is(search.Port.Opened,search.Port.Closed);search.Port.OnFind=search.Port.OnOpen=null;search.Port.Broken=null;search.Finder.Retry();search.Time.Advance(1);Is(search.Text,"Listening");search.Finder.Dispose();
            }
            // Reports without end: each step takes some and leaves the rest.
            var busy=new Search().Start();var taken=0;var most=0;busy.Port.Broken=()=>{most=Math.Max(most,++taken);busy.Port.Reports.Enqueue(new(0,new HashSet<string>{"Joy_7"},new Dictionary<string,double>()));return taken>5000?new IOException():null;};for(var i=0;i<20;i++){taken=0;busy.Time.Advance(15);}True(most is >0 and <5000);Is(busy.Text,"HeldAtStart held Joy_7");busy.Port.Broken=()=>{busy.Port.Reports.Enqueue(new(0,new HashSet<string>(),new Dictionary<string,double>()));return null;};busy.Time.Advance(120_000);Is(busy.Text,"Off");Is(busy.Port.Closed,1);
        });
        test("HOTAS finder: a report after a gap is a new start, and no press or move",()=>
        {
            var search=new Search().Start();search.Says("Joy_ZAxis=0.1");Is(search.Says("Joy_7 Joy_ZAxis=0.9",gap:true),"HeldAtStart held Joy_7");Is(search.Says("Joy_7 Joy_ZAxis=0.8"),"HeldAtStart held Joy_7","it rests where the gap left it");Is(search.Says("Joy_7 Joy_8 Joy_ZAxis=0.8"),"Seen held Joy_7 Joy_8#8 down");Is(search.Says("Joy_8 Joy_9 Joy_ZAxis=0.8",gap:true),"Seen held Joy_9 Joy_8#8 down","what was found stays found");Is(search.Says("Joy_9 Joy_ZAxis=0.8",gap:true),"Seen held Joy_9 Joy_8#8");
        });
        test("HOTAS finder: a placed control is in the table, and a find changes no draft or file",()=>
        {
            var root=Folder();var store=new CockpitStore(root);var search=new Search().Start(InputDevices.With(InputDevices.X52ProThrottle,[new("x52pro-throttle","Joy_45","MFD.RESET")]));search.Says();Is(search.Says("Joy_45"),"Seen Joy_45#45 down");Is(store.Hotas,new());Is(Files(root).Length,0);
            True(typeof(InputFinder).GetFields(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public).All(x=>x.FieldType!=typeof(CockpitStore)&&x.FieldType!=typeof(CockpitPorts)&&x.FieldType!=typeof(string)));
        });
        test("HOTAS finder: without ports nothing is found and nothing opens",()=>
        {
            Is(CockpitPorts.None.Input.Find(InputDevices.X56Stick).Count,0);Throws<IOException>(()=>CockpitPorts.None.Input.Open(new("x56-stick","x")));var finder=new InputFinder(CockpitPorts.None.Input,TimeProvider.System);finder.Start(InputDevices.X56Stick);True(SpinWait.SpinUntil(()=>finder.Now.State==FinderState.NotFound,5000));
        });
        // Usage, last usage, bits, lowest, highest. Made up in the shape the public report formats describe.
        HidPart Part(int usage,int bits,int max,int min=0,int last=0,int page=1)=>new(page,usage,last==0?usage:last,bits,min,max);
        test("HOTAS input: each axis and the hat of a description get Elite's word",()=>
        {
            static string Words(params HidPart[] all)=>string.Join(' ',InputReports.Parts(all).Select(x=>$"{x.Usage:X}={x.Token}"));
            Is(Words(Part(0x30,10,1023),Part(0x31,10,1023),Part(0x35,10,1023),Part(0x32,8,255),Part(0x33,8,255),Part(0x34,8,255),Part(0x36,8,255),Part(0x39,4,8,1)),"30=Joy_XAxis 31=Joy_YAxis 35=Joy_RZAxis 32=Joy_ZAxis 33=Joy_RXAxis 34=Joy_RYAxis 36=Joy_UAxis 39=");
            Is(Words(Part(0x30,16,65535,last:0x35)),"30=Joy_XAxis 31=Joy_YAxis 32=Joy_ZAxis 33=Joy_RXAxis 34=Joy_RYAxis 35=Joy_RZAxis","one range for all");Is(Words(Part(0x37,8,255),Part(0x36,8,255),Part(0x38,8,255)),"37=Joy_UAxis 36=Joy_VAxis");Is(Words(Part(0x24,4,15),Part(0x30,8,255,page:5),Part(1,1,1,page:9),Part(0x30,0,0)),"","a mouse nub and a vendor's own values have none");
            True(InputReports.IsJoystick(1,4)&&InputReports.IsJoystick(1,5)&&InputReports.IsJoystick(1,8));foreach(var (page,usage) in new[]{(1,2),(1,6),(1,1),(12,1),(0xFF00,4),(9,4)})True(!InputReports.IsJoystick(page,usage),$"{page} {usage}");
            Is(string.Join(' ',InputReports.Hardware(InputDevices.X52Throttle)),"vid_06a3&pid_0255 vid_06a3&pid_075c");Is(InputReports.Hardware(InputDevices.X52ProThrottle).Single(),"vid_06a3&pid_0762");Is(InputReports.Hardware(InputDevices.X56Stick).Single(),"vid_0738&pid_2221");
        });
        test("HOTAS input: a report gives buttons by number, axes from 0 to 1 and the hat in four directions",()=>
        {
            string Read(HidPart part,uint raw){var read=new InputReader(InputReports.Parts([part]),[]).Take(5,new Native(0,[],(part.Usage,0,raw)))!;return string.Join(' ',read.Down.Order(StringComparer.Ordinal).Concat(read.Axes.Select(x=>x.Key+"="+x.Value.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture))));}
            var buttons=new InputReader([],[new(1,39)]).Take(5,new Native(0,[(0,[1,31,39])]))!;Is(buttons.At,5);True(buttons.Down.SetEquals(["Joy_1","Joy_31","Joy_39"]));
            Is(Read(Part(0x30,10,1023),0),"Joy_XAxis=0");Is(Read(Part(0x30,10,1023),1023),"Joy_XAxis=1");Is(Read(Part(0x32,8,255),51),"Joy_ZAxis=0.2");Is(Read(Part(0x30,16,-1),0xFFFF),"Joy_XAxis=1","a top written as -1");Is(Read(Part(0x30,8,127,-128),0x80),"Joy_XAxis=0","signed");Is(Read(Part(0x30,8,127,-128),0x7F),"Joy_XAxis=1");Is(Read(Part(0x30,8,200,100),250),"Joy_XAxis=1","outside its range");
            foreach(var (min,centre) in new[]{(1,0u),(0,8u),(0,15u)})
            {
                var names=new[]{"Up","Right Up","Right","Down Right","Down","Down Left","Left","Left Up"};for(var i=0;i<8;i++)Is(Read(Part(0x39,4,min+7,min),(uint)(min+i)),string.Join(' ',names[i].Split(' ').Select(x=>"Joy_POV1"+x)),"hat "+i);Is(Read(Part(0x39,4,min+7,min),centre),"","centred");
            }
            for(var i=0;i<4;i++)Is(Read(Part(0x39,4,3),(uint)i),"Joy_POV1"+new[]{"Up","Right","Down","Left"}[i],"a hat of four");
        });
        // Report 1 has the buttons, 2 an axis and the hat, 3 something of the vendor's own.
        Spread Split()=>new([Part(0x32,8,255) with{Report=2},Part(0x39,4,7) with{Report=2}],new HidButtons(1,39,1));
        static Native Pressed(params ushort[] down)=>new(1,[(0,down)]);static Native Turned(uint axis,uint hat=15)=>new(2,[],(0x32,0,axis),(0x39,0,hat));
        test("HOTAS input: a device that spreads its controls over several reports is heard as one",()=>
        {
            var stick=Split();Is(stick.Hears(Pressed(28)),"HeldAtStart held Joy_28");Is(stick.Hears(Turned(100)),"HeldAtStart held Joy_28","the axis report does not let the switch go");Is(stick.Hears(Pressed(28)),"HeldAtStart held Joy_28","and it is no new press after it");
            Is(stick.Hears(Pressed(28,7)),"Seen held Joy_28 Joy_7#7 down");Is(stick.Hears(Turned(105)),"Seen held Joy_28 Joy_7#7 down","still down while the axis speaks");Is(stick.Hears(Pressed(28,7),Turned(110),Pressed(28,7)),"Seen held Joy_28 Joy_7#7 down");Is(stick.Hears(Turned(110),Pressed(28)),"Seen held Joy_28 Joy_7#7");
            Is(stick.Hears(Turned(200)),"Seen held Joy_28 Joy_ZAxis#","an axis moves in a report without buttons");Is(stick.Hears(Turned(200,2)),"Seen held Joy_28 Joy_POV1Right# down");Is(stick.Hears(Pressed(28)),"Seen held Joy_28 Joy_POV1Right# down","the button report says nothing of the hat");Is(stick.Hears(Turned(200)),"Seen held Joy_28 Joy_POV1Right#");
            Is(stick.Hears(new Native(3,[(0,[9])],(0x32,0,0))),"Seen held Joy_28 Joy_POV1Right#","a report nobody described");Is(stick.Hears(Pressed()),"Seen Joy_POV1Right#");Is(stick.Hears(Pressed(31)),"Seen Joy_31#31 down");
        });
        test("HOTAS input: what is down when a report is first heard, or heard again after a gap, is no press",()=>
        {
            var late=Split();Is(late.Hears(Turned(100)),"Listening");Is(late.Hears(Pressed(28)),"HeldAtStart held Joy_28","the switch stood so before");Is(late.Hears(Pressed(28,7)),"Seen held Joy_28 Joy_7#7 down");var hat=Split();hat.Hears(Pressed());Is(hat.Hears(Turned(100,0)),"HeldAtStart held Joy_POV1Up");Is(hat.Hears(Turned(100),Turned(100,0)),"Seen Joy_POV1Up# down");
            // Windows refuses the buttons of one report. Nothing is taken for let go, and what it says next is where it starts from.
            var odd=Split();odd.Hears(Pressed(),Turned(100));Is(odd.Hears(Pressed(7)),"Seen Joy_7#7 down");Is(odd.Hears(new Native(1,[])),"Seen Joy_7#7 down");Is(odd.Hears(Pressed(7,8)),"Seen held Joy_8 Joy_7#7 down");Is(odd.Hears(Pressed(8)),"Seen held Joy_8 Joy_7#7");Is(odd.Hears(Pressed(),Pressed(8)),"Seen Joy_8#8 down");
            Is(odd.Hears(null,Pressed(9)),"Seen held Joy_9 Joy_8#8","a report of the wrong length");Is(odd.Hears(null,Turned(200)),"Seen held Joy_9 Joy_8#8","an axis that moved unheard");Is(odd.Hears(Pressed(9),Turned(255)),"Seen held Joy_9 Joy_8#8");Is(odd.Hears(Turned(100)),"Seen held Joy_9 Joy_ZAxis#");
            // More than the queue holds, while nobody takes it.
            var slow=Split();slow.Hears(Pressed(),Turned(100));Is(slow.Hears([..Enumerable.Repeat(Pressed(),InputQueue.Limit),Pressed(7)]),"Seen Joy_7#7 down","only the oldest went");Is(slow.Hears([Pressed(),..Enumerable.Repeat(Pressed(7,8),InputQueue.Limit)]),"Seen held Joy_8 Joy_7#7 down","nobody saw 8 go down");
        });
        test("HOTAS input: collections of one report keep their own buttons and sliders apart",()=>
        {
            var parts=InputReports.Parts([Part(0x36,8,255) with{Collection=1},Part(0x36,8,255) with{Collection=2},Part(0x30,8,255) with{Collection=2},Part(0x30,8,255) with{Collection=3}]);Is(string.Join(' ',parts.Select(x=>$"{x.Token}@{x.Collection}")),"Joy_UAxis@1 Joy_VAxis@2 Joy_XAxis@2");
            var read=new InputReader(parts,[new(1,8,0,1),new(9,16,0,2)]).Take(5,new Native(0,[(1,[3]),(2,[9,20])],(0x36,1,0),(0x36,2,255),(0x30,2,51),(0x30,3,255)))!;Is(string.Join(' ',read.Down.Order(StringComparer.Ordinal)),"Joy_3 Joy_9","only what its group describes");Is(string.Join(' ',read.Axes.OrderBy(x=>x.Key).Select(x=>x.Key+"="+x.Value.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture))),"Joy_UAxis=0 Joy_VAxis=1 Joy_XAxis=0.2");
            // Windows answers for the second collection only. The first one is still unheard then.
            var half=new InputReader([],[new(1,8,0,1),new(1,8,0,2)]);True(half.Take(5,new Native(0,[(2,[3])]))!.AfterGap);var both=half.Take(6,new Native(0,[(1,[5]),(2,[3])]))!;True(both.AfterGap&&both.Down.SetEquals(["Joy_3","Joy_5"]));True(!half.Take(7,new Native(0,[(1,[]),(2,[3])]))!.AfterGap);
        });
        test("HOTAS input: Windows lists devices by model, and its descriptions have the size this app reads",()=>
        {
            Is(System.Runtime.InteropServices.Marshal.SizeOf<Hid.HidCaps>(),64);Is(System.Runtime.InteropServices.Marshal.SizeOf<Hid.HidValue>(),72);Is(System.Runtime.InteropServices.Marshal.SizeOf<Hid.HidButton>(),72);
            // A model that does not exist, so nothing can be opened.
            WindowsOnly();Is(Hid.Paths("vid_ffff&pid_ffff").Length,0);
        });
        test("HOTAS input: a slow reader loses the oldest reports and learns of it",()=>
        {
            var queue=new InputQueue();InputReport At(long at)=>new(at,new HashSet<string>(),new Dictionary<string,double>());for(var i=0;i<InputQueue.Limit+3;i++)queue.Add(At(i));var first=queue.Next()!;Is(first.At,3);True(first.AfterGap);True(!queue.Next()!.AfterGap);var left=0;while(queue.Next()!=null)left++;Is(left,InputQueue.Limit-2);
        });
    }
}
