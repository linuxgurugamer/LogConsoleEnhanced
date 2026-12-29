// This software is distributed under Public Domain license.
using System;
using System.Collections.Generic;
using System.Linq;

namespace KSPDev.LogConsoleEnhanced {

/// <summary>Pure helpers shared by the log renderer and regression tests.</summary>
static class LogPresentation {
  internal struct MatchSpan {
    public readonly int start;
    public readonly int length;
    public MatchSpan(int start, int length) {
      this.start = start;
      this.length = length;
    }
  }

  // The single compact toolbar uses the space remaining beside Advanced Export.
  internal static float SingleRowTabWidth(float availableWidth) {
    return Math.Max(1f, availableWidth);
  }

  // Preserve finite saved positions verbatim (including negative and off-screen values).
  // A missing or invalid saved size is the first-open/reset case.
  internal static void RestoreAxis(float position, float size, float screen,
                                   out float restoredPosition, out float restoredSize) {
    screen = Math.Max(1f, screen);
    if (float.IsNaN(size) || float.IsInfinity(size) || size <= 0) {
      restoredPosition = screen / 4f;
      restoredSize = screen / 2f;
      return;
    }
    restoredPosition = float.IsNaN(position) || float.IsInfinity(position)
        ? screen / 4f : position;
    restoredSize = size;
  }

  // The starting size and full pointer displacement are used on every drag,
  // preventing accumulated deltas and feedback from the moving grip.
  internal static float ResizeAxis(float initialSize, float delta, float minimum, float screen) {
    var lower = Math.Min(minimum, Math.Max(1f, screen / 2f));
    return Math.Max(lower, initialSize + delta);
  }

  // The splitter reallocates height between the two panes. The bottom-right
  // window resize grip still changes only the preview; the footer is fixed.
  internal const float ExportHeaderHeight = 24f;
  internal const float ExportPanelGap = 6f;
  internal const float ExportSplitterHeight = 12f;
  internal const float ExportFooterHeight = 42f;
  internal const float ExportMinPreviewHeight = 80f;
  internal const float ExportMinOptionsHeight = 80f;

  internal static float ExportMinimumHeight(float optionsHeight) {
    return ExportHeaderHeight + optionsHeight + ExportSplitterHeight + ExportPanelGap
        + ExportMinPreviewHeight + ExportFooterHeight;
  }

  internal static float ExportInitialOptionsHeight(float initialHeight) {
    return Math.Max(ExportMinOptionsHeight, Math.Min(405f,
        initialHeight - ExportMinimumHeight(0f) - 20f));
  }

  internal static float ExportPreviewHeight(float height, float optionsHeight) {
    return Math.Max(ExportMinPreviewHeight, height - ExportMinimumHeight(optionsHeight)
        + ExportMinPreviewHeight);
  }

  // Use the pointer displacement from the original press, not cumulative
  // changes, and leave room for both scroll panes plus the fixed footer.
  internal static float ResizeExportOptionsHeight(float initialOptionsHeight, float delta, float windowHeight) {
    float maximum = Math.Max(ExportMinOptionsHeight, windowHeight - ExportMinimumHeight(0f));
    return Math.Max(ExportMinOptionsHeight, Math.Min(maximum, initialOptionsHeight + delta));
  }

  internal static float ResizeExportHeight(float initialHeight, float delta, float optionsHeight) {
    return Math.Max(ExportMinimumHeight(optionsHeight), initialHeight + delta);
  }

  internal static string NormalizeLineEndings(string text) {
    return (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
  }

  internal static string SingleLine(string text) {
    return NormalizeLineEndings(text).Replace("\n", " ⏎ ");
  }

  /// <summary>Ordinal case-insensitive, non-overlapping matches; original text is untouched.</summary>
  internal static IEnumerable<MatchSpan> FindMatches(string text, string filter) {
    if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(filter)) {
      yield break;
    }
    var offset = 0;
    while (offset <= text.Length - filter.Length) {
      var found = text.IndexOf(filter, offset, StringComparison.OrdinalIgnoreCase);
      if (found < 0) {
        yield break;
      }
      yield return new MatchSpan(found, filter.Length);
      offset = found + filter.Length;
    }
  }

  internal static IEnumerable<MatchSpan> FindAllMatches(string text, IEnumerable<string> terms) {
    int start = -1, end = -1;
    foreach (var span in terms.SelectMany(term => FindMatches(text, term)).OrderBy(x => x.start)) {
      if (start >= 0 && span.start > end) {
        yield return new MatchSpan(start, end - start);
        start = -1;
      }
      if (start < 0) { start = span.start; end = span.start + span.length; }
      else end = Math.Max(end, span.start + span.length);
    }
    if (start >= 0) yield return new MatchSpan(start, end - start);
  }

  internal static bool Contains(string text, string filter) {
    return !string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(filter)
        && text.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
  }

  internal static string Context(LogInterceptor.Log log, string title, string filter,
                                 bool stackSearch, bool assemblySearch) {
    if (string.IsNullOrEmpty(filter) || Contains(title, filter)) {
      return "";
    }
    if (stackSearch && Contains(log.stackTrace, filter)) {
      foreach (var line in NormalizeLineEndings(log.stackTrace).Split('\n')) {
        if (Contains(line, filter)) {
          return " [stack: " + line.Trim() + "]";
        }
      }
    }
    if (assemblySearch && log.quickFilterAssemblyNames != null) {
      foreach (var name in log.quickFilterAssemblyNames) {
        if (Contains(name, filter)) {
          return " [assembly: " + name + "]";
        }
      }
    }
    return "";
  }
}
} // namespace KSPDev.LogConsoleEnhanced
