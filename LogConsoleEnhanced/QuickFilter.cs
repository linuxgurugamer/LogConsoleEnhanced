// Kerbal Development tools.
// This software is distributed under Public Domain license.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace KSPDev.LogConsoleEnhanced {

/// <summary>Case-insensitive text and optional metadata searches for the console quick filter.</summary>
static class QuickFilter {
  internal static string Normalize(string filter) {
    return (filter ?? "").Trim();
  }

  internal static string[] NormalizeTerms(IEnumerable<string> terms) {
    return terms.Select(Normalize).Where(x => x.Length > 0)
        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  }
  internal static string EncodeTerms(IEnumerable<string> terms) {
    return string.Join(";", NormalizeTerms(terms).Select(x =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(x))).ToArray());
  }
  internal static string[] DecodeTerms(string encoded) {
    var terms = new List<string>();
    foreach (var token in (encoded ?? "").Split(';')) {
      try { terms.Add(Encoding.UTF8.GetString(Convert.FromBase64String(token))); }
      catch (FormatException) { }
    }
    return NormalizeTerms(terms);
  }
  internal static bool MatchesAny(LogInterceptor.Log log, string[] terms,
                                  bool stack, bool assemblies) {
    return terms.Length == 0 || terms.Any(x => Matches(log, x, stack, assemblies));
  }

  /// <summary>Matches any enabled field against a normalized filter; an empty filter matches all.</summary>
  internal static bool Matches(LogInterceptor.Log log, string filter,
                               bool searchStackTrace, bool searchAssemblies) {
    if (string.IsNullOrEmpty(filter)) {
      return true;
    }
    if (ContainsIgnoreCase(log.source, filter) || ContainsIgnoreCase(log.message, filter)) {
      return true;
    }
    if (searchStackTrace && ContainsIgnoreCase(log.stackTrace, filter)) {
      return true;
    }
    if (searchAssemblies) {
      if (log.quickFilterAssemblyNames == null) {
        log.quickFilterAssemblyNames = GetAssemblyNames(log.stackFrames);
      }
      foreach (var name in log.quickFilterAssemblyNames) {
        if (ContainsIgnoreCase(name, filter)) {
          return true;
        }
      }
    }
    return false;
  }

  static bool ContainsIgnoreCase(string text, string filter) {
    return text != null && text.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
  }

  /// <summary>Returns the actual assembly names in the captured managed stack frames.</summary>
  /// <remarks>Unity exception traces may only contain text, with no managed frame metadata.</remarks>
  internal static string[] GetAssemblyNames(StackFrame[] frames) {
    if (frames == null || frames.Length == 0) {
      return new string[0];
    }
    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var frame in frames) {
      try {
        var method = frame != null ? frame.GetMethod() : null;
        if (method == null) {
          continue;
        }
        var name = method.Module.Assembly.GetName().Name;
        if (!string.IsNullOrEmpty(name)) {
          names.Add(name);
        }
      } catch (NotSupportedException) {
        // Some generated methods have no usable assembly metadata.
      } catch (InvalidOperationException) {
        // Ignore incomplete runtime metadata; the ordinary text filter remains usable.
      } catch (System.Security.SecurityException) {
        // Metadata may be inaccessible for a particular frame.
      }
    }
    var result = new string[names.Count];
    names.CopyTo(result);
    return result;
  }
}

} // namespace KSPDev.LogConsoleEnhanced
