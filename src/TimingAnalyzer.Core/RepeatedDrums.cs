namespace TimingAnalyzer.Core;

/// <summary>Find repeated bass drum waveforms when the mix masks the sharp attacks.</summary>
public static class RepeatedDrums
{
    private const int Window = 80;

    public static double[] Find(double[] mono, double rate)
    {
        if (rate < 1000 || mono.Length < rate)
            return [];
        int n = (int)(mono.Length * 1000.0 / rate);

        // One mean per ms suppresses cymbals. Remove the local mean before comparing waveforms.
        var sums = new double[n + 1];
        for (int i = 0, start = 0; i < n; i++)
        {
            int end = (int)((i + 1) * rate / 1000);
            double sum = 0;
            for (int k = start; k < end; k++)
                sum += mono[k];
            sums[i + 1] = sums[i] + sum / (end - start);
            start = end;
        }
        var bass = new double[n];
        var energy = new double[n + 1];
        for (int i = 16; i < n - 16; i++)
        {
            bass[i] = sums[i + 1] - sums[i] - (sums[i + 17] - sums[i - 16]) / 33;
            energy[i + 1] = energy[i] + bass[i] * bass[i];
        }

        // Compare the strongest isolated 12 ms rises against each other, independently of any grid.
        double Rise(int i) => energy[i + 12] - 2 * energy[i] + energy[i - 12];
        var candidates = new List<int>();
        for (int i = 80; i + Window + 16 < n; i++)
        {
            double height = Rise(i);
            if (height <= 0 || height <= Rise(i - 1) || height < Rise(i + 1))
                continue;
            int j = i - 60;
            while (j <= i + 60 && Rise(j) <= height)
                j++;
            if (j > i + 60)
                candidates.Add(i);
        }
        // The 12 ms rise centres about 4 ms after the leading edge.
        var times = candidates.OrderByDescending(Rise).Take((int)(3L * n / 1000)).Select(t => t - 4).ToArray();
        double Power(int t) => energy[t + Window] - energy[t];
        bool Matches(int t, int other)
        {
            if (other == t)
                return false;
            double dot = 0;
            for (int k = 0; k < Window; k++)
                dot += bass[t + k] * bass[other + k];
            return dot > 0.6 * Math.Sqrt(Power(t) * Power(other));
        }
        var templates = times.Take(12).ToArray();
        return times.Where(t => templates.Count(other => Matches(t, other)) >= 3).Order().Select(t => (double)t).ToArray();
    }

    /// <summary>Interpolate the measured offsets on whole beats, even when a kick falls on the eighth note.</summary>
    public static IReadOnlyList<TimingSection>? Follow(TimingSection line, double[] kicks, double endMs,
        IReadOnlyList<TrackedBeat> tracked, double lagMs)
    {
        if (kicks.Length < 48 || line.Bpm is < 60 or > 400 || line.TimeMs < 0)
            return null;
        double period = 60000 / line.Bpm;
        var anchors = new SortedDictionary<double, double>();
        foreach (double t in kicks)
        {
            double beat = Math.Round(2 * (t - line.TimeMs) / period) / 2;
            double error = t - line.TimeMs - beat * period;
            if (beat >= 0 && t < endMs && Math.Abs(error) < period * 0.2)
                anchors[beat] = error;
        }
        if (anchors.Count < kicks.Length * 0.9)
            return null;
        var hits = anchors.ToArray();
        int half = hits.TakeWhile(h => line.TimeMs + h.Key * period < endMs / 2).Count();
        if (Math.Min(half, hits.Length - half) < 12 || (hits[^1].Key - hits[0].Key) * period < endMs / 2)
            return null;

        // A constant offset or an isolated late hit is not drift.
        double Median(IEnumerable<KeyValuePair<double, double>> part, int count) =>
            part.Select(h => h.Value).Order().ElementAt(count / 2);
        if (Math.Abs(Median(hits.Take(half), half) - Median(hits.Skip(half), hits.Length - half)) < 20)
            return null;

        // During breaks in the kick pattern, use the smoothed tracker only near the same pulse.
        foreach (var section in DriftLines.Fit(tracked, DriftLines.RepairBeats))
        {
            double t = section.TimeMs + lagMs;
            double beat = Math.Round((t - line.TimeMs) / period);
            double error = t - line.TimeMs - beat * period;
            if (beat > hits[0].Key && beat < hits[^1].Key && Math.Abs(error) < period * 0.2 &&
                !hits.Any(h => Math.Abs(h.Key - beat) <= 2))
                anchors[beat] = error;
        }
        hits = anchors.ToArray();
        int last = (int)Math.Ceiling(hits[^1].Key);
        var times = new double[last + 1];
        int right = 0;
        for (int i = 0; i < times.Length; i++)
        {
            while (right < hits.Length - 1 && hits[right].Key < i)
                right++;
            double shift = 0;
            if (i >= hits[^1].Key)
                shift = hits[^1].Value;
            else if (i == hits[right].Key)
                shift = hits[right].Value;
            else if (right > 0)
            {
                var (k, a) = hits[right - 1];
                var (j, b) = hits[right];
                shift = a + (b - a) * (i - k) / (j - k);
            }
            times[i] = Math.Round(line.TimeMs + period * i + shift);
            if (i > 0 && Math.Abs(times[i] - times[i - 1] - period) > period * 0.1)
                return null;
        }
        var lines = DriftLines.Compact(times, 6);
        // Keep the original speed past the last supported beat.
        if (times[^1] < endMs)
            lines.Add(new(times[^1], line.Bpm));
        return lines;
    }
}
