// Integrated Notes2Log panel, based on the user's supplied Notes2Log.cs.
using System;
using System.Collections.Generic;
using KSPDev.ConfigUtils;
using KSPDev.GUIUtils;
using UnityEngine;

namespace KSPDev.LogConsoleEnhanced {

sealed partial class ConsoleUI {
  // Keep indices stable: console, exceptions, notes, then the diagnostic views.
  static readonly string[] consoleTabs = {
    "Log Console", "Exception Detector", "Notes2Log", "Input Locks",
    "Flight Info", "Version Info", "Delta V Info"
  };
  int consoleTab;
  List<NotesLibrary.Note> notes = new List<NotesLibrary.Note>();
  int selectedNote = -1;
  string noteTitle = "", noteBody = "", notesStatus = "";
  bool notesLoaded;
  Vector2 notesListScroll, noteBodyScroll;

  GUIStyle compactTabStyle, compactTabSourceStyle;

  // All seven tabs share a single compact row. Wrap long labels on narrow windows.
  int DrawCompactTabs(int selected, string[] labels, float availableWidth) {
    var source = GUI.skin.button;
    if (compactTabStyle == null || compactTabSourceStyle != source) {
      compactTabSourceStyle = source;
      compactTabStyle = new GUIStyle(source) {
        name = "LogConsoleEnhancedCompactTab",
        wordWrap = true,
        fixedWidth = 0f,
        fixedHeight = 0f
      };
    }
    float width = LogPresentation.SingleRowTabWidth(availableWidth);
    float cellWidth = Mathf.Max(1f, width / labels.Length
        - compactTabStyle.margin.left - compactTabStyle.margin.right);
    float height = source.fixedHeight;
    foreach (string label in labels) {
      height = Mathf.Max(height, compactTabStyle.CalcHeight(new GUIContent(label), cellWidth));
    }
    return GUILayout.Toolbar(selected, labels, compactTabStyle,
        GUILayout.Width(width), GUILayout.Height(Mathf.Ceil(height)));
  }

  void GUIConsoleTabs() {
    int tab;
    float areaWidth = Mathf.Max(1f, windowRect.width - 16f);
    float exportWidth = GUI.skin.button.CalcSize(new GUIContent("Advanced Export...")).x;
    using (new GUILayout.HorizontalScope()) {
      tab = DrawCompactTabs(consoleTab, consoleTabs, areaWidth - exportWidth - 12f);
      GUILayout.FlexibleSpace();
      if (GUILayout.Button("Advanced Export...", MinSizeLayout))
        guiActions.Add(GuiActionOpenExportWindow);
    }
    if (tab != consoleTab) {
      guiActions.Add(() => {
        GuiActionAcceptQuickFilter();
        GUI.FocusControl(null);
        confirmDiskCleanup = false;
        consoleTab = tab;
        InvalidateDiagnosticTabs();
        if (tab == 2 && !notesLoaded) {
          LoadNotes();
        }
      });
    }
  }

  void LoadNotes() {
    try {
      bool legacy;
      notes = NotesStorage.Load(out legacy);
      notesLoaded = true;
      notesStatus = legacy
          ? "Notes loaded from the original Notes2Log file. Saving copies them to LogConsoleEnhanced."
          : "";
    } catch (Exception ex) {
      notesLoaded = false;
      notesStatus = "Could not load notes: " + ex.Message;
    }
  }

  void SetNote(int index) {
    selectedNote = index;
    noteTitle = index >= 0 ? notes[index].Title : "";
    noteBody = index >= 0 ? notes[index].Body : "";
    noteBodyScroll = Vector2.zero;
  }

  void SaveNote(bool saveAsNew) {
    try {
      int index;
      var draft = new NotesLibrary.Note(noteTitle, noteBody, DateTime.UtcNow);
      var updated = NotesLibrary.SaveCopy(notes, selectedNote, draft, saveAsNew, out index);
      NotesStorage.Save(updated);
      notes = updated;
      SetNote(index);
      notesStatus = "Note saved.";
    } catch (Exception ex) {
      notesStatus = "Could not save note: " + ex.Message;
    }
  }

  void DeleteNote() {
    try {
      var updated = NotesLibrary.DeleteCopy(notes, selectedNote);
      NotesStorage.Save(updated);
      notes = updated;
      SetNote(-1);
      notesStatus = "Note deleted.";
    } catch (Exception ex) {
      notesStatus = "Could not delete note: " + ex.Message;
    }
  }

  void WriteNoteToLog() {
    if (!NotesLibrary.IsValid(noteTitle, noteBody)) {
      return;
    }
    // Preserve the original Notes2Log marker and separators.
    Debug.Log("Notes2Log: =====================================================================");
    if (noteTitle.Length > 0) {
      Debug.Log("Notes2Log: " + noteTitle);
    }
    if (noteBody.Length > 0) {
      Debug.Log("Notes2Log: " + noteBody);
    }
    Debug.Log("Notes2Log: =====================================================================");
    notesStatus = "Written to the KSP log. Enable INFO in Log Console to view it.";
  }

  void GUINotesTab() {
    using (new GUILayout.HorizontalScope(GUILayout.ExpandHeight(true))) {
      using (new GUILayout.VerticalScope(GUILayout.Width(Math.Min(180, Math.Max(100, windowRect.width / 3))))) {
        GUILayout.Label("Saved notes:", GUILayout.Width(120));
        notesListScroll = GUILayout.BeginScrollView(notesListScroll, GUILayout.ExpandHeight(true));
        try {
          for (var i = 0; i < notes.Count; i++) {
            var index = i;
            var title = LogPresentation.SingleLine(notes[i].Title);
            if (title.Length == 0) {
              title = "(Untitled)";
            }
            if (title.Length > 24) {
              title = title.Substring(0, 24) + "…";
            }
            if (GUILayout.Button((i == selectedNote ? "> " : "") + title)) {
              guiActions.Add(() => SetNote(index));
            }
          }
        } finally {
          GUILayout.EndScrollView();
        }
        if (GUILayout.Button("New / Clear")) {
          guiActions.Add(() => SetNote(-1));
        }
      }
      using (new GUILayout.VerticalScope(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true))) {
        using (new GUILayout.HorizontalScope()) {
          GUILayout.Label("Title: ", GUILayout.ExpandWidth(false));
          var titleStyle = new GUIStyle(GUI.skin.textField) { alignment = TextAnchor.MiddleLeft };
          noteTitle = GUILayout.TextField(noteTitle, titleStyle, GUILayout.ExpandWidth(true));
        }
        GUILayout.Label("Note:", GUILayout.Width(90));
        noteBodyScroll = GUILayout.BeginScrollView(noteBodyScroll, GUILayout.ExpandHeight(true));
        try {
          noteBody = GUILayout.TextArea(noteBody, GUILayout.ExpandHeight(true), GUILayout.ExpandWidth(true));
        } finally {
          GUILayout.EndScrollView();
        }
        // Two rows keep controls usable at the default half-screen width.
        using (new GUILayout.HorizontalScope()) {
          using (new GuiEnabledStateScope(NotesLibrary.IsValid(noteTitle, noteBody))) {
            if (GUILayout.Button("Write to log")) {
              guiActions.Add(WriteNoteToLog);
            }
          }
          using (new GuiEnabledStateScope(notesLoaded && NotesLibrary.IsValid(noteTitle, noteBody))) {
            if (GUILayout.Button("Save")) {
              guiActions.Add(() => SaveNote(false));
            }
          }
        }
        using (new GUILayout.HorizontalScope()) {
          using (new GuiEnabledStateScope(notesLoaded && NotesLibrary.IsValid(noteTitle, noteBody))) {
            if (GUILayout.Button("Save as new")) {
              guiActions.Add(() => SaveNote(true));
            }
          }
          using (new GuiEnabledStateScope(notesLoaded && selectedNote >= 0)) {
            if (GUILayout.Button("Delete")) {
              guiActions.Add(DeleteNote);
            }
          }
        }
        if (!notesLoaded && GUILayout.Button("Retry loading notes")) {
          guiActions.Add(LoadNotes);
        }
        if (notesStatus.Length != 0) {
          GUILayout.Label(notesStatus);
        }
      }
    }
  }
}

} // namespace KSPDev.LogConsoleEnhanced
