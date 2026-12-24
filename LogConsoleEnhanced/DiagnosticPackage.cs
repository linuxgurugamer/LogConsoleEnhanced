using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace KSPDev.LogConsoleEnhanced {
static class DiagnosticPackage {
  internal static string Save(string directory, string root, IEnumerable<ExportSnapshot> reports,
      ExportRequest request, bool rawLogs, bool config, bool system, CancellationToken token = default(CancellationToken), Action tick = null, Action<string> stage = null, bool redacted = false, string[] archives = null, string[] activePaths = null,
      Action<long,long> bytes = null) {
    token.ThrowIfCancellationRequested();
    Directory.CreateDirectory(directory);
    string path = Path.Combine(directory, request.FileStem + ".zip");
    string temp = Path.Combine(directory, ".export-" + Guid.NewGuid().ToString("N") + ".tmp");
    bool created = false;
    try {
      using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
        created = true;
        using (var zip = new StoredZipWriter(stream, token)) {
          var summary = new List<string> { "LogConsoleEnhanced diagnostic package", "Created UTC: " + DateTime.UtcNow.ToString("o"), redacted ? "Best-effort privacy redaction; raw attachments excluded." : "No automatic privacy redaction." };
          foreach (var report in reports) {
            token.ThrowIfCancellationRequested();
            if (stage != null) stage("Writing " + report.Source);
            var options = new ExportRequest(report.Source, request.Format, request.FileStem,
                ExportScope.All, request.SeverityMask, request.Fields);
            var selected = ExportSelection.Apply(report, options);
            string name = report.Source + ExportRequest.GetExtension(request.Format);
            using (var writer = new StreamWriter(zip.OpenEntry(name), new UTF8Encoding(request.Format == ExportFormat.Csv || request.Format == ExportFormat.Tsv)))
              ExportWriter.Write(writer, selected, options, token, tick);
            summary.Add(name + ": " + selected.Records.Count + " records");
          }
          token.ThrowIfCancellationRequested();
          if (system) {
            if (stage != null) stage("Building installed mod inventory");
            WriteText(zip, "InstalledMods.txt", ExportAttachments.Inventory(root, token));
            WriteText(zip, "SystemInformation.txt", "OS: " + Environment.OSVersion + "\n64-bit process: " + Environment.Is64BitProcess + "\nProcessors: " + Environment.ProcessorCount + "\nRuntime: " + Environment.Version);
            WriteText(zip, "LoadedAssemblies.txt", string.Join("\n", AppDomain.CurrentDomain.GetAssemblies().Select(a => a.FullName).OrderBy(n => n)));
          }
          if (rawLogs && !redacted) {
            AddFile(zip, root, "KSP.log", summary, token, stage, bytes);
            AddFile(zip, root, "Player.log", summary, token, stage, bytes,
                ExportAttachments.FindPlayerLog(root, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"), Environment.OSVersion.Platform));
            AddFile(zip, root, "Logs/ModuleManager/ModuleManager.log", summary, token, stage, bytes);
          }
          if (config && !redacted) {
            AddFile(zip, root, "GameData/ModuleManager.ConfigCache", summary, token, stage, bytes);
            AddFile(zip, root, "GameData/LogConsoleEnhanced/PluginData/settings.cfg", summary, token, stage, bytes);
          }
          if (!redacted && archives != null && archives.Length > 0) {
            var available = new HashSet<string>(ExportAttachments.Archives(root, activePaths ?? new string[0]), StringComparer.Ordinal);
            foreach (string name in archives.Distinct()) {
              token.ThrowIfCancellationRequested();
              if (!available.Contains(name)) { summary.Add("Selected archive unavailable."); continue; }
              AddFile(zip, root, "GameData/KSPDev/logs/" + name, summary, token, stage, bytes);
            }
          }
          WriteText(zip, "ExportSummary.txt", string.Join("\n", summary));
          token.ThrowIfCancellationRequested();
          if (stage != null) stage("Finalizing ZIP");
          zip.Complete();
        }
      }
      token.ThrowIfCancellationRequested();
      File.Move(temp, path);
      return path;
    } finally { if (created && File.Exists(temp)) File.Delete(temp); }
  }
  static void WriteText(StoredZipWriter zip, string name, string text) {
    using (var writer = new StreamWriter(zip.OpenEntry(name), new UTF8Encoding(false))) writer.Write(text);
  }
  static void AddFile(StoredZipWriter zip, string root, string relative, List<string> summary, CancellationToken token, Action<string> stage, Action<long,long> bytes, string sourceOverride = null) {
    token.ThrowIfCancellationRequested();
    if (stage != null) stage("Copying " + relative);
    string source = sourceOverride ?? Path.Combine(root, relative);
    if (bytes != null) bytes(0, 0);
    if (!File.Exists(source)) { summary.Add("Missing: " + relative); return; }
    using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
    using (var output = zip.OpenEntry("Attachments/" + relative)) {
      long total = input.Length, remaining = total;
      if (bytes != null) bytes(0, total);
      var buffer = new byte[65536];
      while (remaining > 0) {
        token.ThrowIfCancellationRequested();
        int count = input.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
        if (count == 0) { summary.Add("File shortened during copy: " + relative); break; }
        output.Write(buffer, 0, count); remaining -= count;
        if (bytes != null) bytes(total - remaining, total);
      }
    }
    summary.Add("Included: " + relative);
  }
}
}
