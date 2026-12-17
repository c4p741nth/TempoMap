using TimingAnalyzer.App;
using TimingAnalyzer.Audio;
using TimingAnalyzer.Core;
using TimingAnalyzer.Editor;

namespace TimingAnalyzer.Eval;

internal static class DriftCheck
{
    // Use the same first occurrence per audio and unrounded grids as normal-variants, but fail on missing inputs.
    public static int Run(IEnumerable<string> lists)
    {
        var songs = lists.SelectMany(SongSelection.Read).DistinctBy(s => s.Audio).ToList();
        if (songs.Count == 0)
            throw new ArgumentException("No songs in the supplied lists.");

        Console.WriteLine("set\tsplit\tsong\tmode\tlines\tF10\taligned\tpeakGain\tchosen");
        Parallel.ForEach(songs, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, song =>
        {
            var decoded = AudioDecoder.Read(song.Audio);
            var audio = AudioContent.Create(decoded.Mono, (int)decoded.Rate);
            using var core = new CoreTiming { AlignToEdge = false, StartOnBar = false };
            var detection = core.DetectWithBeats(audio, out var tracked, out var peaks);
            if (peaks is null || detection.Sections.Count == 0)
                throw new InvalidOperationException($"Missing beat model or Normal result for {song.Name}");

            var normal = BeatGrid.Sort(detection.Sections);
            var candidates = new List<(string Mode, TimingPoint[] Grid, double Gain)> { ("Normal", normal, 0) };
            foreach (int per in new[] { 8, 4 })
            {
                var grid = BeatGrid.Sort(DriftLines.Fit(tracked, per).Select(s => new TimingPoint(s.TimeMs, 60000 / s.Bpm)));
                if (grid.Length == 0)
                    throw new InvalidOperationException($"No drift result for {song.Name}");
                candidates.Add((per == 8 ? "Drift8" : "Drift4", grid, Gain(normal, grid, peaks, audio.DurationMs)));
            }

            var chosen = candidates.MaxBy(c => c.Gain);
            var reference = BeatGrid.Sort(OsuFile.Load(song.Reference).RedLines);
            foreach (var (mode, grid, gain) in candidates)
            {
                var score = GridAgreement.Score(reference, grid, audio.DurationMs);
                Console.WriteLine(FormattableString.Invariant($"{song.Set}\t{song.Split}\t{song.Name}\t{mode}\t{grid.Length}\t{score.F10:R}\t{score.AlignedF10:R}\t{gain:R}\t{mode == chosen.Mode}"));
            }
        });
        return 0;
    }

    // Compare the same peaks in both directions, so subdivisions do not earn a higher score.
    public static double Gain(TimingPoint[] normal, TimingPoint[] drift, double[] peaks, double end)
    {
        if (normal.Length == 0 || drift.Length == 0 || peaks.Length < 32)
            return 0;

        double Half(double from, double to)
        {
            var heard = peaks.Where(t => t >= from && t < to).ToArray();
            if (heard.Length < 16)
                return 0;

            // A continuous fit can put the last beat a fraction of a sample before the next line.
            double[] Beats(TimingPoint[] grid) => GridAgreement.Beats(grid, from, to).DistinctBy(OsuPrecision.Time).ToArray();
            var before = Beats(normal);
            var after = Beats(drift);
            if (before.Length == 0 || after.Length == 0 || Math.Abs(before.Length - after.Length) > 1)
                return 0;

            double Share(double[] beats, double[] other) =>
                beats.Count(t => Math.Abs(other[Nearest(other, t)] - t) <= 10) / (double)beats.Length;
            double gain = Math.Min(Share(after, heard) - Share(before, heard), Share(heard, after) - Share(heard, before));
            if (gain < 0.05)
                return 0;

            // A run of 16 consecutive beats on all three grids with smooth, non-constant timing error.
            int run = 0, lastBefore = -1, lastAfter = -1;
            double previous = 0;
            for (int i = 0; i < heard.Length; i++)
            {
                int a = Nearest(before, heard[i]), b = Nearest(after, heard[i]);
                double error = before[a] - heard[i];
                if (a != lastBefore + 1 || b != lastAfter + 1 || Math.Abs(error - previous) > 15)
                    run = 0;
                lastBefore = a;
                lastAfter = b;
                previous = error;
                run++;
                if (run >= 16 && Math.Abs(error - (before[a - 15] - heard[i - 15])) >= 20 &&
                    Enumerable.Range(0, 16).Count(k => Math.Abs(after[b - k] - heard[i - k]) <= 10) >= 12)
                    return gain;
            }
            return 0;
        }

        return Math.Min(Half(0, end / 2), Half(end / 2, end));
    }

    private static int Nearest(double[] beats, double t)
    {
        int i = Array.BinarySearch(beats, t);
        if (i >= 0)
            return i;
        i = ~i;
        return i > 0 && (i == beats.Length || t - beats[i - 1] <= beats[i] - t) ? i - 1 : i;
    }
}
