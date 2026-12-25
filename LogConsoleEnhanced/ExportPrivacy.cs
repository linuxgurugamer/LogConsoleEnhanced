using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;

namespace KSPDev.LogConsoleEnhanced {

enum ArchiveExportMode { Exclude, Raw, Redacted }

static class ArchiveExportPolicy {
  // A raw preference is suppressed, not forgotten, when report privacy is on.
  // Invalid modes fail closed. Redacted archives are an explicit opt-in.
  internal static ArchiveExportMode Effective(ArchiveExportMode mode, bool reportRedacted) {
    if (mode == ArchiveExportMode.Redacted) return ArchiveExportMode.Redacted;
    if (mode == ArchiveExportMode.Raw && !reportRedacted) return ArchiveExportMode.Raw;
    return ArchiveExportMode.Exclude;
  }
}

static class ExportPrivacy {
  // Build matchers once per export, not once per log line. Timeout protects
  // cancellation and fail-closed behavior on unusual input.
  static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(2);
  static readonly Regex CommonPaths = new Regex(
      @"(?i)([A-Z]:[\\/]|\\\\[^\\/\s]+[\\/]|/(?:home|Users|tmp|var|opt|mnt|Volumes)/)[^\r\n\t<>|""']+",
      RegexOptions.CultureInvariant, MatchTimeout);

  sealed class PathRedactor {
    readonly Regex[] knownPaths;
    internal PathRedactor(string root) {
      string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
      var variants = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      foreach (string path in new[] { root, home }) {
        if (string.IsNullOrWhiteSpace(path)) continue;
        string trimmed = path.TrimEnd('/', '\\');
        foreach (string variant in new[] { trimmed, trimmed.Replace('\\','/'), trimmed.Replace('/','\\') })
          if (variant.Length > 2) variants.Add(variant);
      }
      knownPaths = variants.OrderByDescending(p => p.Length).Select(p => new Regex(
          Regex.Escape(p), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout)).ToArray();
    }

    internal string Clean(string value, out long replacements) {
      long count = 0;
      MatchEvaluator replace = m => { ++count; return "[PATH]"; };
      foreach (var path in knownPaths) value = path.Replace(value, replace);
      value = CommonPaths.Replace(value, replace);
      replacements = count;
      return value;
    }
    internal string Clean(string value) {
      long ignored;
      return Clean(value, out ignored);
    }
  }

  internal static ExportSnapshot Apply(ExportSnapshot snapshot, string root, CancellationToken token) {
    var clean = new PathRedactor(root);
    return new ExportSnapshot(snapshot.Source, snapshot.CapturedAtUtc, "Redacted export", snapshot.Records.Select(r => {
      token.ThrowIfCancellationRequested();
      return new ExportRecord(r.Source, r.Severity, r.RecordId, r.FirstOccurrence, r.LastOccurrence, r.Count,
          clean.Clean(r.Origin), clean.Clean(r.Title), clean.Clean(r.Message), clean.Clean(r.StackTrace),
          r.IsDraft, clean.Clean(r.Assemblies), r.Kind);
    }));
  }

  internal sealed class ArchiveStatistics {
    internal long InputBytes, Lines, ChangedLines, Replacements;
  }

  // A line must be processed as a unit: redacting independent byte chunks
  // could leak a path spanning their boundary. Bound pathological lines
  // instead of copying fragments or allocating unlimited memory.
  internal const int MaxArchiveLineChars = 1024 * 1024;

  internal static ArchiveStatistics RedactArchive(Stream input, TextWriter output, long length,
      string root, CancellationToken token, Action<long,long> bytes = null) {
    if (length < 0) throw new ArgumentOutOfRangeException("length");
    token.ThrowIfCancellationRequested();
    var stats = new ArchiveStatistics();
    var redactor = new PathRedactor(root);
    // KSP persistent logs use UTF-8. Reject invalid input, rather than
    // silently passing binary or incorrectly decoded private text through.
    var decoder = new UTF8Encoding(false, true).GetDecoder();
    var buffer = new byte[65536];
    var chars = new char[buffer.Length + 2];
    var line = new StringBuilder();
    bool firstChar = true, afterCr = false;
    Action flush = () => {
      token.ThrowIfCancellationRequested();
      long replacements;
      string cleaned = redactor.Clean(line.ToString(), out replacements);
      output.Write(cleaned);
      ++stats.Lines;
      if (replacements != 0) ++stats.ChangedLines;
      stats.Replacements += replacements;
      line.Length = 0;
    };
    Action<int> process = count => {
      for (int i = 0; i < count; ++i) {
        char c = chars[i];
        if (firstChar) {
          firstChar = false;
          if (c == '\uFEFF') continue; // optional UTF-8 BOM
        }
        if (c == '\0') throw new InvalidDataException("Archive is not UTF-8 log text.");
        if (afterCr) {
          afterCr = false;
          if (c == '\n') { output.Write(c); continue; }
        }
        if (c == '\r' || c == '\n') {
          flush();
          output.Write(c);
          afterCr = c == '\r';
        } else {
          if (line.Length >= MaxArchiveLineChars)
            throw new InvalidDataException("Archive contains a line longer than the redaction limit.");
          line.Append(c);
        }
      }
    };
    if (bytes != null) bytes(0, length);
    while (stats.InputBytes < length) {
      token.ThrowIfCancellationRequested();
      int count = input.Read(buffer, 0, (int)Math.Min(buffer.Length, length - stats.InputBytes));
      if (count == 0) throw new EndOfStreamException("Archive shortened during redaction.");
      process(decoder.GetChars(buffer, 0, count, chars, 0, false));
      stats.InputBytes += count;
      if (bytes != null) bytes(stats.InputBytes, length);
    }
    token.ThrowIfCancellationRequested();
    process(decoder.GetChars(buffer, 0, 0, chars, 0, true));
    if (line.Length > 0) flush();
    token.ThrowIfCancellationRequested();
    return stats;
  }
}
}
