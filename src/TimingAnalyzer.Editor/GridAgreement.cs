namespace TimingAnalyzer.Editor;

/// <summary>
/// How well a predicted timing reproduces a reference timing, compared beat by beat.
/// <para>Recall side: each reference beat's distance to the nearest predicted beat (median, P90, share within
/// 5/10/20 ms). Precision side: share of predicted beats with a reference beat within 10 ms. A double-tempo
/// prediction has full recall but half precision; a half-tempo one the reverse, which
/// <see cref="HalfTempoWithin10"/> (recall against a twice-as-fine predicted grid) exposes.</para>
/// <para>BeatF10 also accepts a synchronized 2:1 pulse in either direction. AlignedBeatF10 uses the
/// same single whole-song shift as AlignedF10. Both strict grid scores retain their original meaning.</para>
/// </summary>
public sealed record GridScore(int ReferenceBeats, int PredictedBeats, double MedianMs, double P90Ms,
    double Within5, double Within10, double Within20, double Precision10, double HalfTempoWithin10,
    double ShiftMs = 0, double AlignedF10 = 0, double BeatF10 = 0, double AlignedBeatF10 = 0)
{
    public double F10 => Harmonic(Within10, Precision10);
    internal static double Harmonic(double a, double b) => a + b == 0 ? 0 : 2 * a * b / (a + b);
}

public static class GridAgreement
{
    public static double KickMatch(IReadOnlyList<double> kicks, IReadOnlyList<TimingPoint> grid) =>
        kicks.Count == 0 || grid.Count == 0 ? 0 :
        kicks.Count(t => Nearest(grid, t, 2) <= 10) / (double)kicks.Count;

    /// <summary>Absolute agreement with clear drum attacks at Apply precision, without model alignment.
    /// A global correction needs the same tight offset on both sides of the song.</summary>
    public static (double? Match, int CorrectionMs) AttackFit(IReadOnlyList<double> attacks,
        IReadOnlyList<TimingPoint> grid, double endMs)
    {
        if (attacks.Count < 24 || grid.Count == 0)
            return (null, 0);

        var errors = attacks.Select(t => -NearestSigned(grid, t, 1)).ToArray();
        double match = errors.Count(d => Math.Abs(d) <= 10) / (double)errors.Length;
        double median = errors.Order().ElementAt(errors.Length / 2);
        if (Math.Abs(median) is < 10 or > 24)
            return (match, 0);
        int shift = (int)Math.Round(median);
        if (grid[0].Time + shift < 0)
            return (match, 0);
        int middle = attacks.TakeWhile(t => t < endMs / 2).Count();
        bool Agrees(IEnumerable<double> part, int count) =>
            count >= 12 && part.Count(d => Math.Abs(d - shift) <= 4) >= 0.85 * count;
        return (match, Agrees(errors.Take(middle), middle) && Agrees(errors.Skip(middle), errors.Length - middle)
            ? shift : 0);
    }

    /// <summary>Discount a grid that misses a sustained, regular run even if most of the song fits.</summary>
    public static double MissedRunPenalty(IReadOnlyList<double> peaks, IReadOnlyList<TimingPoint> aligned,
        double agreement, double? changes)
    {
        if (peaks.Count < 8 || aligned.Count == 0 || changes is null or > 0.5 || changes >= agreement)
            return 0;
        int run = 0, longest = 0;
        double period = 0;
        for (int i = 0; i < peaks.Count; i++)
        {
            double gap = i == 0 ? peaks[1] - peaks[0] : peaks[i] - peaks[i - 1];
            if (Nearest(aligned, peaks[i], 1) <= Math.Max(15, gap / 8))
            {
                run = 0;
                continue;
            }
            if (run == 1)
                period = gap;
            else if (run > 1 && Math.Abs(gap - period) > 15)
                run = 0;
            run++;
            longest = Math.Max(longest, run);
        }
        // Give Changes at most 5% weight, never more than the share of beats in the missed passage.
        return longest < 8 ? 0 : Math.Min((agreement - changes.Value) * 0.05, (double)longest / peaks.Count);
    }

    /// <summary>Scores from the first reference red line to <paramref name="endMs"/>. Grids extend backwards
    /// from their first red line, as osu! applies the first timing point to earlier times.</summary>
    public static GridScore Score(IReadOnlyList<TimingPoint> reference, IReadOnlyList<TimingPoint> predicted,
        double endMs, double maxShiftMs = double.PositiveInfinity)
    {
        var refs = BeatGrid.Sort(reference);
        var preds = BeatGrid.Sort(predicted);
        if (refs.Length == 0 || preds.Length == 0) throw new ArgumentException("Both timings need a red line.");
        double start = refs[0].Time;
        var refBeats = Beats(refs, start, endMs);
        var predBeats = Beats(preds, start, endMs);
        var errors = refBeats.Select(t => Nearest(preds, t, 1)).Order().ToArray();
        double Share(IEnumerable<double> values, double limit, int count) => count == 0 ? 0 : values.Count(e => e <= limit) / (double)count;
        // Offset conventions differ between maps (and decoders); the shape score removes one constant shift.
        double shift = AgreedShift(refBeats.Select(t => NearestSigned(preds, t, 1)).Order().ToArray(), 10, maxShiftMs);
        var aligned = preds.Select(p => p with { Time = p.Time - shift }).ToArray();
        double alignedRecall = Share(refBeats.Select(t => Nearest(aligned, t, 1)), 10, refBeats.Count);
        var shiftedBeats = Beats(aligned, start, endMs);
        double alignedPrecision = Share(shiftedBeats.Select(t => Nearest(refs, t, 1)), 10, predBeats.Count);
        return new GridScore(refBeats.Count, predBeats.Count,
            Percentile(errors, 0.5), Percentile(errors, 0.9),
            Share(errors, 5, errors.Length), Share(errors, 10, errors.Length), Share(errors, 20, errors.Length),
            Share(predBeats.Select(t => Nearest(refs, t, 1)), 10, predBeats.Count),
            Share(refBeats.Select(t => Nearest(preds, t, 2)), 10, refBeats.Count),
            shift, GridScore.Harmonic(alignedRecall, Math.Min(1, alignedPrecision)),
            GridScore.Harmonic(BeatShare(refBeats, refs, preds), BeatShare(predBeats, preds, refs)),
            GridScore.Harmonic(BeatShare(refBeats, refs, aligned),
                BeatShare(shiftedBeats, aligned, refs, denominator: predBeats.Count)));
    }

    // Give weak transitions up to 15% extra weight, bounded by the fraction of beats
    // actually in those windows. Never boost a poor grid or double-count overlapping changes.
    public static double TransitionPenalty(double agreement, double? changes, double share) =>
        changes is double local ? Math.Max(0, agreement - local) * Math.Clamp(share, 0, 0.15) : 0;

    /// <summary>F10 around Normal's tempo changes. All three grids must be sorted and in the same time frame.
    /// Each beat counts once, even when several steps fall inside one four-beat window.</summary>
    public static double? TransitionF10(IReadOnlyList<TimingPoint> reference, IReadOnlyList<TimingPoint> predicted,
        IReadOnlyList<TimingPoint> normal, double endMs) =>
        TransitionF10(reference, predicted, normal, endMs, out _);

    public static double? TransitionF10(IReadOnlyList<TimingPoint> reference, IReadOnlyList<TimingPoint> predicted,
        IReadOnlyList<TimingPoint> normal, double endMs, out double changeShare, bool allowHalfDouble = false)
    {
        changeShare = 0;
        if (reference.Count == 0 || predicted.Count == 0 || normal.Count < 2)
            return null;
        var windows = normal.Zip(normal.Skip(1))
            .Where(pair => Math.Abs(pair.Second.Bpm / pair.First.Bpm - 1) >= 0.01)
            .Select(pair => (Start: pair.Second.Time - 4 * pair.First.BeatLength,
                End: pair.Second.Time + 4 * pair.Second.BeatLength)).ToArray();
        if (windows.Length == 0)
            return null;
        bool Inside(double time) => windows.Any(w => time >= w.Start && time < w.End);
        var beats = Beats(reference, reference[0].Time, endMs);
        var heard = beats.Where(Inside).ToArray();
        if (heard.Length < 4)
            return null;
        changeShare = heard.Length / (double)beats.Count;
        var candidate = Beats(predicted, reference[0].Time, endMs);
        if (allowHalfDouble)
            return GridScore.Harmonic(BeatShare(beats, reference, predicted, Inside),
                BeatShare(candidate, predicted, reference, Inside));
        var proposed = candidate.Where(Inside).ToArray();
        if (proposed.Length == 0)
            return 0;
        double recall = heard.Count(t => Nearest(predicted, t, 1) <= 10) / (double)heard.Length;
        double precision = proposed.Count(t => Nearest(reference, t, 1) <= 10) / (double)proposed.Length;
        return GridScore.Harmonic(recall, precision);
    }

    // An extra beat counts only at the midpoint between two adjacent slower beats.
    // Its actual neighbours must land on those beats. This rules out a shifted 1:1
    // grid, four-against-three and quarter-time even where some subdivisions coincide.
    private static bool BetweenBeats(IReadOnlyList<double> beats, int i, IReadOnlyList<TimingPoint> own,
        IReadOnlyList<TimingPoint> other)
    {
        double t = beats[i];
        int j = SectionAt(other, t);
        var line = other[j];
        double step = line.BeatLength;
        double before = line.Time + Math.Floor((t - line.Time) / step) * step;
        if (Math.Abs(t - (before + step / 2)) > 10)
            return false;
        double after = before + step;
        if (j + 1 < other.Count)
            after = Math.Min(after, other[j + 1].Time);
        if (Math.Abs(t - (before + after) / 2) > 10)
            return false;

        // Extend only at the ends of the scoring window. Never extrapolate across a tempo change.
        double previous = i > 0 ? beats[i - 1] : t - own[SectionAt(own, t)].BeatLength;
        double next = i + 1 < beats.Count ? beats[i + 1] : t + own[SectionAt(own, t)].BeatLength;
        return Math.Abs(previous - before) <= 10 && Math.Abs(next - after) <= 10;
    }

    private static double BeatShare(List<double> beats, IReadOnlyList<TimingPoint> own,
        IReadOnlyList<TimingPoint> other, Func<double, bool>? inside = null, int? denominator = null)
    {
        int count = 0, hits = 0;
        for (int i = 0; i < beats.Count; i++)
        {
            if (inside is not null && !inside(beats[i]))
                continue;
            count++;
            // Require two adjacent subdivisions so an isolated extra beat isn't a tempo change.
            if (Nearest(other, beats[i], 1) <= 10 ||
                (BetweenBeats(beats, i, own, other) &&
                 ((i >= 2 && BetweenBeats(beats, i - 2, own, other)) ||
                  (i + 2 < beats.Count && BetweenBeats(beats, i + 2, own, other)))))
                hits++;
        }
        count = denominator ?? count;
        return count == 0 ? 0 : Math.Min(1, hits / (double)count);
    }

    private static int SectionAt(IReadOnlyList<TimingPoint> reds, double time)
    {
        int lo = 0, hi = reds.Count;
        while (lo + 1 < hi)
        {
            int mid = lo + (hi - lo) / 2;
            if (reds[mid].Time <= time)
                lo = mid;
            else
                hi = mid;
        }
        return lo;
    }

    /// <summary>Whole beats in [start, end), with section 0 extended backwards.</summary>
    public static List<double> Beats(IReadOnlyList<TimingPoint> reds, double start, double end)
    {
        var beats = new List<double>();
        for (int i = 0; i < reds.Count; i++)
        {
            double t0 = reds[i].Time, step = reds[i].BeatLength;
            double limit = i + 1 < reds.Count ? Math.Min(end, reds[i + 1].Time) : end;
            double from = i == 0 ? start : Math.Max(start, t0);
            for (double k = Math.Ceiling((from - t0) / step); ; k++)
            {
                double t = t0 + k * step;
                if (t >= limit) break;
                if (t >= start) beats.Add(t);
            }
        }
        return beats;
    }

    /// <summary>Distance from <paramref name="time"/> to the nearest 1/<paramref name="division"/> beat of the timing.</summary>
    public static double Nearest(IReadOnlyList<TimingPoint> reds, double time, int division) => Math.Abs(NearestSigned(reds, time, division));

    /// <summary>Nearest beat minus <paramref name="time"/> (positive: the timing's beat is later).</summary>
    public static double NearestSigned(IReadOnlyList<TimingPoint> reds, double time, int division)
    {
        int s = SectionAt(reds, time);
        double t0 = reds[s].Time, step = reds[s].BeatLength / division;
        double k = Math.Floor((time - t0) / step);
        double before = t0 + k * step, after = before + step;
        if (s + 1 < reds.Count && after >= reds[s + 1].Time) after = reds[s + 1].Time;
        double best = time - before <= after - time ? before - time : after - time;
        if (s > 0 && k == 0)
        {
            // Just after a red line: the previous section's last beat may be closer.
            double prevStep = reds[s - 1].BeatLength / division;
            double last = reds[s - 1].Time + (Math.Ceiling((t0 - reds[s - 1].Time) / prevStep) - 1) * prevStep;
            if (Math.Abs(last - time) < Math.Abs(best)) best = last - time;
        }
        return best;
    }

    /// <summary>
    /// The shift that puts the most errors within <paramref name="window"/> ms: the middle of the largest group that
    /// fits in twice the window (so the window covers it from either end), the smallest such shift on a tie (offset conventions differ by tens of ms, not by half a
    /// beat; at half tempo either half gives the same score). The plain median of all errors falls between
    /// two groups when a grid is at half the map's tempo (half the beats on it, half a beat off) and matches neither
    /// (docs/PHASE1-STATUS.md E67).
    /// </summary>
    private static double AgreedShift(double[] sorted, double window, double maxShiftMs)
    {
        if (sorted.Length == 0) return double.NaN;
        double best = 0;
        int bestCount = 0;
        for (int i = 0, j = 0; i < sorted.Length; i++)
        {
            while (j < sorted.Length && sorted[j] - sorted[i] <= 2 * window) j++;
            double centre = (sorted[i] + sorted[j - 1]) / 2;
            if (Math.Abs(centre) <= maxShiftMs &&
                (j - i > bestCount || (j - i == bestCount && Math.Abs(centre) < Math.Abs(best))))
            {
                bestCount = j - i;
                best = centre;
            }
        }
        return best;
    }

    private static double Percentile(double[] sorted, double q)
    {
        if (sorted.Length == 0) return double.NaN;
        double pos = q * (sorted.Length - 1);
        int lo = (int)Math.Floor(pos), hi = (int)Math.Ceiling(pos);
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo);
    }
}
