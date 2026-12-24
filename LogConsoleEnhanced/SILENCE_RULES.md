# Managing silence rules

## Source attribution and automatic migration

ModuleManager's `ModuleManager.UnityLogHandle.InterceptLogHandler.*` logging wrapper
is skipped automatically when identifying the actual source. This protection is
built in even if the override is absent from settings.cfg. Configured source
overrides are also respected. They are separate from silence rules.

At startup, wrapper-specific entries under LogFilter's ExactMatchFilter or
PrefixMatchFilter are removed from silence rules and moved to the corresponding
LogInterceptor overrides. The built-in prefix override is installed and saved.
This migration is idempotent. Unrelated rules, including ModuleManager patch-loader
rules and general namespace prefixes, are preserved. Invalid blank rules are
removed. A broad rule can still silence real sources in its namespace but will
not silence a protected wrapper itself.

## Manage Silence Rules

Open the window using the button on the console toolbar.

- The list includes both exact and prefix rules. Select **Edit**, change the
  pattern and/or Prefix checkbox, then **Save**; Cancel leaves the rule unchanged.
- For an additional rule, enter its source/prefix and click **Add**. **Remove**
  deletes the indicated rule immediately. Changes are saved to settings.cfg.
- Match rules are case-sensitive, as before. Quick Filter remains a separate,
  case-insensitive search across retained logs and optional metadata.
- Empty rules, duplicate rules, and protected logging-wrapper rules cannot be
  added or saved. Invalid edits leave the existing rule intact. The expanded
  log row also disables protected source/prefix silence buttons.
- Rule changes re-evaluate all retained UI modes and the paused snapshot.
  Messages previously discarded are not restored; remove the rule or enable
  bypass before generating new messages, or consult the persistent disk log.

## Diagnostics and bypass

The console toolbar lists session silenced counts broken down by INFO, WARNING,
ERROR and EXCEPTION. The manager shows silenced/incoming for each severity.
Assertions and other nonstandard severities are classified as INFO. A message
is counted once before it is passed to the aggregators; grouping, Quick Filter,
severity visibility, log retention, clearing, and switching modes do not change
these counters. The counters reflect incoming rule decisions, not subsequent
purges of existing records. Reset counters clears the diagnostic totals and
recent sample without deleting logs or rules.

A banner warns if at least 80% of the last up to 500 messages were silenced,
provided at least 100 messages have arrived. The same threshold and sample
minimum apply per severity, so INFO-only suppression can also trigger the banner.
Rule changes and bypass changes reset the recent sample (not session totals).
Warnings are GUI-only to avoid recursive logging.

**Bypass silence rules** temporarily ignores silence rules when accepting new
messages and does not change settings.cfg. It is off after restarting KSP.
Turning it off re-applies currently configured rules to all UI modes and the
paused snapshot, removing any retained matching records. It does not recover
messages discarded before enabling bypass. If manually paused, resume the
console to see new messages. Quick Filter and severity toggles still apply.
The persistent disk logger never applies silence rules.

## Retention

The Raw, Collapsed and Smart modes now default to 10,000 retained records **per
severity**, rather than 300. Existing configurations with the old generated
default of 300 are upgraded once, using an individual
`retentionLimitMigrated = True` marker for each mode. Other configured values
remain unchanged. To change the limit thereafter, exit KSP and edit
`maxLogRecords` under PlainLogAggregator, CollapseLogAggregator and
SmartLogAggregator in settings.cfg. A deliberate value of 300 after the migration
is respected. The disk log file retention policies are not changed.

For responsiveness, the UI displays at most the configured Maximum displayed rows (default 500) per page when
a search returns more than that limit. Latest/Previous/Next navigate the full filtered
result set. The Quick Filter always searches all retained records, not just
the current page. New incoming logs can move page boundaries; pause for stable
navigation.
