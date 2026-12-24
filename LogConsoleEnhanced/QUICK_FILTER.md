# Quick Filter

The Quick Filter is a case-insensitive substring search of the log's detected
source and message. The filter is applied only to captured records whose log
levels are enabled. For ordinary mod messages, enable INFO if it is off.

- Click the filter to edit it; press Enter (including keypad Enter) or click
  outside the field to apply the trimmed text. Escape discards the edit.
- **Clear filter** resets the search without removing records or changing enabled
  severity levels. **Clear logs** is the existing destructive log-list operation.
- **Stack trace** includes the stored stack-trace text in the search.
- **Assemblies** includes the simple assembly names of all captured managed
  stack frames. Names are obtained from reflection, not guessed from namespaces.
  Unity exceptions can provide only text, without managed frame metadata; use
  Stack trace for those records.
- Both optional searches default to off. All enabled fields use OR matching.
  Committed filter text and the two options are persisted as session settings.
- While editing, capture continues but the visible view is paused. The existing
  manual pause state is restored when editing finishes.
- Filtered results are cached at safe GUI layout boundaries and refreshed when
  the aggregator revision, mode, pause state, filter, severity, silence settings
  or resolved stack trace changes. Assembly names are cached per log on demand.

See [Managing silence rules](SILENCE_RULES.md) for the wrapper migration, silence
manager, diagnostics, bypass, retention and page navigation. The .NET Framework
4.8 target remains unchanged.

See [Tests](../Tests/README.md) for automated regression checks and an in-game
verification checklist.

## Saved filters
Enter a quick filter and select Save filter to store and activate it. Open Saved to toggle or remove individual entries. The quick filter and enabled saved filters use OR matching; all matching terms are highlighted. Clear filter disables all filters without deleting saved entries. Saved entries and activation are persisted in GameData/LogConsoleEnhanced/PluginData/session.cfg. Clicking an exception disables saved filters temporarily (without deleting them), sets the issue filter and switches to Log Console.

Highlighting can be disabled in Settings → Appearance without disabling any filters.

The Highlight checkbox in the Log Console toolbar toggles highlighting temporarily without changing the saved Appearance default or the matching results.
