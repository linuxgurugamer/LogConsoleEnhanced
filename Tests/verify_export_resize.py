"""Export geometry, grip and independent footer/source wiring."""
from pathlib import Path
src = Path(__file__).resolve().parents[1] / 'LogConsoleEnhanced'
ui = (src / 'ConsoleUI.Export.cs').read_text()
presentation = (src / 'ConsoleUI.Presentation.cs').read_text()
model = (src / 'LogPresentation.cs').read_text()
callback = ui.split('void GUIExportWindow(int id)',1)[1].split('void DrawExportProgress',1)[0]
assert callback.index('DrawResizeHandle(resizeId, ExportWindowId, exportWindowRect)') < callback.index('HandleAnywhereWindowDrag')
assert 'LogPresentation.ExportPreviewHeight(exportWindowRect.height, exportOptionsHeight)' in callback
assert 'DrawExportOptions(new Rect(8, LogPresentation.ExportHeaderHeight, width, exportOptionsHeight)' in callback
assert 'DrawExportPreview(new Rect(8, previewTop, width, previewHeight)' in callback
assert 'DrawExportFooter(valid)' in callback and 'DrawExportFooter(false)' in callback
assert 'exportOptionsHeight = LogPresentation.ExportInitialOptionsHeight(height);' in ui
assert 'LogPresentation.ExportMinimumHeight(exportOptionsHeight)' in ui
assert 'LogPresentation.ResizeExportHeight(resizeStartRect.height, delta.y, exportOptionsHeight)' in presentation
assert 'activeResizeWindow = owner;' in presentation and 'resizeStartRect = bounds;' in presentation
assert 'activeResizeWindow == ExportWindowId && !exportWindowOpen' in presentation
options = ui.split('bool DrawExportOptions',1)[1].split('void DrawExportPreview',1)[0]
assert options.count('GUILayout.BeginScrollView(')==1
assert options.index('GUILayout.BeginScrollView(') < options.index('Output format') < options.index('GUILayout.EndScrollView();')
assert 'bool zip = GUILayout.Toggle' in options and 'Open export folder after export' in options
footer = ui.split('void DrawExportFooter(bool valid)',1)[1]
assert 'GUILayout.' not in footer
assert 'exportWindowRect.height - LogPresentation.ExportFooterHeight' in footer
assert 'ResizeHandleSize + 6f' in footer
for call in ['GUI.Button(left, "Refresh preview")','GUI.Button(center, "Export")','GUI.Button(right, "Close")','GUI.Button(center, "Cancel export")']:
    assert call in footer
assert 'Math.Max(ExportMinimumHeight(optionsHeight), initialHeight + delta)' in model
print('Export vertical resize and fixed footer structural checks passed')
