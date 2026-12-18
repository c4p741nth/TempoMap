# TempoMap user guide

[Documentation index](INDEX.md) · [คู่มือเครื่องมือภาษาไทย](TOOLS-TH.md) · [Audio import and clipboard](AUDIO-IMPORT.md)

## Open, analyze and apply

Open a song or `.osu` file from File, or drop it into the window. Audio opens in its original format;
opening and playback do not require ffmpeg. Optional Ogg conversion is a separate command with sample-rate
and quality controls (default quality 6), and keeps the source file.

**Auto-time** analyzes the song and displays a proposal. For one BPM, the existing BPM/Offset/Apply group holds
the result. Edit either value and press **Apply**. Multiple-tempo proposals apply several red lines.
Applying a proposal asks before replacing red lines; green points are retained.

Typing a BPM locks it, including when you type over a previous result and run Auto-time again.
Projects remember this value. When the label reads **Locked BPM**, Auto-time fits only the
offset. Clear the box and run **Auto-time** again to detect tempo changes.

**Normal + alternatives** is the default. Start with **Normal** and listen across a tempo
change. If the clicks miss the beat, use the list beside **Apply** to try a different grid.
Switching sets only changes the preview. Confirm **Apply** to replace the red lines.

The list shows up to five distinct sets, including Normal. **Smooth** follows gradual changes,
**Live** follows individual drum hits, **Flexible** adjusts the length of each section to fit
the hits, and **Pulse** uses the beat model directly. Similar grids are hidden. If Normal
is unavailable, the first choice is the remaining grid with the highest model match.

**Model match** measures how closely beats across the song match the model within 10 ms after
allowing one constant time shift. Short tempo changes and the exact placement of red lines can
differ from an osu! map even with a high score. Pulse loses nine percentage points because
it uses the same beats for detection and scoring. If it adds many more red lines than Normal,
its whole-song score loses up to nine more points.

**Changes** shows model agreement for the four beats on each side of tempo changes of at least
1% found by Normal. All modes use the same windows. Overlapping beats count once. The estimate
is hidden when fewer than four model beats fall in those windows. It cannot flag a change that
Normal missed entirely. Only the first nine-point adjustment applies to Changes.

If a grid misses at least eight consecutive steady model beats by over an eighth of a beat
and over 15 ms, Auto-time also checks Changes. When Changes is at most 50% and lower
than model match, the whole-song score loses up to five points. A brief offset or a
missing Changes estimate does not trigger this adjustment.

Use **Normal** for steady or multi-BPM songs. It analyzes the audio and uses a local beat
model when available. Saving a project does not train the model. Normal rechecks weak
interior sections of at least 12 seconds on their own. It can keep a slower tempo at half
or three quarters of the original if both halves and both transitions support the change.
On multi-tempo songs it also checks which beats carry the pulse in fast sections. It can
follow repeated slowdowns, short double-time passages and subdivisions below 60 BPM
when the audio supports a path back to a steady grid.
It can recover long, evenly spaced steps and fit a fractional BPM change on each beat
between steady sections. Adjacent short steps can share a line if the inner beat stays close.
If a fast single tempo hides a short change, Normal checks whether the beats before and
after it support a slower pulse with a different tempo in between.

**Hits** measures the share of clear drum attacks within 10 ms of the preview, with no
offset removed. At least 24 attacks are required. This covers the detected attacks only.
When model match is high but Hits is low, check the offset. If live drums drift away from
a single tempo, try **Live** and listen near the beginning, middle and end.

In a dense mix, Normal can follow a repeating kick sound when the steady grid drifts.
Choose **Steady** to hear the original single tempo. **Kick hits** counts the detected
kicks within 10 ms of a beat or half beat. Normal used those same kicks to fit the grid.
Check passages without kicks by ear, even when the score is high.

With waveform alignment enabled, Normal checks for a consistent offset in both halves.
If the model also strongly supports the rhythm, Normal adjusts the grid and offers
**Before shift** to compare. Otherwise **On hits** can offer the adjustment as a backup.
Switching sets never changes your saved project.

In **Timing tools**, use **Snap to onsets** to move selected lines to nearby attacks or
**Fit offset** to align a section with its beats. If the clicks are twice as fast or slow,
use **÷2** or **×2** under **Multiply BPM**. **Advanced** contains the section tools and
the manual Auto-time modes. Choose **Normal + alternatives** there to restore the default.

## Navigate and listen

- **Space** plays/pauses. Music and metronome volume show percentages; playback speed goes down to **0.25**.
- Use the waveform and bottom seek bar to move through the song. The endpoint buttons jump to the start/end.
- **Home/End** also jump to the song endpoints. Follow mode keeps playback visible.
- Hold **Shift** and drag on the waveform, or use Shift+Left/Right, to select a time range; **Esc** clears it.
- Theme selection at the upper right offers **Dark**, **Light** and **System**, remembered between runs.
- The strip under the seek bar is the whole-song overview: its frame is the part shown above, the yellow line the playhead.
  Click or drag it to seek. The bar between the waveform and the timing table is invisible until the pointer is over it; drag it to resize the table.

**What is remembered between runs** (written when the window closes, to `%APPDATA%\TempoMap\settings.json`): volumes, metronome, follow, speed,
beat snap, the Shift steps, BPM step, auto-time mode and choices, table tab, waveform view (layer, onsets, SV/Kiai lanes, four rows, ghost grid),
loop, pre-roll and alternate speed, keyboard shortcuts and copy profiles, theme, window size and maximised state, the table panel width, and whether
**Timing tools** is open (it starts open; the header folds it). Settings → Restore default settings resets them. Not remembered: window position, the
Shift scope (always Selected on start, so Ctrl+arrows never move every line by surprise) and the F3 window. A project (`.tmap`) restores its own view and loop choices over these.
Closing a window with nothing open, or with nothing changed, asks nothing.

The waveform's yellow line is the current playhead. Red timing lines define BPM/grid; green inherited lines carry
SV and effects. The timing table has **All**, **Timing** and **Inherited** tabs. Click a row to select it,
double-click to jump there; Ctrl+click/Shift+click select multiple rows.

## Add and edit points

**Ctrl+P** adds a red point at the yellow playhead and focuses its BPM. **Ctrl+G** adds a green point from any tab.
The **+** button follows the tab: All/Timing adds red; Inherited adds green. The nearby delete and move buttons
remove selected points or move the selected point to the yellow line.

Edit Time, BPM/SV and Meter in the point fields. **Enter**, Tab or clicking outside commits the edit;
**Esc** cancels the field edit. **Ctrl+Z/Ctrl+Y** undo/redo.

The **Shift** row under Auto-time makes fine grid adjustments: ❮ ❯ beside a beat step (1/1 to 1/64 of each line's own beat),
a millisecond step and a BPM step. It moves the red lines selected in the table (**Ctrl+A** selects them all, for a whole
song that sits early or late); green lines never move.
Keys: **Ctrl+Alt+←/→** beat step, **Ctrl+←/→** 1 ms (**Ctrl+Shift** 5 ms), **Ctrl+↑/↓** BPM step (**Ctrl+Shift** ten steps).
Holding a BPM arrow keeps nudging; a run is one undo step.

For Kiai, add a green point at the start of a section and tick **Kiai**. Add another at its end and clear Kiai.
Timing/effect points define the value in effect until another point changes it; verify the result in osu!.

## SV and normalization

**Manual SV is the default.** Entered/imported SV values stay fixed when red timing changes, so SV can be edited
before or after timing. In osu!mania, the visual scroll speed still depends on BPM as well as SV.

Enable **Auto normalize SV** to compensate for BPM changes relative to the main BPM over the whole audio.
Turning it on preserves the visible values as a baseline and adds missing compensation points.
Later red-line edits update compensation. Turning it off freezes the current visible rows and numbers.
Undo/redo restores both the mode and its corresponding green points. Copy and Save use the visible rows.

## Refine a part of the song

| Tool | Use it when |
| --- | --- |
| Auto-time range | A highlighted passage needs new timing while the rest of the song is correct. |
| Auto-time section | One red line's section needs its BPM and offset re-detected. |
| Fit offset | BPM is correct; the selected section's grid needs to move onto the beat. |
| Check sections | Find sections whose grid fits the audio poorly before editing them. |
| Multiply BPM | Correct half/double tempo, or repeatedly apply a custom factor such as `0.5`. |
| Snap to onsets | Selected lines are close to clear attacks and need small position corrections. |
| BPM from spacing | Short ramp steps already have boundaries; infer BPM from their spacing. |
| Fill ramp | Selected anchors define a rising/falling tempo; insert intermediate grid steps. |
| Bar line here | A selected red line should mark beat one of a measure; BPM/time stay unchanged. |

Each change is undoable. Fit/section tools need enough audible material; do not snap quiet passages blindly.
For worked examples and the difference between each tool, open **F2** or [the Thai guide](TOOLS-TH.md).
Algorithm measurements and failure cases belong in [Phase 3 results](PHASE3-STATUS.md).

## Copy and save

**Ctrl+C** copies selected timing rows. **Ctrl+Shift+C** copies all visible red/green rows.
Paste with **Ctrl+V**; rows at the same time are kept and marked as overlaps. Copy normalized is unnecessary:
normalization is an explicit editing mode and its output is already visible.

Copy defaults to **-33 ms** outside TempoMap. Settings → Keyboard shortcuts / copy profiles changes that value or selects a named setup.
Internal paste and Save retain source timing. Read [the clipboard details](AUDIO-IMPORT.md) and
[the calibration measurements](OSU-AUDIO-TIMING.md) before assuming another setup needs the same shift.

Save writes timing into an `.osu` file. Check it in osu! with audio and metronome; UI tests cannot verify that listening step.
The [manual checklist](EDITOR-MANUAL-TEST.md) tracks remaining desktop/audio acceptance.

**F1** opens the keys page: every command key as currently set, the fixed keys and mouse moves, and what the waveform
colours mean; **Change shortcuts…** there opens the editor. **F2** opens the Thai tool guide. Help → About shows the app
version and author. The menu is at the top left; the TempoMap mark, the theme switch (Dark, Light, System) are at the top right.
Every window and dialog follows the theme.


## Workspace and projects

**F3** opens Listening, Display/bookmarks and Proposal/review tools as cards (two columns when the window is wide). Listening includes volumes, pre-roll,
alternate speed, tap tempo, explicit A/B beat counts and multipliers. On narrow windows (under 1100 px),
the music/metronome sliders are here; the metronome stays one click away on the main playback row as the ♪ button.
The Shift row, **Loop** and **Play range** are on the main window (Loop and Play range on the waveform header).

Display offers filtered waveforms, onset strength, spectrogram, SV/Kiai lanes and four rows of measures.
Middle-drag pans, the top ruler shows time, and the overview seeks across the whole song. The table splitter resizes its panel.
Review shows proposed lines before Apply, current/proposed metronome audition, approximate BPM alternatives,
and a next-issue queue after Check sections. Alternative scores are relative signal strength, not confidence probabilities.

File → Save project stores a `.tmap` session with pending proposals, typed BPM, markers and view/listening state.
The app asks before discarding edited timing and offers recovery after an interrupted session. Save .osu remains
the game export; Save As, Revert and recent files are in File. Export .osz includes the current difficulty,
original audio and local media without saving over the source map.

File → Convert audio to Ogg explicitly creates another file with sample-rate and Vorbis quality controls (default 6).
Audio diagnostics explains native/tool availability. This build's native Opus decoder is unavailable: use the explicit converter
with ffmpeg, then open the converted file. [คู่มือภาษาไทยและตัวอย่าง](TOOLS-TH.md) covers each workflow.
