namespace EliteGraphics.Core.Cockpit;

public enum ControlKind { Switch, Detent, Lever }

/// <summary>On is a switch UP, the gear lever DOWN, or the selector in this detent. Fixed for each control.</summary>
public enum Position { Unknown, Off, On }

/// <summary>Row and Column count from zero. The label is the text printed on the panel.</summary>
public sealed record PanelControl(string Id,string Label,ControlKind Kind,int Row,int Column,string Place);

public sealed record DeviceType(string Id,string Name,string Product,IReadOnlyList<PanelControl> Controls)
{
    public IReadOnlyList<PanelControl> Controls{get;init=>field=ValueList<PanelControl>.Of(value);}=ValueList<PanelControl>.Of(Controls);
    public PanelControl? Control(string id)=>Controls.FirstOrDefault(x=>x.Id==id);
}

public static class DeviceTypes
{
    static readonly string[] ordinals=["1st","2nd","3rd","4th","5th","6th","7th"];
    static IEnumerable<PanelControl> Switches(int row,string place,params (string Id,string Label)[] controls)=>
        controls.Select((x,i)=>new PanelControl(x.Id,x.Label,ControlKind.Switch,row,i,$"{place}, {ordinals[i]} from left"));

    public static DeviceType Pz55{get;}=new("pz55","PZ55","Logitech / Saitek Pro Flight Switch Panel",
    [
        ..Switches(0,"Top row",("BAT","BAT"),("ALT","ALT"),("AVIONICS","AVIONICS"),("FUEL_PUMP","FUEL PUMP"),("DE_ICE","DE-ICE"),("PITOT_HEAT","PITOT HEAT")),
        ..Switches(1,"Bottom row",("COWL","COWL"),("PANEL","PANEL"),("BEACON","BEACON"),("NAV","NAV"),("STROBE","STROBE"),("TAXI","TAXI"),("LANDING","LANDING")),
        ..new[]{"OFF","R","L","BOTH","START"}.Select((x,i)=>new PanelControl("IGNITION."+x,x,ControlKind.Detent,2,i,$"Selector, {ordinals[i]} position")),
        new("GEAR","GEAR",ControlKind.Lever,2,5,"Right side")
    ]);
    public static IReadOnlyList<DeviceType> All{get;}=ValueList<DeviceType>.Of([Pz55]);
    public static DeviceType? Find(string id)=>All.FirstOrDefault(x=>x.Id==id);
}
