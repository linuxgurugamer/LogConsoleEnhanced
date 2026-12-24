// This software is distributed under Public Domain license.
using System;
using System.Linq;
using KSPDev.ConfigUtils;
using KSPDev.GUIUtils;
using UnityEngine;

namespace KSPDev.LogConsoleEnhanced {

sealed partial class ConsoleUI {
  const float ResizeHandleSize = 24f;
  const float MinimumConsoleWidth = 650f;
  const float MinimumConsoleHeight = 280f;
  Rect? pendingWindowRect;
  int activeResizeControl;
  bool resizeReleased;
  bool resizeFocusLost;
  Vector2 resizeStartMouse;
  Rect resizeStartRect;
  Texture2D solidTexture;
  Color solidTextureColor;
  GUIStyle lineStyle;
  GUIStyle matchStyle;

  static Rect DefaultConsoleRect() {
    return new Rect(Screen.width / 4f, Screen.height / 4f,
                    Screen.width / 2f, Screen.height / 2f);
  }

  static Rect RestoreConsoleRect() {
    float x, y, width, height;
    LogPresentation.RestoreAxis(savedWindowX, savedWindowWidth,
                                Screen.width, out x, out width);
    LogPresentation.RestoreAxis(savedWindowY, savedWindowHeight,
                                Screen.height, out y, out height);
    return new Rect(x, y, width, height);
  }

  // Unity Input coordinates are screen-local, with the origin at the bottom left.
  // Use the same coordinate system on press and every subsequent frame.
  static Vector2 ResizePointer() {
    var pointer = Input.mousePosition;
    return new Vector2(pointer.x, -pointer.y);
  }

  // Apply geometry only at a Layout boundary. Poll the button globally so releasing
  // outside the window still finishes the drag, even if Unity sends no window event.
  void UpdateWindowResize() {
    if (activeResizeControl == 0 || Event.current.type != EventType.Layout) {
      return;
    }
    if (resizeFocusLost) {
      CancelWindowResize();
      return;
    }
    var delta = ResizePointer() - resizeStartMouse;
    windowRect = new Rect(resizeStartRect.x, resizeStartRect.y,
        LogPresentation.ResizeAxis(resizeStartRect.width, delta.x, MinimumConsoleWidth, Screen.width),
        LogPresentation.ResizeAxis(resizeStartRect.height, delta.y, MinimumConsoleHeight, Screen.height));
    if (resizeReleased || !Input.GetMouseButton(0)) {
      CancelWindowResize();
    }
  }

  void OnApplicationFocus(bool focused) {
    if (!focused && activeResizeControl != 0) {
      resizeFocusLost = true;
    }
  }

  void SaveWindowSession() {
    if (windowGeometryInitialized) {
      savedWindowX = windowRect.x;
      savedWindowY = windowRect.y;
      savedWindowWidth = windowRect.width;
      savedWindowHeight = windowRect.height;
    }
    try {
      ConfigAccessor.WriteFieldsFromType(
          typeof(ConsoleUI), this, group: StdPersistentGroups.SessionGroup);
    } catch (Exception ex) {
      Debug.LogWarningFormat("LogConsoleEnhanced could not save session settings: {0}", ex.Message);
    }
  }

  void CancelWindowResize() {
    if (activeResizeControl != 0 && GUIUtility.hotControl == activeResizeControl) {
      GUIUtility.hotControl = 0;
    }
    activeResizeControl = 0;
    resizeReleased = false;
    resizeFocusLost = false;
  }

  // Handle the grip before any GUILayout controls or title-bar dragging see the event.
  void DrawResizeHandle(int id) {
    var handle = new Rect(windowRect.width - ResizeHandleSize - 2,
        windowRect.height - ResizeHandleSize - 2, ResizeHandleSize, ResizeHandleSize);
    var e = Event.current;
    if (e.type == EventType.MouseDown && e.button == 0 && handle.Contains(e.mousePosition)) {
      activeResizeControl = id;
      resizeReleased = false;
      resizeFocusLost = false;
      GUIUtility.hotControl = id;
      resizeStartMouse = ResizePointer();
      resizeStartRect = windowRect;
      e.Use();
    } else if (activeResizeControl == id && e.type == EventType.MouseDrag) {
      e.Use();
    } else if (activeResizeControl == id && e.type == EventType.MouseUp && e.button == 0) {
      resizeReleased = true;
      e.Use();
    } else if (e.type == EventType.Repaint) {
      var gripStyle = new GUIStyle(GUI.skin.label) {
          alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold
      };
      gripStyle.Draw(handle, new GUIContent("///"), false, false, false, false);
    }
  }

  void PreparePresentationStyles() {
    LogRecordStyle = new GUIStyle(GUI.skin.box) {
        alignment = TextAnchor.UpperLeft, wordWrap = false, richText = false
    };
    lineStyle = new GUIStyle(LogRecordStyle) {
        padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0),
        clipping = TextClipping.Clip
    };
    lineStyle.normal.background = null;
    lineStyle.normal.textColor = Color.white;
    matchStyle = new GUIStyle(lineStyle);
    matchStyle.normal.textColor = Color.black;
  }

  GUIStyle GetConsoleWindowStyle(bool forceOpaque = false) {
    if (!solidBackground && !forceOpaque) {
      return GUI.skin.window;
    }
    var color = solidBackgroundColor;
    color.a = 1f;
    if (solidTexture == null || solidTextureColor != color) {
      if (solidTexture != null) {
        UnityEngine.Object.Destroy(solidTexture);
      }
      solidTextureColor = color;
      solidTexture = new Texture2D(1, 1);
      solidTexture.hideFlags = HideFlags.HideAndDontSave;
      solidTexture.SetPixel(0, 0, color);
      solidTexture.Apply();
    }
    var style = new GUIStyle(GUI.skin.window);
    style.border = new RectOffset(0, 0, 0, 0);
    foreach (var state in new[] { style.normal, style.hover, style.active, style.focused,
        style.onNormal, style.onHover, style.onActive, style.onFocused }) {
      state.background = solidTexture;
    }
    return style;
  }

  void ReleasePresentationResources() {
    if (solidTexture != null) {
      UnityEngine.Object.Destroy(solidTexture);
      solidTexture = null;
    }
  }

  /// <summary>Measure and render plain text; literal markup in log messages is never interpreted.</summary>
  void DrawLogRow(LogRecord log) {
    var expanded = selectedLogRecordId == log.srcLog.id;
    var title = (exportSelectedIds.Contains(log.srcLog.id) ? "[*] " : "") + log.MakeTitle();
    var context = string.Concat(activeFilters.Select(term => LogPresentation.Context(
        log.srcLog, title, term, quickFilterSearchStackTrace, quickFilterSearchAssemblies)).Distinct());
    var text = expanded
        ? LogPresentation.NormalizeLineEndings(title + context + ":\n" + log.srcLog.stackTrace)
        : LogPresentation.SingleLine(title + context);
    var lines = text.Split('\n');
    var lineHeight = Math.Max(1f, lineStyle.lineHeight);
    var width = 1f;
    foreach (var line in lines) {
      width = Math.Max(width, lineStyle.CalcSize(new GUIContent(line)).x);
    }
    var row = GUILayoutUtility.GetRect(width + LogRecordStyle.padding.horizontal + 4,
        lines.Length * lineHeight + LogRecordStyle.padding.vertical + 2,
        LogRecordStyle, GUILayout.ExpandWidth(true));
    var e = Event.current;
    if (e.type == EventType.MouseDown && e.button == 0 && row.Contains(e.mousePosition)) {
      var id = log.srcLog.id;
      if (e.control || e.command) guiActions.Add(() => {
        if (!exportSelectedIds.Add(id)) exportSelectedIds.Remove(id);
        exportRefreshPending = true;
      });
      else guiActions.Add(() => GuiActionSelectLog(expanded ? -1 : id));
      e.Use();
    }
    if (e.type != EventType.Repaint) {
      return;
    }
    LogRecordStyle.Draw(row, GUIContent.none, false, false, false, false);
    var left = row.x + LogRecordStyle.padding.left;
    var top = row.y + LogRecordStyle.padding.top;
    var available = Math.Max(1f, row.width - LogRecordStyle.padding.horizontal);
    using (new GuiColorScope(contentColor: GetLogTypeColor(log.srcLog.type))) {
      foreach (var line in lines) {
        var lineRect = new Rect(left, top, available, lineHeight);
        var content = new GUIContent(line);
        lineStyle.Draw(lineRect, content, false, false, false, false);
        if (!EffectiveHighlightMatches) {
          top += lineHeight;
          continue;
        }
        foreach (var match in LogPresentation.FindAllMatches(line, activeFilters)) {
          var before = lineStyle.GetCursorPixelPosition(lineRect, content, match.start).x;
          var through = lineStyle.GetCursorPixelPosition(
              lineRect, content, match.start + match.length).x;
          var highlight = new Rect(before, top, Math.Max(1, through - before), lineHeight);
          var previousColor = GUI.color;
          var previousContentColor = GUI.contentColor;
          try {
            GUI.color = filterHighlightColor;
            GUI.DrawTexture(highlight, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.contentColor = Color.white;
            var luminance = 0.2126f * filterHighlightColor.r + 0.7152f * filterHighlightColor.g
                + 0.0722f * filterHighlightColor.b;
            matchStyle.normal.textColor = luminance >= 0.5f && filterHighlightColor.a >= 0.55f
                ? Color.black : Color.white;
            var matchedText = line.Substring(match.start, match.length);
            var textRect = highlight;
            textRect.width = Math.Max(textRect.width, matchStyle.CalcSize(new GUIContent(matchedText)).x);
            matchStyle.Draw(textRect, new GUIContent(matchedText), false, false, false, false);
          } finally {
            GUI.color = previousColor;
            GUI.contentColor = previousContentColor;
          }
        }
        top += lineHeight;
      }
    }
  }
}

} // namespace KSPDev.LogConsoleEnhanced
