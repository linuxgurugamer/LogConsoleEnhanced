"""Export pane splitter source geometry, input ownership and lifecycle checks."""
from pathlib import Path
src = Path(__file__).resolve().parents[1] / 'LogConsoleEnhanced'
ui = (src / 'ConsoleUI.Export.cs').read_text()
presentation = (src / 'ConsoleUI.Presentation.cs').read_text()
model = (src / 'LogPresentation.cs').read_text()
callback = ui.split('void GUIExportWindow(int id)', 1)[1].split('void DrawExportSplitter(', 1)[0]
assert 'GUIUtility.GetControlID(ExportWindowId + 300, FocusType.Passive)' in callback
assert callback.index('DrawResizeHandle(') < callback.index('DrawExportSplitter(') < callback.index('HandleAnywhereWindowDrag(')
assert 'float splitterTop = LogPresentation.ExportHeaderHeight + exportOptionsHeight;' in callback
assert 'new Rect(8, splitterTop, width, LogPresentation.ExportSplitterHeight)' in callback
assert 'float previewTop = splitterTop + LogPresentation.ExportSplitterHeight;' in callback
assert 'if (!ExportBusy && !exportConfirmRaw) DrawExportSplitter(splitterId, splitter);' in callback
assert 'DrawExportOptions(new Rect(8, LogPresentation.ExportHeaderHeight, width, exportOptionsHeight)' in callback
assert 'DrawExportPreview(new Rect(8, previewTop, width, previewHeight)' in callback
assert 'DrawExportFooter(valid)' in callback and 'DrawExportFooter(false)' in callback
splitter = ui.split('void DrawExportSplitter(', 1)[1].split('void DrawExportProgress(', 1)[0]
for required in ('e.type == EventType.MouseDown && e.button == 0 && hover',
                 'activeResizeControl == 0 && anywhereDragWindow == 0 && GUIUtility.hotControl == 0',
                 'resizeIsExportSplitter = true;', 'activeResizeWindow = ExportWindowId;',
                 'resizeStartOptionsHeight = exportOptionsHeight;', 'resizeStartRect = exportWindowRect;',
                 'resizeStartMouse = ResizePointer();', 'GUIUtility.hotControl = control;',
                 'e.type == EventType.MouseDrag', 'e.type == EventType.MouseUp', 'resizeReleased = true;',
                 'GUI.skin.button.Draw(bounds'):
    assert required in splitter, required
assert 'EventType.Layout' in presentation
assert 'if (activeResizeWindow == ExportWindowId && resizeIsExportSplitter)' in presentation
assert 'exportOptionsHeight = LogPresentation.ResizeExportOptionsHeight(' in presentation
assert 'resizeStartOptionsHeight, delta.y, resizeStartRect.height' in presentation
assert 'resizeIsExportSplitter && ExportBusy' in presentation
assert 'resizeReleased || !Input.GetMouseButton(0)' in presentation
assert 'resizeIsExportSplitter = false;' in presentation
assert 'if (activeResizeWindow == ExportWindowId) CancelWindowResize();' in ui
assert 'if (activeResizeWindow == ExportWindowId && resizeIsExportSplitter) CancelWindowResize();' in ui
assert 'ExportHeaderHeight + optionsHeight + ExportSplitterHeight + ExportPanelGap' in model
assert 'windowHeight - ExportMinimumHeight(0f)' in model
assert 'Math.Max(ExportMinOptionsHeight, Math.Min(maximum, initialOptionsHeight + delta))' in model
assert 'LogPresentation.ResizeExportHeight(resizeStartRect.height, delta.y, exportOptionsHeight)' in presentation
print('Export splitter geometry, input ownership, resize compatibility and lifecycle checks passed')
