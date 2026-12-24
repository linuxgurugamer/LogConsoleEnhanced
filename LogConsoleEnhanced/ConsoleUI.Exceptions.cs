using UnityEngine;
namespace KSPDev.LogConsoleEnhanced {
sealed partial class ConsoleUI {
  readonly ExceptionMonitor exceptionMonitor = new ExceptionMonitor();
  Vector2 exceptionScroll;
  bool exceptionRulesVisible, exceptionWrap = true;
  int exceptionRuleIndex;
  string exceptionSearch = "";
  ExceptionMonitor.Issue[] exceptionRows = new ExceptionMonitor.Issue[0];
  double exceptionRate;
  void GUIExceptionTab() {
    if (Event.current.type == EventType.Layout) exceptionRows = exceptionMonitor.Snapshot(out exceptionRate);
    GUILayout.Label("Exceptions/sec (10 seconds): " + exceptionRate.ToString("F1") + " | Distinct issues: " + exceptionRows.Length);
    GUILayout.BeginHorizontal();
    if (GUILayout.Button("Clear issues")) guiActions.Add(() => exceptionMonitor.Clear());
    if (GUILayout.Button(exceptionRulesVisible ? "Hide settings" : "Settings / rules")) guiActions.Add(() => exceptionRulesVisible = !exceptionRulesVisible);
    exceptionWrap = GUILayout.Toggle(exceptionWrap, "Wrap");
    GUILayout.EndHorizontal();
    if (exceptionRulesVisible) {
      bool white=GUILayout.Toggle(exceptionMonitor.UseWhitelist,"Use whitelist");
      bool always=GUILayout.Toggle(exceptionMonitor.UseAlwayslist,"Use alwayslist");
      bool info=GUILayout.Toggle(exceptionMonitor.ShowInfoMessages,"Include INFO");
      bool full=GUILayout.Toggle(exceptionMonitor.FullLog,"Full disk log");
      bool hide=GUILayout.Toggle(exceptionMonitor.HideKnowns,"Hide known loader INFO");
      exceptionMonitor.SetOptions(white,always,info,full,hide);
      exceptionRuleIndex=GUILayout.Toolbar(exceptionRuleIndex,exceptionMonitor.RuleNames);
      exceptionMonitor.SetRule(exceptionRuleIndex,GUILayout.TextArea(exceptionMonitor.Rules[exceptionRuleIndex],GUILayout.Height(75)));
      if(GUILayout.Button("Save detector settings")) exceptionMonitor.Save();
    }
    GUILayout.Label(exceptionMonitor.Status);
    GUILayout.BeginHorizontal(); GUILayout.Label("Filter",GUILayout.ExpandWidth(false)); exceptionSearch=GUILayout.TextField(exceptionSearch); GUILayout.EndHorizontal();
    GUILayout.Label("Click an issue to set the Log Console filter and copy its message and stack trace.");
    exceptionScroll=GUILayout.BeginScrollView(exceptionScroll,GUILayout.ExpandHeight(true));
    var style=new GUIStyle(GUI.skin.button) { wordWrap=exceptionWrap, alignment=TextAnchor.MiddleLeft, richText=false };
    foreach(var issue in exceptionRows) {
      if(exceptionSearch.Length>0 && (issue.Message+" "+issue.Source+" "+issue.Stack).IndexOf(exceptionSearch,System.StringComparison.OrdinalIgnoreCase)<0) continue;
      if(GUILayout.Button(issue.Count+" x ["+issue.Severity+"] "+issue.Source+" : "+issue.Message,style)) {
        guiActions.Add(() => {
          GuiActionAcceptQuickFilter();
          quickFilterStr = QuickFilter.Normalize(issue.FilterMessage);
          if (quickFilterStr.Length == 0) quickFilterStr = QuickFilter.Normalize(issue.Source);
          enabledFilters = new string[0];
          RefreshActiveFilters();
          consoleTab = 0;
          GUIUtility.systemCopyBuffer = issue.Message + "\n" + issue.Stack;
        });
      }
    }
    GUILayout.EndScrollView();
  }
}
}
