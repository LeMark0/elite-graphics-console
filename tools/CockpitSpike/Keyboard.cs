using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

internal static class Keyboard
{
    private const ushort LeftControl = 0xa2;
    private const ushort LeftShift = 0xa0;
    private const uint KeyUp = 2;

    internal static bool CompetingMapperRunning()
    {
        foreach (var name in new[] { "dcsfp", "DCSFlightpanels", "SPAD.neXt" })
        {
            var processes = Process.GetProcessesByName(name);
            foreach (var process in processes)
                process.Dispose();
            if (processes.Length != 0)
                return true;
        }
        return false;
    }

    internal static string PulseNightVision(string expectedExecutable, ushort keyCode)
    {
        if (CompetingMapperRunning())
            return "Dropped: competing mapper is running.";
        var window = GetForegroundWindow();
        if (window == 0 || GetWindowThreadProcessId(window, out var pid) == 0)
            return "Dropped: foreground window unavailable.";
        try
        {
            using var process = Process.GetProcessById((int)pid);
            if (!string.Equals(process.MainModule?.FileName, expectedExecutable, StringComparison.OrdinalIgnoreCase))
                return "Dropped: Elite is not foreground.";
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or ArgumentException)
        {
            return "Dropped: foreground process could not be verified.";
        }

        for (var key = 0x08; key <= 0xfe; key++)
        {
            if ((GetAsyncKeyState(key) & 0x8000) != 0)
                return "Dropped: a keyboard key is already down.";
        }

        var pulse = BuildPulse(keyCode);
        if (GetForegroundWindow() != window || GetWindowThreadProcessId(window, out var currentPid) == 0
            || currentPid != pid)
            return "Dropped: focus changed.";

        return Submit(pulse, events => SendInput((uint)events.Length, events, Marshal.SizeOf<Input>()));
    }

    internal static Input[] BuildPulse(ushort key) =>
        [new(LeftControl), new(LeftShift), new(key), new(key, KeyUp), new(LeftShift, KeyUp), new(LeftControl, KeyUp)];

    internal static string Submit(Input[] pulse, Func<Input[], uint> send)
    {
        var inserted = send(pulse);
        if (inserted == pulse.Length)
            return "Windows accepted all six events. Confirm the action in Elite.";
        if (inserted == 0)
            throw new KeyboardDispatchException("SendInput accepted zero events. Live dispatch stopped.");

        // Release only keys whose downs were accepted and whose ups were missing.
        var releases = pulse.Skip((int)inserted).Where(input => input.Flags == KeyUp
            && pulse.Take((int)inserted).Any(down => down.Key == input.Key && down.Flags == 0)).ToArray();
        var released = releases.Length == 0 ? 0 : send(releases);
        throw new KeyboardDispatchException($"Partial SendInput ({inserted}/6). Cleanup: {released}/{releases.Length} "
            + "releases accepted. Live dispatch stopped. Check physical key state.");
    }

    // Win32 INPUT on x64, with the KEYBDINPUT union member at offset 8.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    internal struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort Key;
        [FieldOffset(12)] public uint Flags;

        public Input(ushort key, uint flags = 0)
        {
            Type = 1;
            Key = key;
            Flags = flags;
        }
    }

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);
}

internal sealed class KeyboardDispatchException(string message) : Exception(message);
