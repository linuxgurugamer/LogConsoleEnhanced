"""Check game-root log writer, cleanup, archive picker and migration wiring."""
from pathlib import Path
root = Path(__file__).resolve().parents[1]
src = root / 'LogConsoleEnhanced'
def read(file):
    return (src / file).read_text(encoding='utf-8-sig')
paths = read('LogPaths.cs')
assert 'PersistentDirectory = "Logs/LogConsoleEnhanced/logs"' in paths
assert 'ExceptionDirectory = "Logs/LogConsoleEnhanced/ExceptionDetector"' in paths
assert 'ExceptionLog = ExceptionDirectory + "/ed.log"' in paths
assert 'LegacyPersistentDirectory = "GameData/KSPDev/logs"' in paths
writer = read('PersistentLogAggregator.cs')
assert 'logFilePath = LogPaths.PersistentDirectory' in writer
assert 'CleanupLogFiles(LogPaths.Absolute(KSPUtil.ApplicationRootPath, logFilePath))' in writer
assert 'string directory = LogPaths.Absolute(KSPUtil.ApplicationRootPath, logFilePath)' in writer
assert 'Directory.CreateDirectory(directory)' in writer
assert 'Directory.GetFiles(directory,' in writer
assert 'LogPaths.Absolute(KSPUtil.ApplicationRootPath, LogPaths.ExceptionLog)' in read('ExceptionMonitor.cs')
assert 'LogPaths.Absolute(kspRoot, LogPaths.PersistentDirectory)' in read('DiskLogCleanup.cs')
assert 'DiskLogCleanup.DirectoryPath(root)' in read('ExportAttachments.cs')
assert 'LogPaths.PersistentDirectory + "/" + name' in read('DiagnosticPackage.cs')
main = read('ConsoleUI.cs')
assert main.index('UpgradePersistentDirectory(') < main.index('// Start all aggregators.')
assert 'SaveStartupSettings(diskLogAggregator.GetType(), diskLogAggregator)' in main
assert 'LogPaths.UpgradePersistentDirectory' in read('ConsoleUI.Settings.cs')
assert 'LogPaths.PersistentDirectory' in read('ConsoleUI.DiskCleanup.cs')
assert 'LogPaths.cs' in read('LogConsoleEnhanced.csproj')
assert 'LogPaths.cs' in (root / 'Tests/LogConsoleEnhanced.QuickFilter.Tests.csproj').read_text()
configs = list(root.rglob('settings.cfg'))
assert len(configs) == 3
for cfg in configs:
    assert 'logFilesPath = Logs/LogConsoleEnhanced/logs' in cfg.read_text(encoding='utf-8-sig'), cfg
print('Log directory structural checks passed')
