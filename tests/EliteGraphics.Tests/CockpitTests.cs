using EliteGraphics.Core.Cockpit;

/// <summary>Synthetic fixtures only: no device, driver, game folder or input library.</summary>
static partial class CockpitTests
{
    public static void Register(Action<string,Action> test){Devices(test);Bindings(test);Outputs(test);Store(test);Engine(test);Setup(test);Copies(test);Flight(test);Ports(test);Hotas(test);History(test);}

    /// <summary>For a rule that only exists on Windows. The harness prints SKIP, which is not a pass.</summary>
    public sealed class Skipped(string why) : Exception(why);
    static void WindowsOnly(){if(!OperatingSystem.IsWindows())throw new Skipped("needs Windows path rules");}

    static void Is<T>(T actual,T expected,string what=""){if(!EqualityComparer<T>.Default.Equals(actual,expected))throw new Exception($"{what} expected {expected}, got {actual}");}
    static void True(bool value,string what=""){if(!value)throw new Exception("Assertion failed. "+what);}
    static void Throws<T>(Action action) where T:Exception{try{action();}catch(T){return;}throw new Exception("Expected "+typeof(T).Name);}
    static string Folder(){var path=Path.Combine(Path.GetTempPath(),"egc-cockpit-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(path);return path;}
    static PanelControl Control(string id)=>DeviceTypes.Pz55.Control(id)!;

    const string scoop="ToggleCargoScoop",vision="NightVisionToggle",gear="LandingGearToggle",assist="ToggleFlightAssist",heat="DeployHeatSink";
    static readonly VJoyInfo vjoy=new(VJoyState.Ready,1,20);

    static void Devices(Action<string,Action> test)
    {
        test("Cockpit: PZ55 has 13 switches, five detents and one lever with unique IDs and places",()=>
        {
            var all=DeviceTypes.Pz55.Controls;
            Is(string.Join(' ',all.Select(x=>x.Id)),"BAT ALT AVIONICS FUEL_PUMP DE_ICE PITOT_HEAT COWL PANEL BEACON NAV STROBE TAXI LANDING IGNITION.OFF IGNITION.R IGNITION.L IGNITION.BOTH IGNITION.START GEAR");
            Is(string.Join(' ',Enum.GetValues<ControlKind>().Select(x=>all.Count(y=>y.Kind==x))),"13 5 1");
            Is(all.Select(x=>x.Place).Distinct().Count(),19);Is(all.Select(x=>(x.Row,x.Column)).Distinct().Count(),19);
            Is(Control("PITOT_HEAT").Place,"Top row, 6th from left");Is(Control("COWL").Place,"Bottom row, 1st from left");
            Is(Control("IGNITION.R").Place,"Selector, 2nd position");Is(Control("GEAR").Place,"Right side");
            Is(DeviceTypes.Find("pz55"),DeviceTypes.Pz55);True(DeviceTypes.Find("x56")==null);True(DeviceTypes.Pz55.Control("cowl")==null);
        });
        test("Cockpit: records holding lists compare by content",()=>
        {
            Is(DeviceTypes.Pz55 with{Controls=DeviceTypes.Pz55.Controls.ToList()},DeviceTypes.Pz55);
            True(DeviceTypes.Pz55 with{Controls=[]}!=DeviceTypes.Pz55);
            var a=new CockpitProfile{Assignments=new Dictionary<string,Assignment>{["COWL"]=Joy(scoop),["BAT"]=Joy(vision)}};
            var b=new CockpitProfile{Assignments=new Dictionary<string,Assignment>{["BAT"]=Joy(vision),["COWL"]=Joy(scoop)}};
            Is(a,b);Is(a.GetHashCode(),b.GetHashCode());True(a!=b with{Assignments=new Dictionary<string,Assignment>{["COWL"]=Joy(scoop)}});
        });
        test("Cockpit: a chord ignores modifier order and reads as the pilot types it",()=>
        {
            var chord=new KeyChord("Key_F5",["Key_LeftShift","Key_LeftControl"]);
            Is(chord,new("Key_F5",["Key_LeftControl","Key_LeftShift"]));Is(chord.Label,"Ctrl+Shift+F5");
            True(chord!=new KeyChord("Key_F5",["Key_LeftControl"]));True(chord!=new KeyChord("Key_F6",["Key_LeftControl","Key_LeftShift"]));
            Is(new KeyChord("Key_Numpad_4",["Key_RightControl"]).Label,"Right Ctrl+Num 4");
        });
    }
}
