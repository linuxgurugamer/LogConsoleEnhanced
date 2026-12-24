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
| Archive picker | Enable ZIP and disable redaction, select closed files, refresh, export and inspect bytes. Active files excluded. Toggle redaction and verify no raw attachment is included. |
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
- Enable solid background and select a distinct color; both the console and Export Data should use that color with alpha forced to 1. Settings remains opaque and uses the configured color.
- Change the setting with Export Data already open, and repeat while an export is running. Confirm drag, cancel and close still work; the GUI colors must be restored after drawing.

## Verification status for 0.0.2.3

Structural checks run in the packaging environment. The .NET SDK and KSP runtime are unavailable there; C# regression execution, actual mod compilation and in-game acceptance remain pending. Do not interpret a successful ZIP integrity check as a successful build.
