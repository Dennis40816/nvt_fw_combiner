import json
import sys
from pathlib import Path

import pytest

from tests.scripts.test_release_smoke_policy import ROOT, run_release_functions


def read_components(*projects: Path, application: bool = False):
    reader = ROOT / "scripts/locked-components.ps1"
    script = str(reader).replace("'", "''")
    paths = json.dumps([str(project) for project in projects]).replace("'", "''")
    arguments = ""
    if application:
        root = str(ROOT).replace("'", "''")
        python = sys.executable.replace("'", "''")
        arguments = f" -PackageRoot '{root}' -Python '{python}'"
    return run_release_functions(
        reader.name,
        (),
        "$ErrorView = 'NormalView'; "
        f"$projects = '{paths}' | ConvertFrom-Json; "
        f"& '{script}' -Projects $projects{arguments} | ConvertTo-Json -AsArray",
    )


def write_project(root: Path, name: str, missing: str = "") -> Path:
    directory = root / name
    (directory / "obj").mkdir(parents=True)
    pin = {"type": "Direct", "resolved": "2.0.0-rc.1"}
    windows = "net10.0/win-x64"
    targets = {
        "net10.0": {"Local": {"type": "Project"}, "Managed": pin, "Linux": pin, "Build": pin},
        windows: {"Managed": pin, "Native": pin, "Resources": pin},
    }
    (directory / "packages.lock.json").write_text(json.dumps({"dependencies": targets}), encoding="utf-8")
    nodes = {
        "Managed": {"runtime": {"lib/main.dll": {}}},
        "Native": {"runtime": {"lib/_._": {}}, "native": {"runtimes/win-x64/native/lib.dll": {}}},
        "Resources": {"resource": {"lib/fr/main.resources.dll": {}}},
        "Linux": {"runtime": {"lib/_._": {}}},
        "Build": {"build": {"build/only.targets": {}}},
    }
    packs = [{"name": "Microsoft.WindowsDesktop.App.Runtime.win-x64", "version": "[10.0.1, 10.0.1]"}]
    if missing != "runtime":
        packs.append({"name": "Microsoft.NETCore.App.Runtime.win-x64", "version": "[10.0.11, 10.0.11]"})
    packages = {
        f"{key}/2.0.0-rc.1": {"type": "package", **node}
        for key, node in nodes.items() if key != missing
    }
    framework = {
        "frameworkReferences": {"Microsoft.NETCore.App": {}},
        "downloadDependencies": packs,
    }
    assets = {
        "packageFolders": {str(root / "cache"): {}},
        "targets": {windows: packages},
        "project": {"frameworks": {"net10.0": framework}},
    }
    if missing != "assets":
        (directory / "obj/project.assets.json").write_text(json.dumps(assets), encoding="utf-8")
    return directory / f"{name}.csproj"


def test_both_targets_and_published_projects_share_one_windows_inventory(tmp_path: Path) -> None:
    for name, kind, value in (("managed", "expression", "MIT OR Apache-2.0"), ("native", "file", "LICENSE")):
        package = tmp_path / "cache" / name / "2.0.0-rc.1"
        package.mkdir(parents=True)
        (package / f"{name}.nuspec").write_text(
            f'<package xmlns="urn:nuget"><metadata><license type="{kind}">{value}</license></metadata></package>',
            encoding="utf-8",
        )
    result = read_components(write_project(tmp_path, "App"), write_project(tmp_path, "Launcher"))
    assert result.returncode == 0, result.stderr
    packages = json.loads(result.stdout)
    assert [(p["name"], p["versionInfo"], p["licenseDeclared"]) for p in packages] == [
        ("Managed", "2.0.0-rc.1", "MIT OR Apache-2.0"),
        ("Microsoft.NETCore.App.Runtime.win-x64", "10.0.11", "NOASSERTION"),
        ("Native", "2.0.0-rc.1", "NOASSERTION"),
        ("Resources", "2.0.0-rc.1", "NOASSERTION"),
    ]
    assert len({p["SPDXID"] for p in packages}) == len(packages)


@pytest.mark.parametrize(
    "missing,detail",
    [
        ("assets", "project.assets.json"),
        ("Managed", "Managed/2.0.0-rc.1"),
        ("runtime", "runtime pack"),
    ],
)
def test_incomplete_publish_evidence_stops_inventory(tmp_path: Path, missing: str, detail: str) -> None:
    result = read_components(write_project(tmp_path, "Good"), write_project(tmp_path, "Incomplete", missing))
    assert result.returncode != 0
    assert detail in result.stderr, result.stderr
    assert "Incomplete" in result.stderr, result.stderr


@pytest.mark.skipif(sys.platform != "win32", reason="The shipped DLL has Windows file version metadata")
def test_application_includes_only_shipped_tools_and_worker_build_versions(tmp_path: Path, monkeypatch) -> None:
    (tmp_path / "PyInstaller.py").write_text('__version__ = "6.13.0"\n', encoding="utf-8")
    monkeypatch.setenv("PYTHONPATH", str(tmp_path))
    result = read_components(write_project(tmp_path, "App"), application=True)
    assert result.returncode == 0, result.stderr
    tools = {
        p["name"]: p["versionInfo"] for p in json.loads(result.stdout)
        if p["sourceInfo"] not in ("NuGet win-x64", ".NET runtime pack")
    }
    assert tools == {
        "crc-worker": "0.1.0",
        "legacy-combiner": "1.14.0",
        "vcruntime140.dll": "14.44.35211.0",
        "Python": sys.version.split()[0],
        "PyInstaller": "6.13.0",
    }
