using System.Globalization;

namespace TimingAnalyzer.Editor;

/// <summary>
/// A multi-BPM auto-timing result from the boundary: one entry per proposed red line, already at osu! precision.
/// App maps the Core multi-BPM analyzer onto this, so Editor stays independent of Core (as with
/// <see cref="TimingDetection"/>).
/// </summary>
public sealed record MultiTimingDetection(IReadOnlyList<TimingPoint> Sections, string? Error = null, int? Status = null,
    LiveDrumHint? LiveDrums = null, bool BeatModelUsed = false, string? Note = null);

/// <summary>One Auto-time mode's answer and how well its beats agree with the beat model's (0-1; null without the model).</summary>
public sealed record ModeCandidate(string Mode, MultiTimingDetection Detection, double? Agreement,
    double? TransitionAgreement = null, double? AttackAgreement = null, bool KickHits = false,
    double? BeatAlignment = null, double? ExactGridMatch = null, bool? WaveformEdge = null,
    OffsetEvidence? OffsetCheck = null)
{
    public const string Flexible = "Flexible";
    public const string Steady = "Steady";
    public const string OtherEdge = "Other edge";
    public bool IsNormal => Mode is EditorViewModel.NormalMode or OtherEdge;

    /// <summary>Short labels for preview sets. Keep the source mode for manual analysis and bar placement.</summary>
    public string Name => Mode switch
    {
        _ when WaveformEdge is bool edge => edge ? "Normal · Edge on" : "Normal · Edge off",
        EditorViewModel.BeatModelMode => "Pulse",
        "Drift 1 beat" => "Live",
        _ when Mode.StartsWith("Drift ", StringComparison.Ordinal) => "Smooth",
        _ => Mode
    };

    /// <summary>Keep Normal first, then musically distinct alternatives ordered by unrounded model match.</summary>
    public static IReadOnlyList<ModeCandidate> ForPreview(IReadOnlyList<ModeCandidate> candidates, double endMs)
    {
        var sets = new List<ModeCandidate>();
        var grids = new List<List<double>>();
        foreach (var row in candidates.Where(c => c.Detection.Error is null && c.Detection.Sections.Count > 0)
            .OrderByDescending(c => c.Mode == EditorViewModel.NormalMode)
            .ThenByDescending(c => c.Mode == OtherEdge)
            .ThenByDescending(c => c.Mode == Steady).ThenByDescending(c => c.Agreement))
        {
            if (sets.Any(s => s.Name == row.Name))
                continue;
            if (sets.Count > 0 && !row.IsNormal && row.Mode != Steady && row.Agreement < 0.5 && row.Agreement < sets[0].Agreement &&
                row.TransitionAgreement is null or < 0.5)
                continue;
            var points = MultiTimingProposal.FromDetection(row.Detection).Sections;
            var grid = GridAgreement.Beats(points, 0, endMs);
            // Show both explicit settings even if the two offsets fall inside the 10 ms duplicate tolerance.
            if (!row.IsNormal && grids.Any(old => SameBeats(old, grid)))
                continue;
            sets.Add(row);
            if (sets.Count(c => c.Mode != OtherEdge) == 5)
                break;
            grids.Add(grid);
        }
        return sets;
    }

    // Compare the actual previews in one pass. A different offset can be a useful backup.
    private static bool SameBeats(List<double> a, List<double> b)
    {
        int i = 0, j = 0, hits = 0;
        while (i < a.Count && j < b.Count)
        {
            if (Math.Abs(a[i] - b[j]) <= 10)
            {
                hits++;
                i++;
                j++;
            }
            else if (a[i] < b[j])
                i++;
            else
                j++;
        }
        return hits >= 0.98 * Math.Max(a.Count, b.Count);
    }

    /// <summary>Beat model can reuse a peak as a new line. Allow one extra line per 32 beats over Normal,
    /// then discount one beat per excess line, capped at nine percentage points.</summary>
    public static double DensityPenalty(int lines, int normalLines, int beats) =>
        normalLines <= 0 || beats <= 0 ? 0 : Math.Clamp((lines - normalLines) / (double)beats - 1.0 / 32, 0, 0.09);

    public static string Percent(double? agreement) => agreement is { } a ? (a * 100).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " %" : "no estimate";
    public string Summary
    {
        get
        {
            var lines = Detection.Sections;
            string count = lines.Count.ToString(CultureInfo.InvariantCulture) + (lines.Count == 1 ? " line" : " lines");
            if (!WaveformEdge.HasValue || lines.Count == 0)
                return Name + " · " + count;
            var points = MultiTimingProposal.FromDetection(Detection).Sections;
            string low = OsuPrecision.FormatBpm(points.Min(p => p.Bpm));
            string high = OsuPrecision.FormatBpm(points.Max(p => p.Bpm));
            string tempo = low == high ? low : low + "–" + high;
            string pick = OffsetCheck is { } check && check.EdgeOn == WaveformEdge ? " · closer to attacks" : "";
            return Name + " · " + tempo + " BPM · " + count + " · " + OsuPrecision.FormatTime(points[0].Time) + " ms" + pick;
        }
    }

    public string Scores =>
        (BeatAlignment.HasValue ? "Beat " + Percent(BeatAlignment) + " · Grid " + Percent(ExactGridMatch) :
            (Agreement.HasValue ? "model match " : "") + Percent(Agreement)) +
        (TransitionAgreement.HasValue ? " · changes " + Percent(TransitionAgreement) : "") +
        (AttackAgreement.HasValue ? (KickHits ? " · kick hits " : " · hits ") + Percent(AttackAgreement) : "");

    public override string ToString() => Summary + " · " + Scores;
}

/// <summary>The drums wobble enough from beat to beat to suggest drift mode's red line on every beat (Core DrumWobble).</summary>
public sealed record LiveDrumHint(double WobbleMs, int Beats);

/// <summary>
/// A reviewable proposal of several red lines. Unlike <see cref="AutoTimingProposal"/> the offset is not editable:
/// each section carries its own phase, so a single offset box has nothing to apply to. Applying replaces every red
/// line in one undo step and keeps green lines, like the single-line proposal.
/// </summary>
public sealed record MultiTimingProposal(IReadOnlyList<TimingPoint> Sections)
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static MultiTimingProposal FromDetection(MultiTimingDetection detection)
    {
        if (detection.Error is not null) throw new InvalidOperationException(detection.Error);
        if (detection.Sections.Count == 0) throw new InvalidOperationException("No timing detected.");
        // osu! precision, sorted, and one red line per time (a duplicate time would be unreachable anyway).
        var points = BeatGrid.Sort(detection.Sections
            .Select(p => (p with { Time = OsuPrecision.Time(p.Time), BeatLength = 60000 / OsuPrecision.Bpm(p.Bpm) }).Validate())
            .GroupBy(p => p.Time).Select(g => g.First()));
        return new MultiTimingProposal(points);
    }

    /// <summary>The status line after Auto-time: how many red lines, over which BPMs.</summary>
    public string Summary => "Auto-time: " + (Sections.Count == 1
        ? "one red line, " + OsuPrecision.FormatBpm(Sections[0].Bpm) + " BPM at " + OsuPrecision.FormatTime(Sections[0].Time) + " ms."
        : Sections.Count.ToString(Invariant) + " red lines, " + OsuPrecision.FormatBpm(Sections.Min(p => p.Bpm)) + "-" +
          OsuPrecision.FormatBpm(Sections.Max(p => p.Bpm)) + " BPM.") + " Apply... replaces the red lines.";

    /// <summary>One line per section, so the user can read the proposal before replacing their timing.</summary>
    public IReadOnlyList<string> Lines => Sections
        .Select((p, i) => (i + 1).ToString(Invariant) + ". " + OsuPrecision.FormatTime(p.Time) + " ms — " +
            OsuPrecision.FormatBpm(p.Bpm) + " BPM")
        .ToList();

    /// <summary>Above this many sections the description gives the BPM range; the list below has every line.</summary>
    public const int ListedSections = 12;

    public string Description => Sections.Count == 1
        ? "Auto-time (multi-BPM) found one tempo: " + OsuPrecision.FormatBpm(Sections[0].Bpm) + " BPM at " +
          OsuPrecision.FormatTime(Sections[0].Time) + " ms. Review it before replacing red lines."
        : "Auto-time (multi-BPM) found " + Sections.Count.ToString(Invariant) + " sections: " +
          (Sections.Count <= ListedSections
              ? string.Join(", ", Sections.Select(p => OsuPrecision.FormatBpm(p.Bpm) + " BPM at " + OsuPrecision.FormatTime(p.Time) + " ms"))
              : OsuPrecision.FormatBpm(Sections.Min(p => p.Bpm)) + "-" + OsuPrecision.FormatBpm(Sections.Max(p => p.Bpm)) + " BPM from " +
                OsuPrecision.FormatTime(Sections[0].Time) + " to " + OsuPrecision.FormatTime(Sections[^1].Time) + " ms, listed below") +
          ". Review them before replacing red lines; Apply is one undo step and keeps green lines.";
}
