using TimingAnalyzer.Core;

namespace TimingAnalyzer.Core.Tests;

/// <summary>Auto-time on the waveform's leading edge (<see cref="EdgeAlign"/>) and on a bar's first beat (<see cref="BarStart"/>), docs/PHASE1-STATUS.md E43.</summary>
public class EdgeBarTests
{
    private const int Rate = 44100;

    /// <summary>A kick per beat: an 80 Hz sine decaying over 60 ms that starts on one exact sample (a hit from digital silence), over faint noise.</summary>
    private static double[] Kicks(double firstMs, double bpm, double lengthMs, double noise = 1e-4)
    {
        var x = new double[(int)(lengthMs * Rate / 1000)];
        var random = new Random(3);
        for (int i = 0; i < x.Length; i++) x[i] = (random.NextDouble() - 0.5) * 2 * noise;
        double beat = 60000 / bpm;
        for (double t = firstMs; t < lengthMs - 200; t += beat)
        {
            int start = (int)Math.Round(t * Rate / 1000);
            for (int i = 0; i < Rate / 5 && start + i < x.Length; i++)
            {
                double s = i / (double)Rate;
                x[start + i] += 0.8 * Math.Sin(2 * Math.PI * 80 * s) * Math.Exp(-s / 0.06);
            }
        }
        return x;
    }

    /// <summary>x folded into [-period/2, period/2).</summary>
    private static double Wrap(double x, double period) => x - period * Math.Round(x / period);

    [Fact]
    public void TheDetectorsOffsetSitsBeforeASharpHitAndTheMeasuredLagPutsItOnTheEdge()
    {
        const double first = 437;
        var audio = Kicks(first, 120, 40000);
        var envelope = OnsetEnvelope.Compute(audio, Rate);
        var detected = Analyzer.AnalyzeEnvelope(envelope);
        Assert.Equal(120, detected.Bpm!.Value, 1);
        // The original's offset is on the onset peak's convention: 10-25 ms before the first sample of a sharp hit.
        Assert.InRange(Wrap(detected.Offset!.Value - first, 500), -26, -8);
        double lag = EdgeAlign.SongLag(envelope, EdgeAlign.LogRise(audio, Rate)) ?? double.NaN;
        Assert.InRange(lag, 8, 26);
        Assert.InRange(Wrap(detected.Offset.Value + lag - first, 500), -3, 3);
    }

    [Fact]
    public void TheEdgeIsFoundWhetherTheHitIsLoudOrQuietAndOnAFadeInItIsAboutTheOnsetPeak()
    {
        // Half the hits 20 dB quieter: the log rise treats them alike, the median stays on the loud ones' edge.
        var audio = Kicks(437, 120, 40000);
        for (int beat = 0; beat < 79; beat += 2)
            for (int i = (int)(437 * Rate / 1000.0) + beat * Rate / 4 - 10; i < (int)(437 * Rate / 1000.0) + beat * Rate / 4 + Rate / 5; i++)
                if (i >= 0 && i < audio.Length) audio[i] *= 0.1;
        var envelope = OnsetEnvelope.Compute(audio, Rate);
        double lag = EdgeAlign.SongLag(envelope, EdgeAlign.LogRise(audio, Rate)) ?? double.NaN;
        Assert.InRange(lag, 8, 26);
    }

    [Fact]
    public void ALagOfNothingFallsBackToTheDefaultAndIsClamped()
    {
        Assert.Equal(EdgeAlign.DefaultLagMs, EdgeAlign.Clamp(null));
        Assert.Equal(EdgeAlign.MaxLagMs, EdgeAlign.Clamp(80));
        Assert.Equal(EdgeAlign.MinLagMs, EdgeAlign.Clamp(-5));
        Assert.Equal(12.5, EdgeAlign.Clamp(12.5));
        // Silence has no hits to measure.
        var silent = new double[Rate * 10];
        Assert.Null(EdgeAlign.SongLag(OnsetEnvelope.Compute(silent, Rate), EdgeAlign.LogRise(silent, Rate)));
    }

    // ---- BarStart ----

    /// <summary>An onset envelope with a peak at every beat of a 120 BPM grid from <paramref name="firstMs"/> (index = osu! time + 28.7).</summary>
    private static double[] Beats120(double firstMs, double lengthMs)
    {
        var d = new double[(int)lengthMs];
        for (double t = firstMs; t < lengthMs - 100; t += 500)
        {
            int centre = (int)Math.Round(t + MultiBpmAnalyzer.PeakToOsuMs);
            for (int i = centre - 6; i <= centre + 6; i++) if (i >= 0 && i < d.Length) d[i] += 8 * Math.Exp(-0.5 * Math.Pow((i - centre) / 2.0, 2));
        }
        return d;
    }

    /// <summary>A downbeat activation (100 fps) with a peak on every 4th beat of the 500 ms grid through <paramref name="barStartMs"/>.</summary>
    private static float[] Downbeats(double barStartMs, double lengthMs, float height = 0.9f)
    {
        var f = new float[(int)(lengthMs / 10)];
        for (double t = barStartMs; t < lengthMs - 100; t += 2000)
            for (int i = -1; i <= 1; i++) { int frame = (int)Math.Round(t / 10) + i; if (frame >= 0 && frame < f.Length) f[frame] = Math.Max(f[frame], i == 0 ? height : height / 2); }
        return f;
    }

    [Theory]
    [InlineData(1500, 3)] // The bars start at 1500 ms (beat 3 from the line at 0): +3 beats.
    [InlineData(2000, 4)]
    [InlineData(1000, 2)] // Where the music starts.
    [InlineData(500, 5)]  // A bar start before the music: the next one after it, beat 5.
    public void TheFirstLineMovesToTheEarliestSupportedBeatOnTheDownbeatPhase(double barStartMs, int expected)
    {
        // Music starts at 1000 ms (beat 2); the red line sits at 0 ms, two beats before it.
        var envelope = Beats120(1000, 60000);
        var downbeat = Downbeats(barStartMs, 60000);
        Assert.Equal(expected, BarStart.BeatsToBarStart(envelope, downbeat, new TimingSection(0, 120), 60000));
    }

    [Fact]
    public void AMusicalLineBeforeTheFirstSupportedBeatMovesBackOntoABarStartThatHasMusic()
    {
        // The detector's first beat after 35 ms was beat 2 of the bar (at 500 ms); the music and the bar start at 0.
        var envelope = Beats120(0, 60000);
        var downbeat = Downbeats(0, 60000);
        int moved = BarStart.BeatsToBarStart(envelope, downbeat, new TimingSection(500, 120), 60000);
        Assert.Equal(-1, moved);
        Assert.Equal(0, BarStart.Move(new TimingSection(500, 120), moved).TimeMs, 6);
    }

    [Fact]
    public void ALineAlreadyOnABarStartShortSectionsAndAMuteHeadAreLeftAlone()
    {
        var envelope = Beats120(0, 60000);
        Assert.Equal(0, BarStart.BeatsToBarStart(envelope, Downbeats(0, 60000), new TimingSection(0, 120), 60000));
        Assert.Equal(0, BarStart.BeatsToBarStart(envelope, Downbeats(1500, 60000), new TimingSection(0, 120), 7000)); // 14 beats: too short
        Assert.Equal(0, BarStart.BeatsToBarStart(envelope, new float[6000], new TimingSection(0, 120), 60000)); // no downbeat evidence
        Assert.Equal(0, BarStart.BeatsToBarStart(new double[60000], Downbeats(0, 60000), new TimingSection(0, 120), 60000)); // no onsets
    }

    // ---- Later sections on a bar start (E64) ----

    /// <summary>A 100 fps activation with a peak at each time.</summary>
    private static float[] Activation(IEnumerable<double> times, double lengthMs)
    {
        var f = new float[(int)(lengthMs / 10)];
        foreach (double t in times)
            for (int i = -1; i <= 1; i++) { int frame = (int)Math.Round(t / 10) + i; if (frame >= 0 && frame < f.Length) f[frame] = Math.Max(f[frame], i == 0 ? 0.9f : 0.45f); }
        return f;
    }

    /// <summary>60 beats at <paramref name="oldBpm"/> from 0, then 60 at <paramref name="newBpm"/> from the change; bars of 4 from each start.</summary>
    private static (float[] Beat, float[] Downbeat, double Change, double End) TempoChange(double oldBpm, double newBpm, params double[] extraBeats)
    {
        double oldLength = 60000 / oldBpm, newLength = 60000 / newBpm, change = 60 * oldLength, end = change + 60 * newLength;
        var beats = Enumerable.Range(0, 60).Select(k => k * oldLength).Concat(Enumerable.Range(0, 60).Select(k => change + k * newLength)).ToList();
        var bars = beats.Where((_, i) => i % 4 == 0);
        return (Activation(beats.Concat(extraBeats), end + 1000), Activation(bars, end + 1000), change, end);
    }

    [Fact]
    public void ALaterLineABeatEarlyInTheGapOrABeatLateMovesOntoTheBarStart()
    {
        // Speed-up 150 -> 180: the analyzer's line one 180 beat before the change, where no music is: +1.
        var (beat, down, change, end) = TempoChange(150, 180);
        var early = new TimingSection(change - 60000 / 180.0, 180);
        Assert.Equal(1, BarStart.SectionShift(beat, down, new TimingSection(0, 150), early, end));
        var aligned = BarStart.AlignLaterSections([new TimingSection(0, 150), early], beat, down, end);
        Assert.Equal(change, aligned[1].TimeMs, 6);
        Assert.Equal(new TimingSection(0, 150), aligned[0]);

        // Slow-down 174 -> 168: the first 168 beat is also the 174 grid's next beat, and the line came a beat late: -1.
        (beat, down, change, end) = TempoChange(174, 168);
        Assert.Equal(-1, BarStart.SectionShift(beat, down, new TimingSection(0, 174), new TimingSection(change + 60000 / 168.0, 168), end));
    }

    [Fact]
    public void ALaterLineOnTheBarStartOrWhereAMoveWouldLoseAHeardBeatStays()
    {
        var (beat, down, change, end) = TempoChange(150, 180);
        Assert.Equal(0, BarStart.SectionShift(beat, down, new TimingSection(0, 150), new TimingSection(change, 180), end));
        // A fill heard at the early line's beat: moving it would drop that beat.
        double early = change - 60000 / 180.0;
        (beat, down, change, end) = TempoChange(150, 180, early);
        Assert.Equal(0, BarStart.SectionShift(beat, down, new TimingSection(0, 150), new TimingSection(early, 180), end));
        // No downbeat evidence, and a section too short to judge.
        Assert.Equal(0, BarStart.SectionShift(beat, new float[down.Length], new TimingSection(0, 150), new TimingSection(early, 180), end));
        Assert.Equal(0, BarStart.SectionShift(beat, down, new TimingSection(0, 150), new TimingSection(early, 180), early + 10 * 60000 / 180.0));
    }

    /// <summary>Beats of <paramref name="bpm"/> from <paramref name="startMs"/> (inclusive) to <paramref name="endMs"/> (exclusive), stepping by <paramref name="every"/> beats.</summary>
    private static IEnumerable<double> Grid(double startMs, double bpm, double endMs, int every = 1)
    {
        for (int k = 0; startMs + k * 60000 / bpm < endMs; k += every) yield return startMs + k * 60000 / bpm;
    }

    [Fact]
    public void AMoveIsJudgedOnTheBeatItAddsWhateverTheRoundingOfTheLineTimes()
    {
        // Codex review of E64, finding 1: 9990 ms at 170 BPM moved back one beat lands where nothing is heard.
        double line = 9990, length = 60000 / 170.0, end = line + 25 * length;
        var beat = Activation(Grid(0, 120, 9600).Concat(Grid(line + length, 170, end)), end + 1000);
        var down = Activation(Grid(line + 3 * length, 170, end, 4), end + 1000);
        Assert.Equal(0, BarStart.SectionShift(beat, down, new TimingSection(0, 120), new TimingSection(line, 170), end));
        // The other rounding direction: a 180 BPM line one beat before the change at 10 000 ms moves onto it.
        line = 10000 - 60000 / 180.0; end = 10000 + 60 * 60000 / 180.0;
        beat = Activation(Grid(0, 120, 10000).Concat(Grid(10000, 180, end)), end + 1000);
        down = Activation(Grid(10000, 180, end, 4), end + 1000);
        Assert.Equal(1, BarStart.SectionShift(beat, down, new TimingSection(0, 120), new TimingSection(line, 180), end));
    }

    [Fact]
    public void AHeardBeatIsNotTradedForAnUnheardOneTwentyMillisecondsAway()
    {
        // Codex review of E64, finding 2: the line's heard beat (9960 ms) would give way to the 120 BPM grid's 10 000 ms.
        double end = 9980 + 30 * 400.0;
        var beat = Activation(Grid(0, 120, 9600).Append(9960).Concat(Grid(10380, 150, end)), end + 1000);
        var down = Activation(Grid(10380, 150, end, 4), end + 1000);
        Assert.Equal(0, BarStart.SectionShift(beat, down, new TimingSection(0, 120), new TimingSection(9980, 150), end));
    }
}
