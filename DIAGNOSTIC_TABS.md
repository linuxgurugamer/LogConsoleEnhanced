# Diagnostic tabs — 0.0.2.19

All seven tabs share one compact row, beginning with the original Log Console, Exception Detector and Notes2Log tabs and followed by the four diagnostic tabs. Long labels wrap when needed. Advanced Export remains on the right. Their information is separate from export records, and Advanced Export opens on Log Console when a new diagnostic tab is selected.

## Input Locks

- See every current KSP control lock ID, decoded ControlTypes mask and hexadecimal mask, plus the combined mask.
- **Clear input locks** opens a confirmation. **Confirm clear all** uses KSP's ClearControlLocks API; Cancel leaves all locks unchanged.
- Clearing is intended for troubleshooting stuck controls. It also releases stock and mod locks that may protect dialogs or prevent actions. KSP, ClickThroughBlocker or other mods may acquire their locks again immediately. The list refreshes live without creating new locks itself.

## Flight Info

This tab samples the active vessel on the main thread roughly twice per second. Outside flight or when the active vessel is absent it shows an explanatory message.

- Location: signed latitude/longitude in degrees and the landing site if known.
- Altitude: above sea level in metres; radar altitude uses KSP's radar altitude value.
- Biome: body biome at the vessel's coordinates, if the body has a usable biome map.
- Time: universal game seconds (UT) and mission elapsed seconds (MET).
- Physics Time Ratio: elapsed game seconds per elapsed real second, measured between samples. At normal speed, 1 means real time; 0.5 means the game is running at half real time. Physics warp scales the ratio, and the nominal warp rate is displayed separately. Rails warp, a new sample, a scene/vessel/warp change or backwards time produces N/A until a valid sample is available.
- Active vessel, reference body, actual rotating/inertial reference frame, and the navball's Orbit/Surface/Target speed reference.
- EVA current slope angle: KSP's GroundLevelAngle in degrees; N/A if not on EVA or the ground angle is not initialized. This is ground slope, not the kerbal's pitch or a ladder angle.

## Version Info

Shows KSP's full version plus each loaded managed DLL under the installation's GameData directory, with assembly name, assembly version and relative DLL path. The list uses KSP's assembly loader (including assemblies loaded from bytes) and also checks assemblies with a physical GameData path loaded by other mods. It does not load DLLs, enumerate inactive files, list Unity/framework libraries outside GameData, or infer versions from mod directory names. Distinct paths remain distinct, even if assembly names repeat. Refresh rebuilds the inventory; reopening/selecting the tab refreshes automatically. Dynamic or unresolvable assemblies have no physical GameData DLL path and are not shown.

## Delta V Info

Available for the active flight vessel and the current VAB/SPH craft. Reads KSP's published VesselDeltaV simulation; it does not create another simulation, force recalculation, modify staging or consume fuel. Results refresh about twice per second while the tab is visible. If the simulation is not ready (including if another mod has disabled it), the tab displays an unavailable message instead of made-up data.

The header always displays the number of stock stage groups, total vacuum delta-v (m/s) and stock total simulated burn time (seconds), independently of the stage display toggles.

All five toggles default to off:
- **Show Parts:** add the actual part names inside each stage panel.
- **Show Vacuum:** replace the ASL stage ISP, thrust, delta-v and TWR with the stock vacuum values. The stock burn time and mass values are unchanged; engine details remain ASL as requested.
- **Show all Stages:** display all stock operating stage groups, highest stage number first. Off displays the current group if present, otherwise the highest remaining simulated group. The part count and optional parts list cover the whole vessel in this single-panel mode; other metrics describe the displayed group (not a misleading sum of ISP, TWR or masses). Total vessel vacuum delta-v and burn time remain in the header.
- **Show Engine Info:** add one engine panel per active engine in the displayed group, including type/module, stock predicted ASL thrust and ISP, and max-throttle burn time. Then show the stage-specific propellant panels: name, available units to that engine, and max-throttle demand in units/sec. Stock engine predictions can reflect engine settings and constraints; they are not a simple config-rated maximum. Propellant amounts are not summed across engines, because crossfeed can give multiple engines access to the same supply. Missing stage-specific simulation data shows N/A or an explicit unavailable message rather than another stage's values.
- **Verbose Logging:** write the currently displayed stage information (including enabled part/engine details) to the normal KSP log at most once every five real seconds while the tab is open. Disable it for normal play if not troubleshooting.

Stage panels show stage number, part count, number of parts decoupled, start/dry/fuel/end masses in tonnes, ISP in seconds, thrust in kN, delta-v in m/s, TWR as a dimensionless ratio, and simulated burn time in seconds. Stage group membership comes from stock delta-v data rather than guessing from part activation stages. Non-finite numeric values are displayed as N/A. These are estimates from the game's stock simulator and can be incomplete with non-stock engine or resource systems.

The API names were cross-checked against the public KSP 1.12.4 community API reference (https://kspmoddinglibs.github.io/KSPDocsSite/). Actual KSP compilation and in-game acceptance remain necessary.
