"""Shared NuGet cache resolution and its coverage/ownership consumers."""

from __future__ import annotations

import ast
import hashlib
import os
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))

from coverage_configuration_policy import is_approved_package_analyzer  # noqa: E402
from nuget_paths import resolve_nuget_packages_root  # noqa: E402
import verify  # noqa: E402


class NugetPathsTests(unittest.TestCase):
    def test_unset_or_empty_override_keeps_repository_default(self) -> None:
        with patch.dict(os.environ, {}, clear=False):
            os.environ.pop("NUGET_PACKAGES", None)
            self.assertEqual(ROOT / ".packages", resolve_nuget_packages_root(ROOT))
            os.environ["NUGET_PACKAGES"] = ""
            self.assertEqual(ROOT / ".packages", resolve_nuget_packages_root(ROOT))

    def test_override_is_absolute_and_need_not_exist_before_restore(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            shared = Path(temporary) / "shared packages"
            with patch.dict(os.environ, {"NUGET_PACKAGES": str(shared)}):
                self.assertEqual(shared, resolve_nuget_packages_root(ROOT))
                self.assertFalse(shared.exists())
            with patch.dict(os.environ, {
                "NUGET_PACKAGES": str(Path(temporary) / "unused" / ".." / shared.name)
            }):
                self.assertEqual(shared, resolve_nuget_packages_root(ROOT))
            for value in ("relative/packages", " "):
                with self.subTest(value=value), patch.dict(
                    os.environ, {"NUGET_PACKAGES": value}
                ), self.assertRaisesRegex(ValueError, "NUGET_PACKAGES.*absolute"):
                    resolve_nuget_packages_root(ROOT)

    def test_shared_cache_supplies_both_consumers_without_local_fallback(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            base = Path(temporary)
            repository = base / "repository"
            repository.mkdir()
            shared = base / "shared packages"
            adapter = shared / "coverlet.collector/6.0.4/build/netstandard2.0"
            adapter.mkdir(parents=True)
            (adapter / "coverlet.collector.dll").write_bytes(b"collector")
            (adapter / "coverlet.collector.deps.json").write_bytes(b"{}")
            analyzer = shared / "avalonia/12.1.1/analyzers/dotnet/cs/Avalonia.Generators.dll"
            analyzer.parent.mkdir(parents=True)
            analyzer.write_bytes(b"generator")
            item = {
                "FullPath": str(analyzer),
                "NuGetPackageId": "Avalonia",
                "NuGetPackageVersion": "12.1.1",
            }
            with patch.dict(os.environ, {"NUGET_PACKAGES": str(shared)}):
                self.assertEqual(adapter, verify.resolve_coverlet_adapter_path(repository))
                self.assertTrue(is_approved_package_analyzer(item, repository))
                self.assertFalse(is_approved_package_analyzer(
                    {**item, "NuGetPackageVersion": "12.1.0"}, repository
                ))
                self.assertEqual(
                    {
                        "coverlet.collector.dll": hashlib.sha256(b"collector").hexdigest(),
                        "coverlet.collector.deps.json": hashlib.sha256(b"{}").hexdigest(),
                    },
                    verify.regular_tree_hashes(
                        adapter, boundary=shared, description="Coverlet adapter"
                    ),
                )
                # A populated local cache must not hide a missing shared adapter.
                local = repository / ".packages/coverlet.collector/6.0.4/build/netstandard2.0"
                local.mkdir(parents=True)
                (local / "coverlet.collector.dll").write_bytes(b"local collector")
                (local / "coverlet.collector.deps.json").write_bytes(b"{}")
                (adapter / "coverlet.collector.dll").unlink()
                with self.assertRaisesRegex(RuntimeError, "coverlet.collector.dll"):
                    verify.resolve_coverlet_adapter_path(repository)

    def test_shared_cache_does_not_admit_an_external_package_link(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            base = Path(temporary)
            repository = base / "repository"
            repository.mkdir()
            shared = base / "shared"
            external = base / "external"
            adapter = external / "build/netstandard2.0"
            adapter.mkdir(parents=True)
            (adapter / "coverlet.collector.dll").write_bytes(b"collector")
            (adapter / "coverlet.collector.deps.json").write_bytes(b"{}")
            analyzer = external / "analyzers/dotnet/cs/Avalonia.Generators.dll"
            analyzer.parent.mkdir(parents=True)
            analyzer.write_bytes(b"generator")
            for package, version in (("coverlet.collector", "6.0.4"), ("avalonia", "12.1.1")):
                link = shared / package / version
                link.parent.mkdir(parents=True)
                try:
                    link.symlink_to(external, target_is_directory=True)
                except OSError as error:
                    self.skipTest(f"directory symlinks are unavailable: {error}")
            with patch.dict(os.environ, {"NUGET_PACKAGES": str(shared)}):
                with self.assertRaisesRegex(RuntimeError, "reparse|symbolic|junction"):
                    verify.resolve_coverlet_adapter_path(repository)
                self.assertFalse(is_approved_package_analyzer({
                    "FullPath": str(shared / "avalonia/12.1.1" / analyzer.relative_to(external)),
                    "NuGetPackageId": "Avalonia",
                    "NuGetPackageVersion": "12.1.1",
                }, repository))

    def test_default_and_shared_cache_roots_cannot_be_external_links(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            base = Path(temporary)
            repository = base / "repository"
            repository.mkdir()
            external = base / "external"
            adapter = external / "coverlet.collector/6.0.4/build/netstandard2.0"
            adapter.mkdir(parents=True)
            (adapter / "coverlet.collector.dll").write_bytes(b"collector")
            (adapter / "coverlet.collector.deps.json").write_bytes(b"{}")
            relative_analyzer = Path("avalonia/12.1.1/analyzers/dotnet/cs/Avalonia.Generators.dll")
            analyzer = external / relative_analyzer
            analyzer.parent.mkdir(parents=True)
            analyzer.write_bytes(b"generator")
            for override, link in (
                ("", repository / ".packages"),
                (str(base / "shared"), base / "shared"),
            ):
                with self.subTest(override=bool(override)):
                    try:
                        link.symlink_to(external, target_is_directory=True)
                    except OSError as error:
                        self.skipTest(f"directory symlinks are unavailable: {error}")
                    with patch.dict(os.environ, {"NUGET_PACKAGES": override}):
                        with self.assertRaisesRegex(RuntimeError, "reparse|symbolic|junction"):
                            verify.resolve_coverlet_adapter_path(repository)
                        self.assertFalse(is_approved_package_analyzer({
                            "FullPath": str(link / relative_analyzer),
                            "NuGetPackageId": "Avalonia",
                            "NuGetPackageVersion": "12.1.1",
                        }, repository))

    def test_consumers_do_not_reintroduce_repository_cache_literal(self) -> None:
        for name in ("verify.py", "coverage_configuration_policy.py"):
            with self.subTest(script=name):
                tree = ast.parse((ROOT / "scripts" / name).read_text(encoding="utf-8"))
                copies = sum(
                    isinstance(node, ast.Constant) and node.value == ".packages"
                    for node in ast.walk(tree)
                )
                self.assertEqual(0, copies, "NuGet cache defaults belong only to nuget_paths")
