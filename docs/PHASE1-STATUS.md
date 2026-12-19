# Phase 1 status (checkpoint)

Progress log for `docs/PHASE1-PLAN.md`. Update it at the end of every task, or when stopping early, and
commit it with that task. A new run resumes from the first task that is not `done`.

| Task | Status | Commit | Notes |
|---|---|---|---|
| E0 Scaffold (planner) | done | f70bcac | Projects Editor/App/Editor.Tests are added and Audio now references Editor + ManagedBass.Mix/Fx. All Phase 1 packages are pre-restored (Avalonia 12.1.4, CommunityToolkit.Mvvm 8.4.2, ManagedBass.Mix/Fx 4.0.2). Fixtures: my-dearest-tv.osu (48 red lines), m1ll10n-pp.osu (27), architecture.osu (1), CRLF without BOM, kept byte-exact via .gitattributes. Release build 0/0 inside and outside the sandbox. App smoke-run: window "Timing Analyzer" opens and closes cleanly. |
| E1 TimingPoint / OsuFile IO | done | cc4045f | Lossless UTF-8/BOM/newline IO, legacy parsing, red-only replacement, backup and clipboard. Release 0 warnings; Editor 4/4, Core 7/7. |
| E2 BeatGrid + edits + undo | done | a5e94cd | Half-open grids with section resets and subdivisions; move/stretch/add/delete/update and snapshot undo/redo. Release 0 warnings; Editor 8/8, Core 7/7. |
| E3 WaveformPeaks | done | 91d10f4 | Dyadic min/max pyramid with exact pixel queries and bounded storage. Naive comparisons at multiple zooms. Release 0 warnings; Editor 13/13, Core 7/7. |
| E4 ClickSchedule | done | e274f41 | Rounded integer samples, half-open buffers, measure accents, section boundaries and 44.1/48 kHz tests. Release 0 warnings; Editor 16/16, Core 7/7. |
| E5 PlaybackEngine (BASS) | done | 2c6afe4 | Float song + click STREAMPROC through decode mixer and BASS_FX tempo. Rebuild flushes seek/speed/timing changes. Pure PCM/seek/latency tests; output device and audible sync require manual checks. Release 0 warnings; Editor 20/20, Core 7/7. |
| E6 App shell + WaveformControl | done | a6fd27f | Open audio/map, waveform/grid/playhead, seek/zoom/scroll, transport, speed/click and invariant red-line fields. Missing audio/device retains timing/waveform. Release 0 warnings; Editor 23/23, Core 7/7. Planner GUI smoke-run pending. |
| E7 Editing interactions | done | ee9e020 | Red selection/move, Ctrl+beat stretch, non-mutating preview, one undo per release, cancel/invalid drag, Insert/Delete/Ctrl+Z/Y. Release 0 warnings; Editor 26/26, Core 7/7. Drag feel/pointer behavior need manual check. |
| E8 Auto-time + export/save | done | 0b43683 | Background Core adapter; exact/approximate proposals, explicit confirmation and undo. Approximate BPM requires a manual offset. Clipboard includes greens; save backs up existing bytes; audio-only save creates a map. Shutdown guard negative control verified. Release 0 warnings; Editor 31/31, Core 7/7. GUI/clipboard/save-in-osu checks pending. |
| E9 Manual test checklist + README | done | 175f39c | Launch/controls/save documentation and unchecked desktop acceptance checklist. Release 0 warnings; Editor 31/31, Core 7/7. Manual GUI/audio/osu! acceptance pending. |
| E10 Separate music / metronome volume | done | c4bc132 | Independent clamped gains (music 1.0, click 0.7), live source-volume / callback updates without graph rebuild, rebuild and reload persistence, invariant percent sliders. Cached ManagedBass.Mix XML confirms source volume is applied. Release 0 warnings/errors; Editor 48/48, Core 7/7. Reload negative control failed before restoration was added. Audible gain response / layout require manual checks. |
| E11 Shift red lines (beat fraction / ms, All or Selected) | done | 0ce8221 | Per-line beat fractions and fixed-ms shifts, one-step undo/redo, negative/fractional times, selection retention and atomic Selected neighbour rejection. Green rows stay fixed (tooltip/README/checklist). Fixture tests cover every button delta, red-only edits, unchanged fields and byte-identical export after undo; playback gets edits through the existing timing event. Boundary-guard negative control fails in domain and view model. Release 0 warnings/errors; Editor 61/61, Core 7/7. Manual playback/UI/osu checks pending. |
| E12 Follow playhead (auto-scroll while playing) | done | 555955b | Default-on Follow checkbox, one-third anchor with zoom-aware start/end clamps. Pure PlayheadClock interpolates source time, eases small corrections without reversing and snaps seeks. Editor owns 50 ms reads and suspension for wheel/slider/zoom; Play or toggling Follow resumes, seek preserves suspension, pause holds the view. Thin Avalonia RequestAnimationFrame callback (12.1.4 XML checked), stops on close. Normal Release output: 0 warnings/errors; Editor 83/83, Core 7/7. Disabling suspension made all 3 navigation cases fail; exact source restoration and final full checks passed. Manual smoothness/audio/GUI checks pending. |
| E13 Beat snap divisor + ←/→ navigation | done | abccdcc | By Claude (Codex hit its usage limit). Pure `BeatSnap.Step` (1–9, 12, 16; 0.5 ms on-tick tolerance; red lines are ticks; backward ticks before the first red line); the view model clamps to the song and scrolls an off-screen playhead into view. Grid draws the chosen divisor and falls back to whole beats below 4 px spacing. ←/→ use a tunnel handler so a focused slider/list does not take them; text boxes keep them. Tests cover every divisor, ±0.4/±0.6 ms, crossing red lines both ways, before the first red line, clamps and stepping while playing. |
| E14 Time display m:ss / m:ss | done | abccdcc | `TimeFormat.Clock` (floored, `h:mm:ss` from 1 h, invariant) and `ClockLabel` beside Play, raised with every playhead update; the precise ms label stays at the bottom. |
| E15 osu! precision (BPM 3 decimals, integer ms) | done | abccdcc | `OsuPrecision`: time `floor(t+0.5)`, BPM `round(…, 3, AwayFromZero)`, beatLength `60000/bpm₃`. Refinement of the plan: **only the field an operation edits is rounded** — move/shift/insert round the time and keep the line's exact beat length; stretch rounds BPM; Apply fields and auto-time round both. Untouched lines stay exact, so the fixture still round-trips byte-identically. Drag preview shows the rounded value. Display: whole ms and at most 3 BPM decimals in the list, fields, proposal and confirm dialog. Existing E11/E5/E8 tests that asserted fractional results were updated to the new rule. |
| E16 Ctrl+P add red line + box multi-select + multi-shift | done | abccdcc | Selection is sorted indices plus a primary row (fields edit it); rows carry a ● marker with value equality that ignores it, and a re-entrancy guard stops the list's rebuild/echo from collapsing a multi-selection. Waveform: a left drag from empty space (> 4 px) draws an orange band and selects on release; Shift adds; a click still seeks; grabbing a red line still drags. Ctrl+P adds, Ctrl+A selects all, Esc cancels a drag then clears. Shift (scope Selected) moves every selected line by its own beat and Delete removes all, each one undo step. The order rule now applies to every shift (All too): any red line crossing or touching another after the move is rejected, so indices stay valid. Negative controls (unquantized shift, order check off, echo guard off, snap tolerance 0, unrounded proposal BPM) each failed 1–11 tests. Clean Release build 0 warnings/errors; Editor 115/115, Core 7/7; app launches and closes. Manual GUI checks pending (checklist section "Phase 1.2"). |
| E17 Lock BPM + per-section auto-time | done | 63a3b41 | BPM box for whole-song auto-time (Locked proposal); Fit offset (keeps the line's exact BPM) and Auto-time section (detects or uses the box) via `TimingRequest`; App `CoreTiming` caches the onset envelope per song and slices it, returning absolute offsets. `TimingEdits.Retime` rounds the time (and BPM if set) and refuses neighbour crossings. Real-song acceptance (scratch harness driving the view model + CoreTiming on MAMBO COMBO with the user's 13-line test map): whole song 159.997/351, locked 160/352; the five sections ≥ 10 s gave identical fits from starts at +0/+25/−25/+60 ms; vs the map +2, −3, +2 ms (three sections), −22 ms (intro) and −33 ms (140 BPM section, which only yields an approximate 70 BPM when detected). A window probe showed median error 1–2 ms but occasional ¼/½-beat locks at any length, and 3 s windows at 135 BPM mostly a ¼ beat off, hence the 4 s minimum and the ⅛-beat warning. |
| E18 Zoom keeps follow, immediate volume, osu! time | done | 63a3b41 | Zoom re-anchors at ⅓ instead of suspending (FollowPlayheadTests updated: wheel/slider still suspend). Control probe (same graph, silent output, MAMBO COMBO): mute heard after 570–597 ms with the default 500 ms buffer vs 89 ms with `Buffer = 0`; position-vs-audible relation unchanged. The remaining ~90 ms is the BASS_FX tempo lookahead. `TimeFormat.Osu` replaces the E14 clock (removed from the top bar) and the ms label. Negative controls (zoom suspends, retime check off, Fit offset overwrites BPM, BPM box ignored, no section minimum, truncating time) each failed 1–2 tests. Clean Release build 0 warnings/errors; Editor 127/127, Core 7/7; app launches and closes. Manual: listen for crackles with unbuffered output (fallback: a small buffer). |
| E19 Follow resumes after scrolling | done | df4e184 | Reproduced with a scratch Avalonia.Headless harness (real MainWindow, real BASS engine at zero volume, MAMBO COMBO, simulated input): click-seek+Space, Play button, slider drag while paused, arrows+Space and Ctrl+wheel zoom all followed; **Space then one wheel scroll** left follow suspended through a later click-seek — the "toggle Follow to fix it" report. Fix: seek resumes; a view scrolled ahead resumes when the follow target crosses its start (no jump); scrolled back stays. After the fix the same harness follows in both the click-seek and the wait-without-click scenarios. Negative controls (seek keeps suspension, no catch-up, resume whenever the target passes) each failed 1–2 tests. Clean Release build 0 warnings/errors; Editor 128/128, Core 7/7; app launches and closes. |
| E20 List jump, header-free copy, ⅛ shift, song title | done | 9f40143 | User requests 2026-10-17. Picking a row in the red-line list (click or keyboard) seeks to the line and, when paused, puts it one third from the left (`JumpTo`); list echoes and box selection do not move the playhead. `TimingClipboard.Write` emits rows only, no `[TimingPoints]` header (`Parse` still accepts one). Beat shifts allow ±⅛. `OsuFile.Metadata` / `SongTitle` ("Artist - Title [Version] (Creator)") drive a bold title line and the window title; plain audio shows its file name. Negative controls (header back, no jump, ⅛ refused, metadata ignored) each failed 1–2 tests. Clean Release build 0 warnings/errors; Editor 144/144, Core 14/14; app launches and closes. |
| E21 Space always plays, red-line list layout, list follows the playhead | done | b7b2794 | User report 2026-10-17. **Space:** a tunnel KeyDown handler takes Space (and ←/→) before the focused control, and a tunnel KeyUp swallows the release, so a button or checkbox clicked earlier is not pressed again. **List:** the red-line panel is docked first so it spans the window height (at 720 px it was 208 px tall and the list itself 0 px, so a long multi-BPM proposal made it unusable); the proposal list sits in a 96 px ScrollViewer. **Follow:** while playing with Follow on, crossing into another red line's section selects that row (the ListBox scrolls to it); paused seeks and Follow off leave the selection alone, and a pick inside the current section is kept until the next red line. Verified in a headless harness with the real MainWindow and BASS engine (silent): with the previous MainWindow Space toggled the checkbox and the list measured 0 px (control); now Space plays and the list is 366 px with or without a 40-line proposal. Negative controls on section follow (off, also when paused, ignoring Follow, reselecting every frame) each failed 1–3 tests. Clean Release build 0 warnings/errors; Editor 145/145, Core 14/14; app launches and closes. |
| E22 Short tempo steps: Snap to onsets, BPM from spacing | done | 0d4ca8d | User request 2026-10-17 after the RPG analysis (official Featured Artist timing in Songs/Yooh_-_RPG, identical to three local sets). **Snap to onsets** moves selected red lines onto the onset peak with the most strength / (1 + (d/20 ms)²) within a quarter beat (≤ 60 ms). **BPM from spacing** measures each selected line's gap to the next red line, picks 1, 1.5, 2–16 beats nearest the previous step's beat, rounds to a multiple of 5 within 10 ms or a whole BPM within 4 ms, and chains the selected lines after the first onto the end of the step before, truncated to whole ms (all 25 chained official RPG lines match truncation, 5 differ from rounding); a gap over 16 beats is a section and keeps its BPM. Real-window headless run with the RPG audio, six regions (25 steps) with lines given the previous section's BPM: over five ear-error sets (±5–30 ms) 110/125 step BPMs exact and on the official chain, 9/125 without snapping; with the lines placed exactly, BPM from spacing alone 25/25 and snapping first 22/25; misses are lines without a hit (354–358 s ending, 178775). That run also caught the second button overflowing the 310 px panel (now two equal columns) and an unweighted snap taking a peak 58 ms away. Editor 157/157, Core 14/14. |
| E24 Open maps with duplicate red lines | done | | User asked 2026-10-18 after the ranked-map scan: ReeK - Multigenre Smackdown (Arrival, ranked taiko) failed with "Open failed: Red lines must have distinct times." 10 of 6 065 local .osu files have red lines sharing a time (89 identical pairs, 10 with different rows). `OsuFile.RedLines` keeps the first red line at each time, as lazer's `LegacyBeatmapDecoder` does (a later timing point at the same time is skipped), and `DuplicateRedLines` counts the rest; the editor opens with them and says so in the status line; an untouched save stays byte-identical, an edited one writes each red line once. The eval harness reads the same list (mania set list regenerates identically). Tests `RedLinesSharingATimeKeepTheFirstAsOsuDoes`, `BeatmapWithDuplicateRedLinesOpensAndSaysSo`; with the old load line the second fails. Editor 159/159, Core 14/14. |

| E25 Bar lines on per-beat red lines, normalised-SV copy, samples kept on apply | done | | User request 2026-10-18 after drift 1 beat (Billie Jean for osu!mania). **Bar lines:** `BarLines.FromDownbeat` counts whole beats from a downbeat and sets osu!'s "omit first barline" (effect 8) on every later red line off a bar start; drift 1-beat proposals count 4/4 bars from their first line, and **Bar line here** (right panel) recounts from the selected line, one undo step; the list marks "no bar line" and the metronome no longer accents those lines. Local mania maps do both (Innocent omits on 336 of 475 lines, JAPANESE SOUL BROTHERS on none of 743). **Copy normalized:** `ScrollNormalization` — 481 local mania maps with ≥ 3 red lines off the main BPM: 295 normalise (279 to osu!'s main BPM = lazer `GetMostCommonBeatLength`, first line from 0, last to the last note; 10 to a whole BPM near it), 146 mix SV effects, 40 let the speed follow the BPM; the green line sits on the red line with its sample set and volume (14 796 of 14 835). The copy adds a green line with SV main / BPM on each red line without one (SV within 0.001 % of 1 counts as 1), scales existing green lines, holds SV at 0.01-10x, and divides out a normalisation the map already has (BPM × SV agreeing on ≥ 80 % of red lines), so normalising twice changes nothing. Last note from `OsuFile.LastObjectTime` (hold and spinner ends), else the audio length. On the 462 local maps normalised to osu!'s main BPM: rebuilt from their red lines alone 12 752 of 13 113 green lines on red lines match within 0.5 % (the rest are SV effects); normalising them again keeps 22 598 of 22 602 existing SVs and adds 111 lines on red lines that had none. Billie Jean's 553 lines: main 116.959 BPM, SV 0.942-1.047. **Apply** (single and multi-BPM proposals) now gives each new red line the sample set, index, volume and kiai in effect at its time, instead of normal / 100 % on every line. Headless real-window run: clicking Bar line here and Copy normalized does what the view-model tests do, clipboard filled. Editor 170/170, Core 18/18. |

| E26 Apply confirm is a short yes/no; red-line buttons fit | done | | User report 2026-10-18: "Apply multi-BPM... cannot scroll, the buttons are gone". The confirm dialog listed every proposed line: with the 553-line drift proposal (headless real window) it was 520×1080 on a 720 px screen with Replace at y = 8 642, so it could not be applied (same at 446fcb0). Now it asks only "Replace all red lines with the N proposed red lines (min-max BPM)?" — the lines are listed in the main window — and a long message scrolls in a 360 px box above the buttons: 520×162, Replace at y = 113, clicking it applies 553 lines. The same run found Redo 30 px past the 310 px red-line panel (also at 446fcb0; now four equal columns) and, at 446fcb0, Fit offset / Copy timing points / Save .osu off the right edge at 1280 px (fixed by E25's wrapping row). At 1280×720 all 49 buttons are inside the window. At the 900×500 minimum the toolbars alone were 738 px tall at 900 px wide (529 px at 1280): fixed in E27. |
| E27 Small windows: toolbars and line details scroll | done | | User request 2026-10-18. The toolbars sit in a scroll viewer whose height `FitPanels` caps after every layout pass so the waveform keeps 160 px (`MinWaveformHeight`; recomputing on SizeChanged used stale slider/status heights and left it 110 px at 900×500); the selected-line panel scrolls the same way above a red-line list of at least 100 px. The proposal block (description, offset, apply buttons, list) shows only while a proposal waits, sits right under the auto-time row, and its apply row is scrolled into view when a proposal appears; the status keeps four lines and the key help two (full text in tooltips). Headless real window, 5 sizes (900×500 to 1920×1080) × 3 states (no proposal, 553-line proposal pending, 553 lines applied with a long status): waveform ≥ 160 px, list ≥ 100 px, no overlap, every button reachable by scrolling and inside the window, Apply multi-BPM... visible when the proposal appears; at 900×500, scrolling to it, clicking and confirming applies 553 lines. At 1280×720 the toolbars need no scrolling without a proposal (295 px); with one they scroll (379 of 536 px shown) with the apply row in view. Editor 170/170. |

| E28 One Auto-time button, one Apply, live-drum hint | done | | User request 2026-10-18 ("too many buttons"). **Auto-time** replaces Auto-time song / multi-BPM / drift: a BPM in the box runs the locked one-line path; Normal runs multi-BPM and offers one tempo as the one-line proposal with its offset editable (multi-BPM returns exactly the original detector's line then; status 16+ shows as Approximate); a mode box (Normal, Drift 1/4/8/16/32 beats) replaces the drift button and its box. **Apply...** applies whichever proposal waits; the offset box shows only for a one-line proposal. Auto-time section and Fit offset moved to the right panel (they act on the selected line). **Hint:** Core `DrumWobble` ports the Python probe (attack = steepest 2 ms rise of a zero-phase 1-4 kHz band, 4 ms triangle energy, picked 22 ms after each tracked beat within ±25 ms; wobble = median \|a_k − (a_{k−1} + a_{k+1}) / 2\|); `timing-eval wobble` on the 57 probe songs: Billie Jean 4.87 ms / 125 triples (Python 5.10 / 138), steady songs ≤ 2.54, multi-BPM ≤ 0.54 with ≥ 20 triples. From 4 ms over ≥ 20 triples the Normal result's status suggests Drift 1 beat: Billie Jean only, no false hint among the 57; the threshold rests on that one measurable live song. Headless real window with the real audio: Auto-time on Billie Jean gives 117.213 / 103 with the hint, Drift 1 beat 553 lines, Apply... confirms and applies 553; the old buttons are gone; layout check at 5 sizes × 3 states passes (toolbars 257 px at 1280×720 without a proposal, was 295). Core 19/19, Editor 171/171. |

| E29 Timing table with tabs, multi-select, copy selected | done | | User request 2026-10-18 (osu!'s Timing and Control Points window as the model). The red-line list became a table with tabs **All / Timing / Inherited** (red and green lines, red lines, green lines) and osu!'s columns: Offset (mm:ss:ms), BPM or "x1.90" SV, Meter ("nb" = no bar line), Sample ("N:C1"), Vol., Ki; a red line comes first where a green one shares its time. Ctrl+click adds or removes rows, Shift+click selects a range, a plain click jumps there; the red rows are the editor's selection (fields, shift, Delete, ramp tools), green rows only count for **Copy selected** / Ctrl+C, which copies the picked rows as osu! timing point rows; Ctrl+A selects every row of the tab. A selection made elsewhere (waveform box, Esc, Follow) shows in the table. Green lines stay read-only. Headless real window: 17 checks (order and columns, plain / Ctrl / Shift clicks, a green row, Ctrl+C 3 rows, Ctrl+A + Ctrl+C 8 rows, Esc, waveform box, tab switch by click, Delete of two Ctrl-picked lines) pass; the run found the table's own tooltip popping up over the rows and taking a Ctrl+click (moved to the tab strip). Right panel 360 px. Editor 172/172. |

| E30 Icon, credit, version | done | | User request 2026-10-18. The user's icon (9 sizes) is the .exe's ApplicationIcon and the window icon (`src/TimingAnalyzer.App/Assets/icon.ico`). Credit: the title bar reads "Timing Analyzer by C4P741N" (with a song: "Song - Timing Analyzer by C4P741N"), and **About** (first toolbar row) shows "Timing Analyzer v20261018.0", "by C4P741N", the GitHub page (button opens it) and the libraries (BASS is free for non-commercial use). Release versions are vYYYYMMDD.n, the n-th release that day (App csproj `InformationalVersion`; file version 2026.10.18.0). Headless: window icon set, title credit, About shows version and author, Close closes it. Editor 172/172. |

| E31 Redline: name, MIT license, public repository | done | | User decision 2026-10-18. The editor is **Redline** ("Redline - timing editor for osu! by C4P741N"; with a song "Song - Redline by C4P741N"; `Redline.exe`; About shows the tagline and https://github.com/c4p741nth/redline). MIT license. The decompiler output in `reverse/` (pseudocode and disassembly of the original exe) stays local only (`.gitignore`), so it is never published; the extracted tables it held moved byte-identical to `src/TimingAnalyzer.Core/coefficients.json` (embedded by Core, read by `reference/timing_analyzer.py`, a path change only). The public repository starts from one clean commit; the full history is kept in the private `c4p741nth/timing-analyzer-history`. Release builds: self-contained win-x64, without .pdb files and without the ffmpeg libraries ppy.osu.Framework.NativeLibs brings along (unused, LGPL). Checks: Release solution build 0 warnings; Core 19/19, Editor 172/172, Python harness tests OK; Judgement through the reference and the C# CLI still 284.998 / 136; headless About and title; the release exe launches with its title and closes. |

| E32 Menu bar, grouped toolbars, click selects, To playhead, shortcuts, remembered settings | done | | User review 2026-10-18 ("is the UX really good?"). **Menu bar** File / Edit / Timing / Settings / Help takes open, save, both copies, undo/redo, insert/delete, the per-line tools, metronome/follow toggles, Restore default settings, Keys and colours (F1) and About; the toolbars keep playback (Play / Pause, Follow, beat snap, speed, metronome + music volume), Auto-time (mode, BPM box, offset and Apply... only while a proposal waits) and Shift. The song title line, the All / Selected scope box, the "1. xxx ms - xxx BPM" proposal list and the long "found x sections" description are gone (status line: `MultiTimingProposal.Summary`). Every button, box and drop-down is 28 px, controls centred, groups 20 px apart and wrapping whole (a rule at a line start looked like a stray bar). **Table:** a click only selects (the playhead stays), a double-click jumps. **To playhead** (button, Ctrl+Shift+P) moves the selected red lines by primary line → playhead, one undo step; shifts always act on the selection. **Shortcuts:** Ctrl+O, Ctrl+Shift+O, Ctrl+S, Ctrl+Shift+C, Ctrl+Shift+N, Ctrl+T, Ctrl+Enter, Ctrl(+Shift)+←/→ 1 (5) ms, M, F, F1. **Settings** (`EditorSettings`, `%APPDATA%\Redline\settings.json`): volumes, metronome, follow, speed, beat snap, auto-time mode, table tab, window size / maximised, saved on close and applied through the view model's own setters (out-of-range values ignored); a missing or broken file gives the defaults. Headless real window (settings pointed at a temp file): 19 checks pass (menus, About, F1, Ctrl+Shift+P, Ctrl+→, Ctrl+Shift+←, M/F, To playhead, click keeps the playhead, double-click jumps, settings saved, back after reopening, Restore defaults); Skia screenshots at 1280×720 and 900×500 with a proposal pending checked by eye (first run found Follow past the edge at 1280 and the Auto-time row hidden at 900×500). Editor 174/174, Core 19/19. |

| E33 Auto-time range, paste, + / − / ✓, To playhead removed | done | | User request 2026-10-18 after a crowd of rebellion - Ill (user's timing 455@284, 57496@220, 131722@142, 169726@220; whole-song Auto-time 455@284, 58861@220, 131888@189.322 and a false ramp 202/209/220 to 158798). **Audio check** (cached onset envelope, baseline-subtracted beat evidence): 284 and 220 confirmed; the 142 part is real (z 2.0, 189.3 = 4/3 of 142 scores 0.96) but the map's 131722 sits 44 ms late on its drums (best phase 131678, z −0.46 → 2.00), and its 169726 sits 19 ms late (the 220 grid fits from 169706/169707); the last part is 220 (z 1.21 vs 146.67 1.08). The 284 → 220 change: 284 holds to 57 s and 220 from 57 s, so 57496 is right (Auto-time's 58861 is a bar late). **Auto-time range** (`RangeTiming` in Core: the multi-BPM analyzer on the slice of the onset envelope, absolute times, whole-BPM pass for a single line; `RangeEdit.Replace`: the red lines inside give way, the line in effect at the end continues from its first beat after it unless that copy would hold under a beat or the last new line already has its grid). Highlight with Shift+drag (also starting on a red line, which is not grabbed) or Shift+←/→ (beat snap steps from where the Shift steps began); Esc clears; Ctrl+R / right-panel button; BPM box locks one line, drift modes give drift lines. `timing-eval range-section` (one reference section per range, ≥ 10 s, trimmed 0.5 s; aligned 10 ms recall): on sections where whole-song timing hit under 50 %, slice 0.30-0.66 vs whole 0.09-0.28 (single-BPM detector on the slice 0.26-0.64); overall about equal (A hold 0.803 → 0.824, D hold 0.789 → 0.768). `timing-eval range` (± 15 s around reference tempo changes) was worse than whole-song (A hold 0.580 → 0.368): highlight one tempo part, not a change. On Ill the range 131.5-169.5 s gives 131678@142 and the 220 grid continues at 169707 — where the audio puts both. **Paste** (Ctrl+V, button; Ctrl+Shift+V replaces all after a confirm): red rows join, same time replaces, green rows skipped and counted. **+ / − / ✓** replace Insert / Delete / Apply fields beside the fields; Edit menu "Set timing point here" (Ctrl+P). **To playhead** button, menu item, Ctrl+Shift+P and `MoveToPlayhead` removed (user: Follow and double-click cover it). Headless real window on Ill with the real audio (silent): 22 checks pass (Shift+drag range, Shift+drag from a red line, Auto-time range → one 142 line at 131678 with 220 continuing at 169707, Shift+→ ×15, Esc, + / ✓ / −, Ctrl+V and Paste, click keeps / double-click jumps); the first run caught a range starting at 131.0 s putting the line one 142 beat early (131255: the first beat inside the range), hence the check at 131.5 s; E32 harness 17/17 after dropping its To playhead checks. Negative controls on `RangeEdit` (copy under a beat, no same-grid check) each fail the range test. Editor 176/176, Core 20/20. |

| E34 Tempomap: new name, synthetic fixtures | done | | 2026-10-18: GitHub suspended the account that hosted github.com/c4p741nth/redline (reason not yet known to us; the user saw only a terms-of-service notice). The name Redline is shared with RedLine Stealer, malware spread through GitHub release zips with an .exe inside, the same shape as this project's releases, so the editor is now **Tempomap** (user's choice; no malware or osu! tool by that name found): `Tempomap.exe`, title "Tempomap - timing editor for osu! by C4P741N", `%APPDATA%\Tempomap`, About Tempomap; `AppInfo.Repository` points at c4p741nth/tempomap (set it to wherever the code is hosted next). The three beatmaps by other mappers in the test fixtures are replaced by synthetic ones from `tools/make_fixtures.py` with the same red-line counts (48 / 27 / 1), CRLF without BOM, many BPMs, green lines and Unicode metadata; all tests pass unchanged apart from the expected names. Backup of every branch before any history rewrite: `D:\GitHub\timing-analyzer-backup-2026-10-18.bundle` (verified). Not done: removing `reverse/` (50 decompiled files) and the three beatmaps from the local `history-full` / `history-main` branches; the rewrite was blocked by the permission check and is left to the user. Editor 176/176, Core 20/20. |

| E35 Check sections, tempo ratios, Fill ramp; osu!.db reader | done | | User request 2026-10-18 ("as little manual work as possible", options B + C). **Why a smarter detector alone will not do it:** on Camellia - Parallel Universe Shifter every one of the 11 steady sections' half tempo fits the onsets better than the map's BPM, so the octave is the mapper's convention, not in the onsets; on the 30 single-BPM songs 25 BPMs are exact (≤ 0.031 off), 5 double/half, 0 wrong; offsets 10-32 ms early on 5. **Check sections** (Core `SectionCheck`; Ctrl+K, right panel; violet bands, marked lines selected): fit = onset strength at the line's beats (strongest within ±3 ms, `ToleranceMs`; one sample per beat jumped 0.98 → 1.77 with a 1 ms move) minus the section's mean, over its std; marks a section of ≥ 8 beats when fit < 0 (weak) or the same BPM at another phase fits ≥ 1.0 better and ≥ 25 ms away (shift), or a ⅔ / ¾ / 4/3 / 1.5 / 2 ratio beats both by 1.0 (half tempo never offered). Thresholds from `timing-eval check` on the maps' own timing (every mark a false alarm or a map error, 1 059 sections): margin 0.5 / ≥ 5 ms / weak < 0.5 marked 0.57-0.80 per section, the chosen 1.0 / 25 ms / 0 marks 0.09-0.25 (1 of 30 single-BPM songs: Trigger, weak, −31 ms) and still marks Ill's 131 722 (−45 ms) and Parallel Universe Shifter's 283 730 @ 250 (+59 ms; 132 070 drops out at margin 1.0). **Tempo ratios** (`TempoScale`; ×2 ÷2 ×1.5 ×⅔ buttons, ×4/3 ×¾ in Timing → Tempo of selected lines): BPM × factor at osu! precision, times kept. **Fill ramp** (`RampFill`; Ctrl+L, right panel): one red line per beat between consecutive selected lines, BPM linear from one to the next, the beat count whose span fits the gap best and every beat scaled by the remainder, so it lands on the end; ramp lines omit their bar line (the map: 82 of 113). On Parallel Universe Shifter's ramps with the map's first ramp line and the line after: 290 of 790 ramp beats within 10 ms (37 %) vs 105 for Core's RampBridge given the same ends (it looks for multi-beat steps) and 86 for a plain switch; full on the 5 ramps with no hold inside. Headless real window on that song (copy of its map and audio): Check marks only 283 730 of 410 lines and selects it; ÷2 / ×2; deleting the 111 → 175 ramp's lines and filling its parts (ends + the two holds + the 141 → 145 jump) writes all 56 of the map's lines within 10 ms and 1.5 BPM; Ctrl+Z restores; 10/10 on four runs after closing tooltips a jumping headless pointer left open over the next button (they took the click). **`tools/osu_db.py`**: ranked status from osu! stable's own osu!.db, read only, no osu! API (version 20260924: 5 987 maps, ranked 4 892, loved 738, pending 276, unsubmitted 76, qualified 4, approved 1; 3 306 ranked/loved mania). Not kept: re-analyzing whole-song sections after Auto-time (TODO). Editor 180/180, Core 21/21; held-out multi-BPM scores unchanged. |

| E36 Octave model: measured as automatic, kept as a hint | done | | User chose option A step 1 ("small model first, then a neural network") and the rule "equal or better on every set" (My Dearest as the example). Training: `tools/osu_db.py` + `tools/octave_pairs.py` pick one consensus map per ranked/approved/loved song folder in osu!.db (1 264 songs, the 156 evaluation folders left out); `timing-eval features` gives each whole-song multi-BPM section of ≥ 10 s inside one map section 15 features (Core `OctaveFeatures`: log2 BPM, best-phase fit and onset-peak hit share at ×½ … ×2) and the map's ratio: 1 161 learnable sections of 1 073 songs (1 020 of them one-section songs). `tools/octave_train.py` (scikit-learn 1.9.1 in .venv only): song-grouped 5-fold, keeping the BPM right on 77.0 %, logistic margin 0.2 90.7 % (167 fixed / 8 broken), boosted trees 91.5 % but 31-35 broken; held-out evaluation sections 79.2 % → 86.0 % (28 / 6). A BPM-band rule alone (×2 < 120, ÷2 > 240) gets 83.9 % there. Exported as `OctaveModel.cs`, applied by Core `OctaveSelector`. **As an automatic pass it fails the rule:** per set, margin 0.2 lowers A hold 0.787 → 0.774 and C tune 0.740 → 0.698, 0.5 lowers C tune to 0.713, 0.8 lowers D tune and E hold (gains up to Miss Tail 0.00 → 0.90, Brain Power 0.74 → 0.96; losses Setsuna Trip 0.92 → 0.07 and Fractured Angel 0.92 → 0.74, songs that switch octave between sections and come out as one tempo, Sigrdrifa 0.43 → 0.01 on already wrong sections); My Dearest unchanged. **Kept as a hint in Check sections** (`SectionMark.MapRatio`, margin 0.8 = `OctaveSelector.HintMargin`): `timing-eval octave-hint` on the maps' own red lines 18 hints in 696 sections (2.6 % false alarms; 0.2 gives 10.9 %), on Auto-time's lines 12 of 19 hints point at the map's BPM. Headless window: Rebellious exorcist auto-timed at 375.999 → "maps usually write ÷2 (188 BPM)", timing untouched until ÷2 is clicked; Tsukinami (120.01, map 240) gets no hint at that margin. Editor 180/180, Core 21/21. |

| E37 Drop to open, ❮ step ❯ shifts with 1/16 and 1/32, move timing point here | done | | User request 2026-10-19: shift by 1/16 and 1/32 beat; a way to put an existing red line where the yellow line stands ("set timing point here": + only adds a new one); drag and drop a song instead of only Open audio; and the shift amounts as drop-downs, "< 1/32 > beat" and "< 5 > ms", with fewer buttons. **Shift** row: ❮ [step] ❯ beat and ❮ [step] ❯ ms (4 buttons and 2 drop-downs instead of 12 buttons); beat steps 1/1, 1/2, 1/4, 1/8, 1/16, 1/32 (`TimingEdits.ShiftDivisors`; powers of two, so exact), ms steps 1, 2, 5, 10, 20, 50; the status reads "+1/32 beat"; both choices are remembered (`EditorSettings.ShiftBeatDivisor` / `ShiftMs`, defaults 1/4 and 1 ms). Ctrl(+Shift)+←/→ still shift 1 (5) ms. **Move timing point here** (⇥ beside ✓ + −, Edit menu, Ctrl+Shift+P): E32's `MoveToPlayhead` restored — the selected red lines move so the one the fields edit lands on the playhead, keeping their spacing, one undo step, refused across an unselected line (E33 had removed it as covered by Follow and double-click; the user now asks for it by name). The Edit menu's Ctrl+P item is now "Add timing point here", so the two read apart. **Drop to open:** a `.osu` or an audio file (`EditorViewModel.AudioExtensions`, the Open dialog's list) dropped anywhere on the window opens as File → Open does, a beatmap first when several files come; anything else shows no drop and only explains what can be dropped. The meter box gets `MinWidth=0`: Fluent's 64 px least width ran it past its 56 px column up against ✓. Headless real window (Skia, BASS silent; synthetic map beside a generated WAV): 48 checks pass — drag effect None for a .txt and Copy for .txt + .wav + .osu, dropping them opens the .osu with its audio; 4 buttons + 2 drop-downs; clicking ❯ at 1/32 moves 5000 → 5015 (480 ms beat), ❮ ❮ → 4985, ❯ at 1/16 → 5015, ❮ at 5 ms → 5010, Ctrl+→ → 5011; ⇥ and Ctrl+Shift+P move the line onto the playhead with its BPM, refused past the next line; Ctrl+P still adds; every new control inside the window and its panel at 1280×720 and 900×500, Time / BPM boxes fit "354000" and "189.322"; the steps saved on close and shown again after reopening; screenshots checked by eye (‹ › were too small, hence ❮ ❯). Negative control: without 1/32 in the allowed steps 4 tests fail. Editor 187/187, Core 23/23. |
| E38 Auto-time on songs over 10 minutes | done (not committed) | | User request 2026-10-19 ("it should work for every song"). The 10-minute cap came from the original exe, whose FFT tables held 2²⁰ points (docs/ALGORITHM.md); Core's `Fft` sizes itself to the input. `CoreTiming` no longer checks the length in Detect (whole song), DetectMulti, DetectBeatModel or DetectDrift; Auto-time range never checked it. `Analyzer.Analyze` keeps the cap, because it is the parity entry and the original's behaviour (GoldenTests). The eval tool's `run` no longer skips songs over 10 min, so its set D numbers from now on include the two RoquiRa songs instead of counting them as 0. Editor path through a scratch harness (CoreTiming + BeatModel compiled in, our decoder): Raphiiel - RoquiRa (10.78 min, both D hold maps): single 183.000 in 2.6 s; Normal 2 red lines in 6.5 s, aligned F10 0.765 against the 9-line reference (was "longer than 10 minutes"); Beat model 144 lines 0.724; Drift 4 444 lines 0.517. The same song twice (21.56 min, FFT 2²¹): every mode answers, Normal 11.6 s. Peak working set grows with length, as it always did: 2.0 GB at 6.76 min, 3.3 GB at 10.78, 5.9 GB at 21.56 (the decoded song, the onset filter bank and the beat model's mel; not measured further). Editor 187/187, Core 23/23. Built as Tempomap v20261019.1 (Phase 4 status, Last stop). |
| E39 Triplet-level BPM on one-tempo songs | done (not committed) | | User report 2026-10-19: Meganeko - Judgement, one tempo at 95, came out as 85 red lines. The original detector says 284.998 (the triplets of a triplet-feel song; parity keeps that), a one-tempo answer passes it through untouched (Set B guard), and then the beat model's lines (mostly ~190, F10 0.43 against a 95 line) won the per-song selector because the 285 grid agreed with them on under half its beats. The onsets back 95: best-phase fit 2.56 at 95, 1.98 at 190, 1.35 at 285 (11 of 12 windows of 30 s favour 95). The octave selector cannot reach it (its ratios stop at ½). New `MultiBpmOptions.TripletRatio` (Core `MultiBpmAnalyzer.Triplet`, one-tempo answers only): at 240 BPM or more, onsets folded at three beats; when the stronger of the other two beats peaks at most 0.5 of the strongest, the BPM is divided by 3 and the line moves to that beat (whole-BPM snap within 8 ms). Chosen with `timing-eval triplet`: on 1 264 training songs it fires on Pictured as Perfect (map 95 for 285) and Black Key Etude (map 210 for 315: 105 instead of 315), on none of the 203 evaluation or 126 validation songs; the nearest map it would break is Fleshgod Apocalypse (0.628 at 250); below 240 Veil Of Maya - Mikasa (a 220 map) gives 0.386, hence the floor. `timing-eval run` on the evaluation sets: 0 of 218 lines change. Judgement: one red line at 95 (F10 1.000 against a 95 line), the model is no longer chosen; Pictured as Perfect 0.500 → 1.000, Black Key Etude 0.401 → 0.668. Core test with a synthetic triplet envelope (and an even one and a 220 one that stay). |
| E40 Memory and the playhead after a seek | done (not committed) | | User report 2026-10-19: too much RAM; the yellow line sometimes lags and jerks. **Memory**, every result bit-identical (SHA-256 of envelope, autocorrelation, mel, beat probabilities, drum wobble, analyzer lines and 400 waveform queries on three songs; parity 45/45 vs the original exe; evaluation run 0 of 218 lines changed): the onset envelope runs all its causal filters sample by sample and keeps only the 1 ms samples (no song-length buffers); `Fft` reuses one twiddle table per size (bit-identical: the stage stride is a power of two), cached up to 2^16 (the beat model's mel built a fresh one per 10 ms frame: 1 GB of garbage per 5 minutes); `DrumWobble` reuses its buffers; `WaveformPeaks` starts at 32-sample blocks and reads the song's samples below that (7 MB instead of ~235 MB on 5.5 minutes); ONNX Runtime without its CPU arena (~330 MB kept) and with idle workers sleeping. Peak working set of open + Normal Auto-time: Judgement 5.5 min 2 019 → 465 MB, RoquiRa 10.8 min 3 474 → 815 MB; Normal there 6.5 → 4.5 s. **Playhead:** a real-window harness (MainWindow, GPU, BASS at volume 0) showed smooth frames for playback, ←/→ and 1 087 red lines in both the old and new build (p99 ≤ 14 ms at 144 Hz); during Auto-time frames halve to ~60 fps (analysis load). What did misbehave: after a seek or Play the output is silent ~70 ms (BASS starts a fresh graph in 48 ms; the engine reports the audible position), while the head extrapolated from the seek, ran up to 60 ms ahead of the sound and then crawled at ~⅔ speed for ~300 ms. `PlayheadClock` now holds at the seek until the engine reports the sound moving (the view model reads the engine every frame meanwhile): with the real engine the head stays within 0.7 ms of the sound after each of 10 seeks. Two follow tests assumed an engine that starts at once and now start it a moment later; a clock test covers the wait. Editor 189/189, Core 24/24. |
| E41 Auto-time range over a tempo ramp (Moonlit Occultation) | measured, not kept (not committed) | | User report 2026-10-21: Vanguard Sound - Moonlit Occultation (Blue Moon), 01:48:327-02:01 "goes up from 206 to 240, is the analysis wrong?". **Audio check** with onsets of its own (spectral flux of the FLAC, not our envelope): a smooth ramp of 42 beats from 01:48:326 (a 206 beat) to 01:59:651 (a 240 beat), accents every 6 beats 1688 → 1650 → 1615 → 1579 → 1548 → 1515 ms apart; steady 240 after that. On the 17 ramp beats with a clear onset: whole-song **Normal** (206, 213, 216, 220, 225, 233, 240) median 2.1 / max 5.1 ms, Drift 4 2.1 / 9.6, Drift 1 2.7 / 15.3; a straight 206 → 240 line would be 14.8 / 22.8. **Beat model** skips 11 of the ramp's beats (lines at 110-190 BPM): the beats in between peak at 0.30-0.49, under its 0.5 threshold. **Auto-time range** is wrong there: 01:48:327-02:01 → 214.5 / 230.669 / 245 (14 of 17 beats over 10 ms); to 02:02 → 213, then 119.268; 01:45-02:05 and 01:40-02:10 → 103 → 120. Causes, each checked: (1) half tempo: the original detector on the slice gives only ≈ 119.9 (status 16) or nothing, and the tracker searches ×/÷ 1.6 around that; the same slices tracked with a 206 or 240 anchor give 265 ms beats; (2) coarse steps: `RampBridge` needs a steady section on both sides, and a range starting on the ramp's first beat has none before it. Tried as off-by-default experiments: `MultiBpmOptions.AnchorBpm` (the whole song's detector BPM, `RangeTiming.WholeSongAnchor`, used only when the slice has no exact BPM) and `RangeTiming.Analyze(..., contextMs)` (context each side, lines inside kept); timing-eval `range` / `range-section` take `ranchor=1` / `rpad=ms` (options read from the 4th argument on, so put a placeholder third). On Moonlit, context 10 s + anchor gives every range the whole song's steps (max ~6 ms; only the 01:48:326 beat 1 ms before the range start is left to the line in effect). **Evaluation sets** (`range` around reference changes, `range-section` one-tempo sections; sets below the current code, counted by script, of 16): anchor 9 (range A tune 0.471 → 0.300, D tune 0.538 → 0.456; F 0.204 → 0.316); context 10 s 5 (range A hold 0.368 → 0.538, C hold 0.462 → 0.615, C tune 0.604 → 0.702, D tune 0.538 → 0.597, but D hold 0.517 → 0.476 and range-section C tune 0.813 → 0.747); context + anchor 6; context only when the slice has no exact BPM 7 (−0.001 to −0.042), the same with the anchor 7. None passes "equal or better on every set", so the editor is unchanged: its output on Moonlit (Normal, Beat model, Drift 4/1, six ranges, envelope, tracked beats) is byte-identical to before. Answer for the user: whole-song Normal (or Drift 4) times this ramp; Auto-time range gets none of the six ranges tried right (01:40-02:10 too: half tempo). Core test `ARangeThatStartsOnARampGetsItsStepsFromTheContext` covers the context option. Editor 189/189, Core 25/25. |
| E42 Held ←/→ runs on, ❮ BPM ❯, Esc closes dialogs | done (not committed) | | User request 2026-10-23. **Held arrows** (Audacity-style): every OS key repeat used to call `StepSnap`, which seeks the audio (a rebuild of the BASS graph, ~50 ms) and waits for the engine, so a held key crept one snap tick per repeat. Now `EditorViewModel.ArrowDown` / `ArrowUp` (the window passes key-down, repeats and key-up): the first press steps by the beat snap as before; once the key has been down `ScrubSpeed.DelayMs` = 300 ms, every frame moves the playhead by `ScrubSpeed.MsPerSecond` (0.3 views per second at first, doubling every 0.7 s up to 4 views per second, within 300-120 000 ms/s), the sound is paused during the run and seeked once when the key goes up (playing on if it was playing), the view follows through its middle third, Shift+←/→ extends the range the same way; a key whose key-up never came (focus lost) is released by the window's `Deactivated` or after 2 s without a repeat. **❮ BPM ❯** (Shift row, `RepeatButton`s, hold to repeat; Timing menu; Ctrl+↑/↓, Ctrl+Shift ten steps; inside text boxes the arrows keep their job): `NudgeBpm` moves every selected red line to the next multiple of the step (0.001 / 0.01 / 0.1 / 1, default 0.01, saved as `EditorSettings.BpmStep`) at osu! precision, time unchanged (142.997 + 0.01 → 143, not 143.007); a run of nudges within 1.5 s on the same lines is one undo step (`UndoStack.ExtendLast`, `Version`). **Esc** closes the Keys, About and confirm windows (`CloseOnEscape`, tunnel; Cancel in the confirm window). Editor 213/213 (24 new in `ScrubAndNudgeTests`, with a fake clock and engine: nothing before 0.3 s, never slows down, one seek on release, both ends, stuck key, range, view, undo merging). Headless real window (`MainWindow`, recreate.ogg, BASS silent): Esc closes all three dialogs and still clears the selection in the main window; the two BPM buttons exist, ❯ → 143.01, ❮ ❮ → 142.99, Ctrl+↑ → 143, Ctrl+Shift+↑ → 143.1, one Ctrl+Z → 143, Ctrl+↑ inside the BPM box does nothing; holding → for 2.5 s: one 17 ms step, nothing for 0.3 s, then 30.8 s of song covered (5.3 → 26 s/s), the head stays where the key went up and the engine is there. |
| E43 Auto-time on the waveform's edge and on a bar line | done (not committed) | | User report 2026-10-23: after Auto-time the offset needs "+1/16 or +1/32 of a beat" by hand and sometimes "-x beats" because it does not start on the bar. **Why +1/16-1/32:** the original's offset is the peak of its onset function minus 28.7 ms (docs/ALGORITHM.md); that function looks ahead through its smoothing, so on a sharp hit the peak is only ~10 ms after the hit's first sample and the offset lands 15-20 ms before it. recreate.ogg (the user's timing 143 BPM @437, 180 @49108, 143 @55108; the music starts from digital silence at exactly 437 ms): the onset peak convention sits -20.6, -18.4 and -20.8 ms from his three lines, and a steepest-rise-of-log-energy edge detector (`EdgeAlign`) sits -0.2, +6.0 (9 beats) and -0.2 ms from them. **EdgeAlign:** `LogRise` (energy of 2 ms windows smoothed over 3 ms, ln difference over 4 ms) and `SongLag` (median edge - onset peak over the 150 strongest peaks 60 ms apart; clamped to 0-28 ms, 18 ms when under 12 peaks): 18.7 ms median over the 161 songs of the three evaluation lists (quartiles 13.7-20.7, min -7.3, max 23.7; the same 18.7 on the 91 of the multi-BPM and ranked lists alone; `timing-eval edge-lag`), 17.7 on 13 of the user's own maps, 19.7 on recreate; the same measure on each map's own grid (stronger half of the beats) differs from `SongLag` by 3.1 ms on average (a constant 18.7 would differ by 4.3). The maps themselves sit on the old convention (the onset peak is 2.1 ms before their lines on average and the edge 14.0 ms after them; the user's 24 sections from his own earlier maps 2 ms after the peak), so a ranked-map convention and the user's by-ear one differ by ~14 ms: **Settings → Auto-time on the waveform's edge** (on by default, saved) turns the shift off. `CoreTiming` adds the lag to `Detect` (locked BPM, Auto-time section, Fit offset), `DetectMulti` (analyzer and beat-model lines), `DetectBeatModel`, `DetectDrift`, `DetectRange`; Snap to onsets searches around the line's peak (line - lag) and answers on the edge; Check sections judges each line in whichever convention fits it better, whatever the setting (both are in use: judged on the peaks alone his own three lines were marked weak at 437 and 55 108, with both conventions no line is marked); the original detector (CLI, parity, eval) is untouched. **BarStart:** the beat model's second head (downbeat, trained with the first, ignored until now: `BeatModel.Activations`) tells mappers' bar starts: on the 143 held-out reference maps with a 4/4 first section of 24+ beats (`timing-eval bar-start`) its best phase of the map's grid is the map's first red line's phase in 133 (93 %; a margin test did not separate right from wrong, so only silence and ties are refused). `BarStart.BeatsToBarStart` moves the first line by whole beats to the earliest beat with onset support (a peak within ±25 ms of 0.2 of the median, not before 0 ms) on that phase: the map's first red line itself in 91 of 143 (64 %; on the first 82 maps 59, variants of the support share 0.1-0.35 and of 0-3 beats of tolerance 54-60) against 22 (15 %) for the offset as it was; the rest differ by whole bars (the mapper started a bar later or earlier). **Settings → Auto-time starts on a bar line** (on, saved). End to end (`timing-eval auto-time`: `CoreTiming.DetectMulti` as shipped, with the edge lag, bar start, phase and halving, against the original's way, 163 songs of the three lists): first line within 0.2 beat of the map's first red line 43 → 79 songs (the lag taken off); on the 62 songs where Normal gives the map's one BPM the line against the map's grid moves from a median -1.9 ms (quartiles -10.1 / +2.1) to +18.0 (+9.2 / +24.2): the edge convention is ~18 ms after what ranked maps by other mappers use (an earlier run of the same kind before the phase pass: 92 songs, first line 23 → 48, offset -1.7 → +15.1). The status line says how many ms and beats were moved. Core 34/34 (9 new: a synthetic kick train whose detector offset is 8-26 ms early and lands within 3 ms with the lag, quiet and loud hits, silence, the bar-start cases). |
| E44 Beat-head phase for a known BPM, halving a high tempo | done (not committed) | | User question 2026-10-23: "will Auto-time give what I got on recreate.ogg (143 @437, 180 @49108, 143 @55108), or better?". **Before:** Normal one red line, 285.993 BPM @ 118.8 (the 8th-note octave, and 101 ms from his 8th-note grid: the fold locked on the 16th off-beats); Beat model 169 lines at 163-286 BPM; Drift 8 a 286 grid; with 143 typed in the BPM box the whole-song offset was 122 (his grid 17 mod 419.6) and his first section folded +209 ms (half a beat off: over his first 48 s the onset strength at his kicks is below the off-beat 8ths, `SectionCheck` fit -0.54 at his line, 1.89 at +190 ms), while sections 2 and 3 came out +3.2 and -0.9 ms. His line sits on the first sound (437 ms, from digital silence), so only the model knew: folded at his beat period the model's **beat head** peaks -20 ms from his line in sections 1 and 3 and -23 in section 2 (the onset-peak convention again), and its **downbeat head** folded at four beats peaks -18 ms from his line (peak/mean 11.8 and 16.5). **`BeatPhase.FirstBeat`:** the phase of a grid whose BPM is known = the beat head folded at the beat length (1 ms interpolation of the 10 ms frames, ±3 ms circular box), the first beat at or after the start. On 606 sections of 16+ beats of the 203 held-out reference songs (`timing-eval phase`), with the map's BPM given, against the map's own grid: the original's fold within 10 / 25 / 50 ms in 61 / 80 / 83 % (median error -2.7 ms, median |error| 7.3), the head 74 / 94 / 96 % (-0.6, 5.0); on the first 298 sections better at every confidence (head peak/mean 2, 3, 4, 5, 6: 270 of 282, 261 of 271, 245 of 252 within 25 ms against 232, 226, 213); adding the onset fold as a refinement (±15-40 ms) or summing both folds was worse than the head alone (68-69 % within 10 ms). Used in `CoreTiming.Detect` (BPM box, Auto-time section, Fit offset), `DetectRange` with a BPM, and in Normal for each section of 24+ beats (`BeatPhase.AlignSections`: moved to the nearest beat of the head's grid only when that is 0.2 beat or more from where the analyzer put it, never past its neighbours). **Normal, all 10 evaluation sets, 202 songs** (`CoreTiming.DetectMulti` with the edge lag and bar start off, as the evaluation scores it; `timing-eval normal-variants`; aligned F10 baseline → phase): A hold 0.809 → 0.847, A tune 0.755 → 0.811, B hold 0.956 = 0.956, B tune 0.955 = 0.955, C hold 0.693 → 0.799, C tune 0.741 → 0.794, D hold 0.773 → 0.825, D tune 0.742 → 0.803, E hold 0.553 → 0.567, F hold 0.608 → 0.681 (plain F10 is equal or better on all ten as well, e.g. C hold 0.556 → 0.659, F hold 0.434 → 0.525): **no set worse**, 8 better; 54 songs change, 44 better and 10 worse (M1LLI0N PP 0.695 → 0.560, Ungrateful 0.740 → 0.684; cewer - thanks pat 0.020 → 0.477, Miss Tail 0.000 → 0.596, Camellia - TremENDouS 0.300 → 0.774). Run again through the repo tool (`timing-eval normal-variants`, each audio file once, 163 songs, so a song in two sets counts in its first): A hold 0.809 → 0.847, A tune 0.755 → 0.811, B hold = 0.956, B tune = 0.955, C hold 0.721 → 0.812, C tune 0.717 → 0.793, D hold 0.761 → 0.825, D tune 0.766 → 0.795, E hold 0.560 → 0.584, F hold 0.578 → 0.658; 41 songs change, 34 better, 7 worse. The 0.2-beat floor is why: without it 106 songs changed (68 better, 38 worse; M1LLI0N PP 0.951 → 0.579, IRIS 0.752 → 0.592) for about the same total gain (+10.7 against +10.2 of aligned F10 summed over songs); the 113 songs whose largest move was under 0.05 beat went 6 better / 14 worse, the 37 whose largest was 0.35-0.5 beat 30 better / 2 worse (+8.3): the head corrects a half-beat lock, and below that the analyzer's start and BPM, fitted together, are as good. **Halving:** `BeatPhase.AlternateBeatRatio` = the beat head folded at two beats, second beat / first. Over the 78 one-tempo answers of the evaluation sets: 0.00 Rebellious exorcist, 0.06 and 0.07 Ragnarok, 0.09 Dusk (all four maps at half the answer), then 0.37 Setsuna Trip (the map at the answer), 0.52 a map at double, 0.53 VIVIDVELOCITY (half), 0.70 and above. A one-tempo answer of 200 BPM or more with ratio 0.2 or less is halved (the head's phase at the new period); from 240 BPM with 0.2-0.6 the status says the map may be at half. In the editor's Normal Rebellious and Ragnarok already come out as the model's red lines at 188 / 234; Dusk changes (aligned F10 0.668 → 1.000, B tune 0.955 → 0.977), no other song. **recreate.ogg now:** Normal still gives one line at 285.993 (alternate beat 0.51: between Setsuna's 0.37 and VIVIDVELOCITY's 0.53 no threshold passes "equal or better on every set", so the status only hints: "the map may be at half of it; ÷2, then Fit offset"); the first press of Fit offset on his three sections placed 93 ms late (530@143, 49200@180, 55200@143) gives 437, 49104 and 55108 (his 437, 49108, 55108); the per-section locked BPM gives 436.7, 49104.7 and 55107.7 before the edge lag (-0.3, -3.3, -0.3 ms from his lines) and 20 ms later with it. Not found by itself: the octave (143) and the 6 s 180 BPM section (Auto-time range over it gives 180 @ 49 092 → 49 112 with the lag; the 143-grid evidence there is z 0.25, the 180 grid 1.65). Core 41/41 (7 new in `BeatPhaseTests`); `timing-eval` gained `edge-lag`, `phase`, `bar-start`, `octave-beat`, `normal-variants` and `auto-time` (`AutoTimeChecks.cs`; the project now compiles in `CoreTiming` and `BeatModel` and references ONNX Runtime, already approved, and copies the model). |
| E45 osu! stable audio audit and calibrated copy | done (automated; real-song listening pending) | pending user approval; base 821a2f6 | Decoder/output probes and actual user recordings in `OSU-AUDIO-TIMING.md`. Tempomap synthetic playback within 0.05 ms; stable captures vary. The user chose fixed -33 ms after comparing -33/-36 controls. Synthetic calibration generator and stereo meter added; no Core/analysis/playback change. The initial separate conversion dialog is superseded by E46. |
| E46 Unified copy, live normalization, duplicate paste and Ogg import | done (automated; manual listening pending) | not committed (user request); base 821a2f6 | Clear analysis BPM/offset on open/drop; existing Copy/Ctrl+C exports -33 ms, private clipboard data keeps original times internally; separate Copy to osu! UI removed. Full-audio longest-held BPM controls visible normalized greens including main x1, retained authored effects and save/reopen. Red/green duplicates survive paste/undo/redo, same-kind overlaps render orange, first red controls playback/snap. Shift adds 1/64. `AudioImport` prepares adjacent Vorbis q6 before decoding, protects sources/unrelated files, reuses source-hash sidecars and kills/cleans cancelled conversion; `.osu` AudioFilename is updated on save. External ffmpeg/ffprobe required, no new packages. Release build 0 warnings/errors; Editor 235/235, Core 41/41, Python 10/10; real MainWindow and actual conversion harness 81 checks at 1280x720/900x500, including external text paste and Copy with 553 selected rows. Disabled-copy-shift UI control fails at the real Copy click; restored bytes verified by SHA256. |

| E47 Standard Release rebuild and generated-file cleanup | done | not committed (user request); base 821a2f6 | User closed the old App and requested standard build/cleanup. App Release rebuilt normally with 0 warnings/errors. Removed 7 obsolete `bin/Phase11` folders, Debug outputs, redundant alternate builds/staging, generated integration fixtures and decoded PCM buffers: 48 verified targets, 1,800 files, 1,978,670,472 logical bytes (1.98 GB). Every deletion stayed inside the workspace and contained no tracked files/reparse points; scripts, measured logs/JSON, synthetic calibration assets, environments/caches and the release zip were retained. Release zip SHA256 verified; post-cleanup Editor 235/235 and Core 41/41 pass. Current executable: `src/TimingAnalyzer.App/bin/Release/net10.0/win-x64/Tempomap.exe`; `artifacts/dev` was redundant and removed. |
| E48 Timing-point workflow and navigation | done (automated; desktop acceptance pending) | not committed (user request); base 821a2f6 | Ctrl+P adds red and selects BPM; Ctrl+G adds green and selects SV from every tab. +/Insert follow All/Timing vs Inherited. Fixed +, minus, move toolbar; Enter/Tab/blur saves, Esc cancels, invalid Enter keeps focus; list focus restores transport, playback does not redirect a field target. Green Time/SV/move/delete/undo supported; automatic normalization rows remain. Auto-time result actions precede normalization and Ctrl+Enter works in Offset. Seek start/end icons and Home/End seek and reveal boundaries, including playing with Follow off. Original-source UI control reproduced old behavior; SV inverse-factor mutation fails its regression and restores by SHA256. Release 0 warnings/errors, Editor 241, Core 41, new UI 132, prior workflow 81 checks pass. Initial preview retired by E49; current executable is the normal Release path. |
| E49 Standard E48 rebuild and duplicate-output cleanup | done | not committed (user request); base 821a2f6 | User closed the old App and requested a normal build plus removal of separated copies. Release App 0 warnings/errors; App/Editor SHA256 match the tested E48 preview. C# 282/282 pass. Removed 8 generated build targets, 457 files, 998,587,067 logical bytes after workspace/tracked-file/reparse checks. Normal exe/model/native DLLs verified after deletion. Retained source/harness, baselines, logs/TRX and preview images. No product-code or version changes. Current executable: `src/TimingAnalyzer.App/bin/Release/net10.0/win-x64/Tempomap.exe`. |
| E50 Modern workspace and remembered appearance | done (automated; desktop acceptance pending) | not committed; base 567dcc8 | Ink/mint Dark and white/teal Light palettes, immediate Dark/Light/System picker in the branded header, remembered with backward-compatible Dark default. Grouped tool surfaces, point inspector, adaptive waveform/grid/markers/playhead, song header and empty-state hint. Fluent primary-class collision fixed so mint buttons use dark ink; template/hover contrast checked. Size accounting keeps waveform/table usable at 900x500. Release 0 warnings/errors; C# 282, UI 342 checks covering both themes at both sizes; rendered previews inspected. Disabling persistence and picker application each failed its real path, then exact source hashes restored. Normal Release matches tested DLL hashes; scratch compiled outputs removed. |
| E51 Inline timing controls, manual SV/Kiai and EOF transport | done (automated; desktop listening pending) | not committed; base 567dcc8 plus E50 | New five-bar app icon (7 ICO sizes, actual EXE payloads verified), fixed BPM/Offset/Apply group, volume percentages, 0.25 speed, point actions after Meter, green Kiai, typed repeatable BPM multiplier and Thai tool guide (F2). Redundant Copy normalized removed. User chose Manual SV default; auto mode is optional and its storage representation is undone with the mode. BASS EOF error 7 reproduced on Ogg/WAV: logical EOF keeps a valid paused graph, sample seeks clamp below length, replay/settings recover. C# 288, UI 510 checks pass; matched native seek cases 12: errors 6 before, 0 after, plus 3 EOF/settings/replay controls. Exact-source negative controls reproduce EOF and catch broken mode undo. Normal Release and tested App/Editor/Audio hashes match; temporary builds removed. |
| E52 Preserve typed BPM when rerunning Auto-time | done (automated; real-song acceptance pending) | not committed; base 567dcc8 plus E50-E51 | Editing the inline BPM after a previous proposal now also updates the locked BPM used by Auto-time, so only offset is fitted. Detector-filled values stay automatic; clearing the box releases the lock. Regression before: 5 focused failures; after: 10 pass. Actual Auto-time/CoreTiming clicks, repeat and Apply: 50 checks at 1280x720/900x500. Pre-fix UI control fails on the reported path; exact fixed source restored by SHA256. Final C# 293 pass, normal Release 0 warnings/errors; normal/tested DLL hashes match. |
| E53 Shared app logo and Explorer refresh | done (user confirmed Explorer updated) | not committed; base 567dcc8 plus E50-E52 | Header uses the exact PNG payload of the 256px ICO frame; generator writes both. One native EXE icon group, all 7 frames match. Added a Windows icon refresh helper; user confirmed the bird icon in Explorer changed to the mint mark. Normal Release 0 warnings/errors; headless shared-image and E52 workflows 54 checks. Old-header control fails, restored source hash and normal/tested DLL hashes match. Earlier C# 293 pass retained, not rerun for assets. |
| E54 TempoMap branding, concise docs and PR-only CI | done locally (Actions run after user push) | not committed; base 567dcc8 plus E50-E53 | UI, assembly/EXE metadata, templates and package names now use TempoMap. Normal output has TempoMap.exe/DLL/deps/runtimeconfig with exact case. README 469 -> 49 lines; focused user/development guides and docs index replace the mixed front page. User chose PR-only CI into develop/main; main PR retains package preview, develop push duplication removed. Release safeguards unchanged. C# 293, Python 10, headless UI 56 pass; normal Release 0 warnings/errors. Local links, branding, icon frames and tested DLL hashes audited; no remote Actions or release/package run. |
| E55 ArrowVortex/Tempora feature review | done (research; F01–F18 subsequently approved) | not committed; base 567dcc8 plus E50-E54 | REA 6.7/Ghidra 12.1.4 analyzed the supplied 2017 x86 binary and followed Find BPM string -> xref -> dialog constructor -> button handler; 5 evidence records, original SHA256 unchanged. Reviewed primary docs and public ArrowVortex beta/Tempora master sources, with version/license boundaries. Thai FEATURE-REVIEW has 18 optional IDs/checkboxes, examples, existing/partial features and priorities. Raw decompile stays ignored. No app code, build, tests or detector benchmark changed/run; E54 executable hashes retained. |
| E56 Upgrade U1: safe saves and original audio | done (backend; conversion UI is U9) | not committed; base 2777d9e | First backup retained per editing session, earlier .bak never overwritten, flushed same-directory atomic replacement. Original-audio opening no longer invokes ffmpeg/probe; Save retains mapset source reference. Optional converter accepts rate/quality (default 6), preserves source and commits output atomically. Native WAV/MP3/FLAC/Ogg last-tail seek passes; fixed Windows FLAC duration/seek rounding using decoded frame count. Editor 257 pass, original repeated-save guard was red; normal App 0 warnings/errors. Full F01-F18/B/C upgrade remains active in EDITOR-UPGRADE.md. |
| E57 Approved upgrade U2–U9 | done | not committed; base 2777d9e | Projects/recovery/dirty guard; bounded metronome/caches; cancellation; listening/anchors/tap; waveform layers/overview/measure rows; proposal audition/review; keymap/undo/copy profiles; explicit Ogg and osz. C# 313, Python 10, UI 131 pass; normal Release 0 warnings/errors, smoke DLL hashes match. A6 cleanup was refused by Codex's policy review, then run by the user on 2026-10-26 (0/36 targets left); see EDITOR-UPGRADE.md. |
| E58 Main-window controls restored | done | not committed; base 2777d9e | The Shift row is back under Auto-time (beat/ms/BPM steps with ❮ ❯, Ctrl+Alt+←/→ for the beat step; its Selected/All box was removed again in E61); Metronome stays visible below 1100 px as ♪; Loop and Play range sit on the waveform header; table header columns no longer collide; long tooltips are no longer cut to their key (6 of 15 were); F3 and preferences tab titles are normal size. Headless probe 185 checks, C# 313, Release 0 warnings. |
| E59 Windows, dialogs and themes | done | not committed; base 2777d9e | Menu at the top left, small logo at the right; shared styles/classes in Workspace.axaml and dialog helpers in MainWindow.Dialogs.cs; every dialog redone (main action in accent, Discard red); F3 as cards without long scroll; F1 keys page with chips and swatches; About with logo; Audio diagnostics no longer prints a raw record; ListBox frame/selection, NumericUpDown and tab titles fixed; canvas overlays follow the theme (CanvasPalette). Gallery of 18 windows × Dark/Light read; probe 185 checks, C# 313, Release 0 warnings. |
| E60 Startup prompt, overview, layout memory | done | not committed; base 2777d9e | Fixed a false "Unsaved changes" on a fresh start (remembered Auto normalize SV vs an empty baseline; IsDirty now needs an open workspace). Overview strip gets a gap and a frame that is not clipped; splitter invisible until hover; Timing tools open by default and remembered; waveform view, loop, pre-roll, alternate speed and table width now remembered; Expander themed. C# 315, probe 185, Release 0 warnings. |
| E61 Overview wave, toolbar heights, scope box | done | not committed; base 2777d9e | Shift row's Selected/All box removed (the window deliberately had none). Overview and measure-view waves used raw peaks and overflowed their strip on a loud song (peaks ~1.9); now `WaveformControl.PeakScale`, clipped, 8 px gap below. Playback card was 72 px against 50 px because Fluent's slider is 50 px tall; a −11 margin style makes all three cards 50 px and gives the waveform 22 px (347 px at 720). C# 315, probe 189, Release 0 warnings. |

| E62 Compare all: every Auto-time mode with an estimate | done (automated; desktop click-through pending) | branch feat-dev/auto-time-candidates | User request 2026-12-17: Auto-time lists every mode with a % to choose from. **Compare all** (new default mode; Normal stays the fast single path and the off switch) runs Normal, Beat model and Drift 1/4/8/16/32 (`CoreTiming.CompareModes`) and shows them in a list beside Apply, best first; Normal's answer is the proposal until another row is chosen, so Apply without a choice is unchanged. The % is `CoreTiming.ModelAgreement`: aligned F10 of the mode's grid against the beat model's beat peaks standing in for a map (no new scoring code). `timing-eval modes` (Linux, 163 songs, the Sound Chimera `audio.MP3` path fixed in the scratch list): correlation of estimate and real aligned F10 0.942 over 1 141 answers (after E66: both scored at osu! precision, as Apply writes them); mean |estimate - real| Normal 0.071, drifts 0.042-0.053, Beat model 0.069 after the list takes 0.09 off it (`BeatModelSelfBias`): its lines come from the same peaks, and uncorrected it read high by 0.094 on the 69 tuning-half songs, 0.086 on the 94 others. Picking the top row automatically would break the ship rule: every set gains (E hold 0.567 → 0.647, F hold 0.662 → 0.719, C tune 0.797 → 0.865) except **B tune 0.977 → 0.927**, so nothing switches by itself. Cost on a 240 s song: Normal 3.0 s, Compare all 4.9 s. Also `timing-eval line-position`: of the maps' 3 070 tempo changes (BPM change > 0.5 %), Normal (before E64) has a line at that BPM on it for 115, one beat early 34, one late 34, 2-4 beats off 98, none on a whole beat within 4 beats 2 789 (after E66's fix to the count; E/F maps with near-per-beat lines are 2 105 of the changes); the synthetic tracks of `artifacts/synth-multibpm` reproduce the one-beat placement. Editor 273/274 (the one failure is E63's), Core 42/42. |
| E63 Runs on Linux | done (window opened and screenshot on CachyOS/KDE Wayland) | branch feat-dev/auto-time-candidates | `tools/run-linux.sh [file]` builds linux-x64 into `artifacts/linux` and starts it (`DOTNET_ROLL_FORWARD=Major`: the machine has only the .NET 11 runtime); a file on the command line opens instead of the recovery offer; ffmpeg/ffprobe are looked up without `.exe` off Windows. The NuGet packages already carry the Linux BASS, ONNX Runtime and Skia libraries. `FileSafetyTests.FailedAtomicReplacementLeavesTheTargetAndBackupIntact` fails on Linux (it relies on Windows refusing to replace an open file); not changed. Playback, audio output and file dialogs were not exercised. |
| E64 Later red lines on a bar start | done (automated) | branch feat-dev/auto-time-candidates | Normal's red line at a tempo change was a beat early or late for 68 of the 281 changes it places (E62's `line-position`): the beats stay right, the bar lines do not. `BarStart.AlignLaterSections` moves each line after the first by one beat when the downbeat head over its section prefers that phase (the first line's `BarStart` rules: 16+ beats, downbeat 0.1, margin 1.02) and the beats around the change lose nothing the beat head hears (a heard beat gives way only to a heard beat within its ±3 frames) and gain only beats it hears. `CoreTiming.SectionsOnBar`, default on (off = before). `timing-eval sections-on-bar`, 163 songs: lines on the map's change 115 → 129, one beat off 68 → 54, 2-4 off 98 → 101, none near 2 789 → 2 786; aligned F10 no set lower (A tune 0.8110 → 0.8111, D tune 0.7821 → 0.7823, F 0.6610 → 0.6612, B 0.9557/0.9771 unchanged), 22 songs up and 4 down by 0.001 each, red-line count unchanged on every song. The synthetic tracks: on it 15 → 20, one beat off 6 → 1. Numbers are after E66's fixes. Four Core tests; removing the heard-beat guard fails the fill case. |
| E65 Restore pre-merge lines (Codex proposal 1) | tried, not shipped | branch feat-dev/auto-time-candidates (eval only) | `timing-eval unmerged-patches`: on Normal's multi-line answers, put the analyzer's lines from before the merge passes (`Diagnose().Unmerged`) in place of Normal's between two agreeing beats (each next to another agreeing beat), legal joins only. Hindsight ceiling (best single patch per song by the map), 163 songs: A tune 0.8111 → 0.8131, C tune 0.7980 → 0.8047, D tune 0.7823 → 0.7866, E 0.5668 → 0.5743, F 0.6611 → 0.6646, the rest within 0.0013; B none. Choosing by the beat head (higher mean activation on the grid beats and a larger share of its peaks within 10 ms, in both halves of the patch): 28 patches, 24 better by the map; every set up except A hold 0.8468 → 0.8170, all from Lorna Shore - To the Hellfire 0.607 → 0.004. That song's Normal grid is at half the map's tempo (765 beats against 1 513), where aligned F10's median shift is unstable: the patch moved it from -9 to +20 ms; unshifted, the patch is better (within 10 ms 0.458 → 0.467, precision 0.905 → 0.930). Not shipped: the ceiling is under 0.01 per set and the ship rule's metric fails on A hold. Worth more: a shift that is stable on half-tempo grids before any further choice by score. |
| E66 Codex review of E62-E64 | done | branch feat-dev/auto-time-candidates | Codex (read-only, through the codex plugin) reviewed `a08d356..e96ea14` and reproduced 10 defects; all fixed, with tests that fail without the fix: (1) `SectionShift` rebuilt the moved grid from a time divided back by the beat length, so rounding could skip the beat a move adds (a line moved onto silence) or reject a right move: indices now; (2) it treated beats up to 30 ms apart as one, so a heard beat could give way to an unheard one 20 ms away: a heard beat now gives way only to a heard beat; (3) choosing another row kept a BPM typed into the previous proposal as a hidden lock: dropped with the proposal; (4) when Normal found nothing, the first row skipped its mode's arrangement (Drift 1's bars) until chosen again: shown the same way; (5) `tools/run-linux.sh` was committed without its executable bit; (6) the % was scored on unrounded lines, Apply writes osu! precision: scored as written; (10) the scoring end excluded the beat model's last peak; (7) `timing-eval modes` counted a missing mode as 0 in a set's mean, (8) crashed and overwrote `modes-rows.tsv` with nothing to score, (9) `line-position` let a nearer line half a beat off hide a whole-beat match. Re-measured after the fixes (E62 and E64 rows carry the new numbers). Scoring at osu! precision moved Normal's set means by -0.008 (A hold 0.847 → 0.839) to +0.017 (D tune 0.782 → 0.799) against the raw lines. Core 46/46, Editor 274/275 (the Linux-only FileSafety test). |
| E67 Aligned F10 with a stable shift | done | branch feat-dev/auto-time-candidates | Aligned F10 removed one constant shift, the median of every map beat's signed error. When a grid is at half the map's tempo, half the errors sit half a beat away and the median can fall between the two groups and match nothing (E65: Lorna Shore 0.607 → 0.004 from a 16 s patch); with a skewed spread (one part of the song a little later) it leaves the tail out. `GridAgreement.AgreedShift`: the middle of the largest group of errors that fits in 20 ms, so every error in it lands within 10 ms; the smallest such shift on a tie. Tried first and dropped: the median of that group (IRIS 0.752 → 0.592: the window was off its centre). Same grids scored both ways (harness `shifts`, 163 songs): 25 songs up by more than 0.01 (AlphaOmega 0.798 → 0.995, Sound Chimera 0.731 → 0.982), none down by more than 0.01 (5 down by at most 0.005), B unchanged. **Numbers before E67 are on the old shift and not comparable.** New baseline (`normal-variants`, both = shipped Normal without the edge lag): A hold 0.849, A tune 0.837, B hold 0.956, B tune 0.977, C hold 0.809, C tune 0.820, D hold 0.850, D tune 0.824, E 0.586, F 0.695; halving and phase still help as before. Compare all's estimate now follows the real score with correlation 0.966 (was 0.942); Beat model's corrected estimate reads 0.007 low on average, so `BeatModelSelfBias` stays 0.09; choosing the top row would still lower B tune (0.977 → 0.949). E64 still lowers no set. E65 re-measured: choosing by the beat head now raises every set (A hold 0.8488 → 0.8498, C tune 0.8203 → 0.8259, E 0.5856 → 0.5922; 24 of 26 patches better by the map; none on B), so it passes the ship rule, but by at most 0.007 a set: not added to the product. Library test (user's FLACs; BASS on Linux cannot decode FLAC, converted to WAV with ffmpeg): the three whose length matches an osu! map score 1.000 (Cross Fire), 0.967 (NNRT), 0.938 (World's end loneliness; its 3 s slow-down of 160/140/118 BPM and the 8 s 180 BPM intro are missed) and Compare all lists Normal first on each; Scarlet Pinheel (no map): Normal 160 BPM, one line, the beat model's beats 15-22 ms before it all through (the edge lag), 87 %. Two GridAgreement tests (half tempo; a part 14 ms early), both fail on the median. |
| E68 Pre-merge lines back in Normal (Codex proposal 1) | done | branch feat-dev/auto-time-candidates | User decision 2026-12-17 after E67: ship E65. `PreMergeLines` (Editor) holds the measured logic; `CoreTiming.RestorePreMerge` (default on) applies it to Normal's multi-line answers, model wins included, before the edge lag; `MultiBpmAnalyzer.AnalyzeWithBeats` also returns the unmerged lines (no second pass). `normal-variants` with it on (E67 metric): A hold 0.849 → 0.850, A tune 0.837 → 0.838, C tune 0.820 → 0.826, D hold 0.850 → 0.851, D tune 0.824 → 0.828, E 0.586 → 0.592, F 0.695 → 0.697, B 0.956/0.977 and C hold 0.809 unchanged. One Editor test (restored where heard, unchanged where the merged grid is heard). Not tested: the switch's off path through CoreTiming (no App test project); `unmerged-patches` runs with it off. |
| E69 Drift against beat peaks (Codex proposal 2) | measured, eval only | base 2110bf6 | `timing-eval drift-check` compared Normal with Drift 4 and 8 on the same tracked beats. Only My Dearest switched. The E hold mean rose from 0.592163 to 0.608730. All other split means stayed equal. See the checks below for the offset and line-count risks. |
| E70 Linux FLAC | done locally | base d6eee76 | The waveform reader and playback engine now share the BASS stream opener. Linux loads BASSFLAC once for FLAC files. See [setup](AUDIO-IMPORT.md#flac-on-linux-x64). The previous reader returned error 41 even with the plugin beside it. Synthetic 16-bit and 24-bit FLAC decoded identically to WAV. Muted playback, seeks, speed changes, repeated opens and the installed desktop shortcut passed. The missing-plugin control reported the missing library and WAV still opened. |
| E71 Beat-guided tempo ramps | done locally | base 807624f | Normal checks both steady tempos against the beat model and searches for a gradual transition. See [E71 checks](#e71-checks). |
| E72 Two tempo ramps with a short ending | done locally | base 807624f with E71 | Normal can recover a second ramp after a steady middle section. See [E72 checks](#e72-checks). |
| E73 Check tempo levels in Normal | done locally | base 807624f with E71–E72 | [E73 checks](#e73-checks) cover slow plateaus and consecutive fast sections at the end. |
| E74 Preview the highest model match | done | base 41e569d | Compare all previews the leading score. [E74 checks](#e74-checks) explain the limits of this score on Yooh - RPG. |
| E75–E79 Short tempo changes and local model match | done | base 39bd5ba | Normal fits short steps and a closing slowdown. Compare all shows agreement near changes. [Checks](#e75e79-checks) |
| E80–E83 Slow sections and dense Beat model grids | done | base a99f662 | Normal checks the tempo on the section alone and verifies both joins. Compare all discounts extra Beat model lines. [Checks](#e80e83-checks) |
| E84–E89 Fast pulses and repeated tempo changes | done | base c899aa7 | Normal checks alternating beats and follows short changes through subdivisions. Compare all checks missed runs. Added local project regression checks. [Checks](#e84e89-checks) |
| E90–E93 Normal and alternative grids | done | base 2edba02 | Normal fits long regular steps and checks early returns to tempo. Auto-time previews Normal with distinct backups. Timing tools keeps the most used controls visible. [Checks](#e90e93-checks) |
| E94–E97 Fractional ramps and attack timing | done | base ece8956 | Normal fits gradual changes locally. Hits checks the actual offset. Live remains available for played drums. [Checks](#e94e97-checks) |
| E98–E102 Repeated kicks, short changes and BPM lock | done | base 3f6c496 | Normal follows drifting kicks and recovers short changes between steady sections. Steady keeps the original tempo. [Checks](#e98e102-checks) |
| E103 Short tempo changes across encodings | done | da985bc | Normal checks later return beats when extra peaks move the boundary. [Checks](#e103-checks) |
| E104 Multi-BPM pulse runs | done | a6fedbe | Check tempo ratios, stepped slowdowns and missed runs. Weight weak transitions in Compare all. [Checks](#e104-checks) |
| E105 Half and double tempo | done | a6fedbe | Show Beat and Grid separately. Rank backups by adjusted beat alignment. [Checks](#e105-checks) |
| E106 Stepped tempo changes | done | 8e629c8 | Recover short steady stretches and preserve the return phase. [Checks](#e106-checks) |
| E107 Variable tempo ramps | done | cf316e2 | Follow changes in acceleration and drum-led slowdowns. [Checks](#e107-checks) |
| E108 Waveform edge previews | done | base cf316e2 | Compare Normal with waveform edge on and off in the Auto-time dropdown. [Checks](#e108-checks) |
| E109 Absolute offset evidence | done | base cf316e2 | Compare sharp audio attacks before suggesting an offset. [Checks](#e109-checks) |
| E110 Automatic release versions | done | base cd57f0d | Keep PR previews separate from dated drafts. [Checks](#e110-checks) |

Status values: `todo`, `in-progress`, `done`, `blocked`.

## E110 checks

2026-12-19 · PR #16. Local builds show `dev`. Main PRs package a dated preview.
Release allocates the first unused Bangkok-day number across tags and drafts, skips an existing
commit and leaves publication and pre-release status to the maintainer. See [Release](RELEASE.md).

Windows, SDK 10.0.405. Release build passed with zero warnings and errors. All 388 tests passed
including the golden tests. Offline PowerShell version tests passed and rejected a UTC-only control.
Checked EXE metadata, README and SHA-256 inside or alongside the dev, PR preview and dated ZIPs.
Parsed both workflows and exercised version selection, pagination, duplicate commits, invalid
responses and draft arguments using offline fixtures. Live CI, attestation and draft creation
remain to be verified on GitHub.

## E109 checks

Normal now labels the offset closer to sharp attacks only when the two grids have
the same BPMs and differ by a constant shift greater than 10 ms (1 ms tolerance
for rounding). The status bar shows counts for both grids. The saved default,
red lines and model scores stay unchanged. A model score that allows a global
shift can no longer recommend one Normal offset over the other.

The check selects sharp rises from mono audio using the 6 ms energy test described
in E108, without using predicted beats, filenames or reference maps. In each half
require at least 12 rises, at least half within 10 ms of the leading grid, and a
lead of at least 20 percentage points. Both halves must favor the same offset.
The badge measures proximity to attacks only. Edge on itself uses waveform rises,
so this comparison favors that convention and cannot validate BPM or musical intent.

The 203 Linux comparisons reproduced E108's line counts, dropdown order for both
Normal entries, number of sets, first-line times, displayed scores and map metrics.
Both settings matched standalone results on seven inputs, with the same evidence
after reversing the default. All ten project checks matched E108. The badge appeared
on 31 rows, all Edge on. On these rows raw Grid F10 was higher for Edge off on 24,
higher for Edge on on five and tied on two. The other 172 rows had no badge.

M1LLI0N PP had 114/157 sharp rises near Edge on and 2/157 near Edge off. Shifter
had 60 rises in the first half but only five in the second, so it received no
badge despite a 47/65 versus 2/65 overall difference. My Dearest was excluded
because following the kicks changed the tempo map.

Core passed 87/87. Editor passed 300/301 with the known Linux locked-file failure.
All 24 MultiTiming tests passed. Disabling the evidence result and restoring the
old hint in an isolated copy failed the four new cases. Synthetic pulse trains
covered fixed tempo, abrupt changes and irregular intervals. The offset check
picked each of the two known offsets on 30 controls apiece and abstained on
60 conflicting or unrelated controls. These tests isolate the comparison logic.

The Linux desktop shortcut showed the label and counts on M1LLI0N PP. Switching
previews left the existing line untouched. Verified both x64 packages by checksum
and extraction. Windows execution and listening remain untested. The local
reports and screenshots are in `artifacts/local-e109/`.

### Next independent evaluation

Freeze the E109 build and thresholds before looking at new examples. Aim for ten
steady tracks, ten with changes (both abrupt and gradual), and ten with live or
drifting timing. Group multiple encodings, edits and maps of the same recording.
Check for overlap with known training and tuning inputs and flag any uncertain
provenance. Save audio-only predictions before opening references. Report coverage
and mistaken hints separately by group, alongside unshifted Grid, aligned Grid
and Beat, plus listening checks with hidden labels. Keep references with differences
of opinion separate. Once a recording informs a fix, use it for regression only.

## E108 checks

With the BPM box empty, Normal + alternatives shows both waveform edge settings.
The saved setting comes first even if the other has a higher model score. Both
remain available when the offsets differ by less than 10 ms or the model has no
score. Other backups keep four slots and skip duplicate grids. Each Normal row
shows the BPM range, line count, first red line and scores. Selection leaves
Settings and current timing untouched. One-line proposals keep an editable offset.

The two fits share the audio analysis, tracked beats and model outputs. Each uses
its own lag when joining local steps. Only Edge on can follow repeated kicks and
apply drum corrections. Before shift still means before the last drum correction.
In My Dearest, Edge on followed kicks with 55 lines while Edge off kept one line.

All 203 Linux inputs retained E107's default Normal line count, raw and aligned
Beat and Grid scores and fitted shift. The four Camellia tracks, My Dearest,
Dynamite and Billie Jean matched separate on/off runs line for line in both
preview orders. The ten project checks matched E107 and now verify the second
preview against a standalone edge-off run. One test input named audio.MP3 needed
its actual audio.mp3 path in the local Linux test list.

| Camellia input               | First line on / off (ms) | Grid F10 vs file on / off | Hits on / off |
| ---------------------------- | -----------------------: | ------------------------: | ------------: |
| M1LLI0N PP                   |              1815 / 1793 |           0.0000 / 0.9856 |      92% / 2% |
| Parallel Universe Shifter    |                995 / 976 |           0.0034 / 0.9347 |      80% / 5% |
| Electromagnetic Stealth Girl |              2735 / 2720 |           0.3642 / 0.9810 |      88% / 2% |
| OOPARTS                      |              3999 / 3978 |           0.4425 / 0.3478 |      86% / 3% |

Grid F10 above checks absolute times within 10 ms against the local maps. Hits
checks selected audio attacks. Both Shifter previews showed 83% Beat and 74% Grid
against the model. A separate check selected abrupt rises from decoded mono energy
without consulting a grid. It compared adjacent 6 ms windows, requiring a 12 dB
increase to at least half the song's mean power and a local maximum within 40 ms.
On Shifter, 47 of 65 rises fell within 10 ms of Edge on and 2 of 65 of Edge off.
With 12 ms windows the counts were 21 and 1 of 33. Rises can include subdivisions
and other sounds. They cannot establish the artist's intended timing. [N4c](PHASE4-STATUS.md)
identifies Shifter as training data. These maps also informed the timing rules.
Use them for regression checks and evaluate generalization on separate recordings.

Core passed 87/87. Editor passed 296/297 on Linux with the existing locked-file
failure. All 20 MultiTiming cases passed. Removing the second choice in an isolated
build failed the three new cases. Verified both x64 archives and checksums. The Linux
desktop shortcut opened Shifter and the dropdown switched from on to off without
applying. Windows execution and listening remain untested. Local results and
screenshots are in `artifacts/local-e108/`.

## E107 checks

Normal can now follow a tempo ramp whose rate changes mid-phrase. It looks for gaps
of 7–30 seconds between well-supported stretches of beats. A bounded search scores
changes of pace against the model and the onset envelope, then joins the destination
grid in phase. A final slowdown can start at double time if drum attacks support it
and the model confirms a sustained landing. Nearby steps are combined where the
interior beats stay within 3 ms of the fitted path. The search uses audio only.

`CoreTiming.RefineVariableRamps` defaults on. Disabling just this pass reproduced
E106's exact Normal lines on the four Camellia inputs and five other affected maps.
The paired Linux runs used identical model peaks for 203 inputs (200 distinct paths,
including multiple maps of some recordings). Normal remained first. The 196
unchanged inputs include all ten project checks. This is a regression set used in
development. Fresh recordings are still needed for independent evaluation.

The table shows every changed input from E106 to E107. Aligned scores allow a single
whole-song time shift. Beat also accepts synchronized half and double tempo.
Raw Grid checks absolute times at Apply precision within 10 ms. With waveform edge
alignment on, raw Grid rose on two maps and fell on five. With it off,
E107 scored higher than E106 on all seven maps.

| Input                                |     Lines |      Aligned Beat |      Aligned Grid |          Raw Grid | Edge off, raw Grid |
| ------------------------------------ | --------: | ----------------: | ----------------: | ----------------: | -----------------: |
| Parallel Universe Shifter            | 110 → 179 | 0.78183 → 0.98039 | 0.72953 → 0.93754 | 0.01290 → 0.00344 |  0.72462 → 0.93470 |
| OOPARTS                              |   29 → 32 | 0.89094 → 0.92311 | 0.89094 → 0.92311 | 0.44028 → 0.44253 |  0.31349 → 0.34779 |
| Duplicity Shade (Metamorphosis)      |     4 → 6 | 0.83038 → 0.87305 | 0.83038 → 0.87305 | 0.01226 → 0.00950 |  0.82970 → 0.87237 |
| Through the Fire and Flames          |   10 → 14 | 0.94594 → 0.96044 | 0.94594 → 0.96044 | 0.00207 → 0.00206 |  0.94661 → 0.96078 |
| Duplicity Shade (Ultimate Resonance) |     4 → 6 | 0.83038 → 0.87305 | 0.83038 → 0.87305 | 0.01226 → 0.00950 |  0.82970 → 0.87237 |
| SUPER MEMORIES                       |   10 → 31 | 0.91164 → 0.93929 | 0.91164 → 0.93848 | 0.00498 → 0.01790 |  0.67082 → 0.71068 |
| one eight – N                        |   16 → 19 | 0.75431 → 0.77263 | 0.75431 → 0.77263 | 0.02939 → 0.02390 |  0.74781 → 0.76620 |

For Parallel Universe Shifter the waveform edge adds 19.7 ms. E107's fitted shift
against this map was 20.15 ms. With edge alignment disabled, absolute Beat was
0.9776. The default preview's Beat 83% and Grid 74% compare the result with the
model. They do not measure agreement with a map. The weakest five-second windows
after alignment were at 80–85 and 280–285 seconds. Keep the waveform setting independent
of the ramp pass.

Core passed 87/87, including both new tests. Returning the input unchanged in an
isolated copy failed both. Editor passed 293/294 on Linux. The existing locked-file
test expected an IOException on replacement. Both local x64 archives passed checksum
and extraction checks. The Linux shortcut opened the Shifter preview with Normal first.
Windows execution and listening are still pending. Local comparison and interval
reports are in `artifacts/local-e107/`.

## E106 checks

Normal now checks for evenly stepped changes after a sustained loss of pulse support.
The former continuous-run requirement missed a 16-beat plateau with skipped beats
and extra subdivisions. Try the current beat level first, then double time. Require
model support and onset evidence separately on the ramp and plateau. Prefer a single
change when extending the plateau backwards already explains the passage. Preserve
a confirmed exit's phase or trace the following steps and rejoin the old grid.
`CoreTiming.RefineSteppedRamps` defaults on. Switching it off reproduced the exact
E105 Normal lines on the four Camellia examples and one eight – N.

Paired Linux runs used the same 203 inputs and model peaks. Normal remained first.
Only the three rows below changed. Beat and Grid are aligned to the reference map by
one shift per song. Raw Grid compares absolute times at Apply precision within 10 ms.
Edge off is a separate rerun with waveform alignment disabled.

| Input                     |    Lines |            Beat |            Grid |        Raw Grid | Edge off, raw Grid |
| ------------------------- | -------: | --------------: | --------------: | --------------: | -----------------: |
| Parallel Universe Shifter | 39 → 110 | 0.5926 → 0.7818 | 0.5400 → 0.7295 | 0.0235 → 0.0129 |    0.5320 → 0.7246 |
| OOPARTS                   |  27 → 29 | 0.8381 → 0.8909 | 0.8381 → 0.8909 | 0.3876 → 0.4403 |    0.3192 → 0.3135 |
| one eight – N             |  16 → 16 | 0.7346 → 0.7543 | 0.7346 → 0.7543 | 0.0309 → 0.0294 |    0.7288 → 0.7478 |

In Parallel Universe Shifter the aligned Grid score for 221.452–231.052 s rose from
zero to 1.0000. All 16 reference beats fit within 2.75 ms after the same 21.25 ms
correction used for the whole song. With waveform alignment enabled, the first
100 BPM line is at 221.476 s. The 110, 135 and 300 BPM passages also matched after
alignment. Section checks exclude the last 10 ms before the next red line.
The installed Linux shortcut opened the MP3 on a virtual display. Auto-time showed
Normal first with 110 lines. The displayed 73% Beat and 64% Grid compare with
model peaks. They use a different reference from the table above.

Core passed 85/85, Editor 293/294 with the existing Linux file-lock failure, and
all ten project checks passed. Ignoring the new fit in an isolated copy failed all
three new tests. Both x64 packages passed archive and checksum checks. Windows
execution and listening remain unchecked.

## E105 checks

Normal stays first. Beat accepts synchronized half or double tempo in either direction.
An extra beat needs to sit within 10 ms of the midpoint, with its neighbours on the
slower grid and a second consecutive subdivision. Grid keeps the strict F10 count.
Changes uses Beat in Normal's transition windows. The preview compares all three to the
beat model with one constant shift of at most 50 ms. Hits still uses the actual offset.
Model self-bias, line density and transition penalties affect the order of backups only.
Normal's automatic attack correction and repeated-drum checks still use strict agreement.
`CoreTiming.AllowHalfDoubleTempo` defaults on. Turning it off restored E104 model
scores and identical Normal lines on all four development inputs.

`timing-eval run` and `show` report both raw and aligned Beat alongside strict F10.
Map scores below use the local reference and one whole-song shift, except Raw Beat.
A positive shift means the proposed grid is later. The comparison never moves a line.

| Input                                             | Model Beat | Model Grid | Changes | Map Beat | Map Grid | Raw Beat | Shift ms |
| ------------------------------------------------- | ---------: | ---------: | ------: | -------: | -------: | -------: | -------: |
| M1LLI0N PP                                        |      90.9% |      89.5% |   70.6% |    98.8% |    98.8% |     0.0% |    23.31 |
| Parallel Universe Shifter                         |      60.2% |      52.5% |   32.9% |    59.3% |    54.0% |     2.4% |    21.25 |
| Electromagnetic Stealth Girl Born In Philadelphia |      89.9% |      72.0% |   82.1% |    98.1% |    98.1% |    36.4% |    12.54 |
| OOPARTS                                           |      82.5% |      75.8% |   73.0% |    83.8% |    83.8% |    38.8% |    15.65 |

On Parallel Universe Shifter, using the same 21.25 ms shift throughout, Beat reached
100% at 190.251–215.900 s (131 vs 262 BPM) and 378.938–404.710 s (220 vs 440).
These checks omit the last 10 ms before each new red line. The corresponding maximum
errors on the subdivided grid were 2.79 and 0.97 ms after alignment, 24.03 and
20.27 ms before. At 221.452–231.052 s Normal stayed at 131 BPM while the map used
100 BPM. Aligned Beat was zero for that passage.

All 203 E104 inputs reproduced the Normal line counts, raw and aligned strict F10
and shifts. Aligned Beat exceeded aligned Grid on 60 inputs and tied on 143.
This measures the effect of the scoring rule on the same predictions. The ten
project checks passed. Core passed 82/82 and Editor 293/294 with the known Linux
file-lock failure. Disabling midpoint credit in a separate copy failed five tests.
Removing the hint comparison failed its test. Linux and win-x64 archives passed
round-trip and checksum checks. The Linux desktop shortcut opened Electromagnetic
and Auto displayed both scores. Windows execution and listening remain unchecked.

## E104 checks

Normal checks the beat level against adjacent sections, model peaks and the onset envelope.
For a spurious acceleration before a large drop, try whole-percent slowdowns with one, two
or four beats per step. Require a unique fit supported by both plateaus, interior attacks
and an accented landing. A continuous model run can replace a poorly matched section for
a tempo change or a faster pulse. The old grid resumes in its original phase.
`CoreTiming.RefinePulseRuns` defaults on. Switching it off restored all four E103 Normal
grids exactly. Turning it back on reproduced the E104 grids.

Compare all discounts weak transitions by the gap between overall and local agreement
times the share of model beats near changes, capped at 15% of that gap. Overlapping windows
count once. Use the larger of this and the existing missed-run discount. Both are controlled
by `PenalizeMissedRuns`. The score measures agreement with the model, which sometimes
favours extra subdivisions. Normal still previews first.

Linux, E103 → E104, Apply precision. F10 uses a 10 ms tolerance. Aligned F10 removes one
constant offset per prediction. The last column reruns E104 with waveform edge alignment
off. The four local MP3 maps were development examples.

| Input                                             | Normal lines |         Raw F10 |     Aligned F10 | Edge off, raw F10 |
| ------------------------------------------------- | -----------: | --------------: | --------------: | ----------------: |
| M1LLI0N PP                                        |      16 → 22 | 0.0029 → 0.0000 | 0.9575 → 0.9876 |            0.9856 |
| Parallel Universe Shifter                         |      28 → 39 | 0.0240 → 0.0235 | 0.3152 → 0.5400 |            0.5320 |
| Electromagnetic Stealth Girl Born In Philadelphia |      10 → 10 | 0.3194 → 0.3642 | 0.8598 → 0.9810 |            0.9810 |
| OOPARTS                                           |      19 → 27 | 0.3717 → 0.3876 | 0.6586 → 0.8381 |            0.3192 |

Of 203 paired inputs, aligned F10 rose on 25 and held on 178. Raw F10 rose on 11, held
on 178 and fell on 14, with a maximum loss of 0.00835 or less. The remaining 199 inputs
include 186 selections, ten project checks and separate checks of My Dearest, Dynamite
and Billie Jean. Inputs include other versions of the same songs. The last thirteen
grids were unchanged. No overall waveform offset adjustment was made.

Core passed 82/82. Editor passed 286/287 with the existing Linux file-lock failure.
In an isolated copy, discarding the new grids failed seven focused cases and removing
the transition discount failed the new Editor check. Linux and win-x64 packages passed
archive checks. The installed Linux shortcut opened Electromagnetic on a virtual display.
Auto showed ten lines and a range of 110–132.01 BPM. No listening test or Windows run.

## E103 checks

Both ReCreate Vorbis files gave one line at 285.993 BPM in E102. The FLAC returned
three. All three had the same sample count. Cross-correlation against FLAC measured
zero shift in 229 windows per copy. Swapping the model scores around 54.26 and
55.51 seconds reproduced the switch. The backward scan on Vorbis reached 53.829 s
and only searched earlier, missing the return near 55.088 s before edge alignment.

Normal now also checks the next three beats. Reject a winning interval over 12 seconds
instead of cutting it short. If the model misses the opening beat, a strong onset can
confirm it. When the detector split the recording, the estimated return must also
agree with the start of the final section within 15 ms. The existing phase, beat
count, interior peak and onset checks still apply. The model threshold is unchanged.
Disable the entire pass with `CoreTiming.RecoverTempoBreaks`.

The two original Vorbis files and the FLAC now match all three project lines exactly.
Disabling recovery returns one line at 285.993 BPM on each. Six additional Vorbis
encodes recovered the same 143 / 180 / 143 BPM sequence. The five at 44.1 kHz
(quality 4 through 8) differed by at most 1 ms, the 48 kHz quality 6 encode by
at most 3 ms. These are variants of one song.

All 1,776 result rows across the 221 previous inputs matched E102, including line
counts and raw and aligned F10. The two OGG inputs were checked separately.
Opened all three original audio files through the installed Linux desktop shortcut
on a virtual KDE display. The Auto-time previews matched the project points in
every field. Apply and Undo passed on the osu! OGG. No listening or Windows run.

Core passed 74/74. The synthetic tests failed as expected when the search extension,
duration cap, onset check or final section check was removed individually. Editor
passed 285/286 with the existing Windows file-lock failure on Linux. All ten local
project checks passed. Both x64 archives were extracted and verified using the
E102 self-contained runtime files and rebuilt Release assemblies.

## E98–E102 checks

E98–E100 address drum timing when a mix masks sharp attacks. With waveform alignment
on, a single line below 85% model agreement and fewer than 24 clear attacks triggers a
search for repeated bass waveforms. Require evidence across both halves and a change
of at least 20 ms in median error. Interpolate across beats, use smoothed tracking in
gaps and compact the result. Keep it only if kick agreement gains at least 15 percentage
points and model agreement gains at least five. Steady keeps the original grid.
Disable with `CoreTiming.TrackRepeatedDrums`.

On My Dearest (TV Size), Normal went from one line to 55. It matched 97 of 99 detected
kicks within 10 ms of beats or half beats. Kick hits reuses the fitting evidence.
The earlier waveform check on the same audio used 104 points, many overlapping.
Within 10 ms the count rose from 38 to 95 and median absolute error fell from 15.2
to 2.8 ms. At 1:09–1:20 the count rose from 0 to 24 of 29. Only five points cover
0:45–1:09. These checks cannot establish the timing of every note or bar.

The mania map grid was about 32 ms early relative to those kick estimates. Against
that map, raw F10 **fell** from 0.1620 to 0.0323. Allowing a global shift, F10 rose
from 0.5857 to 0.6409. Chose the closer drum timing for Normal and retained the
single-tempo preview. Verify by ear on other mixes before broadening this rule.

E101 checks whether a fast estimate near twice a whole BPM masks a change lasting
at most 12 seconds. Both sides must have sustained beats at different phases.
The bridge needs a whole beat count, support from peaks and onsets, and a return
within 5 ms. Disable with `CoreTiming.RecoverTempoBreaks`. On ReCreate of the Red
the unlocked E97 proposal was one line at 285.993 BPM. Normal now matches the FLAC
project at 438 ms (143 BPM), 49 109 ms (180) and 55 109 ms (143). Raw F10 rose from
0.5094 to 1.0000. No title, path or project timing is used for detection.

E102 labels a stored or typed value **Locked BPM**. The project reopened locked at
286, which requests a single offset even in Normal. Verified the Auto-time button
in an Avalonia window using the installed Linux assemblies, including clearing the
field, repeating analysis and switching previews. Checked Apply and Undo in memory.

Compared E97 and E102 on the same 221 local inputs. Only those two Normal results
changed in line count or measured scores. Billie Jean still offers Live with 553
lines and 94.6% Hits. All ten local project checks passed with control runs. Core
passed 73/73 and Editor 285/286. The existing Windows file-lock test still fails on
Linux. Disabling the new logic in a scratch copy failed the corresponding regression
tests. Built Linux and Windows x64 Release assemblies and checked both local archives
after extracting them over separate directories. Reused the E97 self-contained runtime
files. No Windows launch or listening test.

## E94–E97 checks

E94–E95 fit fractional BPM between two sustained sections even if the song changes
tempo again later. `CoreTiming.FitGradualRamps` defaults to on. Look for a monotone run
with at least two intermediate sections. Check both anchors, test a constant increment
per beat, require at least 85% of each half within 10 ms of the phase-adjusted model
peaks and require a net reduction in capped timing error. Pair adjacent short steps
when their combined line keeps the inner beat within 4 ms. The detector never reads
the song name or map. On Dynamite the acceleration spans 56 beats from 200 to 216 BPM.
The short return via 204 BPM is still approximate.

E96 reuses sharp drum attacks. An integer multiplication converted samples past about
49 s at 44.1 kHz to invalid times. The 51 s test returned −46394 ms before switching to
floating point. With waveform alignment and `VerifyAttackOffset` enabled, a common
10–24 ms correction needs at least 12 attacks per half and 85% of each half within
4 ms of the correction. Normal applies it when aligned model agreement is at least
95% and offers Before shift. Otherwise On hits can offer the correction as a backup.

E97 shows Hits when at least 24 clear attacks are available. It measures the fraction
within 10 ms of the actual preview without removing a shift. A live drum hint points to
Live when it matches at least 80% of attacks and beats Normal by over ten points.
On Billie Jean, Normal stayed at 117.213 BPM and hit 73 of 277 detected attacks.
Live hit 262 with a median absolute error of 1.08 ms. All 553 red lines had the local
mania map's BPMs and were 33 ms later. The map may derive from earlier editor output.

On Dynamite standard (431697), Normal went from 8 to 32 lines and moved 16 ms later.
Unshifted F10 against the map rose from 0.782154 to 0.989017. All 128 clear attacks
matched. A separate spectral check reused the same 406 strong transients for both
versions. Median absolute error fell from 14.77 to 1.29 ms across the song and from
15.64 to 1.35 ms on 29 strong transients in the acceleration.

Normal scores were unchanged on 216 of 219 entries, including all nine local projects.
On 210 osu! entries, mean aligned F10 moved from 0.847130 to 0.847157 and unshifted
F10 from 0.217513 to 0.211326. The other Dynamite maps use earlier offsets. Taiko
(1159087) fell from 0.979090 to 0.224990 and mania (567907) from 0.972940 to 0.220877
without alignment. Before shift scored 0.967068 and 0.966435 respectively. Check the
three maps separately. The four other potential offset changes remained optional.

Core passed 71/71, Editor 284/285 with the existing Linux file-lock failure. Disabling
the new logic failed the targeted tests. All nine local project checks passed with
the new switches off for the E83 control. Tested the installed Linux assemblies with
playback stubbed at three window sizes. Checked switching sets, preserving the project
before Apply, defaults, and disabling each pass and waveform alignment. Linux and Windows
x64 Release builds and archive comparisons passed. Listening and Windows execution remain open.

## E90–E93 checks

E90 checks the original sections before selecting a whole-song grid. The merged grid on
Skratch Education Lv-1 had only 200, 210 and 199.973 BPM. With `CoreTiming.FitLongSteps`
on by default, Normal tries regular changes lasting over 30 seconds, including a half-speed
opening. Each half and both 24-beat anchors need at least 85% beat support within 15 ms.
The local FLAC produced all 21 reference BPMs from 100 to 200, with at most 1 ms of error
per red line. Unshifted beat F10 went from 0.6714 to 1.0000. The model match was 86%
and Changes was 85%. The reference was used only for evaluation.

E91 checks short intermediate steps introduced by ramp fitting. With ramps disabled,
the 183 BPM step at 101.977 s in KillerBeast disappeared. Only one of its ten beats had
model support. Under `RefinePulseTransitions`, the following tempo can start early if both
sides are stable, the grid lands within 8 ms and at least two more beats match. Returning
to 220 BPM at 101.977 s cleared the misses through 110.158 s. F10 rose from 0.9725 to
0.9828. Normal still has 34 lines against 44. Its first slowdown begins 839 ms late and
uses coarse steps. Between 67.614 and 76.475 s, 13 of 34 reference beats missed by over
10 ms. Two more missed near 215.2 s. Substituting the first slowdown from the project
for diagnosis alone gave 0.9983.

E92 replaces the old highest-score preview with **Normal + alternatives**. The editor
and project check use `ModeCandidate.ForPreview`. Prefer Normal if available, then
rank backups by unrounded model match. Hide grids matching at least 98% of the longer
beat list within 10 ms at preview precision, without shifting. A weaker backup below 50%
needs at least 50% on Changes. Keep one distinct grid per family. Smooth selects among
fixed spans, Live follows hits, Pulse uses the beat model and Flexible varies the span
while keeping trusted hits within 10 ms. All use the audio alone. E93 keeps Snap to
onsets, Fit offset and BPM scaling visible. Advanced holds manual modes and section tools.
Existing Compare all settings migrate to the new default.

The Linux comparison covered 219 entries. All nine local projects passed
`timing-eval project-check artifacts/local-e93/projects.tsv` with the new preview floors.
The third column still measures the E83 baseline, now with `FitLongSteps`,
`RefinePulseTransitions` and `PenalizeMissedRuns` off. Normal improved on two projects
and held on seven. Theory illustrates the value of backups at 0.4810 F10 on Normal
versus 0.6757 on Flexible.

On the other 210 osu! entries, Normal's F10 and aligned F10 stayed the same. Switching
the initial preview from highest match to Normal changed mean unshifted F10 from
0.214844 to 0.217513 and mean aligned F10 from 0.877042 to 0.847130 (16 better,
52 worse). On 54 entries a visible backup improved aligned F10 by over two percentage
points. Selecting by reference in hindsight would give 0.889978. This is an upper bound
for these previews. The app has no reference when choosing.

Core passed 68/68. Editor passed 281/282 with the existing Linux atomic replacement
failure. Removing the new checks temporarily failed the targeted tests. Release builds
and archive checks passed for Linux and Windows x64. The installed Linux assemblies
decoded the FLAC, switched through all five sets and returned to the same Normal preview
without applying edits. Checked the window at 900×500, 1366×768 and 1440×900 with
playback stubbed. Windows execution and listening remain open.

## E84–E89 checks

E84–E87 run after SectionRetry on Normal's multi-section analyzer path.
`CoreTiming.RefinePulseTransitions` defaults to on. For sections at 240 BPM or faster,
compare both phases over at least 24 pairs. Halve only if one phase matches at least
70% of the pairs and the other at most 20%. Between corrected sections, follow onset
peaks across gaps of at most 12 seconds. Check short bursts of double time and allow
half- and quarter-beat subdivisions down to 30 BPM on slowdowns. A displaced run
inside a steady grid can reveal two slowdowns if both paths return to the same tempo.
Merge steady steps only when their accents stay within 6 ms. No song names or project
data enter detection.

E88 enables `CoreTiming.PenalizeMissedRuns`. If the aligned grid misses at least eight
regular model beats in a row by more than 15 ms and an eighth of a beat, check Changes.
When Changes is lower and at most 50%, deduct the smaller of the missed run's share
and 5% of the score difference. Penalizing a fixed 15 ms miss alone selected Beat model
on Machinegun because the model's offset changed late in the song. The separate
Changes check protects sections where most transition beats already agree.

The installed Linux assemblies ran through `AutoTimeAsync` with playback stubbed.
Both previews selected Normal and left the existing grid untouched. Plain F10 against
the manual projects rose from 0.9085 to 0.9725 on KillerBeast and from 0.5465 to 0.9948
on Machinegun. The model match labels were 90% and 80%. KillerBeast placed 34 lines
against 44, with the early slowdown and the return near 102 s still different. Machinegun
placed 56 against 54, reaching 32.051 BPM before returning to 128. Beat agreement does
not require identical bar resets or red lines.

E89 adds `timing-eval project-check <local.tsv>`. Use four tab-separated columns per
project, in order of minimum Normal F10, minimum selected F10, expected Normal F10
with both switches off (six decimals), and a local .tmap path. Use invariant decimals
and omit the header or start it with `#`. From the repository root the local list is
`artifacts/local-e89/projects.tsv`. All eight passed. A deliberately impossible floor
failed. With both switches off, the eight cases reproduced E83's grids and scores.
RPG, Theory, fixer, Substance, Any% and Colorless retained their Normal and preview
grids. Theory still preferred Drift 1 beat.

The Linux app comparison covered 218 entries across seven modes. On the 186 existing
osu! entries, mean aligned F10 rose from 0.841455 to 0.845142 for Normal (10 better,
none worse) and 0.868281 to 0.870793 for the preview (eight better, one worse).
The preview regression was the separate ten-line osu! Machinegun map. Beat model
scored 0.8311 there and Normal 0.7884 after alignment. Keep that reference separate
from the 54-line manual project. Without alignment, mean F10 rose from 0.217630 to
0.218910 for Normal (nine better, one worse) and 0.214522 to 0.215640 for the preview
(seven better, two worse). Inspect offsets on Revenge and Cybernetic Mastermind.
The latter was the only ranking change attributable to E88 alone.

The 12 additional single-tempo cases and 12 additional multi-tempo cases kept their
Normal and preview grids. The additional multi-tempo set required matching red lines
on two difficulties and excluded duplicate audio hashes. Its E83 baseline used both
switches off. It is a regression check, with no evidence of gains on that set.

Core passed 65/65. Editor passed 280/281 with the existing Linux file-lock failure.
Disabling the new logic broke all six new cases. Linux and Windows x64 Release builds
reuse the E83 self-contained runtimes. Verified extracted contents and checksums.
Windows execution, GUI layout and listening remain open.

## E80–E83 checks

The whole-song estimate for Colorless was 284.009 BPM. The tracker's 1.6 period limit
excluded 142 BPM. Widening it to 2.1 recovered the tempo but moved the first change to
65,270 ms before edge alignment. Keep the whole-song limit. E80–E82 use
`CoreTiming.RetrySlowSections` after the short-step pass on the analyzer path. Retry a weak
interior section of at least 12 seconds with `RangeTiming.Analyze`. Accept a single half-
or three-quarter tempo only when both halves fit better and the stronger grid changes
sides at both joins. Half tempo also requires 80% beat support. Preserve any intervening
step that matches the audio better and recheck the preceding join when possible.

E83 enables `CoreTiming.PenalizeDenseModel`. Beat model can add one line per 32 predicted
beats over Normal before losing up to nine extra percentage points from model match.
Changes retains only the original nine-point adjustment. Both switches default to on.

The installed Linux assemblies ran through `AutoTimeAsync` on the FLAC with playback
stubbed. The original timing stayed untouched. With both switches off, Compare all picked
Beat model at 73% with 93 lines. Normal scored 65% with six lines and plain F10 0.8886.
Retry alone fixed the grid but still lost the ranking. With both enabled, Normal won at
72% against 65% and matched all 820 beats within 10 ms. Changes was 40%. All three changes
matched the manual project at 57,515, 131,697 and 169,725 ms with 220, 142 and 220 BPM.
Start on bar moved the first line two beats to 895 ms. Disabling it gave 472 ms against
473 ms in the project. The first grid extends backwards when scoring. Renaming the FLAC
and running a fresh Normal detector reproduced the same grid without the project.

Compared seven modes on 204 inputs. Among the six development cases only Colorless
changed. RPG kept all 1,098 beats within 10 ms. On the 186 existing calibration entries
the Normal grids held. The top choice changed on 13. Mean aligned F10 rose from 0.8612
to 0.8683 with 11 improvements and two regressions. Plain F10 rose from 0.2138 to 0.2145
with four improvements and eight regressions. Beat model won on 38 entries and beat
Normal on 32 of those by aligned F10. The 12 additional single-tempo inputs kept the
same choices and scores. This run included no new independent multi-BPM set.

Core passed 60/60 and Editor passed 279/280 with the existing Linux file-lock failure.
Disabling the retry and density adjustment broke their respective regression tests.
Both local x64 builds reuse the E79 runtime. Verified archive contents and checksums.
Windows execution, GUI layout and listening remain open.

## E75–E79 checks

Normal uses `CoreTiming.RefineLocalSteps` by default after pre-merge restoration on the analyzer
path. E75 checks the incoming slowdown and rising steps on the far side before halving a fast
plateau. E76 searches 1, 1.5, 2, 4 and 6 beat steps between stable sections, using the beat head
and local onset strength. E77 joins supported steps on whole milliseconds with a bounded shift.
E78 checks each transition independently and looks for a closing slowdown when the final steady
grid loses support. Stable anchors need roughly 24 beats at a multiple of 5 BPM. A proposed landing
needs five of the next eight beats within 15 ms. This kept the existing jump on Glitched Character.

E79 shows **changes** alongside **model match**. Every mode is evaluated in the same four beats
on either side of Normal's tempo changes of at least 1%, using its whole-song shift. Overlapping
windows count each beat once. Fewer than four model beats leave the value blank. The whole-song
score still ranks previews. Drift remains useful for live drums. Neither estimate measures agreement
with a human map.

The installed Linux build selected Normal for Yooh - RPG through `AutoTimeAsync` with the original
timing untouched. Against the standard Divinity map, F10 rose from 0.3269 to 1.0000. All 1,098
beats were 5.84–6.58 ms late. Normal produced 30 lines, with all 29 BPM changes 6 ms late at
the correct tempo. The first line was at 1,277 ms instead of 8 ms. The reference also has
same-tempo lines at 117,679 and 300,967 ms. All four local sets scored 1.0000 plain F10.
Whole-song model match fell from 95% to 93% and changes scored 70%. The reference itself
matched the model at 93%. The beat model hears extra pulses in the 110 BPM section.

Compared all seven modes on 191 inputs with the default edge and bar settings. Replayed the
final refinement on all cached inputs and reran the five development cases and nine initially
affected cases through the app, including the off switch. Disabling the pass recovered E74.
Theory, fixer, Substance and Any% kept their Normal grids. Across the other 186 entries
(163 existing and 23 extra), aligned F10 improved on eight and held on 178. Plain F10 improved
on five and fell on three, by at most 0.00166 on Everlasting Eternity. Drift led the model
ranking on 21 of 186. Compared with Normal on those 21 maps, its aligned F10 was better on
13, worse on seven and tied on one. On the live version of Japanese Soul Brothers, Drift 4
scored 0.6356 against Normal's 0.4700 after alignment.

Core passed 57/57 and Editor passed 278/279 with the existing Linux file-lock failure.
Disabling the fitting, landing check and transition score separately broke their regression tests.
Both x64 builds reuse the E74 runtime. A clean rebuild and byte comparison verified the Core
and Editor assemblies on both platforms. Windows execution, GUI layout and listening remain open.

## E74 checks

Compare all previews the highest unrounded agreement with the beat model. Normal wins ties
for first and is preferred when no scores are available. Manual selection and confirmation
still control Apply. The row now labels the estimate as model match. The estimate allows one
constant shift and measures whole-song beat agreement. It does not compare red line positions
against a map.

The Linux build previewed Drift 1 beat (88%) over Normal (87%) on Theory. Yooh - RPG still
selected Normal (95%). All four local sets use the same audio and have 32 red lines. Normal
returned 16, including 220 BPM where the maps use 110, and missed the closing slowdown.
On the three sets sharing the same timing, F10 against the map was 0.3269, rising to 0.8933
after compensating for a 13.16 ms shift. Every mode's grid matched E73 on all four sets.

The new selection checks failed on E73 and passed after the fix. Core passed 53/53 and
Editor passed 277/278 with the known Linux file-lock failure. Both x64 packages use the E73
runtime and fresh application assemblies. Verified the Linux preview through AutoTimeAsync.
Windows execution and GUI click-through remain unchecked.

## E73 checks

Normal checks a doubled plateau between descending and ascending steps. The half tempo must
join on a whole beat and match the model peaks, even when eighth notes are strong. At a fast
ending, both final sections must independently support half tempo and explain most heard beats.
Only then can earlier fragments collapse to a supported three-beats-for-four grid.
Set `CoreTiming.CorrectTempoLevels` to false to recover E72. The CLI detector is unchanged.

On the published Linux build, Normal and Compare all agreed. Disabling the pass reproduced the
E72 grids on all four hand-timed development songs. Theory kept 16 lines and corrected 204 to
102 BPM. Plain F10 rose from 0.4535 to 0.4810 and aligned F10 from 0.7749 to 0.8210. The
102 BPM beats still run about 19 ms early and the reference has 59 lines. With the BPM box
empty, fixer recovered 180, 200, 150 and 160 BPM from 44.193 s onward. Plain F10 rose from
0.6548 to 0.8984 and aligned F10 from 0.6583 to 0.9026. The intro still needs work.
Any% and Substance kept their E72 grids.

The sorted drift-check results matched E72 for 163 songs in ten splits. On 23 additional local
osu! sets, the default Linux grids matched the off path exactly. Fifteen still returned one line.
The two new synthetic tests failed before the change. Core passed 53/53. Editor passed 276/277
with the existing Linux file-lock failure. Both x64 packages built. Windows runtime and audible
sync remain unchecked.

## E72 checks

When the last tempo fails E71's anchor check, Normal looks for at least 24 consecutive supported
beats in the middle. The final four model peaks must agree on a tempo. Both transitions must fit
the same number of beats per step, beat a direct switch independently and improve the full grid.
The closing search tries continuous and whole-BPM steps. The existing single-ramp path still runs
when the original anchors agree. Set `CoreTiming.RefineRampEnding` to false to retain E71 alone.

On the hand-timed development song Substance, the published Linux build gave 16 lines with all
16 BPMs matching, up from three lines. Within 10 ms after Apply rounding, 272/329 beats became
325/329. The four misses at 171 BPM were 14 ms early. Plain F10 rose from 0.8147 to 0.9896
and aligned F10 from 0.8236 to 1.0000. Compare all's Normal row matched standalone Normal.
Disabling the new pass reproduced E71 on all three local examples. Any% still matched 336/336
beats within 5 ms. The double-time sections of fixer remain open.

The E69 drift-check lists gave the same Normal line counts, F10 and aligned F10 as E71 on every
one of the 163 songs in ten splits. The gain on Substance still needs independent confirmation.

Core passed 51/51 including ramps in both directions, a noisy ending, direct switches and the
off path. Editor passed 276/277 on Linux with the existing file-lock failure. Both x64 packages
built locally. Windows playback and listening checks remain manual.

## E71 checks

Normal and its Compare all row share `CoreTiming.RefineRamps` (on by default). On the analyzer path,
`BeatModelRamp` checks the phase at the original tempo and at ×1.5, ×2/3, ×0.5 and ×2. It needs strong
support on both sides of one transition. A linear ramp must beat a direct switch within the window
and improve the whole grid against the model peaks. Short steps can pair if the middle beat moves
at most 4 ms. Explicit Beat model, Drift, locked BPM and range analysis keep their existing behavior.

On a development FLAC, Normal now goes from 157 to 177 BPM in nine lines. After Apply rounding,
all 336 beats were within 5 ms of the saved grid. Disabling the pass reproduced the previous six
lines ending at 118 BPM. The E69 drift-check lists in the same order gave identical Normal line
counts, F10 and aligned F10 on all 163 songs across ten splits. They show no measured regression
and provide no independent evidence of a gain. A separate song with a short changing intro and
multiple later tempo switches still produced double tempo in the last sections.

Core passed 49/49 including synthetic acceleration, deceleration, subdivisions and switch controls.
Editor passed 276/277 on Linux with the existing file-lock failure. Both x64 builds published locally.

## E69 checks

Run `timing-eval drift-check multibpm-songs.tsv mania-songs.tsv ranked-picks.tsv` with local lists in that order.
The Linux scratch list uses `audio.mp3` for Sound Chimera. The TSV includes all three grids per song, with the
choice made before reading the map. As in E68, edge lag and first-bar movement are off for scoring.

In each half, both peak precision and recall within 10 ms must gain at least five percentage points. Beat counts
may differ by one at the boundary. Each half needs 16 consecutive matches with residuals changing by at most
15 ms per step and at least 20 ms end to end, with 12 or more drift beats within 10 ms. The larger minimum
gain wins, with Drift 8 first on a positive tie.

The replay and CLI agreed on all 163 songs. On My Dearest, a previously inspected example, Drift 4 raised
aligned F10 from 0.5857 to 0.7017. With App defaults and Apply rounding, aligned F10 rose from 0.5857 to 0.6980
but plain F10 fell from 0.1620 to 0.0106 and line count grew from 1 to 66. Keep drift manual. Both arms gave
one line on 29 of 30 B songs. Rebellious exorcist already gets eight from the model with E68 on or off.

A local CoreTiming check confirmed E68 defaults on. Switching it off on M1LLI0N PP (1290161) gave 13 lines
and 0.9120 instead of 14 and 0.9561. Switching back reproduced the original lines on all three examples.
Synthetic checks covered smooth drift, steady beats, fixed delay, phase jumps, one-sided drift and half tempo.
Linux App and eval built. Core passed 46/46. Editor passed 276/277 with the known file-lock failure.

## Last stop

- 2026-12-19 · E110 on base cd57f0d. [Release checks](#e110-checks) passed locally.
  Verify the preview on the next main PR and the draft after merge.

- 2026-12-18 · E109 on base cf316e2 with E108. Installed on Linux. See [offset evidence](#e109-checks).
  Next, record blind predictions on fresh audio before opening maps. See [evaluation plan](#next-independent-evaluation).

- 2026-12-18 · E108 on base cf316e2. The Linux shortcut now offers [both waveform settings](#e108-checks).
  Next, listen across offsets on unseen recordings and check Windows. Keep Shifter for regression.

- 2026-12-18 · E107 on base 8e629c8. Installed on Linux. See [variable tempo checks](#e107-checks).
  Next, inspect Shifter around 80–85 and 280–285 seconds. Check absolute offset and
  test the same pass on recordings outside the development set.

- 2026-12-18 · E106 on base a6fedbe. Installed on Linux. See [stepped tempo checks](#e106-checks).
  Next, review Shifter around 160–190, 265–285, 360–379 and 405 s to the end.
  Verify the remaining changes against absolute drum timing and fresh recordings.

- 2026-12-18 · E105 on base da985bc. Installed on Linux. See [beat and grid checks](#e105-checks).
  Next, check the 100 BPM section of Parallel Universe Shifter, its short ramps and
  absolute timing on other recordings. Keep synchronized octave choices available.

- 2026-12-18 · E104 on base da985bc. Installed on Linux. See [paired checks](#e104-checks).
  Next, review the 262 and 440 BPM passages in Parallel Universe Shifter, the return to
  234 BPM in M1LLI0N PP and the final acceleration in OOPARTS on fresh audio.

- 2026-12-18 · E103 on base 706e952, installed on Linux. See the [encoding checks](#e103-checks).
  Next, try other recordings with short changes and check playback on Windows.

- 2026-12-18 · Linux desktop check at 706e952. Launched ReCreate of the Red through
  the installed Desktop shortcut on a virtual KDE display. All 240 installed files
  matched the E102 Linux archive. About still displays the release version 20261026.1.
  The saved 286 BPM lock fitted a single offset of 143 ms. Clearing the field and
  opening the FLAC separately with fresh settings both reproduced all three project
  lines. Apply and Undo passed on the FLAC. The original project, audio and settings
  hashes stayed unchanged. No listening test.

- 2026-12-18 · Codex on Linux, base 3f6c496. E98–E102 installed locally. Check My Dearest
  between 0:45 and 1:09 by ear, test a fresh dense mix and try the BPM lock on Windows.
  Keep general octave correction and automatic drift outside the verified cases open.

- 2026-12-18 · Codex on Linux, base ece8956. E94–E97 installed locally. Listen to Billie Jean
  in Live and compare Normal with Before shift on Dynamite. Review short slowdowns and
  absolute offsets on fresh maps. Keep the earlier KillerBeast slowdown on the list.

- 2026-12-18 · Codex on Linux, base 2edba02. E90–E93 installed locally. Review the first
  KillerBeast slowdown and the beats near 215.2 s. Compare absolute offsets separately from
  aligned scores on songs where a backup beats Normal. Recheck the E93 project list.

- 2026-12-18 · Codex on Linux, base c899aa7. E84–E89 installed locally. Reopen the app to load
  the new assemblies. Check the first slowdown in KillerBeast and the two Machinegun references,
  then compare offset and bar placement separately. Run the local project list before tuning again.

- 2026-12-17 · Codex on Linux, base a99f662. E80–E83 installed locally. Review high model matches
  with weak reference grids, absolute offset and first-bar placement. Use fresh multi-BPM maps
  before changing the ranking again.

- 2026-12-17 · Codex on Linux, base 39bd5ba. E75–E79 installed locally. Check first-bar placement,
  same-tempo resets and absolute offset independently of model match. Review the changes display
  on a narrow window and listen across the transitions.

- 2026-12-17 · Codex on Linux, base 41e569d. E74 installed locally. Investigate short steps,
  half-time sections and the closing slowdown in RPG independently of mode ranking.

- 2026-12-17 · Codex on Linux, base 807624f. E73 installed locally. Check the timing of V-shaped
  ramps and short intros against more hand-timed songs. Investigate missed changes in single-line
  results separately.

- 2026-12-17 · Codex on Linux, base 807624f. E71 and E72 are local. Check the two ramps on new
  hand-timed songs and investigate the double-time sections in fixer separately.

- 2026-12-17 · Codex on Linux, base 807624f. E71 verified locally. Check the transition by ear.
  More examples with several independent tempo changes are needed before extending the search.

- 2026-12-17 · Codex on Linux, branch `feat-dev/auto-time-candidates`, base d6eee76. E70 installed locally.
  Windows x64 built without the Linux plugin. Editor passed 276/277 with the known Linux file-lock failure.
  Compare all still needs desktop review. Check the B single-line exception and absolute offset before enabling automatic drift.

F01–F18, A1/A2/A3 and all B/C are implemented and verified. A4/A5/A7 were explicitly excluded.
**U1–U10 are all done.** The A6 deletion was run by the user on 2026-10-26; do not redo the features. Next: commit (user handles Git),
then the listening/osu! acceptance checks.

- When: 2026-10-26 · Codex · uncommitted on base 2777d9e. User handles Git; no state mutation/server calls.
- E58 (same day, Claude Code): the user found the Shift beat/BPM/ms row missing from the main window (the controls lived only in F3 → Listening; who moved them is not recorded).
  Restored it and brought the other frequent controls back; see the E58 row and docs/EDITOR-UPGRADE.md "Main-window controls". Probe: .dotnet-home/editor-upgrade/ui (185 checks, screenshots *.png).
- E61 (same day): overview wave overflow found with the user's own song (`TEMPOMAP_SONG=<path> Gallery.exe --overview`), slider/card heights, scope box removed; see docs/EDITOR-UPGRADE.md "Overview wave, toolbar heights, scope box removed".
- E60 (same day): startup prompt fix, overview/splitter, remembered layout; see the E60 row and docs/EDITOR-UPGRADE.md "Startup prompt, overview, layout memory". Gallery modes: `Gallery.exe --startup | --layout | --overview`.
- E59 (same day): theme and dialog audit and redo, see the E59 row and docs/EDITOR-UPGRADE.md "Windows, dialogs and themes". Gallery: .dotnet-home/editor-upgrade/gallery (run Gallery.exe from the repo root; PNGs in out/).
- Normal executable: src/TimingAnalyzer.App/bin/Release/net10.0/win-x64/TempoMap.exe; version 20261023.0 unchanged.
- Release solution 0 warnings/errors; C# 313 passed (Editor 271, Core 42), Python 10 passed.
- MainWindow 131 checks at 1280x720/900x500 with 553 rows: input/remap/preferences, listening/display/review,
  typed BPM locks, cancellation, recovery and Save .osu from the dirty guard. Normal DLLs match smoke output.
- Native 11/12 extensions open/play/seek; Opus is unavailable and points to explicit conversion.
  FLAC reported-length and WMA packet rounding/zero-seek boundaries corrected.
- Envelope/autocorrelation SHA and full analysis match pre-change on 3 songs. Parallel bands were bit-identical
  but slower on most inputs, so scalar arithmetic stays. Actual old-audio collection/full/range inference reuse verified.
- Cleanup: 36 ignored targets/3741 files/3,335,745,202 bytes; no tracked/reparse files in checked scopes.
  Codex's manifest and literal-path deletion were rejected: "blocked by policy". The user ran
  .dotnet-home/editor-upgrade/cleanup-approved.ps1 (revalidates; supports -WhatIf) on 2026-10-26; afterwards 0/36 targets
  exist and .eval-cache is gone. Kept: .dotnet-home/{.dotnet,.templateengine,editor-upgrade} (198 files, 7.3 MB).
- Details: docs/EDITOR-UPGRADE.md; evidence .dotnet-home/editor-upgrade/validation.json, final-suite/, ui/final.log,
  native/, cache/, perf/, artifact-hashes.json. Listening/osu! acceptance remains a user check.

## Final verification

E45 recording follow-up (2026-10-25): matched the known reference pulse independently of the tick's envelope.
The test with unbalanced tick channels and extra ticks before/after the reference failed before this change
(46 pairs instead of 42) and passes after it. Python unittest discover now passes 9 tests. The user's recording
results and the user's confirmation of the original offset are documented in OSU-AUDIO-TIMING.md. No C# or playback changes;
the earlier C# and UI checks were not repeated for this Python-only correction. Commit still awaits permission.

Writer audit follow-up (`0f9a4d5`): fractional green times sort against rounded red times correctly, and inserting into a timing header without a final newline produces valid rows. Both regression tests were observed failing before the fix. Final Release build: 0 warnings/errors; Editor 34/34 and Core 7/7 pass. No device tests were run. Core/reference/reverse are unchanged from E0.

Clipboard follow-up (`83be0db`): preserve fractional green times and use the same serialized-time ordering for files and clipboard. Its regression test failed before the fix; all tests pass after it.

E10 verification: standard App Release output was locked by an already-running editor. Verified the whole
solution using `dotnet build -c Release --no-restore -p:OutputPath=bin/Phase11/` and
`dotnet test -c Release --no-build --no-restore -p:OutputPath=bin/Phase11/ --logger trx --results-directory .dotnet-home/e10-results`.
Release build 0 warnings/errors; TRX counts Editor 48 passed, Core 7 passed, no failures/skips.
The running editor was left open at that historical E10 check. E47 rebuilt the standard Release output after the
user closed the App and removed these obsolete Phase11 folders; use the current Last stop executable path.
Core/reference/reverse remain untouched.

E11 final verification used the same build/test commands with results in `.dotnet-home/e11-results`:
Release build 0 warnings/errors; TRX counts Editor 61 passed, Core 7 passed, 68 total, no failures/skips.
Temporarily removing the Selected boundary guard caused both rejection tests to fail. Source bytes matched
the explicit backup after restoration, the timestamp was advanced, and the final full build/tests passed.
No package changes, device tests, GUI checks or push. Manual checklist remains unchecked.

E12 final verification used the normal output paths:
`dotnet build -c Release --no-restore` and
`dotnet test -c Release --no-build --no-restore --logger trx --results-directory .dotnet-home/e12-final-results`.
Release build: 0 warnings/errors. Scripted TRX totals: Editor 83 passed, Core 7 passed, 90 total,
0 failures/skips. Temporarily disabling follow suspension failed all 3 wheel/slider/zoom test cases;
source bytes were compared with the explicit backup after restoration, followed by the full green build/tests.
No packages, output-path changes, device tests, GUI checks or push. Core/reference/reverse remain untouched.

E45 clarification: for the user's local copy-and-listen workflow, recommend Copy shift -33 ms (1000 -> 967), selected from the actual captures; no more recording needed to choose a usable setting. Shift 0 preserves source timing and was a different objective. The -36 trial was worse in the provided controls. No setting or source timing is changed automatically; variable tick timing remains.
