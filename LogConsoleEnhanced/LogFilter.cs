// Kerbal Development tools.
// Author: igor.zavoychinskiy@gmail.com
// This software is distributed under Public Domain license.

using System;
using System.Collections.Generic;
using System.Linq;
using KSPDev.ConfigUtils;
using UnityEngine;

namespace KSPDev.LogConsoleEnhanced {

/// <summary>Source silence rules and capture-level diagnostics (not Quick Filter rules).</summary>
[PersistentFieldsFileAttribute("KSPDev/LogConsoleEnhanced/Plugins/PluginData/settings.cfg", "LogFilter")]
static class LogFilter {
  [PersistentField("PrefixMatchFilter/sourcePrefix", isCollection = true)]
  public static List<string> prefixFilter = new List<string>();

  [PersistentField("ExactMatchFilter/source", isCollection = true)]
  public static HashSet<string> exactFilter = new HashSet<string>();

  // A temporary debugging option; deliberately not persisted.
  internal static bool bypassSilenceRules { get; private set; }

  internal const int RecentWindowSize = 500;
  internal const int MinimumWarningSample = 100;
  internal const int WarningPercentage = 80;

  internal static readonly string[] severityNames = { "INFO", "WARNING", "ERROR", "EXCEPTION" };
  static readonly long[] received = new long[4];
  static readonly long[] silenced = new long[4];
  static readonly int[] recentReceived = new int[4];
  static readonly int[] recentSilenced = new int[4];
  // Positive entries are retained, negative entries are silenced. Magnitude is severity + 1.
  static readonly Queue<int> recent = new Queue<int>(RecentWindowSize);

  internal sealed class Rule {
    internal readonly string pattern;
    internal readonly bool isPrefix;
    internal Rule(string pattern, bool isPrefix) {
      this.pattern = pattern;
      this.isPrefix = isPrefix;
    }
  }

  internal sealed class Statistics {
    internal readonly long[] received;
    internal readonly long[] silenced;
    internal readonly int[] recentReceived;
    internal readonly int[] recentSilenced;

    internal Statistics(long[] received, long[] silenced, int[] recentReceived, int[] recentSilenced) {
      this.received = (long[]) received.Clone();
      this.silenced = (long[]) silenced.Clone();
      this.recentReceived = (int[]) recentReceived.Clone();
      this.recentSilenced = (int[]) recentSilenced.Clone();
    }

    internal bool IsHighSilenceRate(int total, int discarded) {
      return total >= MinimumWarningSample && discarded * 100 >= total * WarningPercentage;
    }

    internal string WarningText() {
      var total = recentReceived.Sum();
      var discarded = recentSilenced.Sum();
      if (IsHighSilenceRate(total, discarded)) {
        return string.Format("Silence rules discarded {0:P0} of the last {1} incoming messages.",
                             (double) discarded / total, total);
      }
      var excessiveLevels = new List<string>();
      for (var i = 0; i < severityNames.Length; ++i) {
        if (IsHighSilenceRate(recentReceived[i], recentSilenced[i])) {
          excessiveLevels.Add(string.Format("{0} {1:P0}", severityNames[i],
                              (double) recentSilenced[i] / recentReceived[i]));
        }
      }
      return excessiveLevels.Count == 0 ? "" :
          "High recent silence rate: " + string.Join(", ", excessiveLevels.ToArray()) + ".";
    }
  }

  /// <summary>Install the built-in skip rule and migrate only wrapper-specific legacy silence rules.
  /// Other ModuleManager rules (e.g. patch processing or broad namespace rules) are preserved.</summary>
  internal static bool MigrateKnownWrapperSilences(out bool overridesChanged) {
    overridesChanged = LogInterceptor.EnsureBuiltInOverrides();
    var changed = false;
    foreach (var pattern in exactFilter.ToArray()) {
      if (LogInterceptor.IsModuleManagerWrapperPattern(pattern)) {
        overridesChanged |= LogInterceptor.AddSourceOverride(pattern, false);
        exactFilter.Remove(pattern);
        changed = true;
      }
    }
    foreach (var pattern in prefixFilter.ToArray()) {
      if (LogInterceptor.IsModuleManagerWrapperPattern(pattern)) {
        overridesChanged |= LogInterceptor.AddSourceOverride(pattern, true);
        prefixFilter.Remove(pattern);
        changed = true;
      }
    }
    // Empty prefixes can match everything; discard invalid legacy entries, not legitimate rules.
    changed |= exactFilter.RemoveWhere(string.IsNullOrWhiteSpace) > 0;
    changed |= prefixFilter.RemoveAll(string.IsNullOrWhiteSpace) > 0;
    if (changed) {
      ResetRecent();
    }
    return changed;
  }

  internal static bool IsProtectedPattern(string pattern, bool isPrefix) {
    if (string.IsNullOrWhiteSpace(pattern)) {
      return true;
    }
    return LogInterceptor.IsModuleManagerWrapperPattern(pattern)
        || LogInterceptor.IsSourceOverride(pattern)
        || (isPrefix && LogInterceptor.IsSourceOverride(pattern + "."));
  }

  internal static Rule[] GetRules() {
    return exactFilter.OrderBy(x => x, StringComparer.Ordinal).Select(x => new Rule(x, false))
        .Concat(prefixFilter.Distinct().OrderBy(x => x, StringComparer.Ordinal)
            .Select(x => new Rule(x, true))).ToArray();
  }

  /// <summary>Add or atomically replace a silence rule. A failed edit keeps the original rule.</summary>
  internal static bool TrySetRule(Rule oldRule, string pattern, bool isPrefix, out string error) {
    pattern = (pattern ?? "").Trim();
    error = "";
    if (pattern.Length == 0) {
      error = "Enter a non-empty source or prefix.";
      return false;
    }
    if (IsProtectedPattern(pattern, isPrefix)) {
      error = "Known logging wrappers are protected. Use source overrides instead.";
      return false;
    }
    if (oldRule != null && !ContainsRule(oldRule.pattern, oldRule.isPrefix)) {
      error = "The original rule no longer exists.";
      return false;
    }
    if (oldRule != null && oldRule.pattern == pattern && oldRule.isPrefix == isPrefix) {
      return true;
    }
    if (ContainsRule(pattern, isPrefix)) {
      error = "This silence rule already exists.";
      return false;
    }
    if (oldRule != null) {
      RemoveRule(oldRule);
    }
    if (isPrefix) {
      prefixFilter.Add(pattern);
    } else {
      exactFilter.Add(pattern);
    }
    ResetRecent();
    return true;
  }

  static bool ContainsRule(string pattern, bool isPrefix) {
    return isPrefix ? prefixFilter.Contains(pattern) : exactFilter.Contains(pattern);
  }

  internal static bool RemoveRule(Rule rule) {
    var removed = rule.isPrefix
        ? prefixFilter.RemoveAll(x => x == rule.pattern) > 0 : exactFilter.Remove(rule.pattern);
    if (removed) {
      ResetRecent();
    }
    return removed;
  }

  public static void AddSilenceBySource(string source) {
    string error;
    TrySetRule(null, source, false, out error);
  }

  public static void AddSilenceByPrefix(string prefix) {
    string error;
    TrySetRule(null, prefix, true, out error);
  }

  internal static void SetBypass(bool enabled) {
    if (bypassSilenceRules != enabled) {
      bypassSilenceRules = enabled;
      ResetRecent();
    }
  }

  /// <summary>Silence applies at capture, and when re-filtering retained records. A wrapper is
  /// never silenced even if a broad pre-existing namespace rule happens to match it.</summary>
  public static bool CheckLogForFilter(LogInterceptor.Log log) {
    if (bypassSilenceRules || string.IsNullOrEmpty(log.source)) {
      return false;
    }
    var matched = exactFilter.Contains(log.source)
        || prefixFilter.Any(x => !string.IsNullOrWhiteSpace(x)
            && log.source.StartsWith(x, StringComparison.Ordinal));
    return matched && !LogInterceptor.IsSourceOverride(log.source);
  }

  /// <summary>Called exactly once per intercepted message, before notifying any aggregators.</summary>
  internal static void RecordIncoming(LogInterceptor.Log log) {
    var i = SeverityIndex(log.type);
    var discarded = CheckLogForFilter(log);
    ++received[i];
    if (discarded) {
      ++silenced[i];
    }
    if (recent.Count == RecentWindowSize) {
      var oldest = recent.Dequeue();
      var previous = Math.Abs(oldest) - 1;
      --recentReceived[previous];
      if (oldest < 0) {
        --recentSilenced[previous];
      }
    }
    recent.Enqueue(discarded ? -(i + 1) : i + 1);
    ++recentReceived[i];
    if (discarded) {
      ++recentSilenced[i];
    }
  }

  static int SeverityIndex(LogType type) {
    switch (type) {
      case LogType.Warning: return 1;
      case LogType.Error: return 2;
      case LogType.Exception: return 3;
      default: return 0;
    }
  }

  internal static Statistics GetStatistics() {
    return new Statistics(received, silenced, recentReceived, recentSilenced);
  }

  internal static void ResetStatistics() {
    Array.Clear(received, 0, received.Length);
    Array.Clear(silenced, 0, silenced.Length);
    ResetRecent();
  }

  internal static void ResetRecent() {
    recent.Clear();
    Array.Clear(recentReceived, 0, recentReceived.Length);
    Array.Clear(recentSilenced, 0, recentSilenced.Length);
  }
}

} // namespace KSPDev.LogConsoleEnhanced
