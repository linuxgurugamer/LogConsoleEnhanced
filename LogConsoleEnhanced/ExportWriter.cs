using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace KSPDev.LogConsoleEnhanced {

// Independent of Unity: writes only the detached snapshot and selected fields.
static class ExportWriter {
  sealed class Column {
    internal readonly string Name;
    internal readonly ExportFields Flag;
    internal readonly Func<ExportRecord, object> Value;
    internal Column(string name, ExportFields flag, Func<ExportRecord, object> value) {
      Name = name; Flag = flag; Value = value;
    }
  }
  static string Time(DateTime? value) {
    return value.HasValue ? value.Value.ToString("o", CultureInfo.InvariantCulture) : null;
  }
  static readonly Column[] Columns = {
    new Column("severity", ExportFields.Severity, r => r.Severity.HasValue ? r.Severity.Value.ToString().ToUpperInvariant() : null),
    new Column("firstOccurrence", ExportFields.Times, r => Time(r.FirstOccurrence)),
    new Column("lastOccurrence", ExportFields.Times, r => Time(r.LastOccurrence)),
    new Column("origin", ExportFields.Origin, r => r.Origin),
    new Column("title", ExportFields.Title, r => r.Title),
    new Column("message", ExportFields.Message, r => r.Message),
    new Column("stackTrace", ExportFields.Stack, r => r.StackTrace),
    new Column("count", ExportFields.Count, r => r.Count),
    new Column("recordId", ExportFields.Id, r => r.RecordId),
    new Column("isDraft", ExportFields.Draft, r => (r.Source == ExportSource.Notes || r.Kind == "note") ? (object)r.IsDraft : null),
    new Column("assemblies", ExportFields.Assemblies, r => r.Assemblies),
    new Column("kind", ExportFields.Kind, r => r.Kind)
  };
  internal static bool Supports(ExportFormat format) {
    return format == ExportFormat.Log || format == ExportFormat.Text || format == ExportFormat.Csv
        || format == ExportFormat.Tsv || format == ExportFormat.Json
        || format == ExportFormat.Html || format == ExportFormat.Markdown;
  }
  static void Validate(ExportSnapshot snapshot, ExportRequest request) {
    if (snapshot == null || request == null) throw new ArgumentNullException();
    if (snapshot.Source != request.Source) throw new ArgumentException("Source mismatch.");
    if (!Supports(request.Format)) throw new NotSupportedException("This format is not implemented yet.");
    if ((request.Fields & ExportFields.All) == 0) throw new ArgumentException("Select at least one field.");
  }
  internal static string Save(string directory, ExportSnapshot snapshot, ExportRequest request, CancellationToken token = default(CancellationToken), Action tick = null) {
    Validate(snapshot, request);
    token.ThrowIfCancellationRequested();
    Directory.CreateDirectory(directory);
    string path = Path.Combine(directory, request.FileName);
    // Write a temporary file in the destination directory; publish only on success.
    string temp = Path.Combine(directory, ".export-" + Guid.NewGuid().ToString("N") + ".tmp");
    bool created = false;
    try {
      using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
        created = true;
        using (var writer = new StreamWriter(stream, new UTF8Encoding(request.Format == ExportFormat.Csv || request.Format == ExportFormat.Tsv)))
          Write(writer, snapshot, request, token, tick);
      }
      token.ThrowIfCancellationRequested();
      File.Move(temp, path); // .NET Framework File.Move never overwrites.
      return path;
    } finally {
      if (created && File.Exists(temp)) File.Delete(temp);
    }
  }
  static string Text(object value) {
    if (value == null) return "";
    if (value is bool) return (bool)value ? "true" : "false";
    return Convert.ToString(value, CultureInfo.InvariantCulture);
  }
  static string Delimited(object value, char delimiter) {
    string s = Text(value);
    return s.IndexOfAny(new[] { delimiter, '"', '\r', '\n' }) >= 0
        ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
  }
  static void JsonString(TextWriter writer, string s) {
    writer.Write('"');
    foreach (char c in s) {
      if (c == '"' || c == '\\') { writer.Write('\\'); writer.Write(c); }
      else if (c < 32 || char.IsSurrogate(c)) writer.Write("\\u" + ((int)c).ToString("x4", CultureInfo.InvariantCulture));
      else writer.Write(c);
    }
    writer.Write('"');
  }
  static void JsonValue(TextWriter writer, object value) {
    if (value == null) writer.Write("null");
    else if (value is string) JsonString(writer, (string)value);
    else writer.Write(Text(value));
  }
  // Encode all record text, including markup and stack traces, as literal HTML.
  static string Html(object value) {
    return Text(value).Replace("&", "&amp;").Replace("<", "&lt;")
        .Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");
  }
  static void WriteHtml(TextWriter writer, ExportSnapshot snapshot, ExportRequest request, Column[] columns, Action step) {
    writer.WriteLine("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>LogConsoleEnhanced report</title>");
    writer.WriteLine("<style>body{font:15px system-ui,sans-serif;margin:2rem;color:#202124;background:#fff}article{border:1px solid #ccc;border-left:5px solid #777;padding:1rem;margin:1rem 0}article.error,article.exception,article.assert{border-left-color:#b42318}article.warning{border-left-color:#b77900}article.info{border-left-color:#2874a6}dt{font-weight:bold}dd{margin:0 0 .7rem}pre{white-space:pre-wrap;overflow-wrap:anywhere;margin:0;font:inherit}</style></head><body>");
    writer.WriteLine("<h1>LogConsoleEnhanced report</h1><p>Source: " + Html(snapshot.Source) + " | Records: " + snapshot.Records.Count.ToString(CultureInfo.InvariantCulture) + "</p>");
    foreach (var r in snapshot.Records) {
      step();
      string severity = (request.Fields & ExportFields.Severity) != 0 && r.Severity.HasValue
          ? r.Severity.Value.ToString().ToLowerInvariant() : "";
      writer.WriteLine("<article class=\"" + Html(severity) + "\"><dl>");
      foreach (var c in columns)
        writer.WriteLine("<dt>" + Html(c.Name) + "</dt><dd><pre>" + Html(c.Value(r)) + "</pre></dd>");
      writer.WriteLine("</dl></article>");
    }
    writer.WriteLine("</body></html>");
  }
  // Indented code blocks keep arbitrary log text literal, even embedded fences,
  // HTML, links, headings, and Markdown table delimiters.
  static void WriteMarkdown(TextWriter writer, ExportSnapshot snapshot, Column[] columns, Action step) {
    writer.WriteLine("# LogConsoleEnhanced report\n");
    writer.WriteLine("Source: " + snapshot.Source + " | Records: " + snapshot.Records.Count.ToString(CultureInfo.InvariantCulture) + "\n");
    int index = 0;
    foreach (var r in snapshot.Records) {
      step();
      writer.WriteLine("## Record " + (++index).ToString(CultureInfo.InvariantCulture) + "\n");
      foreach (var c in columns) {
        writer.WriteLine("**" + c.Name + "**\n");
        using (var reader = new StringReader(Text(c.Value(r)))) {
          string line;
          while ((line = reader.ReadLine()) != null) writer.WriteLine("    " + line);
        }
        writer.WriteLine();
      }
    }
  }
  internal static void Write(TextWriter writer, ExportSnapshot snapshot, ExportRequest request, CancellationToken token = default(CancellationToken), Action tick = null) {
    Validate(snapshot, request);
    Action step = () => { token.ThrowIfCancellationRequested(); if (tick != null) tick(); };
    token.ThrowIfCancellationRequested();
    var columns = Columns.Where(c => (request.Fields & c.Flag) != 0).ToArray();
    if (request.Format == ExportFormat.Html) {
      WriteHtml(writer, snapshot, request, columns, step);
    } else if (request.Format == ExportFormat.Markdown) {
      WriteMarkdown(writer, snapshot, columns, step);
    } else if (request.Format == ExportFormat.Csv || request.Format == ExportFormat.Tsv) {
      char delimiter = request.Format == ExportFormat.Csv ? ',' : '\t';
      writer.Write(string.Join(delimiter.ToString(), columns.Select(c => c.Name)) + "\r\n");
      foreach (var r in snapshot.Records) {
        step(); writer.Write(string.Join(delimiter.ToString(), columns.Select(c => Delimited(c.Value(r), delimiter))) + "\r\n");
      }
    } else if (request.Format == ExportFormat.Json) {
      writer.Write("[\n");
      bool first = true;
      foreach (var r in snapshot.Records) {
      step();
        if (!first) writer.Write(",\n");
        first = false;
        writer.Write("  {");
        for (int i = 0; i < columns.Length; i++) {
          if (i != 0) writer.Write(", ");
          JsonString(writer, columns[i].Name); writer.Write(": "); JsonValue(writer, columns[i].Value(r));
        }
        writer.Write('}');
      }
      writer.Write("\n]\n");
    } else if (request.Format == ExportFormat.Log) {
      foreach (var r in snapshot.Records) { step(); writer.WriteLine(ExportSelection.Preview(r, request.Fields)); }
    } else {
      foreach (var r in snapshot.Records) {
      step();
        foreach (var c in columns) writer.WriteLine(c.Name + ": " + Text(c.Value(r)));
        writer.WriteLine();
      }
    }
  }
}
}
