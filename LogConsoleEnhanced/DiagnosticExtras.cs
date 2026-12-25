using System;
using System.IO;
using System.Linq;

namespace KSPDev.LogConsoleEnhanced {

// Immutable request data captured on the game thread; no KSP access in export worker.
sealed class DiagnosticExtras {
  internal readonly bool ModuleManagerLogs, ModuleManagerCache, CurrentSave, DetectorLog, CurrentLogsOnly;
  internal readonly string SaveFolder;
  internal DiagnosticExtras(bool mmLogs, bool mmCache, bool currentSave, string saveFolder,
      bool detectorLog = false, bool currentLogsOnly = false) {
    ModuleManagerLogs = mmLogs; ModuleManagerCache = mmCache;
    CurrentSave = currentSave; SaveFolder = saveFolder;
    DetectorLog = detectorLog; CurrentLogsOnly = currentLogsOnly;
  }
  internal static DiagnosticExtras Simple(string saveFolder) {
    return new DiagnosticExtras(true, true, true, saveFolder, detectorLog: true, currentLogsOnly: true);
  }
  internal static bool SafeSegment(string name) {
    if (string.IsNullOrWhiteSpace(name)) return false;
    string device = name.Split('.')[0].ToUpperInvariant();
    if (device == "CON" || device == "PRN" || device == "AUX" || device == "NUL"
        || (device.Length == 4 && (device.StartsWith("COM", StringComparison.Ordinal)
            || device.StartsWith("LPT", StringComparison.Ordinal)) && "123456789¹²³".Contains(device[3]))) return false;
    return !string.IsNullOrWhiteSpace(name) && name != "." && name != ".."
        && !name.EndsWith(".") && !name.EndsWith(" ")
        && !name.Any(c => char.IsControl(c) || "<>:\"/\\|?*".IndexOf(c) >= 0)
        && !Path.IsPathRooted(name);
  }
}
}
