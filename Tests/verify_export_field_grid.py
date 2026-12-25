"""Source wiring for the four-column export field grid."""
from pathlib import Path
import re
src = Path(__file__).resolve().parents[1] / 'LogConsoleEnhanced'
code = (src / 'ConsoleUI.Export.cs').read_text(encoding='utf-8-sig')
grid = code.split('GUILayout.Label("Include fields");', 1)[1].split('GUILayout.Label("Output format");', 1)[0]
assert re.findall(r'ExportFields\.(\w+)', grid.split('const int fieldColumns')[0]) == [
    'Severity','Times','Origin','Title','Message','Stack','Count','Id','Draft','Assemblies','Kind']
assert 'const int fieldColumns = 4;' in grid
assert 'i += fieldColumns' in grid and 'column < fieldColumns' in grid
assert 'int index = i + column;' in grid and 'index >= fieldValues.Length' in grid
assert 'GUILayout.Space(columnWidth)' in grid
assert 'toggleStyle.CalcSize' in grid
assert 'GUILayout.Width(columnWidth)' in grid
assert 'GUILayout.Toggle(enabled, field.ToString(), columnLayout)' in grid
assert 'guiActions.Add(() => exportFields ^= field)' in grid
assert '(exportFields & field) != 0' in grid
print('Export field grid structural checks passed')
