# Export Data — user guide (0.0.2.3)

Open **Export Data...** beside the three tabs. The separate window opens on the active source and follows the console background setting and color. Drag from any unused area, including during background export progress. Change options, refresh the preview, choose a filename without an extension, then click Export. The preview shows at most eight sample rows; the export contains the complete selected snapshot. Privacy mode hides preview text. Refresh to capture newer data. Exporting does not clear logs, change filters, save notes or resume a paused console.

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

Enable diagnostic ZIP to package the selected report, optionally other sources, system information, installed mod inventory and loaded assemblies, raw logs or configuration. Other sources use their available captured records rather than the primary source's scope; severity and fields still apply. Saved notes are included without drafts when added as an extra source. ExportSummary.txt lists reports and missing attachments. Raw attachments include KSP.log, Player.log (most recently modified existing KSP-specific candidate: KSP root, Windows LocalLow, Linux XDG/config unity3d, or macOS Library/Logs), Logs/ModuleManager/ModuleManager.log, ModuleManager.ConfigCache and settings.cfg when present and explicitly enabled. When system information is selected, InstalledMods.txt lists GameData top-level folders (including content-only mods), recursively discovered AVC version manifests with declared versions, and DLL paths/assembly identities (including unloaded DLLs). It is a filesystem inventory, not a package-manager database; versionless mods cannot be assigned a version, malformed manifests are labeled unavailable, and redirected directories are skipped.

For archived disk logs, enable ZIP and turn off privacy redaction. In the options scroll area, use Refresh archives and mark individual closed files under GameData/KSPDev/logs. The selection is independent of the raw KSP.log toggle; active writers, redirects and unrelated files are excluded. Selected archives are included verbatim under Attachments, not parsed into structured records. Missing files are reported. Selections are session/window-local, never automatically restored by a preset. Archive files may contain private text and duplicate lines across severity-specific files; review before sharing.

## Presets

Expand Export presets. Built-ins: Quick Debug, Bug Report, Developer Analysis, GitHub Issue, Full Diagnostics. Apply loads a preset; Save new captures current options; Duplicate copies; Rename preserves options; Update replaces them; Delete requires confirmation. Built-ins are read-only. Last used restores the last successful export. On reopening, settings are restored but the active tab determines the source. Filenames are generated anew; saved time ranges are absolute. Storage: `GameData/LogConsoleEnhanced/PluginData/export-presets.cfg`. Raw attachments are opt-in even for Full Diagnostics.

## Background jobs and privacy

Snapshot capture runs on the main thread; writing runs in the background. Only one job runs at a time. Progress reports record counts, attachment filenames and bytes copied versus initial file size for each attachment (64 KiB chunks). This is input-byte progress, not compressed ZIP size. Cancel is cooperative between records and attachment chunks and before publishing. Closing the window does not cancel; destroying the console requests cancellation. Failed or cancelled jobs normally remove temporary files. Cancellation after publication cannot undo a completed export.

Best-effort path redaction is enabled by default and persisted in presets. It replaces known KSP/home paths and common absolute path patterns in report text without changing original records. It may remove surrounding text and does not guarantee anonymity. Raw log/config attachments are excluded when redaction is enabled; system metadata is not redacted. Review every file before sharing.

## Remaining limitations

Snapshot capture can briefly pause the interface. Assembly metadata is unavailable for text-only traces. Closed archives are raw ZIP attachments, not parsed records. The mod inventory cannot infer versions absent from metadata, and platform Player.log discovery is best-effort and may select a log from another KSP installation sharing the same Unity directory. See [regression checklist](../Tests/EXPORT_REGRESSION.md) for verification steps.
