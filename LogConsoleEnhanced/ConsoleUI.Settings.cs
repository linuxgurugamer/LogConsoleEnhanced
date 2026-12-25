// This software is distributed under Public Domain license.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KSPDev.ConfigUtils;
using KSPDev.GUIUtils;
using UnityEngine;

namespace KSPDev.LogConsoleEnhanced {

sealed partial class ConsoleUI {
  const int SettingsWindowId = 19450511;
  static readonly string[] settingsTabs = {
      "General", "Appearance", "Retention", "Disk logging", "Source overrides", "Silence rules"
  };
  static readonly string[] aggregatorNames = { "Raw", "Collapsed", "Smart", "Disk logger" };
  bool settingsWindowOpen;
  Rect settingsWindowRect;
  Vector2 settingsScroll;
  int settingsTab;
  string settingsStatus = "";
  SettingsDraft settingsDraft;

  // Drafts are deliberately separate from live fields; closing the window discards unsaved edits.
  sealed class SettingsDraft {
    internal string hotkey, displayedRows;
    internal bool interception, opaque, highlightMatches;
    internal string[] colors = new string[6];
    internal string[] retention = new string[4], buffers = new string[4];
    internal bool diskEnabled, infoFile, warningFile, errorFile;
    internal string directory, prefix, timestamp, files, sizeMb, ageHours;
    internal string exactOverrides, prefixOverrides;
  }

  BaseLogAggregator[] SettingsAggregators() {
    return new BaseLogAggregator[] { rawLogAggregator, collapseLogAggregator,
                                     smartLogAggregator, diskLogAggregator };
  }

  static string FormatColor(Color color) {
    return string.Format(CultureInfo.InvariantCulture, "{0:G9},{1:G9},{2:G9},{3:G9}",
                         color.r, color.g, color.b, color.a);
  }

  static Color ToColor(float[] values) {
    return new Color(values[0], values[1], values[2], values[3]);
  }

  SettingsDraft ReadSettingsDraft() {
    var draft = new SettingsDraft {
        displayedRows = LogsPerPage.ToString(CultureInfo.InvariantCulture),
        hotkey = toggleKey.ToString(), interception = LogInterceptor.enableInterception,
        opaque = solidBackground, highlightMatches = highlightFilterMatches,
        colors = new[] { FormatColor(infoLogColor), FormatColor(warningLogColor),
            FormatColor(errorLogColor), FormatColor(exceptionLogColor),
            FormatColor(solidBackgroundColor), FormatColor(filterHighlightColor) },
        diskEnabled = diskLogAggregator.enableLogger,
        infoFile = diskLogAggregator.writeInfoFile,
        warningFile = diskLogAggregator.writeWarningFile,
        errorFile = diskLogAggregator.writeErrorFile,
        directory = diskLogAggregator.logFilePath,
        prefix = diskLogAggregator.logFilePrefix,
        timestamp = diskLogAggregator.logTsFormat,
        files = diskLogAggregator.totalFiles.ToString(CultureInfo.InvariantCulture),
        sizeMb = diskLogAggregator.totalSizeMb.ToString(CultureInfo.InvariantCulture),
        ageHours = diskLogAggregator.maxAgeHours.ToString(CultureInfo.InvariantCulture),
        exactOverrides = string.Join("\n", LogInterceptor.GetSourceOverrides(false)),
        prefixOverrides = string.Join("\n", LogInterceptor.GetSourceOverrides(true))
    };
    var aggregators = SettingsAggregators();
    for (var i = 0; i < aggregators.Length; ++i) {
      draft.retention[i] = aggregators[i].RetentionLimit.ToString(CultureInfo.InvariantCulture);
      draft.buffers[i] = aggregators[i].BufferLimit.ToString(CultureInfo.InvariantCulture);
    }
    return draft;
  }

  void GuiActionOpenSettingsWindow() {
    GuiActionAcceptQuickFilter();
    if (settingsWindowOpen) {
      return;
    }
    var width = Math.Min(790, Screen.width - 2 * Margin);
    var height = Math.Min(590, Screen.height - 2 * Margin);
    settingsWindowRect = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2,
                                 width, height);
    settingsDraft = ReadSettingsDraft();
    settingsStatus = "";
    settingsScroll = Vector2.zero;
    settingsTab = 0;
    settingsWindowOpen = true;
  }

  void GUISettingsWindow(int id) {
    HandleAnywhereWindowDrag(id, settingsWindowRect);
    var tab = GUILayout.SelectionGrid(settingsTab, settingsTabs, 3);
    if (tab != settingsTab) {
      guiActions.Add(() => {
        settingsTab = tab;
        settingsScroll = Vector2.zero;
      });
    }
    using (var scroll = new GUILayout.ScrollViewScope(settingsScroll,
        GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true))) {
      settingsScroll = scroll.scrollPosition;
      switch (settingsTab) {
        case 0: GUIGeneralSettings(); break;
        case 1: GUIAppearanceSettings(); break;
        case 2: GUIRetentionSettings(); break;
        case 3: GUIDiskSettings(); break;
        case 4: GUIOverrideSettings(); break;
        case 5: GUISilenceSettings(); break;
      }
    }
    GUILayout.Label(settingsStatus.Length == 0
        ? "Apply saves changes. Cancel closes without applying unsaved edits." : settingsStatus,
        new GUIStyle(GUI.skin.label) { wordWrap = true });
    using (new GUILayout.HorizontalScope()) {
      if (GUILayout.Button("Apply", MinSizeLayout)) {
        guiActions.Add(GuiActionApplySettings);
      }
      if (GUILayout.Button("Revert unsaved", MinSizeLayout)) {
        guiActions.Add(() => { settingsDraft = ReadSettingsDraft(); settingsStatus = ""; });
      }
      GUILayout.FlexibleSpace();
      if (GUILayout.Button("Close / Cancel", MinSizeLayout)) {
        guiActions.Add(() => { settingsWindowOpen = false; settingsDraft = null; });
      }
    }
    GUI.DragWindow();
  }

  static string SettingsField(string label, string value) {
    using (new GUILayout.HorizontalScope()) {
      GUILayout.Label(label, GUILayout.Width(190));
      return GUILayout.TextField(value ?? "", GUILayout.ExpandWidth(true));
    }
  }

  void GUIGeneralSettings() {
    GUILayout.Label("Console hotkey (Unity KeyCode name, e.g. BackQuote or F10)");
    settingsDraft.hotkey = SettingsField("Console toggle key", settingsDraft.hotkey);
    settingsDraft.interception = GUILayout.Toggle(settingsDraft.interception,
        "Enable log interception (restart KSP to apply)");
    GUILayout.Label("Window size and position are saved automatically in session.cfg.");
    if (GUILayout.Button("Reset console window size and position", MinSizeLayout)) {
      guiActions.Add(() => {
        pendingWindowRect = DefaultConsoleRect();
      });
    }
  }

  void GUIAppearanceSettings() {
    settingsDraft.opaque = GUILayout.Toggle(settingsDraft.opaque, "Solid console background");
    settingsDraft.highlightMatches = GUILayout.Toggle(settingsDraft.highlightMatches, "Highlight filter matches");
    GUILayout.Label("Colors: red, green, blue, alpha (each 0–1; decimal point).");
    var labels = new[] { "INFO", "WARNING", "ERROR", "EXCEPTION", "Solid background", "Filter highlight" };
    for (var i = 0; i < labels.Length; ++i) {
      using (new GUILayout.HorizontalScope()) {
        GUILayout.Label(labels[i], GUILayout.Width(160));
        settingsDraft.colors[i] = GUILayout.TextField(settingsDraft.colors[i], GUILayout.ExpandWidth(true));
        float[] rgba;
        var swatch = GUILayoutUtility.GetRect(28, 18, GUILayout.Width(28), GUILayout.Height(18));
        if (Event.current.type == EventType.Repaint && SettingsValidation.TryColor(settingsDraft.colors[i], out rgba)) {
          var old = GUI.color;
          GUI.color = ToColor(rgba);
          GUI.DrawTexture(swatch, Texture2D.whiteTexture);
          GUI.color = old;
        }
      }
    }
    float[] background;
    bool validBackground = SettingsValidation.TryColor(settingsDraft.colors[4], out background);
    using (new GUILayout.HorizontalScope()) {
      GUILayout.Label("Background alpha", GUILayout.Width(160));
      using (new GuiEnabledStateScope(validBackground)) {
        float alpha = validBackground ? background[3] : 1f;
        float updatedAlpha = GUILayout.HorizontalSlider(alpha, 0f, 1f, GUILayout.ExpandWidth(true));
        GUILayout.Label(string.Format(CultureInfo.InvariantCulture, "{0:P0}", updatedAlpha), GUILayout.Width(55));
        if (validBackground && updatedAlpha != alpha) {
          background[3] = updatedAlpha;
          settingsDraft.colors[4] = FormatColor(ToColor(background));
        }
      }
    }
    GUILayout.Label("Alpha controls the custom console and Export Data backgrounds; 100% is opaque. Settings remains opaque. Apply saves the preview.");
  }

  void GUIRetentionSettings() {
    settingsDraft.displayedRows = SettingsField("Maximum displayed rows", settingsDraft.displayedRows);
    GUILayout.Label("Rows per page (1–100000). Filtering still searches all retained records.");
    GUILayout.Label("In-memory record limits are per severity. Buffer size must be at least 1.");
    GUILayout.Label("Reducing a limit immediately evicts excess retained records.");
    for (var i = 0; i < aggregatorNames.Length; ++i) {
      GUILayout.Label(aggregatorNames[i]);
      settingsDraft.retention[i] = SettingsField(
          i == 3 ? "Max records (disk: unused)" : "Max records per severity", settingsDraft.retention[i]);
      settingsDraft.buffers[i] = SettingsField("Raw buffer size", settingsDraft.buffers[i]);
    }
    GUILayout.Label("Disk log file retention is controlled separately. Existing paused snapshots remain unchanged until resumed.");
  }

  void GUIDiskSettings() {
    GUILayout.Label("File path, filenames, enable flags and cleanup policy take effect after restarting KSP.");
    settingsDraft.diskEnabled = GUILayout.Toggle(settingsDraft.diskEnabled, "Enable persistent logging");
    settingsDraft.directory = SettingsField("Log directory", settingsDraft.directory);
    GUILayout.Label("Default archive folder: " + LogPaths.PersistentDirectory);
    settingsDraft.prefix = SettingsField("Filename prefix", settingsDraft.prefix);
    settingsDraft.timestamp = SettingsField("Timestamp format", settingsDraft.timestamp);
    settingsDraft.infoFile = GUILayout.Toggle(settingsDraft.infoFile, "Write INFO file (all severities)");
    settingsDraft.warningFile = GUILayout.Toggle(settingsDraft.warningFile, "Write WARNING file");
    settingsDraft.errorFile = GUILayout.Toggle(settingsDraft.errorFile, "Write ERROR file");
    GUILayout.Label("Cleanup limits: -1 or 0 disables the corresponding rule.");
    settingsDraft.files = SettingsField("Maximum files", settingsDraft.files);
    settingsDraft.sizeMb = SettingsField("Maximum total size (MB)", settingsDraft.sizeMb);
    settingsDraft.ageHours = SettingsField("Maximum age (hours)", settingsDraft.ageHours);
  }

  void GUIOverrideSettings() {
    GUILayout.Label("One source or prefix per line. Overrides skip logging wrappers and apply to newly captured logs.");
    GUILayout.Label("Exact source overrides");
    settingsDraft.exactOverrides = GUILayout.TextArea(settingsDraft.exactOverrides ?? "", GUILayout.MinHeight(100));
    GUILayout.Label("Prefix source overrides");
    settingsDraft.prefixOverrides = GUILayout.TextArea(settingsDraft.prefixOverrides ?? "", GUILayout.MinHeight(100));
    GUILayout.Label("ModuleManager's built-in wrapper prefix is always protected and restored on Apply.");
  }

  void GUISilenceSettings() {
    GUILayout.Label("Manage exact and prefix silence rules using the protected rule editor. Changes there are saved immediately.");
    if (GUILayout.Button("Open Manage Silence Rules", MinSizeLayout)) {
      guiActions.Add(GuiActionOpenSilenceWindow);
    }
    GUILayout.Label("Silence rules affect capture, not Quick Filter. Bypass remains session-only.");
  }

  void GuiActionApplySettings() {
    if (settingsDraft == null) {
      return;
    }
    var d = settingsDraft;
    KeyCode key;
    if (!Enum.TryParse(d.hotkey.Trim(), true, out key)
        || !Enum.IsDefined(typeof(KeyCode), key) || key == KeyCode.None) {
      settingsStatus = "General: enter a valid non-None Unity KeyCode.";
      return;
    }
    var colors = new Color[6];
    for (var i = 0; i < colors.Length; ++i) {
      float[] rgba;
      if (!SettingsValidation.TryColor(d.colors[i], out rgba)) {
        settingsStatus = "Appearance: invalid RGBA color #" + (i + 1) + ".";
        return;
      }
      colors[i] = ToColor(rgba);
    }
    int displayedRows;
    if (!SettingsValidation.TryInteger(d.displayedRows, 1, out displayedRows) || displayedRows > 100000) {
      settingsStatus = "Retention: maximum displayed rows must be between 1 and 100000.";
      return;
    }
    var retention = new int[4];
    var buffers = new int[4];
    for (var i = 0; i < retention.Length; ++i) {
      if (!SettingsValidation.TryInteger(d.retention[i], 0, out retention[i])
          || !SettingsValidation.TryInteger(d.buffers[i], 1, out buffers[i])) {
        settingsStatus = "Retention: invalid non-negative limit or positive buffer for " + aggregatorNames[i] + ".";
        return;
      }
    }
    int files, mb;
    float hours;
    if (!SettingsValidation.TryInteger(d.files, -1, out files)
        || !SettingsValidation.TryInteger(d.sizeMb, -1, out mb)
        || !SettingsValidation.TryAge(d.ageHours, out hours)) {
      settingsStatus = "Disk logging: invalid cleanup limits.";
      return;
    }
    var diskError = SettingsValidation.ValidateDiskNames(d.directory, d.prefix, d.timestamp);
    if (diskError.Length > 0) {
      settingsStatus = "Disk logging: " + diskError;
      return;
    }
    var exact = SettingsValidation.ParseRules(d.exactOverrides);
    var prefixes = SettingsValidation.ParseRules(d.prefixOverrides);

    // All fields are validated before changing a live value. Disk files are not reopened.
    if (maximumDisplayedRows != displayedRows) {
      maximumDisplayedRows = displayedRows;
      GuiActionSetLogPage(0);
    }
    toggleKey = key;
    LogInterceptor.enableInterception = d.interception;
    solidBackground = d.opaque;
    if (highlightFilterMatches != d.highlightMatches) {
      temporaryHighlightMatches = null;
    }
    highlightFilterMatches = d.highlightMatches;
    infoLogColor = colors[0]; warningLogColor = colors[1]; errorLogColor = colors[2];
    exceptionLogColor = colors[3]; solidBackgroundColor = colors[4]; filterHighlightColor = colors[5];
    var aggregators = SettingsAggregators();
    for (var i = 0; i < aggregators.Length; ++i) {
      if (aggregators[i].RetentionLimit != retention[i] || aggregators[i].BufferLimit != buffers[i]) {
        aggregators[i].ConfigureLimits(retention[i], buffers[i], i != 3);
      }
    }
    diskLogAggregator.enableLogger = d.diskEnabled;
    diskLogAggregator.logFilePath = LogPaths.UpgradePersistentDirectory(KSPUtil.ApplicationRootPath, d.directory);
    diskLogAggregator.logFilePrefix = d.prefix;
    diskLogAggregator.logTsFormat = d.timestamp;
    diskLogAggregator.writeInfoFile = d.infoFile;
    diskLogAggregator.writeWarningFile = d.warningFile;
    diskLogAggregator.writeErrorFile = d.errorFile;
    diskLogAggregator.totalFiles = files;
    diskLogAggregator.totalSizeMb = mb;
    diskLogAggregator.maxAgeHours = hours;
    if (!LogInterceptor.GetSourceOverrides(false).SequenceEqual(exact)
        || !LogInterceptor.GetSourceOverrides(true).SequenceEqual(prefixes)) {
      LogInterceptor.ReplaceSourceOverrides(exact, prefixes);
      LogFilter.ResetRecent();
    }
    logsViewChanged = true;

    var failures = new List<string>();
    SaveSettingsGroup(typeof(ConsoleUI), null, failures);
    SaveSettingsGroup(typeof(LogInterceptor), null, failures);
    foreach (var aggregator in aggregators) {
      SaveSettingsGroup(aggregator.GetType(), aggregator, failures);
    }
    settingsDraft = ReadSettingsDraft();
    settingsStatus = failures.Count == 0
        ? "Settings saved. Restart KSP for interception and disk-file changes."
        : "Settings applied in memory; save failed for: " + string.Join("; ", failures.ToArray());
  }

  static void SaveSettingsGroup(Type type, object instance, List<string> failures) {
    try {
      ConfigAccessor.WriteFieldsFromType(type, instance);
    } catch (Exception ex) {
      failures.Add(type.Name + ": " + ex.Message);
    }
  }
}

} // namespace KSPDev.LogConsoleEnhanced
