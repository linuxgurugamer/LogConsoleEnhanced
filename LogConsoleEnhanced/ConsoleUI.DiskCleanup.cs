using System;
using KSPDev.GUIUtils;
using UnityEngine;

namespace KSPDev.LogConsoleEnhanced {

sealed partial class ConsoleUI {
  bool confirmDiskCleanup;
  string diskCleanupStatus = "";

  void GUICreateDiskCleanupToolbar() {
    using (new GUILayout.HorizontalScope()) {
      if (GUILayout.Button("Clear disk logs...", MinSizeLayout)) {
        guiActions.Add(() => {
          GuiActionAcceptQuickFilter();
          confirmDiskCleanup = true;
          diskCleanupStatus = "";
        });
      }
      if (GUILayout.Button("Settings", MinSizeLayout)) {
        guiActions.Add(GuiActionOpenSettingsWindow);
      }
      GUILayout.FlexibleSpace();
    }
    if (confirmDiskCleanup) {
      GUILayout.Label("Delete archived log files in " + LogPaths.PersistentDirectory + "? Active files are kept.");
      using (new GUILayout.HorizontalScope()) {
        if (GUILayout.Button("Delete archived logs", MinSizeLayout)) {
          guiActions.Add(GuiActionClearDiskLogs);
        }
        if (GUILayout.Button("Cancel", MinSizeLayout)) {
          guiActions.Add(() => confirmDiskCleanup = false);
        }
      }
    }
    if (diskCleanupStatus.Length > 0) {
      GUILayout.Label(diskCleanupStatus);
    }
  }

  void GuiActionClearDiskLogs() {
    if (!confirmDiskCleanup) {
      return;
    }
    confirmDiskCleanup = false;
    try {
      diskCleanupStatus = diskLogAggregator.ClearArchivedLogs().Summary;
    } catch (Exception ex) {
      diskCleanupStatus = "Disk log cleanup failed: " + ex.Message;
    }
  }
}

} // namespace KSPDev.LogConsoleEnhanced
