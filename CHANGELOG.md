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
