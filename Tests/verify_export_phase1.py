"""Dependency-free structural checks; C# behavior is tested by the console test project."""
import json
from pathlib import Path
import re
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[1]
source = root / "LogConsoleEnhanced"
project = source / "LogConsoleEnhanced.csproj"
tests = root / "Tests" / "LogConsoleEnhanced.QuickFilter.Tests.csproj"
msbuild = {"m": "http://schemas.microsoft.com/developer/msbuild/2003"}
build_doc = ET.parse(project)
test_doc = ET.parse(tests)
build_paths = [node.attrib["Include"].replace("\\", "/")
               for node in build_doc.findall(".//m:Compile", msbuild)]
test_paths = [node.attrib["Include"].replace("\\", "/")
              for node in test_doc.findall(".//Compile")]
for path in build_paths:
    assert (source / path).is_file(), path
    assert build_paths.count(path) == 1, path
for path in test_paths:
    assert (tests.parent / path).is_file(), path
    assert test_paths.count(path) == 1, path
for filename in ("ExportData.cs", "ExportCapture.cs", "ExportWriter.cs", "ConsoleUI.Export.cs"):
    assert filename in build_paths
    if filename != "ConsoleUI.Export.cs":
        assert f"../LogConsoleEnhanced/{filename}" in test_paths
main = (source / "ConsoleUI.cs").read_text(encoding="utf-8-sig")
tabs = (source / "ConsoleUI.Notes.cs").read_text(encoding="utf-8-sig")
window = (source / "ConsoleUI.Export.cs").read_text(encoding="utf-8-sig")
model = (source / "ExportData.cs").read_text(encoding="utf-8-sig")
assert "GuiActionOpenExportWindow" in tabs
assert "UpdateLogsView();\n      RefreshExportPreviewIfNeeded();" in main
assert "if (exportWindowOpen) DrawExportWindow();" in main
assert "GuiActionCloseExportWindow();" in main
assert "GUIWindow(ExportWindowId" in window and "GetConsoleWindowStyle()" in window
assert "rows.Select(ExportCapture.Log)" in window
assert "exceptionMonitor.Snapshot(out rate, out rules)" in window
assert "ExportCapture.Notes(saved, selectedNote, noteTitle, noteBody, exportNoteScope)" in window
assert "Array.AsReadOnly(copy)" in model
assert 'var copy = records.ToArray();' in model
assert "new ExportRequest(" in window
assert "ExportWriter.Save(directory, detached[0], request, token, tick)" in window
for forbidden in ("File.Write", "File.Create", "Directory.Create", "NotesStorage.Save",
                  "ClearAllLogs(", "ClearArchivedLogs(", "GuiActionSetPaused("):
    assert forbidden not in window, forbidden
version_paths = [root / "LogConsoleEnhanced.version"] + list(
    (root / "GameData").rglob("LogConsoleEnhanced.version"))
root_version = json.loads(version_paths[0].read_text(encoding="utf-8-sig"))
version = ".".join(str(root_version["VERSION"][key])
                   for key in ("MAJOR", "MINOR", "PATCH", "BUILD"))
for path in version_paths:
    assert json.loads(path.read_text(encoding="utf-8-sig")) == root_version, path
assembly = (source / "AssemblyVersion.cs").read_text(encoding="utf-8-sig")
for name in ("AssemblyVersion", "AssemblyFileVersion"):
    assert re.search(r'\b' + name + r'\("' + re.escape(version) + r'"\)', assembly)
assert "TestExportPhase1();" in (root / "Tests/Program.cs").read_text()
print(f"Phase 1 structural checks passed ({version}, {len(version_paths)} version files)")
