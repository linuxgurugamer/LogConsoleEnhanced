// Separate archive selector; selections are shared with Export Data.
using System;
using System.Linq;
using UnityEngine;
using ClickThroughFix;

namespace KSPDev.LogConsoleEnhanced {

sealed partial class ConsoleUI {
  const int ArchiveWindowId = 19450513;
  const float MinimumArchiveWidth = 420f;
  const float MinimumArchiveHeight = 260f;
  bool archiveWindowOpen, archiveWindowGeometryInitialized;
  Rect archiveWindowRect;
  Vector2 archiveWindowScroll;
  string exportArchiveStatus = "";

  void GuiActionOpenArchiveWindow() {
    if (!exportWindowOpen || !exportZip || ExportBusy) return;
    if (archiveWindowOpen) {
      GUI.BringWindowToFront(ArchiveWindowId);
      return;
    }
    if (!archiveWindowGeometryInitialized) {
      float width = Math.Max(300f, Math.Min(680f, Screen.width - 2f * Margin));
      float height = Math.Max(220f, Math.Min(540f, Screen.height - 2f * Margin));
      archiveWindowRect = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
      archiveWindowScroll = Vector2.zero;
      archiveWindowGeometryInitialized = true;
    }
    RefreshArchiveChoices();
    archiveWindowOpen = true;
  }

  void GuiActionCloseArchiveWindow() {
    archiveWindowOpen = false;
    if (activeResizeWindow == ArchiveWindowId) CancelWindowResize();
    if (anywhereDragWindow == ArchiveWindowId) CancelAnywhereWindowDrag();
  }

  void DrawArchiveWindow() {
    var oldColor = GUI.color;
    var oldBackground = GUI.backgroundColor;
    try {
      if (solidBackground) {
        GUI.color = new Color(oldColor.r, oldColor.g, oldColor.b, 1f);
        GUI.backgroundColor = Color.white;
      }
      ClickThruBlocker.GUIWindow(ArchiveWindowId, archiveWindowRect,
          GUIArchiveWindow, "Select Archives", GetConsoleWindowStyle());
    } finally {
      GUI.color = oldColor;
      GUI.backgroundColor = oldBackground;
    }
  }

  void GUIArchiveWindow(int id) {
    var resizeId = GUIUtility.GetControlID(ArchiveWindowId + 100, FocusType.Passive);
    DrawResizeHandle(resizeId, ArchiveWindowId, archiveWindowRect);
    int dragControl = HandleAnywhereWindowDrag(id, archiveWindowRect, explicitLeftTitle: true);
    try {
      var textStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
      var bounds = new Rect(8, LogPresentation.ExportHeaderHeight,
          Math.Max(1f, archiveWindowRect.width - 16f),
          Math.Max(1f, archiveWindowRect.height - LogPresentation.ExportHeaderHeight - LogPresentation.ExportFooterHeight));
      GUILayout.BeginArea(bounds);
      try {
        archiveWindowScroll = GUILayout.BeginScrollView(archiveWindowScroll, GUILayout.ExpandHeight(true));
        try { DrawArchiveOptions(textStyle); }
        finally { GUILayout.EndScrollView(); }
      } finally { GUILayout.EndArea(); }

      // Fixed footer, separate from the scrolling list and clear of the resize grip.
      float buttonWidth = Math.Min(120f, Math.Max(1f, archiveWindowRect.width - 2f * (ResizeHandleSize + 6f)));
      var done = new Rect((archiveWindowRect.width - buttonWidth) / 2f,
          archiveWindowRect.height - LogPresentation.ExportFooterHeight + 5f, buttonWidth, 26f);
      if (GUI.Button(done, "Done")) guiActions.Add(GuiActionCloseArchiveWindow);
    } finally {
      TryStartAnywhereWindowDrag(id, dragControl, archiveWindowRect, 0);
    }
  }

  void DrawArchiveMode(ArchiveExportMode candidate, string label, ArchiveExportMode effective) {
    bool previousEnabled = GUI.enabled;
    try {
      GUI.enabled = previousEnabled && !(candidate == ArchiveExportMode.Raw && exportRedact);
      bool selected = candidate == effective;
      if (GUILayout.Toggle(selected, label) != selected)
        guiActions.Add(() => SetArchiveMode(candidate));
    } finally { GUI.enabled = previousEnabled; }
  }

  void DrawArchiveOptions(GUIStyle textStyle) {
    var mode = EffectiveArchiveMode;
    using (new GUILayout.HorizontalScope()) {
      DrawArchiveMode(ArchiveExportMode.Exclude, "Exclude archives", mode);
      DrawArchiveMode(ArchiveExportMode.Raw, "Include raw archives", mode);
      DrawArchiveMode(ArchiveExportMode.Redacted, "Include redacted archives", mode);
    }
    if (exportRedact)
      GUILayout.Label("Raw archives are unavailable while report redaction is enabled.", textStyle);
    if (mode == ArchiveExportMode.Exclude)
      GUILayout.Label("No archives will be exported. Your selections are preserved.", textStyle);
    else if (mode == ArchiveExportMode.Redacted)
      GUILayout.Label("Selected UTF-8 logs will be copied with best-effort path redaction. Originals are unchanged.", textStyle);
    else
      GUILayout.Label("Selected logs will be copied verbatim and may contain private data.", textStyle);
    if (GUILayout.Button("Refresh archives")) guiActions.Add(RefreshArchiveChoices);
    if (!string.IsNullOrEmpty(exportArchiveStatus)) GUILayout.Label(exportArchiveStatus, textStyle);
    bool previousEnabled = GUI.enabled;
    try {
      GUI.enabled = previousEnabled && CanSelectArchives;
      using (new GUILayout.HorizontalScope()) {
        if (GUILayout.Button("Select current archives")) guiActions.Add(SelectCurrentArchives);
        if (GUILayout.Button("Select all archives")) guiActions.Add(SelectAllArchives);
        if (GUILayout.Button("Clear archive selection")) guiActions.Add(ClearArchiveSelection);
      }
      using (new GUILayout.VerticalScope(GUI.skin.box)) {
        foreach (string archive in exportArchiveChoices) {
          bool marked = exportArchiveNames.Contains(archive);
          bool current = exportCurrentArchives.Contains(archive);
          if (GUILayout.Toggle(marked, archive + (current ? " [current]" : "")) != marked) guiActions.Add(() => {
            if (!CanSelectArchives) return;
            exportSelectCurrentArchives = false;
            if (!exportArchiveNames.Add(archive)) exportArchiveNames.Remove(archive);
          });
        }
      }
    } finally {
      GUI.enabled = previousEnabled;
    }
    GUILayout.Label(string.Format("{0:N0} selected / {1:N0} available", exportArchiveNames.Count, exportArchiveChoices.Length), textStyle);
    if (exportCurrentArchives.Length == 0) GUILayout.Label("No current log files in the archive directory.", textStyle);
    if (exportArchiveChoices.Length == 0) GUILayout.Label("No archives found.");
    if (exportSelectCurrentArchives) GUILayout.Label("Current archives selected by default.", textStyle);
  }
}
}
