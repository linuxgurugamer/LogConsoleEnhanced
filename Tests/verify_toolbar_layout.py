"""Check console toolbar grouping, order and original control wiring."""
from pathlib import Path
root = Path(__file__).resolve().parents[1] / 'LogConsoleEnhanced'
main = (root / 'ConsoleUI.cs').read_text(encoding='utf-8-sig')
toolbar = main.split('void GUICreateToolbar() {', 1)[1].split('void GUICreatePageToolbar()', 1)[0]
assert toolbar.count('new GUILayout.HorizontalScope()') == 1
assert toolbar.count('GUILayout.BeginScrollView(') == 1
assert toolbar.count('GUILayout.EndScrollView();') == 1
assert 'GUILayout.ExpandHeight(false)' in toolbar
assert 'new GuiEnabledStateScope(!quickFilterInputEnabled)' in toolbar
labels = ['"PAUSED"', '"INFO ({0})"', '"WARNING ({0})"', '"ERROR ({0})"', '"EXCEPTION ({0})"']
positions = [toolbar.index(label) for label in labels]
assert positions == sorted(positions)
assert positions[-1] < toolbar.index('GUILayout.EndScrollView();') < toolbar.index('GUICreateDiskCleanupToolbar();')
assert 'GUILayout.FlexibleSpace();' in toolbar[positions[0]:positions[1]]
assert '"Settings"' not in toolbar
for field, color, count in [('Info','info','info'), ('Warning','warning','warning'),
                            ('Error','error','error'), ('Exception','exception','exception')]:
    assert 'show'+field+' = GUILayout.Toggle(' in toolbar
    assert 'GUI.contentColor = '+color+'LogColor;' in toolbar
    assert count+'Logs), MinSizeLayout)' in toolbar
assert 'logsViewChanged |= GUI.changed;' in toolbar
assert 'guiActions.Add(() => GuiActionSetPaused(isPaused));' in toolbar
assert 'guiActions.Add(GuiActionClearLogs);' in toolbar
assert 'guiActions.Add(() => GuiActionSetMode((ShowMode) showMode));' in toolbar
cleanup = (root / 'ConsoleUI.DiskCleanup.cs').read_text(encoding='utf-8-sig')
initial = cleanup.split('void GUICreateDiskCleanupToolbar() {', 1)[1].split('if (confirmDiskCleanup)', 1)[0]
assert initial.count('new GUILayout.HorizontalScope()') == 1
assert initial.index('"Clear disk logs..."') < initial.index('"Settings"') < initial.index('GUILayout.FlexibleSpace();')
assert 'guiActions.Add(GuiActionOpenSettingsWindow);' in initial
assert 'confirmDiskCleanup = true;' in initial
assert 'guiActions.Add(GuiActionClearDiskLogs);' in cleanup
print('Console toolbar layout structural checks passed')
assert toolbar.index('GUICreateQuickFilterToolbar();') < toolbar.index('GUICreateDiskCleanupToolbar();')
assert 'static bool solidBackground = true;' in main
assert 'new GUIContent("Stack trace",' in main and 'new GUIContent("Assemblies",' in main
assert 'DrawQuickFilterTooltip(GUI.tooltip)' in main
silence = (root / 'ConsoleUI.SilenceRules.cs').read_text()
for color, label in [('Color.green','INFO'), ('Color.yellow','WARN'), ('Color.red','ERROR'), ('exceptionLogColor','EXC')]:
    assert 'contentColor: '+color in silence
    assert '"'+label+' {0:N0}"' in silence
for config in root.parent.rglob('settings.cfg'):
    assert 'solidBackground = True' in config.read_text()
