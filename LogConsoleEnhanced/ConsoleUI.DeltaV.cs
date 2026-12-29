using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace KSPDev.LogConsoleEnhanced {
  sealed partial class ConsoleUI {
    // All five switches deliberately start off and are independent of export/persistent settings.
    bool deltaShowParts, deltaShowVacuum, deltaShowAllStages, deltaShowEngineInfo, deltaVerboseLogging;
    Vector2 deltaVScroll;
    float nextDeltaVSample, nextDeltaVLog;
    VesselDeltaV previousDeltaVSource;
    IEnumerable<Part> previousDeltaVParts;
    DeltaVTabSnapshot deltaVSnapshot = new DeltaVTabSnapshot();

    void DeltaVToggle(bool value, string title, Action<bool> change) {
      bool next = GUILayout.Toggle(value, title);
      if (next != value) guiActions.Add(() => {
        change(next);
        nextDeltaVSample = 0;
      });
    }

    void GUIDeltaVInfoTab() {
      if (Event.current.type == EventType.Layout) RefreshDeltaVInfo();
      var snapshot = deltaVSnapshot;
      if (snapshot.Name.Length > 0) DiagnosticLabel(snapshot.Name);
      DiagnosticLabel("Stage groups: " + (snapshot.HasStockData
          ? snapshot.GroupCount.ToString() : "N/A")
          + " | Total Δv (vacuum): " + DiagnosticTabModel.Value(snapshot.TotalVacuum, "m/s")
          + " | Total burn time: " + DiagnosticTabModel.Value(snapshot.TotalBurnTime, "s"));
      using (new GUILayout.HorizontalScope()) {
        DeltaVToggle(deltaShowParts, "Show Parts", value => deltaShowParts = value);
        DeltaVToggle(deltaShowVacuum, "Show Vacuum", value => deltaShowVacuum = value);
        DeltaVToggle(deltaShowAllStages, "Show all Stages", value => deltaShowAllStages = value);
      }
      using (new GUILayout.HorizontalScope()) {
        DeltaVToggle(deltaShowEngineInfo, "Show Engine Info", value => deltaShowEngineInfo = value);
        DeltaVToggle(deltaVerboseLogging, "Verbose Logging", value => {
          deltaVerboseLogging = value;
          nextDeltaVLog = 0;
        });
        GUILayout.FlexibleSpace();
      }
      DiagnosticLabel(deltaShowVacuum ? "Stage estimates: vacuum" : "Stage estimates: sea level (ASL)");
      if (!deltaShowAllStages)
        DiagnosticLabel("Single group: current/next stage metrics; part list covers the entire vessel.");
      deltaVScroll = GUILayout.BeginScrollView(deltaVScroll, GUILayout.ExpandHeight(true));
      try {
        if (snapshot.Status.Length > 0) DiagnosticLabel(snapshot.Status);
        foreach (var stage in snapshot.Stages) {
          DrawDeltaVStage(stage);
          if (deltaShowEngineInfo) DrawDeltaVEngines(stage);
        }
      } finally { GUILayout.EndScrollView(); }
    }

    void DrawDeltaVStage(DeltaVTabSnapshot.StageRow stage) {
      using (new GUILayout.VerticalScope(GUI.skin.box)) {
        DiagnosticLabel("Stage # " + stage.Number + "  |  "
            + (stage.WholeVesselParts ? "Vessel parts: " : "Stage parts: ") + stage.PartCount
            + "  |  Parts decoupled: " + stage.Decoupled);
        DeltaVPair("Start mass", stage.StartMass, "t", "Dry mass", stage.DryMass, "t");
        DeltaVPair("Fuel mass", stage.FuelMass, "t", "End mass", stage.EndMass, "t");
        DeltaVPair("ISP", deltaShowVacuum ? stage.IspVac : stage.IspAsl, "s",
                   "Thrust", deltaShowVacuum ? stage.ThrustVac : stage.ThrustAsl, "kN");
        DeltaVPair("Delta V", deltaShowVacuum ? stage.DvVac : stage.DvAsl, "m/s",
                   "TWR", deltaShowVacuum ? stage.TwrVac : stage.TwrAsl, "");
        DiagnosticLabel("Burn time (stock): " + DiagnosticTabModel.Value(stage.BurnTime, "s"));
        if (deltaShowParts) {
          using (new GUILayout.VerticalScope(GUI.skin.box)) {
            DiagnosticLabel(stage.WholeVesselParts ? "Parts — entire vessel" : "Parts — stage group");
            if (stage.Parts.Length == 0) DiagnosticLabel("No parts reported.");
            foreach (var name in stage.Parts) DiagnosticLabel(name);
          }
        }
      }
    }

    void DeltaVPair(string left, double a, string unitA, string right, double b, string unitB) {
      using (new GUILayout.HorizontalScope()) {
        var width = Mathf.Max(1f, (windowRect.width - 65f) / 2f);
        GUILayout.Label(left + ": " + DiagnosticTabModel.Value(a, unitA), DiagnosticTextStyle, GUILayout.Width(width));
        DiagnosticLabel(right + ": " + DiagnosticTabModel.Value(b, unitB));
      }
    }

    void DrawDeltaVEngines(DeltaVTabSnapshot.StageRow stage) {
      using (new GUILayout.VerticalScope(GUI.skin.box)) {
        DiagnosticLabel("Engines — stage " + stage.Number);
        if (stage.Engines.Length == 0) DiagnosticLabel("No active engines in this stock stage group.");
        // All engine panels first, then all propellant panels. Keep engine attribution.
        foreach (var engine in stage.Engines) {
          using (new GUILayout.VerticalScope(GUI.skin.box)) {
            DiagnosticLabel("Engine: " + engine.Name);
            DiagnosticLabel("Engine type: " + engine.Type);
            DeltaVPair("Max thrust ASL (stock)", engine.ThrustAsl, "kN", "ISP ASL", engine.IspAsl, "s");
            DiagnosticLabel("Max burn time at full throttle: " + DiagnosticTabModel.Value(engine.MaxBurnTime, "s"));
          }
        }
        if (stage.Engines.Length > 0) {
          DiagnosticLabel("Propellants — stage " + stage.Number + " (available to each engine)");
          foreach (var engine in stage.Engines) {
            if (!engine.PropellantDataAvailable || engine.Propellants.Length == 0) {
              using (new GUILayout.VerticalScope(GUI.skin.box))
                DiagnosticLabel(engine.Name + ": no stage propellant data reported.");
              continue;
            }
            foreach (var propellant in engine.Propellants) {
              using (new GUILayout.VerticalScope(GUI.skin.box)) {
                DiagnosticLabel("Propellant: " + propellant.Name + " — " + engine.Name);
                DeltaVPair("Amount", propellant.Amount, "units", "Engine burns", propellant.UnitsPerSecond, "units/s");
              }
            }
          }
        }
      }
    }

    void RefreshDeltaVInfo() {
      VesselDeltaV stock = null;
      IEnumerable<Part> parts = null;
      int? currentStage = null;
      string name = "";
      try {
        if (HighLogic.LoadedSceneIsFlight) {
          var vessel = FlightGlobals.ActiveVessel;
          if (vessel != null) {
            stock = vessel.VesselDeltaV;
            parts = vessel.parts;
            currentStage = vessel.currentStage;
            name = vessel.GetDisplayName();
          }
        } else if (HighLogic.LoadedSceneIsEditor && EditorLogic.fetch != null && EditorLogic.fetch.ship != null) {
          var ship = EditorLogic.fetch.ship;
          stock = ship.vesselDeltaV;
          parts = ship.parts;
          name = ship.shipName;
        }
        float now = Time.realtimeSinceStartup;
        if (parts == null || !parts.Any()) {
          deltaVSnapshot = new DeltaVTabSnapshot { Status = "Load a vessel in flight or build a craft in the editor." };
          previousDeltaVSource = null;
          previousDeltaVParts = null;
          return;
        }
        if (stock == previousDeltaVSource && ReferenceEquals(parts, previousDeltaVParts) && now < nextDeltaVSample) return;
        nextDeltaVSample = now + 0.5f;
        previousDeltaVSource = stock;
        previousDeltaVParts = parts;
        deltaVSnapshot = DeltaVTabSnapshot.Capture(name, stock, parts, currentStage,
            deltaShowAllStages, deltaShowParts, deltaShowEngineInfo);
        if (deltaVerboseLogging && now >= nextDeltaVLog) {
          nextDeltaVLog = now + 5f;
          LogDeltaVSnapshot(deltaVSnapshot);
        }
      } catch (Exception ex) {
        deltaVSnapshot = new DeltaVTabSnapshot { Name = name, Status = "Delta-v information unavailable: " + ex.Message };
        nextDeltaVSample = Time.realtimeSinceStartup + 1f;
        // Do not spam log files for incompatible or transient stock calculations.
        if (deltaVerboseLogging && Time.realtimeSinceStartup >= nextDeltaVLog) {
          nextDeltaVLog = Time.realtimeSinceStartup + 5f;
          Debug.Log("[LogConsoleEnhanced] " + deltaVSnapshot.Status);
        }
      }
    }

    void LogDeltaVSnapshot(DeltaVTabSnapshot snapshot) {
      var text = new StringBuilder("[LogConsoleEnhanced] Delta V Info: ").Append(snapshot.Name)
          .Append(" | groups ").Append(snapshot.GroupCount)
          .Append(" | vacuum Δv ").Append(snapshot.TotalVacuum)
          .Append(" m/s | burn time ").Append(snapshot.TotalBurnTime).Append(" s");
      if (snapshot.Status.Length > 0) text.Append(" | ").Append(snapshot.Status);
      foreach (var s in snapshot.Stages) {
        text.AppendLine().Append("Stage ").Append(s.Number).Append(": parts ").Append(s.PartCount)
            .Append(", decoupled ").Append(s.Decoupled).Append(", start/dry/fuel/end mass ")
            .Append(s.StartMass).Append('/').Append(s.DryMass).Append('/').Append(s.FuelMass).Append('/').Append(s.EndMass)
            .Append(" t; ASL/vac ISP ").Append(s.IspAsl).Append('/').Append(s.IspVac)
            .Append(" s, thrust ").Append(s.ThrustAsl).Append('/').Append(s.ThrustVac)
            .Append(" kN, Δv ").Append(s.DvAsl).Append('/').Append(s.DvVac)
            .Append(" m/s, TWR ").Append(s.TwrAsl).Append('/').Append(s.TwrVac)
            .Append(", burn time ").Append(s.BurnTime).Append(" s");
        foreach (string part in s.Parts) text.AppendLine().Append("  Part: ").Append(part);
        foreach (var e in s.Engines) {
          text.AppendLine().Append("  Engine: ").Append(e.Name).Append(" (").Append(e.Type).Append(") ")
              .Append(e.ThrustAsl).Append(" kN ASL, ").Append(e.IspAsl).Append(" s ISP, ")
              .Append(e.MaxBurnTime).Append(" s max burn");
          foreach (var p in e.Propellants)
            text.AppendLine().Append("    ").Append(p.Name).Append(": ").Append(p.Amount)
                .Append(" units, ").Append(p.UnitsPerSecond).Append(" units/s");
        }
      }
      Debug.Log(text.ToString());
    }
  }
}
