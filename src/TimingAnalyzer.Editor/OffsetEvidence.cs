namespace TimingAnalyzer.Editor;

/// <summary>Compare the two absolute offsets using sharp rises selected from audio without a grid or model.</summary>
public sealed record OffsetEvidence(bool EdgeOn, int OnHits, int OffHits, int Total)
{
    public static OffsetEvidence? Compare(AudioContent audio, MultiTimingDetection on, MultiTimingDetection off)
    {
        if (on.Error != null || off.Error != null || on.Sections.Count == 0 || off.Sections.Count == 0)
            return null;
        var a = MultiTimingProposal.FromDetection(on).Sections;
        var b = MultiTimingProposal.FromDetection(off).Sections;
        // A denser grid can win by chance. Compare only a translation, allowing for rounding at Apply.
        double shift = a[0].Time - b[0].Time;
        if (a.Count != b.Count || Math.Abs(shift) <= 10)
            return null;
        for (int i = 0; i < a.Count; i++)
            if (a[i].BeatLength != b[i].BeatLength || Math.Abs(a[i].Time - b[i].Time - shift) > 1)
                return null;

        var attacks = SharpRises(audio);
        var halves = new[] { attacks.Where(t => t < audio.DurationMs / 2).ToList(),
            attacks.Where(t => t >= audio.DurationMs / 2).ToList() };
        int onHits = 0, offHits = 0;
        bool? preferred = null;
        foreach (var half in halves)
        {
            if (half.Count < 12)
                return null;
            int left = half.Count(t => GridAgreement.Nearest(a, t, 1) <= 10);
            int right = half.Count(t => GridAgreement.Nearest(b, t, 1) <= 10);
            if (Math.Max(left, right) * 2 < half.Count || Math.Abs(left - right) * 5 < half.Count)
                return null;
            bool winner = left > right;
            if (preferred.HasValue && preferred.Value != winner)
                return null;
            preferred = winner;
            onHits += left;
            offHits += right;
        }
        return new(onHits > offHits, onHits, offHits, attacks.Count);
    }

    private static List<int> SharpRises(AudioContent audio)
    {
        const int window = 6, radius = 40;
        var power = new double[(int)audio.DurationMs];
        if (power.Length <= 2 * radius)
            return [];
        for (int t = 0; t < power.Length; t++)
        {
            int start = (int)Math.Ceiling(t * (double)audio.Rate / 1000);
            int end = (int)Math.Ceiling((t + 1) * (double)audio.Rate / 1000);
            for (int i = start; i < end; i++)
                power[t] += audio.Mono[i] * audio.Mono[i];
        }
        double mean = power.Average() * window;
        if (mean <= 0)
            return [];
        // A 12 dB rise between adjacent windows must also reach half the song's average power.
        double threshold = Math.Pow(10, 1.2);
        var rise = new double[power.Length];
        for (int t = window; t < power.Length - window; t++)
        {
            double before = 0, after = 0;
            for (int i = 0; i < window; i++)
            {
                before += power[t - i - 1];
                after += power[t + i];
            }
            if (after >= mean * 0.5)
                rise[t] = after / (before + mean * 0.001);
        }
        var times = new List<int>();
        for (int t = radius; t < rise.Length - radius; t++)
        {
            if (rise[t] < threshold)
                continue;
            int peak = t;
            for (int j = t - radius; j <= t + radius; j++)
                if (rise[j] > rise[peak])
                    peak = j;
            if (peak == t)
            {
                times.Add(t);
                t += radius;
            }
        }
        return times;
    }
}
