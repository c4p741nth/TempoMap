namespace TimingAnalyzer.Core;

/// <summary>Search short, stepped tempo changes between independently supported stretches of steady beats.</summary>
public static class LocalSteps
{
    private static readonly double[] Durations = [1, 1.5, 2, 4, 6];

    public static IReadOnlyList<TimingSection> Refine(IReadOnlyList<TimingSection> lines, double[] envelope,
        double[] peaks, double endMs, double lagMs)
    {
        if (lines.Count < 2 || peaks.Length < 48 || envelope.Length == 0)
            return lines;

        bool Stable(int i)
        {
            var line = lines[i];
            double end = i + 1 == lines.Count ? endMs : lines[i + 1].TimeMs;
            double period = 60000 / line.Bpm;
            if (line.Bpm is < 80 or > 280 || Math.Abs(line.Bpm - RoundFive(line.Bpm)) > 0.01 ||
                end - line.TimeMs < 23.9 * period)
                return false;
            int total = 0, hits = 0;
            for (double t = line.TimeMs; t < Math.Min(end - 15, peaks[^1] + 15); t += period)
            {
                total++;
                if (BeatModelRamp.Distance(peaks, t) <= 15)
                    hits++;
            }
            return hits >= 16 && hits >= 0.8 * total;
        }

        var anchors = Enumerable.Range(0, lines.Count).Where(Stable).ToArray();
        if (anchors.Length < 2)
            return lines;

        var result = lines.ToList();
        var fitted = new HashSet<TimingSection>();
        int changes = 0;
        // Work backwards so every search sees the original boundaries and indices.
        for (int j = anchors.Length - 1; j > 0; j--)
        {
            int left = anchors[j - 1], right = anchors[j];
            var target = lines[right] with { Bpm = Math.Round(lines[right].Bpm) };
            if (right - left > 7 || target.TimeMs - lines[left + 1].TimeMs > 12000)
                continue;
            bool halve = RisingFromHalf(lines, right);
            if (halve)
                target = target with { Bpm = target.Bpm / 2 };
            var fit = Fit(envelope, peaks, lines, left, right, target);
            if (fit is null || (halve && !(fit[^3].Bpm > fit[^2].Bpm && fit[^2].Bpm > target.Bpm)))
                continue;
            // A long stable section can still start with a break or a fill at an unrelated tempo.
            if (Enumerable.Range(0, 8).Count(k => BeatModelRamp.Distance(peaks, fit[^1].TimeMs + k * 60000 / target.Bpm) <= 15) < 5)
                continue;
            result.RemoveRange(left + 1, right - left);
            result.InsertRange(left + 1, fit);
            fitted.UnionWith(fit);
            changes++;
            if (halve)
            {
                // The outgoing short steps belong to the same continuous slowdown and recovery.
                fitted.Add(lines[right + 1]);
                for (int i = right + 2; i < lines.Count && IsShortStep(lines[i - 1], lines[i]); i++)
                    fitted.Add(lines[i]);
            }
        }

        int last = lines.Count - 1;
        if (anchors[^1] == last && Ending(envelope, peaks, lines[last]) is { } tail &&
            Fit(envelope, peaks, lines, last, last, tail, closing: true) is { } ending)
        {
            result.AddRange(ending);
            fitted.UnionWith(ending);
            changes++;
        }
        if (changes == 0)
            return lines;

        Join(result, fitted, lagMs, changes > 1);
        return result;
    }

    private static double RoundFive(double bpm) => 5 * Math.Round(bpm / 5);

    private static bool IsShortStep(TimingSection a, TimingSection b) =>
        (b.TimeMs - a.TimeMs) * a.Bpm / 60000 <= 8.1;

    // A busy half-beat can double an entire plateau. Require a short rising run starting near half
    // that tempo on the way out, and a descending fit reaching the slower tempo on the way in.
    private static bool RisingFromHalf(IReadOnlyList<TimingSection> lines, int i) =>
        i + 3 < lines.Count && lines[i].Bpm >= 180 &&
        lines[i].Bpm / 2 < lines[i + 1].Bpm && lines[i + 1].Bpm <= lines[i].Bpm * 0.56 &&
        lines[i + 1].Bpm < lines[i + 2].Bpm && lines[i + 2].Bpm < lines[i + 3].Bpm &&
        IsShortStep(lines[i + 1], lines[i + 2]) && IsShortStep(lines[i + 2], lines[i + 3]);

    // Measure the original gap before chaining rounded millisecond starts, as in StepTiming.FromSpacing.
    private static void Join(List<TimingSection> grid, HashSet<TimingSection> fitted, double lagMs, bool repeated)
    {
        var original = grid.ToArray();
        for (int i = 1; i < grid.Count; i++)
        {
            var a = grid[i - 1];
            var b = grid[i];
            if (!fitted.Contains(b))
                continue;
            double gap = b.TimeMs - original[i - 1].TimeMs;
            double beats = gap * a.Bpm / 60000;
            double n = Math.Abs(beats - 1.5) < 0.1 ? 1.5 : Math.Round(beats);
            if (n < 1)
                continue;
            if (n <= 8 && fitted.Contains(original[i - 1]) && Math.Abs(60000 * n / gap - RoundFive(a.Bpm)) < 0.1)
            {
                a = a with { Bpm = RoundFive(a.Bpm) };
                grid[i - 1] = a;
            }
            double next = Math.Floor(a.TimeMs + lagMs + 0.5) + Math.Floor(n * 60000 / a.Bpm + 1e-6) - lagMs;
            if (Math.Abs(next - b.TimeMs) <= (repeated ? 20 : 4))
                grid[i] = b with { TimeMs = next };
        }
    }

    // Missing model beats near a ritardando: require three consecutive onsets ending at the last heard beat.
    private static TimingSection? Ending(double[] envelope, double[] peaks, TimingSection last)
    {
        double period = 60000 / last.Bpm;
        double end = peaks[^1];
        double until = last.TimeMs + Math.Floor((end - last.TimeMs) / period) * period;
        int misses = 0;
        for (int i = 0; i < 8; i++)
            if (BeatModelRamp.Distance(peaks, until - i * period) > 15)
                misses++;
        if (misses < 5)
            return null;
        double best = 0;
        TimingSection? tail = null;
        for (double bpm = Math.Ceiling(last.Bpm / 10) * 5; bpm <= last.Bpm * 0.95; bpm += 5)
        {
            for (int offset = -15; offset <= 15; offset++)
            {
                double t = end + offset;
                double strength = double.MaxValue;
                for (int k = 0; k < 3; k++)
                {
                    int index = (int)Math.Round(t + MultiBpmAnalyzer.PeakToOsuMs - k * 60000 / bpm);
                    strength = Math.Min(strength, index < 0 || index >= envelope.Length ? 0 : envelope[index]);
                }
                if (strength > best)
                {
                    best = strength;
                    tail = new(t - 120000 / bpm, bpm);
                }
            }
        }
        return tail;
    }

    private sealed record Path(double At, double Bpm, double Score, Path? Previous, bool Turned = false);

    private static List<TimingSection>? Fit(double[] envelope, double[] peaks, IReadOnlyList<TimingSection> lines,
        int left, int right, TimingSection target, bool closing = false)
    {
        var a = lines[left];
        double before = 60000 / a.Bpm, after = 60000 / target.Bpm;
        double boundary = closing ? target.TimeMs : lines[left + 1].TimeMs;
        double start = a.TimeMs + (Math.Round((boundary - a.TimeMs) / before) - (closing ? 20 : 4)) * before;
        double stop = target.TimeMs + (closing ? 3 : 6) * after;
        int lo = Math.Max(0, (int)start), hi = Math.Min(envelope.Length, (int)stop + 80);
        if (start <= a.TimeMs || hi <= lo)
            return null;

        // Score the original and every candidate against exactly the same local loudness and model peaks.
        var sample = envelope[lo..hi];
        Array.Sort(sample);
        double unit = sample[(int)(sample.Length * 0.95)];
        if (unit <= 0)
            return null;
        var score = new double[hi - lo];
        var onset = new double[score.Length];
        for (int k = 0; k < score.Length; k++)
        {
            int t = lo + k;
            int center = t + (int)Math.Round(MultiBpmAnalyzer.PeakToOsuMs);
            double peak = 0;
            for (int x = Math.Max(0, center - 6); x <= Math.Min(envelope.Length - 1, center + 6); x++)
                peak = Math.Max(peak, envelope[x]);
            onset[k] = Math.Min(1, peak / (1.4 * unit));
            score[k] = onset[k] + (BeatModelRamp.Distance(peaks, t) <= 14 ? 0.45 : 0) - 0.64;
        }
        int Index(double t) => Math.Clamp((int)Math.Round(t) - lo, 0, score.Length - 1);
        double Run(double from, double limit, double period)
        {
            double sum = 0;
            for (double t = from; t < limit - 15; t += period)
            {
                sum += score[Index(t)];
                for (int h = 1; h <= 3; h++)
                    sum += 0.3 * onset[Index(t + period * h / 4)];
            }
            return sum;
        }
        double original = 0;
        for (int i = left; i <= right; i++)
            original += Run(i == left ? start : lines[i].TimeMs, i == right ? stop : lines[i + 1].TimeMs, 60000 / lines[i].Bpm);

        double best = double.NegativeInfinity;
        Path? winner = null;
        var paths = new List<Path>();
        for (int k = 0; k <= (closing ? 16 : 8); k++)
        {
            double t = start + k * before;
            if (t < target.TimeMs + after * 3)
                paths.Add(new(t, Math.Round(a.Bpm), Run(start, t, before), null));
        }

        // Keep one path per 5 ms arrival bin. Permit one turn back up or down towards the destination.
        for (int depth = 1; depth <= 6 && paths.Count > 0; depth++)
        {
            var table = new Dictionary<int, Path>();
            foreach (var path in paths)
            {
                for (int delta = -30; delta <= 30; delta += 5)
                {
                    double bpm = path.Bpm + delta;
                    if (delta == 0 || bpm is < 75 or > 280 || Math.Abs(delta) > path.Bpm * 0.22)
                        continue;
                    if (closing && (delta >= 0 || bpm <= target.Bpm))
                        continue;
                    bool turn = path.Previous != null && delta * (path.Bpm - path.Previous.Bpm) < 0;
                    if (turn && (path.Turned || (path.Bpm - target.Bpm) * delta >= 0))
                        continue;
                    foreach (double n in Durations)
                    {
                        if (closing && n is not (2 or 4))
                            continue;
                        double period = 60000 / bpm;
                        double next = path.At + period * n;
                        if (next > stop - 2 * after + 12)
                            continue;
                        double value = path.Score - 0.26 - 0.002 * Math.Abs(delta) - (turn ? 0.8 : 0);
                        // Two evenly spaced accents can span three eighth notes.
                        value += n == 1.5
                            ? score[Index(path.At)] + score[Index(path.At + 0.75 * period)] + 0.3 * onset[Index(path.At + period)]
                            : Run(path.At, next, period);
                        int bin = (int)Math.Round((next - start) / 5);
                        if (!table.TryGetValue(bin, out var previous) || value > previous.Score)
                            table[bin] = new(next, bpm, value, path, turn || path.Turned);
                        if (depth < 2 || bpm == target.Bpm || bpm * 2 == target.Bpm)
                            continue;
                        bool doubleTime = Math.Abs(bpm * 2 - target.Bpm) <= 25;
                        if (!doubleTime && (Math.Abs(bpm - target.Bpm) > 30 || (target.Bpm - bpm) * delta < 0))
                            continue;
                        double at = closing ? target.TimeMs : target.TimeMs + Math.Round((next - target.TimeMs) / after) * after;
                        double error = Math.Abs(at - next);
                        if (error > 10 || at < target.TimeMs - 4 * after)
                            continue;
                        double total = value + Run(at, stop, after) - 0.025 * error;
                        if (total > best)
                        {
                            best = total;
                            winner = new(at, bpm, value, path);
                        }
                    }
                }
            }
            paths = table.Values.OrderByDescending(x => x.Score - (x.At - start) / before * 0.2).Take(100).ToList();
        }
        if (winner == null || best <= original + (closing ? 3 : 1.5) || best <= 4)
            return null;
        var fit = new List<TimingSection> { target with { TimeMs = winner.At } };
        for (var p = winner; p.Previous != null; p = p.Previous)
            fit.Add(new(p.Previous.At, p.Bpm));
        fit.Reverse();
        return fit;
    }
}
