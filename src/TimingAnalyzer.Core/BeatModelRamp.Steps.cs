namespace TimingAnalyzer.Core;

public static partial class BeatModelRamp
{
    private const int Window = 2 * BeatPhase.MinBeats;

    private sealed record Run(double Start, Slope Slope, int Step, int Count, TimingSection Landing, int Score);

    /// <summary>Recover a regular ramp and plateau hidden inside or just after a long steady section.</summary>
    public static IReadOnlyList<TimingSection> FitSteps(IReadOnlyList<TimingSection> lines,
        double[] envelope, double[] peaks, double endMs)
    {
        if (lines.Count < 3 || peaks.Length < 3 * Window || envelope.Length == 0)
            return lines;

        bool Heard(double t) => Distance(peaks, t) <= AnchorToleranceMs;
        int Hits(double t, double period, int count)
        {
            int hits = 0;
            for (int k = 0; k < count; k++)
                if (Heard(t + k * period))
                    hits++;
            return hits;
        }

        // Require an independent onset check and a clear improvement over the actual sections being replaced.
        bool Supported(double start, double end, double[] beats)
        {
            var old = BeatModelTiming.GridBeats(lines, start - AnchorToleranceMs, end - AnchorToleranceMs);
            if (old.Length < 8 || old.Count(Heard) > 0.4 * old.Length)
                return false;
            var (mean, sd) = SectionCheck.Stats(envelope, start, end);
            return sd > 0 && BeatModelTiming.OnPeaks(envelope, beats, mean + sd) >= 0.35;
        }

        Run? Entry(TimingSection line, double until, int scale)
        {
            double bpm = Math.Round(line.Bpm * scale);
            if (bpm > Options.MaxBpm || Math.Abs(line.Bpm * scale - bpm) > 0.1)
                return null;
            double period = 60000 / (line.Bpm * scale);
            Run? best = null;
            // Look for a sustained loss of support. The detector can leave a plateau a few beats early.
            for (double start = line.TimeMs + Window * period; start < until + 4000; start += period)
            {
                if (Hits(start, period, Window) >= Window / 2 || Hits(start - period, -period, Window) < Window - 2)
                    continue;
                foreach (int change in new[] { -10, -5, 5, 10 })
                {
                    var slope = new Slope(Math.Floor(bpm / change) * change, change, null);
                    foreach (int step in Steps)
                    {
                        double t = start;
                        int hits = 0;
                        for (int n = 1; n * step <= 64; n++)
                        {
                            double length = slope.Period(n);
                            double target = slope.Initial + (n + 1) * change;
                            if (target < Options.MinBpm || target > Options.MaxBpm || t + step * length > start + Options.RampMaxMs)
                                break;
                            hits += Hits(t, length, step);
                            t += step * length;
                            int count = n * step;
                            if (n < 2 || count < 12 || hits * 2 < count)
                                continue;
                            double end = t + Window * 60000 / target;
                            if (end > endMs)
                                break;
                            int steady = Hits(t, 60000 / target, Window);
                            int score = 2 * (hits + steady) - count - Window;
                            if (steady < Window / 2 || score < 0.1 * (count + Window) || score <= (best?.Score ?? 0))
                                continue;
                            var landing = new TimingSection(t, target);
                            var fit = Compact(line, landing, start, slope, n, step);
                            if (Supported(start, t, BeatModelTiming.GridBeats(fit, start, t - AnchorToleranceMs)) &&
                                Supported(t, end, BeatModelTiming.GridBeats([landing], t, end - AnchorToleranceMs)))
                                best = new(start, slope, step, n, landing, score);
                        }
                    }
                }
            }
            return best;
        }

        Run? Exit(TimingSection plateau)
        {
            double period = 60000 / plateau.Bpm;
            Run? best = null;
            for (int k = Window; k <= 4 * Window; k++)
            {
                double start = plateau.TimeMs + k * period;
                if (start >= endMs || Hits(start - period, -period, BeatPhase.MinBeats) < BeatPhase.MinBeats / 2)
                    break;

                // Reuse a well-supported exit in its original phase.
                var existing = lines.FirstOrDefault(p => Math.Abs(p.TimeMs - start) <= AnchorToleranceMs);
                if (existing is not null)
                {
                    double stop = Math.Min(endMs, existing.TimeMs + Window * 60000 / existing.Bpm);
                    var tail = BeatModelTiming.GridBeats(lines, existing.TimeMs, stop).Take(Window);
                    if (tail.Count(Heard) >= Window - 2)
                        return new(start, default, 0, 0, existing, 0);
                }
                if (Hits(start, period, 8) >= 7)
                    continue;
                foreach (int change in new[] { -5, -2, -1, 1, 2, 5, 10 })
                {
                    var slope = new Slope(plateau.Bpm, change, null);
                    foreach (int step in Options.RampSmoothBeats)
                    {
                        double t = start;
                        int score = 0;
                        for (int n = 1; n * step <= 48; n++)
                        {
                            double bpm = plateau.Bpm + n * change;
                            double length = slope.Period(n);
                            if (bpm < Options.MinBpm || bpm > Options.MaxBpm || t + step * length >= endMs)
                                break;
                            score += 2 * Hits(t, length, step) - step;
                            t += step * length;
                            if (n * step < Window || score < n * step / 4.0)
                                continue;
                            var next = lines.Last(x => x.TimeMs <= t);
                            double interval = 60000 / next.Bpm;
                            double phase = Math.IEEERemainder(t - next.TimeMs, interval);
                            bool joins = Math.Abs(phase) <= 8 && Math.Abs(next.Bpm - bpm) <= 2 * Math.Abs(change) &&
                                Hits(t - phase, interval, Window) >= Window * 0.75;
                            int merit = score + (joins ? Window / 2 : 0);
                            if (merit < Window / 2 || merit <= (best?.Score ?? 0))
                                continue;
                            double resume = t - phase + (phase > AnchorToleranceMs ? interval : 0);
                            if (resume >= endMs)
                                break;
                            var landing = next with { TimeMs = resume };
                            var fit = Compact(plateau, landing, start, slope, n, step);
                            if (Supported(start, t, BeatModelTiming.GridBeats(fit, start, t - AnchorToleranceMs)))
                                best = new(start, slope, step, n, landing, merit);
                        }
                    }
                }
                if (Hits(start, period, 6) <= 1)
                    break;
            }
            return best;
        }

        List<TimingSection>? result = null;
        double covered = double.NegativeInfinity;
        for (int i = 0; i + 1 < lines.Count; i++)
        {
            var line = lines[i];
            double until = lines[i + 1].TimeMs;
            if (line.TimeMs <= covered || (until - line.TimeMs) * line.Bpm / 60000 < BeatPhase.MinSectionBeats)
                continue;
            var entry = Entry(line, until, 1) ?? Entry(line, until, 2);
            if (entry is null)
                continue;

            var plateau = entry.Landing;
            if (Exit(plateau) is not { } exit)
                continue;
            var fit = Compact(line, plateau, entry.Start, entry.Slope, entry.Count, entry.Step);
            double period = 60000 / plateau.Bpm;
            // Prefer a direct change when the plateau already explains the proposed ramp.
            var direct = BeatModelTiming.GridBeats([plateau], entry.Start - AnchorToleranceMs, plateau.TimeMs - AnchorToleranceMs);
            if (direct.Length >= BeatPhase.MinBeats && direct.Count(Heard) >= 0.75 * direct.Length)
            {
                if (BeatModelTiming.Nearest([line], direct[0]) > AnchorToleranceMs || !Supported(direct[0], plateau.TimeMs, direct))
                    continue;
                fit = [line, plateau with { TimeMs = direct[0] }];
            }

            if (exit.Count > 0)
                fit.AddRange(Compact(plateau, exit.Landing, exit.Start, exit.Slope, exit.Count, exit.Step).Skip(1));
            else if (Math.Abs(plateau.Bpm - exit.Landing.Bpm) < 0.1)
            {
                // Extend the existing steady grid backwards without shifting the rest of the song.
                double beats = Math.Round((exit.Landing.TimeMs - fit[^1].TimeMs) / period);
                fit[^1] = exit.Landing with { TimeMs = exit.Landing.TimeMs - beats * 60000 / exit.Landing.Bpm };
            }
            else
                fit.Add(exit.Landing);

            if (fit.Zip(fit.Skip(1)).Any(pair => pair.First.TimeMs >= pair.Second.TimeMs))
                continue;
            covered = exit.Landing.TimeMs;
            result ??= lines.ToList();
            result.RemoveAll(x => x.TimeMs > line.TimeMs && x.TimeMs <= covered);
            result.InsertRange(result.IndexOf(line) + 1, fit.Skip(1));
        }
        return result ?? lines;
    }
}
