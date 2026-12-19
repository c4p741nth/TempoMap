using TimingAnalyzer.Core;
using TimingAnalyzer.Editor;

namespace TimingAnalyzer.App;

/// <summary>
/// Maps editor timing requests onto the parity-locked Core. The onset envelope (1 sample per ms) is computed once
/// per song; a section analyzes a slice of it, so sections have no filter start-up transient. The whole song runs
/// exactly what <see cref="Analyzer.Analyze"/> runs, without its 10-minute cap: the original exe's FFT table held
/// 2²⁰ points, while Core's <see cref="Fft"/> sizes itself to the song.
/// </summary>
public sealed class CoreTiming : IDisposable
{
    public CancellationToken CancellationToken { get; set; }
    public IProgress<AnalysisProgress>? Progress { get; set; }
    private void Stage(string name) { CancellationToken.ThrowIfCancellationRequested(); Progress?.Report(new(name)); }
    private WeakReference<AudioContent>? source;
    private int? detectionStatus;
    private bool hasDetectionStatus;
    private readonly Dictionary<(int From, int To), float[]> rangeHeads = new();
    private double[] envelope = [];
    private double[]? rise;
    private double? lag;
    private (float[] Beat, float[] Downbeat)? heads;

    /// <summary>
    /// Lines on the waveform's leading edge instead of the original detector's onset-peak convention (<see cref="EdgeAlign"/>,
    /// docs/PHASE1-STATUS.md E43): every time Auto-time and Snap to onsets produce is later by <see cref="LagMs"/>. The
    /// original detector's own numbers (the CLI, the parity tests, the evaluation harness) are not touched.
    /// </summary>
    public bool AlignToEdge { get; set; } = true;
    /// <summary>Auto-time's first red line goes to the first bar's first beat when the beat model can tell (<see cref="BarStart"/>).</summary>
    public bool StartOnBar { get; set; } = true;
    /// <summary>
    /// A one-tempo answer of at least <see cref="HalveFromBpm"/> is halved when the beat model hears a beat only on every
    /// second beat of it (<see cref="BeatPhase.AlternateBeatRatio"/> at most <see cref="HalveRatio"/>): the original detector's
    /// octave is the louder 8th notes there. Evaluation (docs/PHASE1-STATUS.md E44): fires on Rebellious exorcist, Dusk and
    /// Ragnarok, all three at half the answer in the map, and on none of the 75 other one-tempo answers.
    /// </summary>
    public bool HalveByModel { get; set; } = true;
    public const double HalveFromBpm = 200, HalveRatio = 0.2, HintRatio = 0.6, HintFromBpm = 240;
    /// <summary>
    /// Sections of 24 beats or more that the analyzer's fold put half a beat or so off move to the phase the beat model's beat
    /// head folds highest at their BPM (<see cref="BeatPhase.AlignSections"/>; docs/PHASE1-STATUS.md E44).
    /// </summary>
    public bool PhaseByModel { get; set; } = true;
    /// <summary>
    /// Red lines after the first move one beat onto a bar start when the beat model's downbeats say so and no heard beat is
    /// lost (<see cref="BarStart.AlignLaterSections"/>; docs/PHASE1-STATUS.md E64).
    /// </summary>
    public bool SectionsOnBar { get; set; } = true;
    /// <summary>The analyzer's lines from before its merge passes come back where the beat head prefers them
    /// (<see cref="PreMergeLines"/>; docs/PHASE1-STATUS.md E68).</summary>
    public bool RestorePreMerge { get; set; } = true;
    /// <summary>Use the beat head to verify the tempo and phase on both sides of a gradual change.</summary>
    public bool RefineRamps { get; set; } = true;
    /// <summary>Check long regular tempo steps before the whole-song model selection.</summary>
    public bool FitLongSteps { get; set; } = true;
    /// <summary>Fit fractional BPM per beat between stable sections with a gradual tempo change.</summary>
    public bool FitGradualRamps { get; set; } = true;
    /// <summary>Check the edge lag against repeated, sharply timed drum attacks.</summary>
    public bool VerifyAttackOffset { get; set; } = true;
    /// <summary>Look for an intervening tempo between two phases of the same underlying pulse.</summary>
    public bool RecoverTempoBreaks { get; set; } = true;
    /// <summary>Check single-tempo results against repeated bass drums in dense mixes.</summary>
    public bool TrackRepeatedDrums { get; set; } = true;
    /// <summary>Also look for a second ramp when the last tempo does not hold to the end.</summary>
    public bool RefineRampEnding { get; set; } = true;
    /// <summary>Verify suspicious pulse subdivisions in slow plateaus and fast endings.</summary>
    public bool CorrectTempoLevels { get; set; } = true;
    /// <summary>Resolve short tempo steps between stable grids and at the end of the song.</summary>
    public bool RefineLocalSteps { get; set; } = true;
    /// <summary>Recheck poorly supported sections on their own audio before accepting a slower grid.</summary>
    public bool RetrySlowSections { get; set; } = true;
    /// <summary>Check alternating beats and follow short changes between confirmed pulses.</summary>
    public bool RefinePulseTransitions { get; set; } = true;
    /// <summary>Check missed pulse runs and tempo ratios in multi-section Normal results.</summary>
    public bool RefinePulseRuns { get; set; } = true;
    /// <summary>Recover short plateaus between stepped tempo changes.</summary>
    public bool RefineSteppedRamps { get; set; } = true;
    /// <summary>Follow variable tempo ramps between confirmed stretches of beats.</summary>
    public bool RefineVariableRamps { get; set; } = true;
    /// <summary>Count synchronized half and double tempo when comparing Auto-time sets.</summary>
    public bool AllowHalfDoubleTempo { get; set; } = true;
    /// <summary>Discount sustained gaps in model support when ranking modes.</summary>
    public bool PenalizeMissedRuns { get; set; } = true;
    /// <summary>Discount extra red lines that let Beat model follow the peaks it is scored against.</summary>
    public bool PenalizeDenseModel { get; set; } = true;

    private void Load(AudioContent audio)
    {
        if (source is not null && source.TryGetTarget(out var cached) && ReferenceEquals(audio, cached)) return;
        Stage("Computing onset envelope");
        envelope = OnsetEnvelope.Compute(audio.Mono, audio.Rate, cancellationToken: CancellationToken, progress: value => Progress?.Report(new("Computing onset envelope", value)));
        source = new(audio); rise = null; lag = null; heads = null;
        detectionStatus = null; hasDetectionStatus = false; rangeHeads.Clear();
    }

    /// <summary>The beat model's beat and downbeat activations for this song, run once; null without the model file.</summary>
    private (float[] Beat, float[] Downbeat)? Heads(AudioContent audio)
    {
        Load(audio);
        if (heads is null && Model() is { } model) { Stage("Running beat model"); heads = model.Activations(audio.Mono, audio.Rate, CancellationToken, Progress); }
        return heads;
    }

    /// <summary>
    /// The first beat at or after <paramref name="from"/> of the grid at <paramref name="bpm"/> whose phase the beat model
    /// puts highest over [from, to) (<see cref="BeatPhase"/>), or <paramref name="fallback"/> without the model or with too
    /// few beats. Better than the original's fold of the onset function: within 25 ms of the map's grid in 94 % of 606
    /// reference sections against 80 %.
    /// </summary>
    private double? ModelPhase(AudioContent audio, double bpm, double from, double to, double? fallback) =>
        Heads(audio) is { } h && BeatPhase.FirstBeat(h.Beat, 60000 / bpm, from, to) is { } phase ? phase : fallback;

    /// <summary>
    /// The ms Auto-time adds to the detector's times for this song: how much later than the onset peak's convention the
    /// hits' leading edges sit (measured on the strongest hits, 18 ms when the song has too few), 0 with
    /// <see cref="AlignToEdge"/> off.
    /// </summary>
    public double LagMs(AudioContent audio) => AlignToEdge ? MeasuredLagMs(audio) : 0;

    /// <summary>The song's edge lag whatever the setting is: Check sections judges lines from either convention.</summary>
    private double MeasuredLagMs(AudioContent audio)
    {
        Load(audio);
        return lag ??= EdgeAlign.Clamp(EdgeAlign.SongLag(envelope, rise ??= EdgeAlign.LogRise(audio.Mono, audio.Rate)));
    }

    private static TimingPoint Shifted(TimingSection s, double lagMs) => new(s.TimeMs + lagMs, 60000 / s.Bpm);

    private static string EdgeNote(double lagMs) => lagMs >= 1
        ? " Base waveform alignment adds " + lagMs.ToString("0", System.Globalization.CultureInfo.InvariantCulture) +
          " ms to the onset estimate (adjustable in Settings)."
        : "";

    public TimingDetection Detect(AudioContent audio, TimingRequest request)
    {
        Load(audio);
        bool whole = request.StartMs <= 0 && request.EndMs >= audio.DurationMs;
        int a = whole ? 0 : Math.Clamp((int)Math.Floor(request.StartMs), 0, envelope.Length);
        int b = whole ? envelope.Length : Math.Clamp((int)Math.Ceiling(request.EndMs), a, envelope.Length);
        Stage("Fitting BPM and offset");
        var result = Analyzer.AnalyzeEnvelope(whole ? envelope : envelope[a..b], request.Bpm ?? 0);
        if (whole && request.Bpm is null) { detectionStatus = result.Status; hasDetectionStatus = true; }
        // Core offsets are relative to the analyzed slice. With a BPM (locked, or detected exactly) the beat model gives the phase.
        double? offset = result.Offset + a;
        if (offset is not null && result.Bpm is { } bpm) offset = ModelPhase(audio, bpm, a, whole ? audio.DurationMs : b, offset);
        return new(result.Bpm, offset + (offset is null ? 0 : LagMs(audio)), result.ApproximateBpm, result.Status, result.Error);
    }

    /// <summary>Whole-song multi-BPM timing (docs/PHASE2-PLAN.md M1-M2), reusing the cached onset envelope.</summary>
    public MultiTimingDetection DetectMulti(AudioContent audio) => DetectWithBeats(audio, out _, out _);

    // The drift experiment needs the same tracked beats and model peaks as Normal.
    internal MultiTimingDetection DetectWithBeats(AudioContent audio, out IReadOnlyList<TrackedBeat> tracked, out double[]? peaks)
    {
        var fit = PrepareNormal(audio, out tracked, out peaks, out var attacks);
        var normal = fit(LagMs(audio));
        return AlignToEdge ? FitDrums(audio, normal, tracked, ref attacks, out _, out _) : normal;
    }

    private MultiTimingDetection FitDrums(AudioContent audio, MultiTimingDetection result, IReadOnlyList<TrackedBeat> tracked,
        ref double[] attacks, out bool kickHits, out (string Mode, MultiTimingDetection Detection)? alternative)
    {
        alternative = null;
        kickHits = false;
        if (result.Sections.Count == 0)
            return result;

        var grid = MultiTimingProposal.FromDetection(result).Sections;
        if (TrackRepeatedDrums && attacks.Length < 24 && grid.Count == 1 &&
            ModelAgreement(audio, grid) is double original && original < 0.85)
        {
            var kicks = RepeatedDrums.Find(audio.Mono, audio.Rate);
            var line = new TimingSection(grid[0].Time, grid[0].Bpm);
            if (RepeatedDrums.Follow(line, kicks, audio.DurationMs, tracked, MeasuredLagMs(audio)) is { } followed)
            {
                var detection = result with
                {
                    Sections = followed.Select(s => Shifted(s, 0)).ToArray(),
                    Note = " Following repeated kick drums. Kick hits include half beats." + result.Note
                };
                var fitted = MultiTimingProposal.FromDetection(detection).Sections;
                if (GridAgreement.KickMatch(kicks, fitted) >= GridAgreement.KickMatch(kicks, grid) + 0.15 &&
                    ModelAgreement(audio, fitted) >= original + 0.05)
                {
                    kickHits = true;
                    attacks = kicks;
                    alternative = (ModeCandidate.Steady, result);
                    return detection;
                }
            }
        }
        if (!VerifyAttackOffset)
            return result;
        int shift = GridAgreement.AttackFit(attacks, grid, audio.DurationMs).CorrectionMs;
        if (shift == 0)
            return result;
        var corrected = result with
        {
            Sections = result.Sections.Select(p => p with { Time = p.Time + shift }).ToArray(),
            Note = FormattableString.Invariant($" Shifted {shift:+0;-0} ms to match drum attacks.") + result.Note
        };
        // A local cluster of clear hits cannot vouch for the rest of a poorly tracked song.
        if (ModelAgreement(audio, grid) is >= 0.95)
        {
            alternative = ("Before shift", result);
            return corrected;
        }
        alternative = ("On hits", corrected);
        return result;
    }

    // Share the audio analysis across previews. Local step joins and drum corrections depend on the actual edge setting.
    private Func<double, MultiTimingDetection> PrepareNormal(AudioContent audio, out IReadOnlyList<TrackedBeat> tracked,
        out double[]? peaks, out double[] attacks)
    {
        Load(audio);
        Stage("Finding tempo sections");
        var (sections, beats, unmerged) = MultiBpmAnalyzer.AnalyzeWithBeats(envelope);
        tracked = beats;
        peaks = null;
        var wobble = DrumWobble.Measure(audio.Mono, audio.Rate, tracked, out attacks);
        var live = wobble is { SuggestsLiveDrums: true } ? new LiveDrumHint(wobble.MedianMs, wobble.Triples) : null;
        float[]? downbeat = null;
        // The beat model's red lines replace the analyzer's when the per-song rule prefers them (docs/PHASE4-STATUS.md
        // N4: no evaluation set worse, 7 of 10 better). Without the model file the analyzer's answer stands.
        if (Heads(audio) is { } activations)
        {
            var (beat, down) = activations;
            downbeat = down;
            peaks = BeatModelTiming.Beats(beat);
            if (RecoverTempoBreaks && PulseTransitions.RecoverBreak(sections, peaks, envelope) is { } recovered)
                return lagMs => new(recovered.Select(s => Shifted(s, lagMs)).ToArray(), Status: DetectionStatus(), LiveDrums: live,
                    Note: " Found a short tempo change between steady sections." + EdgeNote(lagMs));
            if (FitLongSteps && BeatModelRamp.LongSteps(unmerged, peaks, audio.DurationMs) is { } steps)
                return lagMs => new(steps.Select(s => Shifted(s, lagMs)).ToList(), null, DetectionStatus(), live,
                    Note: " Found regular tempo steps." + EdgeNote(lagMs));
            var modelLines = BeatModelTiming.Lines(peaks);
            if (BeatModelTiming.PreferModel(envelope, OsuSections(sections), OsuSections(modelLines), audio.DurationMs))
                return lagMs => new(Restored(audio, modelLines, unmerged, lagMs), null, DetectionStatus(),
                    live, BeatModelUsed: true, Note: EdgeNote(lagMs));
        }
        if (sections.Count == 0)
            return _ => new([], "cannot determine timing", LiveDrums: live);
        var lines = sections.ToList();
        string barNote = "";
        if (Heads(audio) is { } model2)
        {
            // One high tempo the beat model hears at every second beat: the map's BPM is half of it.
            if (lines.Count == 1 && lines[0].Bpm >= HalveFromBpm
                && BeatPhase.AlternateBeatRatio(model2.Beat, 60000 / lines[0].Bpm, lines[0].TimeMs, audio.DurationMs) is { } alternate)
            {
                if (HalveByModel && alternate <= HalveRatio)
                {
                    double before = lines[0].Bpm, length = 120000 / before;
                    lines[0] = new TimingSection(BeatPhase.FirstBeat(model2.Beat, length, lines[0].TimeMs, audio.DurationMs) ?? lines[0].TimeMs, before / 2);
                    barNote += " Halved from " + before.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                        " BPM: the beat model hears a beat only on every second beat of that tempo (Timing → Tempo of selected lines → ×2 doubles it back).";
                }
                else if (alternate < HintRatio && lines[0].Bpm >= HintFromBpm)
                    barNote += " The beat model hears the beat mostly on every second beat of " +
                        lines[0].Bpm.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " BPM (alternate beat " +
                        alternate.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " of the strongest): the map may be at half of it; ÷2, then Fit offset.";
            }
            if (PhaseByModel) lines = BeatPhase.AlignSections(lines, model2.Beat, audio.DurationMs).ToList();
            if (SectionsOnBar) lines = BarStart.AlignLaterSections(lines, model2.Beat, model2.Downbeat, audio.DurationMs).ToList();
            if (RefineRamps && peaks is not null)
                lines = BeatModelRamp.Refine(lines, model2.Beat, peaks, audio.DurationMs,
                    RefineRampEnding, CorrectTempoLevels).ToList();
        }
        // The first red line on a bar's first beat, by the beat model's downbeat head; the later sections keep their times.
        if (StartOnBar && downbeat is not null)
        {
            int moved = BarStart.BeatsToBarStart(envelope, downbeat, lines[0], lines.Count > 1 ? lines[1].TimeMs : audio.DurationMs);
            if (moved != 0)
            {
                lines[0] = BarStart.Move(lines[0], moved);
                barNote += " The first red line moved " + moved.ToString("+0;-0", System.Globalization.CultureInfo.InvariantCulture) +
                    (Math.Abs(moved) == 1 ? " beat" : " beats") + " to start a bar (the beat model's bar starts).";
            }
        }
        var pulse = peaks ?? [];
        return lagMs => new(Restored(audio, lines, unmerged, lagMs, pulse), null, DetectionStatus(), live,
            Note: barNote + EdgeNote(lagMs));
    }

    /// <summary>Beat model mode: the model's red lines for the whole song; an error when the model file is missing.</summary>
    public MultiTimingDetection DetectBeatModel(AudioContent audio)
    {
        if (Heads(audio) is not { } h) return new([], "the beat model file (Models\\beatnet.onnx) is missing beside the exe");
        var lines = BeatModelTiming.Lines(BeatModelTiming.Beats(h.Beat));
        double lagMs = LagMs(audio);
        return lines.Count == 0 ? new([], "the beat model found no beats") :
            new(lines.Select(s => Shifted(s, lagMs)).ToList(), BeatModelUsed: true, Note: EdgeNote(lagMs));
    }

    /// <summary>
    /// How well a timing's beats agree with the beat model's beats, 0-1: aligned F10 (<see cref="GridAgreement"/>) with the
    /// model's beat peaks standing in for a map. Keep this strict for automatic corrections to Normal.
    /// </summary>
    public double? ModelAgreement(AudioContent audio, IReadOnlyList<TimingPoint> lines)
    {
        if (lines.Count == 0 || Heads(audio) is not { } h) return null;
        var peaks = BeatModelTiming.Beats(h.Beat);
        if (peaks.Length < 8) return null;
        return GridAgreement.Score(ModelReference(peaks), lines, peaks[^1] + 1).AlignedF10; // the last peak counts too
    }

    private static TimingPoint[] ModelReference(double[] peaks) =>
        peaks.Zip(peaks.Skip(1), (a, b) => new TimingPoint(a, b - a)).ToArray();

    /// <summary>
    /// Beat model mode's lines are built from the same peaks <see cref="ModelAgreement"/> compares with, so its agreement
    /// reads high: by 0.094 on average over the 69 tuning-half songs (0.086 on the 94 others; docs/PHASE1-STATUS.md E62).
    /// </summary>
    public const double BeatModelSelfBias = 0.09;

    /// <summary>Rank modes by adjusted agreement. Keep the displayed scores independent of ranking penalties.</summary>
    public IReadOnlyList<ModeCandidate> CompareModes(AudioContent audio, IReadOnlyList<int> driftBeats)
    {
        var fit = PrepareNormal(audio, out var tracked, out var peaks, out var attacks);
        var on = FitDrums(audio, fit(MeasuredLagMs(audio)), tracked, ref attacks, out var kickHits, out var alternative);
        Stage("Comparing waveform edge settings");
        var off = fit(0);
        var offsetCheck = OffsetEvidence.Compare(audio, on, off);
        var modes = new List<(string Mode, MultiTimingDetection Detection)>
        {
            (EditorViewModel.NormalMode, AlignToEdge ? on : off),
            (ModeCandidate.OtherEdge, AlignToEdge ? off : on)
        };
        if (AlignToEdge && alternative is { } timing)
            modes.Add(timing);
        if (Heads(audio) is not null) modes.Add((EditorViewModel.BeatModelMode, DetectBeatModel(audio)));
        double lagMs = LagMs(audio);
        void AddTrack(string name, IReadOnlyList<TimingSection> lines)
        {
            if (lines.Count > 0)
                modes.Add((name, new(lines.Select(s => Shifted(s, lagMs)).ToList(), Note: EdgeNote(lagMs))));
        }
        Stage("Fitting alternative grids");
        AddTrack(ModeCandidate.Flexible, DriftLines.Flexible(tracked));
        foreach (int beats in driftBeats)
        {
            CancellationToken.ThrowIfCancellationRequested();
            AddTrack(EditorViewModel.DriftMode(beats), DriftLines.Fit(tracked, beats));
        }
        var reference = peaks is { Length: >= 8 } ? ModelReference(peaks) : [];
        var candidates = new List<ModeCandidate>();
        TimingPoint[] alignedNormal = [];
        foreach (var (mode, detection) in modes)
        {
            if (detection.Sections.Count == 0 || detection.Error is not null)
                continue;
            var points = MultiTimingProposal.FromDetection(detection).Sections;
            bool? edge = mode switch
            {
                EditorViewModel.NormalMode => AlignToEdge,
                ModeCandidate.OtherEdge => !AlignToEdge,
                _ => null
            };
            var hits = kickHits ? GridAgreement.KickMatch(attacks, points) :
                GridAgreement.AttackFit(attacks, points, audio.DurationMs).Match;
            if (reference.Length == 0)
            {
                candidates.Add(new(mode, detection, null, AttackAgreement: hits, KickHits: kickHits, WaveformEdge: edge,
                    OffsetCheck: edge.HasValue ? offsetCheck : null));
                continue;
            }
            // Use Apply precision and one whole-song shift per mode, with Normal's windows shared by all modes.
            double end = peaks![^1] + 1;
            // Allow waveform and model latency, but don't realign a whole offbeat onto the pulse.
            var score = GridAgreement.Score(reference, points, end, AllowHalfDoubleTempo ? 50 : double.PositiveInfinity);
            var aligned = points.Select(p => p with { Time = p.Time - score.ShiftMs }).ToArray();
            if (mode == EditorViewModel.NormalMode)
                alignedNormal = aligned;
            var local = GridAgreement.TransitionF10(reference, aligned, alignedNormal, end, out double changeShare,
                AllowHalfDoubleTempo);
            double bias = mode == EditorViewModel.BeatModelMode ? BeatModelSelfBias : 0;
            double density = PenalizeDenseModel && mode == EditorViewModel.BeatModelMode
                ? ModeCandidate.DensityPenalty(points.Count, alignedNormal.Length, score.PredictedBeats) : 0;
            double beat = AllowHalfDoubleTempo ? score.AlignedBeatF10 : score.AlignedF10;
            double agreement = Math.Max(0, beat - bias - density);
            double? changes = local is { } value ? Math.Max(0, value - bias) : null;
            if (PenalizeMissedRuns)
                agreement -= Math.Max(GridAgreement.MissedRunPenalty(peaks, aligned, agreement, changes),
                    GridAgreement.TransitionPenalty(agreement, changes, changeShare));
            candidates.Add(new(mode, detection, agreement, AllowHalfDoubleTempo ? local : changes, hits, kickHits,
                AllowHalfDoubleTempo ? beat : null, AllowHalfDoubleTempo ? score.AlignedF10 : null, edge,
                edge.HasValue ? offsetCheck : null));
        }
        return candidates.OrderByDescending(c => c.Agreement ?? -1).ToList();
    }

    public IReadOnlyList<BpmCandidate> Candidates(AudioContent audio)
    {
        Load(audio); Stage("Comparing BPM candidates");
        var ac = Fft.Autocorrelate(envelope, Math.Min(envelope.Length / 2, 2001));
        var peaks = Enumerable.Range(100, Math.Max(0, Math.Min(1000, ac.Length - 1) - 100))
            .Where(i => ac[i] > 0 && ac[i] > ac[i - 1] && ac[i] >= ac[i + 1])
            .OrderByDescending(i => ac[i]).Take(8).ToArray();
        double best = peaks.Select(i => ac[i]).DefaultIfEmpty(1).Max();
        return peaks.Select(i => new BpmCandidate(60000.0 / i, ac[i] / best)).ToArray();
    }
    private int? DetectionStatus()
    {
        if (!hasDetectionStatus) { detectionStatus = BpmDetector.Detect(envelope).Status; hasDetectionStatus = true; }
        return detectionStatus;
    }
    public void ReleaseCache()
    {
        source = null; envelope = []; rise = null; heads = null; lag = null;
        hasDetectionStatus = false; detectionStatus = null; rangeHeads.Clear();
    }
    public void Dispose() { ReleaseCache(); beatModel?.Dispose(); beatModel = null; modelTried = false; }
    private BeatModel? beatModel;
    private bool modelTried;
    private BeatModel? Model()
    {
        if (!modelTried) { beatModel = BeatModel.TryLoad(); modelTried = true; }
        return beatModel;
    }
    /// <summary>Normal's red lines with the edge lag, after <see cref="RestorePreMerge"/> on multi-line answers.</summary>
    private List<TimingPoint> Restored(AudioContent audio, IReadOnlyList<TimingSection> lines, IReadOnlyList<TimingSection> unmerged,
        double lagMs, double[]? peaks = null)
    {
        var points = lines.Select(s => Shifted(s, 0)).ToArray();
        if (RestorePreMerge && points.Length >= 2 && unmerged.Count > 0 && Heads(audio) is { } h)
            points = PreMergeLines.Restore(BeatGrid.Sort(points), BeatGrid.Sort(unmerged.Select(s => Shifted(s, 0))), audio.DurationMs, h.Beat, BeatModelTiming.Beats(h.Beat));
        if ((RefineLocalSteps || RetrySlowSections || RefinePulseTransitions || FitGradualRamps || RefinePulseRuns ||
             RefineSteppedRamps || RefineVariableRamps)
            && peaks is not null && points.Length >= 2)
        {
            var input = points.Select(p => new TimingSection(p.Time, p.Bpm)).ToArray();
            var refined = RefineLocalSteps ? LocalSteps.Refine(input, envelope, peaks, audio.DurationMs, lagMs) : input;
            if (RetrySlowSections)
                refined = SectionRetry.Refine(refined, envelope, peaks, audio.DurationMs);
            if (RefinePulseTransitions)
                refined = PulseTransitions.Refine(refined, envelope, peaks, audio.DurationMs);
            if (FitGradualRamps)
                refined = BeatModelRamp.FitGradual(refined, peaks, audio.DurationMs);
            if (RefinePulseRuns)
                refined = PulseRuns.Refine(refined, envelope, peaks, audio.DurationMs);
            if (RefineSteppedRamps)
                refined = BeatModelRamp.FitSteps(refined, envelope, peaks, audio.DurationMs);
            if (RefineVariableRamps)
                refined = BeatModelRamp.FitVariable(refined, envelope, peaks, audio.DurationMs);
            if (!ReferenceEquals(input, refined))
                return refined.Select(s => Shifted(s, lagMs)).ToList();
        }
        return points.Select(p => p with { Time = p.Time + lagMs }).ToList();
    }

    // The selector's thresholds were tuned on red lines at osu! precision.
    private static IReadOnlyList<TimingSection> OsuSections(IReadOnlyList<TimingSection> s) =>
        s.Select(x => new TimingSection(OsuPrecision.Time(x.TimeMs), OsuPrecision.Bpm(x.Bpm))).ToList();

    /// <summary>Drift mode: one red line every <paramref name="beatsPerLine"/> tracked beats on a continuous grid.</summary>
    public MultiTimingDetection DetectDrift(AudioContent audio, int beatsPerLine)
    {
        Load(audio);
        Stage("Tracking drifting beats");
        var lines = DriftLines.Fit(envelope, beatsPerLine);
        if (lines.Count == 0) return new([], "cannot track beats");
        double lagMs = LagMs(audio);
        return new(lines.Select(s => Shifted(s, lagMs)).ToList(), Note: EdgeNote(lagMs));
    }

    /// <summary>
    /// Auto-time range: the multi-BPM analyzer on the range (<see cref="RangeTiming"/>), or one red line at the BPM box's
    /// BPM with its offset fitted on the range, or drift lines over the range.
    /// </summary>
    public MultiTimingDetection DetectRange(AudioContent audio, RangeRequest request)
    {
        Load(audio);
        int a = Math.Clamp((int)Math.Floor(request.StartMs), 0, envelope.Length);
        int b = Math.Clamp((int)Math.Ceiling(request.EndMs), a, envelope.Length);
        if (b - a < RangeTiming.MinimumMs) return new([], "the range is shorter than 4 s");
        double lagMs = LagMs(audio);
        if (request.Bpm is { } bpm)
        {
            var single = Analyzer.AnalyzeEnvelope(envelope[a..b], bpm);
            return single.Offset is { } offset ? new([new TimingPoint(ModelPhase(audio, bpm, a, b, offset + a)!.Value + lagMs, 60000 / bpm)])
                : new([], single.Error ?? "no beat found in the range");
        }
        IReadOnlyList<TimingSection> lines = request.DriftBeats > 0
            ? DriftLines.Fit(envelope[a..b], request.DriftBeats).Select(s => s with { TimeMs = s.TimeMs + a }).ToList()
            : request.BeatModel && Model() is { } model ? ModelRange(model, audio, a, b)
            : RangeTiming.Analyze(envelope, a, b);
        return lines.Count == 0 ? new([], "cannot determine timing in the range")
            : new(lines.Select(s => Shifted(s, lagMs)).ToList());
    }

    // The model runs on the range plus 10 s each side (its context), then keeps the red lines that start inside.
    private IReadOnlyList<TimingSection> ModelRange(BeatModel model, AudioContent audio, int a, int b)
    {
        int from = Math.Max(0, a - 10000), to = Math.Min((int)audio.DurationMs, b + 10000);
        int s0 = (int)((long)from * audio.Rate / 1000), s1 = (int)Math.Min(audio.Mono.Length, (long)to * audio.Rate / 1000);
        if (!rangeHeads.TryGetValue((from, to), out var activations))
        {
            activations = from == 0 && s1 == audio.Mono.Length ? Heads(audio)!.Value.Beat : model.Activations(audio.Mono[s0..s1], audio.Rate, CancellationToken, Progress).Beat;
            if (rangeHeads.Count >= 4) rangeHeads.Clear();
            rangeHeads[(from, to)] = activations;
        }
        var beats = BeatModelTiming.Beats(activations).Select(t => t + from).Where(t => t >= a && t < b).ToList();
        return BeatModelTiming.Lines(beats);
    }

    /// <summary>Check sections: Core <see cref="SectionCheck"/> on the current red lines, one mark per line or null.</summary>
    public IReadOnlyList<SectionMark?> CheckSections(AudioContent audio, IReadOnlyList<TimingPoint> reds)
    {
        Load(audio);
        // The check judges a grid against the onset peaks, so a line on the leading edge (Auto-time with the edge setting)
        // is judged 'lag' ms earlier; each line is judged in whichever convention its beats fit better, so a map from
        // elsewhere (or the user's own lines, with the setting off) is not marked for sitting on the other one. The
        // user's three recreate.ogg lines, which sit on the edge, were weak at 437 and 55 108 judged on the peaks alone.
        double lagMs = MeasuredLagMs(audio);
        var plain = SectionCheck.Check(envelope, reds.Select(p => new TimingSection(p.Time, p.Bpm)).ToList(), audio.DurationMs);
        var early = lagMs >= 1 ? SectionCheck.Check(envelope, reds.Select(p => new TimingSection(p.Time - lagMs, p.Bpm)).ToList(), audio.DurationMs) : plain;
        var onEdge = plain.Select((r, i) => lagMs >= 1 && early[i] is { } e && (r is null || e.Fit > r.Fit)).ToList();
        var reports = plain.Select((r, i) => onEdge[i] ? early[i] : r).ToList();
        return reports.Select((r, i) =>
        {
            double end = i + 1 < reds.Count ? reds[i + 1].Time : audio.DurationMs;
            double map = OctaveSelector.Ratio(envelope, reds[i].Bpm, reds[i].Time - (onEdge[i] ? lagMs : 0), end, OctaveSelector.HintMargin);
            double? mapRatio = map == 1 ? null : map;
            return r is { } x && (x.Weak || x.ShiftMs is not null || x.BestRatio is not null) || mapRatio is not null
                ? new SectionMark(i, r?.Weak ?? false, r?.ShiftMs, r?.BestRatio, mapRatio) : null;
        }).ToList();
    }

    /// <summary>An onset this far (ms) from where the line was placed counts half as much as one right under it.</summary>
    public const double SnapHalfWeightMs = 20;

    /// <summary>
    /// For each query, the osu! time of the onset peak within its window (envelope peak − 28.7 ms, the calibration the
    /// detectors use) with the most strength / (1 + (distance / <see cref="SnapHalfWeightMs"/>)²), parabolically
    /// interpolated; null when the window holds no peak. The distance weight keeps a stronger hit farther off from
    /// beating the accent the line was placed on (Yooh - RPG 178775: an unweighted search took a peak 58 ms away).
    /// On the official RPG ramps with simulated ear errors up to 30 ms, 20 ms gave 132 of 150 step BPMs, against 127
    /// for 1 − (distance / window)² and 126-127 for 10-15 ms.
    /// </summary>
    public IReadOnlyList<double?> FindOnsets(AudioContent audio, IReadOnlyList<OnsetQuery> queries)
    {
        Load(audio);
        var d = envelope;
        // Lines are on the leading edge (AlignToEdge): search around the onset peak that edge belongs to, answer on the edge.
        double lagMs = LagMs(audio);
        return queries.Select(q =>
        {
            double centre = q.TimeMs - lagMs + MultiBpmAnalyzer.PeakToOsuMs;
            int lo = Math.Max(1, (int)Math.Floor(centre - q.WindowMs)), hi = Math.Min(d.Length - 2, (int)Math.Ceiling(centre + q.WindowMs));
            int best = -1;
            double bestScore = 0;
            for (int j = lo; j <= hi; j++)
            {
                if (!(d[j] > 0 && d[j] >= d[j - 1] && d[j] >= d[j + 1])) continue;
                double x = (j - centre) / SnapHalfWeightMs, score = d[j] / (1 + x * x);
                if (score > bestScore) { best = j; bestScore = score; }
            }
            if (best < 0) return (double?)null;
            double den = (d[best] - d[best + 1]) + (d[best] - d[best - 1]);
            double at = den > 0 ? best + 0.5 * (d[best + 1] - d[best - 1]) / den : best;
            return at - MultiBpmAnalyzer.PeakToOsuMs + lagMs;
        }).ToList();
    }
}
