#region BSD-2-Clause Licence
/*  Copyright(c) 2014 godarklight, 2021,2023 zer0Kerbal
 *
 *	All rights reserved.
 *
 *	Redistribution and use in source and binary forms, with or without modification,
 *	are permitted provided that the following conditions are met:
 *
 *  * Redistributions of source code must retain the above copyright notice,
 *    this list of conditions and the following disclaimer.
 *  * Redistributions in binary form must reproduce the above copyright notice,
 *    this list of conditions and the following disclaimer in the documentation
 *    and/or other materials provided with the distribution.
 *
 *	THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
 *	"AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
 *	LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR
 *	A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER
 *	OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL,
 *	EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO,
 *	PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR
 *	PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF
 *	LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING
 *	NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS
 *	SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
*/
#endregion

using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace KSPDev.LogConsoleEnhanced {
// Adapted from ExceptionDetectorEnhanced: single/double pass matching, lists,
// grouped issue counts and first mod stack-frame attribution.
sealed class ExceptionMonitor {
  internal sealed class Issue {
    internal string Message, Stack, Source, FilterMessage;
    internal LogType Severity;
    internal long Count;
  }
  readonly object gate = new object();
  readonly Dictionary<string, Issue> issues = new Dictionary<string, Issue>();
  readonly Dictionary<string,string> sourceCache = new Dictionary<string,string>();
  readonly Queue<DateTime> throws = new Queue<DateTime>();
  internal readonly string[] RuleNames = { "SinglePass", "DoublePass", "Whitelist", "Alwayslist" };
  internal readonly string[] Rules = { "[MODULEMANAGER]\n[ModuleManager]\nToolbarControl:\nContractConfigurator.ContractType:\nContractConfigurator.ContractConfigurator:\nContractConfigurator.ContractGroup:\n[Agent]:\nContractConfigurator.OrbitFactory:\nContractConfigurator.ReturnHomeFactory:\nContractConfigurator.NewVesselFactory:\nContractConfigurator.HasCrewFactory:\nContractConfigurator.ExpressionRequirement:\nContractConfigurator.PartValidationFactory:\nContractConfigurator.ReachStateFactory:\nkOS:\n[Filter Extensions 3.2.0.3]:\n[TweakScale]", "PartLoader:\nLoad(Texture):\nLoad(Model):\nLoad(Audio):", "", "" };
  internal bool UseWhitelist = true, UseAlwayslist = true, ShowInfoMessages, FullLog = true, HideKnowns = true;
  string pending = "";
  string logPath;
  internal string Status = "";
  static string SettingsPath { get { return Path.Combine(KSPUtil.ApplicationRootPath, "GameData/KSPDev/LogConsoleEnhanced/Plugins/PluginData/exceptiondetector.cfg"); } }
  internal static bool Matches(string message, string rules) {
    return (rules ?? "").Split(new[] {'\r','\n'}, StringSplitOptions.RemoveEmptyEntries).Any(x => x.Trim().Length > 0 && message.Contains(x.Trim()));
  }
  internal void Start() {
    try {
      Load();
      logPath = Path.Combine(KSPUtil.ApplicationRootPath, "Logs/ExceptionDetector/ed.log");
      Directory.CreateDirectory(Path.GetDirectoryName(logPath));
      File.WriteAllText(logPath, DateTime.Now + Environment.NewLine);
    } catch (Exception ex) { Status = ex.Message; }
    Application.logMessageReceivedThreaded += Capture;
  }
  internal void Stop() { Application.logMessageReceivedThreaded -= Capture; }
  internal void Clear() { lock (gate) { issues.Clear(); throws.Clear(); pending = ""; } }
  internal Issue[] Snapshot(out double rate) { string unused; return Snapshot(out rate, out unused); }
  internal Issue[] Snapshot(out double rate, out string rules) {
    lock (gate) {
      Prune(); rate = throws.Count / 10.0;
      rules = "UseWhitelist=" + UseWhitelist + "\nUseAlwayslist=" + UseAlwayslist + "\nShowInfoMessages=" + ShowInfoMessages
          + "\nFullLog=" + FullLog + "\nHideKnowns=" + HideKnowns + "\n"
          + string.Join("\n", RuleNames.Select((name, i) => "[" + name + "]\n" + Rules[i]));
      return issues.Values.OrderByDescending(x => x.Count).Select(x => new Issue { Message=x.Message, FilterMessage=x.FilterMessage, Stack=x.Stack, Source=x.Source, Severity=x.Severity, Count=x.Count }).ToArray();
    }
  }
  void Prune() { while (throws.Count > 0 && throws.Peek() < DateTime.UtcNow.AddSeconds(-10)) throws.Dequeue(); }
  internal void Capture(string condition, string stack, LogType severity) {
    lock (gate) {
      try {
        condition = condition ?? ""; stack = stack ?? "";
        string filterMessage = condition;
        bool always = UseAlwayslist && Matches(condition, Rules[3]);
        if (!always && UseWhitelist && Matches(condition, Rules[2])) return;
        bool doublePass = Matches(condition, Rules[1]);
        bool singlePass = Matches(condition, Rules[0]);
        if (doublePass) pending = condition;
        if (severity == LogType.Log && !ShowInfoMessages && !always) return;
        if (severity == LogType.Warning || severity == LogType.Error || severity == LogType.Exception || severity == LogType.Assert || always || ShowInfoMessages) {
          if (!doublePass && pending.Length > 0 && severity != LogType.Log) { condition = pending + " --> " + condition; pending = ""; }
          if (doublePass && HideKnowns && severity == LogType.Log && !always) return;
          string key = severity + "\n" + condition;
          Issue issue;
          if (!issues.TryGetValue(key, out issue)) {
            issue = new Issue { Message=condition, FilterMessage=filterMessage, Stack=stack, Severity=severity, Source=FindSource(stack) };
            issues.Add(key, issue);
          }
          issue.Count++;
          if (severity == LogType.Exception) { throws.Enqueue(DateTime.UtcNow); Prune(); }
          if (logPath != null && (FullLog || severity == LogType.Exception || singlePass || always)) {
            File.AppendAllText(logPath, severity + ": " + condition + Environment.NewLine + (issue.Count <= 20 ? stack : "Repeated " + issue.Count + " times") + Environment.NewLine);
          }
        }
      } catch (Exception ex) { Status = ex.Message; }
    }
  }
  string FindSource(string stack) {
    string cached;
    if (sourceCache.TryGetValue(stack, out cached)) return cached;
    string first = "Unknown";
    foreach (var raw in stack.Split('\n')) {
      string line = raw.Trim(); if (line.StartsWith("at ")) line = line.Substring(3);
      int paren = line.IndexOf('('); if (paren < 0) continue;
      string method = line.Substring(0, paren).Trim(); int dot = method.LastIndexOf('.'); if (dot < 0) continue;
      if (first == "Unknown") first = method;
      string typeName = method.Substring(0, dot);
      foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies()) {
        try {
          if (assembly.GetType(typeName, false) != null && assembly.Location.IndexOf("GameData", StringComparison.OrdinalIgnoreCase) >= 0) {
            return sourceCache[stack] = assembly.GetName().Name + " / " + method;
          }
        } catch { }
      }
    }
    return sourceCache[stack] = first;
  }
  internal void SetRule(int index, string value) { lock (gate) Rules[index] = value; }
  internal void SetOptions(bool whitelist, bool always, bool info, bool full, bool hide) {
    lock (gate) { UseWhitelist=whitelist; UseAlwayslist=always; ShowInfoMessages=info; FullLog=full; HideKnowns=hide; }
  }
  void Load() {
    string path = SettingsPath;
    if (!File.Exists(path)) path = Path.Combine(KSPUtil.ApplicationRootPath, "GameData/ExceptionDetectorEnhanced/PluginData/settings.cfg");
    if (!File.Exists(path)) return;
    var root = ConfigNode.Load(path); if (root == null) return;
    var node = root.GetNode("ExceptionDetectorEnhanced") ?? root.GetNode("ExceptionDetectorUpdated");
    if (node == null || (node = node.GetNode("Config")) == null) return;
    for (int i=0;i<Rules.Length;i++) { var n=node.GetNode(RuleNames[i]); if(n!=null) Rules[i]=string.Join("\n", n.values.Cast<ConfigNode.Value>().Select(v=>v.value).ToArray()); }
    bool b;
    if(bool.TryParse(node.GetValue("UseWhitelist"),out b)) UseWhitelist=b;
    if(bool.TryParse(node.GetValue("UseAlwayslist"),out b)) UseAlwayslist=b;
    if(bool.TryParse(node.GetValue("ShowInfoMessages"),out b)) ShowInfoMessages=b;
    if(bool.TryParse(node.GetValue("ShowFullLog"),out b)) FullLog=b;
    if(bool.TryParse(node.GetValue("HideKnowns"),out b)) HideKnowns=b;
  }
  internal void Save() {
    lock(gate) try {
      var file=new ConfigNode(); var node=file.AddNode("ExceptionDetectorEnhanced").AddNode("Config");
      node.AddValue("UseWhitelist",UseWhitelist); node.AddValue("UseAlwayslist",UseAlwayslist); node.AddValue("ShowInfoMessages",ShowInfoMessages); node.AddValue("ShowFullLog",FullLog); node.AddValue("HideKnowns",HideKnowns);
      for(int i=0;i<Rules.Length;i++) { var n=node.AddNode(RuleNames[i]); int j=0; foreach(var line in Rules[i].Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)) n.AddValue("rule"+(++j),line.Trim()); }
      Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)); file.Save(SettingsPath); Status="Settings saved.";
    } catch(Exception ex) { Status=ex.Message; }
  }
}
}
