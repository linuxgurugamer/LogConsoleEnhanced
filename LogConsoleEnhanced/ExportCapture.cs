// Adapt existing data into detached export records without changing filters or log capture.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KSPDev.LogConsoleEnhanced {

static class ExportCapture {
  internal static ExportSeverity Severity(LogType type) {
    switch (type) {
      case LogType.Log: return ExportSeverity.Info;
      case LogType.Warning: return ExportSeverity.Warning;
      case LogType.Error: return ExportSeverity.Error;
      case LogType.Exception: return ExportSeverity.Exception;
      case LogType.Assert: return ExportSeverity.Assert;
      default: return ExportSeverity.Other;
    }
  }

  internal static ExportRecord Log(LogRecord record) {
    if (record == null) throw new ArgumentNullException("record");
    var log = record.srcLog;
    return new ExportRecord(ExportSource.Console, Severity(log.type), log.id,
        log.timestamp, record.timestamp, record.RepetitionCount, log.source, "",
        log.message, log.stackTrace, assemblies: string.Join("; ", QuickFilter.GetAssemblyNames(log.stackFrames).OrderBy(n => n, StringComparer.OrdinalIgnoreCase)));
  }

  // The detector doesn't track per-issue times. Never invent them.
  internal static ExportRecord Issue(LogType severity, long count, string source,
                                     string message, string stack) {
    return new ExportRecord(ExportSource.Exceptions, Severity(severity), null,
        null, null, count, source, "", message, stack);
  }

  internal static IEnumerable<ExportRecord> IssueMetadata(double rate, string rules, bool includeRate, bool includeRules) {
    if (includeRate) yield return new ExportRecord(ExportSource.Exceptions, null, null, null, null, 1,
        "Exception Detector", "Exceptions/sec (rolling 10s)", rate.ToString("F2", System.Globalization.CultureInfo.InvariantCulture), "", kind: "statistic");
    if (includeRules) yield return new ExportRecord(ExportSource.Exceptions, null, null, null, null, 1,
        "Exception Detector", "Detection rules and settings", rules, "", kind: "rules");
  }

  // Saved notes and a changed/new draft are separate records. Avoid duplicating an
  // unmodified selected note, but retain edits to it without saving anything.
  internal static IEnumerable<ExportRecord> Notes(IEnumerable<NotesLibrary.Note> saved,
      int selected, string draftTitle, string draftBody, int scope = 0) {
    if (scope == 3) {
      if (NotesLibrary.IsValid(draftTitle, draftBody)) {
        bool unchanged = false;
        DateTime? savedAt = null;
        int i = 0;
        foreach (var note in saved) {
          if (i++ == selected) { unchanged = note.Title == (draftTitle ?? "") && note.Body == (draftBody ?? ""); if (unchanged) savedAt = note.SavedAtUtc; }
        }
        yield return Note(draftTitle, draftBody, !unchanged, savedAt);
      }
      yield break;
    }
    bool draftMatchesSelected = false;
    int index = 0;
    foreach (var note in saved) {
      if (index == selected && note.Title == (draftTitle ?? "") && note.Body == (draftBody ?? ""))
        draftMatchesSelected = true;
      if (scope != 2 || index == selected) yield return Note(note.Title, note.Body, false, note.SavedAtUtc);
      ++index;
    }
    if (scope == 0 && !draftMatchesSelected && NotesLibrary.IsValid(draftTitle, draftBody))
      yield return Note(draftTitle, draftBody, true);
  }

  static ExportRecord Note(string title, string body, bool draft, DateTime? time = null) {
    return new ExportRecord(ExportSource.Notes, null, null, time, time, 1, "",
        title, body, "", draft);
  }
}

} // namespace KSPDev.LogConsoleEnhanced
