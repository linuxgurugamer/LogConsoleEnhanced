"""Source/build wiring checks (not a compiled or in-game test)."""
from pathlib import Path
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[1]
src = root / 'LogConsoleEnhanced'
ns = {'m':'http://schemas.microsoft.com/developer/msbuild/2003'}
prod = ET.parse(src / 'LogConsoleEnhanced.csproj')
test = ET.parse(root / 'Tests/LogConsoleEnhanced.QuickFilter.Tests.csproj')
assert not any('System.IO.Compression' in n.get('Include','') for n in prod.findall('.//m:Reference',ns))
for p in src.rglob('*.cs'):
    assert 'System.IO.Compression' not in p.read_text(encoding='utf-8-sig'), p
for name in ('StoredZipWriter.cs','SessionSettingsMigration.cs'):
    assert any(n.get('Include') == name for n in prod.findall('.//m:Compile',ns))
    assert any(n.get('Include') == '../LogConsoleEnhanced/'+name for n in test.findall('.//Compile'))
package = (src/'DiagnosticPackage.cs').read_text()
assert 'new StoredZipWriter(stream, token)' in package
assert 'zip.Complete();' in package and package.index('zip.Complete();') < package.index('File.Move(temp, path)')
assert 'if (rawLogs && !redacted)' in package and 'if (config && !redacted)' in package
assert 'if (mode != ArchiveExportMode.Exclude && archives' in package and 'bytes(total - remaining, total)' in package
ui = (src/'ConsoleUI.cs').read_text()
assert '[PersistentFieldsFileAttribute(SessionSettingsMigration.SessionPath' in ui
assert ui.index('SessionSettingsMigration.Migrate(') < ui.index('typeof(ConsoleUI), this, group: StdPersistentGroups.SessionGroup')
assert 'LogConsoleEnhanced/PluginData/session.cfg' in (src/'SessionSettingsMigration.cs').read_text()
assert 'File.Move(temporary, target)' in (src/'SessionSettingsMigration.cs').read_text()
for name in ('TestStoredZipWriter();','TestSessionSettingsMigration();'):
    assert name in (root/'Tests/Program.cs').read_text()
print('Crash-fix structural checks passed (runtime tests require .NET/KSP)')
