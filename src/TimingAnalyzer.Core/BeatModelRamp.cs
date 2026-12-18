namespace TimingAnalyzer.Core;

/// <summary>Check tempo levels and refit gradual tempo changes using the model's beat peaks.</summary>
public static partial class BeatModelRamp
{
    private static readonly MultiBpmOptions Options = new();
    private static readonly int[] Steps = Options.RampSmoothBeats.Union(Options.RampStepBeats).ToArray();
    private const double LandingWindowMs = 5000;
    private const double AnchorToleranceMs = 15, MinAgreement = 0.85;

    public static IReadOnlyList<TimingSection> Refine(IReadOnlyList<TimingSection> lines, float[] beat,
        double[] peaks, double endMs, bool fitEnding = true, bool correctLevels = true)
    {
        if (lines.Count < 2 || peaks.Length < 2 * BeatPhase.MinSectionBeats)
            return lines;
        if (correctLevels && CorrectLevels(lines, peaks, endMs) is { } corrected)
            return corrected;

        // Only revisit a single cluster of changes. The last section may hide a second ramp.
        if (lines[^1].TimeMs - lines[1].TimeMs > Options.RampMaxMs)
            return lines;

        var a = Anchor(lines[0], lines[1].TimeMs, beat, peaks, before: true);
        if (a is null)
            return lines;
        var b = Anchor(lines[^1], endMs, beat, peaks, before: false);
        List<TimingSection>? ending = null;
        int step = 0;
        if (b is null && fitEnding)
        {
            (ending, step) = Ending(lines[^1], peaks);
            b = ending?[0];
        }
        if (b is null)
            return lines;
        double change = Math.Max(a.Bpm, b.Bpm) / Math.Min(a.Bpm, b.Bpm) - 1;
        if (change < Options.RampMinChange || change > 0.25)
            return lines;

        double left = 60000 / a.Bpm, right = 60000 / b.Bpm;
        double from = Math.Max(a.TimeMs + BeatPhase.MinBeats * left, b.TimeMs - Options.RampMaxMs);
        double stop = ending?[1].TimeMs ?? endMs;
        double to = Math.Min(stop - BeatPhase.MinBeats * right, b.TimeMs + LandingWindowMs);
        // If both transitions are present, require the same step size on the way in and out.
        var (winner, _) = Search(a, b, from, to, peaks, ending is null ? Steps : [step]);
        if (winner is null)
            return lines;
        if (ending is not null)
            winner.AddRange(ending.Skip(1));

        double Total(IReadOnlyList<TimingSection> grid) =>
            BeatModelTiming.GridBeats(grid, lines[0].TimeMs, endMs).Sum(t => Evidence(peaks, t));
        return Total(winner) >= Total(lines) + 4 ? winner : lines;
    }

    // A long, regular staircase can start at half the tracker's pulse and end at full speed.
    // Check the original sections before choosing between a merged grid and the model's lines.
    public static IReadOnlyList<TimingSection>? LongSteps(IReadOnlyList<TimingSection> raw, double[] peaks, double endMs)
    {
        if (raw.Count < 6 || raw[^1].TimeMs - raw[1].TimeMs <= Options.RampMaxMs)
            return null;
        double start = raw[1].TimeMs;
        double final = Math.Round(raw[^1].Bpm);
        if (Math.Abs(raw[^1].Bpm - final) > 0.1 || final < Options.MinBpm || final > Options.MaxBpm)
            return null;

        int Hits(double time, double period, int count)
        {
            int hits = 0;
            for (int k = 0; k < count; k++)
                if (Distance(peaks, time + k * period) <= AnchorToleranceMs)
                    hits++;
            return hits;
        }

        const int anchor = BeatPhase.MinSectionBeats;
        foreach (double scale in new[] { 1.0, 0.5 })
        {
            double initial = Math.Round(raw[0].Bpm * scale);
            if (initial < Options.MinBpm || Math.Abs(initial - raw[0].Bpm * scale) > 0.1 ||
                Math.Abs(final / initial - 1) < 0.25)
                continue;
            double period = 60000 / initial;
            if (start - raw[0].TimeMs < anchor * period - AnchorToleranceMs ||
                Math.Abs(Math.IEEERemainder(start - raw[0].TimeMs, period)) > AnchorToleranceMs ||
                Hits(start - anchor * period, period, anchor) < MinAgreement * anchor)
                continue;

            foreach (int step in Options.RampStepBeats)
            {
                for (int count = 6; count <= 48; count++)
                {
                    double increment = (final - initial) / count;
                    if (increment != Math.Round(increment))
                        continue;
                    var slope = new Slope(initial, increment, null);
                    double at = start;
                    int first = 0, second = 0;
                    for (int j = 1; j < count; j++)
                    {
                        double length = slope.Period(j);
                        int hits = Hits(at, length, step);
                        if (j <= count / 2)
                            first += hits;
                        else
                            second += hits;
                        at += length * step;
                    }
                    if (Math.Abs(at - raw[^1].TimeMs) > LandingWindowMs || at - start <= Options.RampMaxMs ||
                        at + anchor * 60000 / final > endMs ||
                        first < MinAgreement * step * (count / 2) ||
                        second < MinAgreement * step * (count - 1 - count / 2) ||
                        Hits(at, 60000 / final, anchor) < MinAgreement * anchor)
                        continue;
                    return Compact(new(raw[0].TimeMs, initial), new(at, final), start, slope, count - 1, step);
                }
            }
        }
        return null;
    }

    private static IReadOnlyList<TimingSection>? CorrectLevels(IReadOnlyList<TimingSection> lines,
        double[] peaks, double endMs)
    {
        bool Supported(int start, int stop, double bpm, int minimum, bool allowSubdivisions = false)
        {
            double from = lines[start].TimeMs, to = stop == lines.Count ? endMs : lines[stop].TimeMs;
            double period = 60000 / bpm;
            int count = (int)Math.Round((to - from) / period);
            if (count < minimum || (stop < lines.Count && Math.Abs(from + count * period - to) > AnchorToleranceMs))
                return false;
            int hits = 0;
            for (int k = 0; k < count; k++)
                if (Distance(peaks, from + k * period) <= AnchorToleranceMs)
                    hits++;
            if (hits < MinAgreement * count)
                return false;
            if (allowSubdivisions)
                return true;
            int heard = peaks.Count(t => t >= from - AnchorToleranceMs && t < to - AnchorToleranceMs);
            return hits >= 0.8 * heard;
        }

        // Busy eighth notes can double a slow plateau. Require short steps on both slopes.
        bool Slope(int i, int direction, double bpm)
        {
            double near = lines[i + direction].Bpm, far = lines[i + 2 * direction].Bpm;
            int step = direction < 0 ? i - 1 : i + 1;
            double beats = (lines[step + 1].TimeMs - lines[step].TimeMs) * near / 60000;
            return beats is >= 1 and <= 8.1 && near >= bpm && near <= 1.05 * bpm &&
                near < far && far < lines[i + 3 * direction].Bpm;
        }
        for (int i = 3; i + 3 < lines.Count; i++)
        {
            double half = lines[i].Bpm / 2;
            if (half < Options.MinBpm || half > Options.HalfTempoMaxBpm ||
                !Slope(i, -1, half) || !Slope(i, 1, half) ||
                !Supported(i, i + 1, half, BeatPhase.MinSectionBeats, allowSubdivisions: true))
                continue;
            var result = lines.ToArray();
            result[i] = lines[i] with { Bpm = half };
            return result;
        }

        // Two sustained fast sections must independently favour every other beat.
        int n = lines.Count;
        const double fastBpm = 240;
        if (n < 3 || lines[^2].Bpm < fastBpm || lines[^1].Bpm < fastBpm ||
            !Supported(n - 2, n - 1, lines[^2].Bpm / 2, BeatPhase.MinSectionBeats) ||
            !Supported(n - 1, n, lines[^1].Bpm / 2, BeatPhase.MinSectionBeats))
            return null;
        var tail = lines.ToList();
        tail[^2] = lines[^2] with { Bpm = lines[^2].Bpm / 2 };
        tail[^1] = lines[^1] with { Bpm = lines[^1].Bpm / 2 };

        // Work back through short fragments counted as four pulses per three beats.
        int stop = n - 2;
        while (stop > 1)
        {
            int start = Math.Max(1, stop - 3);
            for (; start < stop; start++)
            {
                double duration = lines[stop].TimeMs - lines[start].TimeMs;
                double estimate = 0.75 * lines[start].Bpm;
                double bpm = Math.Round(Math.Round(duration * estimate / 60000) * 60000 / duration);
                if (bpm < Options.MinBpm || Math.Abs(bpm / estimate - 1) > 0.01 ||
                    !Supported(start, stop, bpm, 2 * BeatPhase.MinBeats))
                    continue;
                tail.RemoveRange(start + 1, stop - start - 1);
                tail[start] = lines[start] with { Bpm = bpm };
                break;
            }
            if (start == stop)
                break;
            stop = start;
        }
        return tail;
    }

    // Fit each short monotone run independently. A second transition elsewhere in the song
    // must not prevent checking this one, or force both transitions to have the same slope.
    public static IReadOnlyList<TimingSection> FitGradual(IReadOnlyList<TimingSection> lines,
        double[] peaks, double endMs)
    {
        const int anchor = BeatPhase.MinSectionBeats;
        if (lines.Count < 4 || peaks.Length < 3 * anchor)
            return lines;

        bool Steady(int i) => ((i + 1 < lines.Count ? lines[i + 1].TimeMs : endMs) - lines[i].TimeMs)
            * lines[i].Bpm / 60000 >= anchor;
        List<TimingSection>? result = null;
        int next = 0;
        for (int i = 0; i + 3 < lines.Count; i++)
        {
            if (!Steady(i))
                continue;
            int j = i + 1;
            while (j < lines.Count && !Steady(j))
                j++;
            if (j == lines.Count || j < i + 3)
                continue;
            var a = lines[i];
            var b = lines[j];
            double change = b.Bpm - a.Bpm;
            if (Math.Abs(change / a.Bpm) is < 0.02 or > 0.25 ||
                b.TimeMs - lines[i + 1].TimeMs > Options.RampMaxMs ||
                !Enumerable.Range(i, j - i).All(k => (lines[k + 1].Bpm - lines[k].Bpm) * change > 0))
                continue;
            var fit = GradualRun(lines, i, j, peaks, j + 1 < lines.Count ? lines[j + 1].TimeMs : endMs);
            if (fit is null)
                continue;
            result ??= [];
            result.AddRange(lines.Skip(next).Take(i - next + 1));
            result.AddRange(fit.Skip(1));
            next = j + 1;
            i = j - 1;
        }
        if (result is null)
            return lines;
        result.AddRange(lines.Skip(next));
        return result;
    }

    private static List<TimingSection>? GradualRun(IReadOnlyList<TimingSection> lines,
        int i, int j, double[] peaks, double stop)
    {
        var a = lines[i];
        var b = lines[j];
        double left = 60000 / a.Bpm, right = 60000 / b.Bpm;
        double first = a.TimeMs + Math.Round((lines[i + 1].TimeMs - a.TimeMs) / left) * left;
        const int margin = 8, anchor = BeatPhase.MinSectionBeats;
        // Model peaks and raw detector times can differ by a few ms across the entire song.
        double? Phase(double t, double period)
        {
            var offsets = Enumerable.Range(margin, anchor - margin)
                .Select(k => SignedDistance(peaks, t + k * period))
                .Where(x => Math.Abs(x) <= AnchorToleranceMs).ToArray();
            return offsets.Length >= MinAgreement * (anchor - margin) ? offsets.Average() : null;
        }
        if (Phase(first - left, -left) is not { } before || Phase(b.TimeMs, right) is not { } after ||
            Math.Abs(before - after) > 6)
            return null;
        double phase = (before + after) / 2;

        // Demand a net improvement of at least one missed beat over the existing grid.
        double best = AnchorToleranceMs;
        List<TimingSection>? winner = null;
        for (int start = -margin; start <= margin; start++)
        {
            double from = first + start * left;
            for (int count = anchor; count <= 96; count++)
            {
                var slope = new Slope(a.Bpm, (b.Bpm - a.Bpm) / count, null);
                double at = from;
                for (int k = 1; k < count; k++)
                    at += slope.Period(k);
                if (at > b.TimeMs + margin * right || at >= stop || at - from > Options.RampMaxMs)
                    break;
                double landing = b.TimeMs + Math.Round((at - b.TimeMs) / right) * right;
                if (at < b.TimeMs - margin * right || Math.Abs(at - landing) > 6)
                    continue;

                double gain = 0;
                int early = 0, late = 0;
                at = from;
                for (int k = 1; k <= count; k++)
                {
                    double delta = SignedDistance(peaks, at + phase);
                    if (Math.Abs(delta) <= 10)
                    {
                        if (2 * k <= count)
                            early++;
                        else
                            late++;
                    }
                    double old = BeatModelTiming.Nearest(lines, at + delta);
                    gain += Math.Min(old, AnchorToleranceMs) - Math.Min(Math.Abs(delta), AnchorToleranceMs);
                    at += slope.Period(k);
                }
                if (early < MinAgreement * (count / 2) || late < MinAgreement * (count - count / 2) ||
                    gain <= best)
                    continue;
                best = gain;
                winner = Compact(a, b with { TimeMs = landing }, from, slope, count - 1, 1);
            }
        }
        return winner;
    }

    internal static double Distance(double[] peaks, double t) => Math.Abs(SignedDistance(peaks, t));

    private static double SignedDistance(double[] peaks, double t)
    {
        int i = Array.BinarySearch(peaks, t);
        if (i >= 0)
            return 0;
        i = ~i;
        double left = i > 0 ? t - peaks[i - 1] : double.PositiveInfinity;
        double right = i < peaks.Length ? peaks[i] - t : double.PositiveInfinity;
        return left <= right ? -left : right;
    }

    // A predicted beat earns at most half a point. Extra peaks in a drum fill earn nothing.
    private static double Evidence(double[] peaks, double t)
    {
        double error = Distance(peaks, t);
        return Math.Exp(-error * error / 200) - 0.5;
    }

    // A late tempo change can contaminate the anchor window. Locate the sustained run of the
    // middle tempo, then test a closing ramp against a direct switch to the last four heard beats.
    private static (List<TimingSection>? Grid, int Step) Ending(TimingSection line, double[] peaks)
    {
        double length = 60000 / line.Bpm;
        double bpm = Math.Round(180000 / (peaks[^1] - peaks[^4]));
        if (line.Bpm < Options.MinBpm || line.Bpm > Options.MaxBpm ||
            bpm < Options.MinBpm || bpm > Options.MaxBpm || Math.Abs(bpm / line.Bpm - 1) < Options.RampMinChange)
            return default;
        double period = 60000 / bpm;
        double phase = peaks[^4];
        for (int i = 1; i <= 3; i++)
            if (Math.Abs(peaks[peaks.Length - 4 + i] - phase - i * period) > AnchorToleranceMs)
                return default;

        int run = 0;
        double last = line.TimeMs;
        for (double t = line.TimeMs; t < phase; t += length)
        {
            if (Distance(peaks, t) <= AnchorToleranceMs)
            {
                run++;
                last = t;
            }
            else if (run >= BeatPhase.MinSectionBeats)
                break;
            else
                run = 0;
        }
        if (run < BeatPhase.MinSectionBeats || phase - last > Options.RampMaxMs ||
            phase - last < Options.RampMinGapBeats * Math.Min(period, length))
            return default;

        var middle = line with { TimeMs = last - (run - 1) * length };
        int heard = peaks.Count(t => t >= middle.TimeMs - AnchorToleranceMs && t <= last + AnchorToleranceMs);
        if (run < MinAgreement * heard)
            return default;

        return Search(middle, new(phase, bpm), last - 10 * length, peaks[^1] + Options.RampLandMs, peaks, Steps, closing: true);
    }

    // Bias selects a common rounding threshold for the whole ramp. It never changes the endpoints.
    private readonly record struct Slope(double Initial, double Increment, double? Bias)
    {
        public double Period(int index)
        {
            double bpm = Initial + index * Increment;
            if (Bias is { } bias)
                bpm = Math.Floor(bpm + bias + 1e-9);
            return 60000 / bpm;
        }
    }

    private static (List<TimingSection>? Grid, int Step) Search(TimingSection a, TimingSection b,
        double from, double to, double[] peaks, int[] steps, bool closing = false)
    {
        double left = 60000 / a.Bpm, right = 60000 / b.Bpm;

        // Score every plain switch and ramp over the same window on the two fitted grids.
        double Tail(double start)
        {
            double sum = 0;
            for (double t = start; t < to; t += right)
                sum += Evidence(peaks, t);
            return sum;
        }

        double best = double.NegativeInfinity, plain = double.NegativeInfinity, prefix = 0;
        (List<TimingSection>? Grid, int Step) winner = default;

        void TryRamp(double start, int count, int step, Slope slope)
        {
            double end = start;
            for (int j = 1; j <= count; j++)
                end += step * slope.Period(j);
            double landing = b.TimeMs + Math.Round((end - b.TimeMs) / right) * right;
            if (Math.Abs(landing - end) > Options.RampLandMs || landing >= to ||
                landing < b.TimeMs - LandingWindowMs || landing - start > Options.RampMaxMs ||
                (closing && landing > b.TimeMs))
                return;
            // A short ending has only a few beats to establish phase. Preserve the continuous join.
            if (closing)
                landing = end;

            double at = start, support = 0;
            for (int j = 1; j <= count; j++)
            {
                double length = slope.Period(j);
                for (int k = 0; k < step; k++)
                    support += Evidence(peaks, at + k * length);
                at += step * length;
            }
            // Require support inside the ramp itself and prefer fewer lines on close fits.
            double score = prefix + support + Tail(landing) - 0.1 * count;
            if (support >= 0.2 * count * step && score > best)
            {
                best = score;
                winner = (Compact(a, b with { TimeMs = landing }, start, slope, count, step), step);
            }
        }

        double first = a.TimeMs + Math.Ceiling((from - a.TimeMs) / left) * left;
        for (double start = first; start < to; start += left)
        {
            double next = b.TimeMs + Math.Ceiling((start - b.TimeMs) / right) * right;
            plain = Math.Max(plain, prefix + Tail(next));
            foreach (int step in steps)
            {
                int limit = (int)Math.Min(100, (to - start) / Math.Min(left, right));
                for (int count = 2; count * step <= limit; count++)
                {
                    double increment = (b.Bpm - a.Bpm) / (count + 1);
                    TryRamp(start, count, step, new(a.Bpm, increment, null));
                    // Whole-BPM steps accumulate timing error. Test the possible rounding thresholds
                    // when the final beats give us an independent phase check.
                    if (closing && Math.Abs(increment) >= 1)
                        for (int i = 0; i <= count; i++)
                            TryRamp(start, count, step, new(a.Bpm, increment, (double)i / (count + 1)));
                }
            }
            prefix += Evidence(peaks, start);
        }
        return best >= plain + 2 ? winner : default;
    }

    private static List<TimingSection> Compact(TimingSection a, TimingSection b, double at,
        Slope slope, int count, int step)
    {
        var result = new List<TimingSection> { a };
        for (int j = 1; j <= count; j++)
        {
            double length = slope.Period(j);
            double next = slope.Period(j + 1);
            // Averaging two short steps keeps the next line fixed. Limit midpoint motion to 4 ms.
            bool pair = step <= 2 && j < count && Math.Abs(length - next) * step / 2 <= 4;
            if (pair)
            {
                length = (length + next) / 2;
                j++;
            }
            result.Add(new(at, 60000 / length));
            at += (pair ? 2 : 1) * step * length;
        }
        result.Add(b);
        return result;
    }

    // Keep away from the transition and intro/outro. Refit phase for each beat level and require
    // agreement in both directions so that half-time and double-time cannot tie the actual pulse.
    private static TimingSection? Anchor(TimingSection line, double end, float[] beat, double[] peaks, bool before)
    {
        double span = end - line.TimeMs;
        double from = line.TimeMs + (before ? 0.1 : 0.4) * span, to = from + 0.5 * span;
        var heard = peaks.Where(t => t >= from && t < to).ToArray();
        if (heard.Length < BeatPhase.MinSectionBeats)
            return null;
        foreach (double scale in new[] { 1, 1.5, 2.0 / 3, 0.5, 2 })
        {
            double bpm = line.Bpm * scale;
            if (Math.Abs(bpm - Math.Round(bpm)) <= 0.01)
                bpm = Math.Round(bpm);
            if (bpm < Options.MinBpm || bpm > Options.MaxBpm)
                continue;
            double length = 60000 / bpm;
            if (BeatPhase.FirstBeat(beat, length, from, to) is not { } phase)
                continue;
            int hits = heard.Count(t => Math.Abs(Math.IEEERemainder(t - phase, length)) <= AnchorToleranceMs);
            if (hits >= MinAgreement * Math.Max(heard.Length, (to - from) / length))
                return new(phase + Math.Round((line.TimeMs - phase) / length) * length, bpm);
        }
        return null;
    }
}
