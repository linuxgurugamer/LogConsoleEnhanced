# Building LogConsoleEnhanced

Open `LogConsoleEnhanced.sln` in Visual Studio with .NET Framework 4.8.
Set the `KSPDIR` environment variable to your KSP installation folder.
The project expects the sibling `KSPDev_Utils` source project and
ClickThroughBlocker installed in `GameData/000_ClickThroughBlocker` and ToolbarController installed in `GameData/001_ToolbarControl` (Plugins/ToolbarControl.dll).
See [source documentation](Source/README.md) for the T4 version generation.

The build produces `Source/bin/Release/LogConsoleEnhanced.dll` in Release
configuration. The deployment and packaging scripts use
`GameData/KSPDev/LogConsoleEnhanced/Plugins` and
`LogConsoleEnhanced.version`. Check the local destination paths in
`deploy.bat` and `buildRelease.bat` before running them.

The optional publishing scripts target the assumed GitHub repository
`linuxgurugamer/LogConsoleEnhanced`. Confirm that repository and configure
the new SpaceDock project ID before using the publishing scripts. Do not
publish to the old upstream project.

## Runtime dependency check (0.0.2.1)
The production project must not reference System.IO.Compression or System.IO.Compression.FileSystem. The desktop regression project uses the framework ZIP reader only to check interoperability; do not deploy its output to KSP.
