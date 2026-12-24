using System;
using System.Linq;
using System.Threading;
using System.Text.RegularExpressions;

namespace KSPDev.LogConsoleEnhanced {
static class ExportPrivacy {
  internal static ExportSnapshot Apply(ExportSnapshot snapshot, string root, CancellationToken token) {
    string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    Func<string,string> clean = value => {
      foreach (string path in new[] { root, home }) {
        if (string.IsNullOrWhiteSpace(path)) continue;
        foreach (string variant in new[] { path.TrimEnd('/', '\\'), path.TrimEnd('/', '\\').Replace('\\','/'), path.TrimEnd('/', '\\').Replace('/','\\') })
          if (variant.Length > 2) value = Regex.Replace(value, Regex.Escape(variant), "[PATH]", RegexOptions.IgnoreCase);
      }
      return Regex.Replace(value, @"(?i)([A-Z]:[\\/]|/(?:home|Users|tmp|var|opt|mnt)/)[^\r\n\t<>|""']+", "[PATH]");
    };
    return new ExportSnapshot(snapshot.Source, snapshot.CapturedAtUtc, "Redacted export", snapshot.Records.Select(r => {
      token.ThrowIfCancellationRequested();
      return new ExportRecord(r.Source, r.Severity, r.RecordId, r.FirstOccurrence, r.LastOccurrence, r.Count,
          clean(r.Origin), clean(r.Title), clean(r.Message), clean(r.StackTrace), r.IsDraft, clean(r.Assemblies), r.Kind);
    }));
  }
}
}
