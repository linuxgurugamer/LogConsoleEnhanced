"""Verify source/config wiring; Unity and Windows runtime acceptance is separate."""
from pathlib import Path
root = Path(__file__).resolve().parents[1]
src = root / 'LogConsoleEnhanced'
def read(name): return (src / name).read_text(encoding='utf-8-sig')
main = read('ConsoleUI.cs')
appearance = read('ConsoleUI.Settings.cs')
presentation = read('ConsoleUI.Presentation.cs')
export = read('ConsoleUI.Export.cs')
presets = read('ConsoleUI.ExportPresets.cs')
assert 'new Color(0.3f, 0.3f, 0.3f, 1f)' in main
for cfg in root.rglob('settings.cfg'):
    assert 'background = 0.3,0.3,0.3,1' in cfg.read_text(encoding='utf-8-sig')
assert 'GUILayout.HorizontalSlider(alpha, 0f, 1f,' in appearance
assert 'background[3] = updatedAlpha' in appearance
assert 'settingsDraft.colors[4] = FormatColor(ToColor(background))' in appearance
assert 'solidBackgroundColor = colors[4]' in appearance
assert 'SaveSettingsGroup(typeof(ConsoleUI), null, failures)' in appearance
assert 'SettingsValidation.TryColor(settingsDraft.colors[4], out preview)' in presentation
assert 'if (forceOpaque) color.a = 1f;' in presentation
assert 'TextureFormat.RGBA32' in presentation
assert 'ref opaqueSettingsTexture' in presentation and 'ref solidTexture' in presentation
assert 'UpdateAnywhereWindowDrag();' in main
for file, call in [('ConsoleUI.cs','HandleAnywhereWindowDrag(windowId, windowRect)'),
                   ('ConsoleUI.Settings.cs','HandleAnywhereWindowDrag(id, settingsWindowRect)'),
                   ('ConsoleUI.SilenceRules.cs','HandleAnywhereWindowDrag(windowId, silenceWindowRect)'),
                   ('ConsoleUI.Export.cs','HandleAnywhereWindowDrag(id, exportWindowRect, explicitLeftTitle: true)')]:
    assert call in read(file)
    if file != 'ConsoleUI.Export.cs':
        assert 'GUI.DragWindow();' in read(file)
assert 'e.button == 2' in presentation and '!Input.GetMouseButton(anywhereDragButton)' in presentation
assert 'GUIUtility.hotControl != 0 || activeResizeControl != 0' in presentation
assert 'anywhereDragFocusLost = true' in presentation
assert 'GUI.Button(left, "Refresh preview")' in export
assert 'GUI.Button(right, "Close")' in export
assert 'GUI.Button(center, "Export")' in export
assert 'var center = new Rect((width - buttonWidth) / 2f' in export
assert 'PlatformID.Win32NT' in export
assert 'if (IsWindowsExportHost)' in export
assert 'runningOpenExportFolder = IsWindowsExportHost && openExportFolderAfterExport;' in export
assert 'if (!runningOpenExportFolder || !IsWindowsExportHost) return;' in export
assert 'Path.GetDirectoryName(Path.GetFullPath(path))' in export
assert 'UseShellExecute = false' in export
poll = export.split('void PollExportJob()',1)[1].split('Rect exportWindowRect;',1)[0]
assert poll.index('exportTask.GetAwaiter().GetResult()') < poll.index('OpenCompletedExportFolder(path);') < poll.index('catch (OperationCanceledException)')
assert 'root.GetValue("openExportFolderAfterExport")' in presets
assert 'root.AddValue("openExportFolderAfterExport", openExportFolderAfterExport)' in presets
assert 'SetOpenExportFolderAfterExport(openFolder)' in export
assert 'runningOpenExportFolder = false' in poll
print('Appearance, anywhere drag and Explorer structural checks passed')
