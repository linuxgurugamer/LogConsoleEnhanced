// This software is distributed under Public Domain license.
using System;
using System.Globalization;
using System.IO;
using System.Linq;

namespace KSPDev.LogConsoleEnhanced {

/// <summary>Validation shared by the settings editor and dependency-free regression tests.</summary>
static class SettingsValidation {
  internal static bool TryInteger(string text, int minimum, out int value) {
    return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
        && value >= minimum;
  }

  internal static bool TryAge(string text, out float value) {
    return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
        && !float.IsNaN(value) && !float.IsInfinity(value)
        && (value == -1 || (value >= 0 && value <= 876000));
  }

  internal static bool TryColor(string text, out float[] values) {
    values = new float[4];
    var parts = (text ?? "").Split(',');
    if (parts.Length != 4) {
      return false;
    }
    for (var i = 0; i < 4; ++i) {
      if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i])
          || float.IsNaN(values[i]) || float.IsInfinity(values[i])
          || values[i] < 0 || values[i] > 1) {
        return false;
      }
    }
    return true;
  }

  internal static string[] ParseRules(string text) {
    return LogPresentation.NormalizeLineEndings(text).Split('\n')
        .Select(x => x.Trim()).Where(x => x.Length > 0).Distinct(StringComparer.Ordinal).ToArray();
  }

  static bool ValidFilenameComponent(string value) {
    return !string.IsNullOrWhiteSpace(value)
        && value != "." && value != ".."
        && value.IndexOfAny(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' }) < 0
        && !value.Any(char.IsControl);
  }

  internal static string ValidateDiskNames(string directory, string prefix, string format) {
    if (string.IsNullOrWhiteSpace(directory) || directory.IndexOfAny(Path.GetInvalidPathChars()) >= 0
        || directory.Any(char.IsControl) || directory.IndexOfAny(new[] { '<', '>', '"', '|', '*', '?' }) >= 0) {
      return "Enter a valid log directory (relative to KSP or absolute).";
    }
    if (!ValidFilenameComponent(prefix)) {
      return "The log filename prefix must be a non-empty filename component.";
    }
    try {
      if (string.IsNullOrWhiteSpace(format) || !ValidFilenameComponent(DateTime.Now.ToString(format))) {
        return "The timestamp format must produce a valid filename component.";
      }
    } catch (FormatException) {
      return "Invalid timestamp format.";
    }
    return "";
  }
}

} // namespace KSPDev.LogConsoleEnhanced
