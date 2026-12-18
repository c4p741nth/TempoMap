using TimingAnalyzer.Core;

namespace TimingAnalyzer.Core.Tests;

public class BeatModelRampTests
{
    [Theory]
    [InlineData(160, 172, 48)]
    [InlineData(184, 164, 40)]
    public void FitsAFractionalSlopeBetweenSteadySectionsWithoutChangingALaterSwitch(int initial, int final, int count)
    {
        const double start = 123;
        double from = start + 60 * 60000.0 / initial;
        double time = from;
        var ramp = new List<double>();
        for (int k = 1; k <= count; k++)
        {
            ramp.Add(time);
            time += 60000 / (initial + (final - initial) * (double)k / count);
        }
        double landing = ramp[^1];
        var lines = new List<TimingSection> { new(start, initial) };
        for (int step = 1; step <= 3; step++)
            lines.Add(new(ramp[step * count / 4 - 4], initial + (final - initial) * step / 4.0));
        lines.Add(new(landing, final));
        lines.Add(new(landing + 100 * 60000.0 / final, initial));
        double end = lines[^1].TimeMs + 20000;
        var peaks = Enumerable.Range(0, 60).Select(k => start + k * 60000.0 / initial)
            .Concat(ramp.Take(count - 1)).Concat(BeatModelTiming.GridBeats(lines, landing, end))
            .Select(t => t + 5).ToArray();
        var fitted = BeatModelRamp.FitGradual(lines, peaks, end);
        Assert.Equal(lines[0], fitted[0]);
        Assert.Equal(lines[^1], fitted[^1]);
        Assert.Contains(fitted, p => Math.Abs(p.Bpm - Math.Round(p.Bpm)) > 0.1);
        Assert.All(ramp, t => Assert.InRange(BeatModelTiming.Nearest(fitted, t), 0, 1));
        var missing = peaks.Where(t => t < from || t >= ramp[count / 2]).ToArray();
        Assert.Same(lines, BeatModelRamp.FitGradual(lines, missing, end));
        Assert.Same(lines, BeatModelRamp.FitGradual(lines, BeatModelTiming.GridBeats(lines, start, end), end));
    }

    [Fact]
    public void KeepsTheSlowTempoBetweenOpposingRampsEvenWithBusyHalfBeats()
    {
        TimingSection[] lines = [new(100, 150), new(20100, 125), new(22020, 105),
            new(24306, 200), new(43506, 104), new(45814, 120), new(47814, 150)];
        const double end = 70000;
        var peaks = BeatModelTiming.GridBeats(lines, 100, end);
        var beat = Activations(peaks, end);
        var expected = lines.ToArray();
        expected[3] = expected[3] with { Bpm = 100 };
        Assert.Same(lines, BeatModelRamp.Refine(lines, beat, peaks, end, correctLevels: false));
        Assert.Equal(expected, BeatModelRamp.Refine(lines, beat, peaks, end));

        var jump = lines.ToArray();
        jump[4] = jump[4] with { Bpm = 180 };
        Assert.Same(jump, BeatModelRamp.Refine(jump, beat, peaks, end));
        var missing = peaks.Where(t => t < 24306 || t >= 43506).ToArray();
        Assert.Same(lines, BeatModelRamp.Refine(lines, Activations(missing, end), missing, end));
    }

    [Fact]
    public void OnlyCorrectsAFastEndingWhenBothSectionsSupportTheSlowerPulse()
    {
        TimingSection[] lines = [new(100, 210), new(30100, 240), new(32100, 242),
            new(36100, 300), new(52100, 320)];
        TimingSection[] slow = [lines[0], new(30100, 180), new(36100, 150), new(52100, 160)];
        const double end = 82100;
        var peaks = BeatModelTiming.GridBeats(slow, 100, end);
        Assert.Same(lines, BeatModelRamp.Refine(lines, Activations(peaks, end), peaks, end, correctLevels: false));
        Assert.Equal(slow, BeatModelRamp.Refine(lines, Activations(peaks, end), peaks, end));

        var originalIntro = BeatModelTiming.GridBeats(lines, 100, 36100)
            .Concat(peaks.Where(t => t >= 36100)).ToArray();
        TimingSection[] onlyEnding = [.. lines[..3], .. slow[^2..]];
        Assert.Equal(onlyEnding, BeatModelRamp.Refine(lines, Activations(originalIntro, end), originalIntro, end));

        foreach (var first in new[] { 36100, 52100 })
        {
            var fast = BeatModelTiming.GridBeats(lines, first, end);
            var mixed = peaks.Where(t => t < first).Concat(fast).ToArray();
            Assert.Same(lines, BeatModelRamp.Refine(lines, Activations(mixed, end), mixed, end));
        }
    }

    [Theory]
    [InlineData(144, 168, 120)]
    [InlineData(180, 156, 198)]
    public void RecoversBothRampsWhenTheLastSteadySectionIsShort(int start, int middle, int end)
    {
        var times = new List<double>();
        double t = 120;
        void Add(int bpm, int beats)
        {
            for (int i = 0; i < beats; i++)
            {
                times.Add(t);
                t += 60000.0 / bpm;
            }
        }
        Add(start, 80);
        double transition = t;
        for (int i = 1; i < 8; i++)
            Add(start + i * (middle - start) / 8, 4);
        double plateau = t;
        Add(middle, 72);
        double closing = t;
        for (int i = 1; i < 7; i++)
            Add((int)Math.Round(middle + i * (end - middle) / 7.0), 4);
        Add(end, 4);

        // The tracker switches to half time, then extends the middle tempo to the end.
        TimingSection[] detected = [new(120, start), new(transition + 500, (start + middle) / 4.0),
            new(plateau - 15 * 60000.0 / middle, middle)];
        var beat = Activations(times, t + 2500);
        var peaks = BeatModelTiming.Beats(beat);
        Assert.Same(detected, BeatModelRamp.Refine(detected, beat, peaks, t + 2500, fitEnding: false));
        var grid = BeatModelRamp.Refine(detected, beat, peaks, t + 2500);
        Assert.Equal(start, grid[0].Bpm);
        Assert.Contains(grid, p => p.Bpm == middle && Math.Abs(p.TimeMs - plateau) < 10);
        Assert.Equal(end, grid[^1].Bpm);
        Assert.Contains(grid, p => Math.Abs(p.TimeMs - closing) < 10);
        Assert.All(times, time => Assert.InRange(BeatModelTiming.Nearest(grid, time), 0, 15));
        Assert.True(grid.Zip(grid.Skip(1)).All(pair => pair.Second.TimeMs > pair.First.TimeMs));

        // An isolated off-beat hit cannot establish the ending tempo.
        var noise = Activations(times.Append(t + 1100), t + 2500);
        Assert.Same(detected, BeatModelRamp.Refine(detected, noise, BeatModelTiming.Beats(noise), t + 2500));

        // A real first ramp followed by a direct jump must not grow a second staircase.
        var abrupt = times.TakeWhile(time => time < closing)
            .Concat(Enumerable.Range(0, 24).Select(i => closing + i * 60000.0 / end));
        double stop = closing + 24 * 60000.0 / end;
        var jump = Activations(abrupt, stop);
        var result = BeatModelRamp.Refine(detected, jump, BeatModelTiming.Beats(jump), stop);
        Assert.DoesNotContain(result, point => point.TimeMs >= plateau && point.Bpm != middle && point.Bpm != end);
    }

    private static float[] Activations(IEnumerable<double> times, double end)
    {
        var beat = new float[(int)Math.Ceiling(end / 10) + 1];
        foreach (double t in times)
            beat[(int)Math.Round(t / 10)] = 1;
        return beat;
    }

    [Theory]
    [InlineData(150, 180)]
    [InlineData(180, 150)]
    public void FitsBothDirectionsDespiteDottedTempoWrongPhaseAndSubdivisions(int first, int last)
    {
        var times = new List<double>();
        double at = 100;
        void Add(int bpm, int count)
        {
            for (int i = 0; i < count; i++)
            {
                times.Add(at);
                at += 60000.0 / bpm;
            }
        }
        Add(first, 80);
        for (int j = 1; j < 10; j++)
            Add(first + (last - first) * j / 10, 4);
        double landing = at;
        Add(last, 80);

        var beat = Activations(times.Concat(times.Skip(100).Take(8).Select(t => t + 90)), at);
        TimingSection[] detected = [new(100, first), new(landing - 130, last * 2.0 / 3)];
        var grid = BeatModelRamp.Refine(detected, beat, BeatModelTiming.Beats(beat), at);
        Assert.Equal(first, grid[0].Bpm);
        Assert.Equal(last, grid[^1].Bpm);
        Assert.InRange(grid.Count, 3, 11);
        Assert.All(times, t => Assert.InRange(BeatModelTiming.Nearest(grid, t), 0, 10));
        Assert.Same(grid, BeatModelRamp.Refine(grid, beat, BeatModelTiming.Beats(beat), at));
    }

    [Fact]
    public void LeavesAbruptSwitchSingleTempoAndMissingEvidenceAlone()
    {
        TimingSection[] wrong = [new(100, 150), new(32100, 120)];
        TimingSection[] actual = [wrong[0], new(32100, 180)];
        TimingSection[] steady = [wrong[0]];
        const int end = 64000;
        var beat = Activations(BeatModelTiming.GridBeats(actual, 100, end), end);
        var peaks = BeatModelTiming.Beats(beat);
        Assert.Same(wrong, BeatModelRamp.Refine(wrong, beat, peaks, end));
        Assert.Same(steady, BeatModelRamp.Refine(steady, beat, peaks, end));
        Assert.Same(wrong, BeatModelRamp.Refine(wrong, beat, [], end));
    }
}
