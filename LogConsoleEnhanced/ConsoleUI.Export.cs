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
  bool exportAnnotations, exportRate, exportRules;
  readonly HashSet<int> exportSelectedIds = new HashSet<int>();
  readonly HashSet<string> exportArchiveNames = new HashSet<string>(StringComparer.Ordinal);
  string[] exportArchiveChoices = new string[0];
  DateTime? lastConsoleExportUtc, runningConsoleExportUtc;
  long exportBytes, exportByteTotal;
  void SetExportStage(string stage) {
    Interlocked.Exchange(ref exportBytes, 0); Interlocked.Exchange(ref exportByteTotal, 0);
    exportStage = stage;
  }
  void RefreshArchiveChoices() {
    try {
      exportArchiveChoices = ExportAttachments.Archives(KSPUtil.ApplicationRootPath, diskLogAggregator.ActiveLogPaths());
      exportArchiveNames.IntersectWith(exportArchiveChoices);
    } catch (Exception ex) { exportArchiveChoices = new string[0]; exportArchiveNames.Clear(); exportStatus = "Archive listing failed: " + ex.Message; }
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
        lastExportPreset = runningExportPreset;
        if (runningConsoleExportUtc.HasValue) lastConsoleExportUtc = runningConsoleExportUtc;
        exportRefreshPending = true;
        SaveExportPresets();
      }
      catch (Exception ex) { exportStatus += " | Preset save failed: " + ex.Message; }
    } catch (OperationCanceledException) { exportStatus = "Export cancelled."; }
    catch (Exception ex) { exportStatus = "Export failed: " + ex.Message; }
    finally { exportTask = null; exportCancellation.Dispose(); exportCancellation = null; runningExportPreset = null; runningConsoleExportUtc = null; }
  }
  Rect exportWindowRect;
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
    if (ExportBusy) { exportWindowOpen = true; return; }
    if (exportWindowOpen) {
      var source = (ExportSource)consoleTab;
      if (exportSource != source) {
        exportSource = source;
        exportRefreshPending = true;
        exportScroll = Vector2.zero;
      }
      return;
    }
    // Match the active tab without affecting its selection or ongoing capture.
    exportSource = (ExportSource)consoleTab;
    exportFormat = ExportFormat.Log;
    exportRedact = true;
    exportZip = exportExtraSources = exportRawLogs = exportConfig = exportSystem = false;
    exportScope = ExportScope.Filtered;
    exportSeverityMask = 63;
    exportFields = ExportFields.All;
    exportRecent = "100";
    exportNoteScope = exportIssueSort = 0;
    exportIssueSummary = exportAnnotations = exportRate = exportRules = false;
    exportArchiveNames.Clear();
    RefreshArchiveChoices();
    exportMinimumCount = "1";
    exportFrom = DateTime.Now.AddHours(-1).ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
    exportTo = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
    LoadExportPresets();
    if (lastExportPreset != null) {
      ApplyExportPreset(lastExportPreset);
      // Keep the active tab as the initial data source.
      exportSource = (ExportSource)consoleTab;
    }
    exportOptionsScroll = Vector2.zero;
    exportFileStem = ExportRequest.DefaultFileStem(DateTime.Now);
    exportSnapshot = null;
    exportScroll = Vector2.zero;
    float width = Math.Max(1, Math.Min(650, Screen.width - 2 * Margin));
    float height = Math.Max(1, Math.Min(720, Screen.height - 2 * Margin));
    exportWindowRect = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2,
        width, height);
    exportRefreshPending = true;
    exportWindowOpen = true;
  }

  void GuiActionCloseExportWindow() {
    exportWindowOpen = false;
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

  void GuiActionWriteExport() {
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
      runningExportPreset = CaptureExportPreset("");
      runningConsoleExportUtc = exportSource == ExportSource.Console
          ? ExportSelection.Watermark(exportSnapshot, lastConsoleExportUtc) : null;
      string[] archives = zip && !redact ? exportArchiveNames.ToArray() : new string[0];
      string[] activeArchives = archives.Length > 0 ? diskLogAggregator.ActiveLogPaths() : new string[0];
      exportCancellation = new CancellationTokenSource();
      var token = exportCancellation.Token;
      exportWritten = 0; exportTotal = reports.Sum(r => r.Records.Count(x => !x.Severity.HasValue || (request.SeverityMask & (1 << (int)x.Severity.Value)) != 0));
      SetExportStage("Preparing export");
      exportTask = Task.Run(() => {
        var detached = redact ? reports.Select(r => ExportPrivacy.Apply(r, root, token)).ToList() : reports;
        Action tick = () => Interlocked.Increment(ref exportWritten);
        if (zip) return DiagnosticPackage.Save(directory, root, detached, request, raw, config, system, token, tick, SetExportStage, redact, archives, activeArchives,
            (copied, total) => { Interlocked.Exchange(ref exportByteTotal, total); Interlocked.Exchange(ref exportBytes, copied); });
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
      // Fixed size plus scroll view makes it usable on smaller displays.
      exportWindowRect = ClickThruBlocker.GUIWindow(ExportWindowId, exportWindowRect,
          GUIExportWindow, "Export Data", style);
    } finally {
      GUI.color = oldColor;
      GUI.backgroundColor = oldBackground;
    }
  }

  void GUIExportWindow(int id) {
    GUILayout.BeginArea(new Rect(8, 24, Math.Max(1, exportWindowRect.width - 16),
        Math.Max(1, exportWindowRect.height - 28)));
    try {
      var textStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
      if (ExportBusy) {
        GUILayout.Label(exportStage, textStyle);
        GUILayout.Label(string.Format("Records processed: {0:N0} / {1:N0}", Volatile.Read(ref exportWritten), exportTotal));
        long totalBytes = Interlocked.Read(ref exportByteTotal);
        if (totalBytes > 0) {
          long copied = Interlocked.Read(ref exportBytes);
          GUILayout.Label(string.Format("Attachment bytes: {0:N0} / {1:N0} ({2:F1}%)", copied, totalBytes, 100.0 * copied / totalBytes));
        }
        if (GUILayout.Button("Cancel export")) exportCancellation.Cancel();
        if (GUILayout.Button("Close")) guiActions.Add(GuiActionCloseExportWindow);
        GUILayout.Label("Writing in background. You may close the console; reopen Export Data to check status.", textStyle);
        return;
      }
      GUILayout.Label("Data source");
      int source = GUILayout.SelectionGrid((int)exportSource, exportSources, exportSources.Length);
      if (source != (int)exportSource) guiActions.Add(() => {
        exportSource = (ExportSource)source;
        exportRefreshPending = true;
        exportScroll = Vector2.zero;
      });

      exportOptionsScroll = GUILayout.BeginScrollView(exportOptionsScroll, GUILayout.Height(Math.Min(285, exportWindowRect.height * 0.43f)));
      try {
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
        if (exportZip && !exportRedact) {
          GUILayout.Label("Archived disk logs (raw ZIP attachments)");
          if (GUILayout.Button("Refresh archives")) guiActions.Add(RefreshArchiveChoices);
          using (new GUILayout.HorizontalScope()) {
            if (GUILayout.Button("Select all archives")) guiActions.Add(() => exportArchiveNames.UnionWith(exportArchiveChoices));
            if (GUILayout.Button("Clear archive selection")) guiActions.Add(() => exportArchiveNames.Clear());
          }
          foreach (string archive in exportArchiveChoices) {
            bool marked = exportArchiveNames.Contains(archive);
            if (GUILayout.Toggle(marked, archive) != marked) guiActions.Add(() => {
              if (!exportArchiveNames.Add(archive)) exportArchiveNames.Remove(archive);
            });
          }
          if (exportArchiveChoices.Length == 0) GUILayout.Label("No closed archives found.");
        }
        GUILayout.Label("Include fields");
        var fieldValues = new[] { ExportFields.Severity, ExportFields.Times, ExportFields.Origin,
            ExportFields.Title, ExportFields.Message, ExportFields.Stack, ExportFields.Count, ExportFields.Id, ExportFields.Draft, ExportFields.Assemblies, ExportFields.Kind };
        for (int i = 0; i < fieldValues.Length; i += 3) {
          using (new GUILayout.HorizontalScope()) {
            foreach (var field in fieldValues.Skip(i).Take(3)) {
              bool enabled = (exportFields & field) != 0;
              if (GUILayout.Toggle(enabled, field.ToString()) != enabled)
                guiActions.Add(() => exportFields ^= field);
            }
          }
        }
      } finally { GUILayout.EndScrollView(); }
      GUILayout.Label("Output format");
      int format = GUILayout.SelectionGrid((int)exportFormat, exportFormats, 4);
      if (format != (int)exportFormat)
        guiActions.Add(() => exportFormat = (ExportFormat)format);
      using (new GUILayout.HorizontalScope()) {
        GUILayout.Label("Filename:", MinSizeLayout);
        exportFileStem = GUILayout.TextField(exportFileStem);
        GUILayout.Label(exportZip ? ".zip" : ExportRequest.GetExtension(exportFormat), MinSizeLayout);
      }

      exportRedact = GUILayout.Toggle(exportRedact, "Redact common filesystem paths (best effort)");
      if (exportRedact) { exportRawLogs = exportConfig = false; exportArchiveNames.Clear(); }
      exportZip = GUILayout.Toggle(exportZip, "Create diagnostic ZIP package");
      if (exportZip) {
        exportExtraSources = GUILayout.Toggle(exportExtraSources, "Include other sources (all retained issues/logs, saved notes)");
        exportSystem = GUILayout.Toggle(exportSystem, "Include system, installed mod inventory and loaded assemblies");
        if (!exportRedact) {
        exportRawLogs = GUILayout.Toggle(exportRawLogs, "Include raw KSP / ModuleManager logs (may contain private data)");
        exportConfig = GUILayout.Toggle(exportConfig, "Include settings and ModuleManager cache (may contain private data)");
        }
        GUILayout.Label("Raw attachments are not filtered or redacted. Review before sharing.", textStyle);
      }
      bool valid = ExportRequest.IsValidFileStem(exportFileStem.Trim());
      GUILayout.Label(valid
          ? "Output file: " + (exportZip ? exportFileStem.Trim() + ".zip" : new ExportRequest(exportSource, exportFormat, exportFileStem).FileName)
          : "Enter a filename without a path, extension or reserved characters.", textStyle);
      GUILayout.Label("Destination: Logs/LogConsoleEnhanced/Exports/", textStyle);
      if (exportFormat == ExportFormat.Html || exportFormat == ExportFormat.Markdown)
        GUILayout.Label("Formatted report with selected fields and full multiline text.", textStyle);
      if (exportFormat == ExportFormat.Csv || exportFormat == ExportFormat.Tsv)
        GUILayout.Label("Spreadsheet exports contain raw log text; import as text to avoid formula interpretation.", textStyle);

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
      using (new GUILayout.HorizontalScope()) {
        if (GUILayout.Button("Refresh preview", MinSizeLayout))
          guiActions.Add(() => exportRefreshPending = true);
        GUILayout.FlexibleSpace();
        bool oldEnabled = GUI.enabled;
        try {
          GUI.enabled = oldEnabled && valid && exportSnapshot != null && !exportRefreshPending
              && exportFields != ExportFields.None && ExportWriter.Supports(exportFormat);
          if (GUILayout.Button("Export", MinSizeLayout)) guiActions.Add(GuiActionWriteExport);
        } finally { GUI.enabled = oldEnabled; }
        if (GUILayout.Button("Close", MinSizeLayout))
          guiActions.Add(GuiActionCloseExportWindow);
      }
    } finally {
      GUILayout.EndArea();
      // The busy-progress view returns early; still allow dragging in that state.
      GUI.DragWindow();
    }
  }
}

} // namespace KSPDev.LogConsoleEnhanced
