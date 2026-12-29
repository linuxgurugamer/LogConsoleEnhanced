# Quick Filter regression tests

Run the dependency-free console test project using the .NET 8 SDK:

```powershell
dotnet run --project Tests/LogConsoleEnhanced.QuickFilter.Tests.csproj
```

These checks compile the actual search helper, log interceptor, record and in-memory
aggregation code, using small substitutes for Unity and KSP configuration services.
They test substring matching, case, whitespace, empty queries, optional search
fields, missing metadata, lazy assembly-name caching, buffer auto-flush revision
tracking, silence invalidation, clearing and paused snapshots.

The following in-game checks still require KSP and the compiled mod:

1. Enable INFO and produce a PartSculptor log. Enter `PartSculptor` and press Enter.
   Confirm a message containing this name is shown even with a different source.
2. Enter `  partsCULPTOR  ` and click outside the input; the normalized value should
   be applied. Verify keypad Enter also accepts.
3. Edit an active filter and press Escape. The prior filter should still be active.
4. Click Clear filter; all records of enabled levels should return without deleting logs.
5. Toggle Stack trace and Assemblies individually with an appropriate query; verify
   only the enabled optional fields participate.
6. With PAUSED enabled manually, edit/accept/cancel/clear the filter. The console
   must remain paused. Repeat from the live state; updates should resume afterward.
7. Switch among Raw, Collapsed and Smart, toggle severity levels, clear logs,
   silence a source, resolve file names and emit new log messages. Check the visible
   list refreshes correctly and no IMGUI layout error occurs.
8. Generate enough records while the console is closed or paused to trigger an
   automatic flush. Reopen or resume the console and check that retained matching
   records appear. Restart KSP to verify filter and search options are restored.

## Permanent silence-rule regression coverage

The same test command also exercises built-in ModuleManager stack frame skipping,
legacy exact/prefix migration, idempotency, preservation of unrelated rules, empty
and duplicate rule rejection, protected rule rejection, atomic editing, removal,
incoming/silenced counters, rolling warning thresholds and expiration, bypass
capture/reapplication across all three modes, and one-time retention migration.
The tests simulate ModuleManager and Unity using stubs; the actual KSP GUI and
configuration persistence still need in-game verification.

Additional in-game checklist:

1. Start with the former broken settings.cfg containing
   `ModuleManager.UnityLogHandle.InterceptLogHandler.LogFormat` under ExactMatchFilter.
   Verify it moves to the override and INFO is captured. Restart and verify no
   duplicate migration entries. Check unrelated rules are still present.
2. Open Manage Silence Rules. Add an exact rule and a prefix rule, edit both
   pattern and matching type, remove one, close and reopen, restart KSP, and
   verify the file reflects the changes. Attempt a blank, duplicate and
   ModuleManager wrapper rule; the existing list should remain unchanged.
3. Generate messages from a known silenced source at each severity. Verify
   per-severity incoming/silenced totals and no triple counting in different
   modes. Generate 100 recent messages at 80% or greater suppression; verify
   the warning appears. Generate 500 retained messages and verify it clears.
4. Toggle bypass and regenerate the silenced messages. Verify newly generated
   entries appear, no existing discarded entries are promised, and disabling
   bypass re-applies rules. Verify manual PAUSED state is preserved and the
   disk INFO log still captures all messages.
5. Verify old maxLogRecords=300 config becomes 10000 once, while a custom
   limit remains intact. Change an upgraded setting back to 300 and restart
   to verify it stays 300. Check paging with more than 500 matches and test
   Quick Filter across records on different pages. Test close/open and mode
   changes with a page selected.

## UI and settings regression coverage (0.0.0.4)

The dependency-free test project now covers:
- Case-insensitive highlight spans, adjacent matches, empty queries and literal
  log text.
- Single-line normalization, matched stack/assembly context.
- Centered half-screen defaults, unrestricted persisted positions and dimensions,
  minimum sizes, and non-cumulative resize displacement.
- Numeric and RGBA parsing, filename/timestamp validation, override edits and
  mandatory ModuleManager protection.
- Immediate retention-limit changes including cache invalidation.

In-game checks (requires Unity/KSP and the built mod):

1. With no saved window bounds, open the console and verify its centered
   half-screen size. Drag the /// grip in all directions, including over the
   log scroll view and outside the window; release and resume, verifying
   resizing does not move the title bar. Try dragging unused space in the console off-screen,
   then Shift + toggle key to recover. Test focus loss during resizing,
   all snap buttons, saved negative positions, and close/reopen/restart.
   Change resolution and verify no forced position clamping occurs.
   With ClickThroughBlocker installed, click controls in all three windows
   over editor parts and flight controls; verify the underlying game is not
   activated. Check a misplaced DLL installation at the main menu.
   Build with T4 available and unavailable, verifying the generated version
   attributes and all five LogConsoleEnhanced.version files agree.
2. Log very long lines, markup-like text, and messages with explicit newlines.
   Confirm collapsed rows have one line, horizontal scrolling reaches the end,
   and expanded stack traces preserve their lines. Click a long row while
   horizontally scrolled and verify expansion works.
3. Enter a mixed-case Quick Filter that occurs multiple times in a message.
   Verify visible matches highlight everywhere, and stack-only/assembly-only
   results have matched context. Verify no highlights when the filter clears.
4. In Settings → Appearance enable solid background and change the color and
   highlight color. Apply and verify it updates the console; restart and check
   persistence. Turn it off to restore the original skin. Check all severity
   colors and overlapping literal-markup-like messages.
5. Edit each Settings tab, cancel, reopen, and verify original values. Apply
   valid edits and restart; verify settings.cfg groups and disk settings.
   Enter invalid limits, colors, key names and filename formats; verify rejected
   values do not alter live settings. Test a read-only settings.cfg and check
   save-failure feedback.
6. Change a live retention limit while logs are buffered, then check each
   mode and pagination. Preserve manually paused snapshots until resumed.
   Verify the built-in wrapper override remains present after editing the
   override list. Open Manage Silence Rules from Settings and verify rule
   changes and bypass still work independently.

## Notes2Log / disk archive cleanup (0.0.0.4)

Regression tests cover note encoding (including multiline and punctuation),
editing and deleting by selected index, Save as New, and cleanup of temporary
fixture files while retaining open/current paths, unrelated entries and nested
directories. No actual KSP installation is used by these tests.

In KSP: switch between tabs with a committed and uncommitted filter; verify
capture, pagination, manual pause and notes drafts persist as expected. Load
legacy notes, save, edit, create a duplicate, delete, restart, and verify the
legacy source file remains unchanged. Test all note controls using the main console skin.
Write a multiline note and inspect the INFO log (clear filters as needed).
Use Clear disk logs with several expired logs and current writers, cancel
once, confirm once, verify archive removal and current writer continuity.
Check a locked archive and an unrelated file. Verify tab and cleanup controls
remain usable when resizing, and ClickThroughBlocker still protects the game.

## Tab integration (0.0.0.7)

Verify tab order: Log Console, Exception Detector, Notes2Log. Click a detector issue, then open Log Console and verify the Quick Filter matches the original message, including for paired loader issues. Verify clipboard contents remain intact, the filter cache refreshes, and Notes2Log loads on first entry into the third tab.

## Multiple filters
Save two different filters, toggle each, confirm OR results and highlighting, restart and confirm persistence. Click an exception and verify Log Console opens with only the issue filter active. Confirm the saved entries remain available.

## 0.0.0.8 manual regression checks

- Notes2Log: enter a short and long title; label stays left and text starts at the left of the expanding field.
- Activate two saved filters, disable Highlight filter matches in Settings → Appearance and Apply. Verify identical results and context with no colored match overlays, including expanded rows. Re-enable and verify highlighting returns. Restart KSP and verify the setting persists. Cancel an unapplied change and verify it has no effect.

## 0.0.0.9 manual regression checks

- Disable the main console solid background and open Settings: Settings must remain opaque. Open Export Data: it must match the translucent console. Enable solid background and change its color; verify the main console, Export Data (including the progress view) and Settings use the configured color. Disable solid background again and verify only Settings stays opaque.
- With a matching filter, toggle Highlight in the console: matches remain visible, but highlighting changes immediately. Verify the saved default is unchanged after closing and reopening the console and after restarting KSP.
- Change the saved highlighting default in Settings and Apply: the temporary override is cleared. Verify unrelated settings changes preserve the override.

## 0.0.0.10 manual regression checks

- Set Maximum displayed rows to 10, Apply, verify at most 10 records per page and navigate all matches.
- Verify 0, negative, nonnumeric and values above 100000 are rejected; 1 is accepted.
- Change the limit on a later page; verify the latest page is selected. Restart and verify persistence.
- Verify changing the limit does not evict records or alter severity counts.

## Renamed project consistency

Run `python Tests/verify_rename.py` to check the assembly and namespace,
solution and project paths, package configuration, all five version files,
installation folder, and absence of the old assembly identifier.
A clean in-game launch should show LogConsoleEnhanced in the window title
and startup log; verify the new settings path and the existing log directory.

## Phase 1 export regression checks (0.0.1.1)

The console regression project now uses the rebased LogConsoleEnhanced
source directory. It includes the shared export models and capture adapters.
See [Export Data](../LogConsoleEnhanced/EXPORT_DATA.md) for automated and
in-game test instructions. The export framework now includes all seven writers, diagnostic packages and privacy controls. See [the final regression checklist](EXPORT_REGRESSION.md).

## Archived log export privacy (0.0.2.13)

The desktop regression project also runs TestArchiveRedaction: mode policy and
raw privacy gating, UTF-8 and line-ending preservation, path and character
boundaries across 64 KiB reads, byte limits, active/closed files, ZIP contents,
statistics, exact raw bytes, untouched originals, invalid encoding and
cancellation cleanup. The structural checks run without .NET:

```sh
python Tests/verify_archive_redaction_visibility.py
```

See EXPORT_REGRESSION.md for the in-game archive mode, presets and progress
checklist.

## Archive selector window (0.0.2.14)

Run `python Tests/verify_archive_window.py` to verify the separate UI, lifecycle, drag/resize, footer and project wiring. The in-game checklist is in EXPORT_REGRESSION.md.

## Export pane splitter (0.0.2.15)

Run `python Tests/verify_export_splitter.py` for the source-level splitter geometry, input ownership and lifecycle checks. The desktop regression project also covers geometry bounds and non-cumulative displacement; see EXPORT_REGRESSION.md for in-game acceptance.

## Simple diagnostics (0.0.2.16)

Run `python Tests/verify_simple_diagnostics.py` and desktop TestSimpleDiagnostics for toolbar wiring, icon dimensions, independent extras, save tree, privacy gating, missing files and cancellation. Runtime checklist: EXPORT_REGRESSION.md.

## Diagnostic tabs (0.0.2.17)

Run `python Tests/verify_diagnostic_tabs.py` from the source root to check tab wiring, export routing, stock API usage, all-off defaults, deferred toggles, stage presentation, version metadata and dependency preservation. The standalone C# suite now links DiagnosticTabModel and DeltaVTabSnapshot with minimal stock-API test doubles. TestDiagnosticTabs verifies stage sorting/selection, per-vessel versus per-stage part membership, stock ASL/vacuum values, per-stage engine/propellant data, safe missing-data handling, detached snapshots, DLL path boundaries and physics-time ratio.

Manual in-game checks: confirm all seven tabs fit and work at default/expanded sizes; verify locks from two mods and clear/cancel behavior; check Flight Info landed, airborne, in orbit, on rails and EVA on a slope; compare Version Info with the game's assembly loader; compare Delta V Info with the stock staging panel in the editor and flight using a multistage craft with crossfeed and multiple engines. Exercise all five toggles and verify verbose output stops when disabled or leaving the tab. Verify Advanced Export opens with an existing source from each tab and both export workflows still work. Actual KSP and .NET builds are not available in the packaging environment.
