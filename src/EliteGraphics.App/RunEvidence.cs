using System.Globalization;
using EliteGraphics.Core;

namespace EliteGraphics.App;

/// <summary>The latest recorded run for one scenario and one exact set of graphics files.</summary>
public sealed record ScenarioEvidence(string Scenario, BenchmarkRun? Run, int Runs, double? PeakMemoryMiB)
{
    public bool IsEvidence => Run != null && RunEvidence.IsEvidence(Run);
    public double? AverageFps => Run == null ? null : RunEvidence.Frames(Run)?.AverageFps;
    public string Headline =>
        Run == null ? "Not run" :
        AverageFps is double fps ? fps.ToString("0.#", CultureInfo.InvariantCulture) + " FPS" :
        !Run.GameRunningAtStart ? "Telemetry check" :
        Run.Ended == null ? "Unfinished run" :
        PeakMemoryMiB is double peak ? RunEvidence.Memory(peak) : "No GPU samples";
    public string Unit =>
        AverageFps != null ? "average" :
        !IsEvidence ? "" :
        PeakMemoryMiB != null ? "peak GPU memory" : "";
    public string Detail
    {
        get
        {
            if (Run == null) return "";
            if (!IsEvidence) return (Run.GameRunningAtStart ? "Capture is still open or was interrupted." : "Elite was not running when capture started.") + (Run.Frames != null ? " Its imported frames are in the run." : "");
            var facts = new List<string>();
            if (AverageFps != null)
            {
                facts.Add("P99 " + Run.Frames!.P99Ms.ToString("0.0", CultureInfo.InvariantCulture) + " ms");
                if (PeakMemoryMiB is double peak) facts.Add(RunEvidence.Memory(peak) + " peak GPU memory");
            }
            else if (Run.Mode == "FLAT") facts.Add("FPS not measured");
            facts.Add(Run.Started.ToLocalTime().ToString("d MMM yyyy", CultureInfo.InvariantCulture));
            if (Runs > 1) facts.Add($"latest of {Runs} runs");
            return string.Join(" · ", facts);
        }
    }
    public string Observation => Run == null || string.IsNullOrWhiteSpace(Run.OverlayObservations) ? "" :
        "Your note: " + string.Join(" ", Run.OverlayObservations.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

/// <summary>Runs recorded with one exact set of graphics files.</summary>
public sealed record TestedSettings(string Key, string Label, string Mode, ProfileRevision? Revision, IReadOnlyList<BenchmarkRun> Runs)
{
    public BenchmarkRun Latest => Runs[0];
    public override string ToString() => Label;
}

/// <summary>Links recorded runs to settings by the file hashes saved with each run, never by preset name.</summary>
public static class RunEvidence
{
    /// <summary>Imported frames cannot show which settings were flown, so they do not lift this rule.</summary>
    public static bool IsEvidence(BenchmarkRun run) => run.GameRunningAtStart && run.Ended != null;
    public static FrameSummary? Frames(BenchmarkRun run) => run.Mode == "FLAT" && IsEvidence(run) ? run.Frames : null;
    /// <summary>The saved revision that holds the measured files. The recorded ID wins only when its files agree.</summary>
    public static ProfileRevision? Measured(BenchmarkRun run, IReadOnlyList<ProfileRevision> revisions) =>
        revisions.FirstOrDefault(x => x.Id == run.RevisionId && SameFiles(x.Hashes, run.ActualHashes)) ?? revisions.FirstOrDefault(x => SameFiles(x.Hashes, run.ActualHashes));
    public static string Memory(double mib) => mib.ToString("#,0", CultureInfo.InvariantCulture) + " MiB";
    public static string Place(BenchmarkRun run) => string.IsNullOrWhiteSpace(run.Scenario) ? "Unnamed scenario" : run.Scenario.Trim();

    public static string Key(IReadOnlyDictionary<string, string> hashes) => string.Join("\n",
        hashes.Select(x => x.Key.ToLowerInvariant() + ":" + x.Value.ToUpperInvariant()).Order(StringComparer.Ordinal));
    public static bool SameFiles(IReadOnlyDictionary<string, string> a, IReadOnlyDictionary<string, string> b) =>
        a.Count > 0 && a.Count == b.Count && Key(a) == Key(b);

    public static IReadOnlyList<BenchmarkRun> For(IEnumerable<BenchmarkRun> runs, IReadOnlyDictionary<string, string> hashes) =>
        runs.Where(x => SameFiles(x.ActualHashes, hashes)).OrderByDescending(x => x.Started).ToArray();

    /// <summary>One entry per scenario: figures first, then most recent. A finished in-game run wins over a later telemetry check.</summary>
    public static IReadOnlyList<ScenarioEvidence> Scenarios(IReadOnlyList<BenchmarkRun> runs, Func<BenchmarkRun, double?> peak) =>
        runs.GroupBy(Place, StringComparer.OrdinalIgnoreCase).Select(group =>
        {
            var usable = group.Where(IsEvidence).ToArray();
            var run = usable.FirstOrDefault() ?? group.First();
            return new ScenarioEvidence(group.Key, run, usable.Length > 0 ? usable.Length : group.Count(), IsEvidence(run) ? peak(run) : null);
        }).OrderByDescending(x => x.IsEvidence).ThenByDescending(x => x.AverageFps != null || x.PeakMemoryMiB != null).ThenByDescending(x => x.Run!.Started).ToArray();

    public static ScenarioEvidence At(IReadOnlyList<ScenarioEvidence> evidence, string place) =>
        evidence.FirstOrDefault(x => x.Scenario.Equals(place, StringComparison.OrdinalIgnoreCase)) ?? new ScenarioEvidence(place, null, 0, null);

    public static IReadOnlyList<TestedSettings> Tested(IEnumerable<BenchmarkRun> runs, IReadOnlyList<ProfileRevision> revisions) =>
        runs.Where(x => x.ActualHashes.Count > 0).GroupBy(x => Key(x.ActualHashes)).Select(group =>
        {
            var ordered = group.OrderByDescending(x => x.Started).ToArray();
            var revision = ordered.Select(run => revisions.FirstOrDefault(r => r.Id == run.RevisionId && SameFiles(r.Hashes, run.ActualHashes))).FirstOrDefault(r => r != null) ?? Measured(ordered[0], revisions);
            var label = revision != null ? $"{revision.Name} · r{revision.Number:000}" : ordered[0].ProfileName + " (not in library)";
            return new TestedSettings(group.Key, label, ordered[0].Mode, revision, ordered);
        }).OrderByDescending(x => x.Latest.Started).ToArray();
}
