# To do (all phases)

One list of what is left, collected from the status files. Details and measurements stay in those files; this
page only says what is open and where to read about it. Updated 2026-10-18 (Phase 3 closed).

## Done on 2026-10-18 (user's items 1-4)

- [x] 1. Maps with two red lines at the same time open (first one wins, as osu!) — E24, `PHASE1-STATUS.md`.
- [x] 2. Whole-BPM snap of final multi-BPM lines (8 ms), on by default — `PHASE3-STATUS.md` "Whole-BPM snap".
- [x] 3. Beat level: half-tempo sections doubled from their folded onsets, on by default — "Half-tempo correction".
- [x] 4. Opt-in **Auto-time drift** (a red line every 4/8/16/32 beats on one continuous grid) — "Drift mode".
- [x] 5. Drift **1 beat**: a red line on every drum hit for live drums (Billie Jean for osu!mania: 0.5 ms median,
  6 ms worst on the hits both drum finders agree on, against 4.6 / 32 ms with 16 beats) — "Drift mode, every beat".
- [x] 6. Bar lines every 4 beats on per-beat red lines (**Bar line here** moves them), **Copy normalized** (red and
  green lines with osu!mania scroll speed held at osu!'s main BPM), and applied red lines keep the hitsound samples
  and volume — E25 in `PHASE1-STATUS.md`.

## Port (`PORT-STATUS.md`)

Nothing open. T1-T6 done, parity 45/45 (rechecked 2026-10-18).

## Phase 1 editor (`PHASE1-STATUS.md`, `EDITOR-MANUAL-TEST.md`)

- [x] **Choose optional features** from [FEATURE-REVIEW.md](FEATURE-REVIEW.md) (E55): user approved F01–F18, A1/A2/A3/A6 and all B/C on 2026-10-25.
- [x] **Complete approved editor upgrade**: implementation and validation in [EDITOR-UPGRADE.md](EDITOR-UPGRADE.md); F01–F18, B/C and the A6 cache cleanup (user-run 2026-10-26) are complete. A4/A5/A7 are excluded.
- [ ] **Run the manual checklist** in `EDITOR-MANUAL-TEST.md` (129 unchecked items): audio/click sync at 1.0 and
  0.75, drag feel, volume response, follow, save into osu! and reopen in the osu! editor, and the new Phase 3
  section (duplicate red lines, drift mode on Billie Jean). Only a person at the speakers can do these.
- [ ] Listen for crackles with the unbuffered output (E18); fallback is a small buffer.
- [x] Synthetic playback comparison recorded: TempoMap at offset 1000/120 BPM stays within 0.05 ms; osu! controls
  show delay and timing steps. At the user's request, the existing Copy/Ctrl+C now subtracts 33 ms externally;
  internal paste/Save retain source times. No further capture is required for this request.
  See `OSU-AUDIO-TIMING.md` (E45). Real-song listening/paste checks remain in the manual checklist.
- [x] Clear analysis inputs on open/drop; live full-audio BPM normalization with x1 main sections; duplicate red/green
  paste with overlap markers and undo; 1/64 shifts; automatic adjacent Ogg q6 conversion (E46, `AUDIO-IMPORT.md`).
- [x] Point-edit workflow: Ctrl+P focuses BPM, Ctrl+G adds green everywhere, tab-aware +/Insert, Enter/blur saves,
  fixed +/minus/move buttons, dedicated Auto-time result row and seek start/end controls (E48).
- [x] Modern workspace surfaces, adaptive waveform colors and remembered Dark/Light/System appearance (E50).
- [x] Inline BPM/Offset/Apply, percentages, 0.25 speed, waveform app icon, point actions after Meter, green Kiai,
  custom BPM multiply, optional auto SV, EOF seek/replay fix and Thai tool guide/menu cleanup (E51).
- [x] Typing over a previous BPM result locks Auto-time reruns to that BPM; fit only offset, and clear the
  field to resume automatic BPM detection (E52).
- [x] Shared header/native logo and Explorer refresh (E53); consistent TempoMap casing/EXE, concise README,
  focused docs and PR-only CI with main packaging preview (E54).
- [ ] Before a portable release, decide how to supply/licence external ffmpeg/ffprobe tools; current imports use PATH
  or executables beside TempoMap. No third-party binary was bundled in this task.

## Auto-time on songs like ReCreate of the Red (2026-10-23, E43-E44 in `PHASE1-STATUS.md`)

- [ ] **Octave of a high one-tempo answer without a confirmed tempo change.** The original ReCreate detector gave 286 instead of 143.
  The beat head's alternate-beat strength is 0.50 there; the only clear cases (0.00-0.09: Rebellious exorcist, Dusk,
  Ragnarok) are halved by themselves, but Setsuna Trip (290, the map keeps 290) measures 0.37 and VIVIDVELOCITY (256, map
  at 128) 0.53, so no threshold above 0.2 passes "equal or better on every set". The status line hints (below 0.6 from 240
  BPM) and ÷2 then Fit offset remain useful when there is no evidence for a second tempo.
- [x] **A short tempo section** between steady sections. With the BPM lock cleared, Normal matches
  all three lines of the ReCreate FLAC project, including 18 beats at 180 BPM from 49 109 to 55 109 ms.
  The two sides support 143 BPM. See [E98–E102](PHASE1-STATUS.md#e98e102-checks).
- [x] Recover the same short change from both Vorbis copies. See [E103](PHASE1-STATUS.md#e103-checks).
- [ ] Phase check by ear of the beat-head phase on the 38 evaluation songs it made worse (M1LLI0N PP 0.951 → 0.579,
  IRIS 0.752 → 0.592): the sets improved (every set equal or better), single songs did not all.

## Auto-time previews and line placement (2026-12-18, E62–E109 in `PHASE1-STATUS.md`)

- [x] Compare all lists every mode and previews the highest model match before Apply (E74).
- [x] Check Yooh - RPG's short steps, 110 BPM section and closing slowdown. Compare all shows agreement near tempo changes (E75–E79).
- [x] Recheck weak slow sections and both joins in Normal. Discount dense Beat model grids in Compare all (E80–E83).
- [x] Check fast sections for alternating beats, follow repeated slowdowns and short subdivisions, and check missed runs in Compare all. Repeat local project checks with `timing-eval project-check` (E84–E89).
- [x] Fit long regular steps and correct the false intermediate tempo near 102 s in KillerBeast (E90–E91).
- [x] Preview Normal first with distinct backups. Keep common timing controls visible and manual modes under Advanced (E92–E93, supersedes the E74 default).
- [x] Fit fractional tempo ramps, verify repeated attack times past 49 s, and display absolute Hits separately from model match. Check Billie Jean in Live (E94–E97).
- [x] Track repeated kicks in dense mixes, keep Steady as a backup and explain the saved BPM lock (E98–E102).
- [x] Verify pulse ratios, fit stepped slowdowns, recover sustained changes and discount weak transitions. See [E104](PHASE1-STATUS.md#e104-checks).
- [x] Separate Beat from Grid and verify 131/262 and 220/440 BPM in Parallel Universe Shifter. See [E105](PHASE1-STATUS.md#e105-checks).
- [x] Recover the 110, 135, 100 and 300 BPM sections of Parallel Universe Shifter and the last acceleration of OOPARTS. See [E106](PHASE1-STATUS.md#e106-checks).
- [x] Follow variable acceleration and the final slowdown in Parallel Universe Shifter. See [E107](PHASE1-STATUS.md#e107-checks).
- [x] Show Edge on and Edge off after Auto-time, with the configured Normal first. See [E108](PHASE1-STATUS.md#e108-checks).
- [x] Compare the two Normal offsets with sharp rises from both halves of the audio. See [E109](PHASE1-STATUS.md#e109-checks).
- [ ] Test E109 on new recordings outside training and tuning. Save audio-only predictions first and listen with the labels hidden. See the [evaluation plan](PHASE1-STATUS.md#next-independent-evaluation).
- [ ] Check Shifter at 80–85 and 280–285 seconds, the return to 234 BPM in M1LLI0N PP and the middle of OOPARTS. Check absolute offset separately and test on fresh maps.
- [ ] Listen across the sparse section of My Dearest (0:45–1:09). Check kick timing on new recordings and keep raw map agreement separate.
- [ ] Review sparse slowdowns such as the return to 200 BPM in Dynamite. Keep the standard, taiko and mania offsets separate when testing. Listen to Normal and Before shift.
- [ ] Refine the slowdown at 67.614–76.475 s and the beats near 215.2 s in KillerBeast. Compare the two Machinegun references separately. Listen for missing short steps and check bar starts.
- [ ] Check where a backup beats Normal, including Flexible on Theory. Track absolute offset separately from aligned F10.
- [ ] Test new multi-BPM maps independently. Inspect high model matches with low map agreement, missing tempo changes and absolute offset errors separately.
- [ ] Check the first bar and same-tempo measure resets separately from beat accuracy. Listen across the short steps on other songs.
- [x] Runs on Linux (`tools/run-linux.sh`).
- [ ] Listen to Normal and a backup on a live song. Check Advanced on the Windows desktop.
- [x] Later red lines one beat off the map's: 68 → 54 of 281 (E64, `timing-eval sections-on-bar`).
- [ ] Lines 2-4 beats off the map's change (101 of 284) and changes with no line near (most on E/F maps).
- [x] Aligned F10's shift is stable on half-tempo and skewed grids (E67; earlier numbers are not comparable).
- [x] E65 restore pre-merge lines: in Normal (E68).
- [x] Check drift against the beat head (E69, `timing-eval drift-check`). Keep drift manual.
- [ ] Investigate the eight model lines on Rebellious exorcist (B tune) before considering a wider automatic drift rule.
- [x] Open FLAC directly on Linux x64 with BASSFLAC (E70). See [native file setup](AUDIO-IMPORT.md#flac-on-linux-x64).
- [ ] Automatic choice from the list fails the ship rule only on B tune (0.977 → 0.949 on the E67 metric); a guard for single-tempo songs would be needed first.

## Phase 2 multi-BPM (`PHASE2-STATUS.md`)

- [x] M2 gate "MAMBO boundaries": the M reference was re-saved in osu! from our own output on 2026-10-17, so the
  original timing is gone; set M was removed from `tests/multibpm-songs.tsv` on 2026-10-18 (user's decision).

## Phase 3 complex multi-BPM (`PHASE3-PLAN.md`, `PHASE3-STATUS.md`)

P0-P3 done (2026-10-18). Final table and the measured remaining losses are in `PHASE3-STATUS.md` "P3 final
report". No open task; possible future work, each needing a new idea rather than tuning:

- [ ] Double-tempo sections (240-360 BPM written at half by the map) and 3/2, 3/4 metre switches: no rule found that
  survives the held-out halves.
- [ ] Long ramps merged into one line (M1LLI0N PP 152 → 175): a ramp-run merge guard was tried and lost elsewhere.
- [x] Verify a single gradual change between steady sections using model peaks in Normal (E71).
- [x] Recover two ramps with a steady middle, a common step length and a short ending in Normal (E72).
- [x] Check a doubled plateau between opposite ramps and fast endings with two supported sections (E73).
- [ ] Fit finer steps and offsets on V-shaped ramps, short intros, independent changes and an end ritardando.
  Hand tools (E22) still cover these cases.
- [ ] Investigate missed changes when Normal returns one line on multi-tempo maps (15 of 23 additional local sets).
- [ ] Half-tempo rule's known misses: real slow sections with busy half beats (Camellia - Electromagnetic Stealth
  Girl's 110 BPM ending, Hommarju - Sahara, Frums - goTe EX).
- [ ] A model trained on osu! maps themselves (the Beat This! probe showed a general tracker is not enough): a
  separate project.

A local Billie Jean mania timing is now available. It may share the detector's output.
Use the recorded drum attacks as a separate check. See [E94–E97](PHASE1-STATUS.md#e94e97-checks).

## Ideas measured and not kept (do not redo without a new reason)

Joint tracker on by default, merge-strength sweep, free tempo (option A), per-beat red lines by default (kept only as
the opt-in drift 1 beat), 2-beat ramp steps,
free (non-monotone) ramps, Beat This! ML tracker, independent per-N-beat fits (`grouped4`), whole-BPM snap above
10 ms, neighbour guard on the half-tempo rule, dotted-beat (×1.5) pass, ramp-run merge guard, live-drum wobble check for
an automatic drift 1 beat. Numbers for each are in `PHASE3-STATUS.md`.

Auto-time range over a tempo ramp (2026-10-21, E41 in `PHASE1-STATUS.md`, Moonlit Occultation 206 → 240): the whole
song's BPM as the range's octave anchor, 10 s of context each side, both, and context only when the range has no
exact BPM all lower some evaluation set (5-9 of 16 below); kept off as `MultiBpmOptions.AnchorBpm` and
`RangeTiming.Analyze(contextMs)`. Whole-song Normal times that ramp within 5 ms on its clear beats. Still open there:
the beat model halves the beat inside the ramp (in-between beats at 0.30-0.49 probability).

Re-analyzing every whole-song section of 20 s or more on its own slice after Auto-time (2026-10-18, E33 follow-up):
held-out aligned F10 unchanged on A, B, C, D and E hold (± 0.002); on Ill it turns 189.3 into 142 but keeps the false
ramp after it, because the whole-song section boundaries are already wrong there. E80–E82 now verify both joins on weak sections.
