"""Separate archive picker source wiring and lifecycle regression checks."""
from pathlib import Path
root = Path(__file__).resolve().parents[1]
src = root / 'LogConsoleEnhanced'
ui = (src / 'ConsoleUI.Export.cs').read_text()
picker = (src / 'ConsoleUI.ExportArchives.cs').read_text()
main = (src / 'ConsoleUI.cs').read_text()
presentation = (src / 'ConsoleUI.Presentation.cs').read_text()
project = (src / 'LogConsoleEnhanced.csproj').read_text()
options = ui.split('bool DrawExportOptions(', 1)[1].split('void DrawExportPreview(', 1)[0]
assert options.count('GUILayout.Button("Select Archives...")') == 1
assert 'if (exportZip) {\n          if (GUILayout.Button("Select Archives...")) guiActions.Add(GuiActionOpenArchiveWindow);' in options
for control in ('Refresh archives', 'Select current archives', 'Select all archives', 'Clear archive selection',
                'Include raw archives', 'Include redacted archives', 'Exclude archives', 'exportArchiveChoices'):
    assert control not in options and control in picker, control
assert 'ConsoleUI.ExportArchives.cs' in project
assert 'const int ArchiveWindowId = 19450513;' in picker
assert main.index('if (exportWindowOpen) DrawExportWindow();') < main.index('DrawArchiveWindow();')
assert 'if (archiveWindowOpen && exportWindowOpen && exportZip && !ExportBusy) DrawArchiveWindow();' in main
open_action = picker.split('void GuiActionOpenArchiveWindow() {', 1)[1].split('void GuiActionCloseArchiveWindow()', 1)[0]
assert 'if (!exportWindowOpen || !exportZip || ExportBusy) return;' in open_action
assert 'GUI.BringWindowToFront(ArchiveWindowId);' in open_action
assert 'RefreshArchiveChoices();' in open_action and 'archiveWindowOpen = true;' in open_action
close_action = picker.split('void GuiActionCloseArchiveWindow() {', 1)[1].split('void DrawArchiveWindow()', 1)[0]
assert 'archiveWindowOpen = false;' in close_action
assert 'activeResizeWindow == ArchiveWindowId' in close_action and 'anywhereDragWindow == ArchiveWindowId' in close_action
assert 'exportArchiveNames.Clear()' not in open_action + close_action
assert 'void GuiActionCloseExportWindow() {\n    GuiActionCloseArchiveWindow();' in ui
assert 'if (!zip) GuiActionCloseArchiveWindow();' in ui
write = ui.split('void GuiActionWriteExport()', 1)[1].split('void DrawExportWindow()', 1)[0]
assert write.index('GuiActionCloseArchiveWindow();') < write.index('exportTask = Task.Run')
assert 'ClickThruBlocker.GUIWindow(ArchiveWindowId, archiveWindowRect,' in picker
assert 'GetConsoleWindowStyle()' in picker and 'GUI.backgroundColor = oldBackground;' in picker
assert 'archiveWindowRect = ClickThruBlocker' not in picker
assert 'DrawResizeHandle(resizeId, ArchiveWindowId, archiveWindowRect);' in picker
assert 'HandleAnywhereWindowDrag(id, archiveWindowRect, explicitLeftTitle: true)' in picker
assert 'TryStartAnywhereWindowDrag(id, dragControl, archiveWindowRect, 0);' in picker
assert 'case ArchiveWindowId: archiveWindowRect.position = position;' in presentation
assert 'activeResizeWindow == ArchiveWindowId && !archiveWindowOpen' in presentation
assert 'anywhereDragWindow == ArchiveWindowId && !archiveWindowOpen' in presentation
assert 'LogPresentation.ResizeAxis(resizeStartRect.width, delta.x, MinimumArchiveWidth, Screen.width)' in presentation
assert 'LogPresentation.ResizeAxis(resizeStartRect.height, delta.y, MinimumArchiveHeight, Screen.height)' in presentation
assert picker.index('GUILayout.EndScrollView();') < picker.index('GUI.Button(done, "Done")')
assert 'GUI.Button(done, "Done")) guiActions.Add(GuiActionCloseArchiveWindow);' in picker
assert 'exportArchiveStatus' in picker and 'exportArchiveStatus = "Archive listing failed:' in ui
print('Separate archive picker, lifecycle, drag, resize, fixed footer and project wiring checks passed')
