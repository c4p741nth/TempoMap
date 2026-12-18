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
