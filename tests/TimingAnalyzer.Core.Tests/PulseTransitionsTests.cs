using TimingAnalyzer.Core;

namespace TimingAnalyzer.Core.Tests;

public class PulseTransitionsTests
{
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
