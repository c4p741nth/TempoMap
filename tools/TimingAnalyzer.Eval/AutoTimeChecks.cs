using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TimingAnalyzer.App;
using TimingAnalyzer.Audio;
using TimingAnalyzer.Core;
using TimingAnalyzer.Editor;

namespace TimingAnalyzer.Eval;

/// <summary>
/// The measurements behind docs/PHASE1-STATUS.md E43 and E44 (Auto-time on the waveform's edge and on a bar line, the beat
/// head's phase, halving a high tempo), each run over the songs of one or more evaluation lists:
/// <c>timing-eval edge-lag</c>, <c>phase</c>, <c>bar-start</c>, <c>octave-beat</c>, <c>normal-variants</c>. The ones that
/// use the beat model need Models/beatnet.onnx beside the exe (the build copies it) and cache its two heads under
/// <c>.eval-cache/heads</c>.
/// </summary>
public static class AutoTimeChecks
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static string F(FormattableString text) => text.ToString(Inv);

    private static List<EvalSong> Songs(IEnumerable<string> lists)
    {
        var seen = new HashSet<string>();
        var songs = new List<EvalSong>();
        foreach (string list in lists)
            foreach (var song in SongSelection.Read(list))
                if (File.Exists(song.Audio) && File.Exists(song.Reference) && seen.Add(song.Audio)) songs.Add(song);
        return songs;
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? double.NaN : sorted[sorted.Count / 2];
    }

    private static double Wrap(double x, double period) => x - period * Math.Round(x / period);

    private static TimingPoint[] Reds(EvalSong song) => BeatGrid.Sort(OsuFile.Load(song.Reference).RedLines.Where(r => r.BeatLength is > 150 and < 2000));

    /// <summary>The beat model's heads for a song, from the cache or from the model (one session; guarded by a lock).</summary>
    private sealed class Heads(string cacheDir)
    {
        private readonly object gate = new();
        private BeatModel? model;
        private bool tried;

        public (float[] Beat, float[] Down)? Get(string audio)
        {
            string file = Path.Combine(cacheDir, "heads", EnvelopeCache.Key(audio) + ".heads");
            if (File.Exists(file))
            {
                using var reader = new BinaryReader(File.OpenRead(file));
                int n = reader.ReadInt32();
                var beat = new float[n]; var down = new float[n];
                for (int i = 0; i < n; i++) beat[i] = reader.ReadSingle();
                for (int i = 0; i < n; i++) down[i] = reader.ReadSingle();
                return (beat, down);
            }
            lock (gate)
            {
                if (!tried) { model = BeatModel.TryLoad(); tried = true; }
                if (model is null) return null;
                var decoded = AudioDecoder.Read(audio);
                var (b, d) = model.Activations(decoded.Mono, decoded.Rate);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                using (var writer = new BinaryWriter(File.Create(file + ".tmp")))
                {
                    writer.Write(b.Length);
                    foreach (float v in b) writer.Write(v);
                    foreach (float v in d) writer.Write(v);
                }
                File.Move(file + ".tmp", file, overwrite: true);
                return (b, d);
            }
        }
    }

    /// <summary>
    /// timing-eval edge-lag: per song, how much later than the onset peak's convention the leading edge sits
    /// (<see cref="EdgeAlign.SongLag"/> and the same measure on the reference map's own grid), and where the map's
    /// lines sit against the peak and against the edge.
    /// </summary>
    public static int EdgeLag(IEnumerable<string> lists, string cacheDir)
    {
        var rows = new ConcurrentBag<(string Name, double Song, double Grid, double PeakToLine, double EdgeToLine)>();
        Parallel.ForEach(Songs(lists), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, song =>
        {
            try
            {
                var (envelope, duration) = EnvelopeCache.Get(song.Audio, cacheDir);
                var decoded = AudioDecoder.Read(song.Audio);
                var rise = EdgeAlign.LogRise(decoded.Mono, decoded.Rate);
                var reds = Reds(song);
                var edges = new List<double>(); var peaks = new List<double>(); var lines = new List<double>();
                for (int i = 0; i < reds.Length; i++)
                {
                    double a = reds[i].Time + 1500, b = i + 1 < reds.Length ? reds[i + 1].Time : duration, length = reds[i].BeatLength;
                    if (b - a < 8000) continue;
                    var beats = new List<(double Beat, double Peak, double Edge, double Strength)>();
                    // The map's own beats: the first one 1.5 s into the section, then every beat.
                    for (double t = reds[i].Time + Math.Ceiling(1500 / length) * length; t < b - length; t += length)
                    {
                        int lo = (int)Math.Round(t + MultiBpmAnalyzer.PeakToOsuMs - 40), hi = (int)Math.Round(t + MultiBpmAnalyzer.PeakToOsuMs + 40);
                        if (lo < 2 || hi >= envelope.Length - 2) continue;
                        int best = -1; double strength = 0;
                        for (int j = lo; j <= hi; j++) if (envelope[j] > strength && envelope[j] >= envelope[j - 1] && envelope[j] >= envelope[j + 1]) { strength = envelope[j]; best = j; }
                        if (best < 0) continue;
                        double peak = best - MultiBpmAnalyzer.PeakToOsuMs;
                        int el = (int)Math.Round(peak - 30), eh = (int)Math.Round(peak + 50);
                        if (el < 4 || eh >= rise.Length) continue;
                        int top = el;
                        for (int j = el; j <= eh; j++) if (rise[j] > rise[top]) top = j;
                        beats.Add((t, peak, top - 2.0, strength));
                    }
                    if (beats.Count < 12) continue;
                    double median = Median(beats.Select(x => x.Strength));
                    var strong = beats.Where(x => x.Strength >= median).ToList();
                    // Only sections whose grid sits on the hits.
                    if (strong.Count < 12 || Math.Abs(Median(strong.Select(x => x.Peak - x.Beat))) > 25) continue;
                    edges.Add(Median(strong.Select(x => x.Edge - x.Peak)));
                    peaks.Add(Median(strong.Select(x => x.Peak - x.Beat)));
                    lines.Add(Median(strong.Select(x => x.Edge - x.Beat)));
                }
                if (edges.Count == 0) return;
                double songLag = EdgeAlign.SongLag(envelope, rise) ?? double.NaN;
                rows.Add((song.Name, songLag, Median(edges), Median(peaks), Median(lines)));
            }
            catch (Exception ex) when (ex is IOException or FormatException or ArgumentException) { }
        });
        foreach (var r in rows.OrderBy(r => r.Grid))
            Console.WriteLine(F($"song lag {r.Song,5:0.0}  grid lag {r.Grid,5:0.0}  peak - line {r.PeakToLine,6:0.0}  edge - line {r.EdgeToLine,6:0.0}  {r.Name}"));
        if (rows.IsEmpty) return 1;
        var grid = rows.Select(r => r.Grid).Order().ToList();
        Console.WriteLine(F($"{rows.Count} songs: edge - peak median {Median(grid):0.0} ms (quartiles {grid[grid.Count / 4]:0.0} / {grid[grid.Count * 3 / 4]:0.0}, min {grid[0]:0.0}, max {grid[^1]:0.0}); ") +
            F($"SongLag differs from the grid measure by {rows.Where(r => !double.IsNaN(r.Song)).Average(r => Math.Abs(r.Song - r.Grid)):0.0} ms on average (a constant {Median(grid):0.0}: {rows.Average(r => Math.Abs(r.Grid - Median(grid))):0.0}); ") +
            F($"the maps' lines sit {-Median(rows.Select(r => r.PeakToLine)):0.0} ms after the onset peak and {Median(rows.Select(r => r.EdgeToLine)):0.0} ms before the edge"));
        return 0;
    }

    /// <summary>
    /// timing-eval phase: each section of 16+ beats of the reference maps, with the map's BPM given: the phase from the
    /// original's fold of the onset function and from the beat head folded at the same period, against the map's grid.
    /// </summary>
    public static int Phase(IEnumerable<string> lists, string cacheDir)
    {
        var heads = new Heads(cacheDir);
        var fold = new ConcurrentBag<double>(); var head = new ConcurrentBag<double>();
        Parallel.ForEach(Songs(lists), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, song =>
        {
            try
            {
                var (envelope, duration) = EnvelopeCache.Get(song.Audio, cacheDir);
                if (heads.Get(song.Audio) is not { } h) return;
                var reds = Reds(song);
                for (int i = 0; i < reds.Length; i++)
                {
                    double a = reds[i].Time + 1500, b = i + 1 < reds.Length ? reds[i + 1].Time : duration, length = reds[i].BeatLength;
                    if ((b - a) / length < 16) continue;
                    double truth = Wrap((reds[i].Time - a) % length, length);
                    int bins = (int)Math.Ceiling(length);
                    var onset = new double[bins];
                    for (double t = a; t < b - length; t += length)
                    {
                        int j0 = (int)Math.Round(t + MultiBpmAnalyzer.PeakToOsuMs - length / 2);
                        for (int j = 0; j < bins && j0 + j >= 0 && j0 + j < envelope.Length; j++) onset[j] += envelope[j0 + j];
                    }
                    double foldPhase = Array.IndexOf(onset, onset.Max()) - length / 2;
                    // The head folds on the beat itself: first beat at or after a, as an offset from a.
                    double headPhase = Wrap(BeatPhase.FirstBeat(h.Beat, length, a, b) is { } first ? first - a : double.NaN, length);
                    fold.Add(Wrap(foldPhase - truth, length));
                    if (!double.IsNaN(headPhase)) head.Add(Wrap(headPhase - truth, length));
                }
            }
            catch (Exception ex) when (ex is IOException or FormatException or ArgumentException) { }
        });
        foreach (var (name, errors) in new[] { ("original fold of the onset function", fold.ToList()), ("beat head folded (BeatPhase)", head.ToList()) })
        {
            if (errors.Count == 0) continue;
            var abs = errors.Select(Math.Abs).Order().ToList();
            Console.WriteLine(F($"{name,-38} n {abs.Count}  median error {Median(errors):+0.0;-0.0} ms  median |error| {abs[abs.Count / 2]:0.0}  ") +
                F($"within 10 / 25 / 50 ms: {abs.Count(x => x <= 10)} / {abs.Count(x => x <= 25)} / {abs.Count(x => x <= 50)} ({100.0 * abs.Count(x => x <= 10) / abs.Count:0} / {100.0 * abs.Count(x => x <= 25) / abs.Count:0} / {100.0 * abs.Count(x => x <= 50) / abs.Count:0} %)"));
        }
        return 0;
    }

    /// <summary>
    /// timing-eval bar-start: the Auto-time offset is simulated on each reference map's first section (its grid folded into
    /// [35 ms, 35 ms + a beat), as the original does) and moved by <see cref="BarStart.BeatsToBarStart"/>; the count of
    /// maps whose first red line it lands on, within 0.2 beat, against the offset left as it is.
    /// </summary>
    public static int BarStartCheck(IEnumerable<string> lists, string cacheDir)
    {
        var heads = new Heads(cacheDir);
        int total = 0, asIs = 0, moved = 0, phaseRight = 0;
        var gate = new object();
        Parallel.ForEach(Songs(lists), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, song =>
        {
            try
            {
                var reds = Reds(song);
                if (reds.Length == 0 || reds[0].Meter != 4) return;
                double length = reds[0].BeatLength, first = reds[0].Time;
                var (envelope, duration) = EnvelopeCache.Get(song.Audio, cacheDir);
                double end = Math.Min(reds.Length > 1 ? reds[1].Time : duration, duration);
                if ((end - first) / length < 24 || heads.Get(song.Audio) is not { } h) return;
                double auto = first - Math.Floor((first - 35) / length) * length;
                int beats = BarStart.BeatsToBarStart(envelope, h.Down, new TimingSection(auto, 60000 / length), end);
                lock (gate)
                {
                    total++;
                    if (Math.Abs(auto - first) <= 0.2 * length) asIs++;
                    if (Math.Abs(auto + beats * length - first) <= 0.2 * length) moved++;
                    if ((Math.Abs(beats) > 0 || Math.Abs(auto - first) <= 0.2 * length) && ((int)Math.Round((first - auto) / length) - beats) % 4 == 0) phaseRight++;
                }
            }
            catch (Exception ex) when (ex is IOException or FormatException or ArgumentException) { }
        });
        Console.WriteLine($"{total} maps with a 4/4 first section of 24+ beats: the offset as Auto-time left it is the map's first red line in {asIs}; after BarStart in {moved}; " +
            $"on the map's bar phase (a whole number of bars from its first red line) in {phaseRight}");
        return 0;
    }

    /// <summary>
    /// timing-eval octave-beat: for every one-tempo Normal answer of the lists, the beat head's alternate-beat ratio
    /// (<see cref="BeatPhase.AlternateBeatRatio"/>) next to the map's main BPM over that answer.
    /// </summary>
    public static int OctaveBeat(IEnumerable<string> lists, string cacheDir)
    {
        var heads = new Heads(cacheDir);
        var rows = new ConcurrentBag<(double Bpm, double Ratio, double Map, string Set, string Name)>();
        Parallel.ForEach(Songs(lists), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, song =>
        {
            try
            {
                var (envelope, duration) = EnvelopeCache.Get(song.Audio, cacheDir);
                var sections = MultiBpmAnalyzer.Analyze(envelope);
                if (sections.Count != 1 || heads.Get(song.Audio) is not { } h) return;
                var reds = Reds(song);
                if (reds.Length == 0) return;
                var main = reds.Select((p, i) => (p, Span: (i + 1 < reds.Length ? reds[i + 1].Time : duration) - p.Time)).MaxBy(x => x.Span).p;
                if (BeatPhase.AlternateBeatRatio(h.Beat, 60000 / sections[0].Bpm, 0, duration) is { } ratio)
                    rows.Add((sections[0].Bpm, ratio, main.Bpm / sections[0].Bpm, song.Set, song.Name));
            }
            catch (Exception ex) when (ex is IOException or FormatException or ArgumentException) { }
        });
        foreach (var r in rows.OrderBy(r => r.Ratio))
            Console.WriteLine(F($"{r.Bpm,9:0.000} BPM  alternate beat {r.Ratio,4:0.00}  map x{r.Map,6:0.000}  {r.Set,-2} {r.Name}"));
        Console.WriteLine($"{rows.Count} one-tempo answers");
        return 0;
    }

    /// <summary>
    /// timing-eval auto-time: the editor's Normal Auto-time as it ships (<see cref="CoreTiming.DetectMulti"/> with the edge lag,
    /// bar start, phase and halving on) against the original detector's way (all four off), per song: whether the first red
    /// line lands on the reference map's first red line (within 0.2 beat), and, where Normal gives the map's one BPM, where
    /// its line sits against the map's grid.
    /// </summary>
    public static int AutoTime(IEnumerable<string> lists)
    {
        var rows = new ConcurrentBag<(string Name, bool OldFirst, bool NewFirst, bool OneTempo, double OldPhase, double NewPhase)>();
        Parallel.ForEach(Songs(lists), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, song =>
        {
            try
            {
                var reds = Reds(song);
                if (reds.Length == 0) return;
                var decoded = AudioDecoder.Read(song.Audio);
                var audio = AudioContent.Create(decoded.Mono, (int)decoded.Rate);
                var core = new CoreTiming { AlignToEdge = false, StartOnBar = false, HalveByModel = false, PhaseByModel = false };
                var old = core.DetectMulti(audio);
                core.AlignToEdge = true; core.StartOnBar = true; core.HalveByModel = true; core.PhaseByModel = true;
                var now = core.DetectMulti(audio);
                if (old.Sections.Count == 0 || now.Sections.Count == 0) return;
                double lag = core.LagMs(audio), length = reds[0].BeatLength;
                var main = reds.Select((p, i) => (p, Span: (i + 1 < reds.Length ? reds[i + 1].Time : audio.DurationMs) - p.Time)).MaxBy(x => x.Span).p;
                bool oneTempo = now.Sections.Count == 1 && Math.Abs(now.Sections[0].Bpm / main.Bpm - 1) < 0.003;
                double Phase(double time) => Wrap(time - main.Time, main.BeatLength);
                rows.Add((song.Name, Math.Abs(old.Sections[0].Time - reds[0].Time) <= 0.2 * length, Math.Abs(now.Sections[0].Time - lag - reds[0].Time) <= 0.2 * length,
                    oneTempo, Phase(old.Sections[0].Time), Phase(now.Sections[0].Time)));
            }
            catch (Exception ex) when (ex is IOException or FormatException or ArgumentException or InvalidOperationException) { }
        });
        Console.WriteLine($"{rows.Count} songs: the first red line is within 0.2 beat of the map's first red line: the original's way {rows.Count(r => r.OldFirst)}, now {rows.Count(r => r.NewFirst)} (the edge lag taken off)");
        var one = rows.Where(r => r.OneTempo).ToList();
        if (one.Count > 0)
        {
            var oldPhase = one.Select(r => r.OldPhase).Order().ToList(); var newPhase = one.Select(r => r.NewPhase).Order().ToList();
            Console.WriteLine(F($"{one.Count} songs where Normal gives the map's one BPM, the line against the map's grid (ms): original's way median {Median(oldPhase):+0.0;-0.0} (quartiles {oldPhase[oldPhase.Count / 4]:+0.0;-0.0} / {oldPhase[oldPhase.Count * 3 / 4]:+0.0;-0.0}), now {Median(newPhase):+0.0;-0.0} ({newPhase[newPhase.Count / 4]:+0.0;-0.0} / {newPhase[newPhase.Count * 3 / 4]:+0.0;-0.0})"));
        }
        return 0;
    }

    /// <summary>
    /// timing-eval normal-variants: the editor's Normal Auto-time (<see cref="CoreTiming.DetectMulti"/>, beat model rule
    /// included) without the edge lag and bar start, with and without the beat head's phase and the halving, scored as
    /// <c>run</c> does (F10 and aligned F10 per set and split, then the songs that changed).
    /// </summary>
    public static int NormalVariants(IEnumerable<string> lists)
    {
        var variants = new (string Name, bool Halve, bool Phase)[] { ("baseline", false, false), ("+halve", true, false), ("+phase", false, true), ("both", true, true) };
        var rows = new ConcurrentBag<(EvalSong Song, double[] F10, double[] Aligned, int[] Lines)>();
        Parallel.ForEach(Songs(lists), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, song =>
        {
            try
            {
                var reference = BeatGrid.Sort(OsuFile.Load(song.Reference).RedLines);
                var decoded = AudioDecoder.Read(song.Audio);
                var audio = AudioContent.Create(decoded.Mono, (int)decoded.Rate);
                var core = new CoreTiming { AlignToEdge = false, StartOnBar = false };
                var f10 = new double[variants.Length]; var aligned = new double[variants.Length]; var lines = new int[variants.Length];
                for (int v = 0; v < variants.Length; v++)
                {
                    core.HalveByModel = variants[v].Halve; core.PhaseByModel = variants[v].Phase;
                    var detection = core.DetectMulti(audio);
                    if (detection.Sections.Count == 0) continue;
                    var score = GridAgreement.Score(reference, BeatGrid.Sort(detection.Sections), audio.DurationMs);
                    f10[v] = score.F10; aligned[v] = score.AlignedF10; lines[v] = detection.Sections.Count;
                }
                rows.Add((song, f10, aligned, lines));
            }
            catch (Exception ex) when (ex is IOException or FormatException or ArgumentException or InvalidOperationException) { }
        });
        Console.WriteLine("set split   n   " + string.Join("   ", variants.Select(v => v.Name.PadRight(22))));
        foreach (var g in rows.GroupBy(r => (r.Song.Set, r.Song.Split)).OrderBy(g => g.Key.Set).ThenBy(g => g.Key.Split))
            Console.WriteLine(F($"{g.Key.Set,-3} {g.Key.Split,-5} {g.Count(),3}   ") +
                string.Join("   ", variants.Select((v, i) => F($"F10 {g.Average(r => r.F10[i]):0.000} aligned {g.Average(r => r.Aligned[i]):0.000}"))));
        for (int v = 1; v < variants.Length; v++)
        {
            var changed = rows.Where(r => Math.Abs(r.Aligned[v] - r.Aligned[0]) > 1e-9 || r.Lines[v] != r.Lines[0]).OrderBy(r => r.Aligned[v] - r.Aligned[0]).ToList();
            Console.WriteLine(F($"{variants[v].Name}: {changed.Count} songs changed, {changed.Count(r => r.Aligned[v] > r.Aligned[0] + 1e-9)} better, {changed.Count(r => r.Aligned[v] < r.Aligned[0] - 1e-9)} worse"));
            foreach (var r in changed.Take(5).Concat(changed.TakeLast(5)).Distinct())
                Console.WriteLine(F($"     {r.Song.Set} {r.Song.Split} {r.Aligned[0]:0.000} -> {r.Aligned[v]:0.000}  {r.Song.Name}"));
        }
        return 0;
    }
    /// <summary>
    /// Compare modes (docs/PHASE1-STATUS.md E62): every Auto-time mode per song with its estimate known without the answer
    /// (<see cref="CoreTiming.ModelAgreement"/>) beside its aligned F10 against the map; is the best-estimated mode a good pick?
    /// </summary>
    public static int Modes(IEnumerable<string> lists)
    {
        var rows = new ConcurrentBag<(EvalSong Song, (string Mode, double Est, double True, int Lines)[] Modes)>();
        Parallel.ForEach(Songs(lists), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, song =>
        {
            try
            {
                var reference = BeatGrid.Sort(OsuFile.Load(song.Reference).RedLines);
                var decoded = AudioDecoder.Read(song.Audio);
                var audio = AudioContent.Create(decoded.Mono, (int)decoded.Rate);
                using var core = new CoreTiming { AlignToEdge = false, StartOnBar = false };
                var modes = core.CompareModes(audio, EditorViewModel.DriftBeatChoices).Where(c => c.Agreement is not null)
                    .Select(c => (c.Mode, c.Agreement!.Value, GridAgreement.Score(reference, MultiTimingProposal.FromDetection(c.Detection).Sections, audio.DurationMs).AlignedF10,
                        c.Detection.Sections.Count)).ToArray();
                if (modes.Any(m => m.Mode == EditorViewModel.NormalMode)) rows.Add((song, modes));
            }
            catch (Exception ex) when (ex is IOException or FormatException or ArgumentException or InvalidOperationException) { }
        });
        if (rows.IsEmpty) { Console.Error.WriteLine("No song had both a map and a Normal estimate (is Models/beatnet.onnx there?)."); return 1; }
        // Every answer, for analysis beyond the summary below.
        File.WriteAllLines("modes-rows.tsv", rows.SelectMany(r => r.Modes.Select(m => F($"{r.Song.Set}\t{r.Song.Split}\t{r.Song.Name}\t{m.Mode}\t{m.Est:0.0000}\t{m.True:0.0000}\t{m.Lines}"))));
        var names = rows.SelectMany(r => r.Modes.Select(m => m.Mode)).Distinct().OrderBy(m => m == EditorViewModel.NormalMode ? 0 : m == EditorViewModel.BeatModelMode ? 1 : 2)
            .ThenBy(m => m.Length).ThenBy(m => m, StringComparer.Ordinal).ToList();
        double TrueOf((string Mode, double Est, double True, int Lines)[] modes, string name) => modes.First(m => m.Mode == name).True;
        // A mode that gave no answer on a song is left out of that mode's mean (n per mode is printed below).
        string MeanOf(IEnumerable<(EvalSong Song, (string Mode, double Est, double True, int Lines)[] Modes)> set, string name) =>
            set.Where(r => r.Modes.Any(m => m.Mode == name)).Select(r => TrueOf(r.Modes, name)).DefaultIfEmpty(double.NaN).Average() is var v && double.IsNaN(v) ? "-" : v.ToString("0.000", Inv);
        double Normal((EvalSong Song, (string Mode, double Est, double True, int Lines)[] Modes) r) => TrueOf(r.Modes, EditorViewModel.NormalMode);
        double Pick((EvalSong Song, (string Mode, double Est, double True, int Lines)[] Modes) r) => r.Modes.MaxBy(m => m.Est).True;
        Console.WriteLine("aligned F10 against the maps; pick = the mode with the highest estimate; best = the best mode in hindsight");
        Console.WriteLine("set split   n   " + string.Join(" ", names.Select(n => n.Replace("Drift ", "D").Replace(" beats", "").Replace(" beat", "").PadLeft(10))) + "       pick       best");
        foreach (var g in rows.GroupBy(r => (r.Song.Set, r.Song.Split)).OrderBy(g => g.Key.Set).ThenBy(g => g.Key.Split))
            Console.WriteLine(F($"{g.Key.Set,-3} {g.Key.Split,-5} {g.Count(),3}   ") + string.Join(" ", names.Select(n => MeanOf(g, n).PadLeft(10))) +
                F($" {g.Average(Pick),10:0.000} {g.Average(r => r.Modes.Max(m => m.True)),10:0.000}"));
        var pairs = rows.SelectMany(r => r.Modes).ToList();
        Console.WriteLine(F($"{rows.Count} songs, {pairs.Count} answers: correlation of estimate and aligned F10 {Correlation(pairs.Select(p => p.Est).ToList(), pairs.Select(p => p.True).ToList()):0.000}"));
        foreach (string n in names)
        {
            var m = pairs.Where(p => p.Mode == n).ToList();
            Console.WriteLine(F($"  {n,-15} n {m.Count,3}  mean estimate {m.Average(p => p.Est):0.000}  mean aligned {m.Average(p => p.True):0.000}  mean |estimate - aligned| {m.Average(p => Math.Abs(p.Est - p.True)):0.000}  correlation {Correlation(m.Select(p => p.Est).ToList(), m.Select(p => p.True).ToList()):0.000}  picked {rows.Count(r => r.Modes.MaxBy(x => x.Est).Mode == n),3}"));
        }
        Console.WriteLine(F($"the pick is the hindsight best (within 0.02) on {rows.Count(r => Pick(r) >= r.Modes.Max(m => m.True) - 0.02)} of {rows.Count} songs; against Normal: {rows.Count(r => Pick(r) > Normal(r) + 0.02)} better, {rows.Count(r => Pick(r) < Normal(r) - 0.02)} worse by more than 0.02"));
        foreach (var r in rows.OrderBy(r => Pick(r) - Normal(r)).Take(8).Concat(rows.OrderByDescending(r => Pick(r) - Normal(r)).Take(8)))
            Console.WriteLine(F($"     {r.Song.Set} {r.Song.Split} Normal {Normal(r):0.000} -> {r.Modes.MaxBy(m => m.Est).Mode} {Pick(r):0.000} (estimate {r.Modes.MaxBy(m => m.Est).Est:0.000}; Normal's {r.Modes.First(m => m.Mode == EditorViewModel.NormalMode).Est:0.000})  {r.Song.Name}"));
        return 0;
    }

    private static double Correlation(IReadOnlyList<double> x, IReadOnlyList<double> y)
    {
        double mx = x.Average(), my = y.Average();
        double sxy = x.Zip(y, (a, b) => (a - mx) * (b - my)).Sum(), sxx = x.Sum(a => (a - mx) * (a - mx)), syy = y.Sum(b => (b - my) * (b - my));
        return sxx == 0 || syy == 0 ? double.NaN : sxy / Math.Sqrt(sxx * syy);
    }
    /// <summary>
    /// Where Normal puts the red line of each tempo change in the map (docs/PHASE1-STATUS.md E62): a reference line whose BPM
    /// differs from the line before by more than 0.5 %, against the nearest Normal line at that BPM (within 1 %) after the
    /// song's constant shift: on it (10 ms), whole beats early or late, or no line at that BPM within 4 beats. Aligned F10
    /// does not see a line one beat early in a gap, but the bar lines of the whole section move with it.
    /// </summary>
    public static int LinePosition(IEnumerable<string> lists, Func<CoreTiming, AudioContent, IReadOnlyList<TimingPoint>>? detect = null)
    {
        detect ??= (core, audio) => core.DetectMulti(audio).Sections;
        var rows = new ConcurrentBag<(EvalSong Song, int[] Counts, double Aligned)>();
        Parallel.ForEach(Songs(lists), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, song =>
        {
            try
            {
                var reference = BeatGrid.Sort(OsuFile.Load(song.Reference).RedLines);
                var decoded = AudioDecoder.Read(song.Audio);
                var audio = AudioContent.Create(decoded.Mono, (int)decoded.Rate);
                using var core = new CoreTiming { AlignToEdge = false, StartOnBar = false };
                var predicted = BeatGrid.Sort(detect(core, audio));
                if (predicted.Length == 0) return;
                var score = GridAgreement.Score(reference, predicted, audio.DurationMs);
                rows.Add((song, LineOffsets(reference, predicted, score.ShiftMs), score.AlignedF10));
            }
            catch (Exception ex) when (ex is IOException or FormatException or ArgumentException or InvalidOperationException) { }
        });
        string[] labels = ["on it", "1 early", "1 late", "2-4 off", "missing"];
        Console.WriteLine("set split   n  changes   " + string.Join("  ", labels.Select(l => l.PadLeft(8))) + "   aligned F10");
        foreach (var g in rows.GroupBy(r => (r.Song.Set, r.Song.Split)).OrderBy(g => g.Key.Set).ThenBy(g => g.Key.Split))
        {
            int[] c = Enumerable.Range(0, labels.Length).Select(i => g.Sum(r => r.Counts[i])).ToArray();
            Console.WriteLine(F($"{g.Key.Set,-3} {g.Key.Split,-5} {g.Count(),3} {c.Sum(),8}   ") + string.Join("  ", c.Select(x => F($"{x,8}"))) + F($"   {g.Average(r => r.Aligned):0.000}"));
        }
        int[] all = Enumerable.Range(0, labels.Length).Select(i => rows.Sum(r => r.Counts[i])).ToArray();
        Console.WriteLine(F($"all {rows.Count} songs, {all.Sum()} tempo changes: ") + string.Join(", ", labels.Select((l, i) => F($"{l} {all[i]} ({100.0 * all[i] / Math.Max(1, all.Sum()):0.0} %)"))));
        return 0;
    }

    /// <summary>Counts of <see cref="LinePosition"/>'s classes for one song: on it, 1 beat early, 1 late, 2-4 beats off, missing.</summary>
    internal static int[] LineOffsets(IReadOnlyList<TimingPoint> reference, IReadOnlyList<TimingPoint> predicted, double shiftMs)
    {
        var counts = new int[5];
        for (int k = 1; k < reference.Count; k++)
        {
            var r = reference[k];
            if (Math.Abs(r.Bpm / reference[k - 1].Bpm - 1) <= 0.005) continue;
            double best = double.NaN;
            foreach (var p in predicted)
            {
                if (Math.Abs(p.Bpm / r.Bpm - 1) > 0.01) continue;
                double d = (p.Time - shiftMs - r.Time) / r.BeatLength;
                // Only a line on a whole beat of the change (within 10 ms) counts; a nearer line half a beat off does not hide it.
                if (Math.Abs(d) <= 4.5 && Math.Abs(d - Math.Round(d)) * r.BeatLength <= 10 && (double.IsNaN(best) || Math.Abs(d) < Math.Abs(best))) best = d;
            }
            double beats = Math.Round(best);
            counts[double.IsNaN(best) ? 4 : beats == 0 ? 0 : beats == -1 ? 1 : beats == 1 ? 2 : 3]++;
        }
        return counts;
    }
    /// <summary>
    /// Normal with and without <see cref="CoreTiming.SectionsOnBar"/> (docs/PHASE1-STATUS.md E64): aligned F10 per set and
    /// where the red line of each of the maps' tempo changes sits (<see cref="LinePosition"/>'s classes).
    /// </summary>
    public static int SectionsOnBar(IEnumerable<string> lists)
    {
        var rows = new ConcurrentBag<(EvalSong Song, double[] Aligned, int[][] Counts, int[] Lines)>();
        Parallel.ForEach(Songs(lists), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, song =>
        {
            try
            {
                var reference = BeatGrid.Sort(OsuFile.Load(song.Reference).RedLines);
                var decoded = AudioDecoder.Read(song.Audio);
                var audio = AudioContent.Create(decoded.Mono, (int)decoded.Rate);
                using var core = new CoreTiming { AlignToEdge = false, StartOnBar = false };
                var aligned = new double[2]; var counts = new int[2][]; var lines = new int[2];
                for (int v = 0; v < 2; v++)
                {
                    core.SectionsOnBar = v == 1;
                    var predicted = BeatGrid.Sort(core.DetectMulti(audio).Sections);
                    if (predicted.Length == 0) return;
                    var score = GridAgreement.Score(reference, predicted, audio.DurationMs);
                    aligned[v] = score.AlignedF10; counts[v] = LineOffsets(reference, predicted, score.ShiftMs); lines[v] = predicted.Length;
                }
                rows.Add((song, aligned, counts, lines));
            }
            catch (Exception ex) when (ex is IOException or FormatException or ArgumentException or InvalidOperationException) { }
        });
        Console.WriteLine("set split   n   aligned off -> on    on it / 1 early / 1 late / 2-4 off / missing: off -> on");
        foreach (var g in rows.GroupBy(r => (r.Song.Set, r.Song.Split)).OrderBy(g => g.Key.Set).ThenBy(g => g.Key.Split))
        {
            string Counts(int v) => string.Join(" / ", Enumerable.Range(0, 5).Select(i => g.Sum(r => r.Counts[v][i]).ToString(Inv)));
            Console.WriteLine(F($"{g.Key.Set,-3} {g.Key.Split,-5} {g.Count(),3}   {g.Average(r => r.Aligned[0]):0.0000} -> {g.Average(r => r.Aligned[1]):0.0000}    {Counts(0)} -> {Counts(1)}"));
        }
        var changed = rows.Where(r => !r.Counts[0].SequenceEqual(r.Counts[1]) || Math.Abs(r.Aligned[0] - r.Aligned[1]) > 1e-9).OrderBy(r => r.Aligned[1] - r.Aligned[0]).ToList();
        Console.WriteLine(F($"{changed.Count} of {rows.Count} songs changed; red-line counts equal on every song: {rows.All(r => r.Lines[0] == r.Lines[1])}"));
        foreach (var r in changed)
            Console.WriteLine(F($"     {r.Song.Set} {r.Song.Split} aligned {r.Aligned[0]:0.000} -> {r.Aligned[1]:0.000}  on it {r.Counts[0][0]} -> {r.Counts[1][0]}, 1 off {r.Counts[0][1] + r.Counts[0][2]} -> {r.Counts[1][1] + r.Counts[1][2]}  {r.Song.Name}"));
        return 0;
    }
    /// <summary>
    /// Codex's proposal 1 (artifacts/codex-bpm/REPORT.md): put the analyzer's lines from before the merge passes
    /// (<c>Diagnose().Unmerged</c>) in place of Normal's between two beats where both grids agree. Reports, on Normal's
    /// multi-line answers, the hindsight ceiling (the best single patch per song by the map) and the patches the beat
    /// head prefers (higher mean beat activation on the grid beats and a larger share of its peaks within 10 ms, in both
    /// halves of the patch).
    /// </summary>
    public static int UnmergedPatches(IEnumerable<string> lists)
    {
        var rows = new ConcurrentBag<(EvalSong Song, int Lines, int Patches, double Normal, double Best, double Chosen, int ChosenCount, int ChosenGood)>();
        Parallel.ForEach(Songs(lists), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, song =>
        {
            try
            {
                var reference = BeatGrid.Sort(OsuFile.Load(song.Reference).RedLines);
                var decoded = AudioDecoder.Read(song.Audio);
                var audio = AudioContent.Create(decoded.Mono, (int)decoded.Rate);
                using var core = new CoreTiming { AlignToEdge = false, StartOnBar = false };
                var normal = BeatGrid.Sort(core.DetectMulti(audio).Sections);
                double end = audio.DurationMs;
                double baseScore = GridAgreement.Score(reference, normal, end).AlignedF10;
                using var model = BeatModel.TryLoad();
                if (normal.Length < 2 || model is null) { rows.Add((song, normal.Length, 0, baseScore, baseScore, baseScore, 0, 0)); return; }
                var unmerged = BeatGrid.Sort(MultiBpmAnalyzer.Diagnose(OnsetEnvelope.Compute(audio.Mono, audio.Rate)).Unmerged
                    .Select(x => new TimingPoint(x.TimeMs, 60000 / x.Bpm)));
                var beat = model.Activations(audio.Mono, audio.Rate).Beat;
                var peaks = BeatModelTiming.Beats(beat);
                var patches = Patches(normal, unmerged, end);
                double best = baseScore, chosenScore = baseScore; int chosenGood = 0;
                var chosen = new List<(double L, double R, TimingPoint[] Grid)>();
                foreach (var (l, r, grid) in patches)
                {
                    double score = GridAgreement.Score(reference, grid, end).AlignedF10;
                    best = Math.Max(best, score);
                    double mid = (l + r) / 2;
                    bool Wins(double a, double b) => Support(grid, beat, a, b) > Support(normal, beat, a, b) && PeakShare(grid, peaks, a, b) > PeakShare(normal, peaks, a, b);
                    if (Wins(l, mid) && Wins(mid, r)) { chosen.Add((l, r, grid)); if (score > baseScore) chosenGood++; }
                }
                if (chosen.Count > 0)
                {
                    // Patches are disjoint: each keeps Normal's lines outside its own span.
                    var merged = normal.Where(p => !chosen.Any(c => p.Time > c.L - 1 && p.Time < c.R + 1)).ToList();
                    foreach (var c in chosen) merged.AddRange(c.Grid.Where(p => p.Time > c.L - 1 && p.Time < c.R + 1));
                    chosenScore = GridAgreement.Score(reference, BeatGrid.Sort(merged), end).AlignedF10;
                }
                rows.Add((song, normal.Length, patches.Count, baseScore, best, chosenScore, chosen.Count, chosenGood));
            }
            catch (Exception ex) when (ex is IOException or FormatException or ArgumentException or InvalidOperationException) { }
        });
        Console.WriteLine("set split   n multi patches   Normal   ceiling   beat-head choice (patches, of them better by the map)");
        foreach (var g in rows.GroupBy(r => (r.Song.Set, r.Song.Split)).OrderBy(g => g.Key.Set).ThenBy(g => g.Key.Split))
            Console.WriteLine(F($"{g.Key.Set,-3} {g.Key.Split,-5} {g.Count(),3} {g.Count(r => r.Lines >= 2),5} {g.Sum(r => r.Patches),7}   {g.Average(r => r.Normal):0.0000}   {g.Average(r => r.Best):0.0000}    {g.Average(r => r.Chosen):0.0000} ({g.Sum(r => r.ChosenCount)}, {g.Sum(r => r.ChosenGood)})"));
        foreach (var r in rows.Where(r => r.Best - r.Normal > 0.005 || Math.Abs(r.Chosen - r.Normal) > 1e-9).OrderByDescending(r => r.Best - r.Normal))
            Console.WriteLine(F($"     {r.Song.Set} {r.Song.Split} Normal {r.Normal:0.000} ceiling {r.Best:0.000} chosen {r.Chosen:0.000} ({r.ChosenCount})  {r.Song.Name}"));
        return 0;
    }

    /// <summary>Every patch of <paramref name="normal"/> with <paramref name="unmerged"/> between two agreeing beats
    /// (each next to another agreeing beat), as (left anchor, right anchor, patched grid).</summary>
    internal static List<(double L, double R, TimingPoint[] Grid)> Patches(TimingPoint[] normal, TimingPoint[] unmerged, double end)
    {
        var nb = GridAgreement.Beats(normal, Math.Min(normal[0].Time, unmerged[0].Time), end);
        var ub = GridAgreement.Beats(unmerged, unmerged[0].Time, end);
        double? Match(List<double> beats, double t)
        {
            int i = beats.BinarySearch(t); if (i < 0) i = ~i;
            double? best = null;
            foreach (int j in new[] { i - 1, i }) if (j >= 0 && j < beats.Count && Math.Abs(beats[j] - t) <= 10 && (best is null || Math.Abs(beats[j] - t) < Math.Abs(best.Value - t))) best = beats[j];
            return best;
        }
        var matched = nb.Select(t => Match(ub, t)).ToArray();
        var anchors = Enumerable.Range(0, nb.Count).Where(i => matched[i] is not null && ((i > 0 && matched[i - 1] is not null) || (i + 1 < nb.Count && matched[i + 1] is not null))).ToList();
        var patches = new List<(double, double, TimingPoint[])>();
        for (int a = 0; a + 1 < anchors.Count; a++)
        {
            int i = anchors[a], j = anchors[a + 1];
            double l = nb[i], r = nb[j];
            bool differs = j > i + 1 || ub.Any(t => t > l + 10 && t < r - 10);
            if (!differs) continue;
            double lu = matched[i]!.Value;
            var inside = unmerged.Where(p => p.Time > lu + 1 && p.Time < r - 1).ToList();
            var at = unmerged.Last(p => p.Time <= lu + 1);
            var grid = normal.Where(p => p.Time < lu - 1).ToList();
            grid.Add(new TimingPoint(lu, at.BeatLength));
            grid.AddRange(inside);
            grid.Add(new TimingPoint(r, normal.Last(p => p.Time <= r + 1).BeatLength));
            grid.AddRange(normal.Where(p => p.Time > r + 1));
            var sorted = BeatGrid.Sort(grid);
            // A new gap under half the shorter adjacent beat is not a legal join.
            bool legal = sorted.Zip(sorted.Skip(1)).All(x => x.Second.Time - x.First.Time >= Math.Min(x.First.BeatLength, x.Second.BeatLength) / 2);
            if (legal) patches.Add((lu, r, sorted));
        }
        return patches;
    }

    private static double Support(IReadOnlyList<TimingPoint> grid, float[] beat, double a, double b)
    {
        var beats = GridAgreement.Beats(grid, a, b);
        double Peak(double t) { int f = (int)Math.Round(t / 10); double m = 0; for (int q = f - 1; q <= f + 1; q++) if (q >= 0 && q < beat.Length) m = Math.Max(m, beat[q]); return m; }
        return beats.Count == 0 ? 0 : beats.Average(Peak);
    }

    private static double PeakShare(IReadOnlyList<TimingPoint> grid, double[] peaks, double a, double b)
    {
        var inside = peaks.Where(t => t >= a && t < b).ToList();
        return inside.Count == 0 ? 0 : inside.Count(t => GridAgreement.Nearest(grid, t, 1) <= 10) / (double)inside.Count;
    }
}
