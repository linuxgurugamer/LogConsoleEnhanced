# 0.0.2.19
* Combine all seven tabs into one compact row, keeping Advanced Export on the right. Preserve tab order, labels and window geometry.

# 0.0.2.18
* Reduce both tab rows to half their previous available width, wrapping long labels in narrow windows. Keep Advanced Export on the right and leave main window sizing unchanged.

# 0.0.2.17
* Add four diagnostic tabs: Input Locks (confirmed Clear), Flight Info (live position, altitudes, biome, UT/MET, measured physics-time ratio, reference frame and EVA ground slope), Version Info (loaded GameData DLL paths and versions), and Delta V Info.
* Read stock stage groups in flight and editor, with ASL/vacuum selection, whole-vessel or per-stage part lists, engine and stage-specific propellant details, and throttled opt-in logging. Preserve the existing three export sources when opening Advanced Export from a diagnostic tab.
* Keep the ToolbarController dependency correction and add diagnostic model/snapshot regression tests.

# 0.0.2.16
* Add Simple Diagnostic Export via a new ToolbarController diagnostics button and 32×32 icon. After explicit raw-data confirmation, package current log writers, KSP/Player/Exception Detector/MM logs, MM cache, game/mod settings, system/mod/assembly inventory and the current on-disk save folder.
* Retain Advanced Export with independent ModuleManager log/cache and current-save options, privacy gating and confirmation. Copy save trees read-only, preserve empty directories, report unavailable files, skip redirects and support cancellation and progress. Simple exports do not change Advanced presets or the watermark.

# 0.0.2.15
* Add a horizontal draggable splitter between Export Data options and preview. Reallocate height without moving the window or footer; clamp both panes to their minimum heights and retain the preview-only corner resize.

# 0.0.2.14
* Move archive handling modes, refresh, selection buttons and file list into a separate Select Archives window, opened from a single button in Export Data. The selector is scrollable, draggable and resizable, with a fixed Done footer; preserves marks and closes with the parent, ZIP disable or export start.

# 0.0.2.13
* Add Exclude archives, Include raw archives and Include redacted archives modes, remembered in presets. Raw archives remain unavailable with report privacy enabled; marks are preserved when excluded.
* Stream selected current and historical UTF-8 log files through the shared path redactor into separate redacted ZIP entries; preserve originals, line endings, bounded read, progress and cancellation. Report replacement statistics; abort on redaction failure without raw fallback.

# 0.0.2.12
* Keep archived disk logs visible for diagnostic ZIPs while redaction is enabled. Disable selection controls, preserve selected files and selection mode, and explain that raw archives are excluded. Refresh remains available. Export privacy checks are unchanged.

# 0.0.2.11
* Add Select current archives and default to the running INFO/WARNING/ERROR files in the dedicated log folder for unredacted diagnostic ZIPs. Current files are read-only bounded copies; redaction and cleanup protections are unchanged.

# 0.0.2.10
* Arrange Export Data Include fields toggles in four aligned, equal-width columns, preserving all field choices.

# 0.0.2.9
* Reserve a non-scrolling footer in Export Data for Refresh preview, Export and Close (Cancel export and Close during progress).
* Add a /// vertical resize grip. Keep the configuration pane fixed and scrollable; only the bordered preview gets the extra or reduced height.

# 0.0.2.8
* Fix Export Data dragging with explicit screen-space pointer tracking and preserve its position independently of Unity’s returned window rectangle.
* Frame the bottom list with an Export preview heading. Change the default background RGB to 0.3, 0.3, 0.3 (100% alpha).

# 0.0.2.7
* Lighten the default custom background to RGB 0.16, add a persistent 0–100% alpha slider and Appearance preview; keep Settings opaque.
* Preserve left-button whole-window dragging and add middle-button dragging over controls in all four windows.
* Center Export and add an opt-in Windows-only Explorer launch after successful export, remembered independently of presets.

# 0.0.2.6
* Enable solid backgrounds by default; move disk cleanup and Settings below Quick Filter. Add Stack trace and Assemblies tooltips and color silenced counts green, yellow, red and the configured exception color.

# 0.0.2.5
* Place INFO, WARNING, ERROR and EXCEPTION toggles to the right of PAUSED on the main toolbar; allow horizontal scrolling at narrow widths. Move Settings next to Clear disk logs.

# 0.0.2.4
* Move persistent log output to Logs/LogConsoleEnhanced/logs and Exception Detector output to Logs/LogConsoleEnhanced/ExceptionDetector/ed.log.
* Update settings, archive cleanup and diagnostic ZIP archive selection; migrate only the old default path and leave previous files and custom directories intact.

# 0.0.2.3
* Apply the existing solid-background toggle and background color to Export Data, including export progress. Keep Settings always opaque.

# 0.0.2.2
* Allow dragging from any unused area in the console, settings, silence-rule and export windows, including the export progress view. Preserve interactive controls and the console resize grip.

# 0.0.2.1
* Remove the runtime System.IO.Compression assembly dependency implicated in a KSP/Mono startup crash during another mod's reflection scan.
* Diagnostic ZIPs now use a streaming, dependency-free STORE writer with CRC-32, UTF-8 names and ZIP64 support. Preserve cancellation, raw attachment privacy controls and byte progress; archives may be larger.
* Move session.cfg to GameData/LogConsoleEnhanced/PluginData, copying the legacy file only if the new file is absent.
* Add independent ZIP reader, cancellation, ZIP64, session migration and structural regression checks.

# 0.0.2.0
* Mark multiple retained log rows; add persisted since-last-export selection.
* Choose closed archived disk logs for diagnostic ZIPs, respecting raw attachment privacy.
* Export actual stack-frame assembly names and record kinds in all seven formats.
* Export optional rolling exception rate and detection rules/settings.
* Combine saved notes/drafts with console rows as chronological annotations; persist note save times.
* Include installed GameData inventory, AVC versions and installed DLL identities in diagnostic metadata.
* Discover Player.log on Windows, Linux and macOS; show attachment byte progress.
* Expand export regression tests and documentation.

# 0.0.1.9
* Consolidate export documentation and add diagnostic ZIP and privacy regression coverage.

# 0.0.1.8
* Background export, cooperative cancellation, record progress and best-effort path redaction.

# 0.0.1.7
* Add built-in and editable export presets, persistent last-used settings and atomic preset storage.

# 0.0.1.6
* Add optional diagnostic ZIP packages with reports, system metadata and explicit raw attachment opt-ins.

# 0.0.1.5
* Add self-contained HTML and literal-text Markdown reports for all export sources.

# 0.0.1.4
* Add exception export detail, minimum count and sorting, and note-specific scopes.

# 0.0.1.3
* Add LOG, TXT, CSV, TSV and JSON export writers and Export action.
* Preserve selected fields and full text; prevent overwriting existing exports.

# 0.0.1.2
* Add export scopes, independent severity selection and field projection in preview.
* Add recent-row and inclusive local-time selection.

# 0.0.1.1
* Add Phase 1 of data export: shared, opaque ClickThroughBlocker Export Data window and immutable request/record/snapshot models.
* Preview filtered console history across pages, tracked exceptions, and saved notes plus changed drafts without exporting files or modifying records.
* Add format and filename planning, regression checks and documentation. Correct regression-project source links for the current layout.

# 0.0.1.0 (rename)
* Rename the mod, assembly, project, install paths and version metadata to LogConsoleEnhanced.
* Preserve the existing release version and log-console behavior.

# 2.1 (April 27th, 2020):
* [Change] Stop complaining about KSP minor version change.

# 2.0 (October 23rd, 2019):
* [Change] KSP 1.8 compatibility. __WARNING__ Mod versions of `v2.0` and higher are not compatible to KSP versions prior to `1.8`!

# 1.1 (April 23rd, 2019):
* [Enhancement] Show quick filter string in the dialog title.
* [Change] KSP 1.7 compatibility.

# 1.0 (December 24th, 2018):
* [Change] KSP 1.6 compatibility.

# 0.21 (October 16th, 2018):
* [Change] KSP 1.5 compatibility.

# 0.20 (July 9th, 2018):
* [Fix] Trully use the `KSPDev utils 0.37` library.
* [Change] Migrate into a dedicated HitHub repository.

# 0.19 (July 8th, 2018):
* [Change] Use KSPDev_Utils `KSPDev Utils v0.37`.

# 0.18 (June 25th, 2018):
* [Change] Use KSPDev_Utils `KSPDev Utils v0.35`.

# 0.17 (March 7th, 2018):
* [Change] KSP 1.4.0 compatibility.
* [Change] Use KSPDev_Utils `KSPDev Utils v0.31`.

# 0.16 (December 14th, 2017):
* [Change] Use KSPDev_Utils `KSPDev Utils v0.30`.

# 0.15 (July 15th, 2017):
* [Enhancement #14] Allow three fixed window size modes: top, bottom, or center.
* [Enhancement #15] Relocate the toolbar when the console goes out of the screen.
* [Enhancement #16] Add a quick filter ability.
* [Enhancement #17] Resolve assembly paths in the stack trace info.

# Original upstream v0.14.0 (May 25th, 2017):
* KSP 1.3 support.

# Original upstream v0.13.1 (February 6th, 2017):
* [Enhancement #6] Introduce a setting for logs retention.
* [Change] Stop storing log records in `LogInterceptor`. Aggregators do it when needed.

# Original upstream v0.13.0 (January 8th, 2017):
* [Change] Rename .settings files into .cfg, and move them into PluginData.
* [Change] Refine overrides and filters for KSP 1.2.
* [Change] Use KSPDev_Utils v0.20.0.

# Original upstream v0.12.0 (January 3rd, 2017):
* Initial CKAN version.
