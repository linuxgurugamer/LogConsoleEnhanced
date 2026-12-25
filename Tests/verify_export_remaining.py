"""Check v0.0.2.15 source wiring and packaging; behavioral coverage is in Program.cs."""
from pathlib import Path
import json
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[1]
src = root / 'LogConsoleEnhanced'
ui = (src / 'ConsoleUI.Export.cs').read_text()
model = (src / 'ExportData.cs').read_text()
package = (src / 'DiagnosticPackage.cs').read_text()
preset = (src / 'ConsoleUI.ExportPresets.cs').read_text()
assert 'ExportSelection.SelectedLogs' in ui and 'exportSelectedIds.Add' in (src / 'ConsoleUI.Presentation.cs').read_text()
assert 'SinceLastExport' in model and 'lastConsoleExportUtc' in preset
assert 'ExportSelection.Annotate' in ui and 'savedAtUtc' in (src / 'NotesStorage.cs').read_text()
assert 'Assemblies = 512' in model and 'QuickFilter.GetAssemblyNames' in (src / 'ExportCapture.cs').read_text()
assert 'IssueMetadata' in ui and 'Snapshot(out rate, out rules)' in ui
assert 'Archives(root, activePaths' in package and 'if (mode != ArchiveExportMode.Exclude && archives' in package
assert 'InstalledMods.txt' in package and 'FindPlayerLog' in package and 'bytes(total - remaining, total)' in package
assert 'TestExportRemaining();' in (root / 'Tests/Program.cs').read_text()
assert 'ExportAttachments.cs' in (src / 'LogConsoleEnhanced.csproj').read_text()
assert 'ExportAttachments.cs' in (root / 'Tests/LogConsoleEnhanced.QuickFilter.Tests.csproj').read_text()
for path in root.rglob('LogConsoleEnhanced.version'):
    assert json.loads(path.read_text(encoding='utf-8-sig'))['VERSION'] == dict(MAJOR=0, MINOR=0, PATCH=2, BUILD=15)
for path in root.rglob('*'):
    parts = [p.lower() for p in path.relative_to(root).parts]
    assert not any(p in ('.vs', 'copilotindices') for p in parts)
    assert parts[:2] != ['kspdev_utils', 'docs']
print('Remaining export enhancements structural checks passed')
