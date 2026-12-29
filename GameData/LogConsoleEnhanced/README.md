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
For settings.cfg specifically, copy it to GameData/LogConsoleEnhanced/PluginData/settings.cfg. Other configuration paths are unchanged.
No automatic deletion or migration is performed.


## Data export
Open **Export Data...** beside the three tabs. Version 0.0.1.1 implements the shared setup and preview only; no files are written.


## Diagnostic exports (0.0.2.16)

Install ToolbarController and ClickThroughBlocker. The Diagnostics toolbar button opens Simple Diagnostic Export, which requires raw-data confirmation and copies the current on-disk save (if loaded) and diagnostic logs, settings and inventory into a local ZIP. The console Advanced Export button keeps configurable export options, including independent ModuleManager logs/cache and current save. Review raw packages before sharing.


## Additional diagnostic tabs (0.0.2.17)
Input Locks lists current locks and can clear them after confirmation. Flight Info shows live active-vessel telemetry including ground slope on EVA. Version Info lists loaded GameData DLLs. Delta V Info reads KSP's existing flight/editor stock stage results, with optional vacuum, stage, part, engine, propellant and logging detail. See DIAGNOSTIC_TABS.md in the source archive for the full guide.
