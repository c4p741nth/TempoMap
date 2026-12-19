namespace TimingAnalyzer.Core;

/// <summary>Check pulse subdivisions and sustained changes missed between Normal's steady sections.</summary>
public static class PulseRuns
{
    private const double Tolerance = 15;

    public static IReadOnlyList<TimingSection> Refine(IReadOnlyList<TimingSection> lines,
        double[] envelope, double[] peaks, double endMs)
    {
        if (lines.Count < 3 || peaks.Length < BeatPhase.MinSectionBeats || envelope.Length == 0 || endMs <= 0)
            return lines;

        var result = lines.ToList();
        RecoverSlowdowns(result, peaks, envelope, endMs);
        CorrectLevels(result, peaks, endMs, envelope);
        // Group consecutive pulses. Follow a gradual change but split on a skipped
        // beat or an extra subdivision, which would change the level of the grid.
        int start = 0;
        for (int j = 1; j < peaks.Length; j++)
        {
            if (j + 1 < peaks.Length && Math.Abs((peaks[j + 1] - peaks[j]) / (peaks[j] - peaks[j - 1]) - 1) <= 0.08)
                continue;
            if (j - start >= BeatPhase.MinSectionBeats)
                Follow(result, peaks, start, j, envelope, endMs);
            start = j;
        }
        return result.SequenceEqual(lines) ? lines : result;
    }

    // A fill between fast and slow plateaus can look faster than either. Try a constant
    // percentage change per step, with whole BPMs. The landing must be an accented beat
    // on the next grid and the surrounding beats must confirm both grids.
    private static void RecoverSlowdowns(List<TimingSection> lines, double[] peaks, double[] envelope, double end)
    {
        for (int i = lines.Count - 2; i > 0; i--)
        {
            var a = lines[i - 1];
            var fill = lines[i];
            var b = lines[i + 1];
            double stop = i + 2 < lines.Count ? lines[i + 2].TimeMs : end;
            double left = 60000 / a.Bpm, right = 60000 / b.Bpm;
            if (fill.Bpm <= a.Bpm || a.Bpm < 1.25 * b.Bpm || b.TimeMs - fill.TimeMs is < 4000 or > 14000 ||
                fill.TimeMs - a.TimeMs < 24 * left || stop - b.TimeMs < 24 * right ||
                Coverage(fill, b.TimeMs, peaks) > 0.3)
                continue;
            var smooth = SectionCheck.Smooth(envelope);
            var (mean, sd) = SectionCheck.Stats(smooth, fill.TimeMs, b.TimeMs);
            if (sd <= 0)
                continue;

            int Hits(double t, double period) =>
                Enumerable.Range(0, 8).Count(k => BeatModelRamp.Distance(peaks, t + k * period) <= Tolerance);
            double origin = a.TimeMs + Math.Round((fill.TimeMs - a.TimeMs) / left) * left;
            var fits = new List<TimingSection[]>();
            for (int offset = -4; offset <= 8; offset++)
            {
                double from = origin + offset * left;
                if (Hits(from - 8 * left, left) < 6)
                    continue;
                foreach (int step in new[] { 1, 2, 4 })
                {
                    for (int percent = 1; percent <= 15; percent++)
                    {
                        double rate = 1 - percent / 100.0;
                        double t = from;
                        var path = new List<TimingSection>();
                        for (int k = 1; k <= 12; k++)
                        {
                            double bpm = Math.Floor(a.Bpm * Math.Pow(rate, k) + 1e-9);
                            if (bpm <= b.Bpm || t > b.TimeMs + 4 * right)
                                break;
                            path.Add(new(t, bpm));
                            t += step * 60000 / bpm;
                            if (k < 4 || bpm * rate > b.Bpm + 1)
                                continue;
                            double landing = b.TimeMs + Math.Round((t - b.TimeMs) / right) * right;
                            if (Math.Abs(t - landing) <= 5 && Math.Abs(landing - b.TimeMs) <= 4 * right &&
                                Hits(landing, right) >= 7 &&
                                SectionCheck.Mean(smooth, right, landing, landing, landing + 1) > mean + 2 * sd &&
                                Accented(envelope, BeatModelTiming.GridBeats(path, from, t - Tolerance), from, t))
                                fits.Add([.. path, b with { TimeMs = landing }]);
                        }
                    }
                }
            }
            if (fits.Count == 1)
            {
                lines.RemoveRange(i, 2);
                lines.InsertRange(i, fits[0]);
            }
        }
    }

    private static double Coverage(TimingSection line, double until, double[] peaks)
    {
        var beats = BeatModelTiming.GridBeats([line], line.TimeMs, until - Tolerance);
        return beats.Length < 8 ? 0 : beats.Count(t => BeatModelRamp.Distance(peaks, t) <= Tolerance) / (double)beats.Length;
    }

    private static bool Accented(double[] envelope, double[] pulse, double from, double to)
    {
        var (mean, sd) = SectionCheck.Stats(envelope, from, to);
        return sd > 0 && BeatModelTiming.OnPeaks(envelope, pulse, mean + sd) >= 0.25;
    }

    private static void CorrectLevels(List<TimingSection> lines, double[] peaks, double end, double[] envelope)
    {
        // In a four-against-three opening, the correct grid must explain a long
        // stretch of peaks on the original phase, including the quieter beats.
        var first = lines[0];
        var slower = first with { Bpm = first.Bpm * 0.75 };
        double stop = lines[1].TimeMs;
        if (stop - first.TimeMs >= 48 * 60000 / slower.Bpm && Coverage(first, stop, peaks) < 0.5 &&
            Coverage(slower, stop, peaks) >= 0.8 &&
            Accented(envelope, BeatModelTiming.GridBeats([slower], slower.TimeMs, stop), slower.TimeMs, stop))
            lines[0] = slower;

        // A busy subdivision after a slowdown can trigger the detector's doubling pass.
        var last = lines[^1];
        var half = last with { Bpm = last.Bpm / 2 };
        if (lines.Count >= 4 && lines[^4].Bpm > lines[^3].Bpm && lines[^3].Bpm > lines[^2].Bpm &&
            half.Bpm / lines[^2].Bpm is >= 0.95 and <= 1 &&
            end - last.TimeMs >= 24 * 60000 / half.Bpm && Coverage(half, end, peaks) >= 0.8)
        {
            var smooth = SectionCheck.Smooth(envelope);
            double period = 60000 / half.Bpm;
            double on = SectionCheck.Mean(smooth, period, last.TimeMs, last.TimeMs, end);
            double off = SectionCheck.Mean(smooth, period, last.TimeMs + period / 2, last.TimeMs, end);
            if (on - off > 0.25 * SectionCheck.Stats(smooth, last.TimeMs, end).Sd)
                lines[^1] = half;
        }

        for (int i = 1; i < lines.Count; i++)
        {
            var line = lines[i];
            double until = i + 1 < lines.Count ? lines[i + 1].TimeMs : end;
            double before = lines[i - 1].Bpm;
            // Preserve a real drop followed by a staircase starting at the lower level.
            if (i + 2 < lines.Count && lines[i + 1].Bpm > line.Bpm && lines[i + 2].Bpm > lines[i + 1].Bpm &&
                lines[i + 2].Bpm < 2.0 / 3 * before)
                continue;
            foreach (double factor in new[] { 1.5, 2.0 })
            {
                var faster = line with { Bpm = line.Bpm * factor };
                if (line.Bpm / before > 0.78 || Math.Abs(faster.Bpm / before - 1) > 0.13 ||
                    Coverage(faster, until, peaks) < 0.7 ||
                    !Accented(envelope, BeatModelTiming.GridBeats([faster], faster.TimeMs, until), faster.TimeMs, until))
                    continue;
                lines[i] = faster;
                break;
            }
        }
    }

    private static void Follow(List<TimingSection> lines, double[] peaks, int first, int last,
        double[] envelope, double endMs)
    {
        double from = peaks[first], to = peaks[last];
        if (from <= lines[0].TimeMs + Tolerance)
            return;
        double left = peaks[first + 8] - from, right = to - peaks[last - 8];
        var middle = lines.Last(p => p.TimeMs <= (from + to) / 2);
        double ratio = 60000 * (last - first) / ((to - from) * middle.Bpm);
        double factor = Math.Abs(ratio - 2) <= 0.05 ? 2 : Math.Abs(ratio - 1.5) <= 0.05 ? 1.5 : 0;
        if (Math.Abs(left / right - 1) < 0.05 && factor == 0)
            return;
        var beats = BeatModelTiming.GridBeats(lines, from - Tolerance, to + Tolerance);
        if (beats.Length < 8 || beats.Count(t => BeatModelRamp.Distance(peaks, t) <= Tolerance) >= 0.6 * beats.Length)
            return;
        // Confirm the model pulse on the independent onset envelope, even if it predicts
        // a much faster beat. A silent or unrelated passage cannot validate a replacement.
        var pulse = peaks[first..(last + 1)];
        if (!Accented(envelope, pulse, from, to))
            return;
        // Do not split a steady passage just because the model also reports offbeats.
        // Extend the confirmed grid in both directions within the original section.
        IReadOnlyList<TimingSection> run;
        double limit = lines.FirstOrDefault(p => p.TimeMs > from)?.TimeMs ?? endMs;
        if (factor > 0 && to <= limit && Coverage(new(from, middle.Bpm * factor), to, peaks) >= 0.95)
        {
            double period = 60000 / (middle.Bpm * factor);
            while (from - period >= middle.TimeMs && BeatModelRamp.Distance(peaks, from - period) <= Tolerance)
                from -= period;
            double next = from + Math.Ceiling((to - from) / period) * period;
            while (next < limit && BeatModelRamp.Distance(peaks, next) <= Tolerance)
            {
                to = next;
                next += period;
            }
            run = [new(from, middle.Bpm * factor)];
        }
        else
            run = BeatModelTiming.Lines(pulse);
        if (from <= lines[0].TimeMs + Tolerance || run.Count == 0 || run.Any(x => x.Bpm is < 80 or > 320))
            return;
        var original = lines.Last(p => p.TimeMs <= to);
        double step = 60000 / original.Bpm;
        double resume = original.TimeMs + Math.Ceiling((to - original.TimeMs - Tolerance) / step) * step;
        int index = lines.FindIndex(x => x.TimeMs >= from - Tolerance);
        if (index < 0)
            index = lines.Count;
        lines.RemoveAll(x => x.TimeMs >= from - Tolerance && x.TimeMs <= to);
        lines.InsertRange(index, run);
        index += run.Count;
        if (resume < endMs && (index == lines.Count || resume < lines[index].TimeMs - Tolerance))
            lines.Insert(index, original with { TimeMs = resume });
    }
}
