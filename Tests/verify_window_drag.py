"""Check whole-window drag wiring. In-game event behavior requires Unity/KSP."""
from pathlib import Path
import re
src = Path(__file__).resolve().parents[1] / 'LogConsoleEnhanced'
windows = ['ConsoleUI.cs', 'ConsoleUI.Settings.cs', 'ConsoleUI.SilenceRules.cs', 'ConsoleUI.Export.cs']
for name in windows:
    s = (src / name).read_text(encoding='utf-8-sig')
    assert re.findall(r'GUI\.DragWindow\(([^)]*)\)', s) == ([] if name == 'ConsoleUI.Export.cs' else ['']), name
    assert 'titleBarRect' not in s, name
main = (src / windows[0]).read_text()
assert main.index('DrawResizeHandle(resizeId);') < main.index('GUI.DragWindow();')
assert main.index('GUILayout.EndArea();') < main.index('GUI.DragWindow();')
export = (src / windows[3]).read_text()
assert 'TryStartAnywhereWindowDrag(id, dragControl, exportWindowRect, 0);' in export
assert 'if (ExportBusy)' in export and 'DrawExportFooter(false)' in export
assert main.count('ClickThruBlocker.GUILayoutWindow(') == 2 and 'ClickThruBlocker.GUIWindow(' in main
assert 'ClickThruBlocker.GUIWindow(' in export
print('Whole-window drag structural checks passed')
