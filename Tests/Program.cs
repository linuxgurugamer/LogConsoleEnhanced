using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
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

  static void TestExportPhase9() {
    var token = System.Threading.CancellationToken.None;
    var row = new ExportRecord(ExportSource.Console, ExportSeverity.Error, 1, null, null, 2,
        "origin", "title", "C:\\Private\\KSP\\secret.txt", "/home/example/secret.txt");
    var snapshot = new ExportSnapshot(ExportSource.Console, DateTime.UtcNow, "private context", new[] { row });
    var safe = ExportPrivacy.Apply(snapshot, "C:\\Private\\KSP", token);
    Check(!safe.Records[0].Message.Contains("Private") && !safe.Records[0].StackTrace.Contains("example")
        && snapshot.Records[0].Message.Contains("Private") && safe.Records[0].Count == 2,
        "privacy redacts detached text without changing original or count");
    var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    var root = Path.Combine(dir, "game");
    var output = Path.Combine(dir, "exports");
    Directory.CreateDirectory(root);
    File.WriteAllText(Path.Combine(root, "KSP.log"), "raw private log");
    try {
      foreach (ExportFormat format in Enum.GetValues(typeof(ExportFormat))) {
        var req = new ExportRequest(ExportSource.Console, format, "package-" + format);
        int ticks = 0;
        string path = DiagnosticPackage.Save(output, root, new[] { safe }, req, true, true, false,
            token, () => ticks++, redacted: true);
        using (var zip = System.IO.Compression.ZipFile.OpenRead(path)) {
          Check(zip.GetEntry("Console" + ExportRequest.GetExtension(format)) != null
              && zip.GetEntry("ExportSummary.txt") != null && zip.Entries.Count == 2 && ticks == 1,
              "redacted package excludes attachments and reports progress: " + format);
        }
        bool rejected = false;
        try { DiagnosticPackage.Save(output, root, new[] { safe }, req, false, false, false); }
        catch (IOException) { rejected = true; }
        Check(rejected && !Directory.GetFiles(output, "*.tmp").Any(), "ZIP overwrite protection: " + format);
      }
      var raw = new ExportRequest(ExportSource.Console, ExportFormat.Json, "raw");
      var rawPath = DiagnosticPackage.Save(output, root, new[] { snapshot }, raw, true, false, false);
      using (var zip = System.IO.Compression.ZipFile.OpenRead(rawPath)) {
        Check(zip.GetEntry("Attachments/KSP.log") != null, "explicit raw attachment included");
        using (var reader = new StreamReader(zip.GetEntry("ExportSummary.txt").Open()))
          Check(reader.ReadToEnd().Contains("Player.log"), "Player.log attachment status documented");
      }
      using (var cancel = new System.Threading.CancellationTokenSource()) {
        bool cancelled = false;
        try { DiagnosticPackage.Save(output, root, new[] { snapshot },
            new ExportRequest(ExportSource.Console, ExportFormat.Json, "cancelled"), false, false, false,
            cancel.Token, () => cancel.Cancel()); }
        catch (OperationCanceledException) { cancelled = true; }
        Check(cancelled && !File.Exists(Path.Combine(output, "cancelled.zip"))
            && !Directory.GetFiles(output, "*.tmp").Any(), "cancelled ZIP leaves no output or temporary file");
      }
    } finally { Directory.Delete(dir, true); }
  }

  static void TestExportPhase5() {
    var record = new ExportRecord(ExportSource.Console, ExportSeverity.Error, 42,
        null, null, 3, "hidden origin", "title", "<script>alert(1)</script>&\n```\n# heading", "hidden stack");
    var snapshot = new ExportSnapshot(ExportSource.Console, DateTime.UtcNow, "test", new[] { record });
    foreach (var format in new[] { ExportFormat.Html, ExportFormat.Markdown }) {
      var request = new ExportRequest(ExportSource.Console, format, "test", fields: ExportFields.Message);
      var output = new StringWriter();
      ExportWriter.Write(output, snapshot, request);
      string text = output.ToString();
      Check(ExportWriter.Supports(format), "report supported");
      Check(!text.Contains("hidden origin") && !text.Contains("hidden stack"), "report field selection");
      if (format == ExportFormat.Html) {
        Check(text.Contains("&lt;script&gt;alert(1)&lt;/script&gt;&amp;") && !text.Contains("<script>"), "HTML escaping");
        Check(!text.Contains("class=\"error\""), "hidden severity not exposed by color");
      } else {
        Check(text.Contains("    <script>alert(1)</script>&") && text.Contains("    ```") && text.Contains("    # heading"), "Markdown literal multiline content");
      }
    }
  }

  static void TestExportPhase3() {
    var record = new ExportRecord(ExportSource.Console, ExportSeverity.Error, 42,
        null, null, 3, "origin", "title", "a,\"b\"\t\n", "full stack");
    var snapshot = new ExportSnapshot(ExportSource.Console, DateTime.UtcNow, "test", new[] { record });
    foreach (var format in new[] { ExportFormat.Log, ExportFormat.Text, ExportFormat.Csv, ExportFormat.Tsv, ExportFormat.Json }) {
      var request = new ExportRequest(ExportSource.Console, format, "test", fields: ExportFields.Message | ExportFields.Count);
      var output = new StringWriter();
      ExportWriter.Write(output, snapshot, request);
      string text = output.ToString();
      Check(!text.Contains("full stack") && !text.Contains("origin"), "writer omits unselected fields: " + format);
      if (format == ExportFormat.Json) {
        using (var json = System.Text.Json.JsonDocument.Parse(text)) {
          var row = json.RootElement[0];
          Check(row.GetProperty("message").GetString() == record.Message && row.GetProperty("count").GetInt64() == 3, "JSON round trip");
        }
      } else if (format == ExportFormat.Csv || format == ExportFormat.Tsv) {
        string delimiter = format == ExportFormat.Csv ? "," : "\t";
        Check(text == "message" + delimiter + "count\r\n\"a,\"\"b\"\"\t\n\"" + delimiter + "3\r\n", "delimited escaping: " + format);
      } else Check(text.Contains(record.Message), "full message preserved: " + format);
    }
    string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    try {
      var request = new ExportRequest(ExportSource.Console, ExportFormat.Json, "test");
      string path = ExportWriter.Save(dir, snapshot, request);
      string original = File.ReadAllText(path);
      bool rejected = false;
      try { ExportWriter.Save(dir, snapshot, request); } catch (IOException) { rejected = true; }
      Check(rejected && File.ReadAllText(path) == original && Directory.GetFiles(dir).Length == 1, "no overwrite or leftover temporary file");
    } finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
  }

  static void TestExportPhase2() {
    var now = DateTime.Now;
    var a = new ExportRecord(ExportSource.Console, ExportSeverity.Info, 1, now.AddMinutes(-5), now, 2, "origin", "", "hello", "stack");
    var b = new ExportRecord(ExportSource.Console, ExportSeverity.Error, 2, now.AddMinutes(-10), now.AddMinutes(-10), 1, "", "", "error", "");
    var snapshot = new ExportSnapshot(ExportSource.Console, now.ToUniversalTime(), "test", new[] { b, a });
    var req = new ExportRequest(ExportSource.Console, ExportFormat.Log, "test", ExportScope.Recent, 63, ExportFields.Message, 1);
    Check(ExportSelection.Apply(snapshot, req).Records.Single() == a, "recent uses last occurrence");
    req = new ExportRequest(ExportSource.Console, ExportFormat.Log, "test", ExportScope.All, 1 << (int)ExportSeverity.Error);
    Check(ExportSelection.Apply(snapshot, req).Records.Single() == b, "independent severity mask");
    req = new ExportRequest(ExportSource.Console, ExportFormat.Log, "test", ExportScope.TimeRange, 63, ExportFields.All, 100, now.AddMinutes(-2), now);
    Check(ExportSelection.Apply(snapshot, req).Records.Single() == a, "inclusive aggregate time overlap");
    Check(ExportSelection.Preview(a, ExportFields.Message) == "hello", "field projection");
    Check(snapshot.Records.Count == 2, "selection preserves snapshot");
  }

  static void TestExportCancellation() {
    var snapshot = new ExportSnapshot(ExportSource.Console, DateTime.UtcNow, "test", new[] {
      new ExportRecord(ExportSource.Console, ExportSeverity.Info, 1, null, null, 1, "origin", "", "message", "") });
    var directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    try {
      foreach (ExportFormat format in Enum.GetValues(typeof(ExportFormat))) {
        using (var cancellation = new System.Threading.CancellationTokenSource()) {
          var request = new ExportRequest(ExportSource.Console, format, "cancelled");
          bool cancelled = false;
          try { ExportWriter.Save(directory, snapshot, request, cancellation.Token, () => cancellation.Cancel()); }
          catch (OperationCanceledException) { cancelled = true; }
          Check(cancelled && !System.IO.Directory.GetFiles(directory).Any(), "cancelled export leaves no files: " + format);
        }
      }
    } finally { if (System.IO.Directory.Exists(directory)) System.IO.Directory.Delete(directory, true); }
  }

  static void TestExportPhase1() {
    var stamp = new DateTime(2026, 12, 24, 12, 34, 56);
    Check(ExportRequest.DefaultFileStem(stamp) == "LogConsoleEnhanced_20261224_123456",
          "export default name is deterministic");
    string[] extensions = { ".log", ".txt", ".csv", ".tsv", ".json", ".html", ".md" };
    for (int i = 0; i < extensions.Length; i++) {
      var request = new ExportRequest(ExportSource.Console, (ExportFormat)i, " report ");
      Check(request.FileName == "report" + extensions[i], "export format and extension " + extensions[i]);
    }
    foreach (var bad in new[] { "", " ", "../log", @"..\log", "a.csv", "CON", "lpt9", "a:b", "a\nlog" })
      Check(!ExportRequest.IsValidFileStem(bad), "reject unsafe export stem: " + bad.Replace("\n", "\\n"));
    Check(ExportRequest.IsValidFileStem("PartSculptor test_1"), "allow ordinary export filename");
    var log = new LogInterceptor.Log(42) {
      timestamp = stamp, message = "literal <b>message</b>\r\nsecond line",
      source = "PartSculptor", stackTrace = "full stack\nsecond frame", type = LogType.Error
    };
    var record = new LogRecord(log);
    record.MergeRepeated(new LogRecord(new LogInterceptor.Log(43) {
      timestamp = stamp.AddSeconds(2)
    }));
    var copied = ExportCapture.Log(record);
    var records = new[] { copied };
    var snapshot = new ExportSnapshot(ExportSource.Console, stamp.ToUniversalTime(), "filtered", records);
    records[0] = null;
    log.message = "changed"; log.stackTrace = "changed";
    record.MergeRepeated(new LogRecord(new LogInterceptor.Log(44) { timestamp = stamp.AddSeconds(3) }));
    Check(snapshot.Records.Count == 1 && snapshot.Records[0].Message.Contains("second line")
          && snapshot.Records[0].StackTrace == "full stack\nsecond frame",
          "export snapshot retains full detached text and copies the collection");
    Check(copied.RecordId == 42 && copied.Count == 2 && copied.Severity == ExportSeverity.Error
          && copied.FirstOccurrence == stamp && copied.LastOccurrence == stamp.AddSeconds(2),
          "export captures aggregation metadata without live mutation");
    Check(ExportCapture.Severity(LogType.Assert) == ExportSeverity.Assert
          && ExportCapture.Severity(LogType.Log) == ExportSeverity.Info,
          "export severity mapping includes ASSERT and INFO");
    var issue = ExportCapture.Issue(LogType.Exception, 400L, "Mod", "exception", "trace");
    Check(issue.Count == 400 && issue.Source == ExportSource.Exceptions && !issue.FirstOccurrence.HasValue
          && !issue.LastOccurrence.HasValue && issue.StackTrace == "trace",
          "exception snapshot retains count and does not invent timestamps");
    var saved = new[] { new NotesLibrary.Note("title", "original body") };
    var unchanged = ExportCapture.Notes(saved, 0, "title", "original body").ToArray();
    var changed = ExportCapture.Notes(saved, 0, "title", "draft body").ToArray();
    var newDraft = ExportCapture.Notes(saved, -1, "new title", "").ToArray();
    Check(unchanged.Length == 1 && !unchanged[0].IsDraft, "unchanged selected note not duplicated");
    Check(changed.Length == 2 && changed[0].Message == "original body"
          && changed[1].IsDraft && changed[1].Message == "draft body",
          "edited note draft kept separately without modifying saved notes");
    Check(newDraft.Length == 2 && newDraft[1].IsDraft
          && ExportCapture.Notes(saved, -1, "", "").Count() == 1,
          "valid new draft included and empty draft omitted");
    Check(new ExportSnapshot(ExportSource.Notes, stamp, null, new ExportRecord[0]).Records.Count == 0,
          "empty snapshot is valid");
    try {
      new ExportSnapshot(ExportSource.Console, stamp, "", new[] { issue });
      Check(false, "mixed-source snapshot must be rejected");
    } catch (ArgumentException) {
      Check(true, "mixed-source snapshot rejected");
    }
  }

  static void TestExportRemaining() {
    var now = DateTime.UtcNow;
    var oldLog = new LogRecord(new LogInterceptor.Log(10) { timestamp = now.AddSeconds(-2), message = "old", type = LogType.Log });
    var newLog = new LogRecord(new LogInterceptor.Log(20) { timestamp = now, message = "new", type = LogType.Log,
      stackFrames = new[] { new StackFrame(0, false) } });
    var logs = new[] { oldLog, newLog };
    var marks = new System.Collections.Generic.HashSet<int> { 10, 20 };
    Check(ExportSelection.SelectedLogs(logs, marks, -1).Count() == 2, "multiple marked rows");
    marks.Clear();
    Check(ExportSelection.SelectedLogs(logs, marks, 20).Single() == newLog, "expanded row fallback");
    var snapshot = new ExportSnapshot(ExportSource.Console, now, "", logs.Select(ExportCapture.Log));
    Check(snapshot.Records[1].Assemblies.Contains(typeof(Program).Assembly.GetName().Name), "managed assembly metadata");
    Check(snapshot.Records[0].Assemblies.Length == 0, "missing stack metadata remains empty");
    var req = new ExportRequest(ExportSource.Console, ExportFormat.Json, "test", ExportScope.SinceLastExport, from: now);
    Check(ExportSelection.Apply(snapshot, req).Records.Count == 1, "inclusive watermark retains boundary");
    var annotated = ExportSelection.Annotate(snapshot, ExportCapture.Notes(new[] {
      new NotesLibrary.Note("dated", "annotation", now.AddSeconds(-1)),
      new NotesLibrary.Note("legacy", "undated") }, -1, "", ""));
    Check(annotated.Records[1].Kind == "note" && annotated.Records.Last().Kind == "note"
        && !annotated.Records.Last().LastOccurrence.HasValue, "note chronology, legacy undated at end");
    Check(ExportSelection.Watermark(annotated, null) == now, "watermark ignores annotations");
    var details = ExportCapture.IssueMetadata(2.5, "[Whitelist]\nTest", true, true).ToArray();
    Check(details.Length == 2 && details[0].Kind == "statistic" && details[1].Kind == "rules", "rate and rule records");
    foreach (ExportFormat format in Enum.GetValues(typeof(ExportFormat))) {
      var writer = new StringWriter();
      ExportWriter.Write(writer, annotated, new ExportRequest(ExportSource.Console, format, "test"));
      Check(writer.ToString().Contains("annotation") && writer.ToString().Contains(typeof(Program).Assembly.GetName().Name), "annotations and assembly metadata: " + format);
      writer = new StringWriter();
      ExportWriter.Write(writer, new ExportSnapshot(ExportSource.Exceptions, now, "", details),
        new ExportRequest(ExportSource.Exceptions, format, "test", severityMask: 0));
      Check(writer.ToString().Contains("2.50") && writer.ToString().Contains("Whitelist"), "exception metadata: " + format);
    }
    string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    try {
      string archiveDir = DiskLogCleanup.DirectoryPath(root);
      Directory.CreateDirectory(archiveDir);
      string closed = Path.Combine(archiveDir, "closed.INFO.txt"), active = Path.Combine(archiveDir, "active.INFO.txt");
      File.WriteAllBytes(closed, new byte[150000]); File.WriteAllText(active, "active");
      File.WriteAllText(Path.Combine(archiveDir, "other.cfg"), "other");
      Check(ExportAttachments.Archives(root, new[] { active }).SequenceEqual(new[] { "closed.INFO.txt" }), "archive listing excludes active and nonlogs");
      string mod = Path.Combine(root, "GameData", "ContentOnly");
      Directory.CreateDirectory(mod);
      File.WriteAllText(Path.Combine(mod, "Mod.version"), "{\"VERSION\":{\"MAJOR\":1,\"MINOR\":2,\"PATCH\":3,\"BUILD\":4}}");
      var inventory = ExportAttachments.Inventory(root, System.Threading.CancellationToken.None);
      Check(inventory.Contains("Folder: ContentOnly") && inventory.Contains("1.2.3.4"), "content-only inventory and manifest version");
      string home = Path.Combine(root, "home");
      string linux = Path.Combine(home, ".config", "unity3d", "Squad", "Kerbal Space Program", "Player.log");
      Directory.CreateDirectory(Path.GetDirectoryName(linux)); File.WriteAllText(linux, "linux");
      Check(ExportAttachments.FindPlayerLog(root, home, "", "", PlatformID.Unix) == linux, "Linux Player.log discovery");
      string mac = Path.Combine(home, "Library", "Logs", "Squad", "Kerbal Space Program", "Player.log");
      Directory.CreateDirectory(Path.GetDirectoryName(mac)); File.WriteAllText(mac, "mac");
      Check(ExportAttachments.FindPlayerLog(root, home, "", "", PlatformID.MacOSX) == mac, "macOS Player.log discovery");
      string local = Path.Combine(home, "AppData", "Local");
      string win = Path.Combine(home, "AppData", "LocalLow", "Squad", "Kerbal Space Program", "Player.log");
      Directory.CreateDirectory(Path.GetDirectoryName(win)); File.WriteAllText(win, "windows");
      Check(ExportAttachments.FindPlayerLog(root, home, local, "", PlatformID.Win32NT) == win, "Windows Player.log discovery");
      long copied = 0, total = 0; int chunks = 0;
      var package = DiagnosticPackage.Save(Path.Combine(root, "output"), root, new[] { snapshot },
        new ExportRequest(ExportSource.Console, ExportFormat.Json, "archives"), false, false, true,
        archives: new[] { "closed.INFO.txt", "active.INFO.txt", "../other.cfg" }, activePaths: new[] { active },
        bytes: (b,t) => { copied=b; total=t; if(b>0) chunks++; });
      using (var zip = System.IO.Compression.ZipFile.OpenRead(package)) {
        Check(zip.GetEntry("Attachments/GameData/KSPDev/logs/closed.INFO.txt").Length == 150000
          && zip.GetEntry("Attachments/GameData/KSPDev/logs/active.INFO.txt") == null
          && zip.GetEntry("InstalledMods.txt") != null, "selected ZIP archives plus inventory");
      }
      Check(copied == total && total == 150000 && chunks >= 3, "attachment progress reports chunk-level bytes");
      using (var cancellation = new System.Threading.CancellationTokenSource()) {
        bool cancelled = false;
        try {
          DiagnosticPackage.Save(Path.Combine(root, "output"), root, new[] { snapshot },
            new ExportRequest(ExportSource.Console, ExportFormat.Json, "cancel-attachment"), false, false, false,
            token: cancellation.Token, archives: new[] { "closed.INFO.txt" },
            bytes: (b,t) => { if (b > 0) cancellation.Cancel(); });
        } catch (OperationCanceledException) { cancelled = true; }
        Check(cancelled && !File.Exists(Path.Combine(root, "output", "cancel-attachment.zip"))
          && !Directory.GetFiles(Path.Combine(root, "output"), "*.tmp").Any(), "cancel mid-attachment leaves no partial output");
      }
      var safe = DiagnosticPackage.Save(Path.Combine(root, "output"), root, new[] { snapshot },
        new ExportRequest(ExportSource.Console, ExportFormat.Json, "safe"), false, false, false,
        redacted: true, archives: new[] { "closed.INFO.txt" });
      using (var zip = System.IO.Compression.ZipFile.OpenRead(safe))
        Check(!zip.Entries.Any(e => e.FullName.StartsWith("Attachments/")), "privacy excludes selected archives");
    } finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
  }

  static void TestStoredZipWriter() {
    // The independent framework ZIP reader is used ONLY in this desktop test project.
    var payload = System.Text.Encoding.ASCII.GetBytes("123456789");
    var multiChunk = Enumerable.Range(0, 160000).Select(x => (byte)(x % 251)).ToArray();
    using (var buffer = new MemoryStream()) {
      using (var zip = new StoredZipWriter(buffer)) {
        using (var entry = zip.OpenEntry("checks/CRC.txt")) entry.Write(payload, 0, payload.Length);
        using (var entry = zip.OpenEntry("empty.txt")) { }
        using (var entry = zip.OpenEntry("logs/Grüße-日志.log")) {
          entry.Write(multiChunk, 0, 1000);
          entry.Write(multiChunk, 1000, multiChunk.Length - 1000);
        }
        bool duplicate = false, traversal = false;
        try { zip.OpenEntry("empty.txt"); } catch (ArgumentException) { duplicate = true; }
        try { zip.OpenEntry("../bad.txt"); } catch (ArgumentException) { traversal = true; }
        Check(duplicate && traversal, "ZIP rejects duplicate and unsafe paths");
        zip.Complete();
      }
      var bytes = buffer.ToArray();
      using (var reader = new BinaryReader(new MemoryStream(bytes))) {
        Check(reader.ReadUInt32() == 0x04034b50u, "ZIP local signature");
        reader.BaseStream.Position = 8;
        Check(reader.ReadUInt16() == 0, "ZIP method is STORE");
        reader.BaseStream.Position = 14;
        Check(reader.ReadUInt32() == 0xcbf43926u && reader.ReadUInt32() == 9u && reader.ReadUInt32() == 9u,
            "standard CRC-32 and local sizes");
      }
      buffer.Position = 0;
      using (var zip = new System.IO.Compression.ZipArchive(buffer, System.IO.Compression.ZipArchiveMode.Read, true)) {
        Check(zip.Entries.Count == 3 && zip.GetEntry("empty.txt").Length == 0, "standard reader accepts empty and multiple entries");
        foreach (var item in new[] { new { Name = "checks/CRC.txt", Bytes = payload }, new { Name = "logs/Grüße-日志.log", Bytes = multiChunk } }) {
          using (var input = zip.GetEntry(item.Name).Open())
          using (var actual = new MemoryStream()) {
            input.CopyTo(actual);
            Check(actual.ToArray().SequenceEqual(item.Bytes), "external ZIP reader payload round-trip: " + item.Name);
          }
        }
      }
    }
    using (var buffer = new MemoryStream()) {
      using (var zip = new StoredZipWriter(buffer)) {
        for (int i = 0; i < ushort.MaxValue; ++i)
          using (zip.OpenEntry("empty/" + i)) { }
        zip.Complete();
      }
      buffer.Position = 0;
      using (var zip = new System.IO.Compression.ZipArchive(buffer, System.IO.Compression.ZipArchiveMode.Read, true))
        Check(zip.Entries.Count == ushort.MaxValue && zip.GetEntry("empty/65534") != null, "ZIP64 entry count interoperates with standard reader");
    }
    using (var buffer = new MemoryStream()) {
      using (var zip = new StoredZipWriter(buffer))
        using (zip.OpenEntry("incomplete")) { }
      bool rejected = false;
      buffer.Position = 0;
      try { using (var zip = new System.IO.Compression.ZipArchive(buffer, System.IO.Compression.ZipArchiveMode.Read, true)) { var count = zip.Entries.Count; } }
      catch (InvalidDataException) { rejected = true; }
      Check(rejected, "standard reader rejects archive without explicit completion");
    }
    var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    try {
      using (var cancellation = new System.Threading.CancellationTokenSource()) {
        var snapshot = new ExportSnapshot(ExportSource.Console, DateTime.UtcNow, "", new ExportRecord[0]);
        bool cancelled = false;
        try {
          DiagnosticPackage.Save(dir, dir, new[] { snapshot },
              new ExportRequest(ExportSource.Console, ExportFormat.Json, "finalize-cancel"),
              false, false, false, token: cancellation.Token,
              stage: stage => { if (stage == "Finalizing ZIP") cancellation.Cancel(); });
        } catch (OperationCanceledException) { cancelled = true; }
        Check(cancelled && !Directory.GetFiles(dir).Any(), "cancel before central directory leaves no output/temp archive");
      }
    } finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
  }

  static void TestSessionSettingsMigration() {
    var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    try {
      string legacy = Path.Combine(root, "GameData", SessionSettingsMigration.LegacyPath);
      string target = Path.Combine(root, "GameData", SessionSettingsMigration.SessionPath);
      Check(!SessionSettingsMigration.Migrate(root) && !File.Exists(target), "no session migration when old file absent");
      Directory.CreateDirectory(Path.GetDirectoryName(legacy));
      string session = "UI\n{\n  showInfo = True\n  quickFilter = PartSculptor\n  windowWidth = 960\n}\n";
      File.WriteAllText(legacy, session);
      Check(SessionSettingsMigration.Migrate(root) && File.ReadAllText(target) == session
          && File.ReadAllText(legacy) == session, "migration copies filter, geometry, severity and preserves old file");
      File.WriteAllText(target, "new session");
      Check(!SessionSettingsMigration.Migrate(root) && File.ReadAllText(target) == "new session"
          && File.ReadAllText(legacy) == session, "migration is idempotent and never overwrites new session");
      Check(!Directory.GetFiles(Path.GetDirectoryName(target), "*.tmp").Any(), "session migration leaves no temporary copy");
    } finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
  }

  static int Main(string[] args) {
    try {
      // Optional: inspect the actual compiled game DLL without loading it or resolving KSP references.
      if (args.Length > 0) {
        using (var file = File.OpenRead(args[0]))
        using (var pe = new PEReader(file)) {
          var metadata = pe.GetMetadataReader();
          Check(metadata.IsAssembly, "production DLL has assembly metadata");
          var references = metadata.AssemblyReferences.Select(handle =>
              metadata.GetString(metadata.GetAssemblyReference(handle).Name)).ToArray();
          Check(!references.Any(name => name.StartsWith("System.IO.Compression", StringComparison.Ordinal)),
              "compiled production DLL has no compression assembly dependency");
        }
      }
      TestExportPhase1();
      TestExportPhase2();
      TestExportPhase3();
      TestExportPhase5();
      TestExportCancellation();
      TestExportPhase9();
      TestExportRemaining();
      TestStoredZipWriter();
      TestSessionSettingsMigration();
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
