// Notes2Log integration: note model and serialization helpers.
using System;
using System.Collections.Generic;
using System.Text;

namespace KSPDev.LogConsoleEnhanced {

sealed class NotesLibrary {
  internal sealed class Note {
    internal readonly string Title;
    internal readonly string Body;
    internal readonly DateTime? SavedAtUtc;

    internal Note(string title, string body, DateTime? savedAtUtc = null) {
      Title = title ?? "";
      Body = body ?? ""; SavedAtUtc = savedAtUtc;
    }
  }

  internal static bool IsValid(string title, string body) {
    return !string.IsNullOrWhiteSpace(title) || !string.IsNullOrWhiteSpace(body);
  }

  // ConfigNode values are line-based; encode exact text (including newlines and markup).
  internal static string Encode(string value) {
    return "b64:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? ""));
  }

  internal static string Decode(string value) {
    if (value == null || !value.StartsWith("b64:", StringComparison.Ordinal)) {
      throw new FormatException("Invalid encoded note.");
    }
    return Encoding.UTF8.GetString(Convert.FromBase64String(value.Substring(4)));
  }

  internal static List<Note> SaveCopy(IEnumerable<Note> notes, int selected, Note draft,
                                      bool saveAsNew, out int savedIndex) {
    var result = new List<Note>(notes);
    if (draft == null || !IsValid(draft.Title, draft.Body)) {
      throw new ArgumentException("Enter a note title or body.");
    }
    if (!saveAsNew && selected >= 0 && selected < result.Count) {
      result[selected] = draft;
      savedIndex = selected;
    } else {
      savedIndex = result.Count;
      result.Add(draft);
    }
    return result;
  }

  internal static List<Note> DeleteCopy(IEnumerable<Note> notes, int selected) {
    var result = new List<Note>(notes);
    if (selected < 0 || selected >= result.Count) {
      throw new ArgumentOutOfRangeException("selected");
    }
    result.RemoveAt(selected);
    return result;
  }
}

} // namespace KSPDev.LogConsoleEnhanced
