using TimingAnalyzer.Editor;

namespace TimingAnalyzer.Editor.Tests;

public class GridAgreementTests
{
    private static readonly TimingPoint[] TwoSections = [new(100, 500), new(5100, 400)];

    [Theory]
    [InlineData(110)]
    [InlineData(131)]
    [InlineData(220)]
    public void SynchronizedHalfAndDoubleTempoMatchThePulseInEitherDirection(double bpm)
    {
        double step = 60000 / bpm;
        TimingPoint[] slow = [new(0, step)];
        TimingPoint[] fast = [new(0, step / 2)];
        foreach (var score in new[] { GridAgreement.Score(slow, fast, 20 * step),
            GridAgreement.Score(fast, slow, 20 * step) })
        {
            Assert.Equal(1, score.BeatF10, 9);
            Assert.Equal(1, score.AlignedBeatF10, 9);
            Assert.Equal(2.0 / 3, score.F10, 9);
            Assert.Equal(2.0 / 3, score.AlignedF10, 9);
        }
    }

    [Fact]
    public void OnlyOneSmallShiftIsAllowedInPreview()
    {
        TimingPoint[] reference = [new(0, 500)];
        var late = GridAgreement.Score(reference, [new(25, 250)], 10000, maxShiftMs: 50);
        Assert.Equal(0, late.BeatF10);
        Assert.Equal(1, late.AlignedBeatF10);
        Assert.Equal(25, late.ShiftMs);
        foreach (double step in new[] { 500.0, 250.0 })
        {
            var offbeat = GridAgreement.Score(reference, [new(step / 2, step)], 10000, maxShiftMs: 50);
            Assert.Equal(0, offbeat.BeatF10);
            Assert.Equal(0, offbeat.AlignedBeatF10);
        }
        var drift = GridAgreement.Score(reference, [new(0, 251)], 50000, maxShiftMs: 50);
        Assert.True(drift.AlignedBeatF10 < 0.2);
    }

    [Fact]
    public void UnrelatedRatiosAndAnIsolatedExtraBeatGetNoCredit()
    {
        TimingPoint[] reference = [new(0, 400)];
        TimingPoint[][] others = [[new(0, 300)], [new(0, 100)], [new(0, 400), new(4000, 200), new(4400, 400)]];
        foreach (var other in others)
        {
            var score = GridAgreement.Score(reference, other, 12000);
            Assert.Equal(score.F10, score.BeatF10, 9);
            Assert.True(score.BeatF10 < 1);
        }
    }

    [Fact]
    public void BeatAlignmentTracksLocalTempoLevelsAndExposesBadTransitions()
    {
        TimingPoint[] reference = [new(0, 500)];
        TimingPoint[] normal = [new(0, 500), new(5000, 250), new(10000, 1000)];
        var score = GridAgreement.Score(reference, normal, 20000);
        Assert.Equal(1, score.BeatF10);
        Assert.True(score.F10 < 0.9);
        Assert.Equal(1, GridAgreement.TransitionF10(reference, normal, normal, 20000, out _, true));
        Assert.True(GridAgreement.TransitionF10(reference, normal, normal, 20000) < 0.9);
        TimingPoint[] wrong = [new(0, 500), new(5050, 250), new(10000, 1000)];
        Assert.True(GridAgreement.TransitionF10(reference, wrong, normal, 20000, out _, true) < 0.8);
        var row = new ModeCandidate("Normal", new(normal), 0.8, 1, BeatAlignment: 1, ExactGridMatch: 0.75);
        Assert.Contains("Beat 100 % · Grid 75 % · changes 100 %", row.ToString());
    }

    [Fact]
    public void WeakChangesLoseOnlyTheirShareOfTheSongAndOverlapsCountOnce()
    {
        TimingPoint[] flat = [new(0, 500)];
        TimingPoint[] changes = [new(0, 500), new(5000, 400), new(5800, 500)];
        double? local = GridAgreement.TransitionF10(flat, flat, changes, 50000, out double share);
        Assert.Equal(1, local);
        Assert.Equal(0.1, share, 6);
        Assert.Equal(0.05, GridAgreement.TransitionPenalty(0.8, 0.3, share), 6);
        Assert.Equal(0.075, GridAgreement.TransitionPenalty(0.8, 0.3, 0.9), 6);
        Assert.Equal(0, GridAgreement.TransitionPenalty(0.8, local, share));
        Assert.Equal(0, GridAgreement.TransitionPenalty(0.8, null, share));
    }

    [Fact]
    public void OnlySustainedMissesOnASteadyPulseDiscountTheWholeSong()
    {
        TimingPoint[] grid = [new(0, 500)];
        var peaks = Enumerable.Range(0, 200).Select(i => 500.0 * i).ToArray();
        for (int i = 50; i < 57; i++)
            peaks[i] += 100;
        Assert.Equal(0, GridAgreement.MissedRunPenalty(peaks, grid, 0.9, 0.5));
        peaks[57] += 100;
        Assert.Equal(0.02, GridAgreement.MissedRunPenalty(peaks, grid, 0.9, 0.5), 9);
        Assert.Equal(0.04, GridAgreement.MissedRunPenalty(peaks, grid, 1, 0), 9);
        Assert.Equal(0, GridAgreement.MissedRunPenalty(peaks, grid, 0.9, null));
        Assert.Equal(0, GridAgreement.MissedRunPenalty(peaks, grid, 0.9, 0.65));
        Assert.Equal(0, GridAgreement.MissedRunPenalty(peaks, grid, 0.3, 0.4));
        Assert.Equal(0, GridAgreement.MissedRunPenalty(peaks, [new(50, 500)], 0.9, 0.5));
        peaks[54] += 75;
        Assert.Equal(0, GridAgreement.MissedRunPenalty(peaks, grid, 0.9, 0.5));
    }

    [Fact]
    public void ExtraBeatModelLinesNeedEvidenceBeforeOvertakingASimplerGrid()
    {
        Assert.Equal(0, ModeCandidate.DensityPenalty(60, 0, 320));
        Assert.Equal(0, ModeCandidate.DensityPenalty(60, 5, 0));
        Assert.Equal(0, ModeCandidate.DensityPenalty(15, 5, 320));
        Assert.Equal(0.05, ModeCandidate.DensityPenalty(31, 5, 320), 9);
        Assert.Equal(0.09, ModeCandidate.DensityPenalty(100, 5, 320), 9);
    }

    [Fact]
    public void TransitionScoreExposesShortErrorsEvenWhenTheOverallMatchIsHigh()
    {
        TimingPoint[] timing = [new(0, 500), new(50000, 400), new(52000, 500)];
        TimingPoint[] flat = [new(0, 500)];
        Assert.True(GridAgreement.Score(timing, flat, 100000).AlignedF10 > 0.95);
        Assert.Equal(1, GridAgreement.TransitionF10(timing, timing, timing, 100000));
        // The two overlapping windows cover 13 reference beats and 12 proposed beats. Nine match.
        Assert.Equal(18.0 / 25, GridAgreement.TransitionF10(timing, flat, timing, 100000)!.Value, 9);
        Assert.Null(GridAgreement.TransitionF10(timing, flat, flat, 100000));
        Assert.Null(GridAgreement.TransitionF10(timing, flat, timing, 49000));
        var row = new ModeCandidate("Normal", new MultiTimingDetection(timing), 0.98, 0.72);
        Assert.Contains("model match 98 % · changes 72 %", row.ToString());
    }

    [Theory]
    [InlineData(15)]
    [InlineData(-12)]
    public void OnlyCorrectAConsistentOffsetOnClearAttacks(int offset)
    {
        TimingPoint[] grid = [new(100, 500)];
        var attacks = Enumerable.Range(0, 80).Select(i => 100.0 + 500 * i + offset).ToArray();
        var fit = GridAgreement.AttackFit(attacks, grid, 40000);
        Assert.Equal(0, fit.Match);
        Assert.Equal(offset, fit.CorrectionMs);
        var shifted = GridAgreement.AttackFit(attacks, [new(100 + offset, 500)], 40000);
        Assert.Equal(1, shifted.Match);
        Assert.Equal(0, shifted.CorrectionMs);
        Assert.Null(GridAgreement.AttackFit(attacks[..12], grid, 40000).Match);
        Assert.Equal(0, GridAgreement.AttackFit(attacks[..40], grid, 40000).CorrectionMs);
        for (int i = 40; i < 80; i++)
            attacks[i] -= offset;
        var drifting = GridAgreement.AttackFit(attacks, grid, 40000);
        Assert.Equal(0.5, drifting.Match);
        Assert.Equal(0, drifting.CorrectionMs);
        var row = new ModeCandidate("Normal", new(grid), 0.99, AttackAgreement: drifting.Match);
        Assert.Contains("model match 99 % · hits 50 %", row.ToString());
    }

    [Fact]
    public void ATimingAgainstItselfIsPerfect()
    {
        var score = GridAgreement.Score(TwoSections, TwoSections, 20000);
        Assert.Equal(0, score.MedianMs);
        Assert.Equal(1, score.Within5);
        Assert.Equal(1, score.Precision10);
        Assert.Equal(1, score.F10);
        Assert.Equal(10 + 38, score.ReferenceBeats); // 100..4600 every 500, then 5100..19900 every 400.
    }

    [Fact]
    public void AShiftShowsAsItsSizeInEveryBeat()
    {
        TimingPoint[] shifted = [new(107, 500), new(5107, 400)];
        var score = GridAgreement.Score(TwoSections, shifted, 20000);
        Assert.Equal(7, score.MedianMs, 9);
        Assert.Equal(7, score.P90Ms, 9);
        Assert.Equal(0, score.Within5);
        Assert.Equal(1, score.Within10);
        TimingPoint[] late = [new(130, 500), new(5130, 400)];
        var far = GridAgreement.Score(TwoSections, late, 20000);
        Assert.Equal(0, far.F10);           // 30 ms off everywhere...
        Assert.Equal(30, far.ShiftMs, 9);
        Assert.Equal(1, far.AlignedF10);    // ...but the right shape once one constant shift is removed.
        TimingPoint[] wrongTempo = [new(100, 500), new(5100, 430)];
        Assert.True(GridAgreement.Score(TwoSections, wrongTempo, 20000).AlignedF10 < 0.7);
    }

    [Fact]
    public void TheShiftIsTheOneMostBeatsAgreeOnEvenAtHalfTheTempo()
    {
        // A grid at half the map's tempo, 3 ms late: half the map's beats are on it, half sit half a beat away. The median
        // of the signed errors fell between the two groups (-247 ms here) and matched nothing (Lorna Shore 0.607 -> 0.004 in
        // docs/PHASE1-STATUS.md E65); the shift most beats agree on keeps the half that is on the grid.
        TimingPoint[] map = [new(0, 500)];
        TimingPoint[] half = [new(3, 1000)];
        var score = GridAgreement.Score(map, half, 20000); // 40 map beats, 20 of them on the grid.
        Assert.Equal(3, score.ShiftMs, 9);
        Assert.Equal(2 * 0.5 * 1 / 1.5, score.AlignedF10, 9); // recall 0.5, precision 1

        // The last 16 of 40 beats 14 ms early: the median (0) leaves them out, the middle of the group (-7) takes every beat.
        TimingPoint[] skewed = [new(0, 500), new(11986, 500)];
        var both = GridAgreement.Score(map, skewed, 20000);
        Assert.Equal(-7, both.ShiftMs, 9);
        Assert.Equal(1, both.AlignedF10, 9);
    }

    [Fact]
    public void HalfAndDoubleTempoAreToldApart()
    {
        TimingPoint[] reference = [new(0, 500)];
        var half = GridAgreement.Score(reference, [new TimingPoint(0, 1000)], 10000);
        Assert.Equal(0.5, half.Within10, 9);   // Every other reference beat is half a beat away.
        Assert.Equal(1, half.Precision10);      // But every predicted beat is a real beat.
        Assert.Equal(1, half.HalfTempoWithin10);
        var twice = GridAgreement.Score(reference, [new TimingPoint(0, 250)], 10000);
        Assert.Equal(1, twice.Within10);
        Assert.Equal(0.5, twice.Precision10, 2);
        Assert.True(twice.F10 < 0.7);
    }

    [Fact]
    public void GridsExtendBackwardsAndSectionEdgesUseTheNeighbouringSection()
    {
        // Predicted timing starts later but is on the same grid: still a match before its first red line.
        var late = GridAgreement.Score([new TimingPoint(0, 500)], [new TimingPoint(2000, 500)], 6000);
        Assert.Equal(1, late.Within5);
        // Just after a red line, the previous section's last beat counts.
        Assert.Equal(3, GridAgreement.Nearest(TwoSections, 5100 + 3, 1), 9);
        Assert.Equal(2, GridAgreement.Nearest(TwoSections, 5098, 1), 9);
        Assert.Equal(4, GridAgreement.Nearest(TwoSections, 4604, 1), 9);
    }

    [Fact]
    public void PreMergeLinesComeBackOnlyWhereTheBeatHeadHearsThem()
    {
        // The music: 120 BPM, 150 BPM from 6 s, 120 again from 12 s. The merged answer kept 120 throughout.
        double[] music = [.. Enumerable.Range(0, 12).Select(k => k * 500.0), .. Enumerable.Range(0, 15).Select(k => 6000 + k * 400.0), .. Enumerable.Range(0, 16).Select(k => 12000 + k * 500.0)];
        float[] Heard(IEnumerable<double> times) { var f = new float[2100]; foreach (double t in times) f[(int)Math.Round(t / 10)] = 0.9f; return f; }
        TimingPoint[] merged = [new(0, 500)];
        TimingPoint[] unmerged = [new(0, 500), new(6000, 400), new(12000, 500)];
        var restored = PreMergeLines.Restore(merged, unmerged, 20000, Heard(music), music);
        Assert.Equal([0, 6000, 12000], restored.Select(p => p.Time));
        Assert.Equal(400, restored[1].BeatLength, 9);
        // Heard on the merged grid instead: nothing changes.
        double[] steady = [.. Enumerable.Range(0, 40).Select(k => k * 500.0)];
        Assert.Same(merged, PreMergeLines.Restore(merged, unmerged, 20000, Heard(steady), steady));
    }
}
