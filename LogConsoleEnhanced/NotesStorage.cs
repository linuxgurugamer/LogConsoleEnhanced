// Adapted from the supplied Notes2Log FileIO.cs. Legacy notes are read, never modified.
using System;
using System.Collections.Generic;
using System.IO;

namespace KSPDev.LogConsoleEnhanced {

static class NotesStorage {
  internal static string FilePath {
    get {
      return Path.Combine(KSPUtil.ApplicationRootPath,
          "GameData/KSPDev/LogConsoleEnhanced/Plugins/PluginData/notes2log.cfg");
    }
  }

  static string LegacyPath {
    get {
      return Path.Combine(KSPUtil.ApplicationRootPath, "GameData/Notes2Log/PluginData/notes2log.cfg");
    }
  }

  internal static List<NotesLibrary.Note> Load(out bool legacy) {
    var result = new List<NotesLibrary.Note>();
    legacy = !File.Exists(FilePath) && File.Exists(LegacyPath);
    var path = legacy ? LegacyPath : FilePath;
    if (!File.Exists(path)) {
      return result;
    }
    var file = ConfigNode.Load(path);
    if (file == null) {
      throw new IOException("Could not read notes file.");
    }
    var notes = file.GetNode("Notes");
    if (notes == null) {
      throw new IOException("Notes node missing.");
    }
    foreach (var node in notes.GetNodes("NOTE")) {
      string title, body;
      if (node.HasValue("title64") || node.HasValue("note64")) {
        title = NotesLibrary.Decode(node.GetValue("title64"));
        body = NotesLibrary.Decode(node.GetValue("note64"));
      } else {
        title = node.GetValue("title") ?? "";
        body = node.GetValue("note") ?? "";
      }
      if (NotesLibrary.IsValid(title, body)) {
        result.Add(new NotesLibrary.Note(title, body));
      }
    }
    return result;
  }

  internal static void Save(IEnumerable<NotesLibrary.Note> notes) {
    var path = FilePath;
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    var file = new ConfigNode("LogNotesFile");
    var notesNode = new ConfigNode("Notes");
    foreach (var note in notes) {
      var node = new ConfigNode("NOTE");
      // Prefix even empty values so ConfigNode never drops them.
      node.AddValue("title64", NotesLibrary.Encode(note.Title));
      node.AddValue("note64", NotesLibrary.Encode(note.Body));
      notesNode.AddNode("NOTE", node);
    }
    file.AddNode(notesNode);
    var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
    try {
      file.Save(temp);
      if (!File.Exists(temp)) {
        throw new IOException("Notes were not written.");
      }
      if (File.Exists(path)) {
        File.Replace(temp, path, null);
      } else {
        File.Move(temp, path);
      }
    } finally {
      if (File.Exists(temp)) {
        File.Delete(temp);
      }
    }
  }
}

} // namespace KSPDev.LogConsoleEnhanced
