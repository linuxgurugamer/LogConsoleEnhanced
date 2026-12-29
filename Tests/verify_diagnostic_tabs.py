"""Structural regression checks; behavioral adapter tests live in Program.cs."""
from pathlib import Path
import json
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[1]
src = root / "LogConsoleEnhanced"
notes = (src / "ConsoleUI.Notes.cs").read_text()
main = (src / "ConsoleUI.cs").read_text()
export = (src / "ConsoleUI.Export.cs").read_text()
diagnostics = (src / "ConsoleUI.DiagnosticTabs.cs").read_text()
dv = (src / "ConsoleUI.DeltaV.cs").read_text()
model = (src / "DeltaVTabSnapshot.cs").read_text()
for i, (tab, method) in enumerate([
    ("Input Locks", "GUIInputLocksTab"), ("Flight Info", "GUIFlightInfoTab"),
    ("Version Info", "GUIVersionInfoTab"), ("Delta V Info", "GUIDeltaVInfoTab")
], 3):
    assert '"' + tab + '"' in notes
    assert f"consoleTab == {i}" in main and method + "();" in main
assert "DrawCompactTabs(" in notes
assert notes.count("= DrawCompactTabs(") == 1
tab_labels = notes.split("static readonly string[] consoleTabs = {", 1)[1].split("};", 1)[0]
assert [s.strip().strip('"') for s in tab_labels.split(",")] == [
    "Log Console", "Exception Detector", "Notes2Log", "Input Locks",
    "Flight Info", "Version Info", "Delta V Info"]
tabs = notes.split("void GUIConsoleTabs() {", 1)[1].split("void LoadNotes()", 1)[0]
assert tabs.count("new GUILayout.HorizontalScope()") == 1
assert "DrawCompactTabs(consoleTab, consoleTabs, areaWidth - exportWidth - 12f)" in tabs
assert tabs.index("DrawCompactTabs(") < tabs.index("GUILayout.FlexibleSpace();") < tabs.index('GUILayout.Button("Advanced Export..."')
assert "LogPresentation.SingleRowTabWidth(availableWidth)" in notes
assert "Math.Max(1f, availableWidth)" in (src / "LogPresentation.cs").read_text()
assert "wordWrap = true" in notes and "compactTabStyle.CalcHeight(" in notes
assert "GUILayout.Width(width)" in notes and "GUILayout.FlexibleSpace();" in notes
assert 'GUILayout.Button("Advanced Export...", MinSizeLayout)' in notes
assert export.count("DiagnosticTabModel.ExportSourceForTab(consoleTab)") == 3
assert "(ExportSource)consoleTab" not in export
assert "InputLockManager.lockStack" in diagnostics and "InputLockManager.LockMask" in diagnostics
assert "Confirm clear all" in diagnostics and "InputLockManager.ClearControlLocks();" in diagnostics
for field in ("latitude", "longitude", "altitude", "radarAltitude", "GetExperimentBiome", "GetUniversalTime",
              "PhysicsTimeRatio", "GetDisplayName", "mainBody", "RefFrameIsRotating", "GroundLevelAngle"):
    assert field in diagnostics
assert "Versioning.GetVersionStringFull()" in diagnostics and "AssemblyLoader.loadedAssemblies" in diagnostics
assert "GameDataRelativeDll" in diagnostics and "AppDomain.CurrentDomain.GetAssemblies()" in diagnostics
assert "bool deltaShowParts, deltaShowVacuum, deltaShowAllStages, deltaShowEngineInfo, deltaVerboseLogging;" in dv
for label in ("Show Parts", "Show Vacuum", "Show all Stages", "Show Engine Info", "Verbose Logging"):
    assert label in dv
assert "guiActions.Add" in dv and "Event.current.type == EventType.Layout" in dv
assert "GUILayout.BeginScrollView" in dv and "GUILayout.EndScrollView" in dv
assert "vessel.VesselDeltaV" in dv and "ship.vesselDeltaV" in dv
assert "stock.IsReady" in model and "stock.OperatingStageInfo" in model
for field in ("TotalDeltaVVac", "TotalBurnTime", "PartsDecoupledInStage", "startMass", "dryMass", "fuelMass", "endMass",
              "ispASL", "ispVac", "thrustASL", "thrustVac", "deltaVatASL", "deltaVinVac", "TWRASL", "TWRVac",
              "stageBurnTime", "enginesActiveInStage", "stageBurnTotals", "maxTotalBurnTime",
              "amountAvailable", "amountPerSecondMaxThrottle"):
    assert field in model
for mutation in ("SetCalcsDirty(", "VesselDeltaV.Create(", "EnableStockSimluation(", "DisableStockSimluation("):
    assert mutation not in model and mutation not in dv
assert "nextDeltaVLog = now + 5f" in dv and "deltaVerboseLogging &&" in dv
for file in ("ConsoleUI.DiagnosticTabs.cs", "ConsoleUI.DeltaV.cs", "DeltaVTabSnapshot.cs", "DiagnosticTabModel.cs"):
    project = ET.parse(src / "LogConsoleEnhanced.csproj")
    assert any(e.attrib.get("Include") == file for e in project.findall("./{*}ItemGroup/{*}Compile"))
assert "TestDiagnosticTabs();" in (root / "Tests/Program.cs").read_text()
for p in root.rglob("LogConsoleEnhanced.version"):
    assert json.loads(p.read_text(encoding="utf-8-sig"))["VERSION"] == dict(MAJOR=0, MINOR=0, PATCH=2, BUILD=19)
assert '[assembly: KSPAssemblyDependency("ToolbarController", 1, 0)]' in (src / "Properties/AssemblyInfo.cs").read_text()
print("Diagnostic tabs, export mapping, stock simulation reads, version and dependency checks passed")
