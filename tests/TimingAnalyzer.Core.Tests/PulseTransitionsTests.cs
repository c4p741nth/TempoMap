using TimingAnalyzer.Core;

namespace TimingAnalyzer.Core.Tests;

public class PulseTransitionsTests
{
    [Fact]
    public void LongStaircaseRequiresBothHalvesAndIndependentEndpoints()
    {
        var expected = new List<TimingSection> { new(1000, 90) };
        double at = 17000;
        for (int bpm = 95; bpm <= 150; bpm += 5)
        {
            expected.Add(new(at, bpm));
            at += 8 * 60000.0 / bpm;
        }
        double end = at + 16000;
        var heard = BeatModelTiming.GridBeats(expected, 1000, end);
        var raw = new[] { new TimingSection(1000, 180), new TimingSection(17000, 190),
            expected[3], expected[6], expected[9], expected[^1] };
        var result = BeatModelRamp.LongSteps(raw, heard, end);
        Assert.NotNull(result);
        Assert.Equal(expected.Count, result.Count);
        foreach (var (reference, actual) in expected.Zip(result))
        {
            Assert.Equal(reference.Bpm, actual.Bpm, 6);
            Assert.Equal(reference.TimeMs, actual.TimeMs, 6);
        }
        Assert.Null(BeatModelRamp.LongSteps(raw, heard.Where(t => t >= 17000).ToArray(), end));
        Assert.Null(BeatModelRamp.LongSteps(raw, heard.Where(t => t < expected[^1].TimeMs).ToArray(), end));
        Assert.Null(BeatModelRamp.LongSteps(raw,
            heard.Where(t => t < expected[7].TimeMs || t >= expected[^1].TimeMs).ToArray(), end));
    }

    [Fact]
    public void RestoreTheNextTempoOnlyAcrossASpuriousStepOnItsGrid()
    {
        TimingSection[] input = [new(1000, 120), new(13000, 150), new(17000, 180)];
        var envelope = new double[26000];
        var outside = BeatModelTiming.GridBeats(input, 1000, envelope.Length)
            .Where(t => t <= 13000 || t >= 17000);
        var peaks = outside.Append(13333).Append(13667).Order().ToArray();
        var result = PulseTransitions.Refine(input, envelope, peaks, envelope.Length);
        Assert.Equal(180, result[1].Bpm);
        Assert.Equal(input[1].TimeMs, result[1].TimeMs);
        Assert.Same(input, PulseTransitions.Refine(input, envelope,
            BeatModelTiming.GridBeats(input, 1000, envelope.Length), envelope.Length));
        var shifted = input.ToArray();
        shifted[2] = new(17030, 180);
        Assert.Same(shifted, PulseTransitions.Refine(shifted, envelope, peaks, envelope.Length));
    }

    [Fact]
    public void FlexibleUsesMoreLinesOnlyWhereOneTempoNoLongerFits()
    {
        var steady = Enumerable.Range(0, 49).Select(i => new TrackedBeat(1000 + i * 500 + (i % 2) * 4, 1)).ToArray();
        Assert.Single(DriftLines.Flexible(steady));
        var turning = steady.Select((p, i) => p with { TimeMs = p.TimeMs - Math.Max(0, i - 12) * 30 }).ToArray();
        var grid = DriftLines.Flexible(turning);
        Assert.Equal(2, grid.Count);
        Assert.Equal(7000, grid[1].TimeMs);
        Assert.Equal(60000.0 / 470, grid[1].Bpm, 6);
        Assert.Empty(DriftLines.Flexible([]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(200)]
    public void OnlyHalveTheFastSectionOnThePhaseThatIsHeard(int phase)
    {
        TimingSection[] input = [new(1000, 300), new(13000, 120)];
        var envelope = new double[20000];
        var peaks = Enumerable.Range(0, 30).Select(i => 1000.0 + phase + i * 400).ToArray();
        var result = PulseTransitions.Refine(input, envelope, peaks, envelope.Length);
        Assert.Equal(new TimingSection(1000 + phase, 150), result[0]);
        Assert.Equal(input[1], result[1]);
        var fast = Enumerable.Range(0, 60).Select(i => 1000.0 + i * 200).ToArray();
        Assert.Same(input, PulseTransitions.Refine(input, envelope, fast, envelope.Length));
        Assert.Same(input, PulseTransitions.Refine(input, envelope, [], envelope.Length));
    }

    [Fact]
    public void FollowBothSlowdownsOnlyWhenBothHaveOnsets()
    {
        TimingSection[] input = [new(100, 120), new(1000, 200)];
        var envelope = new double[40000];
        var peaks = new List<double>();
        int time = 1000;
        void Steady(int beats)
        {
            for (int i = 0; i < beats; i++)
            {
                Hit(envelope, time);
                peaks.Add(time);
                time += 300;
            }
        }
        void Turn()
        {
            // Each turn leaves the next passage half a beat off the original grid.
            int[] gaps = [305, 320, 340, 365, 395, 423, 423, 423, 423, 423, 380, 360, 340, 320, 310];
            foreach (int gap in gaps)
            {
                Hit(envelope, time);
                time += gap;
            }
        }
        Steady(24);
        Turn();
        Steady(16);
        int second = time;
        Turn();
        Steady(32);
        var result = PulseTransitions.Refine(input, envelope, peaks.ToArray(), time);
        Assert.Contains(result, s => s.TimeMs is > 8000 and < 14000 && s.Bpm < 150);
        Assert.Contains(result, s => s.TimeMs > second && s.Bpm < 150);
        Assert.Equal(200, result[^1].Bpm);
        Array.Clear(envelope, second, 5000);
        Assert.Same(input, PulseTransitions.Refine(input, envelope, peaks.ToArray(), time));
    }

    [Fact]
    public void FollowSubdivisionsBelowSixtyOnlyAcrossAnAudibleBridge()
    {
        var envelope = new double[38000];
        var peaks = Enumerable.Range(0, 32).Select(i => 1000.0 + i * 400).ToList();
        int time = 13000;
        int[] gaps = [410, 430, 450, 480, 520, 560, 610, 670, 365, 392, 420, 225, 250, 275, 310, 345, 375, 415, 460, 500];
        foreach (int gap in gaps)
        {
            Hit(envelope, time);
            time += gap;
        }
        Hit(envelope, time);
        peaks.AddRange(Enumerable.Range(0, 30).Select(i => time + i * 500.0));
        TimingSection[] input = [new(1000, 300), new(13800, 310), new(time, 240)];
        var result = PulseTransitions.Refine(input, envelope, peaks.ToArray(), envelope.Length);
        Assert.Equal(150, result[0].Bpm);
        Assert.Contains(result, s => s.Bpm is >= 30 and < 40);
        Assert.Equal(120, result[^1].Bpm);
        Assert.True(result.Zip(result.Skip(1)).All(p => p.First.TimeMs < p.Second.TimeMs));
        Array.Clear(envelope);
        var silent = PulseTransitions.Refine(input, envelope, peaks.ToArray(), envelope.Length);
        Assert.Equal(input.Length, silent.Count);
        Assert.Equal(input[1], silent[1]);
    }

    [Fact]
    public void NearlyEqualEndpointsCanSurroundAShortDoubleTempoRun()
    {
        var envelope = new double[36000];
        var peaks = Enumerable.Range(0, 32).Select(i => 1000.0 + i * 400).ToList();
        int time = 13000;
        int[] gaps = [390, 360, 330, 300, 270, 245, 225, 210, 200, 200, 200, 200, 200, 200, 200, 200];
        foreach (int gap in gaps)
        {
            Hit(envelope, time);
            time += gap;
        }
        Hit(envelope, time);
        peaks.AddRange(Enumerable.Range(0, 40).Select(i => time + i * 60000 / 149.9));
        TimingSection[] input = [new(1000, 300), new(13800, 310), new(time, 299.8)];
        var result = PulseTransitions.Refine(input, envelope, peaks.ToArray(), envelope.Length);
        Assert.Single(result, s => Math.Abs(s.Bpm - 300) < 0.01);
        Assert.Equal(149.9, result[^1].Bpm, 6);
    }

    private static void Hit(double[] envelope, int time) =>
        envelope[(int)Math.Round(time + MultiBpmAnalyzer.PeakToOsuMs)] = 1;
}
