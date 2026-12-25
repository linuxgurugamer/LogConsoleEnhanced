"""Current archive selection, source/ZIP privacy and live writer wiring."""
from pathlib import Path
src = Path(__file__).resolve().parents[1] / 'LogConsoleEnhanced'
ui = (src / 'ConsoleUI.Export.cs').read_text()
picker = (src / 'ConsoleUI.ExportArchives.cs').read_text()
attachments = (src / 'ExportAttachments.cs').read_text()
package = (src / 'DiagnosticPackage.cs').read_text()
presets = (src / 'ConsoleUI.ExportPresets.cs').read_text()
assert 'bool exportSelectCurrentArchives = true;' in ui
assert 'GUILayout.Button("Select current archives")' in picker
assert 'guiActions.Add(SelectCurrentArchives)' in picker
assert 'exportArchiveNames.UnionWith(exportCurrentArchives)' in ui
assert 'exportArchiveNames.IntersectWith(exportArchiveChoices)' in ui
assert 'exportSelectCurrentArchives = false;' in ui
assert 'if (!exportZip) return;' in ui
assert 'if (zip && archiveMode != ArchiveExportMode.Exclude && exportSelectCurrentArchives) RefreshArchiveChoices();' in ui
assert 'diskLogAggregator.FlushBufferedLogs();' in ui
assert 'includeActiveArchives: true' in ui
assert 'SetExportArchiveOptions(p.Zip, p.Redact)' in presets
assert 'bool includeActive = false' in attachments
assert 'includeActive || !excluded.Contains' in attachments
assert 'name == Path.GetFileName(name)' in attachments
assert 'current.Contains(Path.GetFullPath(Path.Combine(dir, name)))' in attachments
assert 'FileAttributes.ReparsePoint' in attachments
assert 'bool includeActiveArchives = false' in package
assert 'if (mode != ArchiveExportMode.Exclude && archives != null && archives.Length > 0)' in package
assert 'FileAccess.Read, FileShare.ReadWrite | FileShare.Delete' in package
assert 'long total = input.Length, remaining = total;' in package
assert 'DiskLogCleanup.Clear(KSPUtil.ApplicationRootPath, ActiveLogPaths())' in (src / 'PersistentLogAggregator.cs').read_text()
print('Current archive selection structural checks passed')
