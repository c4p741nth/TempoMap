using System.Globalization;
using TimingAnalyzer.App;
using TimingAnalyzer.Audio;
using TimingAnalyzer.Editor;

namespace TimingAnalyzer.Eval;

/// <summary>Run the editor's Normal and Compare all paths against local, hand-timed projects.</summary>
internal static class ProjectRegression
{
    public static int Run(string list)
    {
        int count = 0, failed = 0;
        foreach (string line in File.ReadLines(list).Where(s => s.Length > 0 && !s.StartsWith('#')))
        {
            string[] row = line.Split('\t');
            if (row.Length != 4)
                throw new InvalidDataException("Expected minimum Normal F10, minimum preview F10, baseline Normal F10 and a project path.");
            double normalFloor = Metric(row[0]), previewFloor = Metric(row[1]), baseline = Metric(row[2]);
            var project = EditorProject.Load(row[3]);
            var reference = BeatGrid.Sort(project.Timing.Points.Where(p => p.Uninherited));
            var decoded = AudioDecoder.Read(project.AudioPath ?? throw new InvalidDataException("Missing audio path."));
            var audio = AudioContent.Create(decoded.Mono, (int)decoded.Rate);
            using var core = new CoreTiming();
            if (!core.AllowHalfDoubleTempo || !core.RefinePulseRuns || !core.RefineSteppedRamps || !core.RefineVariableRamps ||
                !core.RefinePulseTransitions || !core.PenalizeMissedRuns || !core.FitLongSteps || !core.FitGradualRamps ||
                !core.VerifyAttackOffset || !core.TrackRepeatedDrums || !core.RecoverTempoBreaks)
                throw new InvalidOperationException("Expected the pulse, offset and ranking checks to be enabled.");
            var modes = core.CompareModes(audio, EditorViewModel.DriftBeatChoices);
            var normal = modes.Single(m => m.Mode == EditorViewModel.NormalMode);
            var sets = ModeCandidate.ForPreview(modes, audio.DurationMs);
            var preview = sets.First();
            if (!core.AlignToEdge || preview != normal || preview.WaveformEdge != true || sets.Count < 2 ||
                sets[1].Mode != ModeCandidate.OtherEdge || sets[1].WaveformEdge != false)
                throw new InvalidOperationException("Expected Normal with edge on followed by edge off.");
            core.AlignToEdge = false;
            var withoutEdge = core.DetectMulti(audio);
            core.AlignToEdge = true;
            if (!sets[1].Detection.Sections.SequenceEqual(withoutEdge.Sections))
                throw new InvalidOperationException("The second preview must match an independent edge-off analysis.");
            double Score(ModeCandidate mode) => GridAgreement.Score(reference,
                MultiTimingProposal.FromDetection(mode.Detection).Sections, audio.DurationMs).F10;
            double normalF10 = Score(normal), previewF10 = Score(preview);

            if (modes.Any(m => m.Agreement.HasValue && (m.BeatAlignment is null || m.ExactGridMatch is null ||
                m.BeatAlignment < m.ExactGridMatch)))
                throw new InvalidOperationException("Expected separate beat and grid scores.");
            core.AllowHalfDoubleTempo = false;
            core.RefineSteppedRamps = false;
            core.RefineVariableRamps = false;
            core.RefinePulseRuns = false;
            core.FitGradualRamps = false;
            core.TrackRepeatedDrums = false;
            core.RecoverTempoBreaks = false;
            core.VerifyAttackOffset = false;
            core.FitLongSteps = false;
            core.RefinePulseTransitions = false;
            core.PenalizeMissedRuns = false;
            var off = core.CompareModes(audio, EditorViewModel.DriftBeatChoices);
            double before = Score(off.Single(m => m.Mode == EditorViewModel.NormalMode));
            bool unadjusted = off.All(m => m.BeatAlignment is null && m.ExactGridMatch is null) &&
                off.Where(m => m.Mode != EditorViewModel.BeatModelMode).All(m =>
                    m.Agreement == core.ModelAgreement(audio, MultiTimingProposal.FromDetection(m.Detection).Sections));
            bool ok = normalF10 >= normalFloor && previewF10 >= previewFloor &&
                Math.Abs(before - baseline) <= 0.00005 && unadjusted;
            Console.WriteLine(FormattableString.Invariant(
                $"{(ok ? "PASS" : "FAIL")}\t{normalF10:F6}\t{previewF10:F6}\t{preview.Mode}\t{before:F6}\t{unadjusted}\t{Path.GetFileName(row[3])}"));
            if (!ok)
                failed++;
            count++;
        }
        return count > 0 && failed == 0 ? 0 : 1;
    }

    private static double Metric(string field) =>
        double.TryParse(field, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && value is >= 0 and <= 1
            ? value : throw new InvalidDataException("Expected an F10 value from 0 to 1.");
}
