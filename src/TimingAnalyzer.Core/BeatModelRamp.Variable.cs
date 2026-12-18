namespace TimingAnalyzer.Core;

public static partial class BeatModelRamp
{
    private sealed record SpanAnchor(int Index, double First, double Last);
    private sealed record PathNode(double At, int Bpm, int Delta, double Score, PathNode? Previous);

    /// <summary>Follow a changing rate of acceleration across a gap between two well-supported grids.</summary>
    public static IReadOnlyList<TimingSection> FitVariable(IReadOnlyList<TimingSection> lines,
        double[] envelope, double[] peaks, double endMs)
    {
        if (lines.Count < 3 || peaks.Length < 3 * Window || envelope.Length == 0)
            return lines;
        bool Heard(double t) => Distance(peaks, t) <= AnchorToleranceMs;
        var anchors = FindSpans(lines, peaks, endMs);
        // A slowdown can leave the last section at the wrong level. Require a full run at the new tempo.
        TimingSection? tail = null;
        if (anchors.Count > 0 && anchors[^1].Index == lines.Count - 2 && endMs - anchors[^1].Last <= Options.RampMaxMs)
        {
            tail = LastPulse(lines[^1].TimeMs, peaks);
            if (tail != null)
                anchors.Add(new(lines.Count - 1, tail.TimeMs, tail.TimeMs));
        }
        List<TimingSection>? result = null;
        // Work backwards so that inserting extra lines preserves the unvisited indices.
        for (int index = anchors.Count - 1; index > 0; index--)
        {
            var left = anchors[index - 1];
            var right = anchors[index];
            double gap = right.First - left.Last;
            if (gap < 7000 || gap > Options.RampMaxMs)
                continue;
            var a = lines[left.Index];
            bool closing = tail != null && right.Index == lines.Count - 1;
            var b = closing ? tail! : lines[right.Index];
            var old = BeatModelTiming.GridBeats(lines, left.Last + 15, right.First - 15);
            if (old.Length < 12 || old.Count(Heard) > 0.6 * old.Length)
                continue;
            double start = closing ? left.Last : left.Last - 10 * 60000 / a.Bpm;
            // The last window allows two misses. Back up through an unsupported end and include a lead-in beat.
            if (closing && !Heard(start))
            {
                double period = 60000 / a.Bpm;
                while (start > a.TimeMs && !Heard(start))
                    start -= period;
                start -= period;
            }
            double stop = closing ? right.First : right.First + 10 * 60000 / b.Bpm;
            if (start < 0 || stop + MultiBpmAnalyzer.PeakToOsuMs + 10 >= envelope.Length)
                continue;
            var (mean, sd) = SectionCheck.Stats(envelope, start, stop);
            if (sd <= 0)
                continue;
            // During a final slowdown the model can skip every other beat. Trust drum attacks more there.
            var signal = new double[(int)Math.Ceiling(stop - start) + 2];
            for (int j = 0; j < signal.Length; j++)
            {
                double time = start + j;
                int t = (int)Math.Round(time + MultiBpmAnalyzer.PeakToOsuMs);
                double attack = 0;
                for (int u = t - 7; u <= t + 7; u++)
                    attack = Math.Max(attack, envelope[u]);
                double error = Distance(peaks, time);
                double model = Math.Max(0, 1 - error / 20);
                double onset = Math.Clamp((attack - mean) / (2 * sd), 0, 1);
                signal[j] = (closing ? model * 0.4 + onset : model + onset * 0.6) - 0.45;
            }
            int initial = (int)Math.Round(a.Bpm) * (closing ? 2 : 1);
            for (int scale = 1; scale <= (closing ? 1 : 2); scale++)
            {
                int target = (int)Math.Round(b.Bpm * scale);
                if (closing ? target < initial * 0.35 || target > initial * 0.8 : target < initial * 1.1 || target > initial * 1.8)
                    continue;
                var path = SearchVariable(start, stop, initial, target, signal);
                if (path == null)
                    continue;
                var beats = new List<double>();
                for (var p = path; p.Previous != null; p = p.Previous)
                    beats.Add(p.Previous.At);
                beats.Reverse();
                var timing = Condense(beats, stop, closing ? a with { Bpm = initial } : a, b, scale);
                if (timing.Count < 3 || timing[0].TimeMs <= a.TimeMs + AnchorToleranceMs)
                    continue;
                // Validate only the replaced region, without the trusted beats that guided the search.
                double from = timing[0].TimeMs - AnchorToleranceMs, to = timing[^1].TimeMs - AnchorToleranceMs;
                var middle = BeatModelTiming.GridBeats(timing, timing[0].TimeMs, to);
                var replaced = BeatModelTiming.GridBeats(lines, from, to);
                if (middle.Length < 16 || replaced.Length < 8)
                    continue;
                double coverage = middle.Count(Heard) / (double)middle.Length;
                double accents = BeatModelTiming.OnPeaks(envelope, middle, mean + sd);
                if (closing)
                {
                    if (coverage < 0.35 || accents < 0.8 || BeatModelTiming.OnPeaks(envelope, replaced, mean + sd) > accents - 0.25)
                        continue;
                }
                else
                {
                    double previous = replaced.Count(Heard) / (double)replaced.Length;
                    double required = scale == 2 && accents >= 0.6 ? 0.5 : 0.7;
                    if (coverage < previous + 0.15 || coverage < required || accents < 0.4 ||
                        middle.Take(middle.Length / 2).Count(Heard) < 0.25 * middle.Length ||
                        middle.Skip(middle.Length / 2).Count(Heard) < 0.25 * middle.Length)
                        continue;
                }
                var current = result ?? lines;
                if (right.Index + 1 < current.Count && current[right.Index + 1].TimeMs <= timing[^1].TimeMs + AnchorToleranceMs)
                    continue;
                result ??= lines.ToList();
                result.RemoveRange(left.Index + 1, right.Index - left.Index);
                result.InsertRange(left.Index + 1, timing);
                break;
            }
        }
        return result ?? lines;
    }

    private static List<SpanAnchor> FindSpans(IReadOnlyList<TimingSection> lines, double[] peaks, double endMs)
    {
        bool Heard(double t) => Distance(peaks, t) <= AnchorToleranceMs;
        var anchors = new List<SpanAnchor>();
        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            double until = i + 1 < lines.Count ? lines[i + 1].TimeMs : endMs;
            double period = 60000 / line.Bpm;
            if (line.Bpm < Options.MinBpm || line.Bpm > Options.MaxBpm ||
                until - line.TimeMs < (Window - 1) * period || Math.Abs(Math.Round(line.Bpm) - line.Bpm) > 0.3)
                continue;
            int hits = 0;
            double first = double.NaN, last = 0;
            for (int n = 0; line.TimeMs + n * period < until - 10; n++)
            {
                double t = line.TimeMs + n * period;
                if (Heard(t))
                    hits++;
                if (n >= Window && Heard(t - Window * period))
                    hits--;
                if (n >= Window - 1 && hits >= Window - 2)
                {
                    double start = t - (Window - 1) * period;
                    if (double.IsNaN(first))
                        first = start;
                    last = t;
                }
            }
            if (!double.IsNaN(first))
                anchors.Add(new(i, first, last));
        }
        return anchors;
    }

    private static TimingSection? LastPulse(double from, double[] peaks)
    {
        for (int i = 0; i + Window <= peaks.Length; i++)
        {
            if (peaks[i] < from)
                continue;
            for (int j = i + Window - 1; j < Math.Min(peaks.Length, i + 2 * Window); j++)
            {
                double bpm = Math.Round((Window - 1) * 60000 / (peaks[j] - peaks[i]));
                if (bpm < Options.MinBpm || bpm > Options.MaxBpm)
                    continue;
                double period = 60000 / bpm;
                var offsets = Enumerable.Range(0, Window).Select(k => SignedDistance(peaks, peaks[i] + k * period)).Order().ToArray();
                double phase = (offsets[Window / 2 - 1] + offsets[Window / 2]) / 2;
                if (Math.Abs(phase) <= AnchorToleranceMs && offsets.All(x => Math.Abs(x - phase) <= AnchorToleranceMs))
                    return new(peaks[i] + phase, bpm);
            }
        }
        return null;
    }

    private static List<TimingSection> Condense(List<double> beats, double stop, TimingSection a, TimingSection b, int scale)
    {
        int first = 0, last = beats.Count;
        double before = 60000 / a.Bpm, after = 60000 / b.Bpm;
        while (first + 1 < last && Math.Abs(beats[first + 1] - beats[0] - (first + 1) * before) <= 3)
            first++;
        while (last > first + scale && Math.Abs(stop - beats[last - scale] - after) <= 4)
        {
            stop -= after;
            last -= scale;
        }
        // Interpolate across as many beats as possible while keeping every interior beat within 3 ms.
        var result = new List<TimingSection>();
        while (first < last)
        {
            int next = first + 1;
            while (next < last)
            {
                double step = ((next + 1 == last ? stop : beats[next + 1]) - beats[first]) / (next + 1 - first);
                bool fits = true;
                for (int i = first + 1; i <= next; i++)
                    if (Math.Abs(beats[i] - beats[first] - (i - first) * step) > 3)
                    {
                        fits = false;
                        break;
                    }
                if (!fits)
                    break;
                next++;
            }
            double end = next == last ? stop : beats[next];
            result.Add(new(beats[first], 60000 * (next - first) / (end - beats[first])));
            first = next;
        }
        result.Add(b with { TimeMs = stop });
        return result;
    }

    private static PathNode? SearchVariable(double start, double stop, int initial, int target, double[] signal)
    {
        PathNode[] paths = [new(start, initial, 0, 0, null)];
        var candidates = new Dictionary<(int, int, int), PathNode>();
        PathNode? winner = null;
        bool falling = initial > target;
        int[] deltas = falling ? [0, -1, -2, -5, -10] : [0, 1, 2, 3, 5, 10, 15, 20, 25];
        for (int depth = 0; paths.Length > 0 && depth < 300; depth++)
        {
            candidates.Clear();
            foreach (var p in paths)
            {
                foreach (int change in deltas)
                {
                    int bpm = p.Bpm + change;
                    if (falling ? bpm < target : bpm > target)
                        continue;
                    double time = p.At + 60000.0 / bpm;
                    int minSteps = Math.Max(0, Math.Abs(target - bpm) - 1) / Math.Abs(deltas[^1]);
                    if (time + minSteps * 60000.0 / Math.Max(target, bpm) > stop + 10)
                        continue;
                    double score = p.Score + signal[(int)Math.Round(p.At - start)] - (p.Delta == change ? 0 : 0.42) - (change > 10 ? 0.35 : 0);
                    if (time >= stop - 10)
                    {
                        score -= Math.Abs(time - stop) * 0.12;
                        if (Math.Abs(target - bpm) <= 10 && score > (winner?.Score ?? 0))
                            winner = new(time, bpm, change, score, p);
                        continue;
                    }
                    // Merge nearly identical paths but keep their last change to reward a consistent slope.
                    var key = ((int)Math.Round((time - start) / 6), bpm, change);
                    if (!candidates.TryGetValue(key, out var old) || score > old.Score)
                        candidates[key] = new(time, bpm, change, score, p);
                }
            }
            paths = candidates.Values.OrderByDescending(p => p.Score).Take(96).ToArray();
        }
        return winner;
    }
}
