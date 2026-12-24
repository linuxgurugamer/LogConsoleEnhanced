"""Structural checks for final export regression coverage (not runtime tests)."""
from pathlib import Path
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[1]
source = root / 'LogConsoleEnhanced'
ns = {'m': 'http://schemas.microsoft.com/developer/msbuild/2003'}
project = ET.parse(source / 'LogConsoleEnhanced.csproj')
tests = ET.parse(root / 'Tests/LogConsoleEnhanced.QuickFilter.Tests.csproj')
for name in ('ExportPrivacy.cs', 'DiagnosticPackage.cs', 'ExportWriter.cs', 'ExportData.cs'):
    assert any(n.get('Include') == name for n in project.findall('.//m:Compile', ns)), name
    assert any(n.get('Include') == '../LogConsoleEnhanced/' + name for n in tests.findall('.//Compile')), name
assert 'ExportPrivacy.Apply(r, root, token)' in (source / 'ConsoleUI.Export.cs').read_text()
assert 'TestExportPhase9();' in (root / 'Tests/Program.cs').read_text()
assert (root / 'Tests/EXPORT_REGRESSION.md').is_file()
assert 'no files are written' not in (root / 'README.md').read_text()
for p in root.rglob('*'):
    parts = [part.lower() for part in p.relative_to(root).parts]
    assert not any(part in ('.vs', 'copilotindices') for part in parts), p
    assert parts[:2] != ['kspdev_utils', 'docs'], p
print('Phase 9 structural checks passed')
