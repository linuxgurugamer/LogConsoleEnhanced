// Shared export contract. No Unity, KSP configuration, or file I/O dependencies.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace KSPDev.LogConsoleEnhanced {

enum ExportSource { Console, Exceptions, Notes }
enum ExportFormat { Log, Text, Csv, Tsv, Json, Html, Markdown }
enum ExportSeverity { Info, Warning, Error, Exception, Assert, Other }
enum ExportScope { Filtered, All, Page, Selected, Recent, TimeRange, SinceLastExport }
[Flags]
enum ExportFields { None = 0, Severity = 1, Times = 2, Origin = 4, Title = 8,
  Message = 16, Stack = 32, Count = 64, Id = 128, Draft = 256, Assemblies = 512, Kind = 1024, All = 2047 }

// Scope is applied before independent severity filtering. Untimed records are excluded
// from time ranges; notes have no severity and are not affected by severity toggles.
static class ExportSelection {
  internal static IEnumerable<LogRecord> SelectedLogs(IEnumerable<LogRecord> rows, ISet<int> marks, int expanded) {
    return rows.Where(r => marks.Count > 0 ? marks.Contains(r.srcLog.id) : r.srcLog.id == expanded);
  }
  internal static ExportSnapshot Apply(ExportSnapshot snapshot, ExportRequest request) {
    if (snapshot.Source != request.Source) throw new ArgumentException("Source mismatch");
    IEnumerable<ExportRecord> rows = snapshot.Records;
    if (request.Scope == ExportScope.SinceLastExport && request.From.HasValue)
      rows = rows.Where(r => r.LastOccurrence.HasValue && r.LastOccurrence.Value.ToUniversalTime() >= request.From.Value);
    if (request.Scope == ExportScope.Recent) rows = rows.OrderByDescending(r => r.LastOccurrence).Take(request.RecentCount);
    if (request.Scope == ExportScope.TimeRange)
      rows = rows.Where(r => r.LastOccurrence.HasValue && r.FirstOccurrence.HasValue
          && r.LastOccurrence.Value >= request.From.Value && r.FirstOccurrence.Value <= request.To.Value);
    rows = rows.Where(r => !r.Severity.HasValue || (request.SeverityMask & (1 << (int)r.Severity.Value)) != 0);
    return new ExportSnapshot(snapshot.Source, snapshot.CapturedAtUtc, snapshot.Context, rows);
  }
  internal static IEnumerable<ExportRecord> Issues(IEnumerable<ExportRecord> rows, long minimum, int sort, bool summary) {
    rows = rows.Where(r => r.Count >= minimum);
    if (sort == 1) rows = rows.OrderBy(r => r.Origin, StringComparer.OrdinalIgnoreCase).ThenByDescending(r => r.Count);
    else if (sort == 2) rows = rows.OrderByDescending(r => r.Severity).ThenByDescending(r => r.Count);
    else rows = rows.OrderByDescending(r => r.Count);
    return summary ? rows.Select(r => new ExportRecord(r.Source, r.Severity, r.RecordId,
        r.FirstOccurrence, r.LastOccurrence, r.Count, r.Origin, r.Title, r.Message, "", r.IsDraft, r.Assemblies, r.Kind)) : rows;
  }
  internal static ExportSnapshot Annotate(ExportSnapshot console, IEnumerable<ExportRecord> notes) {
    var annotations = notes.Select(n => new ExportRecord(ExportSource.Console, null, null,
        n.FirstOccurrence, n.LastOccurrence, 1, "Notes2Log", n.Title, n.Message, "", n.IsDraft, kind: "note"));
    return new ExportSnapshot(console.Source, console.CapturedAtUtc, console.Context + " | Note annotations",
        console.Records.Concat(annotations).OrderBy(r => !r.LastOccurrence.HasValue)
        .ThenBy(r => r.LastOccurrence.HasValue ? r.LastOccurrence.Value.ToUniversalTime() : DateTime.MaxValue));
  }
  internal static DateTime? Watermark(ExportSnapshot snapshot, DateTime? previous) {
    return snapshot.Records.Where(r => r.Kind == "record" && r.LastOccurrence.HasValue)
        .Select(r => (DateTime?)r.LastOccurrence.Value.ToUniversalTime()).Concat(new[] { previous }).Max();
  }
  internal static string Preview(ExportRecord r, ExportFields fields) {
    var parts = new List<string>();
    if ((fields & ExportFields.Kind) != 0 && r.Kind != "record") parts.Add("[" + r.Kind + "]");
    if ((fields & ExportFields.Assemblies) != 0 && r.Assemblies.Length > 0) parts.Add("Assemblies: " + r.Assemblies);
    if ((fields & ExportFields.Severity) != 0 && r.Severity.HasValue) parts.Add("[" + r.Severity.Value + "]");
    if ((fields & ExportFields.Times) != 0 && r.FirstOccurrence.HasValue) {
      parts.Add(r.FirstOccurrence.Value.ToString("yyyy-MM-dd HH:mm:ss"));
      if (r.LastOccurrence.HasValue && r.LastOccurrence != r.FirstOccurrence) parts.Add("– " + r.LastOccurrence.Value.ToString("yyyy-MM-dd HH:mm:ss"));
    }
    if ((fields & ExportFields.Id) != 0 && r.RecordId.HasValue) parts.Add("#" + r.RecordId.Value);
    if ((fields & ExportFields.Count) != 0) parts.Add(r.Count + " x");
    if ((fields & ExportFields.Draft) != 0 && (r.Source == ExportSource.Notes || r.Kind == "note")) parts.Add(r.IsDraft ? "[Draft]" : "[Saved]");
    if ((fields & ExportFields.Origin) != 0 && r.Origin.Length > 0) parts.Add(r.Origin);
    if ((fields & ExportFields.Title) != 0 && r.Title.Length > 0) parts.Add(r.Title);
    if ((fields & ExportFields.Message) != 0) parts.Add(r.Message);
    if ((fields & ExportFields.Stack) != 0 && r.StackTrace.Length > 0) parts.Add(r.StackTrace);
    return string.Join(" | ", parts);
  }
}

/// <summary>Immutable options for an export job.</summary>
sealed class ExportRequest {
  internal readonly ExportSource Source;
  internal readonly ExportFormat Format;
  internal readonly string FileStem;
  internal readonly ExportScope Scope;
  internal readonly int SeverityMask, RecentCount;
  internal readonly ExportFields Fields;
  internal readonly DateTime? From, To;

  internal ExportRequest(ExportSource source, ExportFormat format, string fileStem,
      ExportScope scope = ExportScope.Filtered, int severityMask = 63,
      ExportFields fields = ExportFields.All, int recentCount = 100,
      DateTime? from = null, DateTime? to = null) {
    if (!Enum.IsDefined(typeof(ExportScope), scope)) throw new ArgumentOutOfRangeException("scope");
    if (recentCount < 1) throw new ArgumentOutOfRangeException("recentCount");
    if (scope == ExportScope.TimeRange && (!from.HasValue || !to.HasValue || from > to))
      throw new ArgumentException("Enter a valid time range.");
    Scope = scope; SeverityMask = severityMask; Fields = fields; RecentCount = recentCount;
    From = from; To = to;
    if (!Enum.IsDefined(typeof(ExportSource), source)) throw new ArgumentOutOfRangeException("source");
    if (!Enum.IsDefined(typeof(ExportFormat), format)) throw new ArgumentOutOfRangeException("format");
    FileStem = (fileStem ?? "").Trim();
    if (!IsValidFileStem(FileStem)) throw new ArgumentException("Enter a valid filename without a path or extension.", "fileStem");
    Source = source;
    Format = format;
  }

  internal string FileName { get { return FileStem + GetExtension(Format); } }

  internal static string DefaultFileStem(DateTime time) {
    return "LogConsoleEnhanced_" + time.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
  }

  internal static string GetExtension(ExportFormat format) {
    switch (format) {
      case ExportFormat.Log: return ".log";
      case ExportFormat.Text: return ".txt";
      case ExportFormat.Csv: return ".csv";
      case ExportFormat.Tsv: return ".tsv";
      case ExportFormat.Json: return ".json";
      case ExportFormat.Html: return ".html";
      case ExportFormat.Markdown: return ".md";
      default: throw new ArgumentOutOfRangeException("format");
    }
  }

  // Portable file stems, including Windows's reserved device names. No directory traversal.
  internal static bool IsValidFileStem(string stem) {
    if (string.IsNullOrWhiteSpace(stem) || stem.Length > 120 || stem != stem.Trim()) return false;
    if (stem.Any(c => char.IsControl(c) || "<>:\"/\\|?*.".IndexOf(c) >= 0)) return false;
    string upper = stem.ToUpperInvariant();
    if (upper == "CON" || upper == "PRN" || upper == "AUX" || upper == "NUL") return false;
    if (upper.Length == 4 && (upper.StartsWith("COM", StringComparison.Ordinal)
        || upper.StartsWith("LPT", StringComparison.Ordinal))
        && "123456789¹²³".IndexOf(upper[3]) >= 0) return false;
    return true;
  }
}

/// <summary>Detached record: no reference to mutable Unity logs, issues, or the notes editor.</summary>
sealed class ExportRecord {
  internal readonly ExportSource Source;
  internal readonly ExportSeverity? Severity;
  internal readonly int? RecordId;
  internal readonly DateTime? FirstOccurrence, LastOccurrence;
  internal readonly long Count;
  internal readonly string Origin, Title, Message, StackTrace, Assemblies, Kind;
  internal readonly bool IsDraft;

  internal ExportRecord(ExportSource source, ExportSeverity? severity, int? recordId,
                        DateTime? firstOccurrence, DateTime? lastOccurrence, long count,
                        string origin, string title, string message, string stackTrace,
                        bool isDraft = false, string assemblies = "", string kind = "record") {
    if (!Enum.IsDefined(typeof(ExportSource), source)) throw new ArgumentOutOfRangeException("source");
    if (count < 1) throw new ArgumentOutOfRangeException("count");
    Source = source;
    Severity = severity;
    RecordId = recordId;
    FirstOccurrence = firstOccurrence;
    LastOccurrence = lastOccurrence;
    Count = count;
    Origin = origin ?? "";
    Title = title ?? "";
    Message = message ?? "";
    StackTrace = stackTrace ?? "";
    IsDraft = isDraft; Assemblies = assemblies ?? ""; Kind = kind ?? "record";
  }
}

/// <summary>Point-in-time export data, materialized once at a safe UI boundary.</summary>
sealed class ExportSnapshot {
  internal readonly ExportSource Source;
  internal readonly DateTime CapturedAtUtc;
  internal readonly string Context;
  internal readonly ReadOnlyCollection<ExportRecord> Records;

  internal ExportSnapshot(ExportSource source, DateTime capturedAtUtc, string context,
                          IEnumerable<ExportRecord> records) {
    if (!Enum.IsDefined(typeof(ExportSource), source)) throw new ArgumentOutOfRangeException("source");
    if (records == null) throw new ArgumentNullException("records");
    var copy = records.ToArray();
    if (copy.Any(record => record == null || record.Source != source))
      throw new ArgumentException("All snapshot records must belong to the selected source.", "records");
    Source = source;
    CapturedAtUtc = capturedAtUtc;
    Context = context ?? "";
    Records = Array.AsReadOnly(copy);
  }
}

} // namespace KSPDev.LogConsoleEnhanced
