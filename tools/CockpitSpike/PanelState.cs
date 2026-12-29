using System.Numerics;

internal readonly record struct PanelState(int Switches, int Selector, int Gear)
{
    internal const int PitotHeat = 5;
    internal static readonly string[] SwitchNames =
    [
        "BAT", "ALT", "AVIONICS", "FUEL PUMP", "DE-ICE", "PITOT HEAT", "COWL",
        "PANEL", "BEACON", "NAV", "STROBE", "TAXI", "LANDING"
    ];
    internal static readonly string[] SelectorNames = ["OFF", "RIGHT", "LEFT", "BOTH", "START"];
    internal static readonly string[] GearNames = ["UP", "DOWN"];

    internal static PanelState? Decode(ReadOnlySpan<byte> report)
    {
        if (report.Length != 4 || report[0] != 0)
            return null;

        var switches = report[1] | ((report[2] & 0x1f) << 8);
        var selector = (report[2] >> 5) | ((report[3] & 3) << 3);
        var gear = (report[3] >> 2) & 3;
        return new PanelState(switches, DecodePosition(selector), DecodePosition(gear));
    }

    private static int DecodePosition(int bits) =>
        BitOperations.IsPow2(bits) ? BitOperations.TrailingZeroCount(bits) : -1;

    internal static string PositionName(string[] names, int position) =>
        position < 0 ? "indeterminate" : names[position];
}

internal sealed class PanelTracker
{
    private PanelState? last;
    private int lastValidSelector = -1;
    private int lastValidGear = -1;

    internal PanelChanges Observe(PanelState current)
    {
        var initial = last is null;
        var changedSwitches = last is { } previous ? previous.Switches ^ current.Switches : 0;
        var selectorChanged = current.Selector >= 0 && lastValidSelector >= 0
            && current.Selector != lastValidSelector;
        var gearChanged = current.Gear >= 0 && lastValidGear >= 0 && current.Gear != lastValidGear;
        if (current.Selector >= 0)
            lastValidSelector = current.Selector;
        if (current.Gear >= 0)
            lastValidGear = current.Gear;
        last = current;
        return new PanelChanges(initial, changedSwitches, selectorChanged, gearChanged);
    }
}

internal readonly record struct PanelChanges(bool Initial, int Switches, bool Selector, bool Gear)
{
    internal bool PitotHeat => (Switches & (1 << PanelState.PitotHeat)) != 0;
}
