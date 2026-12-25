using System;
using System.IO;

namespace KSPDev.LogConsoleEnhanced {

// All paths owned by this mod are relative to the game installation, not the
// process working directory. Keep the default writer, cleanup and export in sync.
static class LogPaths {
  internal const string PersistentDirectory = "Logs/LogConsoleEnhanced/logs";
  internal const string ExceptionDirectory = "Logs/LogConsoleEnhanced/ExceptionDetector";
  internal const string ExceptionLog = ExceptionDirectory + "/ed.log";
  internal const string LegacyPersistentDirectory = "GameData/KSPDev/logs";

  internal static string Absolute(string gameRoot, string path) {
    return Path.GetFullPath(Path.Combine(gameRoot, path));
  }

  // Upgrade the old generated default (including absolute and slash variants).
  // Preserve intentionally configured custom directories.
  internal static string UpgradePersistentDirectory(string gameRoot, string configured) {
    if (string.IsNullOrWhiteSpace(configured)) return PersistentDirectory;
    string normalized = configured.Trim().Replace('\\', '/').TrimEnd('/');
    if (string.Equals(normalized, LegacyPersistentDirectory, StringComparison.OrdinalIgnoreCase))
      return PersistentDirectory;
    try {
      var full = Absolute(gameRoot, normalized).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
      var legacy = Absolute(gameRoot, LegacyPersistentDirectory);
      if (string.Equals(full, legacy, StringComparison.OrdinalIgnoreCase)) return PersistentDirectory;
    } catch (ArgumentException) { }
      catch (NotSupportedException) { }
      catch (PathTooLongException) { }
    return configured;
  }
}
}
