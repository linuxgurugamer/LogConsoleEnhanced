// Read the stock simulation's published results. Never start, reset, or dirty the
// simulation, mutate resources, or retain live part/engine references in rendered rows.
using System;
using System.Collections.Generic;
using System.Linq;

namespace KSPDev.LogConsoleEnhanced {
  sealed class DeltaVTabSnapshot {
    internal string Name = "", Status = "";
    internal int GroupCount;
    internal bool HasStockData;
    internal double TotalVacuum = double.NaN, TotalBurnTime = double.NaN;
    internal StageRow[] Stages = new StageRow[0];

    internal sealed class StageRow {
      internal int Number, PartCount, Decoupled;
      internal bool WholeVesselParts;
      internal double StartMass, DryMass, FuelMass, EndMass;
      internal double IspAsl, IspVac, ThrustAsl, ThrustVac, DvAsl, DvVac, TwrAsl, TwrVac, BurnTime;
      internal string[] Parts = new string[0];
      internal EngineRow[] Engines = new EngineRow[0];
    }

    internal sealed class EngineRow {
      internal string Name, Type;
      internal double ThrustAsl, IspAsl, MaxBurnTime;
      internal bool PropellantDataAvailable;
      internal PropellantRow[] Propellants = new PropellantRow[0];
    }

    internal sealed class PropellantRow {
      internal string Name;
      internal double Amount, UnitsPerSecond;
    }

    internal static DeltaVTabSnapshot Capture(string name, VesselDeltaV stock,
        IEnumerable<Part> vesselParts, int? currentStage, bool showAllStages,
        bool showParts, bool showEngineInfo) {
      var result = new DeltaVTabSnapshot { Name = name };
      if (stock == null || !stock.IsReady || stock.OperatingStageInfo == null) {
        result.Status = "Stock delta-v results are not ready for this craft.";
        return result;
      }
      var groups = stock.OperatingStageInfo.Where(s => s != null).ToArray();
      result.HasStockData = true;
      result.GroupCount = groups.Length;
      result.TotalVacuum = stock.TotalDeltaVVac;
      result.TotalBurnTime = stock.TotalBurnTime;
      if (groups.Length == 0) {
        result.Status = "No stock stage groups reported for this craft.";
        return result;
      }
      var allParts = (vesselParts ?? Enumerable.Empty<Part>()).Where(p => p != null).Distinct().ToArray();
      var displayed = DiagnosticTabModel.SelectStages(groups, s => s.stage, showAllStages, currentStage);
      result.Stages = displayed.Select(stage => {
        // Stage parts come from KSP's staging simulation, not part.inverseStage
        // (activation stage is not the same thing as simulated stage membership).
        var parts = showAllStages
            ? (stage.parts ?? new List<DeltaVPartInfo>()).Where(p => p != null && p.part != null)
                .Select(p => p.part).Distinct().ToArray()
            : allParts;
        return new StageRow {
          Number = stage.stage, PartCount = parts.Length, Decoupled = stage.PartsDecoupledInStage(),
          WholeVesselParts = !showAllStages,
          StartMass = stage.startMass, DryMass = stage.dryMass, FuelMass = stage.fuelMass, EndMass = stage.endMass,
          IspAsl = stage.ispASL, IspVac = stage.ispVac,
          ThrustAsl = stage.thrustASL, ThrustVac = stage.thrustVac,
          DvAsl = stage.deltaVatASL, DvVac = stage.deltaVinVac, TwrAsl = stage.TWRASL, TwrVac = stage.TWRVac,
          BurnTime = stage.stageBurnTime,
          Parts = showParts ? parts.Select(PartName).ToArray() : new string[0],
          Engines = showEngineInfo
              ? (stage.enginesActiveInStage ?? new List<DeltaVEngineInfo>())
                  .Where(e => e != null && e.engine != null).Distinct()
                  .Select(e => CaptureEngine(e, stage.stage)).ToArray()
              : new EngineRow[0]
        };
      }).ToArray();
      return result;
    }

    static string PartName(Part part) {
      if (part == null) return "(unknown part)";
      string title = part.partInfo == null ? part.name : part.partInfo.title;
      return string.IsNullOrEmpty(title) ? "(unnamed part)" : title;
    }

    static EngineRow CaptureEngine(DeltaVEngineInfo info, int stage) {
      var engine = info.engine;
      var row = new EngineRow {
        Name = PartName(engine.part) + " — " + engine.engineID,
        Type = engine.engineType + " (" + engine.GetType().Name + ")",
        // Use stock ASL predictions, not current throttle or vacuum config thrust.
        ThrustAsl = info.thrustASL, IspAsl = info.ispASL,
        MaxBurnTime = double.NaN
      };
      DeltaVEngineBurnTotals totals;
      if (info.stageBurnTotals != null && info.stageBurnTotals.TryGetValue(stage, out totals) && totals != null) {
        row.MaxBurnTime = totals.maxTotalBurnTime;
        // Each engine's *stage-specific* resource availability may overlap another engine's
        // availability (crossfeed). Show them separately; never add the shared supplies.
        if (totals.propellantInfo != null) {
          row.PropellantDataAvailable = true;
          row.Propellants = totals.propellantInfo.Where(p => p != null && p.propellant != null)
              .Select(p => new PropellantRow {
                Name = p.propellant.name, Amount = p.amountAvailable,
                UnitsPerSecond = p.amountPerSecondMaxThrottle
              }).ToArray();
        }
      }
      return row;
    }
  }
}
