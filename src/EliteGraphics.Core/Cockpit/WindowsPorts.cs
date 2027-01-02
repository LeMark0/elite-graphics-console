using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace EliteGraphics.Core.Cockpit;

/// <summary>Reads the panel's HID reports. Opens it for reading only, so it cannot set the lamps.</summary>
sealed class WindowsPanel(TimeProvider clock) : IPanelPort
{
    static string Hardware(DeviceType device)=>device==DeviceTypes.Pz55?"vid_06a3&pid_0d67":throw new NotSupportedException();

    public int Count(DeviceType device)=>Find(device).Length;
    public IPanelConnection Open(DeviceType device)=>Find(device) is [var path]?new Connection(path,clock):throw new IOException("Expected exactly one panel.");

    static string[] Find(DeviceType device)=>Hid.Paths(Hardware(device));

    sealed class Connection : IPanelConnection
    {
        readonly PanelQueue reports=new();
        readonly TimeProvider clock;
        readonly Task reader;
        readonly CancellationTokenSource stop=new();
        readonly FileStream stream;
        volatile bool lost;

        public Connection(string path,TimeProvider clock)
        {
            this.clock=clock;
            var handle=Hid.Open(path,Hid.Read);
            try
            {
                if(ReportLength(handle)!=4)throw new IOException("Unexpected panel report length.");
                stream=new(handle,FileAccess.Read,1,true);
            }
            catch{handle.Dispose();throw;}
            reader=ReadAll();
        }
        public bool Lost=>lost;
        public PanelReport? Next()=>reports.Next();
        async Task ReadAll()
        {
            var report=new byte[4];
            try
            {
                while(true)
                {
                    var count=await stream.ReadAsync(report,stop.Token).ConfigureAwait(false);
                    if(count==0)break;
                    if(PanelReports.Decode(report.AsSpan(0,count)) is {} positions)reports.Add(clock.GetTimestamp(),positions);
                }
            }
            catch(Exception ex) when(ex is IOException or OperationCanceledException or ObjectDisposedException or UnauthorizedAccessException){}
            lost=true;
        }
        /// <summary>Waits a moment for the reader. One that a driver keeps is left to end by itself, and cleans up then.</summary>
        public void Dispose()
        {
            stop.Cancel();stream.Dispose();
            if(reader.Wait(200))stop.Dispose();else reader.ContinueWith(_=>stop.Dispose(),TaskScheduler.Default);
        }
    }

    static int ReportLength(SafeFileHandle handle){var data=Hid.Describe(handle);try{return Hid.Caps(data).InputReportByteLength;}finally{Hid.Forget(data);}}
}

/// <summary>Windows' own reading of HID devices. Nothing here can write to one.</summary>
static class Hid
{
    public const uint Query=0,Read=0x80000000;
    /// <summary>Present HID interfaces of one vendor and product, written vid_xxxx&amp;pid_xxxx.</summary>
    public static string[] Paths(string hardware)
    {
        HidD_GetHidGuid(out var hid);
        for(var attempt=0;attempt<5;attempt++)
        {
            Check(CM_Get_Device_Interface_List_SizeW(out var length,ref hid,0,0));
            var buffer=new char[length];var result=CM_Get_Device_Interface_ListW(ref hid,0,buffer,length,0);
            if(result==0x1A)continue; // The list grew in between.
            Check(result);
            return new string(buffer).Split('\0',StringSplitOptions.RemoveEmptyEntries).Where(x=>x.Contains(hardware+"#",StringComparison.OrdinalIgnoreCase)||x.Contains(hardware+"&",StringComparison.OrdinalIgnoreCase)).ToArray();
        }
        throw new IOException("The device list keeps changing.");
    }
    static void Check(uint result){if(result!=0)throw new IOException($"Device list error 0x{result:x}.");}

    /// <summary>Shared with everyone. Query can ask what the device is and cannot read it.</summary>
    public static SafeFileHandle Open(string path,uint access)
    {
        var handle=CreateFileW(path,access,3,0,3,0x40000000,0);
        if(!handle.IsInvalid)return handle;
        var error=Marshal.GetLastPInvokeError();handle.Dispose();throw new Win32Exception(error);
    }
    /// <summary>The device's own description. Forget gives it back.</summary>
    public static nint Describe(SafeFileHandle handle)=>HidD_GetPreparsedData(handle,out var data)!=0?data:throw new Win32Exception(Marshal.GetLastPInvokeError());
    public static void Forget(nint data)=>HidD_FreePreparsedData(data);
    public static HidCaps Caps(nint data)=>HidP_GetCaps(data,out var caps)==fine?caps:throw new IOException("The device did not describe itself.");
    public static HidValue[] Values(nint data)
    {
        var count=Caps(data).NumberInputValueCaps;if(count==0)return [];
        var all=new HidValue[count];return HidP_GetValueCaps(0,all,ref count,data)==fine?all[..count]:throw new IOException("The device did not describe its axes.");
    }
    public static HidButton[] Buttons(nint data)
    {
        var count=Caps(data).NumberInputButtonCaps;if(count==0)return [];
        var all=new HidButton[count];return HidP_GetButtonCaps(0,all,ref count,data)==fine?all[..count]:throw new IOException("The device did not describe its buttons.");
    }
    /// <summary>What Windows says about one report. Collection 0 is the device as a whole, so there it looks everywhere.</summary>
    public sealed class Report(nint data,byte[] bytes) : INativeReport
    {
        // Windows puts the ID in front, and a 0 when the device has none.
        public int Id=>bytes[0];
        public IReadOnlyList<ushort>? Buttons(int collection)
        {
            var count=HidP_MaxUsageListLength(0,9,data);var all=new ushort[count];return HidP_GetUsages(0,9,(ushort)collection,all,ref count,data,bytes,(uint)bytes.Length)==fine?all[..(int)count]:null;
        }
        public uint? Value(int usage,int collection)=>HidP_GetUsageValue(0,1,(ushort)collection,(ushort)usage,out var value,data,bytes,(uint)bytes.Length)==fine?value:null;
    }

    const int fine=0x00110000;
    // HIDP_CAPS is 64 bytes, HIDP_VALUE_CAPS and HIDP_BUTTON_CAPS are 72. Only what is used is named.
    [StructLayout(LayoutKind.Explicit,Size=64)] public struct HidCaps{[FieldOffset(0)]public ushort Usage;[FieldOffset(2)]public ushort UsagePage;[FieldOffset(4)]public ushort InputReportByteLength;[FieldOffset(46)]public ushort NumberInputButtonCaps;[FieldOffset(48)]public ushort NumberInputValueCaps;}
    /// <summary>Usage is the first one of a range.</summary>
    [StructLayout(LayoutKind.Explicit,Size=72)] public struct HidValue{[FieldOffset(0)]public ushort UsagePage;[FieldOffset(2)]public byte ReportId;[FieldOffset(6)]public ushort Collection;[FieldOffset(12)]public byte IsRange;[FieldOffset(18)]public ushort BitSize;[FieldOffset(40)]public int LogicalMin;[FieldOffset(44)]public int LogicalMax;[FieldOffset(56)]public ushort Usage;[FieldOffset(58)]public ushort LastUsage;}
    [StructLayout(LayoutKind.Explicit,Size=72)] public struct HidButton{[FieldOffset(0)]public ushort UsagePage;[FieldOffset(2)]public byte ReportId;[FieldOffset(6)]public ushort Collection;[FieldOffset(12)]public byte IsRange;[FieldOffset(56)]public ushort Usage;[FieldOffset(58)]public ushort LastUsage;}
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("hid.dll",SetLastError=true)] static extern byte HidD_GetPreparsedData(SafeFileHandle handle,out nint data);
    [DllImport("hid.dll")] static extern byte HidD_FreePreparsedData(nint data);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(nint data,out HidCaps caps);
    [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int kind,[Out] HidValue[] caps,ref ushort count,nint data);
    [DllImport("hid.dll")] static extern int HidP_GetButtonCaps(int kind,[Out] HidButton[] caps,ref ushort count,nint data);
    [DllImport("hid.dll")] static extern uint HidP_MaxUsageListLength(int kind,ushort page,nint data);
    [DllImport("hid.dll")] static extern int HidP_GetUsages(int kind,ushort page,ushort collection,[Out] ushort[] usages,ref uint count,nint data,byte[] report,uint length);
    [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int kind,ushort page,ushort collection,ushort usage,out uint value,nint data,byte[] report,uint length);
    [DllImport("cfgmgr32.dll",ExactSpelling=true)] static extern uint CM_Get_Device_Interface_List_SizeW(out uint length,ref Guid guid,nint device,uint flags);
    [DllImport("cfgmgr32.dll",ExactSpelling=true,CharSet=CharSet.Unicode)] static extern uint CM_Get_Device_Interface_ListW(ref Guid guid,nint device,[Out] char[] buffer,uint length,uint flags);
    [DllImport("kernel32.dll",ExactSpelling=true,CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFileW(string path,uint access,uint share,nint security,uint disposition,uint flags,nint template);
}

/// <summary>Reads the joystick part of a controller through the device's own description. Opens it for reading only and shared, and sends nothing.</summary>
sealed class WindowsInput(TimeProvider clock) : IInputPort
{
    public IReadOnlyList<FoundInput> Find(InputDevice device)=>[..InputReports.Hardware(device).SelectMany(Hid.Paths).Distinct(StringComparer.OrdinalIgnoreCase).Where(IsJoystick).Select(x=>new FoundInput(device.Id,x))];
    static bool IsJoystick(string path)
    {
        using var handle=Hid.Open(path,Hid.Query);var data=Hid.Describe(handle);
        try{var caps=Hid.Caps(data);return InputReports.IsJoystick(caps.UsagePage,caps.Usage);}finally{Hid.Forget(data);}
    }
    public IInputConnection Open(FoundInput found)=>IsJoystick(found.Path)?new Connection(found.Path,clock):throw new IOException("This is not the joystick part of a controller.");

    sealed class Connection : IInputConnection
    {
        readonly InputFeed feed;
        readonly CancellationTokenSource stop=new();
        readonly FileStream stream;
        readonly Task reader;
        volatile bool lost;
        public Connection(string path,TimeProvider clock)
        {
            var handle=Hid.Open(path,Hid.Read);nint data=0;
            try
            {
                data=Hid.Describe(handle);var length=Hid.Caps(data).InputReportByteLength;if(length is 0 or >4096)throw new IOException("Unexpected report length.");
                var parts=InputReports.Parts(Hid.Values(data).Select(x=>new HidPart(x.UsagePage,x.Usage,x.IsRange!=0?x.LastUsage:x.Usage,x.BitSize,x.LogicalMin,x.LogicalMax,x.ReportId,x.Collection)).ToArray());
                var buttons=Hid.Buttons(data).Where(x=>x.UsagePage==9).Select(x=>new HidButtons(x.Usage,x.IsRange!=0?x.LastUsage:x.Usage,x.ReportId,x.Collection)).ToArray();
                feed=new(parts,buttons);stream=new(handle,FileAccess.Read,1,true);reader=ReadAll(data,length,clock);
            }
            catch{if(data!=0)Hid.Forget(data);handle.Dispose();throw;}
        }
        public bool Lost=>lost;
        public InputReport? Next()=>feed.Next();
        async Task ReadAll(nint data,int length,TimeProvider clock)
        {
            // The first read would otherwise run on the caller's thread.
            await Task.Yield();var report=new byte[length];
            try
            {
                while(await stream.ReadAsync(report,stop.Token).ConfigureAwait(false) is var count&&count>0)feed.Hear(clock.GetTimestamp(),count==length?new Hid.Report(data,report):null);
            }
            catch(Exception ex) when(ex is IOException or OperationCanceledException or ObjectDisposedException or UnauthorizedAccessException){}
            finally{lost=true;Hid.Forget(data);}
        }
        /// <summary>Returns when the last read has ended, however long a driver keeps it. Only then is the controller given back, and InputFinder opens no other one before.</summary>
        public void Dispose(){stop.Cancel();stream.Dispose();reader.Wait();stop.Dispose();}
    }
}

/// <summary>
/// Uses the pilot's own vJoy installation. Never installs, configures or resets it.
/// vJoy answers "own" for the process that took a device and "busy" for any other, so our own device never looks busy. It cannot tell two users inside one process apart.
/// </summary>
sealed class WindowsJoystick : IJoystickPort
{
    const int own=0,free=1,busy=2;
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate bool Enabled();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate bool Match(out ushort library,out ushort driver);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int About(uint device);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate bool Acquire(uint device);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Relinquish(uint device);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate bool SetButton(bool down,uint device,byte button);
    sealed record Library(Enabled Enabled,Match Match,About Status,About Buttons,Acquire Acquire,Relinquish Relinquish,SetButton Set);

    static readonly string[] exports=["vJoyEnabled","DriverMatch","GetVJDStatus","GetVJDButtonNumber","AcquireVJD","RelinquishVJD","SetBtn"];
    // One for the whole process: the module stays loaded for as long as the app runs, whoever asks.
    static readonly TrustedLibrary module=new(DllPath(),exports);
    static readonly Lock gate=new();
    static Library? library;
    // vJoy's library fills a table of devices while it answers, without a lock of its own. Releasing a button never waits here.
    static readonly OneAtATime questions=new(TimeSpan.FromSeconds(1));

    static string DllPath()=>Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) is{Length:>0} programs?Path.Combine(programs,"vJoy","x64","vJoyInterface.dll"):"";
    static Library? Load()
    {
        lock(gate)
        {
            if(library!=null)return library;
            if(module.Get() is not {} found)return null;
            T Get<T>(string name) where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(found[name]);
            return library=new(Get<Enabled>("vJoyEnabled"),Get<Match>("DriverMatch"),Get<About>("GetVJDStatus"),Get<About>("GetVJDButtonNumber"),Get<Acquire>("AcquireVJD"),Get<Relinquish>("RelinquishVJD"),Get<SetButton>("SetBtn"));
        }
    }

    public VJoyInfo Find()=>questions.Ask(Look);
    static VJoyInfo Look()
    {
        if(Load() is not {} vjoy)return new(VJoyState.NotInstalled,0,0);
        if(!vjoy.Enabled())return new(VJoyState.Disabled,0,0);
        if(!vjoy.Match(out _,out _))return new(VJoyState.VersionMismatch,0,0);
        return Choose(Enumerable.Range(1,16).Select(x=>(x,vjoy.Status((uint)x))).Where(x=>x.Item2 is own or free or busy).Select(x=>(x.x,x.Item2,vjoy.Buttons((uint)x.x))).ToArray());
    }
    internal static VJoyInfo Choose(IReadOnlyList<(int Device,int Status,int Buttons)> found)=>found switch
    {
        []=>new(VJoyState.NoDevice,0,0),
        [var one]=>new(one.Buttons>VJoyInfo.Readable?VJoyState.TooManyButtons:one.Status==busy?VJoyState.Busy:VJoyState.Ready,one.Device,Math.Max(0,one.Buttons)),
        _=>new(VJoyState.Ambiguous,0,0)
    };
    public IReadOnlySet<int>? Down(int device)=>ReadBack(Slot());

    public IJoystickConnection Open(int device)=>questions.Ask(()=>Take(device));
    static Connection Take(int device)
    {
        var vjoy=Load()??throw new IOException("vJoy is not installed.");var slot=Slot();
        if(vjoy.Buttons((uint)device)>VJoyInfo.Readable)throw new IOException("This vJoy device has more buttons than can be read back.");
        if(vjoy.Status((uint)device)!=free||!vjoy.Acquire((uint)device))throw new IOException("The vJoy device is in use.");
        return new Connection(vjoy,(uint)device,slot);
    }

    sealed class Connection(Library vjoy,uint device,uint slot) : IJoystickConnection
    {
        public bool Owned=>vjoy.Status(device)==own;
        public IReadOnlySet<int>? Down()=>ReadBack(slot);
        public bool Set(int button,bool down)=>button is >=1 and <=VJoyInfo.Readable&&vjoy.Set(down,device,(byte)button);
        public void Dispose()=>vjoy.Relinquish(device);
    }

    /// <summary>Windows reads back the first 32 buttons only.</summary>
    static IReadOnlySet<int>? ReadBack(uint slot)
    {
        var info=new JoyInfo{Size=52,Flags=0x80};
        return joyGetPosEx(slot,ref info)==0?Enumerable.Range(1,VJoyInfo.Readable).Where(x=>(info.Buttons>>(x-1)&1)==1).ToHashSet():null;
    }
    static uint Slot()
    {
        var slots=Enumerable.Range(0,(int)joyGetNumDevs()).Select(x=>(uint)x).Where(x=>joyGetDevCapsW(x,out var caps,728)==0&&caps.Vendor==0x1234&&caps.Product==0xBEAD).ToArray();
        return slots is [var only]?only:throw new IOException("Windows does not show exactly one vJoy controller.");
    }
    [StructLayout(LayoutKind.Explicit,Size=728)] struct JoyCaps{[FieldOffset(0)]public ushort Vendor;[FieldOffset(2)]public ushort Product;}
    [StructLayout(LayoutKind.Explicit,Size=52)] struct JoyInfo{[FieldOffset(0)]public uint Size;[FieldOffset(4)]public uint Flags;[FieldOffset(32)]public uint Buttons;}
    [DllImport("winmm.dll")] static extern uint joyGetNumDevs();
    [DllImport("winmm.dll",ExactSpelling=true)] static extern uint joyGetDevCapsW(nuint slot,out JoyCaps caps,uint size);
    [DllImport("winmm.dll")] static extern uint joyGetPosEx(uint slot,ref JoyInfo info);
}

/// <summary>Lets one thread ask at a time. Whoever waits too long gets an IOException, because the one before may never come back.</summary>
sealed class OneAtATime(TimeSpan patience)
{
    readonly Lock turn=new();
    public T Ask<T>(Func<T> question)
    {
        if(!turn.TryEnter(patience))throw new IOException("Another question has not been answered yet.");
        try{return question();}finally{turn.Exit();}
    }
}

/// <summary>
/// Loads a signed library from one fixed path and looks up all its functions, or gives it back and loads nothing.
/// A file that failed is not tried again until it changes.
/// </summary>
sealed class TrustedLibrary(string path,IReadOnlyList<string> exports)
{
    // The signature must be valid Authenticode. It does not name a signer: the folder already needs administrator rights to change.
    internal Func<string,bool> IsTrusted{get;init;}=x=>Signature.IsValid(GraphicsTarget.CheckedPath(x));
    internal Func<string,nint> Open{get;init;}=x=>NativeLibrary.Load(x,typeof(TrustedLibrary).Assembly,DllImportSearchPath.UseDllDirectoryForDependencies|DllImportSearchPath.System32);
    internal Func<nint,string,nint> Find{get;init;}=(module,name)=>NativeLibrary.TryGetExport(module,name,out var address)?address:0;
    internal Action<nint> Free{get;init;}=NativeLibrary.Free;
    IReadOnlyDictionary<string,nint>? found;
    (long Length,DateTime Written)? refused;

    public IReadOnlyDictionary<string,nint>? Get()
    {
        if(found!=null)return found;
        var file=new FileInfo(path.Length>0?path:"none");
        if(path.Length==0||!file.Exists)return null;
        var now=(file.Length,file.LastWriteTimeUtc);
        if(refused==now)return null;
        try
        {
            if(IsTrusted(path))
            {
                var module=Open(path);
                try
                {
                    var all=exports.ToDictionary(x=>x,x=>Find(module,x));
                    if(all.Values.All(x=>x!=0))return found=all;
                }
                finally{if(found==null)Free(module);}
            }
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or BadImageFormatException or DllNotFoundException or UnauthorizedAccessException){}
        refused=now;return null;
    }
}

/// <summary>Asks Windows whether a file carries a valid Authenticode signature. No window, and no network look-up.</summary>
static class Signature
{
    public static bool IsValid(string path)
    {
        var name=Marshal.StringToHGlobalUni(path);var file=Marshal.AllocHGlobal(Marshal.SizeOf<TrustFile>());
        try
        {
            Marshal.StructureToPtr(new TrustFile{Size=(uint)Marshal.SizeOf<TrustFile>(),Path=name},file,false);
            var data=new TrustData{Size=(uint)Marshal.SizeOf<TrustData>(),Interface=2,Choice=1,File=file,Action=1,Flags=0x1000};
            var policy=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            var result=WinVerifyTrust(-1,ref policy,ref data);
            data.Action=2;_=WinVerifyTrust(-1,ref policy,ref data);
            return result==0;
        }
        finally{Marshal.FreeHGlobal(file);Marshal.FreeHGlobal(name);}
    }
    [StructLayout(LayoutKind.Sequential)] struct TrustFile{public uint Size;public nint Path;public nint Handle;public nint Subject;}
    [StructLayout(LayoutKind.Sequential)] struct TrustData{public uint Size;public nint Policy;public nint Client;public uint Interface;public uint Revocation;public uint Choice;public nint File;public uint Action;public nint State;public nint Url;public uint Flags;public uint Context;public nint Settings;}
    [DllImport("wintrust.dll",ExactSpelling=true)] static extern int WinVerifyTrust(nint window,ref Guid action,ref TrustData data);
}

sealed class WindowsKeyboard : IKeyboardPort
{
    const int firstKey=8,lastKey=0xFE,plainShift=0x10,plainAlt=0x12,gamepadFirst=0xC3,gamepadLast=0xDA;

    /// <summary>
    /// GetAsyncKeyState answers "nothing held" when it may not look, such as on the lock screen or a permission prompt. A desktop that cannot be opened therefore counts as held.
    /// It can also answer so for a window with higher rights, which nothing here can tell apart.
    /// </summary>
    public bool AnyKeyHeld(IReadOnlyCollection<string> except)
    {
        var desktop=OpenInputDesktop(0,false,1);
        if(desktop==0)return true;
        CloseDesktop(desktop);
        return AnyOther(x=>(GetAsyncKeyState(x)&0x8000)!=0,except.Select(x=>(int)MapVirtualKeyW(EliteKeys.Scan(x),3)).ToHashSet());
    }
    /// <summary>Left and right modifiers have keys of their own. The plain ones repeat them and would hide the other side.</summary>
    internal static bool AnyOther(Func<int,bool> isDown,IReadOnlySet<int> ours)=>
        Enumerable.Range(firstKey,lastKey-firstKey+1).Any(x=>x is(<plainShift or >plainAlt) and(<gamepadFirst or >gamepadLast)&&!ours.Contains(x)&&isDown(x));

    public int Send(IReadOnlyList<KeyEvent> events)=>Prepare(events)();
    public Func<int> Prepare(IReadOnlyList<KeyEvent> events)
    {
        var inputs=events.Select(x=>{var scan=EliteKeys.Scan(x.Key);return new Input{Type=1,Scan=(ushort)(scan&0xFF),Flags=8u|(scan>0xFF?1u:0)|(x.Down?0:2u)};}).ToArray();
        var size=Marshal.SizeOf<Input>();return ()=>(int)SendInput((uint)inputs.Length,inputs,size);
    }

    // INPUT on 64-bit Windows, with the keyboard member at offset 8.
    [StructLayout(LayoutKind.Explicit,Size=40)] struct Input{[FieldOffset(0)]public uint Type;[FieldOffset(10)]public ushort Scan;[FieldOffset(12)]public uint Flags;}
    [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,Input[] inputs,int size);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll",SetLastError=true)] static extern nint OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(nint desktop);
    [DllImport("user32.dll",ExactSpelling=true)] static extern uint MapVirtualKeyW(uint code,uint type);
}

sealed class WindowsGame(string gameFolder) : IGamePort
{
    const string name="EliteDangerous64";
    volatile int current;

    public GameReading Read()
    {
        var all=Process.GetProcessesByName(name);
        try
        {
            current=all is [var one]?one.Id:0;
            if(all.Length==0)return new(false,false,0,null);
            if(all.Length>1||gameFolder.Length==0)return new(true,false,current,null);
            try
            {
                var expected=Path.GetFullPath(Path.Combine(gameFolder,name+".exe"));
                return new(true,expected.Equals(all[0].MainModule?.FileName,StringComparison.OrdinalIgnoreCase),current,new DateTimeOffset(all[0].StartTime));
            }
            catch(Exception ex) when(ex is Win32Exception or InvalidOperationException or NotSupportedException or ArgumentException){return new(true,false,current,null);}
        }
        finally{foreach(var process in all)process.Dispose();}
    }
    public bool IsFocused()=>current!=0&&GetForegroundWindow() is var window&&window!=0&&GetWindowThreadProcessId(window,out var owner)!=0&&owner==current;

    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window,out uint process);
}

sealed class WindowsShip : IShipPort
{
    readonly Lazy<ShipFiles> files=new(()=>new(Path.Combine(SavedGames(),"Frontier Developments","Elite Dangerous")));
    public ShipReport Read()=>files.Value.Read();
    static string SavedGames()
    {
        var id=new Guid("4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4");
        var result=SHGetKnownFolderPath(ref id,0,0,out var text);
        try{return result==0?Marshal.PtrToStringUni(text)!:throw new IOException("Windows did not name the Saved Games folder.");}finally{Marshal.FreeCoTaskMem(text);}
    }
    [DllImport("shell32.dll",ExactSpelling=true)] static extern int SHGetKnownFolderPath(ref Guid id,uint flags,nint token,out nint path);
}

sealed class WindowsMappers : IMapperPort
{
    public IReadOnlyList<string> Running()
    {
        var all=Process.GetProcesses();
        try{using var own=Process.GetCurrentProcess();return Mappers.Among(all.Select(x=>(x.ProcessName,x.Id)).ToArray(),(own.ProcessName,own.Id));}
        finally{foreach(var process in all)process.Dispose();}
    }
}

/// <summary>Programs known to read the PZ55 or to feed vJoy. Not a complete list.</summary>
static class Mappers
{
    static readonly string[] exact=["dcsfp","DCSFlightpanels","SPAD.neXt","JoyToKey","UCR","vJoyConf","vJoyConfig"];
    static readonly string[] starts=["JoystickGremlin","reWASD","vJoyFeeder","LogiFlightSim","AxisAndOhs"];
    /// <summary>Another copy of this app counts too. It reads the same panel, and with keyboard routes both would press.</summary>
    public static IReadOnlyList<string> Among(IReadOnlyList<(string Name,int Id)> running,(string Name,int Id) own)=>running
        .Where(x=>IsOne(x.Name)||x.Id!=own.Id&&x.Name.Equals(own.Name,StringComparison.OrdinalIgnoreCase)).Select(x=>x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();
    public static bool IsOne(string process)=>exact.Contains(process,StringComparer.OrdinalIgnoreCase)||starts.Any(x=>process.StartsWith(x,StringComparison.OrdinalIgnoreCase));
}
