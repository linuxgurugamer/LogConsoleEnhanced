# Export Data — user guide (0.0.2.17)

## Simple Diagnostic Export

Install ToolbarController (GameData/001_ToolbarControl) along with ClickThroughBlocker. Click the new Diagnostics clipboard/magnifier toolbar icon in the stock launcher or Blizzy toolbar, as configured in ToolbarController. Confirm **Create raw ZIP** to start. It includes current LogConsoleEnhanced disk writers (not historical files), KSP.log, Player.log, Exception Detector ed.log, ModuleManager log directory and cache, game and LogConsoleEnhanced settings, installed mod inventory, loaded assembly identities, system information, and the complete current on-disk save directory. The ZIP goes to Logs/LogConsoleEnhanced/Exports. No advanced report filters are applied, and no advanced preset or watermark is changed. It uses the existing background job, per-file byte progress and Cancel export. Closing the dialog does not cancel the job; reopen the toolbar to see progress or result.

The save directory is captured from the loaded game on the main thread. No game is force-saved; unsaved changes are not included. Only that save's files and subdirectories (including empty folders) are copied, not sibling saves. Files are copied read-only up to the length at open; files may change during copying, so this is not an atomic backup. Missing/inaccessible files and skipped redirects are reported; a mid-copy read/write error cancels publication. If the game is not loaded, the save is omitted and reported. The ZIP is a raw package: it may contain private information. Review it before sharing; it is never automatically uploaded.

## Advanced Export

Open **Advanced Export...** beside the console tabs for the existing detailed interface. With diagnostic ZIP selected, turn off report redaction to enable the independent raw attachment toggles: KSP.log/Player.log, ModuleManager logs, ModuleManager cache, game/mod settings and complete current save. Raw attachments are blocked when report redaction is enabled. Selected raw attachments require confirmation; other report/ZIP export functionality and archive-specific redaction are unchanged. Old presets migrate their combined raw/config choices to the corresponding MM options; current save is initially off.

Open **Advanced Export...** beside the three tabs. The separate window opens on the active source and follows the console background setting and color. Drag from any unused area, including during background export progress. Change options, refresh the preview, choose a filename without an extension, then click Export. The preview shows at most eight sample rows; the export contains the complete selected snapshot. Privacy mode hides preview text. Refresh to capture newer data. Exporting does not clear logs, change filters, save notes or resume a paused console.

## Sources and selection

* Log Console: filtered (all matching pages), all retained, current page, selected rows, recent rows, inclusive local time range or Since last export. Raw, Collapsed and Smart modes and paused snapshots are respected. Recent selection precedes severity filtering; time ranges match overlapping aggregate intervals, not reconstructed individual occurrences.
* Exception Detector: distinct tracked issues, full details or summary without stacks, minimum occurrences, frequency/source/severity sorting. Source sorting groups adjacent origins. Enable rolling exception rate and/or detection rules and settings to add labeled metadata records to any format. These records are independent of issue count, severity, sort and summary filters. Issue timestamps are unavailable.
* Notes2Log: saved plus changed draft, saved only, selected saved, or current editor. Unchanged saved notes are not duplicated as drafts. Notes are unaffected by severity toggles.

Select severity independently (INFO, WARNING, ERROR, EXCEPTION, ASSERT, Other) and fields: severity, times, origin, title, message, stack, count, ID, draft status, Assemblies and Kind. Assembly names come from actual managed stack frames, not guesses from textual stack traces; absent metadata is empty. Kind distinguishes normal records, note annotations, statistics and rule records. Missing metadata is not invented.

### Multiple rows and incremental exports

Ctrl-click (Command-click on macOS) a console row to mark or unmark it without expanding it. Marked rows show [*] and remain marked across pages and filter changes. Select Selected rows in Export Data; if no marks are present, the ordinarily expanded row is used. Marks apply to the current log mode, are session-local, and are cleared when changing modes or clearing logs. Retention can remove marked rows; only retained rows are exported. Use Clear marks to reset them all.

Since last export selects retained rows whose latest occurrence is at or after the last successfully exported primary console snapshot's latest log timestamp (UTC). No previous watermark means all retained rows. A boundary timestamp is deliberately inclusive to avoid losing rows that share the same timestamp; some overlap is possible. A filtered or partial export advances the watermark only to its latest exported row, so use All retained plus all severities for comprehensive incremental collection. Aggregated counts remain lifetime counts for the retained row, not deltas. Failed, cancelled, empty and non-console exports do not advance the watermark. It is stored with export presets.

### Notes as annotations

Enable Include saved notes and changed draft as annotations on Log Console. Notes are included after selection/severity filtering, ordered with log rows by last occurrence; notes saved from this version onward use their last save time (UTC). Legacy notes and unsaved drafts have unknown timestamps and appear at the end. Notes are labeled with Kind=note, retain title/body/draft state, and do not advance the log watermark or modify saved notes.

## Formats and destination

LOG (compact), TXT (labeled), CSV and TSV (quoted UTF-8 with BOM), JSON (typed array), HTML (self-contained escaped report with optional severity colors), Markdown (literal indented text). Spreadsheet exports preserve raw values; import as text to avoid formula evaluation. Output is under `Logs/LogConsoleEnhanced/Exports/` in the KSP installation. Existing files are never overwritten; choose a new name. Temporary files are published only after successful writing.

## Diagnostic packages

ZIP files use uncompressed STORE entries (including ZIP64 for large archives), with standard CRC-32 checksums. They require no additional runtime compression assembly and may be larger than earlier versions.

Enable diagnostic ZIP to package the selected report, optionally other sources, system information, installed mod inventory and loaded assemblies, raw logs or configuration. Other sources use their available captured records rather than the primary source's scope; severity and fields still apply. Saved notes are included without drafts when added as an extra source. ExportSummary.txt lists reports and missing attachments. Independently selected raw attachments include KSP.log, Player.log (most recently modified existing KSP-specific candidate: KSP root, Windows LocalLow, Linux XDG/config unity3d, or macOS Library/Logs), Logs/ModuleManager/ModuleManager.log, ModuleManager.ConfigCache and settings.cfg when present and explicitly enabled. When system information is selected, InstalledMods.txt lists GameData top-level folders (including content-only mods), recursively discovered AVC version manifests with declared versions, and DLL paths/assembly identities (including unloaded DLLs). It is a filesystem inventory, not a package-manager database; versionless mods cannot be assigned a version, malformed manifests are labeled unavailable, and redirected directories are skipped.

### Archive handling

Enable **Create diagnostic ZIP package**, then click **Select Archives...** to open a separate window listing disk logs under Logs/LogConsoleEnhanced/logs. All archive-specific controls are in this window. Drag unused areas or middle-drag over controls, use the /// grip to resize, and scroll through the files. The fixed **Done** button closes the selector without discarding choices. Closing Export Data, disabling ZIP or starting an export also closes the selector. Choose one mode:

| Mode | Result |
| --- | --- |
| Exclude archives | List stays visible, file selection is disabled, and no archives are attached. Marks are preserved. |
| Include raw archives | Selected current and closed files are copied verbatim under `Attachments/Logs/LogConsoleEnhanced/logs/`. Unavailable when report redaction is enabled. |
| Include redacted archives | Selected current and closed UTF-8 files are streamed through the same best-effort path redactor as reports under `Attachments/Redacted/Logs/LogConsoleEnhanced/logs/`. Available with report redaction on or off. |

**Select current archives** (the default) selects active INFO/WARNING/ERROR writers in the dedicated folder. Select all archives includes current and historical logs; individual marks or Clear archive selection override the default. Refresh archives is available in every mode; it reconciles manual marks and follows active writers in current mode. No older files are automatically substituted if no current files exist there. The archive list and marks remain visible when excluded, and are restored for editing in either inclusion mode. Existing presets default to the previous behavior: raw preference when report redaction is off, effective Exclude when it is on. Choosing Include redacted archives is explicit; choosing Exclude explicitly keeps archives excluded even if report redaction is turned off. Presets remember the archive mode, not individual file marks. Raw archive mode is suppressed while report redaction is on and restored when it is turned off unless you select another mode.

Original log files are never changed. Active writers are flushed before either inclusion mode and logs are read only to the length observed when opened, while logging continues. Selection is independent of the raw KSP.log toggle; other files and redirected paths are excluded. Missing files are reported. Redaction scans complete lines across 64 KiB input chunks, preserves line endings and unaffected text, and replaces known KSP/home paths and common absolute path patterns with [PATH]. Files must be valid UTF-8 text (optional BOM accepted; output UTF-8 without BOM), with no NUL characters and at most 1,048,576 characters in any one line. Unsupported encoding, excessive line length, truncation, read/write or redaction errors abort the temporary ZIP rather than falling back to raw content. ExportSummary.txt records the mode and, for redacted files, input-byte counts, lines processed, changed lines and replacements, with totals. Filenames and other metadata are not anonymized. Archive files may duplicate lines across severities; no report filters or field/severity options are applied to them. Review contents before sharing.


## Presets

Expand Export presets. Built-ins: Quick Debug, Bug Report, Developer Analysis, GitHub Issue, Full Diagnostics. Apply loads a preset; Save new captures current options; Duplicate copies; Rename preserves options; Update replaces them; Delete requires confirmation. Built-ins are read-only. Last used restores the last successful export. On reopening, settings are restored but the active tab determines the source. Filenames are generated anew; saved time ranges are absolute. Storage: `GameData/LogConsoleEnhanced/PluginData/export-presets.cfg`. Raw attachments are opt-in even for Full Diagnostics; archive mode is remembered, while file marks are window-local.

## Background jobs and privacy

Snapshot capture runs on the main thread; writing runs in the background. Only one job runs at a time. Progress reports record counts, attachment filenames and bytes copied versus initial file size for each attachment (64 KiB chunks). This is input-byte progress, not compressed ZIP size. Cancel is cooperative between records and attachment chunks and before publishing. Closing the window does not cancel; destroying the console requests cancellation. Failed or cancelled jobs normally remove temporary files. Cancellation after publication cannot undo a completed export.

Best-effort path redaction is enabled by default and persisted in presets. It replaces known KSP/home paths and common absolute path patterns in report text without changing original records. It may remove surrounding text and does not guarantee anonymity. Raw log/config/save attachments are excluded when report redaction is enabled; explicitly selected redacted archives may still be included. System metadata is not redacted. Review every file before sharing.

## Remaining limitations

Snapshot capture can briefly pause the interface. Assembly metadata is unavailable for text-only traces. Current and closed archives are raw or best-effort redacted ZIP attachments, not parsed records. The mod inventory cannot infer versions absent from metadata, and platform Player.log discovery is best-effort and may select a log from another KSP installation sharing the same Unity directory. See [regression checklist](../Tests/EXPORT_REGRESSION.md) for verification steps.

## Windows Explorer

The centered **Export** button writes the selected output. On Windows only, enable **Open export folder after export** to open the actual output directory in Explorer on success. This opt-in preference is saved independently of presets; cancellation and failures do not launch Explorer. Failure to open Explorer does not invalidate a completed export.

The bottom **Export preview** panel is bordered and independently scrollable. Left-drag the title or unused space to move Export Data; middle-drag over controls or the preview.

### Export Data resizing

Drag the horizontal bar between the upper export options and lower Export preview to redistribute their heights. Drag up to enlarge the preview or down to enlarge the options; the outer window size and fixed footer do not change. Both panes remain scrollable and have a minimum height. Drag the bottom-right `///` grip vertically to resize only the preview, leaving the currently chosen options height fixed. The splitter is hidden while exporting. Refresh preview, centered Export and Close (Cancel export and Close while writing) remain accessible outside the scroll areas. The split resets to the initial layout when a new Export Data session opens.

Include fields uses four aligned columns; all eleven field toggles remain independently selectable.

Opening Advanced Export from Input Locks, Flight Info, Version Info or Delta V Info selects the original Log Console export source. These diagnostic tabs do not add new export record types.
