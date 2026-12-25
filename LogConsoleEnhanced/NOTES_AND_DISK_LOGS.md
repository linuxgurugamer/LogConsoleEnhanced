# Notes2Log and disk log cleanup (0.0.0.4)

Open the console as before. The tabs at the top are **Log Console**, **Exception Detector**, and
**Notes2Log**. Switching tabs preserves the current filter, page, pause state,
and unsaved note draft. Entering Notes2Log commits an in-progress Quick Filter
edit just like clicking away from its text field.

## Notes2Log

- Select a saved note in the left list; edit its title or multiline body.
- **Write to log** emits the original Notes2Log-prefixed INFO messages and
  separators through Unity's log system. The console's INFO severity must be
  selected to see them, and other filters or silencing can still affect capture.
- **Save** updates a selected note or creates a new one. **Save as new** always
  creates a separate entry. **Delete** removes the selected saved note (even
  when titles are duplicated). **New / Clear** starts a blank draft without
  deleting a saved entry.
- Notes use the main console skin; the alternate skin toggle has been removed.
- Saved notes are kept in
  GameData/KSPDev/LogConsoleEnhanced/Plugins/PluginData/notes2log.cfg.
  If this does not exist, the original GameData/Notes2Log/PluginData/notes2log.cfg
  is read on first use, including existing title and note fields. The original
  is not changed; saving creates the merged mod's file. Encoded fields preserve
  line breaks and literal ConfigNode punctuation. A failed load disables
  save/delete rather than overwriting a potentially recoverable file.
- Remove the standalone Notes2Log DLL if you do not want its separate toolbar
  and window. Keep its PluginData until migration is verified.

## Clear disk logs

On the Log Console tab, **Clear disk logs...** opens an inline confirmation.
**Delete archived logs** removes closed, top-level files ending .INFO.txt,
.WARNING.txt, .ERROR.txt or .log from the exact KSP Logs/LogConsoleEnhanced/logs
directory, irrespective of the configured disk path. Cancel changes nothing.
The old default in settings is migrated at startup; existing archives in the
old directory and the separate ExceptionDetector directory are not touched.

Current writer files, nested directories, symlinks and unrelated files are
preserved. Locked or inaccessible files are reported as failures. No action
targets Player.log or KSP.log at the game root, and active disk writing
continues. The result reports deleted, active, other and failed counts.
The original **Clear logs** button still clears the selected in-memory
aggregator, independently of archived disk files.
