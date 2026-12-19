namespace TimingAnalyzer.Core;

/// <summary>Retry a poorly supported, sustained section without the whole-song tempo constraint.</summary>
public static class SectionRetry
{
    private const double WindowMs = 4000;
    private const double MinimumMs = 3 * WindowMs;
    private const double JoinToleranceMs = 10;

    public static IReadOnlyList<TimingSection> Refine(IReadOnlyList<TimingSection> lines, double[] envelope,
        double[] peaks, double endMs)
    {
        if (lines.Count < 3 || envelope.Length == 0)
            return lines;

        double End(int i) => i + 1 < lines.Count ? lines[i + 1].TimeMs : endMs;
        double[]? smooth = null;
        List<TimingSection>? result = null;
        int last = lines.Count - 1;
        // Retry from right to left. Do not reuse a boundary already moved by a later correction.
        for (int i = last - 1; i > 0; i--)
        {
            var line = lines[i];
            double start = line.TimeMs, stop = End(i);
            if (stop - start < MinimumMs || start - lines[i - 1].TimeMs < MinimumMs)
                continue;
            int right = i + 1;
            while (right < last && End(right) - lines[right].TimeMs < MinimumMs)
                right++;
            if (right > last || End(right) - lines[right].TimeMs < MinimumMs ||
                lines[right].TimeMs - stop > MinimumMs || Coverage(peaks, line, start, stop) >= 0.7)
                continue;

            var local = RangeTiming.Analyze(envelope, start, stop);
            if (local.Count != 1)
                continue;
            var slower = local[0];
            double ratio = slower.Bpm / line.Bpm;
            // Every second beat is often louder even at the right tempo. Require independent beat support.
            if (Math.Abs(ratio - 0.5) < 0.002)
            {
                if (Coverage(peaks, slower, start, stop) < 0.8)
                    continue;
            }
            else if (Math.Abs(ratio - 0.75) >= 0.002)
                continue;

            smooth ??= SectionCheck.Smooth(envelope);
            double middle = (start + stop) / 2;
            if (Advantage(smooth, slower, line, start, middle) < 0.25 ||
                Advantage(smooth, slower, line, middle, stop) < 0.25)
                continue;

            var before = lines[i - 1];
            var after = lines[right];
            var entry = Join(smooth, before, slower, start - WindowMs, start + WindowMs);
            if (entry is null)
                continue;
            // Keep the preceding section continuous when the local phase differs only by onset tolerance.
            double offset = Math.IEEERemainder(entry.TimeMs - before.TimeMs, 60000 / before.Bpm);
            if (Math.Abs(offset) <= SectionCheck.ToleranceMs)
                entry = entry with { TimeMs = entry.TimeMs - offset };
            var exit = Join(smooth, entry, after, Math.Max(stop, after.TimeMs - WindowMs),
                Math.Min(End(right) - WindowMs, after.TimeMs + 4 * WindowMs));
            if (exit is null || exit.TimeMs - entry.TimeMs < MinimumMs)
                continue;

            // Keep a real ramp if even one of its steps fits better on its own grid.
            bool keep = false;
            for (int j = i + 1; j <= right && lines[j].TimeMs < exit.TimeMs; j++)
                if (Advantage(smooth, entry, lines[j], lines[j].TimeMs, Math.Min(End(j), exit.TimeMs)) <= 0)
                    keep = true;
            if (keep)
                continue;

            result ??= lines.ToList();
            result.RemoveRange(i, right - i + 1);
            result.InsertRange(i, [entry, exit]);
            if (i >= 2 && before.TimeMs - lines[i - 2].TimeMs >= MinimumMs)
            {
                // A late start of the preceding sustained section may be several beats off the join.
                result[i - 1] = Join(smooth, lines[i - 2], before, before.TimeMs - WindowMs,
                    before.TimeMs + WindowMs) ?? before;
            }
            last = i - 2;
        }
        return result ?? lines;
    }

    private static double Coverage(double[] peaks, TimingSection line, double start, double end)
    {
        var beats = BeatModelTiming.GridBeats([line], start, end);
        return beats.Length == 0 ? 0 : beats.Count(t => BeatModelRamp.Distance(peaks, t) <= 15) / (double)beats.Length;
    }

    private static double Advantage(double[] smooth, TimingSection a, TimingSection b, double from, double to)
    {
        double sd = SectionCheck.Stats(smooth, from, to).Sd;
        if (!(sd > 0))
            return 0;
        double Fit(TimingSection s) => SectionCheck.Mean(smooth, 60000 / s.Bpm, s.TimeMs, from, to);
        return (Fit(a) - Fit(b)) / sd;
    }

    // At a real change the grids meet and the stronger grid switches sides.
    private static TimingSection? Join(double[] smooth, TimingSection a, TimingSection b, double from, double to)
    {
        double left = 60000 / a.Bpm;
        double best = 0.25;
        TimingSection? winner = null;
        foreach (double t in BeatModelTiming.GridBeats([b], from, to))
        {
            double error = Math.Abs(Math.IEEERemainder(t - a.TimeMs, left));
            if (error > JoinToleranceMs)
                continue;
            double score = Math.Min(Advantage(smooth, a, b, t - WindowMs, t - 15),
                Advantage(smooth, b, a, t + 15, t + WindowMs));
            if (score > best)
            {
                best = score;
                winner = b with { TimeMs = t };
            }
        }
        return winner;
    }
}
