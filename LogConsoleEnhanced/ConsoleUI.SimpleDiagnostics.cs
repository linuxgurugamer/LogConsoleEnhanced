using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using KSP.UI.Screens;
using ClickThroughFix;
using ToolbarControl_NS;

namespace KSPDev.LogConsoleEnhanced {

// Register only after the game database/toolbar infrastructure is ready.
[KSPAddon(KSPAddon.Startup.MainMenu, true)]
sealed class DiagnosticsToolbar : MonoBehaviour {
  const string ModId = "LogConsoleEnhanced";
  const string Icon = "LogConsoleEnhanced/Textures/diagnostics";
  void Start() {
    DontDestroyOnLoad(gameObject);
    ToolbarControl.RegisterMod(ModId, "LogConsoleEnhanced");
    var toolbar = gameObject.AddComponent<ToolbarControl>();
    toolbar.AddToAllToolbars(ConsoleUI.RequestSimpleDiagnostics, ConsoleUI.RequestSimpleDiagnostics,
        ApplicationLauncher.AppScenes.ALWAYS, ModId, "LogConsoleEnhancedDiagnostics",
        Icon, Icon, "Simple Diagnostic Export");
  }
}

sealed partial class ConsoleUI {
  const int SimpleDiagnosticWindowId = 19450514;
  static bool simpleToolbarRequested;
  bool simpleWindowOpen, simpleConfirmation, simpleConfirmRequested, simpleCloseRequested, simpleNewRequested;
  bool runningSimpleDiagnostic, simpleResultPending;
  Rect simpleWindowRect;
  Vector2 simpleWindowScroll;
  string simpleDiagnosticStatus = "";

  internal static void RequestSimpleDiagnostics() { simpleToolbarRequested = true; }

  static string CurrentSaveFolder() {
    // KSP state must be read on the main thread, never by the ZIP worker.
    return HighLogic.CurrentGame != null && HighLogic.LoadedScene != GameScenes.MAINMENU
        ? HighLogic.SaveFolder : null;
  }

  void ProcessSimpleDiagnosticRequests() {
    if (simpleCloseRequested) {
      simpleCloseRequested = false;
      simpleWindowOpen = false;
      if (anywhereDragWindow == SimpleDiagnosticWindowId) CancelAnywhereWindowDrag();
    }
    if (simpleToolbarRequested) {
      simpleToolbarRequested = false;
      if (!simpleWindowOpen) {
        float width = Math.Max(300f, Math.Min(600f, Screen.width - 40f));
        float height = Math.Max(220f, Math.Min(370f, Screen.height - 40f));
        simpleWindowRect = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
        simpleWindowOpen = true;
        simpleConfirmation = !ExportBusy && !simpleResultPending;
        simpleResultPending = false;
        simpleWindowScroll = Vector2.zero;
      } else GUI.BringWindowToFront(SimpleDiagnosticWindowId);
    }
    if (simpleNewRequested) {
      simpleNewRequested = false;
      if (!ExportBusy) simpleConfirmation = true;
    }
    if (simpleConfirmRequested) {
      simpleConfirmRequested = false;
      if (simpleWindowOpen && simpleConfirmation && !ExportBusy) StartSimpleDiagnostic();
    }
  }

  void StartSimpleDiagnostic() {
    if (ExportBusy) return;
    simpleConfirmation = false;
    try {
      string root = KSPUtil.ApplicationRootPath;
      string directory = Path.Combine(root, "Logs/LogConsoleEnhanced/Exports");
      var extras = DiagnosticExtras.Simple(CurrentSaveFolder());
      diskLogAggregator.FlushBufferedLogs();
      string[] activePaths = diskLogAggregator.ActiveLogPaths();
      var request = new ExportRequest(ExportSource.Console, ExportFormat.Log,
          "Diagnostics_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N").Substring(0, 8));
      LoadExportPresets();
      runningExportPreset = null;
      runningConsoleExportUtc = null;
      runningOpenExportFolder = IsWindowsExportHost && openExportFolderAfterExport;
      runningSimpleDiagnostic = true;
      exportConfirmRaw = false;
      GuiActionCloseArchiveWindow();
      if (activeResizeWindow == ExportWindowId && resizeIsExportSplitter) CancelWindowResize();
      exportCancellation = new CancellationTokenSource();
      var token = exportCancellation.Token;
      exportWritten = exportTotal = 0;
      SetExportStage("Preparing diagnostic package");
      simpleDiagnosticStatus = "Export started.";
      exportTask = Task.Run(() => DiagnosticPackage.Save(directory, root, new ExportSnapshot[0],
          request, true, true, true, token, stage: SetExportStage, redacted: false,
          activePaths: activePaths, bytes: (copied, total) => {
            Interlocked.Exchange(ref exportByteTotal, total); Interlocked.Exchange(ref exportBytes, copied);
          }, extras: extras), token);
    } catch (Exception ex) {
      if (exportCancellation != null) { exportCancellation.Dispose(); exportCancellation = null; }
      runningSimpleDiagnostic = false;
      simpleDiagnosticStatus = "Diagnostic export failed: " + ex.Message;
    }
  }

  void DrawSimpleDiagnosticWindow() {
    var oldColor = GUI.color; var oldBackground = GUI.backgroundColor;
    try {
      if (solidBackground) {
        GUI.color = new Color(oldColor.r, oldColor.g, oldColor.b, 1f);
        GUI.backgroundColor = Color.white;
      }
      ClickThruBlocker.GUIWindow(SimpleDiagnosticWindowId, simpleWindowRect,
          GUISimpleDiagnosticWindow, "Simple Diagnostic Export", GetConsoleWindowStyle());
    } finally { GUI.color = oldColor; GUI.backgroundColor = oldBackground; }
  }

  void GUISimpleDiagnosticWindow(int id) {
    int drag = HandleAnywhereWindowDrag(id, simpleWindowRect, explicitLeftTitle: true);
    try {
      var style = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
      var body = new Rect(8, 24, Math.Max(1, simpleWindowRect.width - 16),
          Math.Max(1, simpleWindowRect.height - 68));
      GUILayout.BeginArea(body);
      try {
        simpleWindowScroll = GUILayout.BeginScrollView(simpleWindowScroll);
        try {
          if (simpleConfirmation && !ExportBusy) {
            GUILayout.Label("Create a complete diagnostic ZIP?", style);
            GUILayout.Label("Includes current LogConsoleEnhanced logs, KSP.log, Player.log, Exception Detector log, ModuleManager logs/cache, system and mod inventory, assemblies, game/mod settings and the entire current on-disk save folder.", style);
            GUILayout.Label("Privacy warning: these files are copied RAW and may contain private data. Review the ZIP before sharing. No save is included if no game is loaded. The game is not force-saved.", style);
          } else if (ExportBusy) {
            GUILayout.Label(runningSimpleDiagnostic ? "Creating diagnostic ZIP..." : "An advanced export is already running.", style);
            GUILayout.Label(exportStage, style);
            long total = Interlocked.Read(ref exportByteTotal);
            if (total > 0) GUILayout.Label(string.Format("Attachment bytes: {0:N0} / {1:N0}", Interlocked.Read(ref exportBytes), total));
          } else GUILayout.Label(simpleDiagnosticStatus, style);
        } finally { GUILayout.EndScrollView(); }
      } finally { GUILayout.EndArea(); }
      float w = Math.Min(150f, (simpleWindowRect.width - 24f) / 2f);
      float y = simpleWindowRect.height - 38f;
      var left = new Rect(8, y, w, 28);
      var right = new Rect(simpleWindowRect.width - w - 8, y, w, 28);
      if (ExportBusy) {
        if (runningSimpleDiagnostic && GUI.Button(left, "Cancel export")) exportCancellation.Cancel();
      } else if (simpleConfirmation) {
        if (GUI.Button(left, "Create raw ZIP")) simpleConfirmRequested = true;
      } else if (GUI.Button(left, "New diagnostic")) simpleNewRequested = true;
      if (GUI.Button(right, simpleConfirmation && !ExportBusy ? "Cancel" : "Close")) simpleCloseRequested = true;
    } finally { TryStartAnywhereWindowDrag(id, drag, simpleWindowRect, 0); }
  }
}
}
