using System.ComponentModel;

try
{
    if (args is ["--self-test"])
    {
        SelfTest();
        return 0;
    }

    var liveMode = args is ["--live-night-vision", _, _];
    var liveExe = liveMode ? Path.GetFullPath(args[1]) : null;
    ushort liveKey = 0;
    if (liveMode)
    {
        var keyName = args[2];
        if (keyName.Length < 2 || keyName[0] != 'F'
            || !int.TryParse(keyName.AsSpan(1), out var keyNumber) || keyNumber is < 1 or > 12
            || keyName != $"F{keyNumber}")
            throw new ArgumentException("Supply the verified night-vision function key, F1–F12.");
        liveKey = (ushort)(0x70 + keyNumber - 1);
    }
    if (liveExe is not null && (!File.Exists(liveExe)
        || !Path.GetFileName(liveExe).Equals("EliteDangerous64.exe", StringComparison.OrdinalIgnoreCase)))
        throw new ArgumentException("Supply the installed EliteDangerous64.exe path.");

    if (args is not (["--probe"] or ["--led-test"] or ["--monitor"]) && liveExe is null)
    {
        Console.WriteLine("--probe | --monitor | --led-test | --self-test | --live-night-vision <EliteDangerous64.exe> <F1-F12>");
        return 2;
    }

    using var cancellation = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        cancellation.Cancel();
    };
    var token = cancellation.Token;
    if (args is ["--probe"])
    {
        Console.WriteLine($"Present PZ55 HID interfaces: {PanelDevice.Find().Length}");
        return 0;
    }

    if (args is ["--led-test"])
    {
        if (Keyboard.CompetingMapperRunning())
            throw new IOException("Close the existing mapper before testing LEDs.");
        await TestLeds(token);
        return 0;
    }

    if (liveExe is not null && Keyboard.CompetingMapperRunning())
        throw new IOException("Close the existing mapper before enabling keyboard dispatch.");
    Console.WriteLine(liveExe is null ? "Read-only panel monitor." :
        $"Live PITOT HEAT → Ctrl+Shift+{args[2]}. Keep Elite foreground. Stop with Ctrl+C.");
    await MonitorPanel(liveExe, liveKey, token);
    return 0;
}
catch (OperationCanceledException)
{
    return 0;
}
catch (Exception ex) when (ex is IOException or Win32Exception or ArgumentException
    or UnauthorizedAccessException or KeyboardDispatchException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static async Task MonitorPanel(string? liveExe, ushort liveKey, CancellationToken token)
{
    string? previousStatus = null;
    while (!token.IsCancellationRequested)
    {
        var devices = PanelDevice.Find();
        if (devices.Length == 1)
        {
            try
            {
                using var handle = PanelDevice.Open(devices[0]);
                var (inputLength, featureLength) = PanelDevice.ReportLengths(handle);
                if (inputLength != 4)
                    throw new IOException($"Unexpected PZ55 input report length: {inputLength}.");

                await using var device = new FileStream(handle, FileAccess.Read, bufferSize: 1, isAsync: true);
                // A new attach always begins with a fresh baseline.
                var tracker = new PanelTracker();
                var report = new byte[inputLength];
                Console.WriteLine($"PZ55 connected. Input length {inputLength}, feature length {featureLength}.");
                previousStatus = null;
                while (!token.IsCancellationRequested)
                {
                    var count = await device.ReadAsync(report, token);
                    if (count == 0)
                        throw new IOException("PZ55 stream ended.");
                    if (PanelState.Decode(report.AsSpan(0, count)) is not { } current)
                    {
                        Console.WriteLine($"Unexpected input report: {Convert.ToHexString(report.AsSpan(0, count))}.");
                        tracker = new PanelTracker();
                        continue;
                    }
                    var changes = tracker.Observe(current);
                    PrintChanges(current, changes);
                    if (!token.IsCancellationRequested && liveExe is not null && changes.PitotHeat)
                        Console.WriteLine(Keyboard.PulseNightVision(liveExe, liveKey));
                }
            }
            catch (Exception ex) when (ex is IOException or Win32Exception or UnauthorizedAccessException)
            {
                ShowStatus($"PZ55 unavailable: {ex.Message}");
            }
        }
        else
        {
            ShowStatus(devices.Length == 0 ? "No PZ55 found. Waiting for connection."
                : "Multiple PZ55 interfaces found. Waiting for an unambiguous device.");
        }
        await Task.Delay(750, token);
    }

    void ShowStatus(string status)
    {
        if (status != previousStatus)
            Console.WriteLine(status);
        previousStatus = status;
    }
}

static void PrintChanges(PanelState state, PanelChanges changes)
{
    if (changes.Initial)
    {
        var on = PanelState.SwitchNames.Where((_, index) => (state.Switches & (1 << index)) != 0);
        Console.WriteLine($"Baseline: ON [{string.Join(", ", on)}]; "
            + $"selector {PanelState.PositionName(PanelState.SelectorNames, state.Selector)}; "
            + $"gear {PanelState.PositionName(PanelState.GearNames, state.Gear)}.");
    }
    for (var index = 0; index < PanelState.SwitchNames.Length; index++)
    {
        var mask = 1 << index;
        if ((changes.Switches & mask) != 0)
            Console.WriteLine($"{PanelState.SwitchNames[index]} → {((state.Switches & mask) != 0 ? "ON" : "OFF")}");
    }
    if (changes.Selector)
        Console.WriteLine($"Selector → {PanelState.PositionName(PanelState.SelectorNames, state.Selector)}");
    if (changes.Gear)
        Console.WriteLine($"Gear → {PanelState.PositionName(PanelState.GearNames, state.Gear)}");
}

static async Task TestLeds(CancellationToken token)
{
    var devices = PanelDevice.Find();
    if (devices.Length != 1)
        throw new IOException($"Expected one PZ55 interface, found {devices.Length}.");
    using var handle = PanelDevice.Open(devices[0], forLedTest: true);
    var (_, length) = PanelDevice.ReportLengths(handle);
    try
    {
        foreach (var (label, mask) in new (string, byte)[]
        {
            ("upper green", 0x01), ("left green", 0x02), ("right green", 0x04),
            ("all red", 0x38), ("all amber", 0x3f)
        })
        {
            token.ThrowIfCancellationRequested();
            PanelDevice.SetLeds(handle, length, 0);
            PanelDevice.SetLeds(handle, length, mask);
            Console.WriteLine($"Feature report accepted: {label}.");
            await Task.Delay(1000, token);
        }
    }
    finally
    {
        PanelDevice.SetLeds(handle, length, 0);
        Console.WriteLine("Feature report accepted: dark.");
    }
}

static void SelfTest()
{
    static PanelState Read(params byte[] data) => PanelState.Decode(data) ?? throw new Exception("Bad fixture.");
    static void Check(bool passed, string name)
    {
        if (!passed)
            throw new Exception($"Self-test failed: {name}.");
        Console.WriteLine($"PASS {name}");
    }

    var tracker = new PanelTracker();
    var baseline = Read(0, 0x21, 0x20, 0x04);
    Check(tracker.Observe(baseline) == new PanelChanges(true, 0, false, false)
        && baseline.Switches == 0x21 && baseline.Selector == 0 && baseline.Gear == 0, "nonzero baseline");
    Check(tracker.Observe(baseline) == default, "duplicate report");
    Check(tracker.Observe(Read(0, 0x00, 0x10, 0)) == new PanelChanges(false, 0x1021, false, false),
        "simultaneous switch edges and indeterminate positions");
    Check(tracker.Observe(Read(0, 0x20, 0x50, 0x08)) == new PanelChanges(false, 0x20, true, true),
        "PITOT HEAT, selector RIGHT and gear DOWN");
    Check(tracker.Observe(Read(0, 0x00, 0x90, 0x04)).PitotHeat
        && tracker.Observe(Read(0, 0x20, 0x10, 0x05)).PitotHeat, "rapid PITOT HEAT off/on");
    foreach (var (selectorByte, gearByte, expected) in new (byte, byte, int)[]
    {
        (0x20, 0x04, 0), (0x40, 0x04, 1), (0x80, 0x04, 2), (0, 0x05, 3), (0, 0x06, 4),
        (0x60, 0x0c, -1)
    })
        Check(Read(0, 0, selectorByte, gearByte).Selector == expected, $"selector decode {expected}");
    Check(PanelState.Decode([0, 0, 0]) is null && PanelState.Decode([1, 0, 0, 0]) is null, "invalid reports");
    Check(new PanelTracker().Observe(Read(0, 0x20, 0, 8)).Initial
        && !new PanelTracker().Observe(baseline).PitotHeat, "reconnect starts with a fresh baseline");

    var pulse = Keyboard.BuildPulse(0x73);
    Check(pulse.Select(input => (input.Key, input.Flags)).SequenceEqual(
        new (ushort, uint)[] { (0xa2, 0), (0xa0, 0), (0x73, 0), (0x73, 2), (0xa0, 2), (0xa2, 2) }),
        "balanced keyboard batch");
    Check(Keyboard.Submit(pulse, events => (uint)events.Length).Contains("six"), "full keyboard submission");
    for (uint prefix = 0; prefix < pulse.Length; prefix++)
    {
        var submitted = new List<Keyboard.Input[]>();
        try
        {
            Keyboard.Submit(pulse, events =>
            {
                submitted.Add(events);
                return submitted.Count == 1 ? prefix : (uint)events.Length;
            });
            throw new Exception("Expected a failed submission.");
        }
        catch (KeyboardDispatchException)
        {
            ushort[][] expected = [[], [0xa2], [0xa0, 0xa2], [0x73, 0xa0, 0xa2], [0xa0, 0xa2], [0xa2]];
            Check(prefix == 0 ? submitted.Count == 1 : submitted.Count == 2
                && submitted[1].Select(input => input.Key).SequenceEqual(expected[prefix])
                && submitted[1].All(input => input.Flags == 2), $"partial submission cleanup {prefix}/6");
        }
    }
}
