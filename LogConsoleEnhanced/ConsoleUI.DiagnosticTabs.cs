using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace KSPDev.LogConsoleEnhanced {
  sealed partial class ConsoleUI {
    Vector2 inputLocksScroll, flightInfoScroll, versionInfoScroll;
    string[] inputLockRows = new string[0];
    string lockMask = "", inputLockStatus = "";
    bool confirmClearInputLocks;
    string[] flightRows = new string[0], versionRows = new string[0];
    string gameVersion = "", versionInfoStatus = "";
    bool versionInfoRefresh = true;
    float nextFlightSample;
    double previousFlightUT, previousFlightReal;
    bool previousFlightSample, previousOnRails;
    float previousWarpRate;
    double physicsTimeRatio = double.NaN;
    Vessel previousFlightVessel;

    void InvalidateDiagnosticTabs() {
      confirmClearInputLocks = false;
      versionInfoRefresh = true;
      previousFlightSample = false;
      previousFlightVessel = null;
      nextFlightSample = 0;
      nextDeltaVSample = 0;
      previousDeltaVSource = null;
      previousDeltaVParts = null;
    }

    // Reuse a plain, wrapping style rather than interpreting mod or vessel names as rich text.
    GUIStyle diagnosticTextStyle;
    GUIStyle DiagnosticTextStyle {
      get {
        if (diagnosticTextStyle == null) diagnosticTextStyle = new GUIStyle(GUI.skin.label) {
          wordWrap = true, richText = false
        };
        return diagnosticTextStyle;
      }
    }

    void DiagnosticLabel(string text) {
      GUILayout.Label(text, DiagnosticTextStyle);
    }

    void GUIInputLocksTab() {
      if (Event.current.type == EventType.Layout) {
        try {
          inputLockRows = InputLockManager.lockStack.OrderBy(x => x.Key, StringComparer.Ordinal)
              .Select(x => x.Key + " — " + (ControlTypes)x.Value + " (0x" + x.Value.ToString("X") + ")").ToArray();
          lockMask = ((ControlTypes)InputLockManager.LockMask).ToString()
              + " (0x" + InputLockManager.LockMask.ToString("X") + ")";
        } catch (Exception ex) {
          inputLockRows = new string[0];
          lockMask = "Unavailable: " + ex.Message;
        }
      }
      DiagnosticLabel("Active locks: " + inputLockRows.Length + " | Combined mask: " + lockMask);
      using (new GUILayout.HorizontalScope()) {
        if (!confirmClearInputLocks) {
          if (GUILayout.Button("Clear input locks", MinSizeLayout))
            guiActions.Add(() => confirmClearInputLocks = true);
        } else {
          if (GUILayout.Button("Confirm clear all", MinSizeLayout))
            guiActions.Add(() => {
              try {
                InputLockManager.ClearControlLocks();
                inputLockStatus = "Locks cleared. KSP and mods may immediately acquire locks again.";
              } catch (Exception ex) {
                inputLockStatus = "Could not clear locks: " + ex.Message;
              }
              confirmClearInputLocks = false;
            });
          if (GUILayout.Button("Cancel", MinSizeLayout))
            guiActions.Add(() => confirmClearInputLocks = false);
        }
      }
      if (confirmClearInputLocks)
        DiagnosticLabel("Clearing locks affects stock and mod controls, including open dialogs.");
      if (inputLockStatus.Length > 0) DiagnosticLabel(inputLockStatus);
      inputLocksScroll = GUILayout.BeginScrollView(inputLocksScroll, GUILayout.ExpandHeight(true));
      try {
        if (inputLockRows.Length == 0) DiagnosticLabel("No active locks reported.");
        foreach (string row in inputLockRows) {
          using (new GUILayout.VerticalScope(GUI.skin.box)) DiagnosticLabel(row);
        }
      } finally { GUILayout.EndScrollView(); }
    }

    void GUIFlightInfoTab() {
      if (Event.current.type == EventType.Layout) RefreshFlightInfo();
      flightInfoScroll = GUILayout.BeginScrollView(flightInfoScroll, GUILayout.ExpandHeight(true));
      try {
        foreach (var row in flightRows) DiagnosticLabel(row);
      } finally { GUILayout.EndScrollView(); }
    }

    void RefreshFlightInfo() {
      var vessel = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null;
      if (vessel == null) {
        previousFlightSample = false;
        previousFlightVessel = null;
        flightRows = new[] { "Flight Info is available when an active vessel is loaded in flight." };
        return;
      }
      float now = Time.realtimeSinceStartup;
      if (vessel == previousFlightVessel && now < nextFlightSample) return;
      nextFlightSample = now + 0.5f;
      try {
        double ut = Planetarium.GetUniversalTime();
        bool rails = vessel.packed || (TimeWarp.WarpMode == TimeWarp.Modes.HIGH && TimeWarp.CurrentRate > 1f);
        float warpRate = TimeWarp.CurrentRate;
        physicsTimeRatio = previousFlightSample && vessel == previousFlightVessel
            && previousOnRails == rails && previousWarpRate == warpRate && now - previousFlightReal <= 3.0
            ? DiagnosticTabModel.PhysicsTimeRatio(ut - previousFlightUT, now - previousFlightReal, rails)
            : double.NaN;
        previousFlightUT = ut;
        previousFlightReal = now;
        previousFlightVessel = vessel;
        previousOnRails = rails;
        previousWarpRate = warpRate;
        previousFlightSample = true;
        var body = vessel.mainBody;
        string biome = "N/A";
        try {
          if (body != null && body.BiomeMap != null) {
            var name = ScienceUtil.GetExperimentBiome(body, vessel.latitude, vessel.longitude);
            if (!string.IsNullOrEmpty(name)) biome = name;
          }
        } catch (Exception) { /* Some mod bodies have no usable biome map. */ }
        var rows = new List<string> {
          "Location: " + DiagnosticTabModel.Value(vessel.latitude, "° lat", "0.00000") + ", "
              + DiagnosticTabModel.Value(vessel.longitude, "° lon", "0.00000")
              + (string.IsNullOrEmpty(vessel.landedAt) ? "" : " — " + vessel.landedAt),
          "Altitude (ASL): " + DiagnosticTabModel.Value(vessel.altitude, "m"),
          "Radar altitude: " + DiagnosticTabModel.Value(vessel.radarAltitude < 0 ? double.NaN : vessel.radarAltitude, "m"),
          "Biome: " + biome,
          "Time (UT): " + DiagnosticTabModel.Value(ut, "s", "0.0"),
          "Mission elapsed time: " + DiagnosticTabModel.Value(vessel.missionTime, "s", "0.0"),
          "Physics Time Ratio: " + (rails ? "N/A (on rails)" :
              DiagnosticTabModel.Value(physicsTimeRatio, "sim s / real s", "0.000")),
          "Warp rate: " + DiagnosticTabModel.Value(warpRate, "×"),
          "Active vessel: " + vessel.GetDisplayName(),
          "Reference body: " + (body == null ? "N/A" : body.bodyName),
          "Frame of Reference: " + (FlightGlobals.RefFrameIsRotating ? "Rotating" : "Inertial"),
          "Navball reference: " + FlightGlobals.speedDisplayMode
        };
        if (vessel.isEVA) {
          float slope = vessel.GroundLevelAngle;
          rows.Add("EVA — Current slope angle: " + DiagnosticTabModel.Value(slope < 0 ? double.NaN : slope, "°"));
        } else rows.Add("EVA — Current slope angle: N/A (not on EVA)");
        flightRows = rows.ToArray();
      } catch (Exception ex) {
        previousFlightSample = false;
        flightRows = new[] { "Flight information temporarily unavailable: " + ex.Message };
      }
    }

    void GUIVersionInfoTab() {
      if (Event.current.type == EventType.Layout && versionInfoRefresh) {
        versionInfoRefresh = false;
        RefreshVersionInfo();
      }
      using (new GUILayout.HorizontalScope()) {
        DiagnosticLabel("KSP version: " + gameVersion);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Refresh", MinSizeLayout)) guiActions.Add(() => versionInfoRefresh = true);
      }
      DiagnosticLabel("Loaded GameData DLLs: " + versionRows.Length);
      if (versionInfoStatus.Length > 0) DiagnosticLabel(versionInfoStatus);
      versionInfoScroll = GUILayout.BeginScrollView(versionInfoScroll, GUILayout.ExpandHeight(true));
      try {
        foreach (string row in versionRows) {
          using (new GUILayout.VerticalScope(GUI.skin.box)) DiagnosticLabel(row);
        }
      } finally { GUILayout.EndScrollView(); }
    }

    void RefreshVersionInfo() {
      gameVersion = "Unavailable";
      versionInfoStatus = "";
      var rows = new SortedDictionary<string, string>(StringComparer.Ordinal);
      int unavailable = 0;
      try {
        gameVersion = Versioning.GetVersionStringFull();
        // AssemblyLoader retains actual plugin paths even when the CLR loads DLLs from bytes.
        foreach (var loaded in AssemblyLoader.loadedAssemblies) {
          try {
            if (loaded == null || loaded.assembly == null) continue;
            AddVersionRow(rows, loaded.assembly, loaded.path);
          } catch (Exception) { unavailable++; }
        }
        // Also account for a DLL loaded directly by another mod rather than by AssemblyLoader.
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies()) {
          try { AddVersionRow(rows, assembly, assembly.Location); }
          catch (Exception) { /* Dynamic assemblies don't have physical DLLs. */ }
        }
        if (unavailable > 0) versionInfoStatus = unavailable + " loader entries could not be read.";
      } catch (Exception ex) {
        versionInfoStatus = "DLL inventory incomplete: " + ex.Message;
      }
      versionRows = rows.Values.ToArray();
    }

    static void AddVersionRow(IDictionary<string, string> rows, Assembly assembly, string path) {
      string relative = DiagnosticTabModel.GameDataRelativeDll(KSPUtil.ApplicationRootPath, path);
      if (relative == null) {
        try { relative = DiagnosticTabModel.GameDataRelativeDll(KSPUtil.ApplicationRootPath, assembly.Location); }
        catch (Exception) { return; }
      }
      if (relative == null) return;
      var name = assembly.GetName();
      string key = relative + "|" + name.FullName;
      rows[key] = name.Name + "  " + (name.Version == null ? "N/A" : name.Version.ToString()) + "\nGameData/" + relative;
    }
  }
}
