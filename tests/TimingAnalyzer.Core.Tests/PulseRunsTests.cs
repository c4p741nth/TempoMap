using TimingAnalyzer.Core;

namespace TimingAnalyzer.Core.Tests;

public class PulseRunsTests
{
    private static double[] Onsets(double[] beats, int end)
    {
        var envelope = new double[end];
        foreach (double beat in beats)
        {
            int index = (int)Math.Round(beat + MultiBpmAnalyzer.PeakToOsuMs);
            if (index >= 0 && index < end)
                envelope[index] = 1;
        }
        return envelope;
    }

    [Fact]
    public void ChangingAccelerationKeepsTheDestinationGridInPhase()
    {
        const int start = 17000;
        var reference = new List<TimingSection> { new(1000, 150) };
        double at = start;
        for (int bpm = 151; bpm <= 175; bpm++)
        {
            reference.Add(new(at, bpm));
            at += 60000.0 / bpm;
        }
        for (int bpm = 180; bpm < 210; bpm += 5)
        {
            reference.Add(new(at, bpm));
            at += 240000.0 / bpm;
        }
        reference.Add(new(at, 210));
        int end = (int)at + 12000;
        TimingSection[] input = [reference[0], new(start, 125), reference[^1]];
        var peaks = BeatModelTiming.GridBeats(reference, 1000, end);
        var envelope = Onsets(peaks, end);
        var fit = BeatModelRamp.FitVariable(input, envelope, peaks, end);

        Assert.Equal(input[0], fit[0]);
        Assert.Equal(input[^1].Bpm, fit[^1].Bpm);
        Assert.Equal(0, BeatModelTiming.Nearest(fit, at), 5);
        Assert.InRange(fit.Count, input.Length + 1, reference.Count - 1);
        Assert.All(peaks, t => Assert.InRange(BeatModelTiming.Nearest(fit, t), 0, 10));
        Assert.Same(input, BeatModelRamp.FitVariable(input, new double[end], peaks, end));
        Assert.Same(reference, BeatModelRamp.FitVariable(reference, envelope, peaks, end));
    }

    [Fact]
    public void RecoverAFinalSlowdownOnlyWithASustainedLanding()
    {
        const int start = 17000;
        var reference = new List<TimingSection> { new(0, 140), new(1000, 180) };
        double at = start;
        for (int bpm = 350; bpm > 160; bpm -= bpm > 290 ? 10 : 5)
        {
            reference.Add(new(at, bpm));
            at += 60000.0 / bpm;
        }
        reference.Add(new(at, 160));
        int end = (int)at + 12000;
        TimingSection[] input = [reference[0], reference[1], new(start + 2000, 111)];
        var pulse = BeatModelTiming.GridBeats(reference, 1000, end);
        var peaks = pulse.Where((t, i) => t < start || t >= at || i % 2 == 0).ToArray();
        var envelope = Onsets(pulse, end);
        var fit = BeatModelRamp.FitVariable(input, envelope, peaks, end);
        Assert.Equal(160, fit[^1].Bpm);
        Assert.Equal(at, fit[^1].TimeMs, 5);
        Assert.All(pulse.Where(t => t >= start), t => Assert.InRange(BeatModelTiming.Nearest(fit, t), 0, 10));
        Assert.Same(input, BeatModelRamp.FitVariable(input, envelope, peaks.Where(t => t < at + 2500).ToArray(), end));
    }

    [Fact]
    public void RecoverAShortPlateauBetweenTwoRampsDespiteSubdivisionsAndSkippedPeaks()
    {
        const int start = 17000;
        var reference = new List<TimingSection> { new(1000, 240) };
        double at = start;
        for (int bpm = 230; bpm > 90; bpm -= 10)
        {
            reference.Add(new(at, bpm));
            at += 60000.0 / bpm;
        }
        double landing = at;
        reference.Add(new(landing, 90));
        at += 16 * 60000.0 / 90;
        double departure = at;
        for (int bpm = 95; bpm <= 130; bpm += 5)
        {
            reference.Add(new(at, bpm));
            at += 240000.0 / bpm;
        }
        reference.Add(new(at, 140));
        int end = (int)at + 20000;
        TimingSection[] input = [new(1000, 120), new(departure + 3000, 124), new(at - 8 * 60000.0 / 140, 140)];
        var pulse = BeatModelTiming.GridBeats(reference, 1000, end);
        var peaks = pulse.Where((t, i) => t < landing || t >= departure || i % 3 != 0)
            .Concat([landing + 200, landing + 1000, landing + 1200]).Order().ToArray();
        var envelope = Onsets(pulse, end);
        var result = BeatModelRamp.FitSteps(input, envelope, peaks, end);

        Assert.Equal(input[0], result[0]);
        var slow = Assert.Single(result, s => s.Bpm == 90);
        Assert.Equal(landing, slow.TimeMs, 5);
        Assert.Equal(departure, result.Single(s => s.Bpm == 95).TimeMs, 5);
        Assert.Equal(at, result[^1].TimeMs, 5);
        Assert.Equal(140, result[^1].Bpm);
        Assert.All(pulse.Where(t => t >= start), t => Assert.InRange(BeatModelTiming.Nearest(result, t), 0, 5));
        Assert.Same(input, BeatModelRamp.FitSteps(input, new double[end], peaks, end));
        Assert.Same(input, BeatModelRamp.FitSteps(input, envelope, peaks.Where(t => t < departure).ToArray(), end));
        Assert.Same(reference, BeatModelRamp.FitSteps(reference, envelope, peaks, end));
    }

    [Fact]
    public void PreferOneDirectChangeWhenItExplainsTheSupposedRamp()
    {
        const int start = 16000;
        const int stop = start + 32 * 300;
        const int end = stop + 16000;
        double before = start - 48 * 60000.0 / 222;
        TimingSection[] input = [new(before, 222), new(start - 800, 148), new(stop, 222)];
        TimingSection[] expected = [input[0], new(start, 200), input[^1]];
        var pulse = BeatModelTiming.GridBeats(expected, before, end);
        double fill = start - 60000.0 / 222;
        var extra = BeatModelTiming.GridBeats([new(fill, 220), new(fill + 480000.0 / 220, 210)], fill, start + 4100);
        // BeatModelTiming.Beats suppresses any second peak within 70 ms.
        var peaks = pulse.Concat(extra.Where(t => BeatModelRamp.Distance(pulse, t) >= 70)).Order().ToArray();
        var fit = BeatModelRamp.FitSteps(input, Onsets(peaks, end), peaks, end);
        Assert.Equal(expected.Select(s => s.Bpm), fit.Select(s => s.Bpm));
        Assert.InRange(fit[1].TimeMs, start - 5, start + 5);
        Assert.Equal(input[^1], fit[^1]);
    }

    [Fact]
    public void ExtendTheExistingFinalGridBackwardsWithoutLosingItsPhase()
    {
        const int start = 17000;
        double middle = start + 16 * 60000.0 / 190;
        double landing = middle + 16 * 60000.0 / 200;
        double before = start - 48 * 60000.0 / 185;
        double end = landing + 20000;
        TimingSection[] input = [new(0, 150), new(before, 185), new(landing + 24 * 60000.0 / 210 + 3, 210)];
        TimingSection[] expected = [input[0], input[1], new(start, 190), new(middle, 200), new(landing + 3, 210)];
        var peaks = BeatModelTiming.GridBeats(expected, before, end);
        var envelope = Onsets(peaks, (int)end);
        var fit = BeatModelRamp.FitSteps(input, envelope, peaks, end);
        Assert.Equal(expected.Select(s => s.Bpm), fit.Select(s => s.Bpm));
        Assert.Equal(landing + 3, fit[^1].TimeMs, 5);
        Assert.Equal(0, BeatModelTiming.Nearest(fit, input[^1].TimeMs), 5);
        Array.Clear(envelope, (int)landing, (int)end - (int)landing);
        Assert.Same(input, BeatModelRamp.FitSteps(input, envelope, peaks, end));
    }

    [Fact]
    public void FallingStepsKeepTheirBeatLevelOnlyWithStrongerAlternateAttacks()
    {
        TimingSection[] input = [new(1000, 140), new(13000, 128), new(15000, 122), new(17000, 240)];
        const int end = 41000;
        var pulses = BeatModelTiming.GridBeats(input, 1000, end);
        var accents = pulses.Where(t => t < 17000 || (t - 17000) % 500 == 0).ToArray();
        var envelope = Onsets(accents, end);
        var fit = PulseRuns.Refine(input, envelope, pulses, end);
        Assert.Equal(120, fit[^1].Bpm);
        Assert.Equal(input[^1].TimeMs, fit[^1].TimeMs);
        Assert.Same(input, PulseRuns.Refine(input, Onsets(pulses, end), pulses, end));
        var rising = input.ToArray();
        rising[1] = new(13000, 115);
        Assert.Same(rising, PulseRuns.Refine(rising, envelope, pulses, end));
    }

    [Theory]
    [InlineData(80, 120)]
    [InlineData(65, 130)]
    public void ResolveDroppedSubdivisionOnlyOnASupportedGrid(double detected, double target)
    {
        TimingSection[] input = [new(1000, 115), new(13000, 120), new(25000, detected)];
        const int end = 49000;
        var peaks = BeatModelTiming.GridBeats([new(25000, target)], 25000, end);
        var envelope = Onsets(peaks, end);
        var result = PulseRuns.Refine(input, envelope, peaks, end);
        Assert.Equal(target, result[^1].Bpm);
        Assert.Equal(input.Length, result.Count);
        Assert.Same(input, PulseRuns.Refine(input, new double[end], peaks, end));
        Assert.Same(input, PulseRuns.Refine(input, envelope, [], end));
    }

    [Fact]
    public void KeepARealDropWhenTheFollowingStepsRiseFromTheSlowerTempo()
    {
        TimingSection[] input = [new(1000, 220), new(13000, 110), new(31000, 115), new(35000, 120)];
        const int end = 43000;
        var peaks = BeatModelTiming.GridBeats([new(13000, 220)], 13000, 31000);
        Assert.Same(input, PulseRuns.Refine(input, Onsets(peaks, end), peaks, end));
    }

    [Fact]
    public void AThreeAgainstFourOpeningNeedsSustainedSupport()
    {
        TimingSection[] input = [new(1000, 192), new(31000, 156), new(35000, 160)];
        const int end = 40000;
        var peaks = BeatModelTiming.GridBeats([new(1000, 144)], 1000, 31000);
        var envelope = Onsets(peaks, end);
        Assert.Equal(144, PulseRuns.Refine(input, envelope, peaks, end)[0].Bpm);
        Assert.Same(input, PulseRuns.Refine(input, envelope, peaks[..30], end));
    }

    [Fact]
    public void RecoverPercentageSlowdownOnlyAtACorroboratedLanding()
    {
        double from = 13000;
        double[] tempos = [180, 162, 145, 131, 118, 106];
        double landing = from + tempos.Sum(bpm => 240000 / bpm);
        int end = (int)landing + 20000;
        TimingSection[] input = [new(1000, 200), new(from, 210), new(landing, 100)];
        var peaks = BeatModelTiming.GridBeats(input, 1000, end)
            .Where(t => t < from || t >= landing).ToArray();
        var onsets = peaks.ToList();
        double t = from;
        foreach (double bpm in tempos)
        {
            for (int n = 0; n < 4; n++)
            {
                onsets.Add(t);
                t += 60000 / bpm;
            }
        }
        var envelope = Onsets(onsets.ToArray(), end);
        var fit = PulseRuns.Refine(input, envelope, peaks, end);
        Assert.Equal(tempos, fit.Skip(1).SkipLast(1).Select(x => x.Bpm));
        Assert.Equal(landing, fit[^1].TimeMs, 6);
        Assert.Same(input, PulseRuns.Refine(input, new double[end], peaks, end));
        Assert.Same(input, PulseRuns.Refine(input, envelope, peaks.Where(t => t < from).ToArray(), end));
    }

    [Fact]
    public void FollowGradualChangesWithoutCopyingIsolatedPeaks()
    {
        TimingSection[] input = [new(1000, 160), new(7000, 175), new(33000, 180)];
        const int end = 48000;
        var peaks = new List<double> { 10100 };
        for (int bpm = 130; bpm < 170; bpm++)
            peaks.Add(peaks[^1] + 60000.0 / bpm);
        var pulse = peaks.ToArray();
        var envelope = Onsets(pulse, end);
        var fit = PulseRuns.Refine(input, envelope, pulse, end);
        Assert.Equal(input[0], fit[0]);
        Assert.Equal(input[^1], fit[^1]);
        Assert.True(fit[2].Bpm < fit[^3].Bpm);
        Assert.True(fit.Count < pulse.Length / 2);
        Assert.All(pulse.SkipLast(1), t => Assert.InRange(BeatModelTiming.Nearest(fit, t), 0, 15));
        Assert.Same(input, PulseRuns.Refine(input, new double[end], pulse, end));
    }

    [Fact]
    public void RepairOnlyTheMissedRunAndResumeTheOldPhase()
    {
        TimingSection[] input = [new(1000, 120), new(5000, 130), new(19000, 120)];
        const int end = 51000;
        var peaks = Enumerable.Range(0, 65).Select(i => 22100.0 + 250 * i).ToArray();
        var envelope = Onsets(peaks, end);
        var fit = PulseRuns.Refine(input, envelope, peaks, end);
        Assert.Equal(input, fit.Take(3));
        Assert.Equal(new TimingSection(22100, 240), fit[3]);
        Assert.Equal(new TimingSection(38500, 120), fit[4]);
        Assert.Same(input, PulseRuns.Refine(input, new double[end], peaks, end));
        Assert.Same(input, PulseRuns.Refine(input, envelope, peaks[..24], end));
        var aligned = peaks.Select(t => t - 100).ToArray();
        Assert.Same(input, PulseRuns.Refine(input, Onsets(aligned, end), aligned, end));
    }
}
