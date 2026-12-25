"""Structural coverage for archive modes, independent privacy gates and streaming redaction."""
from pathlib import Path
root = Path(__file__).resolve().parents[1]
src = root / 'LogConsoleEnhanced'
ui = (src / 'ConsoleUI.Export.cs').read_text()
package = (src / 'DiagnosticPackage.cs').read_text()
privacy = (src / 'ExportPrivacy.cs').read_text()
preset = (src / 'ConsoleUI.ExportPresets.cs').read_text()
refresh = ui.split('void RefreshArchiveChoices() {', 1)[1].split('void SelectCurrentArchives()', 1)[0]
assert 'if (!exportZip) return;' in refresh and 'exportRedact' not in refresh
setter = ui.split('void SetExportArchiveOptions(bool zip, bool redact) {', 1)[1].split('IEnumerable<ExportRecord>', 1)[0]
assert 'exportArchiveNames.Clear()' not in setter
assert 'exportArchiveChoices =' not in setter and 'exportSelectCurrentArchives =' not in setter
assert 'if (redact) {' in setter and 'exportRawLogs = exportConfig = false;' in setter
assert 'exportMmLogs = exportMmCache = exportCurrentSave = false;' in setter
assert 'if (zip && !wasZip) RefreshArchiveChoices();' in setter
archive_ui = (src / 'ConsoleUI.ExportArchives.cs').read_text()
picker = archive_ui.split('void DrawArchiveOptions(GUIStyle textStyle) {', 1)[1]
for mode, label in [('Exclude', 'Exclude archives'), ('Raw', 'Include raw archives'), ('Redacted', 'Include redacted archives')]:
    assert f'DrawArchiveMode(ArchiveExportMode.{mode}, "{label}", mode)' in picker
assert 'No archives will be exported. Your selections are preserved.' in picker
assert 'candidate == ArchiveExportMode.Raw && exportRedact' in archive_ui
assert 'mode == ArchiveExportMode.Raw && exportRedact' in ui
assert 'return exportZip && EffectiveArchiveMode != ArchiveExportMode.Exclude;' in ui
assert picker.index('guiActions.Add(RefreshArchiveChoices)') < picker.index('GUI.enabled = previousEnabled && CanSelectArchives;')
disabled = picker.split('GUI.enabled = previousEnabled && CanSelectArchives;', 1)[1].split('} finally {', 1)[0]
for control in ('SelectCurrentArchives', 'SelectAllArchives', 'ClearArchiveSelection', 'GUILayout.Toggle(marked'):
    assert control in disabled
assert 'GUI.enabled = previousEnabled;' in picker.split('} finally {', 1)[1]
for method in ('SelectCurrentArchives', 'SelectAllArchives', 'ClearArchiveSelection'):
    assert 'void ' + method + '() {\n    if (!CanSelectArchives) return;' in ui
assert 'if (!CanSelectArchives) return;' in disabled
assert 'string[] archives = zip && archiveMode != ArchiveExportMode.Exclude ? exportArchiveNames.ToArray() : new string[0];' in ui
assert 'archiveMode: archiveMode' in ui and 'diskLogAggregator.FlushBufferedLogs();' in ui
assert 'ArchiveExportPolicy.Effective(archiveMode ?? ArchiveExportMode.Raw, redacted)' in package
assert 'mode == ArchiveExportMode.Raw && !reportRedacted' in privacy
assert 'if (rawLogs && !redacted)' in package and 'if (config && !redacted)' in package
assert 'if (mode != ArchiveExportMode.Exclude && archives != null && archives.Length > 0' in package
assert 'if (!available.Contains(name))' in package
assert 'if (mode == ArchiveExportMode.Redacted)' in package
redactor = package.split('static ExportPrivacy.ArchiveStatistics AddRedactedArchive', 1)[1].split('static void AddTree(', 1)[0]
assert 'Attachments/Redacted/' in redactor and 'ExportPrivacy.RedactArchive(' in redactor
assert 'FileAccess.Read, FileShare.ReadWrite | FileShare.Delete' in redactor and 'input.Length' in redactor
assert 'FileAttributes.ReparsePoint' in redactor and 'catch' not in redactor and 'AddFile(' not in redactor
assert 'Redacted archive totals:' in package and 'stats.Replacements' in package
assert 'File.Move(temp, path);' in package and 'finally { if (created && File.Exists(temp)) File.Delete(temp); }' in package
assert 'new UTF8Encoding(false, true).GetDecoder()' in privacy
assert 'decoder.GetChars(buffer, 0, count, chars, 0, false)' in privacy
assert 'MaxArchiveLineChars' in privacy and 'throw new InvalidDataException' in privacy
assert 'EndOfStreamException' in privacy and 'Math.Min(buffer.Length, length - stats.InputBytes)' in privacy
assert 'clean.Clean(r.Message)' in privacy and 'redactor.Clean(line.ToString(), out replacements)' in privacy
assert 'bytes(stats.InputBytes, length)' in privacy and 'token.ThrowIfCancellationRequested();' in privacy
assert 'n.AddValue("archiveMode", (int)ArchiveMode)' in preset
assert 'ReadInt(n,"archiveMode",0,2,0)' in preset
assert 'ArchiveMode=exportArchiveMode' in preset and 'exportArchiveMode=p.ArchiveMode' in preset
assert 'TestArchiveRedaction();' in (root / 'Tests/Program.cs').read_text()
print('Archive redaction mode, visibility, streaming and privacy wiring checks passed')
