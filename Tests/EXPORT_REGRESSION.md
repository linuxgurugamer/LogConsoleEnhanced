# Export release regression checklist

## Automated checks

From the project root:

```powershell
python Tests/verify_rename.py
python Tests/verify_export_phase1.py
python Tests/verify_export_phase9.py
python Tests/verify_export_remaining.py
python Tests/verify_crashfix.py
python Tests/verify_window_drag.py
python Tests/verify_export_background.py
dotnet run --project Tests/LogConsoleEnhanced.QuickFilter.Tests.csproj -c Release
```

Python checks validate structure, not C# behavior. The .NET console tests exercise selection, capture, writers, escaping, cancellation, ZIP attachments, overwrite protection and detached privacy redaction. Build the actual KSP project using BUILD.md before in-game testing.

## In-game acceptance (record pass/fail for each)

| Area | Procedure and expected result |
|---|---|
| Window | Open from all tabs; verify correct source, shared background setting, dragging, click-through protection and close/reopen. |
| Selection | Test all seven scopes, each mode, paused state, more than one page, empty results and invalid ranges. Preview count matches exported count; main filters unchanged. |
| Fields | Toggle every field and severity; confirm omitted fields absent and notes unaffected by severity. |
| Formats | Export all seven formats with Unicode, multiline text, quotes, tabs, HTML and Markdown syntax. Parse JSON, import delimited files as text, open HTML offline. |
| Exceptions | Test minimum count, all sort options and summary stack omission. |
| Notes | Test all four scopes with unchanged and edited notes; export never saves a draft. |
| ZIP | Test each format with other sources, metadata, missing attachments and explicit raw attachments. Open archive and inspect summary. |
| Presets | Apply each built-in, duplicate, save, rename, update, delete, reject duplicate names, restart and restore last successful settings. |
| Privacy | Test known home/KSP paths and absolute paths; original data unchanged, raw attachments excluded, inspect metadata manually. |
| Background | Export a large snapshot while generating logs; progress updates, only one job runs, closing/reopening preserves job status. |
| Cancellation | Cancel during report and attachment writing; no incomplete final file or leftover temporary file under normal filesystem conditions. |
| Failures | Existing filename, read-only destination, missing attachment and insufficient disk space; verify clear status and no overwrite. |
| Lifecycle | Exit scene or destroy console during export; verify cancellation and no Unity exceptions. |

## Remaining-enhancements acceptance

| Area | Procedure and expected result |
|---|---|
| Multi-row | Ctrl/Command-click across pages, unmark, change filter, export selected rows, clear marks, change mode; old expanded-row behavior remains. |
| Incremental | Export all rows, generate new rows, select Since last export; latest timestamp boundary may repeat. Cancel a job and verify watermark is unchanged; restart and verify it persists. |
| Archive picker | Enable ZIP and disable redaction, select closed and current files, refresh, export and inspect bytes. Toggle redaction and verify no raw attachment is included. |
| Assemblies | Compare managed stack-frame names to Quick Filter assembly matches; missing frame metadata remains blank. Toggle field off. |
| Detector metadata | Enable rate/rules with no matching issues; verify metadata rows still appear in all formats. |
| Annotations | Save a new note between log records; verify chronological export and legacy/draft notes at end, unchanged notes not duplicated. |
| Inventory | Include system metadata, inspect content-only mods, nested AVC manifest versions and both loaded/unloaded DLLs. |
| Player.log | Verify installation root and real platform log paths, missing-file summary and no absolute paths in ZIP entry names. |
| Byte progress | Copy a large attachment; verify bytes increase, reset per attachment and cancel mid-copy without publishing partial ZIP. |

## Startup crash compatibility (0.0.2.1)

- TestStoredZipWriter reads produced STORE archives with the independent desktop ZIP reader, checks a standard CRC-32 vector, empty and Unicode entries, multiple write chunks, ZIP64 entry counts, duplicate and traversal rejection and cancellation at finalization.
- TestSessionSettingsMigration checks missing legacy data, exact copying, idempotence and preservation of existing files.
- After building the KSP DLL, run the test project with the actual DLL path as the optional argument to inspect its AssemblyRef metadata without loading it:

    dotnet run --project Tests/LogConsoleEnhanced.QuickFilter.Tests.csproj -c Release -- "path/to/LogConsoleEnhanced.dll"

- Start KSP 1.12.5 with LogConsoleEnhanced and ScrollWheelGuard enabled; verify no unresolved compression assembly messages and that startup reaches the main menu. If it still crashes, isolate ScrollWheelGuard and compare fresh logs.
- Export a diagnostic ZIP, open with Windows Explorer or 7-Zip, compare extracted reports and attachments to originals, cancel a large export, and restart KSP to verify migration and persistence from the new session path.

## Whole-window dragging acceptance (0.0.2.2)

- Drag the title, blank corners, labels and unused body areas in each of the four windows. Each window should move independently.
- While an export is running, drag its progress window from blank space; confirm Cancel and Close remain functional.
- Edit text, toggle buttons, select and mark log rows, drag scrollbars and use the main /// resize grip. None of these interactions should initiate window dragging.
- Drag the console partly off-screen, recover it with Shift plus its hotkey, and close/reopen KSP to check position persistence. Verify ClickThroughBlocker still protects the game.

## Export background acceptance (0.0.2.3)

- With solid background off, the main console and Export Data use the normal translucent window skin. Settings stays opaque.
- Enable solid background and select a distinct color; both the console and Export Data should use that color with the configured alpha. Settings remains opaque and uses the configured color.
- Change the setting with Export Data already open, and repeat while an export is running. Confirm drag, cancel and close still work; the GUI colors must be restored after drawing.

## Log directory acceptance (0.0.2.4)

- Start KSP with the shipped settings and with the old default path in existing settings. Verify INFO/WARNING/ERROR writers use `Logs/LogConsoleEnhanced/logs` and Exception Detector writes `Logs/LogConsoleEnhanced/ExceptionDetector/ed.log`.
- Confirm custom persistent paths remain unchanged, and old archives stay in place.
- Refresh the archive picker and export a non-redacted diagnostic ZIP. Selected closed files should appear under `Attachments/Logs/LogConsoleEnhanced/logs/`; unselected files, legacy logs and detector files must be excluded.
- Clear archived logs and confirm only eligible closed files in the new default directory are deleted.
- Run `python Tests/verify_log_paths.py` for source/config wiring checks.

## Toolbar layout acceptance (0.0.2.5)

- Verify all four colored severity toggles and their counts are to the right of PAUSED, on the same row as the mode controls. At narrow widths, scroll horizontally to reach each toggle.
- Settings is beside Clear disk logs, including while the disk deletion confirmation is visible.
- Check pause, severity filtering, Quick Filter editing, settings, cleanup confirmation, window drag and resizing with the toolbar at the top and bottom.
- Run `python Tests/verify_toolbar_layout.py` for source layout and action wiring checks.

## Verification status for 0.0.2.16

Structural checks run in the packaging environment. The .NET SDK and KSP runtime are unavailable there; C# regression execution, actual mod compilation and in-game acceptance remain pending. Do not interpret a successful ZIP integrity check as a successful build.

## 0.0.2.6 appearance acceptance
- Fresh settings: console and Export Data opaque; explicit false remains supported.
- Clear disk logs and Settings appear below Quick Filter.
- Hover Stack trace and Assemblies: readable opaque tooltips, no control interference.
- Silenced footer: green INFO, yellow WARN, red ERROR, EXC follows configured exception color.
- In-game and compiled checks remain pending.

## 0.0.2.7 acceptance
- Verify default RGB 0.16 and 100% alpha, slider and RGBA field synchronization, immediate preview, Apply/restart and Cancel/Revert. Settings is opaque even at 0% console alpha.
- Left-drag unused space and middle-drag over text fields, log rows, scroll views and buttons in all four windows; verify resize, clicks, scrollbars and release outside the window. Repeat during export.
- Centered Export button remains aligned; on Windows opt in, restart and export both a report and ZIP to a path containing spaces. Explorer opens the actual destination only after success. Disable preference and verify no launch; cancel/fail exports and verify no launch. Check preference survives swapping presets and is hidden on non-Windows.
- Run python Tests/verify_appearance_export_ui.py.

## 0.0.2.8 acceptance
- Fresh settings use RGB 0.3, alpha 100%; existing saved colors remain unchanged.
- Left-drag Export Data title and unused body areas, middle-drag over options and preview; release outside the window. Test normal and busy states, overlap with the console, resize grip and control clicks.
- Confirm bottom Export preview has a visible border and fixed heading, scrolls independently, and does not change redaction or selected records.

## 0.0.2.9 acceptance
- Resize Export Data vertically using ///. Check fixed options pane and width, growing/shrinking preview, minimum height and release outside window.
- At minimum height, enable diagnostic ZIP, all attachments, long filename, presets, all sources and privacy options. Scroll upper pane; Refresh preview, centered Export and Close must remain visible. Repeat with export running and Cancel export/Close.
- Check title/middle dragging, resize and button clicks do not interfere; test a smaller display.

## 0.0.2.10 acceptance
- Check Include fields has four aligned toggles per row (4/4/3). Toggle each field independently and check export selection, including at narrow window widths.

## 0.0.2.11 acceptance
- Open Export Data with redaction enabled; no raw attachments. Enable ZIP and disable redaction: current INFO/WARNING/ERROR files marked, older files unmarked.
- Select all, clear, manually toggle, then Select current archives; only current writers are marked. Refresh preserves manual choices, while default mode follows current writers.
- Export current logs while writing, verify ZIP attachments and continued capture. With redaction enabled check no raw attachments; Clear disk logs still preserves active writers. No automatic historical fallback if the current files are outside the dedicated folder.

## 0.0.2.12 acceptance
- Enable ZIP with redaction on: archive list and current markers remain visible; current selections are marked, selection buttons and file toggles are disabled, privacy explanation is visible, and Refresh archives works.
- Disable redaction, manually select a mix of current and closed files, enable redaction and verify the marks remain but cannot be edited. Export and verify no raw attachments. Disable redaction again and verify the same marks are restored and editable; export and verify only selected archives are attached.
- Repeat with Clear archive selection, default current mode, toggling ZIP and applying presets with differing redaction settings. Refresh reconciles deleted files and current mode follows active writers. Check unrelated export controls remain enabled.
- Run python Tests/verify_archive_redaction_visibility.py. Runtime IMGUI acceptance remains pending.

## 0.0.2.13 acceptance
- With report redaction on and ZIP enabled, default effective mode is Exclude; the archive list is visible, file controls disabled, raw mode unavailable. Choose Include redacted archives, select current and historical files, then switch back to Exclude and verify marks remain unchanged. Switch report redaction off: raw preference is restored only if still preferred; explicit Exclude/Redacted remain selected. Apply and reopen presets; confirm mode persists but marks default to current.
- Export both inclusion modes with a current writer and closed archive containing KSP/home paths, foreign Windows/Unix/UNC paths, Unicode, blank lines, mixed line endings and path text crossing input chunk boundaries. Verify raw bytes unchanged; redacted entries under Attachments/Redacted/; safe text and line endings retained; original files unchanged; active writer continues. Redacted archive mode also works with report privacy off.
- Verify no unselected, redirected, legacy, detector or unrelated files included. With report redaction enabled inspect ZIP for absence of all raw log and config attachments. Summary gives mode and per-file/aggregate statistics.
- Cancel mid-redaction and try invalid UTF-8, NUL, excessive line length or file truncation: no published ZIP or raw fallback. Test missing files, empty files, UTF-8 BOM, snapshot bounds, progress and no overwrite.
- Run the desktop regression TestArchiveRedaction and python Tests/verify_archive_redaction_visibility.py. KSP IMGUI acceptance and compiled tests remain pending.

## 0.0.2.14 acceptance
- Open Export Data; enable ZIP and verify a single Select Archives... button appears alongside the ZIP options. No archive modes, file list or selection buttons remain on the parent.
- Click Select Archives...; separate window lists current and historical logs with mode controls, Refresh, Select current/all, Clear selection, and Done. Check raw mode is disabled when report privacy is on, Exclude preserves marks, and Redacted enables selection. Change modes and select files, close Done, reopen; choices remain.
- Scroll through many files and long filenames, resize both dimensions using ///, left-drag unused areas and middle-drag over controls. Check Done stays visible, clickthrough is blocked, and the window inherits the console background preference. Ensure reopening the selector raises the existing window.
- Close the parent, hide the console, disable ZIP (including via preset) or start an export; no orphan selector or stuck drag/resize control. Re-enable ZIP during the same Export Data session; surviving file marks remain. Check export contents against selected mode and files.
- Run python Tests/verify_archive_window.py plus existing export and privacy checks. KSP IMGUI and compiled tests remain pending.

## 0.0.2.15 acceptance
- Left-drag the horizontal divider up and down: the options and preview heights change in opposite directions, the outer window does not move or resize, and the fixed footer is stationary. Clamp at each end and check both panes remain scrollable.
- Release outside the window and lose application focus while dragging: capture releases without moving the window, getting stuck, or triggering another control. Middle-drag over the divider still moves the window. Use the corner /// grip after changing the split; only the preview height changes.
- With ZIP/presets/options expanded and a large preview, check the divider never overlaps either pane, the footer remains visible, and scrollbars, Select Archives... and buttons remain usable. Check small window heights and the absolute minimum.
- During export, verify the splitter is hidden and Cancel export/Close remain visible. Close and reopen the export window; default split restores for a new session.
- Run python Tests/verify_export_splitter.py and the desktop geometry regression tests. Actual C# compilation and KSP IMGUI acceptance remain pending.

## 0.0.2.16 acceptance
- In stock launcher and Blizzy toolbar, verify one recognizable Diagnostics icon registered via ToolbarController across scenes, including when the console is hidden. Cancel the privacy confirmation; verify no ZIP. Confirm Create raw ZIP and verify current writers (including a custom writer directory), Player/KSP/MM/ED logs, cache, settings, system/mod/assemblies and only the loaded save tree, with empty dirs. No automatic sharing.
- At main menu/no loaded game, verify omission in summary. Check locked/missing files, symlinks, sibling saves, save names with spaces, live logging, per-file progress, cancellation, no temp output and intact originals. Save is on-disk, not an atomic snapshot or forced save.
- In Advanced Export enable ZIP; raw attachment toggles are visible but disabled with report redaction. Disable redaction and verify independent MM log/cache/current-save selections and explicit confirmation. Apply old/new presets; simple jobs must not change advanced Last used or watermark. Verify a second export cannot start while either job is busy.
- Run python Tests/verify_simple_diagnostics.py and desktop TestSimpleDiagnostics. In-game ToolbarController, IMGUI and compiled tests remain pending.
