# Console settings (0.0.0.4)

## Console window

- The first opening (without saved dimensions) is centered at half the current
  screen width and half the height. Drag any unused area of the window freely, including past
  the screen edges. All four windows support whole-window dragging; middle-drag even over controls, while left-drag leaves interactive controls in charge. Buttons,
  log-row selection, text editors, scrollbars and the resize grip retain their normal interactions. Drag the bottom-right /// grip to resize; the grip tracks
  the screen-space pointer independently of log scrolling and title dragging.
  Release inside or outside the window to finish. The existing snap buttons
  still position the console at full height, top third or bottom third.
- Resizing has a minimum of 650×280 pixels, reduced if half the screen is
  smaller; there is no upper screen-edge constraint. The saved position and
  dimensions remain unrestricted and are restored on reopening or restarting.
  Recover an off-screen console with Shift + the configured console toggle
  key (default Shift+BackQuote), or Settings → General → Reset console window
  size and position. Both reset to centered half-screen dimensions.
- ClickThroughBlocker is required and protects the console, settings and
  silence-rule windows from clicks passing through to the game underneath.
- Collapsed message rows are always single-line. Explicit line breaks appear as
  a visible return marker; expanding a record displays its original line breaks
  and stack trace without automatic word wrapping. The horizontal scrollbar
  exposes the remainder of long rows.
- The committed Quick Filter highlights case-insensitive matches with a
  configurable background color. Literal log text is drawn as plain text, not
  rich-text markup. If only a stack frame or assembly matched, a matching
  context is appended to the row so the result is still understandable.
- Use Settings → Appearance → Solid console background to replace the
  default translucent background in both Log Console and Export Data. It is enabled by default, with RGB 0.3 and alpha 100%. The configured color and alpha apply to both windows when enabled.

## Settings window

Click **Settings** on the console toolbar. Each page edits a draft. **Apply**
validates all pages, updates the live fields and saves the relevant groups to
GameData/LogConsoleEnhanced/PluginData/settings.cfg. **Revert unsaved**
reloads the current applied values, and **Close / Cancel** discards unapplied
draft changes. The reset-window button acts immediately.

| Page | Settings | When applied |
|---|---|---|
| General | Console hotkey (Unity KeyCode name), enable interception | Hotkey immediately; interception on restart |
| Appearance | INFO/WARNING/ERROR/EXCEPTION colors, solid background toggle/color/alpha, filter highlight color | Immediately |
| Retention | Max records per severity and raw buffer size for each mode; inherited disk buffer and max-record setting | Immediately; the disk max-record field is unused by the disk writer |
| Disk logging | Enable, path, filename prefix, timestamp format, INFO/WARNING/ERROR outputs, cleanup file/size/age limits | Restart |

The default disk path is `Logs/LogConsoleEnhanced/logs` relative to the game root. The historical default is upgraded on startup, but custom paths and existing files are preserved. Archive cleanup and the archive picker use the new default folder.
| Source overrides | Exact and prefix stack-frame source overrides, one entry per line | New captured logs |
| Silence rules | Opens the existing protected rule manager (add, edit, remove, bypass and statistics) | Immediately; rule edits save independently of Settings Apply/Cancel |

RGBA values are comma-separated decimals between 0 and 1; use a decimal point.
The Background alpha slider updates the RGBA alpha component (0–100%); preview is visible while Appearance is open, and Apply saves it. Settings stays opaque. The
highlight text is light or dark depending on the highlight color. Limits must
be non-negative integers, with buffers at least 1; cleanup limits accept -1
(or 0) to disable. Age accepts fractional hours and is limited to 100 years.
Filename prefixes and timestamp output must form valid filename components.

Reducing a retention limit evicts excess records immediately in live in-memory
aggregators. A manually paused snapshot is unchanged until resumed. Changes to
disk file settings do not restart open writers or trigger cleanup while playing;
restart KSP to apply them. The built-in ModuleManager override cannot be
disabled, and the existing retention migration marker is maintained internally.
Source override modifications affect new attribution; already captured records
keep their original source. If saving a configuration group fails, the editor
reports the affected group(s); individual groups that saved successfully remain
saved, and changes applied in memory remain active.

The settings editor operates on the program's persistent configuration fields,
not an arbitrary text editor for unknown nodes in settings.cfg. Existing session
settings (severity, modes and Quick Filter) continue to use their own controls.

Appearance → Highlight filter matches (default enabled) controls visual highlighting only. Apply saves `UI/highlightFilterMatches` in settings.cfg; filtering and search context are unchanged.

The Settings window is always opaque, using the configured solid background color even when the main console is translucent. The Log Console Highlight checkbox temporarily overrides the saved default for the current game session; changing the default in Settings clears the override.

Retention → Maximum displayed rows (`UI/maximumDisplayedRows`) controls rows per page (default 500, valid 1–100000). Apply resets pagination to the latest page without changing retained records.

## Session data (0.0.2.1)
Window dimensions, filter state, mode and severity toggles persist in GameData/LogConsoleEnhanced/PluginData/session.cfg. If it is absent, the old GameData/KSPDev/LogConsoleEnhanced/Plugins/PluginData/session.cfg is copied, without removing or overwriting either saved file. Notes and detector rules remain at their existing paths.
