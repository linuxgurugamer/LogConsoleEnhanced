using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using KSPDev.LogConsoleEnhanced;
using UnityEngine;
using Application = UnityEngine.Application;

static class Program {
  static int checks;

  static void Check(bool condition, string description) {
    if (!condition) {
      throw new Exception("FAILED: " + description);
    }
    ++checks;
    Console.WriteLine("PASS: " + description);
  }

  static bool Match(LogInterceptor.Log log, string query,
                    bool stack = false, bool assembly = false) {
    return QuickFilter.Matches(log, QuickFilter.Normalize(query), stack, assembly);
  }

  static void TestMatching() {
    var log = new LogInterceptor.Log(1) {
        source = "UnityEngine.Debug.Log",
        message = "[PartSculptor] Building weld plan",
        stackTrace = "KSP.WeldPlanBuilder.Build",
        stackFrames = new StackTrace(false).GetFrames(),
        type = LogType.Log
    };

    Check(Match(log, "PartSculptor"), "mod name in message, unrelated source");
    Check(Match(log, "partsCULPTOR"), "case-insensitive message match");
    Check(Match(log, "  PartSculptor  "), "surrounding whitespace is ignored");
    Check(Match(log, "Engine.Debug"), "source substring, not just prefix");
    Check(Match(log, "weld plan"), "message substring");
    Check(Match(log, ""), "empty filter");
    Check(Match(log, "   "), "whitespace-only filter");
    Check(Match(log, null), "null filter");
    Check(!Match(log, "unrelated"), "nonmatching filter");
    Check(!Match(log, "WeldPlanBuilder"), "stack search disabled");
    Check(Match(log, "weldplanbuilder", stack: true), "stack search enabled");
    Check(!Match(log, "LogConsoleEnhanced.QuickFilter.Tests"), "assembly search disabled");
    Check(log.quickFilterAssemblyNames == null, "assembly metadata collected lazily");
    Check(Match(log, "LogConsoleEnhanced.QuickFilter.Tests", assembly: true),
          "assembly search uses real managed frame metadata");
    var cachedNames = log.quickFilterAssemblyNames;
    Check(Match(log, "quickfilter.tests", assembly: true)
          && ReferenceEquals(cachedNames, log.quickFilterAssemblyNames),
          "cached assembly-name substring match");
    Check(!Match(log, "fake assembly", stack: true, assembly: true), "no matching field");
    Check(Match(new LogInterceptor.Log(2), "", stack: true, assembly: true),
          "empty filter with missing metadata");
    Check(!Match(new LogInterceptor.Log(3), "x", stack: true, assembly: true),
          "no match and no metadata is safe");
    var exception = new LogInterceptor.Log(4) {
        source = "Some.Exception",
        message = "Failure",
        stackTrace = "Some.Exception\nPartSculptor.Module.DoWork"
    };
    Check(Match(exception, "PartSculptor", stack: true), "text-only exception stack");
    Check(!Match(exception, "PartSculptor", assembly: true),
          "text-only exception does not invent assembly metadata");
  }

  static void TestRevision(BaseLogAggregator aggregator, string name) {
    // Force frequent automatic flushes to exercise the stale-cache scenario.
    typeof(BaseLogAggregator).GetField("rawBufferSize",
        BindingFlags.Instance | BindingFlags.NonPublic).SetValue(aggregator, 2);
    aggregator.StartCapture();
    try {
      var before = aggregator.recordsRevision;
      for (var i = 0; i < 2; ++i) {
        Application.Emit("PartSculptor test", "PartSculptor.Work ()", LogType.Exception);
      }
      Check(!aggregator.FlushBufferedLogs(), name + ": automatic flush emptied buffer");
      Check(aggregator.recordsRevision != before, name + ": revision detects auto-flush");
      Check(aggregator.GetLogRecords().Any(r => Match(r.srcLog, "PartSculptor")),
            name + ": new matching log is visible in aggregator");
      before = aggregator.recordsRevision;
      Check(!aggregator.FlushBufferedLogs() && before == aggregator.recordsRevision,
            name + ": no changes leaves revision stable");

      var snapshot = new SnapshotLogAggregator();
      snapshot.LoadLogs(aggregator);
      Check(snapshot.FlushBufferedLogs(), name + ": snapshot reports reload");
      var snapshotCount = snapshot.GetLogRecords().Count();
      Application.Emit("Another entry", "Other.Work ()", LogType.Exception);
      aggregator.FlushBufferedLogs();
      Check(snapshot.GetLogRecords().Count() == snapshotCount,
            name + ": paused snapshot does not receive new entries");

      before = aggregator.recordsRevision;
      LogFilter.exactFilter.Add("PartSculptor.Work");
      aggregator.UpdateFilter();
      Check(aggregator.recordsRevision != before
            && !aggregator.GetLogRecords().Any(r => Match(r.srcLog, "PartSculptor")),
            name + ": silence invalidates previously matching records");
      LogFilter.exactFilter.Clear();

      before = aggregator.recordsRevision;
      aggregator.ClearAllLogs();
      Check(aggregator.recordsRevision != before && !aggregator.GetLogRecords().Any(),
            name + ": clearing logs invalidates cache");
    } finally {
      LogFilter.exactFilter.Clear();
      aggregator.StopCapture();
    }
  }

  static void ClearRules() {
    LogFilter.exactFilter.Clear();
    LogFilter.prefixFilter.Clear();
    LogFilter.SetBypass(false);
    LogFilter.ResetStatistics();
  }

  static LogInterceptor.Log NewLog(string source, LogType type) {
    return new LogInterceptor.Log(1) { source = source, message = "test", type = type };
  }

  static void TestSilenceMigrationAndEditing() {
    ClearRules();
    var wrapper = LogInterceptor.ModuleManagerWrapperPrefix + "LogFormat";
    var exceptionWrapper = LogInterceptor.ModuleManagerWrapperPrefix + "LogException";
    LogFilter.exactFilter.Add(wrapper);
    LogFilter.exactFilter.Add("PartLoader.GetDatabaseConfig");
    LogFilter.prefixFilter.Add(LogInterceptor.ModuleManagerWrapperPrefix);
    LogFilter.prefixFilter.Add("ModuleManager.MMPatchLoader.");
    LogFilter.prefixFilter.Add("ModuleManager.");
    LogFilter.prefixFilter.Add("");
    bool changedOverrides;
    Check(LogFilter.MigrateKnownWrapperSilences(out changedOverrides) && changedOverrides,
          "legacy wrapper silence rules migrate to source overrides");
    Check(!LogFilter.exactFilter.Contains(wrapper)
          && !LogFilter.prefixFilter.Contains(LogInterceptor.ModuleManagerWrapperPrefix),
          "wrapper-specific silence rules removed");
    Check(LogFilter.exactFilter.Contains("PartLoader.GetDatabaseConfig")
          && LogFilter.prefixFilter.Contains("ModuleManager.MMPatchLoader.")
          && LogFilter.prefixFilter.Contains("ModuleManager."),
          "unrelated exact, patch-loader and broad rules preserved");
    Check(!LogFilter.prefixFilter.Contains(""), "invalid empty prefix is removed");
    Check(LogInterceptor.IsSourceOverride(wrapper) && LogInterceptor.IsSourceOverride(exceptionWrapper),
          "known wrapper methods are built-in overrides");
    Check(!LogFilter.MigrateKnownWrapperSilences(out changedOverrides) && !changedOverrides,
          "migration is idempotent");
    Check(!LogFilter.CheckLogForFilter(NewLog(wrapper, LogType.Log)),
          "broad ModuleManager rule cannot silence a known wrapper");
    Check(LogFilter.CheckLogForFilter(NewLog("ModuleManager.MMPatchLoader.Work", LogType.Log)),
          "legitimate broad silence rule continues working");
    Check(!LogFilter.CheckLogForFilter(NewLog("PartSculptor.Weld.Build", LogType.Log)),
          "PartSculptor is not silenced by a wrapper rule");

    string error;
    Check(!LogFilter.TrySetRule(null, wrapper, false, out error) && error.Length > 0,
          "adding an exact rule for a protected wrapper is rejected");
    Check(!LogFilter.TrySetRule(null, LogInterceptor.ModuleManagerWrapperPrefix, true, out error),
          "adding a protected wrapper prefix is rejected");
    LogInterceptor.AddSourceOverride("Custom.Logging.Wrapper", false);
    Check(!LogFilter.TrySetRule(null, "Custom.Logging.Wrapper", false, out error),
          "configured source overrides are protected too");
    Check(!LogFilter.TrySetRule(null, "  ", true, out error), "empty rule rejected");

    Check(LogFilter.TrySetRule(null, "  PartSculptor.Noisy  ", false, out error),
          "add and trim an exact silence rule");
    Check(!LogFilter.TrySetRule(null, "PartSculptor.Noisy", false, out error),
          "duplicate rule rejected");
    var rule = LogFilter.GetRules().Single(r => r.pattern == "PartSculptor.Noisy");
    Check(!LogFilter.TrySetRule(rule, wrapper, false, out error)
          && LogFilter.exactFilter.Contains(rule.pattern), "invalid edit preserves original");
    Check(LogFilter.TrySetRule(rule, "PartSculptor.Noisy.", true, out error)
          && !LogFilter.exactFilter.Contains(rule.pattern), "edit exact rule into prefix");
    Check(LogFilter.CheckLogForFilter(NewLog("PartSculptor.Noisy.Work", LogType.Warning)),
          "edited prefix rule applies");
    Check(LogFilter.RemoveRule(LogFilter.GetRules().Single(r => r.pattern == "PartSculptor.Noisy."))
          && !LogFilter.CheckLogForFilter(NewLog("PartSculptor.Noisy.Work", LogType.Warning)),
          "remove rule restores future capture");

    ClearRules();
  }

  static void TestSilenceStatistics() {
    ClearRules();
    string error;
    Check(LogFilter.TrySetRule(null, "Noise.", true, out error), "add diagnostic rule");
    var types = new[] { LogType.Log, LogType.Warning, LogType.Error, LogType.Exception };
    foreach (var type in types) {
      LogFilter.RecordIncoming(NewLog("Noise.Work", type));
      LogFilter.RecordIncoming(NewLog("PartSculptor.Work", type));
    }
    var stats = LogFilter.GetStatistics();
    Check(stats.received.All(x => x == 2) && stats.silenced.All(x => x == 1),
          "incoming and silenced counters separated by severity");
    Check(stats.WarningText() == "", "small sample does not trigger warning");

    LogFilter.ResetStatistics();
    for (var i = 0; i < LogFilter.MinimumWarningSample; ++i) {
      LogFilter.RecordIncoming(NewLog(i < 80 ? "Noise.Work" : "Good.Work", LogType.Log));
    }
    Check(LogFilter.GetStatistics().WarningText().Length > 0, "80% silence warning threshold");
    for (var i = 0; i < LogFilter.RecentWindowSize; ++i) {
      LogFilter.RecordIncoming(NewLog("Good.Work", LogType.Log));
    }
    stats = LogFilter.GetStatistics();
    Check(stats.WarningText() == "" && stats.recentReceived.Sum() == LogFilter.RecentWindowSize
          && stats.recentSilenced.Sum() == 0, "rolling warning expires as healthy logs arrive");
    Check(stats.silenced[0] == 80, "lifetime counters survive rolling window eviction");

    LogFilter.ResetStatistics();
    for (var i = 0; i < 100; ++i) {
      LogFilter.RecordIncoming(NewLog("Noise.Work", LogType.Log));
      LogFilter.RecordIncoming(NewLog("Good.Work", LogType.Warning));
    }
    Check(LogFilter.GetStatistics().WarningText().Contains("INFO"),
          "per-severity warning detects INFO-only suppression");

    LogFilter.SetBypass(true);
    Check(!LogFilter.CheckLogForFilter(NewLog("Noise.Work", LogType.Log)),
          "bypass ignores configured silence rules");
    LogFilter.RecordIncoming(NewLog("Noise.Work", LogType.Log));
    Check(LogFilter.GetStatistics().silenced[0] == 100
          && LogFilter.GetStatistics().WarningText() == "", "bypass counts incoming not discarded");
    LogFilter.SetBypass(false);
    Check(LogFilter.CheckLogForFilter(NewLog("Noise.Work", LogType.Log)),
          "turning bypass off restores rules");
    ClearRules();
  }

  [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
  static void EmitFromPartSculptor(LogType type) {
    ModuleManager.UnityLogHandle.InterceptLogHandler.LogFormat("PartSculptor INFO diagnostic", type);
  }

  static void TestCaptureAndBypass() {
    ClearRules();
    LogInterceptor.EnsureBuiltInOverrides();
    // The stub dispatcher stands in for the Unity callback frame.
    LogInterceptor.AddSourceOverride("UnityEngine.Application.Emit", false);
    var raw = new PlainLogAggregator();
    var collapsed = new CollapseLogAggregator();
    var smart = new SmartLogAggregator();
    var aggregators = new BaseLogAggregator[] { raw, collapsed, smart };
    LogInterceptor.Log observed = null;
    LogInterceptor.PreviewCallback preview = log => observed = log;
    foreach (var aggregator in aggregators) {
      aggregator.StartCapture();
    }
    LogInterceptor.RegisterPreviewCallback(preview);
    try {
      EmitFromPartSculptor(LogType.Log);
      Check(observed != null && observed.source.Contains("EmitFromPartSculptor"),
            "actual managed call stack skips ModuleManager wrapper");
      foreach (var aggregator in aggregators) {
        aggregator.FlushBufferedLogs();
        Check(aggregator.infoLogsCount == 1, "INFO retained in " + aggregator.GetType().Name);
      }
      Check(LogFilter.GetStatistics().received[0] == 1,
            "one capture is counted once despite three UI aggregators");

      string error;
      var source = observed.source;
      Check(LogFilter.TrySetRule(null, source, false, out error), "silence actual log source");
      foreach (var aggregator in aggregators) {
        aggregator.UpdateFilter();
        Check(aggregator.infoLogsCount == 0, "new rule purges existing retained matches");
      }
      EmitFromPartSculptor(LogType.Log);
      Check(LogFilter.GetStatistics().silenced[0] == 1, "suppressed capture counted once");
      LogFilter.SetBypass(true);
      EmitFromPartSculptor(LogType.Log);
      foreach (var aggregator in aggregators) {
        aggregator.FlushBufferedLogs();
        Check(aggregator.infoLogsCount == 1, "bypass admits new matching INFO records");
      }
      Check(LogFilter.GetStatistics().silenced[0] == 1, "bypass does not count a false discard");
      LogFilter.SetBypass(false);
      foreach (var aggregator in aggregators) {
        aggregator.UpdateFilter();
        Check(aggregator.infoLogsCount == 0, "restoring rules purges bypass-only matches");
      }
      Application.Emit("wrapped exception", LogInterceptor.ModuleManagerWrapperPrefix
          + "LogException ()\nPartSculptor.RealMethod ()", LogType.Exception);
      Check(observed.source == "PartSculptor.RealMethod", "exception source skips wrapper");
      Application.Emit("no separator", "PartSculptor.RealMethod", LogType.Exception);
      Check(observed.source == "PartSculptor.RealMethod", "single-line trace without separator");
    } finally {
      LogInterceptor.UnregisterPreviewCallback(preview);
      foreach (var aggregator in aggregators) {
        aggregator.StopCapture();
      }
      ClearRules();
    }
  }

  static void SetRetention(BaseLogAggregator aggregator, int value) {
    typeof(BaseLogAggregator).GetField("maxLogRecords", BindingFlags.Instance | BindingFlags.NonPublic)
        .SetValue(aggregator, value);
  }

  static void TestRetentionMigration() {
    foreach (var aggregator in new BaseLogAggregator[] {
        new PlainLogAggregator(), new CollapseLogAggregator(), new SmartLogAggregator() }) {
      Check(aggregator.RetentionLimit == 10000, "new 10000 default: " + aggregator.GetType().Name);
      SetRetention(aggregator, 300);
      Check(aggregator.UpgradeRetentionLimit() && aggregator.RetentionLimit == 10000,
            "explicit old generated default upgraded once");
      SetRetention(aggregator, 300);
      Check(!aggregator.UpgradeRetentionLimit() && aggregator.RetentionLimit == 300,
            "later deliberate retention of 300 is not overridden");
    }
    var custom = new PlainLogAggregator();
    SetRetention(custom, 1234);
    Check(custom.UpgradeRetentionLimit() && custom.RetentionLimit == 1234,
          "existing custom retention is preserved");
    ClearRules();
    var raw = new PlainLogAggregator();
    SetRetention(raw, 2);
    raw.StartCapture();
    try {
      for (var i = 0; i < 3; ++i) {
        EmitFromPartSculptor(LogType.Log);
        Application.Emit("Exception " + i, "Other.Work ()", LogType.Exception);
      }
      raw.FlushBufferedLogs();
      Check(raw.infoLogsCount == 2 && raw.exceptionLogsCount == 2,
            "retention cap applies separately to each severity");
      Check(raw.GetLogRecords().Count() == 4, "oldest records evicted per severity");
    } finally {
      raw.StopCapture();
    }
  }

  static void TestPresentation() {
    var text = "<color=red>PartSculptor PARTSCULPTOR</color>";
    var matches = LogPresentation.FindMatches(text, "partsculptor").ToArray();
    Check(matches.Length == 2 && text.Substring(matches[0].start, matches[0].length) == "PartSculptor"
          && text.Substring(matches[1].start, matches[1].length) == "PARTSCULPTOR",
          "highlight spans preserve the case and literal markup of the original message");
    Check(!LogPresentation.FindMatches(text, "").Any()
          && !LogPresentation.FindMatches(null, "foo").Any(), "empty highlight is safe");
    Check(LogPresentation.FindMatches("aaaa", "aa").Count() == 2, "non-overlapping adjacent matches");
    Check(LogPresentation.SingleLine("first\r\nsecond\nthird\rfourth") == "first ⏎ second ⏎ third ⏎ fourth",
          "collapsed messages replace explicit newlines with a visible separator");
    var log = new LogInterceptor.Log(42) {
      source = "Other.Work", message = "Test", stackTrace = "Other.Work\nPartSculptor.Build",
      quickFilterAssemblyNames = new[] { "PartSculptor" }
    };
    Check(LogPresentation.Context(log, "Test", "partsculptor", true, false).Contains("PartSculptor.Build"),
          "stack-only search displays matching context");
    Check(LogPresentation.Context(log, "Test", "partsculptor", false, true).Contains("assembly: PartSculptor"),
          "assembly-only search displays matching context");
    Check(LogPresentation.Context(log, "PartSculptor test", "partsculptor", true, true) == "",
          "visible matches do not add redundant metadata");
    float pos, size;
    LogPresentation.RestoreAxis(-1, -1, 1920, out pos, out size);
    Check(pos == 480 && size == 960, "first opening is centered at half width");
    LogPresentation.RestoreAxis(-1, -1, 1080, out pos, out size);
    Check(pos == 270 && size == 540, "first opening is centered at half height");
    LogPresentation.RestoreAxis(-200, 800, 1024, out pos, out size);
    Check(pos == -200 && size == 800, "negative persisted window position is retained");
    LogPresentation.RestoreAxis(1100, 1500, 1024, out pos, out size);
    Check(pos == 1100 && size == 1500, "off-screen window and oversized dimensions are retained");
    LogPresentation.RestoreAxis(float.NaN, float.PositiveInfinity, 800, out pos, out size);
    Check(pos == 200 && size == 400, "invalid persisted bounds recover to half screen");
    LogPresentation.RestoreAxis(80, 230, 768, out pos, out size);
    Check(pos == 80 && size == 230, "saved snap dimensions are not changed");
    Check(LogPresentation.ResizeAxis(800, 600, 650, 1024) == 1400
          && LogPresentation.ResizeAxis(800, -1000, 650, 1920) == 650,
          "resize is unconstrained by screen edge but preserves minimum size");
    Check(LogPresentation.ResizeAxis(400, -50, 650, 800) == 400,
          "minimum size does not exceed half a smaller screen");
    Check(LogPresentation.ResizeAxis(900, 150, 650, 1920) == 1050
          && LogPresentation.ResizeAxis(900, 160, 650, 1920) == 1060,
          "resize uses total displacement from the press, not cumulative frame deltas");
  }

  static void TestNotesLibrary() {
    var text = "line 1\r\nline 2 // # = <tag> {unicode: café}";
    Check(NotesLibrary.Decode(NotesLibrary.Encode(text)) == text, "notes preserve exact multiline data");
    Check(NotesLibrary.Decode(NotesLibrary.Encode("")) == "", "empty note field round trips");
    int index;
    var original = new[] { new NotesLibrary.Note("Same", "one"), new NotesLibrary.Note("Same", "two") };
    var updated = NotesLibrary.SaveCopy(original, 1, new NotesLibrary.Note("Edited", text), false, out index);
    Check(index == 1 && updated.Count == 2 && updated[1].Body == text
          && original[1].Body == "two", "save updates selected copy without mutating original");
    updated = NotesLibrary.SaveCopy(updated, 1, new NotesLibrary.Note("Copy", "body"), true, out index);
    Check(index == 2 && updated.Count == 3, "save as new appends a note");
    var deleted = NotesLibrary.DeleteCopy(updated, 0);
    Check(deleted.Count == 2 && deleted[0].Title == "Edited" && updated.Count == 3,
          "delete uses selected index even for duplicate titles");
    Check(!NotesLibrary.IsValid(" ", "") && NotesLibrary.IsValid("", "body"),
          "empty notes rejected but body-only notes supported");
  }

  static void TestDiskLogCleanup() {
    var root = Path.Combine(Path.GetTempPath(), "LogConsoleEnhanced-cleanup-" + Guid.NewGuid().ToString("N"));
    try {
      var directory = DiskLogCleanup.DirectoryPath(root);
      Directory.CreateDirectory(directory);
      var active = Path.Combine(directory, "KSPDev-LOG.today.INFO.txt");
      var old = Path.Combine(directory, "KSPDev-LOG.old.WARNING.txt");
      var other = Path.Combine(directory, "notes.cfg");
      var outside = Path.Combine(root, "outside.log");
      var nested = Path.Combine(directory, "nested");
      Directory.CreateDirectory(nested);
      var nestedLog = Path.Combine(nested, "keep.log");
      foreach (var path in new[] { active, old, other, outside, nestedLog }) {
        File.WriteAllText(path, "test");
      }
      var result = DiskLogCleanup.Clear(root, new[] { active });
      Check(result.Deleted == 1 && result.Active == 1 && result.Other == 2 && result.Failed == 0,
            "disk cleanup reports deleted, active and unrelated entries");
      Check(!File.Exists(old) && File.Exists(active) && File.Exists(other)
            && File.Exists(outside) && File.Exists(nestedLog), "cleanup stays in target directory and protects active logs");
      Check(DiskLogCleanup.Clear(root, new[] { active }).Deleted == 0, "repeated cleanup is safe");
    } finally {
      if (Directory.Exists(root)) {
        Directory.Delete(root, true);
      }
    }
  }

  static void TestSettingsValidation() {
    int value;
    float age;
    float[] color;
    Check(SettingsValidation.TryInteger("0", 0, out value) && value == 0,
          "zero retention allowed");
    Check(!SettingsValidation.TryInteger("0", 1, out value)
          && !SettingsValidation.TryInteger("99999999999999", 0, out value),
          "zero buffer and integer overflow rejected");
    Check(SettingsValidation.TryInteger("-1", -1, out value)
          && !SettingsValidation.TryInteger("-2", -1, out value), "cleanup limits validated");
    Check(SettingsValidation.TryAge("168.5", out age) && age == 168.5f
          && !SettingsValidation.TryAge("NaN", out age)
          && !SettingsValidation.TryAge("Infinity", out age), "finite age parsing");
    Check(SettingsValidation.TryColor("1,0.5,0,1", out color) && color[1] == 0.5f
          && !SettingsValidation.TryColor("1,0,2,1", out color)
          && !SettingsValidation.TryColor("0,NaN,0,1", out color), "RGBA validation");
    Check(SettingsValidation.ParseRules(" A.B \r\n\nA.B\nC.").SequenceEqual(new[] { "A.B", "C." }),
          "override lines trimmed and deduplicated");
    Check(SettingsValidation.ValidateDiskNames("GameData/KSPDev/logs", "KSPDev-LOG",
          "yyMMdd\\THHmmss") == "", "existing valid disk defaults accepted");
    Check(SettingsValidation.ValidateDiskNames("logs", "../bad", "yyMMdd").Length > 0,
          "unsafe file prefix rejected");
    Check(SettingsValidation.ValidateDiskNames("logs", "Log", "HH:mm:ss").Length > 0,
          "timestamp causing invalid filename rejected");
    var originalExact = LogInterceptor.GetSourceOverrides(false);
    var originalPrefixes = LogInterceptor.GetSourceOverrides(true);
    try {
      LogInterceptor.ReplaceSourceOverrides(new[] { "Custom.Log" }, new[] { "Other." });
      Check(LogInterceptor.IsSourceOverride("Custom.Log") && LogInterceptor.IsSourceOverride("Other.Work")
            && LogInterceptor.IsSourceOverride(LogInterceptor.ModuleManagerWrapperPrefix + "LogFormat"),
            "editing overrides retains built-in ModuleManager protection");
    } finally {
      LogInterceptor.ReplaceSourceOverrides(originalExact, originalPrefixes);
    }
  }

  static void TestLiveRetentionSettings() {
    ClearRules();
    var raw = new PlainLogAggregator();
    raw.StartCapture();
    try {
      for (var i = 0; i < 5; ++i) {
        Application.Emit("msg " + i, "Other.Work ()", LogType.Exception);
      }
      raw.FlushBufferedLogs();
      var revision = raw.recordsRevision;
      raw.ConfigureLimits(2, 5, true);
      Check(raw.RetentionLimit == 2 && raw.BufferLimit == 5 && raw.exceptionLogsCount == 2,
            "live limit change trims retained records immediately");
      Check(raw.recordsRevision != revision && !raw.UpgradeRetentionLimit(),
            "limit change invalidates cache and prevents repeated migration");
      Check(raw.GetLogRecords().First().srcLog.message == "msg 4", "latest records survive trimming");
      try {
        raw.ConfigureLimits(2, 0, true);
        Check(false, "invalid buffer must throw");
      } catch (ArgumentOutOfRangeException) {
        Check(raw.BufferLimit == 5, "invalid buffer leaves settings unchanged");
      }
    } finally {
      raw.StopCapture();
    }
  }

  static int Main() {
    try {
      TestMatching();
      var terms = QuickFilter.NormalizeTerms(new[] { " alpha ", "ALPHA", "beta;γ", "" });
      Check(terms.Length == 2, "saved filter deduplication");
      Check(QuickFilter.DecodeTerms(QuickFilter.EncodeTerms(terms)).SequenceEqual(terms), "saved filter round trip");
      var multiLog = new LogInterceptor.Log(1) { message = "beta;γ" };
      Check(QuickFilter.MatchesAny(multiLog, terms, false, false), "OR matching");
      Check(LogPresentation.FindAllMatches("abcde", new[] { "abc", "cde" }).Single().length == 5, "overlapping highlights");
      TestPresentation();
      TestNotesLibrary();
      TestDiskLogCleanup();
      TestSettingsValidation();
      TestSilenceMigrationAndEditing();
      TestSilenceStatistics();
      LogInterceptor.StartIntercepting();
      TestCaptureAndBypass();
      TestRetentionMigration();
      TestLiveRetentionSettings();
      TestRevision(new PlainLogAggregator(), "Raw");
      TestRevision(new CollapseLogAggregator(), "Collapsed");
      TestRevision(new SmartLogAggregator(), "Smart");
      LogInterceptor.StopIntercepting();
      Console.WriteLine("All " + checks + " checks passed.");
      return 0;
    } catch (Exception e) {
      Console.Error.WriteLine(e);
      return 1;
    }
  }
}
