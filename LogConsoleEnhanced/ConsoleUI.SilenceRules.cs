// Kerbal Development tools.
// This software is distributed under Public Domain license.

using System;
using System.Linq;
using KSPDev.ConfigUtils;
using KSPDev.GUIUtils;
using UnityEngine;

namespace KSPDev.LogConsoleEnhanced {

sealed partial class ConsoleUI {
  const int SilenceWindowId = 19450510;
  bool silenceWindowOpen;
  Rect silenceWindowRect;
  Vector2 silenceRuleScroll;
  LogFilter.Rule[] silenceRules = new LogFilter.Rule[0];
  LogFilter.Statistics silenceStats = LogFilter.GetStatistics();
  string silenceWarning = "";
  string silenceStatus = "";
  LogFilter.Rule editedSilenceRule;
  string silenceRuleDraft = "";
  bool silenceRuleIsPrefix;

  /// <summary>Snapshot statistics and rule rows at the same layout boundary as the log list.</summary>
  void RefreshSilenceUI() {
    silenceStats = LogFilter.GetStatistics();
    silenceWarning = silenceStats.WarningText();
    if (silenceWindowOpen) {
      silenceRules = LogFilter.GetRules();
    }
  }

  void GUICreateSilenceToolbar() {
    using (new GUILayout.HorizontalScope()) {
      if (GUILayout.Button("Manage Silence Rules", MinSizeLayout)) {
        guiActions.Add(GuiActionOpenSilenceWindow);
      }
      var bypass = GUILayout.Toggle(
          LogFilter.bypassSilenceRules, "Bypass silence rules", MinSizeLayout);
      if (bypass != LogFilter.bypassSilenceRules) {
        guiActions.Add(() => GuiActionSetBypass(bypass));
      }
      GUILayout.FlexibleSpace();
    }
    using (new GUILayout.HorizontalScope()) {
      GUILayout.Label("Silenced:", MinSizeLayout);
      using (new GuiColorScope(contentColor: Color.green))
        GUILayout.Label(string.Format("INFO {0:N0}", silenceStats.silenced[0]), MinSizeLayout);
      GUILayout.Label("|", MinSizeLayout);
      using (new GuiColorScope(contentColor: Color.yellow))
        GUILayout.Label(string.Format("WARN {0:N0}", silenceStats.silenced[1]), MinSizeLayout);
      GUILayout.Label("|", MinSizeLayout);
      using (new GuiColorScope(contentColor: Color.red))
        GUILayout.Label(string.Format("ERROR {0:N0}", silenceStats.silenced[2]), MinSizeLayout);
      GUILayout.Label("|", MinSizeLayout);
      using (new GuiColorScope(contentColor: exceptionLogColor))
        GUILayout.Label(string.Format("EXC {0:N0}", silenceStats.silenced[3]), MinSizeLayout);
      GUILayout.FlexibleSpace();
    }
    if (LogFilter.bypassSilenceRules) {
      using (new GuiColorScope(contentColor: warningLogColor)) {
        GUILayout.Label("Bypass ON: new messages ignore silence rules. Previously discarded"
                        + " messages cannot be recovered in this console.");
      }
    }
    if (!silenceWindowOpen && silenceStatus.Length > 0) {
      using (new GuiColorScope(contentColor: warningLogColor)) {
        GUILayout.Label(silenceStatus);
      }
    }
  }

  void GuiActionOpenSilenceWindow() {
    GuiActionAcceptQuickFilter();
    if (!silenceWindowOpen) {
      var width = Math.Min(760, Screen.width - 2 * Margin);
      var height = Math.Min(500, Screen.height - 2 * Margin);
      silenceWindowRect = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2,
                                  width, height);
      silenceRuleScroll = Vector2.zero;
      GuiActionResetRuleEditor();
      silenceWindowOpen = true;
    }
  }

  void GUISilenceRulesWindow(int windowId) {
    HandleAnywhereWindowDrag(windowId, silenceWindowRect);
    using (new GUILayout.HorizontalScope()) {
      GUILayout.Label(string.Format("Session: {0:N0} incoming / {1:N0} silenced",
          silenceStats.received.Sum(), silenceStats.silenced.Sum()));
      if (GUILayout.Button("Reset counters", MinSizeLayout)) {
        guiActions.Add(LogFilter.ResetStatistics);
      }
      if (GUILayout.Button("Close", MinSizeLayout)) {
        guiActions.Add(() => {
          silenceWindowOpen = false;
          GuiActionResetRuleEditor();
        });
      }
    }
    using (new GUILayout.HorizontalScope()) {
      for (var i = 0; i < LogFilter.severityNames.Length; ++i) {
        GUILayout.Label(string.Format("{0}: {1:N0}/{2:N0}",
            LogFilter.severityNames[i], silenceStats.silenced[i], silenceStats.received[i]));
      }
    }
    GUILayout.Label("Silenced / incoming per severity; counts are for new messages, not groups.");
    GUILayout.Label(string.Format("Retention: {0:N0} per severity in {1} mode (settings.cfg)",
                                  GetCurrentAggregator().RetentionLimit, logShowMode));
    if (silenceWarning.Length > 0) {
      using (new GuiColorScope(contentColor: warningLogColor)) {
        GUILayout.Label(silenceWarning);
      }
    }

    var bypass = GUILayout.Toggle(LogFilter.bypassSilenceRules, "Bypass silence rules (temporary)");
    if (bypass != LogFilter.bypassSilenceRules) {
      guiActions.Add(() => GuiActionSetBypass(bypass));
    }
    GUILayout.Label("Rules apply to source names, not Quick Filter text. Bypass affects new logs.");

    var labelStyle = new GUIStyle(GUI.skin.label) { wordWrap = true };
    var listHeight = Math.Max(90, silenceWindowRect.height - 265);
    using (var scroll = new GUILayout.ScrollViewScope(
        silenceRuleScroll, GUILayout.Height(listHeight))) {
      silenceRuleScroll = scroll.scrollPosition;
      if (silenceRules.Length == 0) {
        GUILayout.Label("No silence rules.");
      }
      foreach (var rule in silenceRules) {
        using (new GUILayout.HorizontalScope()) {
          GUILayout.Label(rule.isPrefix ? "Prefix" : "Exact", GUILayout.Width(55));
          GUILayout.Label(rule.pattern, labelStyle, GUILayout.ExpandWidth(true));
          if (GUILayout.Button("Edit", MinSizeLayout)) {
            guiActions.Add(() => GuiActionEditRule(rule));
          }
          if (GUILayout.Button("Remove", MinSizeLayout)) {
            guiActions.Add(() => GuiActionRemoveRule(rule));
          }
        }
      }
    }

    GUILayout.Label(editedSilenceRule == null ? "Add rule" : "Edit rule");
    using (new GUILayout.HorizontalScope()) {
      silenceRuleDraft = GUILayout.TextField(silenceRuleDraft, GUILayout.ExpandWidth(true));
      silenceRuleIsPrefix = GUILayout.Toggle(silenceRuleIsPrefix, "Prefix", MinSizeLayout);
      if (GUILayout.Button(editedSilenceRule == null ? "Add" : "Save", MinSizeLayout)) {
        var draft = silenceRuleDraft;
        var isPrefix = silenceRuleIsPrefix;
        var original = editedSilenceRule;
        guiActions.Add(() => GuiActionSaveRule(original, draft, isPrefix));
      }
      if (GUILayout.Button("Cancel", MinSizeLayout)) {
        guiActions.Add(GuiActionResetRuleEditor);
      }
    }
    using (new GuiColorScope(contentColor: silenceStatus.Length > 0 ? warningLogColor : Color.gray)) {
      GUILayout.Label(silenceStatus.Length > 0 ? silenceStatus :
          "Known logging wrappers are protected. Exact/prefix matching is case-sensitive.");
    }
    GUI.DragWindow();
  }

  void GuiActionEditRule(LogFilter.Rule rule) {
    editedSilenceRule = rule;
    silenceRuleDraft = rule.pattern;
    silenceRuleIsPrefix = rule.isPrefix;
    silenceStatus = "";
  }

  void GuiActionResetRuleEditor() {
    editedSilenceRule = null;
    silenceRuleDraft = "";
    silenceRuleIsPrefix = false;
    silenceStatus = "";
  }

  void GuiActionSaveRule(LogFilter.Rule original, string pattern, bool isPrefix) {
    string error;
    if (!LogFilter.TrySetRule(original, pattern, isPrefix, out error)) {
      silenceStatus = error;
      return;
    }
    GuiActionResetRuleEditor();
    SaveSilenceRulesAndRefresh();
  }

  void GuiActionRemoveRule(LogFilter.Rule rule) {
    if (LogFilter.RemoveRule(rule)) {
      if (editedSilenceRule != null && editedSilenceRule.pattern == rule.pattern
          && editedSilenceRule.isPrefix == rule.isPrefix) {
        GuiActionResetRuleEditor();
      }
      SaveSilenceRulesAndRefresh();
    }
  }

  void GuiActionSetBypass(bool enabled) {
    GuiActionAcceptQuickFilter();
    LogFilter.SetBypass(enabled);
    // Turning bypass off re-applies current rules to any matching records captured while on.
    RefreshAggregatorsForSilence();
  }

  void SaveSilenceRulesAndRefresh() {
    try {
      ConfigAccessor.WriteFieldsFromType(typeof(LogFilter), null /* instance */);
    } catch (Exception ex) {
      silenceStatus = "Rules changed for this session, but settings.cfg could not be saved: "
          + ex.Message;
    }
    RefreshAggregatorsForSilence();
  }

  void RefreshAggregatorsForSilence() {
    rawLogAggregator.UpdateFilter();
    collapseLogAggregator.UpdateFilter();
    smartLogAggregator.UpdateFilter();
    snapshotLogAggregator.UpdateFilter();
    logsViewChanged = true;
  }
}

} // namespace KSPDev.LogConsoleEnhanced
