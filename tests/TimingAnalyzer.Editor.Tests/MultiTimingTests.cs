using TimingAnalyzer.Editor;

namespace TimingAnalyzer.Editor.Tests;

/// <summary>M3: the editor side of multi-BPM auto-timing, with a fake detector (no audio decoding, no Core).</summary>
public class MultiTimingTests
{
    private sealed class FakeMultiDetector
    {
        public int Calls { get; private set; }
        public Func<MultiTimingDetection> Result { get; set; } = () => new([new TimingPoint(351, 60000 / 160.0)]);
        public Task<MultiTimingDetection> Detect(AudioContent audio)
        {
            Calls++;
            return Task.FromResult(Result());
        }
    }

    private static async Task<EditorViewModel> Loaded(params TimingPoint[] reds)
    {
        string path = Path.GetTempFileName();
        var vm = new EditorViewModel(_ => Task.FromResult(AudioContent.Create(new double[20000], 1000)), _ => new ViewModelTests.FakePlayback());
        await vm.LoadAsync(path);
        if (reds.Length > 0) vm.Edits.Replace(reds);
        return vm;
    }

    private static MultiTimingDetection Mambo() => new([
        new TimingPoint(726, 60000 / 159.997),
        new TimingPoint(102274, 60000 / 135.0),
        new TimingPoint(140445, 60000 / 140.0),
    ]);

    [Fact]
    public void KickScoresUseHalfBeatsAndKeepTheOriginalSingleTempoAvailable()
    {
        var steady = new MultiTimingDetection([new TimingPoint(0, 500)]);
        var match = GridAgreement.KickMatch([0, 250, 510, 761], steady.Sections);
        Assert.Equal(0.75, match);
        var original = new ModeCandidate(ModeCandidate.Steady, steady, 0.45, AttackAgreement: match, KickHits: true);
        Assert.Contains("kick hits 75 %", original.ToString());
        var normal = new ModeCandidate(EditorViewModel.NormalMode, Mambo(), 0.8);
        Assert.Equal([normal, original], ModeCandidate.ForPreview([original, normal], 80000));
    }

    [Fact]
    public async Task ProposesEverySectionAndAppliesThemInOneUndoStep()
    {
        var vm = await Loaded(new TimingPoint(0, 500));
        var detector = new FakeMultiDetector { Result = Mambo };
        var before = vm.Edits.RedLines.ToArray();

        await vm.AnalyzeMultiAsync(detector.Detect);
        Assert.Equal(1, detector.Calls);
        // Nothing changes until the proposal is applied.
        Assert.Equal(before, vm.Edits.RedLines);
        Assert.Equal(3, vm.MultiProposal!.Sections.Count);
        Assert.Equal(3, vm.ProposalSections.Count);
        Assert.Contains("135", vm.ProposalDescription);

        vm.ApplyMultiProposal(false);
        Assert.Equal(before, vm.Edits.RedLines);

        vm.ApplyMultiProposal(true);
        var after = vm.Edits.RedLines;
        Assert.Equal(3, after.Count);
        Assert.Equal(726, after[0].Time);
        Assert.Equal(102274, after[1].Time);
        Assert.Equal(160, 60000 / after[0].BeatLength, 2);
        Assert.Equal(135, 60000 / after[1].BeatLength, 2);

        // One undo step restores all of them at once.
        vm.Undo();
        Assert.Equal(before, vm.Edits.RedLines);
    }

    [Fact]
    public async Task AppliedSectionsAreAtOsuPrecision()
    {
        var vm = await Loaded();
        await vm.AnalyzeMultiAsync(_ => Task.FromResult(new MultiTimingDetection([
            new TimingPoint(726.47, 60000 / 159.9968637393969),
            new TimingPoint(102274.2, 60000 / 134.99991),
        ])));
        vm.ApplyMultiProposal(true);
        var reds = vm.Edits.RedLines;
        Assert.All(reds, p => Assert.Equal(p.Time, Math.Round(p.Time)));
        Assert.Equal(726, reds[0].Time);
        Assert.Equal(159.997, 60000 / reds[0].BeatLength, 3);
        Assert.Equal(135, 60000 / reds[1].BeatLength, 3);
    }

    [Fact]
    public async Task GreenLinesSurviveApply()
    {
        string path = Path.GetTempFileName();
        var vm = new EditorViewModel(_ => Task.FromResult(AudioContent.Create(new double[20000], 1000)), _ => new ViewModelTests.FakePlayback());
        await vm.LoadAsync(path);
        vm.Edits.Replace([new TimingPoint(0, 500)]);
        await vm.AnalyzeMultiAsync(new FakeMultiDetector { Result = Mambo }.Detect);
        vm.ApplyMultiProposal(true);
        // Apply only ever touches red lines; the edit buffer holds nothing else.
        Assert.All(vm.Edits.RedLines, p => Assert.True(p.Uninherited));
        Assert.Equal(3, vm.Edits.RedLines.Count);
    }

    [Fact]
    public async Task TheBpmBoxStillForcesOneBpm()
    {
        var vm = await Loaded(new TimingPoint(0, 500));
        vm.LockedBpmText = "160";
        var detector = new FakeMultiDetector { Result = Mambo };
        await vm.AnalyzeMultiAsync(detector.Detect);
        Assert.Equal(0, detector.Calls);
        Assert.Null(vm.MultiProposal);
        Assert.Contains("BPM box", vm.Status);
    }

    [Fact]
    public async Task ADetectorErrorIsReportedAndChangesNothing()
    {
        var vm = await Loaded(new TimingPoint(0, 500));
        var before = vm.Edits.RedLines.ToArray();
        await vm.AnalyzeMultiAsync(_ => Task.FromResult(new MultiTimingDetection([], "cannot determine timing")));
        Assert.Null(vm.MultiProposal);
        Assert.Contains("cannot determine timing", vm.Status);
        Assert.Equal(before, vm.Edits.RedLines);

        await vm.AnalyzeMultiAsync(_ => Task.FromResult(new MultiTimingDetection([])));
        Assert.Null(vm.MultiProposal);
        Assert.Contains("No timing detected", vm.Status);
        Assert.Equal(before, vm.Edits.RedLines);
    }

    [Fact]
    public async Task TheTwoProposalKindsAreMutuallyExclusive()
    {
        var vm = await Loaded(new TimingPoint(0, 500));
        await vm.AnalyzeMultiAsync(new FakeMultiDetector { Result = Mambo }.Detect);
        Assert.NotNull(vm.MultiProposal);

        // A single-line auto-time replaces the pending multi proposal, so Apply cannot use a stale one.
        await vm.AnalyzeAsync(_ => Task.FromResult(new TimingDetection(180, 123, null, 0, null)));
        Assert.Null(vm.MultiProposal);
        Assert.Empty(vm.ProposalSections);
        Assert.NotNull(vm.Proposal);

        vm.ApplyMultiProposal(true);
        Assert.Equal(new TimingPoint(0, 500), Assert.Single(vm.Edits.RedLines));
    }

    [Fact]
    public async Task DriftModePassesTheChosenBeatsAndAppliesLikeMultiBpm()
    {
        var vm = await Loaded(new TimingPoint(0, 500));
        Assert.Equal(0, vm.DriftBeatsPerLine); // Normal mode
        vm.SelectedAutoMode = "Drift 8 beats";
        vm.SelectedAutoMode = "Drift 7 beats"; // not a choice: ignored
        int asked = 0;
        await vm.AnalyzeDriftAsync((_, beats) =>
        {
            asked = beats;
            return Task.FromResult(new MultiTimingDetection([new TimingPoint(103, 60000 / 117.1), new TimingPoint(4203.4, 60000 / 117.2349)]));
        });
        Assert.Equal(8, asked);
        Assert.Contains("every 8 beats", vm.Status);
        Assert.Equal(new TimingPoint(0, 500), Assert.Single(vm.Edits.RedLines));
        vm.ApplyMultiProposal(true);
        Assert.Equal([103, 4203], vm.Edits.RedLines.Select(p => p.Time));
        Assert.Equal(117.235, 60000 / vm.Edits.RedLines[1].BeatLength, 3);
        vm.Undo();
        Assert.Equal(new TimingPoint(0, 500), Assert.Single(vm.Edits.RedLines));
        // The BPM box forces one BPM here too.
        vm.LockedBpmText = "117";
        asked = 0;
        await vm.AnalyzeDriftAsync((_, beats) => { asked = beats; return Task.FromResult(new MultiTimingDetection([])); });
        Assert.Equal(0, asked);
    }

    [Fact]
    public async Task DriftOnEveryBeatAsksForOneBeatAndSummarisesHundredsOfLines()
    {
        var vm = await Loaded(new TimingPoint(0, 500));
        vm.SelectedAutoMode = "Drift 1 beat";
        Assert.Equal(1, vm.DriftBeatsPerLine);
        int asked = 0;
        var lines = Enumerable.Range(0, 574).Select(k => new TimingPoint(391 + 512.0 * k + (k % 2 == 0 ? 0 : -3), k % 2 == 0 ? 509 : 515)).ToList();
        await vm.AnalyzeDriftAsync((_, beats) => { asked = beats; return Task.FromResult(new MultiTimingDetection(lines)); });
        Assert.Equal(1, asked);
        Assert.Contains("on every beat", vm.Status);
        Assert.Contains("574 sections: 116.505-117.878 BPM from 391 to", vm.ProposalDescription);
        Assert.True(vm.ProposalDescription.Length < 300, vm.ProposalDescription);
        Assert.Equal(574, vm.ProposalSections.Count);
        vm.ApplyMultiProposal(true);
        Assert.Equal(574, vm.Edits.RedLines.Count);
    }

    [Fact]
    public async Task AutoPreviewsNormalBeforeAHigherScoringBackup()
    {
        var vm = await Loaded(new TimingPoint(0, 500));
        Assert.Equal(EditorViewModel.CompareMode, vm.SelectedAutoMode); // the default
        var calls = new List<string>();
        Task<TimingDetection> Single(AudioContent a, TimingRequest r) { calls.Add("single"); return Task.FromResult(new TimingDetection(160, 352, null, 0, null)); }
        Task<MultiTimingDetection> Multi(AudioContent a) { calls.Add("multi"); return Task.FromResult(new MultiTimingDetection([new TimingPoint(351, 375)])); }
        Task<MultiTimingDetection> Drift(AudioContent a, int beats) { calls.Add("drift " + beats); return Task.FromResult(new MultiTimingDetection([])); }
        var normal = new ModeCandidate(EditorViewModel.NormalMode, new MultiTimingDetection([new TimingPoint(351, 60000 / 159.997)], null, 3), 0.80);
        var drift = new ModeCandidate("Drift 4 beats", new MultiTimingDetection([new TimingPoint(401, 375), new TimingPoint(1901, 376), new TimingPoint(3405, 377)]), 0.91);
        Task<IReadOnlyList<ModeCandidate>> Compare(AudioContent a) { calls.Add("compare"); return Task.FromResult<IReadOnlyList<ModeCandidate>>([drift, normal]); }

        // The previous settings value still selects the automatic workflow.
        vm.SelectedAutoMode = EditorViewModel.NormalMode;
        vm.SelectedAutoMode = "Compare all";
        Assert.True(vm.CompareSelected);
        await vm.AutoTimeAsync(Single, Multi, Drift, null, Compare);
        Assert.Equal(["compare"], calls);
        Assert.Equal([normal, drift], vm.ModeCandidates);
        Assert.Same(normal, vm.SelectedModeCandidate);
        Assert.Contains("Normal · 2 sets", vm.Status);
        Assert.Contains("Smooth has a higher model match (91 %)", vm.Status);
        Assert.Equal("Smooth · 3 lines · model match 91 %", drift.ToString());
        Assert.True(vm.HasSingleProposal);
        vm.SelectedModeCandidate = drift;
        Assert.Equal(3, vm.MultiProposal!.Sections.Count);
        Assert.Equal(new TimingPoint(0, 500), Assert.Single(vm.Edits.RedLines));
        vm.SelectedModeCandidate = normal;
        Assert.True(vm.HasSingleProposal);
        Assert.Equal("351", vm.ProposalOffsetText);
        vm.SelectedModeCandidate = drift;
        vm.ApplyMultiProposal(true);
        Assert.Equal([401, 1901, 3405], vm.Edits.RedLines.Select(p => p.Time));

        // Any other Auto-time clears the list; Normal mode runs Normal alone (the fast path), and Compare all without a
        // comparer falls back to it.
        vm.SelectedAutoMode = EditorViewModel.NormalMode;
        await vm.AutoTimeAsync(Single, Multi, Drift, null, Compare);
        Assert.Equal(["compare", "multi"], calls);
        Assert.Empty(vm.ModeCandidates);
        Assert.Null(vm.SelectedModeCandidate);
        vm.SelectedAutoMode = EditorViewModel.CompareMode;
        await vm.AutoTimeAsync(Single, Multi, Drift);
        Assert.Equal(["compare", "multi", "multi"], calls);
    }

    [Fact]
    public async Task NormalWinsEvenWithNoScoreAndFallbackUsesUnroundedScores()
    {
        var vm = await Loaded(new TimingPoint(0, 500));
        var normal = new ModeCandidate(EditorViewModel.NormalMode, new MultiTimingDetection([new TimingPoint(0, 500)]), 0.901);
        var model = new ModeCandidate(EditorViewModel.BeatModelMode, Mambo(), 0.904);
        await vm.CompareModesAsync(_ => Task.FromResult<IReadOnlyList<ModeCandidate>>([normal, model]));
        Assert.Same(normal, vm.SelectedModeCandidate);
        var backup = normal with { Mode = ModeCandidate.Flexible };
        await vm.CompareModesAsync(_ => Task.FromResult<IReadOnlyList<ModeCandidate>>([backup, model]));
        Assert.Same(model, vm.SelectedModeCandidate);
        Assert.Equal(MultiTimingProposal.FromDetection(model.Detection).Sections, vm.MultiProposal!.Sections);

        await vm.CompareModesAsync(_ => Task.FromResult<IReadOnlyList<ModeCandidate>>([model with { Agreement = normal.Agreement }, normal]));
        Assert.Same(normal, vm.SelectedModeCandidate);

        var unknown = normal with { Agreement = null };
        await vm.CompareModesAsync(_ => Task.FromResult<IReadOnlyList<ModeCandidate>>([model with { Agreement = null }, unknown]));
        Assert.Same(unknown, vm.SelectedModeCandidate);
        Assert.True(vm.HasSingleProposal);
    }

    [Fact]
    public async Task BackupHintUsesTheDisplayedBeatScoreAndKeepsNormalFirst()
    {
        var vm = await Loaded(new TimingPoint(0, 500));
        var normal = new ModeCandidate("Normal", new([new(0, 500)]), 0.80, BeatAlignment: 0.85, ExactGridMatch: 0.70);
        var backup = new ModeCandidate("Flexible", new([new(60, 500)]), 0.82, BeatAlignment: 0.83, ExactGridMatch: 0.78);
        await vm.CompareModesAsync(_ => Task.FromResult<IReadOnlyList<ModeCandidate>>([backup, normal]));
        Assert.Same(normal, vm.SelectedModeCandidate);
        Assert.DoesNotContain("Flexible", vm.Status);
        backup = backup with { BeatAlignment = 0.92 };
        await vm.CompareModesAsync(_ => Task.FromResult<IReadOnlyList<ModeCandidate>>([backup, normal]));
        Assert.Same(normal, vm.SelectedModeCandidate);
        Assert.Contains("Flexible has better beat alignment (92 %)", vm.Status);
    }

    [Fact]
    public async Task LiveDrumsSuggestTheMorePreciseGridWithoutApplyingIt()
    {
        var vm = await Loaded(new TimingPoint(0, 500));
        var normal = new ModeCandidate("Normal", new([new(0, 500)], LiveDrums: new(5, 75)), 0.44, AttackAgreement: 0.26);
        var live = new ModeCandidate("Drift 1 beat", new([new(41, 500), new(541, 501)]), 0.95, AttackAgreement: 0.95);
        await vm.CompareModesAsync(_ => Task.FromResult<IReadOnlyList<ModeCandidate>>([normal, live]));
        Assert.Same(normal, vm.SelectedModeCandidate);
        Assert.Contains("Try Live for played drums (95 % hits)", vm.Status);
        vm.SelectedModeCandidate = live;
        Assert.DoesNotContain("Try Live", vm.Status);
        Assert.Equal(new TimingPoint(0, 500), Assert.Single(vm.Edits.RedLines));
    }

    [Fact]
    public void BackupsDependOnBeatPlacementSupportAndOffset()
    {
        ModeCandidate Row(string name, double offset, double score, double? changes = null) =>
            new(name, new MultiTimingDetection([new TimingPoint(offset, 500)]), score, changes);

        var normal = Row("Normal", 0, 0.9);
        var same = Row("Beat model", 5, 0.95);
        var live = Row("Drift 1 beat", 100, 0.3);
        var smooth = Row("Drift 4 beats", 80, 0.85);
        var flexible = Row(ModeCandidate.Flexible, 40, 0.4, 0.8);
        Assert.Equal([normal], ModeCandidate.ForPreview([same, live, normal], 20000));
        var selected = ModeCandidate.ForPreview(
            [same, live, normal, flexible, Row("Drift 8 beats", 120, 0.7), smooth], 20000);
        Assert.Equal([normal, smooth, flexible], selected);
        Assert.Equal("Pulse", same.Name);
        Assert.Equal("Live", live.Name);
        var original = Row("Before shift", -16, 0.9);
        var five = ModeCandidate.ForPreview([normal, original, smooth, Row("Drift 1 beat", 100, 0.8),
            Row("Beat model", 150, 0.7), flexible], 20000);
        Assert.Equal(5, five.Count);
        Assert.Same(original, five[1]);
        Assert.Empty(ModeCandidate.ForPreview([], 20000));
    }

    [Fact]
    public async Task SwitchingBackupsDropsATypedBpmAndKeepsLiveBarLines()
    {
        var vm = await Loaded(new TimingPoint(0, 500));
        Task<TimingDetection> Single(AudioContent a, TimingRequest r) => Task.FromResult(new TimingDetection(120, 0, null, 0, null));
        Task<MultiTimingDetection> Multi(AudioContent a) => Task.FromResult(new MultiTimingDetection([]));
        Task<MultiTimingDetection> Drift(AudioContent a, int beats) => Task.FromResult(new MultiTimingDetection([]));
        var normal = new ModeCandidate(EditorViewModel.NormalMode, new MultiTimingDetection([new TimingPoint(0, 500)]), 0.9);
        var drift = new ModeCandidate("Drift 4 beats", new MultiTimingDetection([new TimingPoint(0, 500), new TimingPoint(2000, 499)]), 0.8);
        var calls = new List<IReadOnlyList<ModeCandidate>> { new[] { normal, drift } };

        // Codex review of E62, finding 3: a BPM typed into Normal's proposal must not stay behind as a hidden lock.
        await vm.AutoTimeAsync(Single, Multi, Drift, null, _ => Task.FromResult(calls[^1]));
        vm.AnalysisBpmText = "130";
        vm.SelectedModeCandidate = drift;
        vm.SelectedModeCandidate = normal;
        Assert.Equal("120", vm.AnalysisBpmText);
        Assert.Equal("", vm.LockedBpmText);

        // Finding 4: when Normal found nothing, the row shown first is shown as choosing it would show it (Drift 1's bars).
        var drift1 = new ModeCandidate("Drift 1 beat", new MultiTimingDetection([new TimingPoint(0, 500), new TimingPoint(500, 501), new TimingPoint(1001, 502)]), 0.9);
        calls.Add([drift1, drift]);
        await vm.AutoTimeAsync(Single, Multi, Drift, null, _ => Task.FromResult(calls[^1]));
        Assert.Same(drift1, vm.SelectedModeCandidate);
        var first = vm.MultiProposal!.Sections;
        vm.SelectedModeCandidate = drift;
        vm.SelectedModeCandidate = drift1;
        Assert.Equal(first, vm.MultiProposal!.Sections);
        Assert.Contains(first, p => p.OmitsFirstBarline);
    }

    [Fact]
    public async Task OneAutoTimeButtonPicksThePathFromTheBpmBoxAndTheMode()
    {
        var vm = await Loaded(new TimingPoint(0, 500));
        var calls = new List<string>();
        Task<TimingDetection> Single(AudioContent a, TimingRequest r) { calls.Add("single " + r.Bpm); return Task.FromResult(new TimingDetection(160, 352, null, 0, null)); }
        MultiTimingDetection result = new([new TimingPoint(351, 60000 / 159.997)], null, 3);
        Task<MultiTimingDetection> Multi(AudioContent a) { calls.Add("multi"); return Task.FromResult(result); }
        Task<MultiTimingDetection> Drift(AudioContent a, int beats) { calls.Add("drift " + beats); return Task.FromResult(new MultiTimingDetection([new TimingPoint(351, 375), new TimingPoint(5000, 380)])); }

        // Normal, one tempo: the line comes as the one-line proposal with its offset editable, as Auto-time song gave.
        await vm.AutoTimeAsync(Single, Multi, Drift);
        Assert.Equal(["multi"], calls);
        Assert.True(vm.HasSingleProposal);
        Assert.Null(vm.MultiProposal);
        Assert.Equal("351", vm.ProposalOffsetText);
        Assert.StartsWith("Exact BPM: 159.997; osu! offset: 351 ms; detector status: 3", vm.Status, StringComparison.Ordinal);
        vm.ProposalOffsetText = "360";
        vm.ApplyProposal(true);
        Assert.Equal(new TimingPoint(360, 60000 / 159.997), Assert.Single(vm.Edits.RedLines));

        // Normal, several tempos: a list; played drums add the drift hint.
        result = new([new TimingPoint(351, 375), new TimingPoint(40000, 400)], null, 0, new LiveDrumHint(4.87, 125));
        await vm.AutoTimeAsync(Single, Multi, Drift);
        Assert.False(vm.HasSingleProposal);
        Assert.Equal(2, vm.MultiProposal!.Sections.Count);
        Assert.Contains("4.9 ms from beat to beat (125 beats measured)", vm.Status);
        Assert.Contains("Live", vm.Status);

        // A drift mode runs drift; a BPM in the box runs the locked one-line path whatever the mode.
        vm.SelectedAutoMode = "Drift 4 beats";
        await vm.AutoTimeAsync(Single, Multi, Drift);
        vm.LockedBpmText = "160";
        await vm.AutoTimeAsync(Single, Multi, Drift);
        Assert.Equal("Locked BPM", vm.AnalysisBpmLabel);
        Assert.Contains("Clear the BPM box", vm.Status);
        Assert.Equal(["multi", "multi", "drift 4", "single 160"], calls);
        Assert.StartsWith("Locked BPM: 160", vm.Status, StringComparison.Ordinal);

        // Beat model mode: the model's red lines for the whole song, as a list (never the one-line proposal), and it
        // says so; the BPM box still wins; without a model the mode explains itself instead of failing.
        vm.LockedBpmText = "";
        Assert.Equal("BPM", vm.AnalysisBpmLabel);
        vm.SelectedAutoMode = EditorViewModel.BeatModelMode;
        Assert.Equal(0, vm.DriftBeatsPerLine);
        Task<MultiTimingDetection> Model(AudioContent a)
        {
            calls.Add("model");
            return Task.FromResult(new MultiTimingDetection([new TimingPoint(351, 60000 / 150.0)], BeatModelUsed: true));
        }
        await vm.AutoTimeAsync(Single, Multi, Drift, Model);
        Assert.Equal("model", calls[^1]);
        Assert.False(vm.HasSingleProposal);
        Assert.Single(vm.MultiProposal!.Sections);
        Assert.Contains("Beat model mode: the model's red lines for the whole song", vm.Status);
        await vm.AutoTimeAsync(Single, Multi, Drift);
        Assert.Equal("The beat model is not available in this build; choose Normal.", vm.Status);
    }

    [Fact]
    public void DuplicateAndUnsortedSectionsAreNormalized()
    {
        var proposal = MultiTimingProposal.FromDetection(new MultiTimingDetection([
            new TimingPoint(5000, 60000 / 140.0),
            new TimingPoint(726, 60000 / 160.0),
            new TimingPoint(5000.4, 60000 / 150.0),
        ]));
        Assert.Equal(2, proposal.Sections.Count);
        Assert.Equal(726, proposal.Sections[0].Time);
        Assert.Equal(5000, proposal.Sections[1].Time);
    }
}
