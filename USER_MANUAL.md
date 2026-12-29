# LogConsoleEnhanced User Manual

**Version 0.0.2.19 | Kerbal Space Program 1 (1.12.x)**

An in-game log viewer, exception investigator, diagnostic export tool and notebook for players, mod developers and support teams.

### Contents

- [1. Installation and first use](#1-installation-and-first-use)
- [2. The main window and Log Console](#2-the-main-window-and-log-console)
- [3. Quick Filter and saved filters](#3-quick-filter-and-saved-filters)
- [4. Silence rules and source attribution](#4-silence-rules-and-source-attribution)
- [5. Exception Detector](#5-exception-detector)
- [6. Notes2Log and persistent disk logs](#6-notes2log-and-persistent-disk-logs)
- [7. Export Data: start and select records](#7-export-data-start-and-select-records)
- [8. Export sources, formats and fields](#8-export-sources-formats-and-fields)
- [9. Diagnostic ZIP packages](#9-diagnostic-zip-packages)
- [10. Export presets, privacy and progress](#10-export-presets-privacy-and-progress)
- [11. Settings reference](#11-settings-reference)
- [12. Troubleshooting and file locations](#12-troubleshooting-and-file-locations)
- [13. Diagnostic tabs](#13-diagnostic-tabs)

## 1. Installation and first use

### Requirements

- Kerbal Space Program 1.12.x (the supported range in the version metadata).
- ClickThroughBlocker and ToolbarController, installed in their normal GameData locations.
- The KSPDev Utils library matching the release; retain the dependency supplied with the release.

Use the compiled release, not the source ZIP, unless you intend to build the mod. The plugin's installation checker expects `GameData/KSPDev/LogConsoleEnhanced/Plugins/LogConsoleEnhanced.dll`. Keep the release's directory structure and dependencies intact. The settings file intentionally resides separately at `GameData/LogConsoleEnhanced/PluginData/settings.cfg`.

### Install or upgrade

1. Close KSP and back up the existing mod and its configuration files.
2. Extract the release's GameData contents into your KSP installation's GameData folder. Verify that there is only one LogConsoleEnhanced DLL, in the expected location.
3. If upgrading from KSPDev LogConsole, copy your former Plugins/PluginData data into the new KSPDev/LogConsoleEnhanced/Plugins/PluginData folder. Copy settings.cfg to the separate settings location above. Session settings now reside in that same PluginData directory as session.cfg; on startup the legacy merged-mod session is copied only if the new file is absent. Do not run both console DLLs together.
4. If replacing standalone Notes2Log or ExceptionDetectorEnhanced, retain their settings until migration is verified and remove their separate DLLs. The standalone detector can conflict with the merged detector's disk output.
5. Launch KSP and press the backquote/grave accent key (`BackQuote`, usually below Esc) to open or close the window. The hotkey can be changed in Settings.

### Quick start: find a mod message

Open **Log Console**, enable **INFO**, select **Raw**, enter `PartSculptor` in **Quick filter**, and press Enter. Enable **Stack trace** and **Assemblies** if needed. If nothing appears, resume capture, check silence rules, and generate a fresh message in-game.

**Important:** LogConsoleEnhanced shows retained captured records. It is not an automatic importer of the entire KSP.log file.

## 2. The main window and Log Console

The tabs at the top are **Log Console**, **Exception Detector**, and **Notes2Log**, in that order. **Advanced Export...** opens a separate export window from any tab. Switching tabs preserves the console's filter and pause state and the note draft.

### Position, resize and appearance

- On first opening without saved dimensions, the console is centered at half the screen width and height. Drag any unused area of the window to move it, even partly beyond the screen. The Settings, Manage Silence Rules and Export Data windows also support dragging from unused areas, including during export progress. Interactive controls continue to take priority with left mouse. Middle-drag anywhere, including over controls, in any of the four windows. Export Data also supports explicit left-drag on its title and unclaimed areas.
- Drag the bottom-right `///` grip to resize. Position and dimensions are saved automatically. Use the snap buttons to fit the console to full height, the top third or the bottom third.
- If the console is off-screen, hold Shift while pressing the configured console hotkey. This resets the window to its centered default size.
- Log rows do not automatically word-wrap. Use the horizontal scrollbar to inspect long messages. Click a row to expand it and reveal multiline content, stack trace and available source controls.
- Settings > Appearance enables a solid console background and changes severity or highlight colors. The solid-background toggle, color and alpha apply to both the main console and Export Data. The Settings window is always opaque.

### Display modes

- **Raw:** inspect individual captured log events; useful when chronology or every occurrence matters.
- **Collapsed:** groups repeated messages according to the collapsed aggregator's grouping rules.
- **Smart:** automatically groups similar records to make repetitive output easier to scan.

The retained history and aggregation behavior depend on the selected mode. A row's repetition count can represent more than one captured event.

### Severity, pause and navigation

The INFO, WARNING, ERROR and EXCEPTION toggles are on the main toolbar, to the right of PAUSED. If the window is narrow, scroll that toolbar horizontally to reach every control. Use these toggles to control visible severity levels. Ordinary messages are INFO, which may be disabled by default. PAUSED freezes the visible snapshot while capture continues; unpause to see new records. Latest, Previous and Next navigate the full filtered results. The default maximum rows per page is 500, configurable in Settings. Quick Filter searches all retained records, not just the current page.

**Clear logs** clears the selected in-memory aggregator. It is not a filter reset or a disk-file deletion.

The bordered Export preview panel at the bottom contains the export status and scrollable record sample.

On Windows, the Export Data checkbox **Open export folder after export** opens Explorer at the actual output directory after a successful export. It defaults off and is remembered independently of presets. Failed or cancelled exports do not open Explorer.

## 3. Quick Filter and saved filters

### Searching

The Quick Filter performs a case-insensitive substring search across detected source and message. Click the field to edit it, then press Enter or click outside to apply; Escape discards the edit. The visible view is temporarily paused while editing, and the former pause state is restored afterward.

- **Stack trace:** hover for a tooltip; also searches captured textual stack traces.
- **Assemblies:** hover for a tooltip; also searches real managed stack-frame assembly names when available. Text-only Unity exception traces may lack this metadata; use Stack trace instead.
- **Highlight:** temporarily toggles visual highlighting of matching text, without changing which records match. A matching stack or assembly context may appear on a row even when the message itself does not contain the term.

For example, searching `PartSculptor` can find messages containing that text, a detected PartSculptor source, or its assembly name when the relevant option is enabled. To find ordinary diagnostic messages, enable INFO first.

### Store and activate multiple filters

1. Enter a term and commit it.
2. Click **Save filter** to store and activate it.
3. Repeat for other terms, for example `PartSculptor` and `ModuleManager`.
4. Open **Saved** to toggle each stored filter on or off, or remove a saved entry.

The current Quick Filter and enabled saved filters use **OR matching**: a record matching any enabled term can appear, subject to severity and capture restrictions. They are not an AND query or a regular-expression search.

**Clear filter** clears the current search and disables saved filters without deleting their stored entries. **Disable all saved filters** leaves the saved list available for future activation. Filter text, saved terms, active terms and search options persist in session.cfg.

### Find a text match without highlighting

Open Settings > Appearance and change **Highlight filter matches** to set the saved default. Use the toolbar's Highlight checkbox for a temporary override during the current session.

## 4. Silence rules and source attribution

Quick Filter hides records from the display. Silence rules, in contrast, can prevent captured records from reaching the in-memory console aggregators. The persistent disk logger does not apply these rules.

Open **Manage Silence Rules** from the Log Console or from Settings > Silence rules.

- Add a source pattern, choosing exact match or Prefix, then click Add.
- Select Edit to change an existing pattern or its match type; Save commits the edit. Remove deletes a rule immediately.
- Exact and prefix rules are case-sensitive and operate on detected source names, not arbitrary message text. Blank, duplicate and protected wrapper patterns are rejected.
- Expanded log rows also offer available source and prefix shortcuts to silence a source.

### Diagnosing over-filtering

The toolbar reports silenced counts by severity (INFO green, WARN yellow, ERROR red, EXC matching the Exception toggle); the manager shows silenced versus incoming counts. Reset counters clears the diagnostics, not logs or rules. A warning appears if at least 80% of the most recent sample (up to 500 messages, with a minimum of 100) was silenced, overall or for a severity.

Enable **Bypass silence rules** temporarily to accept newly generated messages without those rules. Resume a manually paused console. Bypass is session-only. Turning it off re-applies configured rules to retained console records. Previously discarded records cannot be recovered by enabling bypass; consult the persistent logs or reproduce the event.

### Source overrides

Some logging frameworks use a common wrapper for messages emitted by many mods. Source overrides skip those wrappers when identifying the real caller. ModuleManager's known Unity logging wrapper is skipped automatically and is protected from being silenced as a wrapper.

Settings > Source overrides accepts one exact source or prefix per line. Changes apply to newly captured logs; old records retain their original attribution. Source attribution is a useful clue, not proof that a particular mod caused a problem.

## 5. Exception Detector

The second tab captures issues independently of console silence rules and the currently selected tab. It groups by severity and message, displays counts and attempts to identify the source mod from the stack trace.

- **Exceptions/sec (10 seconds)** estimates the rate of tracked exceptions in a rolling ten-second interval. The distinct-issue count is separate from total occurrences.
- **Filter** searches issue message, source and stack text case-insensitively. This is separate from the Log Console Quick Filter.
- **Wrap** controls wrapping of the issue list. **Clear issues** resets detector memory and rate; it does not erase the main log or disk file.

### Investigate an issue

Click an issue. The detector copies its message and stack trace to the clipboard, sets the Log Console Quick Filter to the underlying message (or source if the message is empty), temporarily disables saved filters, and switches to the Log Console. Enable the appropriate severity, Stack trace or Assemblies if necessary. A detector issue may have no matching retained console record due to silencing, retention, pause or different capture rules.

### Settings / rules

Open **Settings / rules** to edit detection behavior. Changes take effect in the detector; click **Save detector settings** to persist them.

- **Whitelist:** matching message text is ignored when Use whitelist is enabled, unless Alwayslist takes precedence.
- **Alwayslist:** matching text is forced into consideration when Use alwayslist is enabled, including INFO.
- **DoublePass:** identifies loader messages that can be associated with a later warning/error/exception.
- **SinglePass:** identifies messages eligible for detector disk logging even when Full disk log is off.

Patterns are case-sensitive substrings, one per line. Include INFO enables informational tracking; Hide known loader INFO suppresses certain loader entries; Full disk log controls detector disk logging. The detector writes `Logs/LogConsoleEnhanced/ExceptionDetector/ed.log` and saves configuration in its Plugins/PluginData directory.

For a support report, export distinct issues with their frequency, stack and optional rolling rate and rule metadata.

## 6. Notes2Log and persistent disk logs

### Manage notes

The third tab provides a saved-note list on the left and Title and Note fields on the right. Use it to record reproduction steps, test results, mod versions and observations.

- **New / Clear:** start an empty draft, leaving saved notes untouched.
- **Save:** update the selected note or create one if no saved note is selected.
- **Save as new:** store a separate copy.
- **Delete:** remove the selected saved note. Duplicate titles are permitted.
- **Write to log:** emit Notes2Log-prefixed INFO messages through Unity's logger, including separators. This is independent of saving a note.

To reproduce a bug, write a note such as “Start docking test - expected vessel to remain stable,” click Write to log, then perform the test. Enable INFO in Log Console and search for Notes2Log to find the marker. Save the note if you want to retain it independently of log history.

Selecting another note or New / Clear replaces the current draft. Save important edits before doing so. Switching tabs retains the current draft.

Legacy Notes2Log data is read if the merged notes file is absent. Saving writes the merged file, leaving the legacy file unchanged. New and updated notes have a saved UTC timestamp; older notes without that metadata stay undated.

### Disk logs

Persistent logging normally writes to `Logs/LogConsoleEnhanced/logs/`. Its INFO file includes all severities; WARNING includes warnings and higher levels; ERROR includes errors and exceptions. Disk filename, output selection and cleanup policies are configurable and require a KSP restart to apply. The old default path is upgraded automatically on startup; previous archives remain in place, and custom directories are preserved.

**Clear disk logs...** on Log Console opens a confirmation. The **Settings** button is beside it on the same row, below Quick Filter. **Delete archived logs** removes eligible closed top-level .INFO.txt, .WARNING.txt, .ERROR.txt and .log files from the dedicated LogConsoleEnhanced logs directory. Current writers, redirects, nested folders and unrelated files are preserved. Locked files are reported as failures. It never targets root KSP.log or Player.log. Back up or export archives first if you need them.

## 7. Export Data: start and select records

Open **Advanced Export...** beside the tabs. The source defaults to the active tab. Select the source, scope, severity and fields, choose a format and filename, review the preview, then click **Export**. Use **Refresh preview** after generating new data or changing the console view. The preview contains at most eight samples; its record count describes the complete snapshot.

### Log Console scopes

| Scope | What is included |
|---|---|
| Filtered | All matching retained pages, not just the visible page. |
| All retained | Rows in the current mode's retained snapshot, independently of the Quick Filter. |
| Current page | Rows on the current filtered page. |
| Selected rows | Marked retained rows, or the expanded row if none are marked. |
| Recent | The newest requested number of retained rows, then severity filtering. |
| Time range | Rows whose first-to-last occurrence interval overlaps the inclusive local time range. |
| Since last export | Retained rows at or after the last successful primary console export watermark. |

**Select multiple rows:** Ctrl-click (Command-click on macOS) a row to mark or unmark it. Marked rows display [*] and persist across pages and filter changes. Use **Clear marks** to reset them. Marks are session-local, cleared on mode change or Clear logs, and cannot retain rows evicted by retention.

**Incremental exports:** for comprehensive incremental collection use All retained and every severity for the initial export, then Since last export. The timestamp is saved in export-presets.cfg; cancelled, failed, empty and non-console exports do not advance it. The boundary is inclusive, so some overlap is possible. Partial exports may skip unselected earlier records. Aggregated counts are total counts for the row, not incremental deltas.

Export uses the captured or paused data available to the current mode. It does not clear logs, change filters, resume a pause or save notes.

## 8. Export sources, formats and fields

### Source-specific options

- **Exception Detector:** choose minimum occurrences, frequency/source/severity sorting, and full detail or summary without stack traces. The optional rolling exception rate and detection rules/settings become labeled metadata records, independent of the issue filters. The detector does not retain issue timestamps. The export uses tracked issues, rather than limiting itself to the separate detector UI's text search.
- **Notes2Log:** choose Saved + draft, Saved only, Selected saved or Current editor. Unchanged selected notes are not duplicated. A changed draft can be exported without saving it.
- **Console annotations:** enable Include saved notes and changed draft as annotations. Notes and log records are sorted chronologically by latest occurrence; legacy notes and drafts with no timestamp follow the timed rows. Annotations are independent of log severity and scope and have Kind=note.

### Select an output format

| Format | Best use |
|---|---|
| LOG (.log) | Compact, human-readable chronological text. |
| TXT (.txt) | Labeled fields for troubleshooting. |
| CSV (.csv) | Spreadsheet or automated analysis; comma-delimited. |
| TSV (.tsv) | Tab-delimited spreadsheet or text analysis. |
| JSON (.json) | Structured typed array for scripts or other programs. |
| HTML (.html) | Self-contained, offline-readable report. |
| Markdown (.md) | GitHub issue or documentation report. |

CSV and TSV contain quoted raw text and a UTF-8 BOM. Import log text as text rather than allowing spreadsheet formula interpretation. HTML and Markdown render escaped/literal message content.

### Include fields

Choose Severity, Times, Origin, Title, Message, Stack, Count, Id, Draft, Assemblies and Kind. Missing information is not fabricated. Assemblies is derived from captured managed stack frames; text-only traces can be blank. Kind distinguishes normal records, notes, statistics and rule data. Keep Kind, Title and Message enabled for meaningful exception metadata and note annotations.

Export has its own severity selection (including Assert and Other); notes and metadata have no severity and are unaffected. Use a filename without an extension, path separators or reserved characters. Exports go to `Logs/LogConsoleEnhanced/Exports/`. Existing files are not overwritten.

## 9. Diagnostic ZIP packages

Select **Create diagnostic ZIP package** to package your selected report in its chosen format. ZIP packages now use STORE (uncompressed) entries with CRC-32 and ZIP64 support, avoiding the runtime compression assembly dependency; the resulting archives may be larger. Optional extras include other sources, system/mod information and, only when report privacy redaction is disabled, raw logs or configuration. Redacted archive copies are separately opt-in.

### What the package can contain

| Item | Contents |
|---|---|
| Console, Exceptions, Notes reports | Primary source plus optional other source snapshots. |
| ExportSummary.txt | Included reports and attachment availability. |
| SystemInformation.txt | OS, runtime, processor count and process architecture. |
| LoadedAssemblies.txt | Assemblies known to the running process. |
| InstalledMods.txt | GameData folders, config folders, AVC manifest paths/versions and installed DLL identities. |
| Attachments/ | Explicit raw logs, configuration and selected current or closed archives. Redacted archives are in Attachments/Redacted/. |

The extra-source option takes all available retained console rows, tracked issues and saved notes for the additional sources; export severity/field selection still applies. Saved notes added as an extra source exclude drafts. The inventory is based on files, not a package-manager database. Unknown versions and inaccessible metadata are not guessed.

### Include archived logs

1. Enable diagnostic ZIP and click **Select Archives...**. In the separate selector, choose **Exclude archives**, **Include raw archives**, or **Include redacted archives**. Raw mode is unavailable while report privacy is enabled. Redacted mode is available regardless of report privacy; it affects archive text only.
2. In Select Archives, choose **Refresh archives**. The window is draggable, resizable and scrollable.
3. **Select current archives** is the default, selecting active INFO/WARNING/ERROR files in the dedicated folder. Select all archives includes older files as well; select individual files or Clear archive selection to override. Selection controls are disabled while archives are excluded, but the list and marks remain visible.
4. Click **Done** to return to Export Data without losing selections. Export, then inspect the Attachments folder and ExportSummary.txt. Raw files appear under `Attachments/Logs/LogConsoleEnhanced/logs/`; redacted copies under `Attachments/Redacted/Logs/LogConsoleEnhanced/logs/`. Current writers are flushed first. Files are read only to the length observed at copy start, with logging continuing. Redacted copies preserve line endings, replace common filesystem paths with [PATH] and record counts of input bytes, lines, changed lines and replacements. No original files are modified.

The picker is independent of Include raw KSP / ModuleManager logs. It excludes redirects and unrelated files. Current writers are marked [current]; if there are none in the dedicated folder, no historical file is selected by default. Presets remember archive handling mode but not individual marks. A raw preference is suppressed while report redaction is on and restored when it is turned off, unless another mode is chosen. Refresh reconciles marks with available files. Redacted archives accept UTF-8 text with optional BOM, no NUL, and lines at most 1,048,576 characters. If redaction fails, the ZIP is not published; no raw fallback. Neither archive mode applies report filters, and filenames or other metadata may still disclose information. Logs may duplicate messages across severity files.


### Player.log discovery

Raw logs may include KSP.log, ModuleManager.log and Player.log. Player.log is discovered from the KSP root or KSP-specific Unity locations: Windows LocalLow, Linux XDG configuration or ~/.config/unity3d, and macOS Library/Logs. The newest available candidate is chosen; verify that it belongs to the intended KSP installation.

## 10. Export presets, privacy and progress

### Reuse export options

Expand **Export presets**. Built-ins are read-only:

- **Quick Debug:** a convenient starting point for a filtered report.
- **Bug Report:** exception-oriented report with selected issue severities.
- **Developer Analysis:** all retained console rows in CSV.
- **GitHub Issue:** exception summary in Markdown and diagnostic ZIP with extra sources.
- **Full Diagnostics:** all retained data with diagnostic ZIP, extra sources and system information. Raw attachments remain opt-in.

Select a preset and click Apply. Save new stores the current options with a unique name. Duplicate copies a preset; Rename changes its name, Update replaces its choices, and Delete requires confirmation. Last used restores the last successful export options. Reopening Export Data keeps the active tab as its initial source; filenames are generated anew and stored explicit time ranges are absolute.

### Privacy before sharing

**Redact common filesystem paths (best effort)** is enabled by default. It replaces known KSP/home paths and common absolute paths in report text. It may remove surrounding text and cannot guarantee anonymity; preview text is hidden while redaction is on.

Raw logs, configuration and raw archived files are excluded while report redaction is enabled. Explicitly selected redacted archives can still be included. Raw attachments are not filtered or redacted. System and mod metadata may identify your setup; review all output yourself. Check for usernames, private paths, server details, personal notes and secrets before attaching files to a public support thread.

### Progress and cancellation

Snapshot preparation can briefly pause the interface. Writing proceeds in the background; one export runs at a time. Progress displays records processed and, for each attachment, copied bytes, initial size and percent. It is not the compressed ZIP size.

Click **Cancel export** to request cancellation; this is cooperative between records or attachment chunks. Closing the export window does not cancel the job. Reopen Export Data to check status. A cancelled or failed job normally removes the temporary file; a completed published file cannot be undone by cancellation. If the destination already exists, use a different filename.

## 11. Settings reference

Click **Settings** on the Log Console toolbar. All pages edit a draft. **Apply** validates, activates and saves the relevant settings groups. **Revert unsaved** reloads applied values; **Close / Cancel** discards unapplied changes. The window reset acts immediately.

| Page | Controls and effective time |
|---|---|
| General | Console hotkey (Unity KeyCode, e.g. BackQuote or F10); reset window position/size. Hotkey applies immediately; interception enable/disable requires restart. |
| Appearance | INFO/WARNING/ERROR/EXCEPTION colors; solid background and color; filter highlight color and default. Immediate. |
| Retention | Maximum displayed rows; maximum retained records per severity and raw buffer sizes for each mode. Immediate. |
| Disk logging | Enable, path, prefix, timestamp format, INFO/WARNING/ERROR output flags and cleanup limits for count, size and age. Restart KSP. |
| Source overrides | Exact and prefix source override patterns. Applies to newly captured logs. |
| Silence rules | Opens the protected manager; changes there save immediately and independently of Apply/Cancel. |

### Values and defaults

- Colors are comma-separated RGBA decimal values in the range 0 to 1, for example `0.15,0.15,0.15,1`. Solid background is enabled by default; saved preferences override the default. The default color is RGB 0.3, with alpha 100%. Adjust Background alpha on Appearance; changes preview while Appearance is open and Apply persists them. The Settings window remains fully opaque.
- Raw, Collapsed and Smart modes normally default to 10,000 records **per severity**. Buffer sizes must be at least 1. Lowering a retention limit evicts extra retained records immediately; paused snapshots remain unchanged until resumed.
- Maximum displayed rows defaults to 500, valid range 1 to 100,000. It controls page size, not capture or retained history. Applying resets the page to the latest.
- Disk cleanup limits use -1 or 0 to disable an individual limit. Age is in hours and accepts fractional values. Disk buffer and inherited max-record fields are not disk-file cleanup limits.
- Filename prefixes and formatted timestamps must produce valid file names. Restart to apply changes to disk writing and cleanup.

The editor manages known settings, not arbitrary ConfigNode text. Use backups before manually editing files. For save errors, read the affected configuration-group status; changes may be applied in memory even if some groups fail to save.

## 12. Troubleshooting and file locations

| Symptom | What to check |
|---|---|
| No INFO messages or mod name matches | Enable INFO, clear filters, choose Raw, resume, check Stack trace/Assemblies and bypass silence rules; generate a fresh message. |
| Exception issue has no console match | Detector is independent; check severity, retention, pause and silence rules. |
| Console is off-screen | Shift + configured console hotkey resets centered half-size. |
| Long message appears cut off | Scroll horizontally or click the row to expand. |
| Filter matches but is not highlighted | Enable the toolbar Highlight toggle or its saved Appearance default. |
| Settings or notes not retained | Check status, write permissions, correct paths and duplicate/legacy installs. |
| Export is empty | Refresh preview; check source, scope, independent export severity and retained snapshot. |
| No archive choices | Enable ZIP, open Select Archives... and click Refresh archives; current logs are listed when located in the dedicated folder. Choose an inclusion mode to edit marks; raw mode is disabled when report privacy is enabled. |
| Installation warning | Keep one DLL in the location expected by the install checker; verify dependencies. |

### Paths relative to the KSP installation

- Plugin DLL: `GameData/KSPDev/LogConsoleEnhanced/Plugins/LogConsoleEnhanced.dll`
- Configuration: `GameData/LogConsoleEnhanced/PluginData/settings.cfg`
- Export presets and watermark: `GameData/LogConsoleEnhanced/PluginData/export-presets.cfg`
- Saved notes and detector rules: `GameData/KSPDev/LogConsoleEnhanced/Plugins/PluginData/` (notes2log.cfg, exceptiondetector.cfg).
- Session settings: GameData/LogConsoleEnhanced/PluginData/session.cfg (migrates from the former Plugins/PluginData location if absent).
- Default disk archive directory: `Logs/LogConsoleEnhanced/logs/`
- Detector disk output: `Logs/LogConsoleEnhanced/ExceptionDetector/ed.log`
- Export destination: `Logs/LogConsoleEnhanced/Exports/`

### Recommended bug-report workflow

Write a Notes2Log marker with reproduction steps. Reproduce the issue, inspect it in Exception Detector, then export the relevant console rows and detector details as a ZIP. Add system/mod inventory if useful. Inspect/redact the package before sharing. Include your KSP and mod versions and expected versus observed behavior.

This manual describes the 0.0.2.19 source and its intended behavior. Compilation and in-game acceptance of that release were not verified in the packaging environment.

### Export Data resizing

Drag the horizontal bar between the upper export options and lower Export preview to redistribute their heights. Drag up to enlarge the preview or down to enlarge the options; the outer window size and fixed footer do not change. Both panes remain scrollable and have a minimum height. Drag the bottom-right `///` grip vertically to resize only the preview, leaving the currently chosen options height fixed. The splitter is hidden while exporting. Refresh preview, centered Export and Close (Cancel export and Close while writing) remain accessible outside the scroll areas. The split resets to the initial layout when a new Export Data session opens.

Include fields uses four aligned columns; all eleven field toggles remain independently selectable.


## Simple Diagnostic Export

Install ToolbarController (GameData/001_ToolbarControl) along with ClickThroughBlocker. Click the new Diagnostics clipboard/magnifier toolbar icon in the stock launcher or Blizzy toolbar, as configured in ToolbarController. Confirm **Create raw ZIP** to start. It includes current LogConsoleEnhanced disk writers (not historical files), KSP.log, Player.log, Exception Detector ed.log, ModuleManager log directory and cache, game and LogConsoleEnhanced settings, installed mod inventory, loaded assembly identities, system information, and the complete current on-disk save directory. The ZIP goes to Logs/LogConsoleEnhanced/Exports. No advanced report filters are applied, and no advanced preset or watermark is changed. It uses the existing background job, per-file byte progress and Cancel export. Closing the dialog does not cancel the job; reopen the toolbar to see progress or result.

The save directory is captured from the loaded game on the main thread. No game is force-saved; unsaved changes are not included. Only that save's files and subdirectories (including empty folders) are copied, not sibling saves. Files are copied read-only up to the length at open; files may change during copying, so this is not an atomic backup. Missing/inaccessible files and skipped redirects are reported; a mid-copy read/write error cancels publication. If the game is not loaded, the save is omitted and reported. The ZIP is a raw package: it may contain private information. Review it before sharing; it is never automatically uploaded.

## Advanced Export

Open **Advanced Export...** beside the console tabs for the existing detailed interface. With diagnostic ZIP selected, turn off report redaction to enable the independent raw attachment toggles: KSP.log/Player.log, ModuleManager logs, ModuleManager cache, game/mod settings and complete current save. Raw attachments are blocked when report redaction is enabled. Selected raw attachments require confirmation; other report/ZIP export functionality and archive-specific redaction are unchanged. Old presets migrate their combined raw/config choices to the corresponding MM options; current save is initially off.


## 13. Diagnostic tabs

All seven tabs share one compact row on the main console; long labels wrap if necessary. The three existing source tabs and Advanced Export remain available. See [Diagnostic tabs](DIAGNOSTIC_TABS.md) for detailed field descriptions and usage. Input Locks and Version Info work outside flight; Flight Info requires an active vessel; Delta V Info supports flight and the VAB/SPH when the stock simulation is ready. The additional tabs are live diagnostic views, not additional export record sources. Opening Advanced Export from any of them defaults to the Log Console source.
