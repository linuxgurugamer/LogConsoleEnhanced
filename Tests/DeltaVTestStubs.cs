// Minimal public stock API surface for exercising the read-only snapshot adapter.
// The game project never compiles these substitutes.
using System.Collections.Generic;

public class AvailablePart {
  public string title;
}

public class Part {
  public string name;
  public AvailablePart partInfo;
}

public class ModuleEngines {
  public Part part;
  public string engineID, engineType;
}

public class Propellant {
  public string name;
}

public class DeltaVPropellantInfo {
  public Propellant propellant;
  public double amountAvailable, amountPerSecondMaxThrottle;
}

public class DeltaVEngineBurnTotals {
  public double maxTotalBurnTime;
  public List<DeltaVPropellantInfo> propellantInfo = new List<DeltaVPropellantInfo>();
}

public class DeltaVEngineInfo {
  public ModuleEngines engine;
  public float thrustASL;
  public double ispASL;
  public Dictionary<int, DeltaVEngineBurnTotals> stageBurnTotals = new Dictionary<int, DeltaVEngineBurnTotals>();
}

public class DeltaVPartInfo {
  public Part part;
}

public class DeltaVStageInfo {
  public int stage, Decoupled;
  public float startMass, dryMass, fuelMass, endMass, thrustASL, thrustVac, deltaVatASL, deltaVinVac, TWRASL, TWRVac;
  public double ispASL, ispVac, stageBurnTime;
  public List<DeltaVPartInfo> parts = new List<DeltaVPartInfo>();
  public List<DeltaVEngineInfo> enginesActiveInStage = new List<DeltaVEngineInfo>();
  public int PartsDecoupledInStage() { return Decoupled; }
}

public class VesselDeltaV {
  public bool IsReady;
  public List<DeltaVStageInfo> OperatingStageInfo = new List<DeltaVStageInfo>();
  public double TotalDeltaVVac, TotalBurnTime;
}
