using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using UnityEngine;

namespace KSPDev.LogConsoleEnhanced {
sealed partial class ConsoleUI {
  sealed class ExportPreset {
    internal string Name;
    internal ExportSource Source;
    internal ExportFormat Format;
    internal ExportScope Scope;
    internal int Severity = 63, Recent = 100, NoteScope, IssueSort;
    internal ExportFields Fields = ExportFields.All;
    internal long Minimum = 1;
    internal string From = "", To = "";
    internal bool Annotations, Rate, Rules;
    internal bool Summary, Zip, Extra, Raw, Config, SystemInfo, Redact = true;
    internal bool MmLogs, MmCache, CurrentSave;
    internal ArchiveExportMode ArchiveMode = ArchiveExportMode.Raw;
    internal ConfigNode Encode(string tag) {
      var n = new ConfigNode(tag);
      n.AddValue("name", NotesLibrary.Encode(Name ?? ""));
      n.AddValue("source", (int)Source); n.AddValue("format", (int)Format);
      n.AddValue("scope", (int)Scope); n.AddValue("severity", Severity);
      n.AddValue("fieldsVersion", 2); n.AddValue("fields", (int)Fields); n.AddValue("recent", Recent);
      n.AddValue("noteScope", NoteScope); n.AddValue("issueSort", IssueSort);
      n.AddValue("minimum", Minimum); n.AddValue("from", NotesLibrary.Encode(From));
      n.AddValue("to", NotesLibrary.Encode(To)); n.AddValue("summary", Summary);
      n.AddValue("zip", Zip); n.AddValue("extra", Extra); n.AddValue("raw", Raw);
      n.AddValue("config", Config); n.AddValue("system", SystemInfo); n.AddValue("redact", Redact);
      n.AddValue("archiveMode", (int)ArchiveMode);
      n.AddValue("mmLogs", MmLogs); n.AddValue("mmCache", MmCache); n.AddValue("currentSave", CurrentSave);
      n.AddValue("annotations", Annotations); n.AddValue("rate", Rate); n.AddValue("rules", Rules);
      return n;
    }
    static int ReadInt(ConfigNode n, string key, int min, int max, int fallback) {
      int v; return int.TryParse(n.GetValue(key), out v) && v >= min && v <= max ? v : fallback;
    }
    static bool ReadBool(ConfigNode n, string key) { bool v; return bool.TryParse(n.GetValue(key), out v) && v; }
    internal static ExportPreset Decode(ConfigNode n) {
      long minimum;
      return new ExportPreset {
        Name = NotesLibrary.Decode(n.GetValue("name")), Source = (ExportSource)ReadInt(n,"source",0,2,0),
        Format = (ExportFormat)ReadInt(n,"format",0,6,0), Scope = (ExportScope)ReadInt(n,"scope",0,6,0),
        Severity = ReadInt(n,"severity",0,63,63), Fields = (ExportFields)(n.GetValue("fieldsVersion") == null && ReadInt(n,"fields",0,2047,2047) == 511 ? 2047 : ReadInt(n,"fields",0,2047,2047)),
        Recent = ReadInt(n,"recent",1,int.MaxValue,100), NoteScope = ReadInt(n,"noteScope",0,3,0),
        IssueSort = ReadInt(n,"issueSort",0,2,0), Minimum = long.TryParse(n.GetValue("minimum"),out minimum) && minimum > 0 ? minimum : 1,
        From = NotesLibrary.Decode(n.GetValue("from")), To = NotesLibrary.Decode(n.GetValue("to")),
        Annotations = ReadBool(n,"annotations"), Rate = ReadBool(n,"rate"), Rules = ReadBool(n,"rules"),
        Summary = ReadBool(n,"summary"), Zip = ReadBool(n,"zip"), Extra = ReadBool(n,"extra"),
        // Old presets retain the old behavior (raw only when report privacy is off).
        ArchiveMode = n.GetValue("archiveMode") == null ? ArchiveExportMode.Raw
            : (ArchiveExportMode)ReadInt(n,"archiveMode",0,2,0),
        MmLogs = n.GetValue("mmLogs") == null ? ReadBool(n,"raw") : ReadBool(n,"mmLogs"),
        MmCache = n.GetValue("mmCache") == null ? ReadBool(n,"config") : ReadBool(n,"mmCache"),
        CurrentSave = ReadBool(n,"currentSave"),
        Raw = ReadBool(n,"raw"), Config = ReadBool(n,"config"), SystemInfo = ReadBool(n,"system"), Redact = n.GetValue("redact") == null || ReadBool(n,"redact")
      };
    }
  }
  readonly List<ExportPreset> exportPresets = new List<ExportPreset>();
  static readonly ExportPreset[] builtInExportPresets = {
    new ExportPreset { Name="Quick Debug" },
    new ExportPreset { Name="Bug Report", Source=ExportSource.Exceptions, Severity=28 },
    new ExportPreset { Name="Developer Analysis", Scope=ExportScope.All, Format=ExportFormat.Csv },
    new ExportPreset { Name="GitHub Issue", Source=ExportSource.Exceptions, Format=ExportFormat.Markdown, Summary=true, Zip=true, Extra=true },
    new ExportPreset { Name="Full Diagnostics", Scope=ExportScope.All, Zip=true, Extra=true, SystemInfo=true }
  };
  bool exportPresetsLoaded, exportPresetPanel, exportPresetDeleteConfirm;
  int exportPresetIndex;
  string exportPresetName="", exportPresetStatus="";
  ExportPreset lastExportPreset;
  static string ExportPresetPath { get { return Path.Combine(KSPUtil.ApplicationRootPath,"GameData/LogConsoleEnhanced/PluginData/export-presets.cfg"); } }
  ExportPreset CaptureExportPreset(string name) {
    BuildExportRequest();
    int recent; long minimum;
    if (!int.TryParse(exportRecent,out recent) || recent < 1) recent=100;
    if (!long.TryParse(exportMinimumCount,out minimum) || minimum < 1) {
      if (exportSource == ExportSource.Exceptions) throw new ArgumentException("Enter a positive minimum occurrence count.");
      minimum=1;
    }
    return new ExportPreset { Name=name, Source=exportSource, Format=exportFormat, Scope=exportScope,
      Severity=exportSeverityMask, Fields=exportFields, Recent=recent, From=exportFrom, To=exportTo,
      NoteScope=exportNoteScope, IssueSort=exportIssueSort, Minimum=minimum, Summary=exportIssueSummary,
      Annotations=exportAnnotations, Rate=exportRate, Rules=exportRules,
      Zip=exportZip, Extra=exportExtraSources, Raw=exportRawLogs, Config=exportConfig, SystemInfo=exportSystem, Redact=exportRedact, ArchiveMode=exportArchiveMode,
      MmLogs=exportMmLogs, MmCache=exportMmCache, CurrentSave=exportCurrentSave };
  }
  void ApplyExportPreset(ExportPreset p) {
    exportSource=p.Source; exportFormat=p.Format; exportScope=p.Scope; exportSeverityMask=p.Severity;
    exportFields=p.Fields; exportRecent=p.Recent.ToString(CultureInfo.InvariantCulture);
    if (!string.IsNullOrEmpty(p.From)) exportFrom=p.From;
    if (!string.IsNullOrEmpty(p.To)) exportTo=p.To;
    exportNoteScope=p.NoteScope; exportIssueSort=p.IssueSort; exportMinimumCount=p.Minimum.ToString(CultureInfo.InvariantCulture);
    exportAnnotations=p.Annotations; exportRate=p.Rate; exportRules=p.Rules;
    exportIssueSummary=p.Summary; exportExtraSources=p.Extra; exportRawLogs=p.Raw;
    exportConfig=p.Config; exportSystem=p.SystemInfo;
    exportMmLogs=p.MmLogs; exportMmCache=p.MmCache; exportCurrentSave=p.CurrentSave;
    exportArchiveMode=p.ArchiveMode;
    SetExportArchiveOptions(p.Zip, p.Redact);
    exportRefreshPending=true; exportScroll=Vector2.zero;
  }
  void LoadExportPresets() {
    if (exportPresetsLoaded) return;
    try {
      if (File.Exists(ExportPresetPath)) {
        var file=ConfigNode.Load(ExportPresetPath);
        if (file==null) throw new IOException("Could not read export presets.");
        var root=file.GetNode("EXPORT_PRESETS");
        if (root==null) throw new IOException("Missing export presets node.");
        var loaded=new List<ExportPreset>();
        foreach (var node in root.GetNodes("PRESET")) {
          var p=ExportPreset.Decode(node);
          if (!string.IsNullOrWhiteSpace(p.Name) && !builtInExportPresets.Concat(loaded).Any(x=>string.Equals(x.Name,p.Name,StringComparison.OrdinalIgnoreCase))) loaded.Add(p);
        }
        bool openFolder;
        openExportFolderAfterExport = bool.TryParse(root.GetValue("openExportFolderAfterExport"), out openFolder) && openFolder;
        DateTime stamp;
        if (DateTime.TryParseExact(root.GetValue("lastConsoleExportUtc"), "o", CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind, out stamp)) lastConsoleExportUtc = stamp.ToUniversalTime();
        var last=root.GetNode("LAST");
        lastExportPreset=last==null ? null : ExportPreset.Decode(last);
        exportPresets.AddRange(loaded);
      }
      exportPresetsLoaded=true;
    } catch(Exception ex) { exportPresetStatus="Preset load failed: "+ex.Message; }
  }
  void SaveExportPresets() {
    if (!exportPresetsLoaded) throw new IOException("Preset file was not loaded; refusing to overwrite it.");
    var root=new ConfigNode("EXPORT_PRESETS");
    root.AddValue("openExportFolderAfterExport", openExportFolderAfterExport);
    if (lastConsoleExportUtc.HasValue) root.AddValue("lastConsoleExportUtc", lastConsoleExportUtc.Value.ToString("o", CultureInfo.InvariantCulture));
    foreach(var p in exportPresets) root.AddNode(p.Encode("PRESET"));
    if(lastExportPreset!=null) root.AddNode(lastExportPreset.Encode("LAST"));
    var file=new ConfigNode(); file.AddNode(root);
    var path=ExportPresetPath; Directory.CreateDirectory(Path.GetDirectoryName(path));
    var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
    try { file.Save(temp); if(File.Exists(path)) File.Replace(temp,path,null); else File.Move(temp,path); }
    finally { if(File.Exists(temp)) File.Delete(temp); }
  }
  void RememberExportPreset() {
    try { lastExportPreset=CaptureExportPreset(""); SaveExportPresets(); }
    catch(Exception ex) { exportPresetStatus="Export succeeded, but settings could not be saved: "+ex.Message; exportStatus += " | "+exportPresetStatus; }
  }
  void ChangeExportPresets(string action) {
    var backup=exportPresets.ToArray(); int oldIndex=exportPresetIndex;
    try {
      int i=exportPresetIndex-builtInExportPresets.Length;
      var name=exportPresetName.Trim();
      if(action=="Delete") { if(i<0 || i>=exportPresets.Count) return; exportPresets.RemoveAt(i); exportPresetIndex=0; }
      else {
        if(action=="Update" && i>=0 && i<exportPresets.Count) name=exportPresets[i].Name;
        if(name.Length==0 || name.Length>80) throw new ArgumentException("Enter a preset name (1–80 characters).");
        bool replace=action=="Rename" || action=="Update";
        if(replace && (i<0 || i>=exportPresets.Count)) return;
        if(builtInExportPresets.Any(p=>string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase)) || exportPresets.Where((p,j)=>!replace || j!=i).Any(p=>string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase))) throw new ArgumentException("Preset name already exists.");
        ExportPreset pnew;
        if(action=="Rename" || action=="Duplicate") {
          var selected=builtInExportPresets.Concat(exportPresets).ElementAt(exportPresetIndex);
          pnew=ExportPreset.Decode(selected.Encode("PRESET")); pnew.Name=name;
        } else pnew=CaptureExportPreset(name);
        if(replace) exportPresets[i]=pnew; else { exportPresets.Add(pnew); exportPresetIndex=builtInExportPresets.Length+exportPresets.Count-1; }
      }
      SaveExportPresets(); exportPresetStatus="Preset "+action.ToLowerInvariant()+" completed.";
    } catch(Exception ex) { exportPresets.Clear(); exportPresets.AddRange(backup); exportPresetIndex=oldIndex; exportPresetStatus=ex.Message; }
    exportPresetDeleteConfirm=false;
  }
  void DrawExportPresets() {
    exportPresetPanel=GUILayout.Toggle(exportPresetPanel,"Export presets");
    if(!exportPresetPanel) return;
    var all=builtInExportPresets.Concat(exportPresets).ToArray();
    int selected=GUILayout.SelectionGrid(exportPresetIndex,all.Select(p=>p.Name).ToArray(),2);
    if(selected!=exportPresetIndex) guiActions.Add(()=>{exportPresetIndex=selected; exportPresetName=all[selected].Name; exportPresetDeleteConfirm=false;});
    using(new GUILayout.HorizontalScope()) {
      if(GUILayout.Button("Apply")) guiActions.Add(()=>ApplyExportPreset(all[exportPresetIndex]));
      if(GUILayout.Button("Last used") && lastExportPreset!=null) guiActions.Add(()=>ApplyExportPreset(lastExportPreset));
    }
    exportPresetName=GUILayout.TextField(exportPresetName);
    using(new GUILayout.HorizontalScope()) {
      foreach(var action in new[]{"Save new","Duplicate","Rename","Update","Delete"}) {
        bool enabled=GUI.enabled;
        GUI.enabled=enabled && exportPresetsLoaded && (action=="Save new" || action=="Duplicate" || exportPresetIndex>=builtInExportPresets.Length);
        if(GUILayout.Button(action)) {
          if(action=="Delete") guiActions.Add(()=>exportPresetDeleteConfirm=true);
          else guiActions.Add(()=>ChangeExportPresets(action));
        }
        GUI.enabled=enabled;
      }
    }
    if(exportPresetDeleteConfirm) using(new GUILayout.HorizontalScope()) {
      GUILayout.Label("Delete selected preset?");
      if(GUILayout.Button("Confirm")) guiActions.Add(()=>ChangeExportPresets("Delete"));
      if(GUILayout.Button("Cancel")) guiActions.Add(()=>exportPresetDeleteConfirm=false);
    }
    if(exportPresetStatus.Length>0) GUILayout.Label(exportPresetStatus);
  }
}
}
