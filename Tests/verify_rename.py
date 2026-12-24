"""Dependency-free project identity and packaging regression checks."""
import json
from pathlib import Path
import re
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[1]
name = "LogConsoleEnhanced"
namespace = "KSPDev." + name
legacy_assembly = "KSPDev_" + "LogConsole"
install = root / "GameData" / "KSPDev" / name
project = root / "Source" / (name + ".csproj")
solution = root / (name + ".sln")
test_project = root / "Tests" / (name + ".QuickFilter.Tests.csproj")
version = root / (name + ".version")

for path in root.rglob("*"):
    assert legacy_assembly not in path.name, path
    if path.is_file() and path.suffix.lower() in {
        ".cs", ".tt", ".sln", ".csproj", ".cfg", ".md", ".json", ".txt",
        ".bat", ".cmd", ".py", ".version"
    }:
        assert legacy_assembly not in path.read_text(encoding="utf-8-sig"), path

msbuild = {"m": "http://schemas.microsoft.com/developer/msbuild/2003"}
xml = ET.parse(project)
assert xml.find(".//m:AssemblyName", msbuild).text == name
assert xml.find(".//m:RootNamespace", msbuild).text == namespace
assert f'"Source\\{name}.csproj"' in solution.read_text(encoding="utf-8-sig")
for entry in xml.findall(".//m:Compile", msbuild) + xml.findall(".//m:None", msbuild):
    assert (project.parent / entry.attrib["Include"].replace("\\", "/")).exists(), entry.attrib
test_xml = ET.parse(test_project)
assert test_xml.find(".//AssemblyName").text == name + ".QuickFilter.Tests"
for entry in test_xml.findall(".//Compile"):
    assert (test_project.parent / entry.attrib["Include"]).exists(), entry.attrib

for path in (root / "Source").glob("*.cs"):
    source = path.read_text(encoding="utf-8-sig")
    if re.search(r"^namespace\s+", source, flags=re.M):
        assert re.search(r"^namespace\s+" + re.escape(namespace) + r"\b", source, flags=re.M), path
assert f'using {namespace};' in (root / "Tests" / "Program.cs").read_text()
assert f'KSPAssembly("{name}",' in (root / "Source/Properties/AssemblyInfo.cs").read_text()
assert f'FOLDERNAME = "KSPDev/{name}"' in (root / "Source/InstallChecker.cs").read_text()
assert (install / "Plugins/PluginData/settings.cfg").exists()
for path in (install / version.name, root / "GameData/KSPDev" / version.name):
    assert version.read_bytes() == path.read_bytes(), path
metadata = json.loads(version.read_text())
assert metadata["NAME"] == name == metadata["GITHUB"]["REPOSITORY"]
assert metadata["URL"].endswith("/" + name + ".version")
assert f"/{name}/" in metadata["URL"] and f"/{name}/" in metadata["DOWNLOAD"]
expected = ".".join(str(metadata["VERSION"][k]) for k in ("MAJOR", "MINOR", "PATCH", "BUILD"))
assembly = (root / "Source/AssemblyVersion.cs").read_text()
for attr in ("AssemblyVersion", "AssemblyFileVersion", "AssemblyInformationalVersion"):
    assert f'{attr}("{expected}")' in assembly, attr
assert f'"{version.name}"' in (root / "Source/AssemblyVersion.tt").read_text()
release = json.loads((root / "Tools/release_setup.json").read_text())
assert release["PACKAGE_NAME"] == name
assert release["RELEASE_MOD_FOLDER"] == f"KSPDev/{name}"
assert (root / "Tools" / release["SHELL_COMPILE_BINARY_SCRIPT"]).exists()
assert (root / release["MINIAVC_VERSION_FILE"].lstrip("/")).exists()
assert (root / "Source" / release["ASSEMBLY_INFO_FILE"]).exists()
assert not (root / "GameData/KSPDev" / "LogConsole").exists()
assert not list(root.rglob("*.zip")), "Unexpected embedded source or binary archive"
print(f"Rename checks passed: {name} {expected}")
