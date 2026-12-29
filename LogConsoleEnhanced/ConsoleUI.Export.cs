// Shared export setup, snapshot preview and file output.
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using ClickThroughFix;

namespace KSPDev.LogConsoleEnhanced {

sealed partial class ConsoleUI {
  const int ExportWindowId = 19450512;
  static readonly string[] exportSources = { "Log Console", "Exception Detector", "Notes2Log" };
  static readonly string[] exportFormats = {
      "LOG", "TXT", "CSV", "TSV", "JSON", "HTML", "Markdown"
  };
  bool exportWindowOpen, exportRefreshPending;
  bool exportZip, exportExtraSources, exportRawLogs, exportConfig, exportSystem;
  bool exportRedact = true;
  bool exportMmLogs, exportMmCache, exportCurrentSave, exportConfirmRaw;
  bool openExportFolderAfterExport, runningOpenExportFolder;
  static bool IsWindowsExportHost { get { return Environment.OSVersion.Platform == PlatformID.Win32NT; } }

  void SetOpenExportFolderAfterExport(bool value) {
    if (!IsWindowsExportHost) return;
    openExportFolderAfterExport = value;
    try { SaveExportPresets(); }
    catch (Exception ex) { exportStatus = "Export folder preference could not be saved: " + ex.Message; }
  }

  void OpenCompletedExportFolder(string path) {
    if (!runningOpenExportFolder || !IsWindowsExportHost) return;
    try {
      string folder = Path.GetDirectoryName(Path.GetFullPath(path));
      if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(folder);
      string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
      var start = new System.Diagnostics.ProcessStartInfo(explorer, "\"" + folder + "\"") {
        UseShellExecute = false
      };
      using (var process = System.Diagnostics.Process.Start(start)) { }
    } catch (Exception ex) {
      // Opening Explorer is optional; a successful file export remains successful.
      exportStatus += " | Could not open export folder: " + ex.Message;
    }
  }
  bool exportAnnotations, exportRate, exportRules;
  readonly HashSet<int> exportSelectedIds = new HashSet<int>();
  readonly HashSet<string> exportArchiveNames = new HashSet<string>(StringComparer.Ordinal);
  string[] exportArchiveChoices = new string[0];
  string[] exportCurrentArchives = new string[0];
  bool exportSelectCurrentArchives = true;
  ArchiveExportMode exportArchiveMode = ArchiveExportMode.Raw;
  ArchiveExportMode EffectiveArchiveMode {
    get { return ArchiveExportPolicy.Effective(exportArchiveMode, exportRedact); }
  }
  bool CanSelectArchives {
    get { return exportZip && EffectiveArchiveMode != ArchiveExportMode.Exclude; }
  }
  void SetArchiveMode(ArchiveExportMode mode) {
    if (!exportZip || (mode == ArchiveExportMode.Raw && exportRedact)) return;
    exportArchiveMode = mode;
  }
  DateTime? lastConsoleExportUtc, runningConsoleExportUtc;
  long exportBytes, exportByteTotal;
  void SetExportStage(string stage) {
    Interlocked.Exchange(ref exportBytes, 0); Interlocked.Exchange(ref exportByteTotal, 0);
    exportStage = stage;
  }
  void RefreshArchiveChoices() {
    if (!exportZip) return;
    try {
      string root = KSPUtil.ApplicationRootPath;
      var active = diskLogAggregator.ActiveLogPaths();
      exportArchiveStatus = "";
      exportArchiveChoices = ExportAttachments.Archives(root, active, includeActive: true);
      exportCurrentArchives = ExportAttachments.CurrentArchives(root, active, exportArchiveChoices);
      if (exportSelectCurrentArchives) {
        exportArchiveNames.Clear();
        exportArchiveNames.UnionWith(exportCurrentArchives);
      } else {
        exportArchiveNames.IntersectWith(exportArchiveChoices);
      }
    } catch (Exception ex) {
      exportArchiveChoices = exportCurrentArchives = new string[0];
      // Preserve marks if listing fails transiently. The exporter validates paths independently.
      exportArchiveStatus = "Archive listing failed: " + ex.Message;
      exportStatus = exportArchiveStatus;
    }
  }

  void SelectCurrentArchives() {
    if (!CanSelectArchives) return;
    exportSelectCurrentArchives = true;
    RefreshArchiveChoices();
  }

  void SelectAllArchives() {
    if (!CanSelectArchives) return;
    exportSelectCurrentArchives = false;
    RefreshArchiveChoices();
    exportArchiveNames.UnionWith(exportArchiveChoices);
  }

  void ClearArchiveSelection() {
    if (!CanSelectArchives) return;
    exportSelectCurrentArchives = false;
    exportArchiveNames.Clear();
  }

  // Redaction suppresses raw attachments without discarding the user's archive selection.
  void SetExportArchiveOptions(bool zip, bool redact) {
    bool wasZip = exportZip;
    exportZip = zip;
    exportRedact = redact;
    if (redact) {
      exportRawLogs = exportConfig = false;
      exportMmLogs = exportMmCache = exportCurrentSave = false;
    }
    if (!zip) GuiActionCloseArchiveWindow();
    if (zip && !wasZip) RefreshArchiveChoices();
  }

  IEnumerable<ExportRecord> ExportNotes(int scope) {
    bool legacy;
    var saved = notesLoaded ? notes : NotesStorage.Load(out legacy);
    return ExportCapture.Notes(saved, selectedNote, noteTitle, noteBody, scope);
  }
  ExportSnapshot CaptureIssues(DateTime now, bool applyOptions) {
    double rate; string rules;
    var issues = exceptionMonitor.Snapshot(out rate, out rules);
    long minimum = 1;
    if (applyOptions && (!long.TryParse(exportMinimumCount, out minimum) || minimum < 1))
      throw new ArgumentException("Enter a positive minimum occurrence count.");
    IEnumerable<ExportRecord> rows = issues.Select(i => ExportCapture.Issue(i.Severity, i.Count, i.Source, i.Message, i.Stack));
    if (applyOptions) rows = ExportSelection.Issues(rows, minimum, exportIssueSort, exportIssueSummary);
    return new ExportSnapshot(ExportSource.Exceptions, now, "Tracked distinct issues | Exceptions/sec (10s): " + rate.ToString("F1"),
        rows.Concat(ExportCapture.IssueMetadata(rate, rules, exportRate, exportRules)));
  }
  CancellationTokenSource exportCancellation;
  Task<string> exportTask;
  int exportWritten, exportTotal;
  volatile string exportStage = "";
  ExportPreset runningExportPreset;
  bool ExportBusy { get { return exportTask != null; } }
  void PollExportJob() {
    if (exportTask == null || !exportTask.IsCompleted) return;
    try {
      string path = exportTask.GetAwaiter().GetResult();
      exportStatus = "Export completed: " + path;
      try {
        if (!runningSimpleDiagnostic) {
          lastExportPreset = runningExportPreset;
          if (runningConsoleExportUtc.HasValue) lastConsoleExportUtc = runningConsoleExportUtc;
          exportRefreshPending = true;
          SaveExportPresets();
        }
      }
      catch (Exception ex) { exportStatus += " | Preset save failed: " + ex.Message; }
      OpenCompletedExportFolder(path);
    } catch (OperationCanceledException) { exportStatus = "Export cancelled."; }
    catch (Exception ex) { exportStatus = "Export failed: " + ex.Message; }
    finally {
      if (runningSimpleDiagnostic) { simpleDiagnosticStatus = exportStatus; simpleConfirmation = false; simpleResultPending = !simpleWindowOpen; }
      runningSimpleDiagnostic = false;
      exportTask = null; exportCancellation.Dispose(); exportCancellation = null; runningExportPreset = null; runningConsoleExportUtc = null; runningOpenExportFolder = false;
    }
  }
  Rect exportWindowRect;
  float exportOptionsHeight;
  Vector2 exportScroll;
  ExportSource exportSource;
  ExportFormat exportFormat;
  string exportFileStem = "", exportStatus = "";
  ExportSnapshot exportSnapshot;
  ExportScope exportScope = ExportScope.Filtered;
  int exportSeverityMask = 63;
  ExportFields exportFields = ExportFields.All;
  string exportRecent = "100", exportFrom = "", exportTo = "";
  Vector2 exportOptionsScroll;
  int exportNoteScope, exportIssueSort;
  bool exportIssueSummary;
  string exportMinimumCount = "1";
  static readonly string[] exportScopes = { "Filtered", "All retained", "Current page", "Selected rows", "Recent", "Time range", "Since last export" };
  ExportRequest BuildExportRequest() {
    int recent = 100;
    DateTime from, to;
    DateTime? start = null, end = null;
    var scope = exportSource == ExportSource.Console ? exportScope : ExportScope.All;
    if (scope == ExportScope.Recent && (!int.TryParse(exportRecent, out recent) || recent < 1))
      throw new ArgumentException("Enter a positive recent record count.");
    if (scope == ExportScope.TimeRange) {
      if (!DateTime.TryParseExact(exportFrom, "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out from)
          || !DateTime.TryParseExact(exportTo, "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out to))
        throw new ArgumentException("Use yyyy-MM-dd HH:mm:ss for both local times.");
      start = from; end = to;
    }
    if (scope == ExportScope.SinceLastExport) start = lastConsoleExportUtc;
    // Filename validation is independent of record preview.
    return new ExportRequest(exportSource, exportFormat, "Preview", scope, exportSeverityMask, exportFields, recent, start, end);
  }

  void GuiActionOpenExportWindow() {
    GuiActionAcceptQuickFilter();
    GUI.FocusControl(null);
    if (ExportBusy) {
      if (runningSimpleDiagnostic) RequestSimpleDiagnostics();
      else exportWindowOpen = true;
      return;
    }
    if (exportWindowOpen) {
      var source = DiagnosticTabModel.ExportSourceForTab(consoleTab);
      if (exportSource != source) {
        exportSource = source;
        exportRefreshPending = true;
        exportScroll = Vector2.zero;
      }
      return;
    }
    GuiActionCloseArchiveWindow();
    archiveWindowGeometryInitialized = false;
    exportArchiveStatus = "";
    // Match the active tab without affecting its selection or ongoing capture.
    exportSource = DiagnosticTabModel.ExportSourceForTab(consoleTab);
    exportFormat = ExportFormat.Log;
    exportRedact = true;
    exportZip = exportExtraSources = exportRawLogs = exportConfig = exportSystem = false;
    exportMmLogs = exportMmCache = exportCurrentSave = exportConfirmRaw = false;
    exportScope = ExportScope.Filtered;
    exportSeverityMask = 63;
    exportFields = ExportFields.All;
    exportRecent = "100";
    exportNoteScope = exportIssueSort = 0;
    exportIssueSummary = exportAnnotations = exportRate = exportRules = false;
    exportArchiveNames.Clear();
    exportArchiveChoices = exportCurrentArchives = new string[0];
    exportSelectCurrentArchives = true;
    exportArchiveMode = ArchiveExportMode.Raw;
    exportMinimumCount = "1";
    exportFrom = DateTime.Now.AddHours(-1).ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
    exportTo = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
    LoadExportPresets();
    if (lastExportPreset != null) {
      ApplyExportPreset(lastExportPreset);
      // Keep the active tab as the initial data source.
      exportSource = DiagnosticTabModel.ExportSourceForTab(consoleTab);
    }
    RefreshArchiveChoices();
    exportOptionsScroll = Vector2.zero;
    exportFileStem = ExportRequest.DefaultFileStem(DateTime.Now);
    exportSnapshot = null;
    exportScroll = Vector2.zero;
    float width = Math.Max(300, Math.Min(650, Screen.width - 2 * Margin));
    float height = Math.Max(LogPresentation.ExportMinimumHeight(LogPresentation.ExportMinOptionsHeight),
        Math.Min(720, Screen.height - 2 * Margin));
    // Initial split; the divider can change it. The window resize grip
    // still changes only the preview height.
    exportOptionsHeight = LogPresentation.ExportInitialOptionsHeight(height);
    height = Math.Max(height, LogPresentation.ExportMinimumHeight(exportOptionsHeight));
    exportWindowRect = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2,
        width, height);
    exportRefreshPending = true;
    exportWindowOpen = true;
  }

  void GuiActionCloseExportWindow() {
    GuiActionCloseArchiveWindow();
    exportWindowOpen = false;
    exportConfirmRaw = false;
    if (activeResizeWindow == ExportWindowId) CancelWindowResize();
    if (anywhereDragWindow == ExportWindowId) CancelAnywhereWindowDrag();
    exportRefreshPending = false;
    exportSnapshot = null;
  }

  // Called only during the main window's Layout pass, after UpdateLogsView().
  void RefreshExportPreviewIfNeeded() {
    if (!exportWindowOpen || !exportRefreshPending) return;
    exportRefreshPending = false;
    exportSnapshot = null;
    try {
      var request = BuildExportRequest();
      var capturedAt = DateTime.UtcNow;
      switch (exportSource) {
        case ExportSource.Console:
          var rows = filteredLogs.AsEnumerable();
          switch (request.Scope) {
            case ExportScope.All:
            case ExportScope.Recent:
            case ExportScope.TimeRange:
            case ExportScope.SinceLastExport: rows = logsToShow; break;
            case ExportScope.Page: rows = filteredLogs.Skip(logPage * LogsPerPage).Take(LogsPerPage); break;
            case ExportScope.Selected: rows = ExportSelection.SelectedLogs(logsToShow, exportSelectedIds, selectedLogRecordId); break;
          }
          string context = logShowingModes[(int)logShowMode]
              + (logUpdateIsPaused ? " (paused)" : " (live)") + " | " + request.Scope;
          if (request.Scope == ExportScope.Filtered || request.Scope == ExportScope.Page) {
            if (activeFilters.Length > 0) context += " | Filters: " + string.Join(", ", activeFilters);
          }
          exportSnapshot = new ExportSnapshot(exportSource, capturedAt, context, rows.Select(ExportCapture.Log));
          break;
        case ExportSource.Exceptions:
          exportSnapshot = CaptureIssues(capturedAt, true);
          break;
        case ExportSource.Notes:
          // Load a temporary list if Notes2Log has not been opened; do not alter editor state.
          bool legacy;
          var saved = notesLoaded ? notes : NotesStorage.Load(out legacy);
          exportSnapshot = new ExportSnapshot(exportSource, capturedAt,
              "Notes: " + new[] { "All saved + changed draft", "Saved only", "Selected saved note", "Current editor" }[exportNoteScope],
              ExportCapture.Notes(saved, selectedNote, noteTitle, noteBody, exportNoteScope));
          break;
      }
      exportSnapshot = ExportSelection.Apply(exportSnapshot, request);
      if (exportSource == ExportSource.Console && exportAnnotations)
        exportSnapshot = ExportSelection.Annotate(exportSnapshot, ExportNotes(0));
    } catch (Exception ex) {
      exportSnapshot = null;
      exportStatus = "Could not prepare preview: " + ex.Message;
    }
  }

  void GuiActionRequestExport() {
    if (ExportBusy || exportRefreshPending || exportSnapshot == null) return;
    if (exportZip && !exportRedact && (exportRawLogs || exportConfig || exportMmLogs
        || exportMmCache || exportCurrentSave || EffectiveArchiveMode == ArchiveExportMode.Raw)) {
      GuiActionCloseArchiveWindow();
      exportConfirmRaw = true;
      return;
    }
    GuiActionWriteExport();
  }

  void GuiActionWriteExport() {
    exportConfirmRaw = false;
    if (ExportBusy || exportRefreshPending || exportSnapshot == null) return;
    try {
      var options = BuildExportRequest();
      var request = new ExportRequest(options.Source, options.Format, exportFileStem,
          options.Scope, options.SeverityMask, options.Fields, options.RecentCount, options.From, options.To);
      string directory = Path.Combine(KSPUtil.ApplicationRootPath, "Logs/LogConsoleEnhanced/Exports");
      var reports = new System.Collections.Generic.List<ExportSnapshot> { exportSnapshot };
      if (exportZip) {
        if (exportExtraSources) {
          var now = DateTime.UtcNow;
          if (exportSource != ExportSource.Console)
            {
              var console = new ExportSnapshot(ExportSource.Console, now, "All retained rows", logsToShow.Select(ExportCapture.Log));
              reports.Add(exportAnnotations ? ExportSelection.Annotate(console, ExportNotes(0)) : console);
            }
          if (exportSource != ExportSource.Exceptions) {
            reports.Add(CaptureIssues(now, false));
          }
          if (exportSource != ExportSource.Notes) {
            bool legacy;
            var saved = notesLoaded ? notes : NotesStorage.Load(out legacy);
            reports.Add(new ExportSnapshot(ExportSource.Notes, now, "Saved notes only", ExportCapture.Notes(saved, selectedNote, noteTitle, noteBody, 1)));
          }
        }
      }
      string root = KSPUtil.ApplicationRootPath;
      bool zip = exportZip, redact = exportRedact, raw = exportRawLogs, config = exportConfig, system = exportSystem;
      var extras = new DiagnosticExtras(exportMmLogs, exportMmCache, exportCurrentSave,
          exportCurrentSave ? CurrentSaveFolder() : null);
      runningSimpleDiagnostic = false;
      runningExportPreset = CaptureExportPreset("");
      runningOpenExportFolder = IsWindowsExportHost && openExportFolderAfterExport;
      runningConsoleExportUtc = exportSource == ExportSource.Console
          ? ExportSelection.Watermark(exportSnapshot, lastConsoleExportUtc) : null;
      // Current-session mode follows the current writers if the logs rotated.
      var archiveMode = EffectiveArchiveMode;
      if (zip && archiveMode != ArchiveExportMode.Exclude && exportSelectCurrentArchives) RefreshArchiveChoices();
      string[] archives = zip && archiveMode != ArchiveExportMode.Exclude ? exportArchiveNames.ToArray() : new string[0];
      string[] activeArchives = archives.Length > 0 ? diskLogAggregator.ActiveLogPaths() : new string[0];
      if (archives.Length > 0 && ExportAttachments.CurrentArchives(root, activeArchives, archives).Length > 0)
        diskLogAggregator.FlushBufferedLogs();
      GuiActionCloseArchiveWindow();
      if (activeResizeWindow == ExportWindowId && resizeIsExportSplitter) CancelWindowResize();
      exportCancellation = new CancellationTokenSource();
      var token = exportCancellation.Token;
      exportWritten = 0; exportTotal = reports.Sum(r => r.Records.Count(x => !x.Severity.HasValue || (request.SeverityMask & (1 << (int)x.Severity.Value)) != 0));
      SetExportStage("Preparing export");
      exportTask = Task.Run(() => {
        var detached = redact ? reports.Select(r => ExportPrivacy.Apply(r, root, token)).ToList() : reports;
        Action tick = () => Interlocked.Increment(ref exportWritten);
        if (zip) return DiagnosticPackage.Save(directory, root, detached, request, raw, config, system, token, tick, SetExportStage, redact, archives, activeArchives,
            (copied, total) => { Interlocked.Exchange(ref exportByteTotal, total); Interlocked.Exchange(ref exportBytes, copied); }, includeActiveArchives: true, archiveMode: archiveMode, extras: extras);
        SetExportStage("Writing report");
        return ExportWriter.Save(directory, detached[0], request, token, tick);
      }, token);
      exportStatus = "Export started.";
    } catch (Exception ex) {
      exportStatus = "Export failed: " + ex.Message;
    }
  }

  void DrawExportWindow() {
    var oldColor = GUI.color;
    var oldBackground = GUI.backgroundColor;
    try {
      // Match the main console's background setting and preserve the normal skin
      // and GUI alpha when solid backgrounds are disabled.
      if (solidBackground) {
        GUI.color = new Color(oldColor.r, oldColor.g, oldColor.b, 1f);
        GUI.backgroundColor = Color.white;
      }
      var style = GetConsoleWindowStyle();
      // Explicit geometry is owned by our screen-space drag and resize tracking.
      // Do not overwrite that position with Unity's cached window return value.
      ClickThruBlocker.GUIWindow(ExportWindowId, exportWindowRect,
          GUIExportWindow, "Advanced Export", style);
    } finally {
      GUI.color = oldColor;
      GUI.backgroundColor = oldBackground;
    }
  }

  void GUIExportWindow(int id) {
    var resizeId = GUIUtility.GetControlID(ExportWindowId + 100, FocusType.Passive);
    DrawResizeHandle(resizeId, ExportWindowId, exportWindowRect);
    // Allocate both resize IDs before dynamic controls on every GUI pass.
    var splitterId = GUIUtility.GetControlID(ExportWindowId + 300, FocusType.Passive);
    float width = Math.Max(1, exportWindowRect.width - 16);
    float splitterTop = LogPresentation.ExportHeaderHeight + exportOptionsHeight;
    var splitter = new Rect(8, splitterTop, width, LogPresentation.ExportSplitterHeight);
    if (!ExportBusy && !exportConfirmRaw) DrawExportSplitter(splitterId, splitter);
    int dragControl = HandleAnywhereWindowDrag(id, exportWindowRect, explicitLeftTitle: true);
    try {
      var textStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
      float previewTop = splitterTop + LogPresentation.ExportSplitterHeight;
      float previewHeight = LogPresentation.ExportPreviewHeight(exportWindowRect.height, exportOptionsHeight);
      if (ExportBusy) {
        // Progress is clipped to the body; Cancel/Close use the same anchored footer.
        DrawExportProgress(new Rect(8, LogPresentation.ExportHeaderHeight, width,
            Math.Max(1, exportWindowRect.height - LogPresentation.ExportHeaderHeight
                - LogPresentation.ExportFooterHeight)), textStyle);
        DrawExportFooter(false);
      } else if (exportConfirmRaw) {
        DrawAdvancedRawConfirmation();
      } else {
        bool valid = DrawExportOptions(new Rect(8, LogPresentation.ExportHeaderHeight, width, exportOptionsHeight), textStyle);
        DrawExportPreview(new Rect(8, previewTop, width, previewHeight), textStyle);
        DrawExportFooter(valid);
      }
    } finally {
      // Controls have first refusal; the grip already handled resizing above.
      TryStartAnywhereWindowDrag(id, dragControl, exportWindowRect, 0);
    }
  }

  void DrawAdvancedRawConfirmation() {
    var style = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
    GUI.Label(new Rect(12, 30, exportWindowRect.width - 24, Math.Max(1, exportWindowRect.height - 80)),
        "Selected raw attachments may contain private data. A save is copied as-is from disk, without forcing a save. Review the ZIP before sharing. Continue?", style);
    float y = exportWindowRect.height - LogPresentation.ExportFooterHeight + 5;
    if (GUI.Button(new Rect(12, y, 130, 26), "Create raw ZIP")) guiActions.Add(GuiActionWriteExport);
    if (GUI.Button(new Rect(exportWindowRect.width - 142, y, 120, 26), "Cancel"))
      guiActions.Add(() => exportConfirmRaw = false);
  }

  // Shared resize ownership makes this mutually exclusive with window movement,
  // the corner grip, other windows' grips and interactive controls.
  void DrawExportSplitter(int control, Rect bounds) {
    var e = Event.current;
    bool hover = bounds.Contains(e.mousePosition);
    if (e.type == EventType.MouseDown && e.button == 0 && hover
        && activeResizeControl == 0 && anywhereDragWindow == 0 && GUIUtility.hotControl == 0) {
      activeResizeControl = control;
      activeResizeWindow = ExportWindowId;
      resizeIsExportSplitter = true;
      resizeReleased = resizeFocusLost = false;
      resizeStartMouse = ResizePointer();
      resizeStartRect = exportWindowRect;
      resizeStartOptionsHeight = exportOptionsHeight;
      GUIUtility.hotControl = control;
      GUI.BringWindowToFront(ExportWindowId);
      e.Use();
    } else if (activeResizeControl == control && resizeIsExportSplitter && e.type == EventType.MouseDrag) {
      e.Use();
    } else if (activeResizeControl == control && resizeIsExportSplitter
        && e.type == EventType.MouseUp && e.button == 0) {
      resizeReleased = true;
      e.Use();
    } else if (e.type == EventType.Repaint) {
      bool active = activeResizeControl == control && resizeIsExportSplitter;
      GUI.skin.button.Draw(bounds, GUIContent.none, hover, active, false, false);
      var grip = new GUIStyle(GUI.skin.label) {
          alignment = TextAnchor.MiddleCenter, fontSize = 10, fontStyle = FontStyle.Bold,
          padding = new RectOffset(0, 0, 0, 0)
      };
      grip.Draw(bounds, new GUIContent("•••"), false, false, false, false);
    }
  }

  void DrawExportProgress(Rect bounds, GUIStyle textStyle) {
    GUILayout.BeginArea(bounds);
    try {
      GUILayout.Label(exportStage, textStyle);
      GUILayout.Label(string.Format("Records processed: {0:N0} / {1:N0}", Volatile.Read(ref exportWritten), exportTotal));
      long totalBytes = Interlocked.Read(ref exportByteTotal);
      if (totalBytes > 0) {
        long copied = Interlocked.Read(ref exportBytes);
        GUILayout.Label(string.Format("Attachment bytes: {0:N0} / {1:N0} ({2:F1}%)", copied, totalBytes, 100.0 * copied / totalBytes));
      }
      GUILayout.Label("Writing in background. You may close the console; reopen Advanced Export or the Diagnostics toolbar to check status.", textStyle);
    } finally { GUILayout.EndArea(); }
  }

  bool DrawExportOptions(Rect bounds, GUIStyle textStyle) {
    GUILayout.BeginArea(bounds);
    try {
      exportOptionsScroll = GUILayout.BeginScrollView(exportOptionsScroll,
          GUILayout.ExpandHeight(true));
      try {
        GUILayout.Label("Data source");
        int source = GUILayout.SelectionGrid((int)exportSource, exportSources, exportSources.Length);
        if (source != (int)exportSource) guiActions.Add(() => {
          exportSource = (ExportSource)source;
          exportRefreshPending = true;
          exportScroll = Vector2.zero;
        });

        DrawExportPresets();
        if (exportSource == ExportSource.Console) {
          GUILayout.Label("Record scope");
          int scope = GUILayout.SelectionGrid((int)exportScope, exportScopes, 3);
          if (scope != (int)exportScope) guiActions.Add(() => { exportScope = (ExportScope)scope; exportRefreshPending = true; });
          if (exportScope == ExportScope.Selected) GUILayout.Label("Ctrl/Command-click console rows to mark across pages. " + exportSelectedIds.Count + " marked; if none, uses expanded row.", textStyle);
          if (exportScope == ExportScope.SinceLastExport) GUILayout.Label(lastConsoleExportUtc.HasValue
              ? "From last successful console export: " + lastConsoleExportUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")
              : "No watermark; all retained rows.", textStyle);
          bool annotations = GUILayout.Toggle(exportAnnotations, "Include saved notes and changed draft as annotations");
          if (annotations != exportAnnotations) guiActions.Add(() => { exportAnnotations = annotations; exportRefreshPending = true; });
          if (exportScope == ExportScope.Recent) {
            GUILayout.Label("Newest retained rows (before severity filtering)");
            string recent = GUILayout.TextField(exportRecent);
            if (recent != exportRecent) guiActions.Add(() => { exportRecent = recent; exportRefreshPending = true; });
          }
          if (exportScope == ExportScope.TimeRange) {
            GUILayout.Label("Local time range (yyyy-MM-dd HH:mm:ss)");
            string from = GUILayout.TextField(exportFrom), to = GUILayout.TextField(exportTo);
            if (from != exportFrom || to != exportTo) guiActions.Add(() => { exportFrom = from; exportTo = to; exportRefreshPending = true; });
          }
        }
        if (exportSource == ExportSource.Exceptions) {
          GUILayout.Label("Exception detail");
          bool rate = GUILayout.Toggle(exportRate, "Export rolling exception rate");
          bool rules = GUILayout.Toggle(exportRules, "Export detection rules and settings");
          if (rate != exportRate || rules != exportRules) guiActions.Add(() => { exportRate = rate; exportRules = rules; exportRefreshPending = true; });
          bool summary = GUILayout.Toggle(exportIssueSummary, "Summary only (omit stack traces)");
          if (summary != exportIssueSummary) guiActions.Add(() => { exportIssueSummary = summary; exportRefreshPending = true; });
          GUILayout.Label("Minimum occurrences");
          string minimum = GUILayout.TextField(exportMinimumCount);
          if (minimum != exportMinimumCount) guiActions.Add(() => { exportMinimumCount = minimum; exportRefreshPending = true; });
          GUILayout.Label("Sort issues");
          int sort = GUILayout.SelectionGrid(exportIssueSort, new[] { "Frequency", "Source / mod", "Severity" }, 3);
          if (sort != exportIssueSort) guiActions.Add(() => { exportIssueSort = sort; exportRefreshPending = true; });
        }
        if (exportSource == ExportSource.Notes) {
          GUILayout.Label("Notes scope");
          int notesScope = GUILayout.SelectionGrid(exportNoteScope, new[] { "Saved + draft", "Saved only", "Selected saved", "Current editor" }, 2);
          if (notesScope != exportNoteScope) guiActions.Add(() => { exportNoteScope = notesScope; exportRefreshPending = true; });
        }
        if (exportSource != ExportSource.Notes) {
          GUILayout.Label("Export severities");
          using (new GUILayout.HorizontalScope()) {
            foreach (ExportSeverity severity in Enum.GetValues(typeof(ExportSeverity))) {
              int bit = 1 << (int)severity;
              bool enabled = (exportSeverityMask & bit) != 0;
              if (GUILayout.Toggle(enabled, severity.ToString()) != enabled)
                guiActions.Add(() => { exportSeverityMask ^= bit; exportRefreshPending = true; });
            }
          }
        }
        GUILayout.Label("Include fields");
        var fieldValues = new[] { ExportFields.Severity, ExportFields.Times, ExportFields.Origin,
            ExportFields.Title, ExportFields.Message, ExportFields.Stack, ExportFields.Count, ExportFields.Id, ExportFields.Draft, ExportFields.Assemblies, ExportFields.Kind };
        const int fieldColumns = 4;
        // Reserve scrollbar and style margins; never let a narrow screen clip
        // a field name. The options scroll view can scroll horizontally if needed.
        var toggleStyle = GUI.skin.toggle;
        float reservedWidth = Math.Max(24f, GUI.skin.verticalScrollbar.fixedWidth
            + GUI.skin.verticalScrollbar.margin.horizontal) + fieldColumns * toggleStyle.margin.horizontal + 8f;
        float minColumnWidth = fieldValues.Max(field => toggleStyle.CalcSize(new GUIContent(field.ToString())).x);
        float columnWidth = Math.Max(minColumnWidth, Mathf.Floor((bounds.width - reservedWidth) / fieldColumns));
        var columnLayout = GUILayout.Width(columnWidth);
        for (int i = 0; i < fieldValues.Length; i += fieldColumns) {
          using (new GUILayout.HorizontalScope()) {
            for (int column = 0; column < fieldColumns; ++column) {
              int index = i + column;
              if (index >= fieldValues.Length) {
                GUILayout.Space(columnWidth);
                continue;
              }
              var field = fieldValues[index];
              bool enabled = (exportFields & field) != 0;
              if (GUILayout.Toggle(enabled, field.ToString(), columnLayout) != enabled)
                guiActions.Add(() => exportFields ^= field);
            }
          }
        }
        GUILayout.Label("Output format");
        int format = GUILayout.SelectionGrid((int)exportFormat, exportFormats, 4);
        if (format != (int)exportFormat)
          guiActions.Add(() => exportFormat = (ExportFormat)format);
        using (new GUILayout.HorizontalScope()) {
          GUILayout.Label("Filename:", MinSizeLayout);
          exportFileStem = GUILayout.TextField(exportFileStem);
          GUILayout.Label(exportZip ? ".zip" : ExportRequest.GetExtension(exportFormat), MinSizeLayout);
        }

        bool redact = GUILayout.Toggle(exportRedact, "Redact common filesystem paths (best effort)");
        bool zip = GUILayout.Toggle(exportZip, "Create diagnostic ZIP package");
        if (zip != exportZip || redact != exportRedact)
          guiActions.Add(() => SetExportArchiveOptions(zip, redact));
        if (exportZip) {
          if (GUILayout.Button("Select Archives...")) guiActions.Add(GuiActionOpenArchiveWindow);
          exportExtraSources = GUILayout.Toggle(exportExtraSources, "Include other sources (all retained issues/logs, saved notes)");
          exportSystem = GUILayout.Toggle(exportSystem, "Include system, installed mod inventory and loaded assemblies");
          bool attachmentEnabled = GUI.enabled;
          try {
            GUI.enabled = attachmentEnabled && !exportRedact;
            exportRawLogs = GUILayout.Toggle(exportRawLogs, "Include raw KSP.log / Player.log");
            exportMmLogs = GUILayout.Toggle(exportMmLogs, "Include ModuleManager logs");
            exportMmCache = GUILayout.Toggle(exportMmCache, "Include ModuleManager cache");
            exportConfig = GUILayout.Toggle(exportConfig, "Include game and mod settings");
            exportCurrentSave = GUILayout.Toggle(exportCurrentSave, "Include complete current save (on-disk files)");
          } finally { GUI.enabled = attachmentEnabled; }
          if (exportRedact) GUILayout.Label("Disable report redaction to select raw attachments.", textStyle);
          if (exportCurrentSave && string.IsNullOrEmpty(CurrentSaveFolder()))
            GUILayout.Label("No current save is loaded; the ZIP summary will record this.", textStyle);
          GUILayout.Label("Raw attachments are not filtered or redacted. Review before sharing.", textStyle);
        }
        bool valid = ExportRequest.IsValidFileStem(exportFileStem.Trim());
        GUILayout.Label(valid
            ? "Output file: " + (exportZip ? exportFileStem.Trim() + ".zip" : new ExportRequest(exportSource, exportFormat, exportFileStem).FileName)
            : "Enter a filename without a path, extension or reserved characters.", textStyle);
        GUILayout.Label("Destination: Logs/LogConsoleEnhanced/Exports/", textStyle);
        if (IsWindowsExportHost) {
          bool openFolder = GUILayout.Toggle(openExportFolderAfterExport, "Open export folder after export");
          if (openFolder != openExportFolderAfterExport)
            guiActions.Add(() => SetOpenExportFolderAfterExport(openFolder));
        }
        if (exportFormat == ExportFormat.Html || exportFormat == ExportFormat.Markdown)
          GUILayout.Label("Formatted report with selected fields and full multiline text.", textStyle);
        if (exportFormat == ExportFormat.Csv || exportFormat == ExportFormat.Tsv)
          GUILayout.Label("Spreadsheet exports contain raw log text; import as text to avoid formula interpretation.", textStyle);

        return valid;
      } finally { GUILayout.EndScrollView(); }
    } finally { GUILayout.EndArea(); }
  }

  void DrawExportPreview(Rect bounds, GUIStyle textStyle) {
    GUILayout.BeginArea(bounds, GUI.skin.box);
    try {
      GUILayout.Label("Export preview", new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold });
      exportScroll = GUILayout.BeginScrollView(exportScroll, GUILayout.ExpandHeight(true));
      try {
        if (exportStatus.Length > 0) GUILayout.Label(exportStatus, textStyle);
        if (exportSnapshot != null) {
          GUILayout.Label(exportSnapshot.Context, textStyle);
          GUILayout.Label(string.Format("{0:N0} records | Captured {1:yyyy-MM-dd HH:mm:ss} local",
              exportSnapshot.Records.Count, exportSnapshot.CapturedAtUtc.ToLocalTime()), textStyle);
          foreach (var record in exportSnapshot.Records.Take(8)) {
            string summary = exportRedact ? "Preview hidden while privacy redaction is enabled." : ExportSelection.Preview(record, exportFields);
            // Only truncate the on-screen sample. The snapshot retains complete text.
            if (summary.Length > 240) summary = summary.Substring(0, 240) + "…";
            GUILayout.Label(LogPresentation.SingleLine(summary), textStyle);
          }
          if (exportSnapshot.Records.Count > 8) GUILayout.Label("Showing the first 8 records.");
          if (exportSnapshot.Records.Count == 0) GUILayout.Label("No records in this snapshot.");
        }
      } finally {
        GUILayout.EndScrollView();
      }
    } finally { GUILayout.EndArea(); }
  }

  // Explicit window-local rectangles: never part of either scrolling area.
  // Equal left/right insets keep Export centered and leave the grip uncovered.
  void DrawExportFooter(bool valid) {
    const float inset = ResizeHandleSize + 6f;
    const float gap = 6f;
    const float buttonHeight = 26f;
    float width = exportWindowRect.width;
    float buttonWidth = Math.Max(1f, Math.Min(125f, (width - 2 * inset - 2 * gap) / 3f));
    float y = exportWindowRect.height - LogPresentation.ExportFooterHeight + 5f;
    var left = new Rect(inset, y, buttonWidth, buttonHeight);
    var center = new Rect((width - buttonWidth) / 2f, y, buttonWidth, buttonHeight);
    var right = new Rect(width - inset - buttonWidth, y, buttonWidth, buttonHeight);
    if (ExportBusy) {
      if (GUI.Button(center, "Cancel export")) exportCancellation.Cancel();
    } else {
      if (GUI.Button(left, "Refresh preview")) guiActions.Add(() => exportRefreshPending = true);
      bool oldEnabled = GUI.enabled;
      try {
        GUI.enabled = oldEnabled && valid && exportSnapshot != null && !exportRefreshPending
            && exportFields != ExportFields.None && ExportWriter.Supports(exportFormat);
        if (GUI.Button(center, "Export")) guiActions.Add(GuiActionRequestExport);
      } finally { GUI.enabled = oldEnabled; }
    }
    if (GUI.Button(right, "Close")) guiActions.Add(GuiActionCloseExportWindow);
  }
}
 
} // namespace KSPDev.LogConsoleEnhanced
