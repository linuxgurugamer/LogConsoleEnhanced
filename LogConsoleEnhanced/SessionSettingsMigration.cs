using System;
using System.IO;

namespace KSPDev.LogConsoleEnhanced {
static class SessionSettingsMigration {
  // These paths are relative to GameData, as required by PersistentFieldsFileAttribute.
  internal const string SessionPath = "LogConsoleEnhanced/PluginData/session.cfg";
  internal const string LegacyPath = "KSPDev/LogConsoleEnhanced/Plugins/PluginData/session.cfg";
  internal static bool Migrate(string gameRoot) {
    string gameData = Path.Combine(gameRoot, "GameData");
    string target = Path.Combine(gameData, SessionPath);
    string legacy = Path.Combine(gameData, LegacyPath);
    if (File.Exists(target) || !File.Exists(legacy)) return false;
    Directory.CreateDirectory(Path.GetDirectoryName(target));
    string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
    try {
      File.Copy(legacy, temporary, false);
      try { File.Move(temporary, target); }
      catch (IOException) {
        // Another process may have created a new session; never overwrite it.
        if (File.Exists(target)) return false;
        throw;
      }
      return true;
    } finally {
      if (File.Exists(temporary)) File.Delete(temporary);
    }
  }
}
}
