# LogConsoleEnhanced

`LogConsoleEnhanced` is an advanced console for in-game logging system. Supports persistence, filtering,
records grouping, and many more. See [here](http://imgur.com/a/rwAyt) how it may look.

Original upstream documentation: [Wiki](https://github.com/ihsoft/KSPDev%5FLogConsole/wiki).

Read discussions, ask questions and suggest features on
[forum](http://forum.kerbalspaceprogram.com/index.php?/topic/150786-12-kspdev-logconsole-utils).

## Upgrading from the previous mod

The new install folder is `GameData/KSPDev/LogConsoleEnhanced` and the
binary is `LogConsoleEnhanced.dll`. Before upgrading, close KSP and back up
your old installation. Copy the contents of the former
`GameData/KSPDev/LogConsole/Plugins/PluginData` directory to the new
`Plugins/PluginData` directory, including your settings, session, notes and
exception-detector configuration files. Remove the old mod directory and
any old version metadata after verifying the backup; do not run both DLLs
at once. Leave the shared KSPDev utilities and legacy `GameData/KSPDev/logs` intact.
New persistent logs default to `Logs/LogConsoleEnhanced/logs/` and Exception Detector
writes `Logs/LogConsoleEnhanced/ExceptionDetector/ed.log`, relative to the game root.
Existing settings using the old default are upgraded on startup; custom paths
and historical log files are preserved. Archive cleanup and export selection
operate on the new default directory.
For settings.cfg specifically, copy it to GameData/LogConsoleEnhanced/PluginData/settings.cfg.
As of 0.0.2.1, session.cfg also belongs in that PluginData directory. On startup the mod copies
the former KSPDev/LogConsoleEnhanced/Plugins/PluginData/session.cfg if the new file does not exist;
the original remains intact. Notes and detector paths are unchanged. No automatic deletion is performed.


## Diagnostic tabs
Use the four diagnostic tabs to inspect input locks, live flight information, loaded DLL versions, or the stock delta-v simulation. See [Diagnostic tabs](DIAGNOSTIC_TABS.md) for the controls, units, scene requirements and the distinction between available propellant and total vessel supplies.

## Data export
Install ToolbarController and ClickThroughBlocker. Click the Diagnostics toolbar icon for Simple export (raw diagnostic ZIP with current logs, system inventory, settings and current save after confirmation). Open **Advanced Export...** beside the original source tabs for configurable exports. Export LOG, TXT, CSV, TSV, JSON, HTML, Markdown or diagnostic ZIP packages with multi-row and incremental selection, note annotations, assembly metadata, exception statistics/rules, separate Select Archives window with exclude/raw/redacted modes, streaming archive path redaction and statistics, installed-mod inventory, platform Player.log discovery, presets, background record/byte progress, cancellation and best-effort privacy controls. See the [Export Data guide](EXPORT_DATA.md).

## Startup compatibility
Diagnostic ZIPs use a dependency-free STORE writer (no compression assembly is needed at runtime). ZIP files may be larger than earlier versions. If upgrading after a startup crash, rebuild and replace the old DLL; do not copy framework compression DLLs into GameData.

See the [complete user manual](USER_MANUAL.md) for installation, settings, all seven tabs and exports.
