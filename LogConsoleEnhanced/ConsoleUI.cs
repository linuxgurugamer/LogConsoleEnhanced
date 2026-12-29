// Kerbal Development tools.
// Author: igor.zavoychinskiy@gmail.com
// This software is distributed under Public Domain license.

using ClickThroughFix;
using KSPDev.ConfigUtils;
using KSPDev.GUIUtils;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KSPDev.LogConsoleEnhanced {

/// <summary>A console to display Unity's debug logs in-game.</summary>
[KSPAddon(KSPAddon.Startup.Instantly, true /*once*/)]
[PersistentFieldsFileAttribute("LogConsoleEnhanced/PluginData/settings.cfg", "UI")]
[PersistentFieldsFileAttribute(SessionSettingsMigration.SessionPath, "UI",
                               StdPersistentGroups.SessionGroup)]
sealed partial class ConsoleUI : MonoBehaviour {
  #region Session settings
  [PersistentField("showInfo", group = StdPersistentGroups.SessionGroup)]
  static bool showInfo = false;

  [PersistentField("showWarning", group = StdPersistentGroups.SessionGroup)]
  static bool showWarning = true;

  [PersistentField("showErrors", group = StdPersistentGroups.SessionGroup)]
  static bool showError = true;

  [PersistentField("showExceptions", group = StdPersistentGroups.SessionGroup)]
  static bool showException = true;

  [PersistentField("logMode", group = StdPersistentGroups.SessionGroup)]
  static ShowMode logShowMode = ShowMode.Smart;

  [PersistentField("quickFilter", group = StdPersistentGroups.SessionGroup)]
  static string quickFilterStr = "";
  [PersistentField("savedQuickFilters", group = StdPersistentGroups.SessionGroup)]
  static string savedQuickFilters = "";
  [PersistentField("activeSavedQuickFilters", group = StdPersistentGroups.SessionGroup)]
  static string activeSavedQuickFilters = "";
  bool savedFiltersVisible;
  Vector2 savedFiltersScroll;
  string[] savedFilters = new string[0];
  string[] enabledFilters = new string[0];
  string[] activeFilters = new string[0];

  void RefreshActiveFilters() {
    activeFilters = QuickFilter.NormalizeTerms(new[] { quickFilterStr }.Concat(enabledFilters));
    savedQuickFilters = QuickFilter.EncodeTerms(savedFilters);
    activeSavedQuickFilters = QuickFilter.EncodeTerms(enabledFilters);
    logsViewChanged = true;
  }

  void SetSavedFilter(string term, bool enabled) {
    enabledFilters = QuickFilter.NormalizeTerms(enabledFilters.Where(x =>
        !string.Equals(x, term, StringComparison.OrdinalIgnoreCase)).Concat(
        enabled ? new[] { term } : new string[0]));
    RefreshActiveFilters();
  }

  void DrawSavedFilters() {
    if (!savedFiltersVisible) return;
    savedFiltersScroll = GUILayout.BeginScrollView(savedFiltersScroll, GUILayout.Height(100));
    foreach (var term in savedFilters) {
      using (new GUILayout.HorizontalScope()) {
        bool enabled = enabledFilters.Contains(term, StringComparer.OrdinalIgnoreCase);
        bool next = GUILayout.Toggle(enabled, term);
        if (next != enabled) guiActions.Add(() => SetSavedFilter(term, next));
        if (GUILayout.Button("Remove", MinSizeLayout)) guiActions.Add(() => {
          savedFilters = savedFilters.Where(x => !string.Equals(x, term,
              StringComparison.OrdinalIgnoreCase)).ToArray();
          SetSavedFilter(term, false);
        });
      }
    }
    GUILayout.EndScrollView();
    if (GUILayout.Button("Disable all saved filters")) guiActions.Add(() => {
      enabledFilters = new string[0]; RefreshActiveFilters();
    });
  }

  [PersistentField("quickFilterSearchStackTrace", group = StdPersistentGroups.SessionGroup)]
  static bool quickFilterSearchStackTrace = false;

  [PersistentField("quickFilterSearchAssemblies", group = StdPersistentGroups.SessionGroup)]
  static bool quickFilterSearchAssemblies = false;

  [PersistentField("windowX", group = StdPersistentGroups.SessionGroup)]
  static float savedWindowX = -1;
  [PersistentField("windowY", group = StdPersistentGroups.SessionGroup)]
  static float savedWindowY = -1;
  [PersistentField("windowWidth", group = StdPersistentGroups.SessionGroup)]
  static float savedWindowWidth = -1;
  [PersistentField("windowHeight", group = StdPersistentGroups.SessionGroup)]
  static float savedWindowHeight = -1;
  #endregion  

  #region Mod's settings
  [PersistentField("consoleToggleKey")]
  static KeyCode toggleKey = KeyCode.BackQuote;

  [PersistentField("ColorSchema/infoLog")]
  static Color infoLogColor = Color.white;
  
  [PersistentField("ColorSchema/warningLog")]
  static Color warningLogColor = Color.yellow;

  [PersistentField("ColorSchema/errorLog")]
  static Color errorLogColor = Color.red;

  [PersistentField("ColorSchema/exceptionLog")]
  static Color exceptionLogColor = Color.magenta;

  [PersistentField("solidBackground")]
  static bool solidBackground = true;
  [PersistentField("ColorSchema/background")]
  static Color solidBackgroundColor = new Color(0.3f, 0.3f, 0.3f, 1f);
  [PersistentField("highlightFilterMatches")]
  static bool highlightFilterMatches = true;
  // Session-only override; never serialized into settings or session.cfg.
  static bool? temporaryHighlightMatches;
  static bool EffectiveHighlightMatches => temporaryHighlightMatches ?? highlightFilterMatches;
  [PersistentField("ColorSchema/filterHighlight")]
  static Color filterHighlightColor = new Color(1f, 0.85f, 0.2f, 1f);
  #endregion

  #region UI constants
  /// <summary>Console window margin on the screen.</summary>
  const int Margin = 20;

  /// <summary>For every UI window Unity needs a unique ID. This is the one.</summary>
  const int WindowId = 19450509;

  /// <summary>Actual screen position of the console window.</summary>
  static Rect windowRect;
  bool windowGeometryInitialized;

  /// <summary>Style to draw a control of the minimum size.</summary>
  static readonly GUILayoutOption MinSizeLayout = GUILayout.ExpandWidth(false);

  /// <summary>Mode names.</summary>
  static readonly string[] logShowingModes = { "Raw", "Collapsed", "Smart" };

  /// <summary>Box style ot use to present a single record.</summary>
  /// <remarks>It's re-populated on each GUI update call. See <see cref="OnGUI"/>.</remarks>
  GUIStyle LogRecordStyle;
  #endregion

  /// <summary>Display mode constants. Must match <see cref="logShowingModes"/>.</summary>
  enum ShowMode {
    /// <summary>Simple list of log records.</summary>
    Raw = 0,
    /// <summary>List where identical consecutive records are grouped.</summary>
    Collapsed = 1,
    /// <summary>
    /// List where identical records are grouped globally. If group get updated with a new log
    /// record then its timestamp is updated.
    /// </summary>
    Smart = 2
  }
  
  /// <summary>Log scroll box position.</summary>
  static Vector2 scrollPosition;

  /// <summary>Specifies if the debug console is visible.</summary>
  static bool isConsoleVisible;

  /// <summary>ID of the curently selected log record.</summary>
  /// <remarks>It shows expanded.</remarks>
  static int selectedLogRecordId = -1;

  /// <summary>Indicates that the visible log records should be queried from a
  /// <see cref="snapshotLogAggregator"/>.</summary>
  static bool logUpdateIsPaused;

  /// <summary>Idicates that the logs from the current aggergator need to be re-queried.</summary>
  static bool logsViewChanged;

  #region Log aggregators
  /// <summary>A logger that keeps records on th disk.</summary>
  internal static PersistentLogAggregator diskLogAggregator = new PersistentLogAggregator();
  /// <summary>A logger to show when <see cref="ShowMode.Raw"/> is selected.</summary>
  internal static PlainLogAggregator rawLogAggregator = new PlainLogAggregator();
  /// <summary>A logger to show when <see cref="ShowMode.Collapsed"/> is selected.</summary>
  internal static CollapseLogAggregator collapseLogAggregator = new CollapseLogAggregator();
  /// <summary>A logger to show when <see cref="ShowMode.Smart"/> is selected.</summary>
  internal static SmartLogAggregator smartLogAggregator = new SmartLogAggregator();
  /// <summary>A logger to show a static snapshot.</summary>
  static SnapshotLogAggregator snapshotLogAggregator = new SnapshotLogAggregator();
  #endregion

  /// <summary>A snapshot of the logs for the current view.</summary>
  static IEnumerable<LogRecord> logsToShow = new LogRecord[0];

  /// <summary>Cached records matching the selected levels and committed quick filter.</summary>
  static LogRecord[] filteredLogs = new LogRecord[0];
  static bool hasRecordsAtSelectedLevels;
  const int DefaultLogsPerPage = 500;
  [PersistentField("maximumDisplayedRows")]
  static int maximumDisplayedRows = DefaultLogsPerPage;
  static int LogsPerPage => Math.Max(1, Math.Min(100000, maximumDisplayedRows));
  static int logPage;
  static int LastLogPage {
    get { return Math.Max(0, (filteredLogs.Length - 1) / LogsPerPage); }
  }

  /// <summary>Identifies the aggregator snapshot used to build the filtered cache.</summary>
  static BaseLogAggregator lastViewedAggregator;
  static long lastViewedRevision;
  
  /// <summary>Number of the INFO records in the <see cref="logsToShow"/> collection.</summary>
  static int infoLogs = 0;
  /// <summary>Number of the WARNING records in the <see cref="logsToShow"/> collection.</summary>
  static int warningLogs = 0;
  /// <summary>Number of the ERROR records in the <see cref="logsToShow"/> collection.</summary>
  static int errorLogs = 0;
  /// <summary>Number of the EXCEPTION records in the <see cref="logsToShow"/> collection.</summary>
  static int exceptionLogs = 0;

  /// <summary>A list of actions to apply at the end of the GUI frame.</summary>
  static readonly GuiActionsList guiActions = new GuiActionsList();

  /// <summary>Tells if the controls should be shown at the bottom of the dialog.</summary>
  bool isToolbarAtTheBottom = true;

  #region Quick filter fields
  /// <summary>Tells if the quick filter editing is active.</summary>
  /// <remarks>Log console update is frozen until the mode is ended.</remarks>
  static bool quickFilterInputEnabled;

  /// <summary>Uncommitted input. Escape discards this without changing the active filter.</summary>
  static string quickFilterDraft = "";

  /// <summary>Whether the user had already paused the console before editing.</summary>
  static bool quickFilterWasPaused;

  /// <summary>Request initial focus once, on the first Layout event of the edit.</summary>
  static bool quickFilterNeedsFocus;

  /// <summary>Last rendered text field bounds, used to detect clicks outside the editor.</summary>
  static Rect quickFilterInputRect;
  static bool quickFilterInputRectValid;

  /// <summary>The size for the quick filter input field.</summary>
  static readonly GUILayoutOption QuickFilterSizeLayout = GUILayout.Width(180);
  #endregion

  #region Session persistence
  /// <summary>Only loads the session settings.</summary>
  void Awake() {
    UnityEngine.Object.DontDestroyOnLoad(gameObject);

    // Read the configs for all the aggregators.
    ConfigAccessor.ReadFieldsInType(typeof(LogInterceptor), null /* instance */);
    ConfigAccessor.ReadFieldsInType(typeof(LogFilter), null /* instance */);
    bool overridesChanged;
    var rulesChanged = LogFilter.MigrateKnownWrapperSilences(out overridesChanged);
    // Save the override first so a legacy wrapper cannot become visible as a misleading source
    // if writing the cleaned silence rules fails.
    if (overridesChanged) {
      SaveStartupSettings(typeof(LogInterceptor), null);
    }
    if (rulesChanged) {
      SaveStartupSettings(typeof(LogFilter), null);
    }
    ConfigAccessor.ReadFieldsInType(
        ConsoleUI.diskLogAggregator.GetType(), ConsoleUI.diskLogAggregator);
    var upgradedLogPath = LogPaths.UpgradePersistentDirectory(KSPUtil.ApplicationRootPath, diskLogAggregator.logFilePath);
    if (upgradedLogPath != diskLogAggregator.logFilePath) {
      diskLogAggregator.logFilePath = upgradedLogPath;
      SaveStartupSettings(diskLogAggregator.GetType(), diskLogAggregator);
    }
    ConfigAccessor.ReadFieldsInType(
        ConsoleUI.rawLogAggregator.GetType(), ConsoleUI.rawLogAggregator);
    ConfigAccessor.ReadFieldsInType(
        ConsoleUI.collapseLogAggregator.GetType(), ConsoleUI.collapseLogAggregator);
    ConfigAccessor.ReadFieldsInType(
        ConsoleUI.smartLogAggregator.GetType(), ConsoleUI.smartLogAggregator);

    // Upgrade only the in-memory modes; persistent disk log limits are not affected.
    foreach (var aggregator in new BaseLogAggregator[] {
        rawLogAggregator, collapseLogAggregator, smartLogAggregator }) {
      if (aggregator.UpgradeRetentionLimit()) {
        SaveStartupSettings(aggregator.GetType(), aggregator);
      }
    }

    // Start all aggregators.
    ConsoleUI.rawLogAggregator.StartCapture();
    ConsoleUI.collapseLogAggregator.StartCapture();
    ConsoleUI.smartLogAggregator.StartCapture();
    ConsoleUI.diskLogAggregator.StartCapture();
    exceptionMonitor.Start();
    LogInterceptor.StartIntercepting();

    // Load UI configs.
    ConfigAccessor.ReadFieldsInType(typeof(ConsoleUI), null /* instance */);
    if (maximumDisplayedRows < 1 || maximumDisplayedRows > 100000) {
      maximumDisplayedRows = DefaultLogsPerPage;
    }
    try {
      SessionSettingsMigration.Migrate(KSPUtil.ApplicationRootPath);
    } catch (Exception ex) {
      Debug.LogWarning("LogConsoleEnhanced could not migrate session.cfg: " + ex.Message);
    }
    ConfigAccessor.ReadFieldsInType(
        typeof(ConsoleUI), this, group: StdPersistentGroups.SessionGroup);
    temporaryHighlightMatches = null;
    quickFilterStr = QuickFilter.Normalize(quickFilterStr);
    savedFilters = QuickFilter.DecodeTerms(savedQuickFilters);
    enabledFilters = QuickFilter.DecodeTerms(activeSavedQuickFilters)
        .Where(x => savedFilters.Contains(x, StringComparer.OrdinalIgnoreCase)).ToArray();
    RefreshActiveFilters();
    logsViewChanged = true;
  }
  
  // The current session still benefits from the migration if settings.cfg is read-only.
  static void SaveStartupSettings(Type settingsType, object instance) {
    try {
      ConfigAccessor.WriteFieldsFromType(settingsType, instance);
    } catch (Exception ex) {
      Debug.LogWarningFormat("LogConsoleEnhanced could not save migrated settings for {0}: {1}",
                             settingsType.Name, ex.Message);
    }
  }

  /// <summary>Only stores the session settings.</summary>
  void OnDestroy() {
    if (exportCancellation != null) exportCancellation.Cancel();
    exceptionMonitor.Stop();
    SaveWindowSession();
    ReleasePresentationResources();
  }
  #endregion

  /// <summary>Actually renders the console window.</summary>
  void OnGUI() {
    if (Event.current.type == EventType.Layout) {
      PollExportJob();
      ProcessSimpleDiagnosticRequests();
      UpdateAnywhereWindowDrag();
    }
    // Init skin styles.
    PreparePresentationStyles();

    if (Event.current.type == EventType.KeyDown && Event.current.keyCode == toggleKey) {
      if (!windowGeometryInitialized) {
        windowRect = RestoreConsoleRect();
        windowGeometryInitialized = true;
      }
      if (Event.current.shift) {
        // Recovery when a deliberately unrestricted window is completely off screen.
        CancelWindowResize();
        CancelAnywhereWindowDrag();
        windowRect = DefaultConsoleRect();
        isConsoleVisible = true;
      } else {
        isConsoleVisible = !isConsoleVisible;
      }
      InvalidateDiagnosticTabs();
      if (!isConsoleVisible) {
        confirmDiskCleanup = false;
        GuiActionCloseExportWindow();
        if (quickFilterInputEnabled) {
          GuiActionAcceptQuickFilter();
        }
        CancelWindowResize();
        CancelAnywhereWindowDrag();
        SaveWindowSession();
      }
      Event.current.Use();
    }
    if (isConsoleVisible) {
      // A click outside the entire console may not reach its window callback.
      if (quickFilterInputEnabled && Event.current.rawType == EventType.MouseDown
          && !windowRect.Contains(Event.current.mousePosition)) {
        guiActions.Add(GuiActionAcceptQuickFilter);
      }
      var title = "LogConsoleEnhanced";
      if (consoleTab == 0 && activeFilters.Length > 0) {
        title += " (filters: " + activeFilters.Length + ")";
      }
      if (consoleTab == 0 && logUpdateIsPaused) {
        title += " <i>(PAUSED)</i>";
      }
      UpdateWindowResize();
      pendingWindowRect = null;
      var style = GetConsoleWindowStyle();
      var oldColor = GUI.color;
      var oldBackground = GUI.backgroundColor;
      try {
        if (solidBackground) {
          GUI.color = new Color(oldColor.r, oldColor.g, oldColor.b, 1f);
          GUI.backgroundColor = Color.white;
        }
        // GUIWindow keeps the explicit size; GUILayout.Window can size itself from content.
        var result = ClickThruBlocker.GUIWindow(WindowId, windowRect, ConsoleWindowFunc, title, style);
        windowRect = pendingWindowRect ?? result;
      } finally {
        GUI.color = oldColor;
        GUI.backgroundColor = oldBackground;
      }
      if (settingsWindowOpen) {
        var settingsStyle = GetConsoleWindowStyle(forceOpaque: true);
        try {
          GUI.color = new Color(oldColor.r, oldColor.g, oldColor.b, 1f);
          GUI.backgroundColor = Color.white;
          settingsWindowRect = ClickThruBlocker.GUILayoutWindow(SettingsWindowId, settingsWindowRect,
              GUISettingsWindow, "LogConsoleEnhanced Settings", settingsStyle, GUILayout.Width(settingsWindowRect.width),
              GUILayout.Height(settingsWindowRect.height));
        } finally {
          GUI.color = oldColor;
          GUI.backgroundColor = oldBackground;
        }
      }
      if (silenceWindowOpen) {
        silenceWindowRect = ClickThruBlocker.GUILayoutWindow(
            SilenceWindowId, silenceWindowRect, GUISilenceRulesWindow, "Manage Silence Rules");
      }
      if (exportWindowOpen) DrawExportWindow();
      if (archiveWindowOpen && exportWindowOpen && exportZip && !ExportBusy) DrawArchiveWindow();
    }
    if (simpleWindowOpen) DrawSimpleDiagnosticWindow();
  }

  /// <summary>Shows a window that displays the recorded logs.</summary>
  /// <param name="windowId">Window ID.</param>
  void ConsoleWindowFunc(int windowId) {
    // Allocate this control before the dynamic rows and toolbar, keeping its ID stable.
    var resizeId = GUIUtility.GetControlID(WindowId + 100, FocusType.Passive);
    DrawResizeHandle(resizeId);
    HandleAnywhereWindowDrag(windowId, windowRect);
    // Only show the logs snapshot when it's safe to change the GUI layout.
    if (guiActions.ExecutePendingGuiActions()) {
      UpdateLogsView();
      RefreshExportPreviewIfNeeded();
      RefreshSilenceUI();
      // Fixed window bounds and an expanding scroll view keep the toolbar accessible.
      isToolbarAtTheBottom = true;
    }

    // The window owns its rectangle. An explicit area gives the log scroll view
    // and toolbar a finite layout space, leaving the title and grip independent.
    GUILayout.BeginArea(new Rect(8, 24, Math.Max(1, windowRect.width - 16),
        Math.Max(1, windowRect.height - 24 - ResizeHandleSize - 3)));
    try {
      GUIConsoleTabs();
      if (consoleTab == 1) {
        GUIExceptionTab();
      } else if (consoleTab == 2) {
        GUINotesTab();
      } else if (consoleTab == 3) {
        GUIInputLocksTab();
      } else if (consoleTab == 4) {
        GUIFlightInfoTab();
      } else if (consoleTab == 5) {
        GUIVersionInfoTab();
      } else if (consoleTab == 6) {
        GUIDeltaVInfoTab();
      } else {
        GUIDrawLogTab();
      }
    } finally {
      GUILayout.EndArea();
    }
    if (consoleTab == 0 && Event.current.type == EventType.Repaint
        && !string.IsNullOrEmpty(GUI.tooltip)) {
      DrawQuickFilterTooltip(GUI.tooltip);
    }
    // Controls and the resize grip get first chance to consume mouse events.
    // Unclaimed space anywhere in the window can initiate a drag.
    GUI.DragWindow();
  }

  GUIStyle quickFilterTooltipStyle;
  void DrawQuickFilterTooltip(string tooltip) {
    if (quickFilterTooltipStyle == null) {
      quickFilterTooltipStyle = new GUIStyle(GUI.skin.box) {
        alignment = TextAnchor.MiddleLeft, wordWrap = true,
        padding = new RectOffset(8, 8, 5, 5)
      };
      quickFilterTooltipStyle.normal.textColor = Color.white;
    }
    var content = new GUIContent(tooltip);
    var width = Mathf.Min(320f, Mathf.Max(1f, windowRect.width - 12f));
    var height = quickFilterTooltipStyle.CalcHeight(content, width);
    var mouse = Event.current.mousePosition;
    var rect = new Rect(Mathf.Clamp(mouse.x + 12f, 0f, Mathf.Max(0f, windowRect.width - width)),
        Mathf.Clamp(mouse.y - height - 8f, 0f, Mathf.Max(0f, windowRect.height - height)),
        width, height);
    var oldColor = GUI.color;
    var oldBackground = GUI.backgroundColor;
    var oldContent = GUI.contentColor;
    try {
      GUI.color = Color.white;
      GUI.backgroundColor = Color.white;
      GUI.contentColor = Color.white;
      GUI.DrawTexture(rect, Texture2D.blackTexture);
      GUI.Label(rect, content, quickFilterTooltipStyle);
    } finally {
      GUI.color = oldColor;
      GUI.backgroundColor = oldBackground;
      GUI.contentColor = oldContent;
    }
  }

  void GUIDrawLogTab() {
    if (!isToolbarAtTheBottom) {
      GUICreateToolbar();
    }

    // Keep the high-silence-rate warning visible without adding further log messages.
    if (silenceWarning.Length > 0) {
      using (new GuiColorScope(contentColor: warningLogColor)) {
        GUILayout.Label(silenceWarning + " Check Manage Silence Rules or enable bypass.");
      }
    }

    // A scroll view with horizontal scrolling keeps long rows from widening the window.
    scrollPosition = GUILayout.BeginScrollView(scrollPosition, true, false,
        GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
    try {

      // Report conditions.
      if (!LogInterceptor.isStarted) {
        using (new GuiColorScope(contentColor: errorLogColor)) {
          GUILayout.Label("LogConsoleEnhanced is not handling system logs. Open standard in-game debug console"
                          + " to see the current logs");
        }
      }
      if (quickFilterInputEnabled) {
        using (new GuiColorScope(contentColor: Color.gray)) {
          GUILayout.Label("<i>Logs update is PAUSED due to the quick filter editing is active."
                          + " Press ENTER or click outside to accept; ESC to discard.</i>");
        }
      }

      GUIShowLogRecords();
    } finally {
      GUILayout.EndScrollView();
    }

    if (isToolbarAtTheBottom) {
      GUICreateToolbar();
    }

  }

  /// <summary>Shows the records from the the currently selected aggregator.</summary>
  void GUIShowLogRecords() {
    // The filtered snapshot is rebuilt only at a safe layout boundary in UpdateLogsView().
    if (!quickFilterInputEnabled && filteredLogs.Length == 0) {
      var msg = "No records available for the selected levels";
      if (hasRecordsAtSelectedLevels && activeFilters.Length > 0) {
        msg += " and active filters";
      }
      using (new GuiColorScope(contentColor: Color.gray)) {
        GUILayout.Label(msg);
      }
    }

    // Filter the entire retained history but render only one page to keep IMGUI responsive.
    var first = logPage * LogsPerPage;
    var end = Math.Min(first + LogsPerPage, filteredLogs.Length);
    for (var index = first; index < end; ++index) {
      var log = filteredLogs[index];
      DrawLogRow(log);

      // Present log record details when it's selected.
      if (selectedLogRecordId == log.srcLog.id && !string.IsNullOrEmpty(log.srcLog.source)) {
        GUICreateLogRecordControls(log);
      }
    }
  }

  /// <summary>Displays log records details and creates the relevant controls.</summary>
  /// <param name="log">The slected log record.</param>
  void GUICreateLogRecordControls(LogRecord log) {
    using (new GUILayout.HorizontalScope()) {
      // Add stack trace utils.
      using (new GuiEnabledStateScope(!log.srcLog.filenamesResolved)) {
        if (GUILayout.Button("Resolve file names", MinSizeLayout)) {
          guiActions.Add(() => {
            log.ResolveStackFilenames();
            logsViewChanged = true;  // The searchable stack trace may have changed.
          });
        }
      }

      // Add source and filter controls when expanded.
      GUILayout.Label("Silence: source", MinSizeLayout);
      using (new GuiEnabledStateScope(!LogFilter.IsProtectedPattern(log.srcLog.source, false))) {
        if (GUILayout.Button(log.srcLog.source, MinSizeLayout)) {
          guiActions.Add(() => GuiActionAddSilence(log.srcLog.source, isPrefix: false));
        }
      }
      var sourceParts = log.srcLog.source.Split('.');
      if (sourceParts.Length > 1) {
        GUILayout.Label("or by prefix", MinSizeLayout);
        for (var i = sourceParts.Length - 1; i > 0; --i) {
          var prefix = String.Join(".", sourceParts.Take(i).ToArray()) + '.';
          using (new GuiEnabledStateScope(!LogFilter.IsProtectedPattern(prefix, true))) {
            if (GUILayout.Button(prefix, MinSizeLayout)) {
              guiActions.Add(() => GuiActionAddSilence(prefix, isPrefix: true));
            }
          }
        }
      }
    }
  }

  Vector2 toolbarScrollPosition;

  /// <summary>Creates controls for the console.</summary>
  void GUICreateToolbar() {
    toolbarScrollPosition = GUILayout.BeginScrollView(toolbarScrollPosition, false, false,
        GUILayout.ExpandHeight(false));
    try {
      using (new GUILayout.HorizontalScope()) {
        // Window size/snap.
        if (GUILayout.Button("\u21d5", MinSizeLayout)) {
          pendingWindowRect = new Rect(Margin, Margin,
                                Screen.width - Margin * 2, Screen.height - Margin * 2);
        }
        if (GUILayout.Button("\u21d1", MinSizeLayout)) {
          pendingWindowRect = new Rect(Margin, Margin,
                                Screen.width - Margin * 2, (Screen.height - Margin * 2) / 3);
        }
        if (GUILayout.Button("\u21d3", MinSizeLayout)) {
          var clientHeight = (Screen.height - 2 * Margin) / 3;
          pendingWindowRect = new Rect(Margin, Screen.height - Margin - clientHeight,
                                Screen.width - Margin * 2, clientHeight);
        }

        using (new GuiEnabledStateScope(!quickFilterInputEnabled)) {
          // Clear logs in the current aggregator.
          if (GUILayout.Button("Clear logs", MinSizeLayout)) {
            guiActions.Add(GuiActionClearLogs);
          }

          if (GUILayout.Button("Clear marks (" + exportSelectedIds.Count + ")", MinSizeLayout))
            guiActions.Add(() => { exportSelectedIds.Clear(); exportRefreshPending = true; });
          // Log mode selection. 
          GUI.changed = false;
          var showMode = GUILayout.SelectionGrid(
              (int) logShowMode, logShowingModes, logShowingModes.Length, MinSizeLayout);
          logsViewChanged |= GUI.changed;
          if (GUI.changed) {
            guiActions.Add(() => GuiActionSetMode((ShowMode) showMode));
          }

          // Paused state selection.
          GUI.changed = false;
          var isPaused = GUILayout.Toggle(logUpdateIsPaused, "PAUSED", MinSizeLayout);
          if (GUI.changed) {
            guiActions.Add(() => GuiActionSetPaused(isPaused));
          }

          // Keep the severity toggles together at the right of PAUSED.
          GUILayout.FlexibleSpace();
          // Draw logs filter by level and refresh logs when filter changes.
          GUI.changed = false;
          using (new GuiColorScope()) {
            GUI.contentColor = infoLogColor;
            showInfo = GUILayout.Toggle(
                showInfo, string.Format("INFO ({0})", infoLogs), MinSizeLayout);
            GUI.contentColor = warningLogColor;
            showWarning = GUILayout.Toggle(
                showWarning, string.Format("WARNING ({0})", warningLogs), MinSizeLayout);
            GUI.contentColor = errorLogColor;
            showError = GUILayout.Toggle(
                showError, string.Format("ERROR ({0})", errorLogs), MinSizeLayout);
            GUI.contentColor = exceptionLogColor;
            showException = GUILayout.Toggle(
                showException, string.Format("EXCEPTION ({0})", exceptionLogs), MinSizeLayout);
          }
          logsViewChanged |= GUI.changed;
        }
      }
    } finally {
      GUILayout.EndScrollView();
    }

    GUICreateQuickFilterToolbar();
    GUICreateDiskCleanupToolbar();
    DrawSavedFilters();
    GUICreateSilenceToolbar();
    GUICreatePageToolbar();
  }

  void GUICreatePageToolbar() {
    if (LastLogPage == 0) {
      return;
    }
    using (new GUILayout.HorizontalScope()) {
      using (new GuiEnabledStateScope(logPage > 0)) {
        if (GUILayout.Button("Latest", MinSizeLayout)) {
          guiActions.Add(() => GuiActionSetLogPage(0));
        }
        if (GUILayout.Button("Previous", MinSizeLayout)) {
          guiActions.Add(() => GuiActionSetLogPage(logPage - 1));
        }
      }
      GUILayout.Label(string.Format("{0:N0}-{1:N0} of {2:N0} matches",
          logPage * LogsPerPage + 1, Math.Min((logPage + 1) * LogsPerPage, filteredLogs.Length),
          filteredLogs.Length), MinSizeLayout);
      using (new GuiEnabledStateScope(logPage < LastLogPage)) {
        if (GUILayout.Button("Next", MinSizeLayout)) {
          guiActions.Add(() => GuiActionSetLogPage(logPage + 1));
        }
      }
      GUILayout.FlexibleSpace();
    }
  }

  void GuiActionSetLogPage(int page) {
    logPage = Math.Max(0, Math.Min(page, LastLogPage));
    scrollPosition = Vector2.zero;
  }

  /// <summary>Quick filter controls on a separate row to avoid crowding the main toolbar.</summary>
  void GUICreateQuickFilterToolbar() {
    using (new GUILayout.HorizontalScope()) {
      GUILayout.Label("Quick filter:", MinSizeLayout);
      if (quickFilterInputEnabled) {
        // Unity buttons need not take keyboard focus. Detect clicks using the last Repaint rect
        // as well as focus changes, and defer all layout-affecting changes to the next GUI action.
        if (Event.current.rawType == EventType.MouseDown && quickFilterInputRectValid
            && !quickFilterInputRect.Contains(Event.current.mousePosition)) {
          guiActions.Add(GuiActionAcceptQuickFilter);
        }
        GUI.SetNextControlName("quickFilter");
        quickFilterDraft = GUILayout.TextField(quickFilterDraft, QuickFilterSizeLayout);
        if (Event.current.type == EventType.Repaint) {
          quickFilterInputRect = GUILayoutUtility.GetLastRect();
          quickFilterInputRectValid = true;
        }
        if (Event.current.type == EventType.KeyUp) {
          if (Event.current.keyCode == KeyCode.Return
              || Event.current.keyCode == KeyCode.KeypadEnter) {
            guiActions.Add(GuiActionAcceptQuickFilter);
            Event.current.Use();
          } else if (Event.current.keyCode == KeyCode.Escape) {
            guiActions.Add(GuiActionCancelQuickFilter);
            Event.current.Use();
          }
        } else if (Event.current.type == EventType.Layout) {
          if (quickFilterNeedsFocus) {
            GUI.FocusControl("quickFilter");
            quickFilterNeedsFocus = false;
          } else if (GUI.GetNameOfFocusedControl() != "quickFilter") {
            guiActions.Add(GuiActionAcceptQuickFilter);
          }
        }
      } else {
        var title = quickFilterStr.Length == 0 ? "<i>NONE</i>" : quickFilterStr;
        if (GUILayout.Button(title, QuickFilterSizeLayout)) {
          guiActions.Add(GuiActionStartQuickFilter);
        }
      }

      using (new GuiEnabledStateScope(quickFilterDraft.Length > 0 || activeFilters.Length > 0)) {
        if (GUILayout.Button("Clear filter", MinSizeLayout)) {
          guiActions.Add(GuiActionClearQuickFilter);
        }
      }
      if (GUILayout.Button("Save filter", MinSizeLayout)) guiActions.Add(() => {
        GuiActionAcceptQuickFilter();
        if (quickFilterStr.Length == 0) return;
        savedFilters = QuickFilter.NormalizeTerms(savedFilters.Concat(new[] { quickFilterStr }));
        SetSavedFilter(quickFilterStr, true);
        quickFilterStr = "";
        RefreshActiveFilters();
        savedFiltersVisible = true;
      });
      if (GUILayout.Button("Saved (" + enabledFilters.Length + ")", MinSizeLayout))
        guiActions.Add(() => savedFiltersVisible = !savedFiltersVisible);
      var searchStackTrace = GUILayout.Toggle(
          quickFilterSearchStackTrace, new GUIContent("Stack trace",
              "Include captured stack trace text in Quick Filter searches."), MinSizeLayout);
      if (searchStackTrace != quickFilterSearchStackTrace) {
        guiActions.Add(() => {
          GuiActionAcceptQuickFilter();
          quickFilterSearchStackTrace = searchStackTrace;
          logsViewChanged = true;
        });
      }
      var searchAssemblies = GUILayout.Toggle(
          quickFilterSearchAssemblies, new GUIContent("Assemblies",
              "Include managed stack-frame assembly names when available."), MinSizeLayout);
      if (searchAssemblies != quickFilterSearchAssemblies) {
        guiActions.Add(() => {
          GuiActionAcceptQuickFilter();
          quickFilterSearchAssemblies = searchAssemblies;
          logsViewChanged = true;
        });
      }
      var highlight = GUILayout.Toggle(EffectiveHighlightMatches, "Highlight", MinSizeLayout);
      if (highlight != EffectiveHighlightMatches) {
        guiActions.Add(() => temporaryHighlightMatches = highlight == highlightFilterMatches
            ? (bool?)null : highlight);
      }
      GUILayout.FlexibleSpace();
    }
  }

  /// <summary>Verifies if level of the log record is needed by the UI.</summary>
  /// <param name="log">The log record to verify.</param>
  /// <returns><c>true</c> if this level is visible.</returns>
  static bool LogLevelFilter(LogRecord log) {
    return log.srcLog.type == LogType.Exception && showException
        || log.srcLog.type == LogType.Error && showError
        || log.srcLog.type == LogType.Warning && showWarning
        || log.srcLog.type == LogType.Log && showInfo;
  }

  /// <summary>Gives a color for the requested log type.</summary>
  /// <param name="type">A log type to get color for.</param>
  /// <returns>A color for the type.</returns>
  static Color GetLogTypeColor(LogType type) {
    switch (type) {
    case LogType.Log: return infoLogColor;
    case LogType.Warning: return warningLogColor;
    case LogType.Error: return errorLogColor;
    case LogType.Exception: return exceptionLogColor;
    }
    return Color.gray;
  }

  /// <summary>Verifies if the log record matches the committed quick filter criteria.</summary>
  bool LogQuickFilter(LogRecord log) {
    return QuickFilter.MatchesAny(log.srcLog, activeFilters,
                               quickFilterSearchStackTrace, quickFilterSearchAssemblies);
  }

  /// <summary>Refreshes the snapshot and filtered cache only when their inputs change.</summary>
  /// <remarks>Only called at a safe layout boundary, never during Repaint or input events.</remarks>
  void UpdateLogsView() {
    var currentAggregator =
        logUpdateIsPaused ? snapshotLogAggregator : GetCurrentAggregator();
    var flushed = currentAggregator.FlushBufferedLogs();
    if (flushed || logsViewChanged || currentAggregator != lastViewedAggregator
        || currentAggregator.recordsRevision != lastViewedRevision) {
      // Record the revision before taking the snapshot so subsequent automatic flushes cannot
      // be mistaken for a snapshot that already contains those records.
      lastViewedAggregator = currentAggregator;
      lastViewedRevision = currentAggregator.recordsRevision;
      logsToShow = currentAggregator.GetLogRecords();
      infoLogs = currentAggregator.infoLogsCount;
      warningLogs = currentAggregator.warningLogsCount;
      errorLogs = currentAggregator.errorLogsCount;
      exceptionLogs = currentAggregator.exceptionLogsCount;

      var matches = new List<LogRecord>();
      hasRecordsAtSelectedLevels = false;
      foreach (var log in logsToShow) {
        if (LogLevelFilter(log)) {
          hasRecordsAtSelectedLevels = true;
          if (LogQuickFilter(log)) {
            matches.Add(log);
          }
        }
      }
      filteredLogs = matches.ToArray();
      if (logsViewChanged) {
        GuiActionSetLogPage(0);
      } else if (logPage > LastLogPage) {
        GuiActionSetLogPage(LastLogPage);
      }
    }
    logsViewChanged = false;
  }

  /// <summary>Returns an aggregator for the currently selected mode.</summary>
  /// <returns>An aggregator.</returns>
  BaseLogAggregator GetCurrentAggregator() {
    BaseLogAggregator currentAggregator;
    if (logShowMode == ShowMode.Raw) {
      currentAggregator = rawLogAggregator;
    } else if (logShowMode == ShowMode.Collapsed) {
      currentAggregator = collapseLogAggregator;
    } else {
      currentAggregator = smartLogAggregator;
    }
    return currentAggregator;
  }

  #region GUI action handlers
  void GuiActionSetPaused(bool isPaused) {
    if (isPaused == logUpdateIsPaused) {
      return;  // Prevent refreshing of the snapshot if the mode hasn't changed.
    }
    if (isPaused) {
      var currentAggregator = GetCurrentAggregator();
      currentAggregator.FlushBufferedLogs();
      snapshotLogAggregator.LoadLogs(currentAggregator);
    }
    logUpdateIsPaused = isPaused;
    logsViewChanged = true;
  }

  void GuiActionCancelQuickFilter() {
    if (quickFilterInputEnabled) {
      GuiActionFinishQuickFilter();
    }
  }

  void GuiActionAcceptQuickFilter() {
    if (quickFilterInputEnabled) {
      quickFilterStr = QuickFilter.Normalize(quickFilterDraft);
      RefreshActiveFilters();
      GuiActionFinishQuickFilter();
    }
  }

  void GuiActionFinishQuickFilter() {
    quickFilterInputEnabled = false;
    quickFilterDraft = "";
    quickFilterInputRectValid = false;
    quickFilterNeedsFocus = false;
    GuiActionSetPaused(quickFilterWasPaused);
    logsViewChanged = true;
  }

  void GuiActionStartQuickFilter() {
    if (quickFilterInputEnabled) {
      return;
    }
    quickFilterInputEnabled = true;
    quickFilterDraft = quickFilterStr;
    quickFilterNeedsFocus = true;
    quickFilterInputRectValid = false;
    quickFilterWasPaused = logUpdateIsPaused;
    GuiActionSetPaused(true);
  }

  void GuiActionClearQuickFilter() {
    quickFilterStr = "";
    enabledFilters = new string[0];
    RefreshActiveFilters();
    if (quickFilterInputEnabled) {
      GuiActionFinishQuickFilter();
    }
    logsViewChanged = true;
  }

  void GuiActionClearLogs() {
    exportSelectedIds.Clear();
    GuiActionSetPaused(false);
    var currentAggregator = GetCurrentAggregator();
    currentAggregator.FlushBufferedLogs();
    currentAggregator.ClearAllLogs();
    logsViewChanged = true;
  }
  
  void GuiActionSelectLog(int newSelectedId) {
    selectedLogRecordId = newSelectedId;
    if (exportWindowOpen && exportScope == ExportScope.Selected) exportRefreshPending = true;
  }
  
  void GuiActionAddSilence(string pattern, bool isPrefix) {
    string error;
    if (LogFilter.TrySetRule(null, pattern, isPrefix, out error)) {
      silenceStatus = "";
      SaveSilenceRulesAndRefresh();
    } else {
      silenceStatus = error;
    }
  }

  void GuiActionSetMode(ShowMode mode) {
    if (mode != logShowMode) exportSelectedIds.Clear();
    logShowMode = mode;
    GuiActionSetPaused(false);  // New mode invalidates the snapshot.
    logsViewChanged = true;
  }
  #endregion
}

} // namespace KSPDev.LogConsoleEnhanced
