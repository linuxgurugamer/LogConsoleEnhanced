"""Export window pointer capture and preview framing wiring."""
from pathlib import Path
src = Path(__file__).resolve().parents[1] / 'LogConsoleEnhanced'
export = (src / 'ConsoleUI.Export.cs').read_text()
drag = (src / 'ConsoleUI.Presentation.cs').read_text()
draw = export.split('void DrawExportWindow()', 1)[1].split('void GUIExportWindow', 1)[0]
assert 'ClickThruBlocker.GUIWindow(ExportWindowId, exportWindowRect,' in draw
assert 'exportWindowRect = ClickThruBlocker.GUIWindow' not in draw
callback = export.split('void GUIExportWindow(int id)', 1)[1]
assert callback.index('HandleAnywhereWindowDrag(id, exportWindowRect, explicitLeftTitle: true)') < callback.index('DrawExportOptions(')
assert callback.index('DrawExportFooter(valid);') < callback.index('TryStartAnywhereWindowDrag(id, dragControl, exportWindowRect, 0);')
assert 'GUI.DragWindow();' not in callback
assert 'new Rect(0, 0, rect.width, 24).Contains(e.mousePosition)' in drag
assert 'TryStartAnywhereWindowDrag(id, control, rect, 0)' in drag
assert 'TryStartAnywhereWindowDrag(id, control, rect, 2)' in drag
assert 'e.type != EventType.MouseDown || e.button != button' in drag
assert 'GUIUtility.hotControl = control;' in drag
assert 'anywhereDragButton = button;' in drag
assert 'case ExportWindowId: exportWindowRect.position = position;' in drag
assert '!Input.GetMouseButton(anywhereDragButton)' in drag
assert 'anywhereDragFocusLost' in drag
preview = callback.split('GUILayout.Label("Export preview"',1)
assert 'GUILayout.BeginArea(bounds, GUI.skin.box)' in preview[0]
assert preview[1].index('GUILayout.BeginScrollView(exportScroll') < preview[1].index('exportSnapshot.Records.Take(8)')
assert preview[1].index('GUILayout.EndScrollView();') < preview[1].index('GUI.Button(left, "Refresh preview"')
assert 'exportRedact ? "Preview hidden while privacy redaction is enabled."' in preview[1]
print('Export drag and framed preview structural checks passed')
