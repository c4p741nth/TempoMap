# Port status (checkpoint)

Progress log for `docs/PORT-PLAN.md`. Update this file at the end of every task, or when stopping
early, and commit it together with that task's work. A new run resumes from the first task here
that is not `done`.

| Task | Status | Commit | Notes |
|---|---|---|---|
| T1 Scaffold | done | d271581 | Done by the planner outside the sandbox: HTTPS fails inside it, so packages were restored into D:\packages\nuget beforehand. Release build 0 warnings. Inside the sandbox (workspace-write, DOTNET_CLI_HOME=.dotnet-home) build/test/run work offline. BASS 2.4.17 natives (ppy.osu.Framework.NativeLibs 2025.806.0-nativelibs) are copied next to the Cli exe. |
| T2 Biquad / FFT / coefficients | done | b55c002 | Release build: 0 warnings/errors. 4 tests pass: 1024-point FFT vs naive DFT and inverse, random autocorrelation vs direct sum, every coefficient cascade vs regenerated SciPy fixture. Coefficients embedded directly from reverse/coefficients.json. |
| T3 Envelope / BPM / offset / timeline + golden | done | fdfde11 | Release build: 0 warnings/errors; 7 tests pass. Judgement and Hayakore golden stages: envelope max abs diff 0 for both; acf max abs diff 9.3132257461547852e-10 and 1.0477378964424133e-9 respectively, within relative 1e-9 tolerance. Status/BPM/internal offset/flags/timeline match auto and supplied BPM/offset modes. Silence and duration-cap checks pass. Golden files are regenerable and ignored. |
| T4 Audio (BASS) + Cli | done | 44087ba | Release build: 0 warnings/errors; 7 tests pass. Judgement stdout matches the required BPM 284.998, offset 136 and timeline exactly. Auto output matches the original on Judgement, Hayakore, lapix and Jamie (4/4); no BASS delay shim needed. Usage/missing file/invalid BPM/invalid offset/silence checks: 5/5. Documented decoder distinction in ALGORITHM.md. |
| T5 Parity 45/45 | done | baec6fa | Full C# CLI vs original: 45/45 exact printed BPM/offset/timeline matches, 15 per mode (auto, bpm, bpm+offset), all four timeline symbols covered. No parity fix attempts needed. Runner supports --candidate and --songs; original positional Python-reference mode still passes Judgement auto (1/1). Five Python harness tests pass; previous empty-result behavior makes its new negative control fail as expected. Release build: 0 warnings/errors. Full log: .dotnet-home/parity-csharp.log (local, ignored). |
| T6 README | done | 624b2a5 | Documents prerequisites, offline restore/build, all CLI modes and exit codes, golden-data generation, C#/Python tests, and 45/45 C# parity. Offline restore and documented fixture selection verified. Final Release build: 0 warnings/errors; 7 C# tests and 5 Python harness tests pass. No packages added; reference and reverse files preserved. |

Status values: `todo`, `in-progress`, `done`, `blocked`.

## Resolved blockers (history)

1. **Store Python blocked in the sandbox** (`CreateProcessAsUserW` 1920).
   Fixed: `.venv` rebuilt on python.org Python 3.13.15.
2. **`dotnet` denied writing `.templateengine` / `.dotnet` under the user profile.**
   Fixed: set `DOTNET_CLI_HOME` to the repo-local `.dotnet-home` (gitignored).
   Note: a standalone `codex sandbox` defaults to read-only. Probes need `-c sandbox_mode="workspace-write"`.
3. **HTTPS unavailable in the sandbox** (Schannel `SEC_E_NO_CREDENTIALS`), so NuGet cannot reach nuget.org.
   Fixed: all plan packages are pre-restored into `D:\packages\nuget`, and restore works offline.
   Do not add new packages.

## Last stop

- 2026-12-19 · E110 on base cd57f0d. Automated release versions and kept manual publication.
  Core passed 87/87. No changes to the port or its fixtures. See [E110 checks](PHASE1-STATUS.md#e110-checks).

- 2026-12-18 · E109 on base cf316e2 with E108. Offset hints now require absolute timing evidence.
  Core passed 87/87. The single-tempo port and parity fixtures are unchanged.
  See [E109 checks](PHASE1-STATUS.md#e109-checks).

- 2026-12-18 · E108 on base cf316e2 (E107). Auto-time previews both waveform edge settings.
  Core passed 87/87. The single-tempo port and parity fixtures are unchanged.
  See [E108 checks](PHASE1-STATUS.md#e108-checks).

- 2026-12-18 · E107 on base 8e629c8 (E106). Normal follows changes in acceleration.
  Core passed 87/87. The single-tempo port and parity fixtures are unchanged.
  See [E107 checks](PHASE1-STATUS.md#e107-checks).

- 2026-12-18 · E106 on base a6fedbe (E104–E105). Normal recovers stepped tempo changes.
  Core passed 85/85. Single-tempo parity, reference and expected data are untouched.
  See [E106 checks](PHASE1-STATUS.md#e106-checks).

- 2026-12-18 · E105 on base da985bc. Compare synchronized tempo levels separately
  from strict grid agreement. Core passed 82/82. Parity reference and expected
  data are unchanged. See [E105 checks](PHASE1-STATUS.md#e105-checks).

- 2026-12-18 · E104 on base da985bc. Normal checks pulse runs and tempo ratios.
  Core passed 82/82. The single-tempo parity path, reference and golden data are unchanged.
  See [E104 checks](PHASE1-STATUS.md#e104-checks).

- 2026-12-18 · E103 on base 706e952. Normal checks short changes across encodings.
  Core passed 74/74. Parity entry point, reference and expected results unchanged.
  See [E103 checks](PHASE1-STATUS.md#e103-checks).

- 2026-12-18 · Verified E102 at 706e952 through the Linux desktop shortcut. Normal
  reproduced the three ReCreate lines from audio alone. No engine or parity changes.
  See [the editor checkpoint](PHASE1-STATUS.md#last-stop).

- 2026-12-18 · Codex · E98–E102 on base 3f6c496. Normal can follow repeating drum
  waveforms and recover a short change inside a fast single-tempo estimate. Core passed
  73/73. No changes to the parity entry point, reference or expected results.
  See [E98–E102 checks](PHASE1-STATUS.md#e98e102-checks).

- 2026-12-18 · Codex · E94–E97 on base ece8956. Fixed overflow when measuring drum attacks
  and added local fractional ramp fitting for Normal. Core passed 71/71. CLI, reference and
  parity fixtures unchanged. See [E94–E97 checks](PHASE1-STATUS.md#e94e97-checks).

- 2026-12-18 · Codex · E90–E93 on base 2edba02. Normal checks long tempo steps and earlier
  returns to a stable tempo. Core passed 68/68. CLI, reference and parity fixtures unchanged.
  See [E90–E93 checks](PHASE1-STATUS.md#e90e93-checks) for the editor and local projects.

- 2026-12-18 · Codex · E84–E89 on base c899aa7. Normal checks alternating beats and traces
  short tempo changes. Compare all checks sustained misses. Core passed 65/65. CLI, reference
  and parity fixtures unchanged. See [E84–E89 checks](PHASE1-STATUS.md#e84e89-checks).

- 2026-12-17 · Codex · E80–E83 on base a99f662. Normal rechecks slow sections and Compare all
  discounts dense Beat model grids. Core passed 60/60. CLI, reference and parity fixtures unchanged.
  See [E80–E83 checks](PHASE1-STATUS.md#e80e83-checks).

- 2026-12-17 · Codex · E75–E79 on base 39bd5ba. Normal fits short tempo changes after
  multi-BPM detection. Compare all shows local agreement. Core passed 57/57. CLI, reference and
  parity fixtures unchanged. See [E75–E79 checks](PHASE1-STATUS.md#e75e79-checks).

- 2026-12-17 · Codex · E74 on base 41e569d. Compare all previews the highest model match.
  Core passed 53/53. The detector and parity fixtures are unchanged.
  See [E74 checks](PHASE1-STATUS.md#e74-checks).

- 2026-12-17 · Codex · E73 on base 807624f with E71–E72. Normal checks tempo levels on slow
  plateaus and fast endings. Core passed 53/53. CLI and parity fixtures unchanged.
  See [E73 checks](PHASE1-STATUS.md#e73-checks).

- 2026-12-17 · Codex · E72 on base 807624f with E71. The editor's ramp fitter can detect a
  second change near the end. Core passed 51/51. No CLI or parity fixture changes. See [E72 checks](PHASE1-STATUS.md#e72-checks).

- 2026-12-17 · Codex · E71 on base 807624f. The editor calls a new Core ramp fitter.
  Core passed 49/49. Original CLI analysis and parity fixtures unchanged. See [E71 checks](PHASE1-STATUS.md#e71-checks).

- 2026-12-17 · Codex · E70 Linux FLAC verified on base d6eee76. Audio and build changes only.
  Core and parity fixtures are unchanged. See [Linux FLAC setup](AUDIO-IMPORT.md#flac-on-linux-x64).

- 2026-12-17 · Codex · E69 measured on base 2110bf6. The drift check stays in eval.
  Core passed 46/46. No port or parity fixture changes. See [E69 checks](PHASE1-STATUS.md#e69-checks).

F01–F18, A1/A2/A3 and all B/C are implemented and verified. A4/A5/A7 were explicitly excluded.
**U1–U10 are all done.** The A6 deletion was run by the user on 2026-10-26; do not redo the features. Next: commit (user handles Git),
then the listening/osu! acceptance checks.

- When: 2026-10-26 · Codex · uncommitted on base 2777d9e. User handles Git; no state mutation/server calls.
- E58 (same day, Claude Code): the user found the Shift beat/BPM/ms row missing from the main window (the controls lived only in F3 → Listening; who moved them is not recorded).
  Restored it and brought the other frequent controls back; see PHASE1-STATUS.md E58 and docs/EDITOR-UPGRADE.md "Main-window controls".
- E61 (same day): overview wave overflow, toolbar card heights, Shift scope box removed; see PHASE1-STATUS.md E61.
- E60 (same day): startup prompt fix, overview/splitter, remembered layout; see PHASE1-STATUS.md E60.
- E59 (same day): theme and dialog audit and redo; see PHASE1-STATUS.md E59 and docs/EDITOR-UPGRADE.md "Windows, dialogs and themes".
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

## Phase 1 editor follow-up

E45 recording follow-up: `osu_audio_calibration.py` now matches the known reference waveform so tick residue at
the song's edges cannot count as music. Its regression was observed failing before the fix; Python 9/9 now pass.
The real recording and remaining control are in docs/OSU-AUDIO-TIMING.md. No C#/Core/decoder changes in this follow-up.

E45 (2026-10-25, base 821a2f6; task commit pending user approval): added calibrated Copy to osu! and synthetic
stereo audio calibration tooling, documented the DLL decode/output comparisons and the unmeasured stable-session
residual. Core/reference/reverse and package versions are unchanged. Release build: 0 warnings/errors;
Editor 225/225, Core 41/41; Python 8/8; headless MainWindow clicks/clipboard 40 checks. Disabling the copy shift
failed 7 of 12 focused cases; exact source restoration was hash-checked, followed by the final green checks.
Actual osu! editor capture/listening remains on the manual checklist. No fixed offset preset was introduced.

E1-E12 are implemented and verified; see docs/PHASE1-STATUS.md for task commits and validation (E10 c4bc132; E11 0ce8221; E12 555955b). Core, reference and reverse remain unchanged. Latest Release check used normal output paths: 0 warnings/errors; Core 7/7, Editor 83/83, 90 total, no failures/skips. E12 adds smooth follow with a one-third anchor, pure interpolation and tested navigation suspension; its disabled-guard negative control failed all 3 navigation cases before exact restoration and full green checks. Manual editor/audio/osu! acceptance remains; see docs/EDITOR-MANUAL-TEST.md.

E45 clarification: for the user's local copy-and-listen workflow, recommend Copy shift -33 ms (1000 -> 967), selected from the actual captures; no more recording needed to choose a usable setting. Shift 0 preserves source timing and was a different objective. The -36 trial was worse in the provided controls. No setting or source timing is changed automatically; variable tick timing remains.
