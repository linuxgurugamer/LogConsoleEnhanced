"""Source-level regression: runtime rendering requires KSP/Unity."""
from pathlib import Path
src = Path(__file__).resolve().parents[1] / 'LogConsoleEnhanced'
export = (src/'ConsoleUI.Export.cs').read_text()
draw = export.split('void DrawExportWindow() {',1)[1].split('void GUIExportWindow',1)[0]
assert 'if (solidBackground) {' in draw
assert 'GetConsoleWindowStyle()' in draw
assert 'forceOpaque: true' not in draw
assert 'GUI.color = new Color(oldColor.r, oldColor.g, oldColor.b, 1f);' in draw
assert 'GUI.backgroundColor = Color.white;' in draw
assert 'finally {' in draw and 'GUI.color = oldColor;' in draw and 'GUI.backgroundColor = oldBackground;' in draw
assert 'ClickThruBlocker.GUIWindow(ExportWindowId' in draw
main = (src/'ConsoleUI.cs').read_text()
assert 'GetConsoleWindowStyle(forceOpaque: true)' in main
presentation = (src/'ConsoleUI.Presentation.cs').read_text()
assert 'if (!solidBackground && !forceOpaque)' in presentation
assert 'if (forceOpaque) color.a = 1f;' in presentation
print('Shared console/export background structural checks passed')
