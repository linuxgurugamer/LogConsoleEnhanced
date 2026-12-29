// Pure helpers shared by the diagnostic tabs and the standalone regression tests.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace KSPDev.LogConsoleEnhanced {
  static class DiagnosticTabModel {
    internal static ExportSource ExportSourceForTab(int tab) {
      switch (tab) {
        case 1: return ExportSource.Exceptions;
        case 2: return ExportSource.Notes;
        default: return ExportSource.Console;
      }
    }

    internal static string Value(double value, string unit = "", string format = "0.##") {
      if (double.IsNaN(value) || double.IsInfinity(value)) return "N/A";
      return value.ToString(format, CultureInfo.InvariantCulture) + (unit.Length == 0 ? "" : " " + unit);
    }

    // A measured simulation / wall-clock ratio; never divide by a zero or negative sample.
    internal static double PhysicsTimeRatio(double elapsedGame, double elapsedReal, bool onRails) {
      if (onRails || elapsedGame < 0 || elapsedReal <= 0
          || double.IsNaN(elapsedGame) || double.IsNaN(elapsedReal)
          || double.IsInfinity(elapsedGame) || double.IsInfinity(elapsedReal)) return double.NaN;
      return elapsedGame / elapsedReal;
    }

    // Stock stage groups are ordered in the order in which they will burn (descending stage).
    // The single-panel view chooses the active group if present, otherwise the first group.
    internal static T[] SelectStages<T>(IEnumerable<T> stages, Func<T, int> number,
                                         bool all, int? currentStage) {
      var sorted = stages.OrderByDescending(number).ToArray();
      if (all || sorted.Length == 0) return sorted;
      if (currentStage.HasValue) {
        foreach (var stage in sorted) {
          if (number(stage) == currentStage.Value) return new[] { stage };
        }
      }
      return new[] { sorted[0] };
    }

    internal static string GameDataRelativeDll(string gameRoot, string path) {
      if (string.IsNullOrEmpty(gameRoot) || string.IsNullOrEmpty(path)) return null;
      try {
        var root = Path.GetFullPath(Path.Combine(gameRoot, "GameData"))
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        // KSP's loader can provide either a full path or one relative to the game directory.
        var full = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(gameRoot, path));
        var comparison = Path.DirectorySeparatorChar == '\\'
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!full.StartsWith(root, comparison)
            || !string.Equals(Path.GetExtension(full), ".dll", StringComparison.OrdinalIgnoreCase)) return null;
        return full.Substring(root.Length).Replace('\\', '/');
      } catch (ArgumentException) {
        return null;
      } catch (IOException) {
        return null;
      } catch (NotSupportedException) {
        return null;
      }
    }
  }
}
