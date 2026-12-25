"""Simple diagnostic toolbar, independent advanced options, and safe attachment wiring."""
from pathlib import Path
import struct
root = Path(__file__).resolve().parents[1]
src = root / "LogConsoleEnhanced"
simple = (src / "ConsoleUI.SimpleDiagnostics.cs").read_text()
ui = (src / "ConsoleUI.Export.cs").read_text()
main = (src / "ConsoleUI.cs").read_text()
preset = (src / "ConsoleUI.ExportPresets.cs").read_text()
pkg = (src / "DiagnosticPackage.cs").read_text()
extras = (src / "DiagnosticExtras.cs").read_text()
zipwriter = (src / "StoredZipWriter.cs").read_text()
project = (src / "LogConsoleEnhanced.csproj").read_text()
assert "ToolbarControl.RegisterMod" in simple and "toolbar.AddToAllToolbars" in simple
assert "ApplicationLauncher.AppScenes.ALWAYS" in simple
assert "001_ToolbarControl" in project and "ConsoleUI.SimpleDiagnostics.cs" in project
assert "DiagnosticExtras.cs" in project and "DiagnosticExtras.cs" in (root / "Tests/LogConsoleEnhanced.QuickFilter.Tests.csproj").read_text()
png = (root / "GameData/LogConsoleEnhanced/Textures/diagnostics.png").read_bytes()
assert png[:8] == b'\x89PNG\r\n\x1a\n' and struct.unpack(">II",png[16:24]) == (32,32)
assert 'Icon = "LogConsoleEnhanced/Textures/diagnostics"' in simple
assert "ProcessSimpleDiagnosticRequests();" in main and "if (simpleWindowOpen) DrawSimpleDiagnosticWindow();" in main
assert 'GUI.Button(left, "Create raw ZIP")' in simple and "simpleConfirmation && !ExportBusy" in simple
assert "DiagnosticExtras.Simple(CurrentSaveFolder())" in simple
assert "HighLogic.CurrentGame != null" in simple and "HighLogic.SaveFolder" in simple
assert "diskLogAggregator.FlushBufferedLogs();" in simple and "diskLogAggregator.ActiveLogPaths()" in simple
assert "new ExportSnapshot[0]" in simple and "request, true, true, true" in simple
assert "redacted: false" in simple and "extras: extras" in simple
assert "exportCancellation.Cancel()" in simple and "Task.Run" in simple
assert "if (!runningSimpleDiagnostic)" in ui and "simpleDiagnosticStatus = exportStatus" in ui
assert 'GUILayout.Button("Advanced Export..."' in (src / "ConsoleUI.Notes.cs").read_text()
for field in ("exportMmLogs", "exportMmCache", "exportCurrentSave"):
    assert field in ui and field in preset
assert "GUI.enabled = attachmentEnabled && !exportRedact;" in ui
assert "exportMmLogs = exportMmCache = exportCurrentSave = false;" in ui
assert "GuiActionRequestExport" in ui and "DrawAdvancedRawConfirmation" in ui
assert 'GUI.Button(new Rect(12, y, 130, 26), "Create raw ZIP")' in ui
assert 'new DiagnosticExtras(exportMmLogs, exportMmCache, exportCurrentSave' in ui
assert 'n.GetValue("mmLogs") == null ? ReadBool(n,"raw")' in preset
assert 'n.GetValue("mmCache") == null ? ReadBool(n,"config")' in preset
assert "return new DiagnosticExtras(true, true, true, saveFolder, detectorLog: true, currentLogsOnly: true)" in extras
assert "if (!redacted)" in pkg and "extras.CurrentSave" in pkg and "DiagnosticExtras.SafeSegment(extras.SaveFolder)" in pkg
assert 'AddTree(zip, root, "saves/" + extras.SaveFolder' in pkg
assert 'AddTree(zip, root, "Logs/ModuleManager"' in pkg
assert 'GameData/ModuleManager.ConfigCache' in pkg and 'LogPaths.ExceptionLog' in pkg
assert "extras.CurrentLogsOnly" in pkg and "activePaths ?? new string[0]" in pkg
assert "FileAttributes.ReparsePoint" in pkg and "SafeSource(child, summary, childRelative)" in pkg
assert "Directory.GetFileSystemEntries(source)" in pkg and 'zip.AddDirectory("Attachments/" + entry)' in pkg
assert "FileAccess.Read, FileShare.ReadWrite | FileShare.Delete" in pkg
assert "token.ThrowIfCancellationRequested();" in pkg and "bytes(total - remaining, total)" in pkg
assert "File.Move(temp, path)" in pkg and "File.Delete(temp)" in pkg
assert "internal void AddDirectory(string name)" in zipwriter and "entry.Directory ? 0x10u : 0u" in zipwriter
assert "TestSimpleDiagnostics();" in (root / "Tests/Program.cs").read_text()
print("Simple diagnostics toolbar, raw confirmation, save tree, independent extras and ZIP wiring passed")
