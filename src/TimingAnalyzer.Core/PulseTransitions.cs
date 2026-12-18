namespace TimingAnalyzer.Core;

/// <summary>Recover tempo changes from accents between stretches where the beat model keeps time.</summary>
public static class PulseTransitions
{
    private const double Tolerance = 15;
    private const double MaxGap = 12000;

    /// <summary>When the detector split the song, require its final section to confirm the return.</summary>
    public static TimingSection[]? RecoverBreak(IReadOnlyList<TimingSection> sections, double[] peaks, double[] envelope)
    {
        if (sections.Count == 0)
            return null;
        var tail = sections[^1];
        var fit = RecoverBreak(tail, peaks, envelope);
        if (sections.Count > 1 && fit is not null && Math.Abs(fit[^1].TimeMs - tail.TimeMs) > Tolerance)
            return null;
        return fit;
    }

    /// <summary>A short change can leave two long sections at the same tempo but on different beats.</summary>
    public static TimingSection[]? RecoverBreak(TimingSection single, double[] peaks, double[] envelope)
    {
        double bpm = Math.Round(single.Bpm / 2);
        if (single.Bpm < 200 || Math.Abs(single.Bpm - 2 * bpm) > 0.05 || peaks.Length < 128)
            return null;
        double period = 60000 / bpm;
        const int anchor = 64;
        if (peaks[^1] - peaks[0] < 2 * anchor * period)
            return null;

        // Fold the two ends separately. A strong off-beat alone cannot choose between even and odd beats.
        double? Phase(double start)
        {
            var times = peaks.Where(t => t >= start && t <= start + anchor * period).ToArray();
            if (times.Length < anchor * 0.9 || times.Length > 2 * anchor)
                return null;
            double Centre(double t) => Math.IEEERemainder(t, period);
            var centre = times.MaxBy(t => times.Count(q => Math.Abs(Centre(q - t)) <= Tolerance));
            var errors = times.Select(t => Centre(t - centre)).Where(x => Math.Abs(x) <= Tolerance).Order().ToArray();
            if (errors.Length < anchor * 0.9 || errors.Length < times.Length * 0.55)
                return null;
            return Centre(centre + errors[errors.Length / 2]);
        }
        if (Phase(peaks[0]) is not { } left || Phase(peaks[^1] - anchor * period) is not { } right ||
            Math.Abs(Math.IEEERemainder(right - left, period / 2)) < 2 * Tolerance)
            return null;

        bool Heard(double t) => BeatModelRamp.Distance(peaks, t) <= Tolerance;
        double first = left + Math.Ceiling((Math.Max(0, peaks[0] - Tolerance) - left) / period) * period;
        double last = right + Math.Floor((peaks[^1] + Tolerance - right) / period) * period;
        double Edge(double origin, double step)
        {
            double edge = origin;
            int hits = 0;
            for (double t = origin; t >= first - 1 && t <= last + 1; t += step)
            {
                if (!Heard(t))
                    continue;
                edge = t;
                hits++;
                if (Enumerable.Range(1, 4).Count(i => Heard(t + i * step)) <= 1)
                    break;
            }
            return hits >= anchor && hits >= 0.9 * Math.Abs((edge - origin) / step) ? edge : double.NaN;
        }
        double a = Edge(first, period), b = Edge(last, -period);
        if (!(b > a && b - a <= MaxGap))
            return null;

        // Require an integral beat count, a clean landing and independent onset evidence inside the gap.
        var smooth = SectionCheck.Smooth(envelope);
        var (mean, sd) = SectionCheck.Stats(smooth, a, b);
        if (sd <= 0)
            return null;
        double best = 0;
        TimingSection[]? result = null;
        // A strong onset can mark the downbeat even when the model misses that one peak.
        bool Start(double t) => Heard(t) || SectionCheck.Mean(smooth, period, t, t, t + 1) >= mean + sd;
        // Extra peaks can carry the backward scan into the break. Also try three beats later.
        foreach (double from in Enumerable.Range(0, 5).Select(k => a + k * period).Where(Start))
            foreach (double to in Enumerable.Range(-3, 8).Select(k => b - k * period).Where(Heard))
            {
                double gap = to - from;
                for (int n = 8; n <= 1.5 * gap / period; n++)
                {
                    double tempo = Math.Round(60000 * n / gap);
                    double step = 60000 / tempo;
                    if (tempo < 0.67 * bpm || Math.Abs(tempo / bpm - 1) < 0.05 || Math.Abs(n * step - gap) > 5)
                        continue;
                    int hits = Enumerable.Range(1, n - 1).Count(i => Heard(from + step * i));
                    if (hits < (n - 1) * 0.5)
                        continue;
                    double fit = (SectionCheck.Mean(smooth, step, from, from + step / 2, to - step / 2) - mean) / sd;
                    if (fit > 0.5 && hits * fit > best)
                    {
                        best = hits * fit;
                        // Reject a long break instead of truncating it to a weaker, shorter fit.
                        result = n * step <= MaxGap
                            ? [new(first, bpm), new(from, tempo), new(from + n * step, bpm)]
                            : null;
                    }
                }
            }
        return result;
    }

    public static IReadOnlyList<TimingSection> Refine(IReadOnlyList<TimingSection> lines, double[] envelope,
        double[] peaks, double endMs)
    {
        if (lines.Count < 2 || envelope.Length == 0 || peaks.Length < BeatPhase.MinSectionBeats)
            return lines;

        var result = new List<TimingSection>();
        int lastHalf = -1;
        double departure = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (EarlyReturn(lines, i, peaks, endMs))
                line = line with { Bpm = lines[i + 1].Bpm };
            double end = i + 1 < lines.Count ? lines[i + 1].TimeMs : endMs;
            var slower = HalfTempo(line, end, peaks);
            if (slower is not null)
            {
                double landing = Supported(slower, slower.TimeMs, end, peaks, forward: true);
                if (lastHalf >= 0 && landing - departure is > 0 and <= MaxGap &&
                    result.Skip(lastHalf + 1).All(p => p.Bpm > slower.Bpm * 1.5))
                {
                    var previous = result[lastHalf];
                    var fit = Trace(envelope, peaks, departure, landing, 60000 / previous.Bpm, 60000 / slower.Bpm, turn: false);
                    if (fit != null)
                    {
                        result.RemoveRange(lastHalf + 1, result.Count - lastHalf - 1);
                        result.AddRange(fit.Take(fit.Count - 1));
                        slower = fit[^1];
                    }
                }
                lastHalf = result.Count;
                departure = Supported(slower, slower.TimeMs, end, peaks, forward: false);
                line = slower;
            }
            result.Add(line);
            if (slower is null && end - line.TimeMs > MaxGap)
            {
                lastHalf = -1;
                RecoverTurns(result, line, end, peaks, envelope);
            }
        }
        for (int i = 1; i < result.Count; i++)
            if (result[i].TimeMs <= result[i - 1].TimeMs)
                return lines;
        return result.SequenceEqual(lines) ? lines : result;
    }

    // A fill can suggest a spurious intermediate tempo. Prefer the following grid if it already
    // lands on both boundaries and explains more beats in the gap between two steady passages.
    private static bool EarlyReturn(IReadOnlyList<TimingSection> lines, int i, double[] peaks, double endMs)
    {
        if (i == 0 || i + 1 >= lines.Count)
            return false;
        var before = lines[i - 1];
        var middle = lines[i];
        var next = lines[i + 1];
        double gap = next.TimeMs - middle.TimeMs;
        double left = 60000 / before.Bpm, right = 60000 / next.Bpm;
        int count = (int)Math.Round(gap / right);
        double stop = i + 2 == lines.Count ? endMs : lines[i + 2].TimeMs;
        if (count is < 4 or > 16 || Math.Abs(gap - count * right) > 8 ||
            middle.TimeMs - before.TimeMs < 16 * left || stop - next.TimeMs < 15.9 * right ||
            middle.Bpm <= before.Bpm || middle.Bpm >= next.Bpm ||
            BeatModelRamp.Distance(peaks, middle.TimeMs) > Tolerance)
            return false;

        int Hits(double start, double period, int n) =>
            Enumerable.Range(0, n).Count(k => BeatModelRamp.Distance(peaks, start + k * period) <= Tolerance);
        int original = Hits(middle.TimeMs, 60000 / middle.Bpm, (int)Math.Round(gap * middle.Bpm / 60000));
        return original <= 1 && Hits(middle.TimeMs, right, count) >= original + 2 &&
            Hits(middle.TimeMs - 16 * left, left, 16) >= 12 && Hits(next.TimeMs, right, 16) >= 8;
    }

    // Compare both phases of the half-tempo grid. Strong offbeats rule out halving a real fast run.
    private static TimingSection? HalfTempo(TimingSection line, double end, double[] peaks)
    {
        if (line.Bpm < 240)
            return null;
        double period = 60000 / line.Bpm;
        int pairs = (int)((end - line.TimeMs) / (2 * period));
        if (pairs < BeatPhase.MinSectionBeats)
            return null;
        int Hits(double start, double step)
        {
            int hits = 0;
            for (int k = 0; k < pairs; k++)
                if (BeatModelRamp.Distance(peaks, start + k * step) <= Tolerance)
                    hits++;
            return hits;
        }
        int even = Hits(line.TimeMs, 2 * period), odd = Hits(line.TimeMs + period, 2 * period);
        if (Math.Max(even, odd) < 0.7 * pairs || Math.Min(even, odd) > 0.2 * pairs)
            return null;
        double bpm = line.Bpm / 2;
        double start = line.TimeMs + (odd > even ? period : 0);
        double rounded = Math.Round(bpm);
        if (Math.Abs(bpm - rounded) < 0.05 && Hits(start, 60000 / rounded) >= Math.Max(even, odd))
            bpm = rounded;
        return new(start, bpm);
    }

    // Four consecutive matches locate the stable side of a transition. The last match can already be drifting.
    private static double Supported(TimingSection line, double start, double end, double[] peaks, bool forward)
    {
        double length = 60000 / line.Bpm;
        int count = (int)Math.Ceiling((end - start) / length);
        int run = 0;
        for (int k = 0; k < count; k++)
        {
            double t = start + (forward ? k : count - k - 1) * length;
            run = BeatModelRamp.Distance(peaks, t) <= Tolerance ? run + 1 : 0;
            if (run == 4)
                return forward ? t - 3 * length : t + 2 * length;
        }
        return double.NaN;
    }

    // A steady passage at the same tempo but off the old grid can hide two separate slowdowns.
    private static void RecoverTurns(List<TimingSection> result, TimingSection line, double end, double[] peaks,
        double[] envelope)
    {
        if (line.Bpm is < 100 or > 280)
            return;
        double period = 60000 / line.Bpm;
        int first = Array.BinarySearch(peaks, line.TimeMs);
        if (first < 0)
            first = ~first;
        for (int i = first; i < peaks.Length && peaks[i] < end; i++)
        {
            int begin = i;
            while (i + 1 < peaks.Length && peaks[i + 1] < end && Math.Abs(peaks[i + 1] - peaks[i] - period) <= Tolerance)
                i++;
            if (i - begin < 11 || Math.Abs(Math.IEEERemainder(peaks[begin] - line.TimeMs, period)) < 0.2 * period)
                continue;
            double a = peaks[begin + 4], b = peaks[i - 1];
            double left = Supported(line, line.TimeMs, peaks[begin], peaks, forward: false);
            double next = line.TimeMs + Math.Ceiling((peaks[i] - line.TimeMs) / period) * period;
            double right = Supported(line, next, end, peaks, forward: true);
            if (!(left > result[^1].TimeMs && a - left <= MaxGap && right - b <= MaxGap))
                continue;
            var into = Trace(envelope, peaks, left, a, period, period, turn: true);
            var back = Trace(envelope, peaks, b, right, period, period, turn: true);
            if (into == null || back == null)
                continue;
            result.AddRange(into);
            result.AddRange(back);
        }
    }

    private sealed record Step(int Index, double Period, int Division, double Score, Step? Previous);

    // Follow consecutive onset peaks. A two-beat edge can cross a weak hit. As a slowdown stretches,
    // allow half and quarter beats without interpreting each subdivision as a jump to double tempo.
    private static List<TimingSection>? Trace(double[] envelope, double[] peaks, double start, double end,
        double before, double after, bool turn)
    {
        const int radius = 22;
        const double latency = MultiBpmAnalyzer.PeakToOsuMs;
        int a = (int)Math.Round(start + latency), b = (int)Math.Round(end + latency);
        if (a < radius * 2 || b + radius * 2 >= envelope.Length || b - a < 5 * before)
            return null;
        var sample = envelope[a..b];
        Array.Sort(sample);
        double unit = sample[(int)(sample.Length * 0.95)];
        if (unit <= 0)
            unit = sample[^1];
        if (unit <= 0)
            return null;
        // Require double time between nearly equal endpoints to avoid tracing ordinary jitter.
        bool burst = !turn && Math.Abs(after - before) < 1;
        bool slow = !turn && !burst && after > before;
        double target = burst ? after / 2 : after;
        var paths = new List<Step>();
        Step? winner = null;
        double best = 2;
        for (int t = a - radius; t <= b + radius; t++)
        {
            if (envelope[t] < unit * 0.18 || envelope[t] <= envelope[t - 1] || envelope[t] != Max(t, radius))
                continue;
            double strength = Math.Min(1, envelope[t] / unit);
            if (BeatModelRamp.Distance(peaks, t - latency) <= Tolerance)
                strength += 0.38;
            if (t <= a + radius)
                paths.Add(new(t, before, 1, 0, null));
            var arrivals = new Dictionary<(int, int, int), Step>();
            for (int j = paths.Count - 1; j >= 0; j--)
            {
                var prev = paths[j];
                int gap = t - prev.Index;
                if (gap > 1200)
                    break;
                if (gap < 150)
                    continue;
                for (int option = 0; option < 2; option++)
                {
                    // During a slowdown, skipping a beat can jump to the wrong subdivision.
                    bool subdivide = option == 1 && slow && prev.Division < 4;
                    if (subdivide && prev.Period < 620)
                        continue;
                    int division = subdivide ? 2 * prev.Division : prev.Division;
                    int beats = subdivide ? 1 : option + 1;
                    double period = (double)gap * division / beats;
                    double delta = period / prev.Period - 1;
                    if (Math.Abs(delta) > 0.16 || period > 2000)
                        continue;
                    if (turn && (period < before * 0.9 || period > before * 1.6))
                        continue;
                    if (slow && (delta < -0.035 || period > target * 4 + 25))
                        continue;
                    if (!turn && !slow && (delta > 0.04 || period < target - 10))
                        continue;
                    double score = prev.Score + strength - 0.58 - 30 * delta * delta;
                    if (beats == 2)
                        score += Math.Min(0.4, Max(t - gap / 2, 7) / unit * 0.5) - 0.12;
                    if (subdivide)
                        score -= Math.Max(0, (850 - period) / 200);
                    var key = (prev.Index, division, beats);
                    if (arrivals.TryGetValue(key, out var old) && old.Score >= score)
                        continue;
                    var step = new Step(t, period, division, score, prev);
                    arrivals[key] = step;
                    double error = period / (target * division) - 1;
                    if (t >= b - radius && Math.Abs(error) < 0.15 && score - 20 * error * error > best)
                    {
                        winner = step;
                        best = score - 20 * error * error;
                    }
                }
            }
            paths.AddRange(arrivals.Values);
        }
        if (winner == null)
            return null;
        var steps = new List<TimingSection>();
        for (var p = winner; p.Previous != null; p = p.Previous)
            steps.Add(new(p.Previous.Index - latency, 60000 / p.Period));
        steps.Reverse();
        if (steps.Count < 4 || turn && steps.Min(s => s.Bpm) > 0.85 * 60000 / before)
            return null;
        steps.Add(new(winner.Index - latency, 60000 / after));
        MergeSteady(steps);
        return steps;

        double Max(int center, int width)
        {
            double peak = 0;
            for (int j = center - width; j <= center + width; j++)
                peak = Math.Max(peak, envelope[j]);
            return peak;
        }
    }

    // Replace a run of short estimates by one tempo only if every accent stays on that grid.
    private static void MergeSteady(List<TimingSection> steps)
    {
        for (int i = 0; i + 3 < steps.Count; i++)
        {
            int beats = 0, last = i;
            double tempo = 0;
            for (int j = i + 1; j < steps.Count; j++)
            {
                double span = steps[j].TimeMs - steps[j - 1].TimeMs;
                double count = span * steps[j - 1].Bpm / 60000;
                if (count < 0.9 || Math.Abs(steps[j - 1].Bpm / steps[i].Bpm - 1) > 0.035)
                    break;
                beats += (int)Math.Round(count);
                if (beats < 4)
                    continue;
                double bpm = Math.Round(60000 * beats / (steps[j].TimeMs - steps[i].TimeMs));
                if (steps.Skip(i + 1).Take(j - i).All(s =>
                    Math.Abs(Math.IEEERemainder(s.TimeMs - steps[i].TimeMs, 60000 / bpm)) <= 6))
                {
                    last = j;
                    tempo = bpm;
                }
            }
            if (last > i)
            {
                steps[i] = new(steps[i].TimeMs, tempo);
                steps.RemoveRange(i + 1, last - i - 1);
            }
        }
    }
}
