namespace TimingAnalyzer.Editor;

/// <summary>
/// The analyzer's red lines from before its merge passes, put back in place of the merged ones between two beats where
/// both grids agree, where the beat head prefers them (Codex's proposal 1, docs/PHASE1-STATUS.md E65, E68).
/// </summary>
public static class PreMergeLines
{
    /// <summary><paramref name="normal"/> with every patch from <paramref name="unmerged"/> the beat head prefers: a higher
    /// mean activation on the grid beats and a larger share of its peaks within 10 ms, in both halves of the patch.</summary>
    /// <param name="beat">The beat model's beat activation (100 fps).</param>
    /// <param name="peaks">Its beat peaks, ms.</param>
    public static TimingPoint[] Restore(TimingPoint[] normal, TimingPoint[] unmerged, double endMs, float[] beat, double[] peaks)
    {
        if (normal.Length == 0 || unmerged.Length == 0) return normal;
        var chosen = Patches(normal, unmerged, endMs).Where(p => Prefers(normal, p.Grid, p.L, p.R, beat, peaks)).ToList();
        if (chosen.Count == 0) return normal;
        // Patches are disjoint: each keeps the merged lines outside its own span.
        var merged = normal.Where(p => !chosen.Any(c => p.Time > c.L - 1 && p.Time < c.R + 1)).ToList();
        foreach (var c in chosen) merged.AddRange(c.Grid.Where(p => p.Time > c.L - 1 && p.Time < c.R + 1));
        return BeatGrid.Sort(merged);
    }

    /// <summary>Whether the beat head prefers <paramref name="grid"/> to <paramref name="normal"/> over [l, r), in both halves.</summary>
    public static bool Prefers(TimingPoint[] normal, TimingPoint[] grid, double l, double r, float[] beat, double[] peaks)
    {
        bool Wins(double a, double b) => Support(grid, beat, a, b) > Support(normal, beat, a, b) && PeakShare(grid, peaks, a, b) > PeakShare(normal, peaks, a, b);
        double mid = (l + r) / 2;
        return Wins(l, mid) && Wins(mid, r);
    }

    /// <summary>Every patch of <paramref name="normal"/> with <paramref name="unmerged"/> between two agreeing beats
    /// (each next to another agreeing beat), as (left anchor, right anchor, patched grid); legal joins only.</summary>
    public static List<(double L, double R, TimingPoint[] Grid)> Patches(TimingPoint[] normal, TimingPoint[] unmerged, double endMs)
    {
        var nb = GridAgreement.Beats(normal, Math.Min(normal[0].Time, unmerged[0].Time), endMs);
        var ub = GridAgreement.Beats(unmerged, unmerged[0].Time, endMs);
        double? Match(double t)
        {
            int i = ub.BinarySearch(t); if (i < 0) i = ~i;
            double? best = null;
            foreach (int j in new[] { i - 1, i })
                if (j >= 0 && j < ub.Count && Math.Abs(ub[j] - t) <= 10 && (best is null || Math.Abs(ub[j] - t) < Math.Abs(best.Value - t))) best = ub[j];
            return best;
        }
        var matched = nb.Select(Match).ToArray();
        var anchors = Enumerable.Range(0, nb.Count).Where(i => matched[i] is not null && ((i > 0 && matched[i - 1] is not null) || (i + 1 < nb.Count && matched[i + 1] is not null))).ToList();
        var patches = new List<(double, double, TimingPoint[])>();
        for (int a = 0; a + 1 < anchors.Count; a++)
        {
            int i = anchors[a], j = anchors[a + 1];
            double l = nb[i], r = nb[j];
            if (j == i + 1 && !ub.Any(t => t > l + 10 && t < r - 10)) continue;
            double lu = matched[i]!.Value;
            var grid = normal.Where(p => p.Time < lu - 1).ToList();
            grid.Add(new TimingPoint(lu, unmerged.Last(p => p.Time <= lu + 1).BeatLength));
            grid.AddRange(unmerged.Where(p => p.Time > lu + 1 && p.Time < r - 1));
            grid.Add(new TimingPoint(r, normal.Last(p => p.Time <= r + 1).BeatLength));
            grid.AddRange(normal.Where(p => p.Time > r + 1));
            var sorted = BeatGrid.Sort(grid);
            // A new gap under half the shorter adjacent beat is not a legal join.
            if (sorted.Zip(sorted.Skip(1)).All(x => x.Second.Time - x.First.Time >= Math.Min(x.First.BeatLength, x.Second.BeatLength) / 2)) patches.Add((lu, r, sorted));
        }
        return patches;
    }

    private static double Support(IReadOnlyList<TimingPoint> grid, float[] beat, double a, double b)
    {
        var beats = GridAgreement.Beats(grid, a, b);
        double Peak(double t) { int f = (int)Math.Round(t / 10); double m = 0; for (int q = f - 1; q <= f + 1; q++) if (q >= 0 && q < beat.Length) m = Math.Max(m, beat[q]); return m; }
        return beats.Count == 0 ? 0 : beats.Average(Peak);
    }

    private static double PeakShare(IReadOnlyList<TimingPoint> grid, double[] peaks, double a, double b)
    {
        var inside = peaks.Where(t => t >= a && t < b).ToList();
        return inside.Count == 0 ? 0 : inside.Count(t => GridAgreement.Nearest(grid, t, 1) <= 10) / (double)inside.Count;
    }
}
