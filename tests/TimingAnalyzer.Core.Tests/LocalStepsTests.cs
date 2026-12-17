using TimingAnalyzer.Core;

namespace TimingAnalyzer.Core.Tests;

public class LocalStepsTests
{
    private static (double[] Envelope, double[] Peaks) Pulses(TimingSection[] grid, int end)
    {
        var envelope = new double[end];
        var peaks = new List<double>();
        for (int i = 0; i < grid.Length; i++)
        {
            double limit = i + 1 < grid.Length ? grid[i + 1].TimeMs : end;
            double period = 60000 / grid[i].Bpm;
            bool dotted = Math.Abs((limit - grid[i].TimeMs) / period - 1.5) < 0.01;
            for (double t = grid[i].TimeMs; t < limit - 10; t += period * (dotted ? 0.75 : 1))
            {
                peaks.Add(t);
                for (int n = 0; n < (dotted ? 1 : 4); n++)
                {
                    int center = (int)Math.Round(t + period * n / 4 + MultiBpmAnalyzer.PeakToOsuMs);
                    for (int k = Math.Max(0, center - 9); k <= Math.Min(end - 1, center + 9); k++)
                        envelope[k] = (n == 0 ? 1 : 0.5) * (1 - Math.Abs(k - center) / 10.0);
                }
            }
        }
        return (envelope, peaks.ToArray());
    }

    [Fact]
    public void ChainsDottedAndWholeBeatStepsAcrossTwoChanges()
    {
        TimingSection[] grid = [new(300, 200), new(12300, 180), new(12800, 165), new(13345, 150),
            new(37345, 140), new(38202, 130), new(39125, 120)];
        const int end = 60000;
        var (env, peaks) = Pulses(grid, end);
        TimingSection[] coarse = [grid[0], grid[3] with { TimeMs = 13348 }, grid[6] with { TimeMs = 39129 }];
        var actual = LocalSteps.Refine(coarse, env, peaks, end, 0);
        Assert.Equal(grid, actual);
        var silentLanding = peaks.Where(t => t < 39100 || t > 43100).ToArray();
        var partial = LocalSteps.Refine(coarse, env, silentLanding, end, 0);
        Assert.Equal([200, 180, 165, 150, 120], partial.Select(p => p.Bpm));
        Assert.Equal(coarse[^1], partial[^1]);
    }

    [Fact]
    public void RequiresEvidenceForBothTheChangeAndItsAnchors()
    {
        TimingSection[] grid = [new(100, 200), new(24100, 150)];
        const int end = 50000;
        var (env, peaks) = Pulses(grid, end);
        Assert.Same(grid, LocalSteps.Refine(grid, env, peaks, end, 0));
        Assert.Same(grid, LocalSteps.Refine(grid, env, [], end, 0));
        Assert.Same(grid, LocalSteps.Refine(grid, new double[end], peaks, end, 0));
        Assert.Same(grid, LocalSteps.Refine(grid, env, peaks.Where(t => t < 24100).ToArray(), end, 0));
    }

    [Fact]
    public void DescendingStepsAndRisingExitRecoverTheSlowPlateauDespiteDoubleTimePeaks()
    {
        TimingSection[] grid = [new(100, 160), new(15100, 150), new(15900, 140), new(16757, 130),
            new(17680, 120), new(19680, 110), new(41498, 115), new(43585, 120), new(45585, 125)];
        const int end = 67000;
        var doubled = grid[5] with { Bpm = 220 };
        TimingSection[] input = [grid[0], new(15100, 151), new(17500, 146), doubled, .. grid[6..]];
        var (env, peaks) = Pulses([.. grid[..5], doubled, .. grid[6..]], end);
        var actual = LocalSteps.Refine(input, env, peaks, end, 0);
        Assert.Equal(grid.Select(p => p.Bpm), actual.Select(p => p.Bpm));
        var abrupt = input[..4];
        Assert.DoesNotContain(LocalSteps.Refine(abrupt, env, peaks, 41498, 0), p => p.Bpm == 110);
    }

    [Fact]
    public void RestoresTheClosingSlowdownWithMissingModelBeats()
    {
        TimingSection[] grid = [new(100, 160), new(15100, 220), new(36918, 210), new(38061, 200),
            new(39261, 180), new(39928, 150)];
        const int end = 40800;
        var (env, peaks) = Pulses(grid, end);
        var heard = peaks.Where(t => t < 36918 || t >= 39928).ToArray();
        var actual = LocalSteps.Refine(grid[..2], env, heard, end, 0);
        Assert.Equal(grid.Select(p => p.Bpm), actual.Select(p => p.Bpm));
    }
}
