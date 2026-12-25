// Restricted cleanup of archived files in the dedicated LogConsoleEnhanced logs directory.
using System;
using System.Collections.Generic;
using System.IO;

namespace KSPDev.LogConsoleEnhanced {

static class DiskLogCleanup {
  internal sealed class Result {
    internal int Deleted, Active, Other, Failed;
    internal readonly List<string> Errors = new List<string>();
    internal string Summary {
      get {
        return string.Format("Disk logs: {0} deleted, {1} active kept, {2} other entries kept, {3} failed.",
            Deleted, Active, Other, Failed)
            + (Errors.Count == 0 ? "" : " " + string.Join("; ", Errors.ToArray()));
      }
    }
  }

  internal static string DirectoryPath(string kspRoot) {
    return LogPaths.Absolute(kspRoot, LogPaths.PersistentDirectory);
  }

  internal static bool IsLogFile(string path) {
    var name = Path.GetFileName(path);
    return name.EndsWith(".INFO.txt", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".WARNING.txt", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".ERROR.txt", StringComparison.OrdinalIgnoreCase)
        || name.EndsWith(".log", StringComparison.OrdinalIgnoreCase);
  }

  internal static Result Clear(string kspRoot, IEnumerable<string> activePaths) {
    var result = new Result();
    var directory = DirectoryPath(kspRoot);
    if (!Directory.Exists(directory)) {
      return result;
    }
    // Never follow redirects under the game installation, or recurse into subdirectories.
    for (var parent = new DirectoryInfo(directory); parent != null; parent = parent.Parent) {
      if ((parent.Attributes & FileAttributes.ReparsePoint) != 0) {
        throw new IOException("Refusing to clear a redirected log directory: " + parent.FullName);
      }
      if (string.Equals(parent.FullName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
          Path.GetFullPath(kspRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)) {
        break;
      }
    }
    // Case-insensitive comparison is conservative on case-sensitive filesystems.
    var active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var path in activePaths) {
      active.Add(Path.GetFullPath(path));
    }
    foreach (var entry in Directory.GetFileSystemEntries(directory)) {
      try {
        if (active.Contains(Path.GetFullPath(entry))) {
          result.Active++;
          continue;
        }
        var attrs = File.GetAttributes(entry);
        if ((attrs & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0
            || !IsLogFile(entry)) {
          result.Other++;
          continue;
        }
        // A file held open by another writer (where sharing is enforced) is not removed.
        using (File.Open(entry, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) {
        }
        File.Delete(entry);
        result.Deleted++;
      } catch (Exception ex) {
        result.Failed++;
        if (result.Errors.Count < 3) {
          result.Errors.Add(Path.GetFileName(entry) + ": " + ex.Message);
        }
      }
    }
    return result;
  }
}

} // namespace KSPDev.LogConsoleEnhanced
