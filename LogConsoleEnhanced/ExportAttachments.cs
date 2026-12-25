using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
using System.Reflection;

namespace KSPDev.LogConsoleEnhanced {
static class ExportAttachments {
  internal static string[] Archives(string root, IEnumerable<string> active, bool includeActive = false) {
    var dir = DiskLogCleanup.DirectoryPath(root);
    if (!Directory.Exists(dir)) return new string[0];
    for (var p = new DirectoryInfo(dir); p != null; p = p.Parent)
      if ((p.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Redirected log directory.");
    var excluded = new HashSet<string>(active.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
    return Directory.GetFiles(dir).Where(p => DiskLogCleanup.IsLogFile(p)
        && (includeActive || !excluded.Contains(Path.GetFullPath(p))) && (File.GetAttributes(p) & FileAttributes.ReparsePoint) == 0)
        .Select(Path.GetFileName).OrderByDescending(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
  }

  // Only verified, top-level archive names that actually identify current
  // writers. Do not substitute historical or custom-directory files.
  internal static string[] CurrentArchives(string root, IEnumerable<string> active,
      IEnumerable<string> available) {
    var dir = DiskLogCleanup.DirectoryPath(root);
    var comparer = Environment.OSVersion.Platform == PlatformID.Win32NT
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    var current = new HashSet<string>(active.Select(Path.GetFullPath), comparer);
    return available.Where(name => !string.IsNullOrEmpty(name) && name == Path.GetFileName(name)
        && DiskLogCleanup.IsLogFile(name) && current.Contains(Path.GetFullPath(Path.Combine(dir, name)))).ToArray();
  }

  internal static string FindPlayerLog(string root, string home, string local, string xdg, PlatformID os) {
    var candidates = new List<string> { Path.Combine(root, "Player.log") };
    if (os == PlatformID.Win32NT && !string.IsNullOrEmpty(local)) {
      var parent = Path.GetDirectoryName(local.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
      if (!string.IsNullOrEmpty(parent)) candidates.Add(Path.Combine(parent, "LocalLow", "Squad", "Kerbal Space Program", "Player.log"));
    }
    if (os == PlatformID.Unix && !string.IsNullOrEmpty(home)) {
      var config = !string.IsNullOrEmpty(xdg) && Path.IsPathRooted(xdg) ? xdg : Path.Combine(home, ".config");
      candidates.Add(Path.Combine(config, "unity3d", "Squad", "Kerbal Space Program", "Player.log"));
    }
    // Mono on macOS sometimes reports Unix.
    if ((os == PlatformID.MacOSX || os == PlatformID.Unix) && !string.IsNullOrEmpty(home))
      candidates.Add(Path.Combine(home, "Library", "Logs", "Squad", "Kerbal Space Program", "Player.log"));
    return candidates.Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
  }

  // Read only the basic AVC VERSION object, never copy arbitrary manifest content.
  static string ManifestVersion(string path) {
    try {
      if (new FileInfo(path).Length > 1024 * 1024) return "version unavailable";
      string text = File.ReadAllText(path);
      var block = Regex.Match(text, @"""VERSION""\s*:\s*\{([^{}]*)\}", RegexOptions.IgnoreCase);
      if (!block.Success) return "version unavailable";
      var parts = new List<string>();
      foreach (string key in new[] { "MAJOR", "MINOR", "PATCH", "BUILD" }) {
        var number = Regex.Match(block.Groups[1].Value, Regex.Escape("\"" + key + "\"") + @"\s*:\s*([0-9]+)", RegexOptions.IgnoreCase);
        if (!number.Success) { if (key == "BUILD") break; return "version unavailable"; }
        parts.Add(number.Groups[1].Value);
      }
      return string.Join(".", parts);
    } catch (IOException) { return "version unavailable"; }
      catch (UnauthorizedAccessException) { return "version unavailable"; }
  }

  // Inventory includes content-only folders, AVC versions and installed DLLs, including
  // unloaded assemblies. Names/versions are read from disk without loading assemblies.
  internal static string Inventory(string root, CancellationToken token) {
    string dir = Path.Combine(root, "GameData");
    var output = new StringBuilder("GameData inventory (folders, declared AVC versions and DLL assembly identities; loaded assemblies listed separately)\n");
    if (!Directory.Exists(dir)) return output.AppendLine("GameData not found").ToString();
    if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) return output.AppendLine("Redirected GameData not scanned").ToString();
    var pending = new Stack<string>(); pending.Push(dir);
    while (pending.Count > 0) {
      token.ThrowIfCancellationRequested();
      string current = pending.Pop();
      try {
        foreach (string child in Directory.GetDirectories(current).OrderByDescending(x => x, StringComparer.OrdinalIgnoreCase)) {
          token.ThrowIfCancellationRequested();
          if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0) continue;
          if (current == dir) output.AppendLine("Folder: " + Path.GetFileName(child));
          pending.Push(child);
        }
        if (Directory.GetFiles(current, "*.cfg").Length > 0)
          output.AppendLine("Config folder: " + (current == dir ? "." : current.Substring(dir.Length + 1).Replace('\\', '/')));
        foreach (string manifest in Directory.GetFiles(current, "*.version").OrderBy(x => x, StringComparer.OrdinalIgnoreCase)) {
          token.ThrowIfCancellationRequested();
          if ((File.GetAttributes(manifest) & FileAttributes.ReparsePoint) == 0)
            output.AppendLine("Manifest: " + manifest.Substring(dir.Length + 1).Replace('\\', '/') + " | " + ManifestVersion(manifest));
        }
        foreach (string dll in Directory.GetFiles(current, "*.dll").OrderBy(x => x, StringComparer.OrdinalIgnoreCase)) {
          token.ThrowIfCancellationRequested();
          if ((File.GetAttributes(dll) & FileAttributes.ReparsePoint) != 0) continue;
          string identity = "assembly identity unavailable";
          try { identity = AssemblyName.GetAssemblyName(dll).FullName; }
          catch (Exception ex) when (ex is IOException || ex is BadImageFormatException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException) { }
          output.AppendLine("DLL: " + dll.Substring(dir.Length + 1).Replace('\\', '/') + " | " + identity);
        }
      } catch (IOException) { output.AppendLine("Some entries could not be read."); }
        catch (UnauthorizedAccessException) { output.AppendLine("Some entries could not be read."); }
    }
    return output.ToString();
  }
}
}
