"""Behavioral tests for canonical verifier lane orchestration."""

from __future__ import annotations

import _thread
import argparse
import contextlib
from collections import Counter
from fnmatch import fnmatch
import hashlib
import importlib.util
import inspect
import io
import itertools
import json
import locale
import os
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import threading
import time
import unittest
from pathlib import Path
from unittest.mock import MagicMock, call, patch


ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "scripts" / "verify.py"
sys.path.insert(0, str(SCRIPT.parent))
SPEC = importlib.util.spec_from_file_location("verify", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)
import validate_repository as REPOSITORY_VALIDATOR  # noqa: E402
from split_equivalence_source import class_at, code_lines, has_test_attributes  # noqa: E402


PRIVATE_REFERENCE_BOOTSTRAP_SKIPS = MODULE.PRIVATE_REFERENCE_BOOTSTRAP_SKIPS
MIRROR_GOLDEN_BOOTSTRAP_SKIPS = MODULE.MIRROR_GOLDEN_BOOTSTRAP_SKIPS


class VerifyOrchestrationTests(unittest.TestCase):
    def setUp(self) -> None:
        # Synthetic CI fixtures omit external-data cases; dedicated tests restore each inventory.
        for name in ("PRIVATE_REFERENCE_BOOTSTRAP_SKIPS", "MIRROR_GOLDEN_BOOTSTRAP_SKIPS"):
            skips = patch.object(MODULE, name, ())
            skips.start()
            self.addCleanup(skips.stop)
        # The public inventory counts must not change when the host has a private test-data root.
        environment = patch.dict(os.environ)
        environment.start()
        self.addCleanup(environment.stop)
        os.environ.pop("NFC_TESTDATA_ROOT", None)

    def test_structure_preflight_reports_missing_pyyaml_before_lane(self) -> None:
        output = io.StringIO()
        with (
            patch.dict(os.environ, {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""}),
            patch.object(MODULE.importlib.util, "find_spec", return_value=None),
            patch.object(MODULE, "run_selected_lanes") as run_selected,
            contextlib.redirect_stderr(output),
        ):
            result = MODULE.execute_verification(MODULE.parse_args(["--structure-only"]))

        self.assertEqual(1, result)
        self.assertIn("missing Python verification modules: yaml", output.getvalue())
        self.assertIn(
            f"{sys.executable} -m pip install --disable-pip-version-check "
            "--only-binary=:all: PyYAML==6.0.3",
            output.getvalue(),
        )
        run_selected.assert_not_called()

    def test_skip_structure_preflights_pyyaml_for_repository_script_lane(self) -> None:
        output = io.StringIO()
        with (
            patch.dict(os.environ, {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""}),
            patch.object(MODULE.importlib.util, "find_spec", return_value=None),
            patch.object(MODULE, "run_selected_lanes") as run_selected,
            contextlib.redirect_stderr(output),
        ):
            result = MODULE.execute_verification(
                MODULE.parse_args(["--skip-structure", "--skip-dotnet"])
            )

        self.assertEqual(1, result)
        self.assertIn("missing Python verification modules: yaml", output.getvalue())
        run_selected.assert_not_called()

    def test_all_help_describes_complete_local_suite_without_completion_claim(self) -> None:
        output = io.StringIO()
        with contextlib.redirect_stdout(output), self.assertRaises(SystemExit) as raised:
            MODULE.parse_args(["--help"])

        self.assertEqual(0, raised.exception.code)
        help_text = " ".join(output.getvalue().split())
        self.assertIn(
            "Run the complete local verification suite. Cannot be combined with skip flags.",
            help_text,
        )
        self.assertNotIn("Run every public gate.", help_text)
        self.assertNotIn("This is the CI/Codex completion command.", help_text)

    def test_all_rejects_each_skip_flag(self) -> None:
        for flag in ("--skip-python", "--skip-dotnet", "--skip-structure"):
            with (
                self.subTest(flag=flag),
                patch.dict(os.environ, {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""}),
                self.assertRaises(SystemExit) as raised,
            ):
                MODULE.execute_verification(MODULE.parse_args(["--all", flag]))
            self.assertEqual("--all cannot be combined with skip flags", str(raised.exception))

    def test_release_golden_plan_covers_every_direct_canonical_case(self) -> None:
        with patch.object(MODULE, "current_dotnet_producer_platform", return_value="windows"):
            projects, cases, categories = MODULE.release_golden_plan()
        self.assertEqual(
            {"NvtFwCombiner.Bootstrap.Tests", "NvtFwCombiner.GoldenRegression.Tests"},
            {project.name for project in projects},
        )
        self.assertEqual(26, len(cases))  # Independent inventory at this revision.
        self.assertEqual(set(cases), set(categories["output-compared"]))
        self.assertEqual(3, len(categories["input-only"]))
        self.assertEqual(12, len(categories["alias"]))
        self.assertEqual([], categories["expected-refusal"])
        self.assertEqual(
            (("NvtFwCombiner.Bootstrap.Tests", "Nt51950OsdPublicHostMatchesOwnerCertifiedGoldenAsync"),),
            cases["nt51950-ab-osd-d03t02-20260924"],
        )
        self.assertTrue(all(refs for refs in cases.values()))
        manifest = json.loads(
            (MODULE.resolve_testdata_root(ROOT) / "golden/canonical/manifest.json").read_text(encoding="utf-8")
        )
        synthetic_refs = {
            (Path(row["testReference"].partition("#")[0]).parts[1],
             row["testReference"].partition("#")[2])
            for row in manifest["routeEvidence"] if row["kind"] == "synthetic-oracle"
        }
        self.assertTrue(synthetic_refs)
        self.assertTrue(synthetic_refs.isdisjoint(ref for refs in cases.values() for ref in refs))
        self.assertTrue(all(
            project in {item.name for item in projects}
            for refs in cases.values() for project, _symbol in refs
        ))
        shared = {}
        for case_id, refs in cases.items():
            for reference in refs:
                shared.setdefault(reference, set()).add(case_id)
        bootstrap = "NvtFwCombiner.Bootstrap.Tests"
        self.assertEqual({
            ("NvtFwCombiner.GoldenRegression.Tests",
             "WorkbenchBuildStandardMergeMatchesGoldenBytes"): {
                "nt51923-gen-flash", "nt51926-gen-flash", "nt51927-gen-flash",
                "nt51928-gen-flash", "nt51929-gen-flash", "nt51932-gen-flash",
                "51950-dp-256k", "51951-dp-512k",
            },
            (bootstrap, "Nt51950CandidateMatchesOwnerApprovedAbGoldenWithCombinerAsync"): {
                "nt51950-ab-boe-d82t80", "nt51950-ab-hiway-d82t80",
            },
            (bootstrap, "V2MatchesLockedOutputWithOwnerApprovedHeaderCrcDiffAsync"): {
                "nt51926-fw200-single-auto-prj-597-20260718",
                "nt51926-fw200-cascade3-auto-prj-597-20260718",
            },
            (bootstrap, "ExactOwnerCasesRunThroughV2WithLockedProcessEvidenceAsync"): {
                "nt51923-fw141-single-auto-prj-662-20260717",
                "nt51923-fw141-cascade3-auto-prj-734-20260717",
            },
        }, {ref: case_ids for ref, case_ids in shared.items() if len(case_ids) > 1})

    def test_release_golden_plan_fails_before_build_on_invalid_canonical_evidence(self) -> None:
        with (
            patch.object(MODULE, "current_dotnet_producer_platform", return_value="windows"),
            patch.object(MODULE, "validate_canonical_golden",
                         side_effect=lambda _root, errors: errors.append("empty evidenceRefs")),
            patch.object(MODULE, "run_dotnet_build_plan") as build,
            self.assertRaisesRegex(RuntimeError, "empty evidenceRefs"),
        ):
            MODULE.verify_dotnet(release_golden=True)
        build.assert_not_called()

    def test_release_golden_ledger_plan_counts_follow_main_and_private_manifests(self) -> None:
        bootstrap = "NvtFwCombiner.Bootstrap.Tests"
        private_roots = [
            Path(path) for path, _ in MODULE.FOREIGN_MIRROR_ENTRIES
            if path.parts[:2] == ("golden", "canonical")
        ]
        footer_case_id = next(path.name for path in private_roots if len(path.parts) > 3)
        declarations = (
            ("public-output", "direct-full-output", "canonical"),
            ("inputs", "input-only-evidence", "canonical"),
            ("alias", "fact-scoped-alias", "canonical"),
            ("private-output", "allowed-byte-difference", "NT51925"),
            ("next-owner-output", "direct-full-output", "NT51925"),
            ("private-refusal", "input-only-evidence", "NT51925"),
            (footer_case_id, "direct-full-output", footer_case_id),
        )
        with tempfile.TemporaryDirectory() as temporary:
            testdata = Path(temporary)
            for relative in (Path("golden/canonical"), *private_roots):
                root = testdata / relative
                root.mkdir(parents=True, exist_ok=True)
                entries = []
                for case_id, kind, root_name in declarations:
                    if root_name != relative.name:
                        continue
                    symbol = "PrivateFooterCaseMatchesCompleteGoldenAsync" if case_id == footer_case_id else case_id
                    document = {
                        "caseId": case_id,
                        "directGolden": kind in {"direct-full-output", "allowed-byte-difference"},
                        "testDisposition": {
                            "kind": kind,
                            "evidenceRefs": [f"tests/{bootstrap}/Cases.cs#{symbol}"],
                        },
                    }
                    if case_id == "private-refusal":
                        document["expectedRejection"] = {"issueCode": "typed-refusal"}
                    path = f"{case_id}.json"
                    (root / path).write_text(json.dumps(document), encoding="utf-8")
                    entries.append({"caseId": case_id, "manifestPath": path})
                (root / "manifest.json").write_text(json.dumps({"cases": entries}), encoding="utf-8")
            with (
                patch.dict(os.environ, {"NFC_TESTDATA_ROOT": str(testdata)}),
                patch.object(MODULE, "resolve_testdata_root", return_value=testdata),
                patch.object(MODULE, "validate_canonical_golden"),
                patch.object(MODULE, "current_dotnet_producer_platform", return_value="windows"),
            ):
                for strict in (False, True):
                    _projects, cases, categories = MODULE.release_golden_plan(require_private_golden=strict)
                    self.assertEqual(5, len(cases))
            self.assertEqual({
                "public-output", "private-output", "next-owner-output", "private-refusal", footer_case_id,
            }, set(cases))
            self.assertEqual(
                {bootstrap: "FullyQualifiedName~.PrivateFooterCaseMatchesCompleteGoldenAsync"},
                MODULE.release_golden_test_filters({footer_case_id: cases[footer_case_id]}),
            )
            self.assertEqual({
                "output-compared": ["public-output", "private-output", "next-owner-output", footer_case_id],
                "expected-refusal": ["private-refusal"],
                "input-only": ["inputs"], "alias": ["alias"],
            }, categories)

    def test_release_golden_plan_rejects_missing_declared_private_case(self) -> None:
        roots = [
            Path(path) for path, _ in MODULE.FOREIGN_MIRROR_ENTRIES
            if path.parts[:2] == ("golden", "canonical")
        ]
        failures = {
            "absent": (FileNotFoundError, "manifest"),
            "empty": (RuntimeError, "private inventory is empty"),
        }
        public_output = {
            "kind": "direct-full-output",
            "evidenceRefs": ["tests/NvtFwCombiner.Bootstrap.Tests/Cases.cs#Public"],
        }
        for broken, (kind, (error, message)) in itertools.product(roots, failures.items()):
            with self.subTest(broken=broken, kind=kind), tempfile.TemporaryDirectory() as temporary:
                testdata = Path(temporary)
                for relative in (Path("golden/canonical"), *roots):
                    if relative == broken and kind == "absent":
                        continue
                    root = testdata / relative
                    root.mkdir(parents=True, exist_ok=True)
                    entries = [] if relative == broken else [{"manifestPath": "case.json"}]
                    (root / "manifest.json").write_text(json.dumps({"cases": entries}), encoding="utf-8")
                    (root / "case.json").write_text(json.dumps({
                        "caseId": relative.name,
                        "testDisposition": (
                            {"kind": "input-only-evidence"} if relative in roots else public_output
                        ),
                    }), encoding="utf-8")
                with (
                    patch.dict(os.environ, {"NFC_TESTDATA_ROOT": str(testdata)}),
                    patch.object(MODULE, "resolve_testdata_root", return_value=testdata),
                    patch.object(MODULE, "validate_canonical_golden"),
                    patch.object(MODULE, "current_dotnet_producer_platform", return_value="windows"),
                    self.assertRaisesRegex(error, message),
                ):
                    MODULE.release_golden_plan()

    def test_release_golden_strict_option_rejects_private_skips_before_build(self) -> None:
        for configured in (None, "", " \t "):
            with (
                self.subTest(configured=configured), patch.dict(os.environ),
                patch.object(MODULE, "MIRROR_GOLDEN_BOOTSTRAP_SKIPS", MIRROR_GOLDEN_BOOTSTRAP_SKIPS),
                patch.object(MODULE, "current_dotnet_producer_platform", return_value="windows"),
                patch.object(MODULE, "run_dotnet_build_plan") as build,
                self.assertRaisesRegex(RuntimeError, "requires NFC_TESTDATA_ROOT.*Fw200StandardMerge"),
            ):
                os.environ.pop("NFC_TESTDATA_ROOT", None)
                if configured is not None:
                    os.environ["NFC_TESTDATA_ROOT"] = configured
                MODULE.verify_dotnet(release_golden=True, require_private_golden=True)
            build.assert_not_called()

    def test_release_golden_strict_option_requires_release_mode_and_reaches_owner(self) -> None:
        for flags in ([], ["--structure-only"], ["--ci-dotnet-build"], ["--internal-lane=dotnet"]):
            with self.subTest(flags=flags), self.assertRaisesRegex(SystemExit, "requires --release-golden"):
                MODULE.execute_verification(MODULE.parse_args(["--require-private-golden", *flags]))
        for strict in (False, True):
            with patch.object(MODULE, "verify_dotnet") as verify, contextlib.redirect_stdout(io.StringIO()):
                arguments = ["--release-golden", *(["--require-private-golden"] if strict else [])]
                self.assertEqual(0, MODULE.execute_verification(MODULE.parse_args(arguments)))
            verify.assert_called_once_with(release_golden=True, require_private_golden=strict)

    def test_release_golden_ledger_records_counts_and_approved_private_skips(self) -> None:
        cases = {case_id: (("Golden.Tests", symbol),) for case_id, symbol in (
            ("output", "Compare"), ("refusal", "Reject"),
        )}
        categories = {
            "output-compared": ["output"], "expected-refusal": ["refusal"],
            "input-only": ["inputs"], "alias": ["alias"],
        }
        with (
            tempfile.TemporaryDirectory() as temporary, patch.dict(os.environ),
            patch.object(MODULE, "MIRROR_GOLDEN_BOOTSTRAP_SKIPS", MIRROR_GOLDEN_BOOTSTRAP_SKIPS),
        ):
            os.environ.pop("NFC_TESTDATA_ROOT", None)
            root = Path(temporary)
            self.write_ci_trx(root / "Golden.Tests/results.trx", total=2, skipped=0,
                              identities=("Golden.Tests.Cases.Compare", "Golden.Tests.Cases.Reject"))
            MODULE.require_release_golden_results(root, cases, categories)
            ledger = json.loads((root / "release-golden-ledger.json").read_text(encoding="utf-8"))
            self.assertTrue(ledger["succeeded"])
            self.assertEqual(list(MIRROR_GOLDEN_BOOTSTRAP_SKIPS), ledger["approvedSkippedTests"])
            self.assertEqual([], ledger["failures"])
            for category, ids in categories.items():
                required = category in {"output-compared", "expected-refusal"}
                self.assertEqual({
                    "declaredCaseIds": ids, "declaredCount": 1, "required": required,
                    "executedPassedCaseIds": ids if required else [],
                    "executedPassedCount": 1 if required else 0,
                }, ledger["categories"][category])

    def test_release_golden_ledger_does_not_count_extra_passed_synthetic_results(self) -> None:
        cases = {"owner-output": (("Golden.Tests", "Compare"),)}
        categories = {"output-compared": ["owner-output"]}
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            self.write_ci_trx(
                root / "Golden.Tests/results.trx", total=2, skipped=0,
                identities=("Golden.Tests.Cases.Compare", "Golden.Tests.Cases.SyntheticOracle"),
            )

            MODULE.require_release_golden_results(root, cases, categories)

            ledger = json.loads((root / "release-golden-ledger.json").read_text(encoding="utf-8"))
            self.assertTrue(ledger["succeeded"])
            self.assertEqual({
                "declaredCaseIds": ["owner-output"], "declaredCount": 1,
                "executedPassedCaseIds": ["owner-output"], "executedPassedCount": 1,
                "required": True,
            }, ledger["categories"]["output-compared"])

    def test_release_golden_ledger_retains_missing_failed_and_skipped_case_ids(self) -> None:
        method = "Golden.Tests.Cases.Compare"
        cases = {case_id: (("Golden.Tests", "Compare"),) for case_id in ("first", "second")}
        categories = {"output-compared": list(cases)}
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            for outcome in (None, "Failed", "NotExecuted"):
                with self.subTest(outcome=outcome):
                    identities = (method + '(caseId: "first")',)
                    outcomes = ("Passed",)
                    if outcome is not None:
                        identities += (method + '(caseId: "second")',)
                        outcomes += (outcome,)
                    self.write_ci_trx(root / "Golden.Tests/results.trx", total=len(identities),
                                      skipped=outcomes.count("NotExecuted"),
                                      identities=identities, outcomes=outcomes)
                    with self.assertRaisesRegex(RuntimeError, "second"):
                        MODULE.require_release_golden_results(root, cases, categories)
                    ledger = json.loads((root / "release-golden-ledger.json").read_text(encoding="utf-8"))
                    self.assertFalse(ledger["succeeded"])
                    self.assertEqual(["first"], ledger["categories"]["output-compared"]["executedPassedCaseIds"])
                    self.assertEqual(2, ledger["categories"]["output-compared"]["declaredCount"])
                    self.assertEqual(1, ledger["categories"]["output-compared"]["executedPassedCount"])

    def test_release_golden_ledger_is_written_for_missing_or_invalid_project_trx(self) -> None:
        cases = {"missing-case": (("Golden.Tests", "Compare"),)}
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            for invalid in (False, True):
                with self.subTest(invalid=invalid):
                    if invalid:
                        project = root / "Golden.Tests"
                        project.mkdir()
                        (project / "results.trx").write_text("invalid XML", encoding="utf-8")
                    with self.assertRaisesRegex(RuntimeError, "missing-case"):
                        MODULE.require_release_golden_results(root, cases)
                    ledger = json.loads((root / "release-golden-ledger.json").read_text(encoding="utf-8"))
                    self.assertFalse(ledger["succeeded"])
                    self.assertEqual(0, ledger["categories"]["output-compared"]["executedPassedCount"])

    def test_release_golden_ledger_requires_every_reference_for_one_case(self) -> None:
        cases = {"certified-case": (("Golden.Tests", "Compare"), ("Golden.Tests", "CheckRanges"))}
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            self.write_ci_trx(root / "Golden.Tests/results.trx", total=2, skipped=0,
                              identities=("Golden.Tests.Cases.Compare", "Golden.Tests.Cases.CheckRanges"),
                              outcomes=("Passed", "Failed"))
            with self.assertRaisesRegex(RuntimeError, "certified-case"):
                MODULE.require_release_golden_results(root, cases)
            ledger = json.loads((root / "release-golden-ledger.json").read_text(encoding="utf-8"))
            self.assertEqual(1, ledger["categories"]["output-compared"]["declaredCount"])
            self.assertEqual(0, ledger["categories"]["output-compared"]["executedPassedCount"])

    def test_release_golden_ledger_records_collection_and_cleanup_failure(self) -> None:
        project = MODULE.CiDotnetProject("tests/Golden.Tests/Golden.Tests.csproj")
        cases = {"certified-case": ((project.name, "Compare"),)}
        categories = {"output-compared": list(cases)}
        for failing_step in ("collect_local_dotnet_coverage", "cleanup_dotnet_batch"):
            with self.subTest(failing_step=failing_step), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                self.write_ci_trx(root / "Golden.Tests/results.trx", total=1, skipped=0,
                                  identities=("Golden.Tests.Cases.Compare",))
                with (
                    patch.object(MODULE, "release_golden_plan", return_value=((project,), cases, categories)),
                    patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
                    patch.object(MODULE, "reset_coverage_directory", return_value=root),
                    patch.object(MODULE, "dotnet_batch_environment", return_value={}),
                    patch.object(MODULE, "run_dotnet_build_plan"),
                    patch.object(MODULE, "collect_local_dotnet_coverage"),
                    patch.object(MODULE, "cleanup_dotnet_batch"),
                    patch.object(MODULE, failing_step, side_effect=RuntimeError("run evidence failed")),
                    self.assertRaisesRegex(RuntimeError, "run evidence failed"),
                ):
                    MODULE.verify_dotnet(release_golden=True)
                ledger = json.loads((root / "release-golden-ledger.json").read_text(encoding="utf-8"))
                self.assertFalse(ledger["succeeded"])
                self.assertIn("run evidence failed", ledger["failures"][0])
                self.assertEqual(["certified-case"], ledger["categories"]["output-compared"]["executedPassedCaseIds"])

    def test_release_golden_ledger_rejects_skipped_expected_refusal_with_private_root(self) -> None:
        cases = {"owner-refusal": (("Golden.Tests", "Reject"),)}
        categories = {"expected-refusal": list(cases)}
        with tempfile.TemporaryDirectory() as temporary, patch.dict(os.environ, {"NFC_TESTDATA_ROOT": "configured"}):
            root = Path(temporary)
            self.write_ci_trx(root / "Golden.Tests/results.trx", total=1, skipped=1,
                              identities=("Golden.Tests.Cases.Reject",))
            with self.assertRaisesRegex(RuntimeError, "owner-refusal.*NotExecuted"):
                MODULE.require_release_golden_results(root, cases, categories)
            ledger = json.loads((root / "release-golden-ledger.json").read_text(encoding="utf-8"))
            self.assertFalse(ledger["succeeded"])
            self.assertEqual([], ledger["approvedSkippedTests"])
            self.assertEqual(0, ledger["categories"]["expected-refusal"]["executedPassedCount"])

    def test_release_golden_rejects_conflicting_modes(self) -> None:
        for flag in ("--all", "--skip-python", "--skip-dotnet", "--skip-structure",
                     "--structure-only", "--ci-dotnet-build", "--internal-lane=dotnet"):
            with self.subTest(flag=flag), self.assertRaises(SystemExit):
                MODULE.execute_verification(MODULE.parse_args(["--release-golden", flag]))

    def test_release_golden_rejects_non_windows_and_missing_project(self) -> None:
        with patch.object(MODULE, "current_dotnet_producer_platform", return_value="non-windows"), \
            self.assertRaisesRegex(RuntimeError, "requires Windows"):
            MODULE.release_golden_plan()
        with (
            patch.object(MODULE, "current_dotnet_producer_platform", return_value="windows"),
            patch.object(MODULE, "validate_canonical_golden"),
            patch.object(MODULE, "flatten_ci_dotnet_projects", return_value=()),
            self.assertRaisesRegex(RuntimeError, "project inventory"),
        ):
            MODULE.release_golden_plan()

    def test_release_golden_case_evidence_requires_executed_pass_not_a_project_label(self) -> None:
        cases = {"certified-case": (("Golden.Tests", "CompareWholeOutput"),)}
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            project = root / "Golden.Tests"
            project.mkdir()
            self.write_ci_trx(project / "results.trx", total=1, skipped=0,
                              identities=("Golden.Tests.Cases.UnrelatedTest",))
            with self.assertRaisesRegex(RuntimeError, "certified-case"):
                MODULE.require_release_golden_results(root, cases)
            self.write_ci_trx(project / "results.trx", total=1, skipped=1,
                              identities=("Golden.Tests.Cases.CompareWholeOutput",))
            with self.assertRaisesRegex(RuntimeError, "certified-case"):
                MODULE.require_release_golden_results(root, cases)
            self.write_ci_trx(project / "results.trx", total=2, skipped=0,
                              identities=("Golden.Tests.First.CompareWholeOutput",
                                          "Golden.Tests.Second.CompareWholeOutput"))
            with self.assertRaisesRegex(RuntimeError, "certified-case"):
                MODULE.require_release_golden_results(root, cases)
            self.write_ci_trx(project / "results.trx", total=1, skipped=0,
                               identities=("Golden.Tests.Cases.CompareWholeOutput",))
            MODULE.require_release_golden_results(root, cases)

    def test_release_golden_shared_method_requires_each_exact_case_once(self) -> None:
        method = "Golden.Tests.Cases.CompareWholeOutput"
        first = method + '(caseId: "first-case")'
        second = method + '(caseId: "second-case", topology: "cascade")'
        cases = {case_id: (("Golden.Tests", "CompareWholeOutput"),)
                 for case_id in ("first-case", "second-case")}
        invalid_rows = (
            ((first,), ("Passed",)),
            ((method,), ("Passed",)),
            ((first, first, second), ("Passed", "Passed", "Passed")),
            ((first, second), ("Passed", "Failed")),
            ((first, second), ("Passed", "NotExecuted")),
            ((first, second, second), ("Passed", "Passed", "Failed")),
            ((first, second, method + '(caseId: "unknown")'),
             ("Passed", "Passed", "Passed")),
            ((first, method + '(caseId: "second-case-suffix")'), ("Passed", "Passed")),
            ((first, method + '(other: "second-case")'), ("Passed", "Passed")),
            ((first, method + '(other: 1, caseId: "second-case")'), ("Passed", "Passed")),
            ((first, method + '(caseId: "second-case"suffix)'), ("Passed", "Passed")),
            ((first, second.replace(".Cases.", ".OtherClass.")), ("Passed", "Passed")),
        )
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            report = root / "Golden.Tests/results.trx"
            for identities, outcomes in invalid_rows:
                with self.subTest(identities=identities, outcomes=outcomes):
                    self.write_ci_trx(report, total=len(identities),
                                      skipped=outcomes.count("NotExecuted"),
                                      identities=identities, outcomes=outcomes)
                    with self.assertRaisesRegex(RuntimeError, "release Golden"):
                        MODULE.require_release_golden_results(root, cases)
            self.write_ci_trx(report, total=2, skipped=0, identities=(first, second))
            MODULE.require_release_golden_results(root, cases)
            # The default parser still provides the same method multiset to discovery.
            self.assertEqual({method: 2}, MODULE.parse_trx_test_outcomes(report)["Passed"])

    def test_release_golden_single_case_rejects_duplicate_and_failed_companion(self) -> None:
        method = "Golden.Tests.Cases.CompareWholeOutput"
        cases = {"only-case": (("Golden.Tests", "CompareWholeOutput"),)}
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            for outcomes in (("Passed", "Passed"), ("Passed", "Failed"),
                             ("Passed", "NotExecuted")):
                with self.subTest(outcomes=outcomes):
                    self.write_ci_trx(root / "Golden.Tests/results.trx", total=2,
                                      skipped=outcomes.count("NotExecuted"),
                                      identities=(method, method), outcomes=outcomes)
                    with self.assertRaisesRegex(RuntimeError, "only-case"):
                        MODULE.require_release_golden_results(root, cases)

    def test_release_golden_interrupt_propagates_without_reading_results_or_writing_ledger(self) -> None:
        project = MODULE.CiDotnetProject("tests/Golden.Tests/Golden.Tests.csproj")
        cases = {"certified-case": ((project.name, "Compare"),)}
        categories = {"output-compared": list(cases)}
        for failure_order in ("interrupt-only", "interrupt-first", "interrupt-during-cleanup"):
            interruption = MODULE.VerificationTerminationRequested(signal.SIGTERM)
            test_failure = RuntimeError("Golden test failed")
            cleanup_failure = RuntimeError("cleanup failed")
            primary = test_failure if failure_order == "interrupt-during-cleanup" else interruption
            secondary = (
                interruption if failure_order == "interrupt-during-cleanup"
                else cleanup_failure if failure_order == "interrupt-first" else None
            )
            with self.subTest(failure_order=failure_order), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                self.write_ci_trx(root / "Golden.Tests/results.trx", total=1, skipped=0,
                                  identities=("Golden.Tests.Cases.Compare",))
                with (
                    patch.object(MODULE, "release_golden_plan", return_value=((project,), cases, categories)),
                    patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
                    patch.object(MODULE, "reset_coverage_directory", return_value=root),
                    patch.object(MODULE, "dotnet_batch_environment", return_value={}),
                    patch.object(MODULE, "run_dotnet_build_plan"),
                    patch.object(MODULE, "collect_local_dotnet_coverage",
                                 side_effect=primary),
                    patch.object(MODULE, "cleanup_dotnet_batch", side_effect=secondary),
                    patch.object(MODULE, "require_release_golden_results",
                                 wraps=MODULE.require_release_golden_results) as require_results,
                    patch.object(MODULE, "parse_trx_test_outcomes",
                                 wraps=MODULE.parse_trx_test_outcomes) as parse_trx,
                    patch.object(MODULE, "parse_args",
                                 return_value=MODULE.parse_args(["--release-golden"])),
                    patch.object(MODULE, "verification_test_session",
                                 return_value=contextlib.nullcontext()),
                    contextlib.redirect_stderr(io.StringIO()),
                ):
                    result = MODULE.main()
                self.assertEqual(128 + signal.SIGTERM, result)
                require_results.assert_not_called()
                parse_trx.assert_not_called()
                self.assertFalse((root / "release-golden-ledger.json").exists())

    def test_failure_combination_preserves_interrupt_and_other_failure_details(self) -> None:
        for interrupt_type in (KeyboardInterrupt, MODULE.VerificationTerminationRequested):
            for interrupt_first in (True, False):
                with self.subTest(interrupt_type=interrupt_type.__name__, interrupt_first=interrupt_first):
                    interruption = (
                        interrupt_type(signal.SIGTERM)
                        if interrupt_type is MODULE.VerificationTerminationRequested
                        else interrupt_type()
                    )
                    other_failure = RuntimeError("other failure details")
                    primary, secondary = (
                        (interruption, other_failure) if interrupt_first
                        else (other_failure, interruption)
                    )
                    combined = MODULE.combine_failures(primary, secondary)

                    self.assertIs(interruption, combined)
                    self.assertTrue(any(
                        "other failure details" in note
                        for note in getattr(combined, "__notes__", ())
                    ))

    def test_release_golden_ledger_fails_when_a_case_repeats_one_reference(self) -> None:
        method = "Golden.Tests.Cases.Compare"
        # Two declared references that collapse to one (project, method) key must not pass once for both.
        cases = {"twice-referenced": (("Golden.Tests", "Compare"), ("Golden.Tests", "Compare"))}
        categories = {"output-compared": list(cases)}
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            self.write_ci_trx(root / "Golden.Tests/results.trx", total=1, skipped=0, identities=(method,))
            with self.assertRaisesRegex(RuntimeError, "duplicate evidence reference.*twice-referenced"):
                MODULE.require_release_golden_results(root, cases, categories)
            ledger = json.loads((root / "release-golden-ledger.json").read_text(encoding="utf-8"))
            self.assertFalse(ledger["succeeded"])
            self.assertEqual(0, ledger["categories"]["output-compared"]["executedPassedCount"])

    def test_release_golden_keeps_full_solution_build_but_skips_exact_source_ci_prebuild_checks(self) -> None:
        projects = (
            MODULE.CiDotnetProject(
                "tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj"
            ),
            MODULE.CiDotnetProject(
                "tests/NvtFwCombiner.GoldenRegression.Tests/"
                "NvtFwCombiner.GoldenRegression.Tests.csproj"
            ),
        )
        cases = {"certified-case": (("NvtFwCombiner.GoldenRegression.Tests", "Compare"),)}
        categories = {"output-compared": list(cases)}
        with tempfile.TemporaryDirectory() as temporary:
            coverage = Path(temporary)
            with (
                patch.object(MODULE, "release_golden_plan", return_value=(projects, cases, categories)),
                patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
                patch.object(MODULE, "reset_coverage_directory", return_value=coverage),
                patch.object(MODULE, "dotnet_batch_environment", return_value={}),
                patch.object(MODULE, "run_dotnet_build_plan") as full_solution_build,
                patch.object(MODULE, "collect_local_dotnet_coverage") as collect,
                patch.object(MODULE, "require_release_golden_results") as require_results,
                patch.object(MODULE, "cleanup_dotnet_batch"),
            ):
                MODULE.verify_dotnet(release_golden=True)

        full_solution_build.assert_called_once_with(
            "dotnet", environment={}, log_path=None, include_prebuild_checks=False
        )
        self.assertEqual(projects, collect.call_args.kwargs["projects"])
        self.assertFalse(collect.call_args.kwargs["collect_coverage"])
        require_results.assert_called_once_with(coverage, cases, categories, run_failure=None)

    def test_release_golden_build_plan_keeps_sdk_restore_and_full_solution_release_build(self) -> None:
        with (
            patch.object(MODULE, "run") as run_command,
            patch.object(MODULE, "run_locked_solution_restore") as restore,
            patch.object(MODULE, "run_dotnet_commands") as run_commands,
        ):
            MODULE.run_dotnet_build_plan(
                "dotnet",
                environment={"PATH": "test"},
                log_path=None,
                include_prebuild_checks=False,
            )

        run_command.assert_called_once_with(
            ["dotnet", "--version"], environment={"PATH": "test"}, log_path=None
        )
        restore.assert_called_once()
        run_commands.assert_called_once_with(
            (["dotnet", "build", str(MODULE.SOLUTION), "-c", "Release", "--no-restore"],),
            environment={"PATH": "test"},
            log_path=None,
        )

    def test_release_golden_vstest_keeps_trx_but_omits_coverlet_transport(self) -> None:
        command = MODULE.local_dotnet_vstest_command(
            "dotnet",
            ROOT / "tests/NvtFwCombiner.Bootstrap.Tests/bin/Release/net10.0/"
            "NvtFwCombiner.Bootstrap.Tests.dll",
            None,
            ROOT / "artifacts/test-release-golden-results",
        )

        self.assertEqual(["dotnet", "vstest"], command[:2])
        self.assertIn("--Logger:trx;LogFileName=test-results.trx", command)
        self.assertFalse(any(item.startswith("--TestAdapterPath:") for item in command))
        self.assertNotIn("--Collect:XPlat Code Coverage", command)
        self.assertFalse(any(item.startswith("DataCollectionRunSettings.") for item in command))
        self.assertFalse(any("TestCaseFilter" in item for item in command))

    def test_ci_python_shard_uses_one_existing_isolated_lane(self) -> None:
        for shard in (*(name for name, _ in MODULE.REPOSITORY_SCRIPT_TEST_SHARDS), "python"):
            with self.subTest(shard=shard), patch.object(MODULE, "run_selected_lanes") as run_selected:
                result = MODULE.execute_verification(
                    MODULE.parse_args(["--ci-python-shard", shard])
                )
                self.assertEqual(0, result)
                lanes = run_selected.call_args.args[0]
                self.assertEqual(1, len(lanes))
                self.assertEqual(shard, lanes[0].name)
                self.assertTrue(lanes[0].isolate_action)
                self.assertEqual(1, run_selected.call_args.kwargs["jobs"])
                self.assertEqual(
                    MODULE.DEFAULT_LANE_TIMEOUT_SECONDS,
                    run_selected.call_args.kwargs["lane_timeout_seconds"],
                )
                # Only the repository-script shards get the longer hosted-runner budget.
                self.assertEqual(
                    None if shard == "python" else MODULE.CI_REPOSITORY_SCRIPT_LANE_TIMEOUT_SECONDS,
                    lanes[0].timeout_seconds,
                )

    def test_ci_python_shards_reject_incomplete_inventory_before_execution(self) -> None:
        for shard in (*(name for name, _ in MODULE.REPOSITORY_SCRIPT_TEST_SHARDS), "python"):
            with (
                self.subTest(shard=shard),
                patch.object(MODULE, "repository_script_test_shards",
                             side_effect=RuntimeError("unassigned test_new.py")),
                patch.object(MODULE, "run_selected_lanes") as run_selected,
                contextlib.redirect_stderr(io.StringIO()),
            ):
                self.assertEqual(1, MODULE.execute_verification(
                    MODULE.parse_args(["--ci-python-shard", shard])
                ))
                run_selected.assert_not_called()
        with contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit):
            MODULE.parse_args(["--ci-python-shard", "unrecognized"])

    def test_ci_python_shard_rejects_public_and_other_ci_modes(self) -> None:
        for flag in (
            "--all",
            "--skip-python",
            "--skip-dotnet",
            "--skip-structure",
            "--structure-only",
            "--internal-lane=python",
            "--ci-dotnet-build",
            "--ci-dotnet-test-shard=core",
            "--ci-dotnet-finalize=artifacts/evidence",
            "--release-golden",
            "--jobs=1",
            "--lane-timeout-seconds=60",
        ):
            with self.subTest(flag=flag):
                with self.assertRaisesRegex(SystemExit, "CI modes cannot be combined"):
                    MODULE.execute_verification(
                        MODULE.parse_args(["--ci-python-shard", "python", flag])
                    )

    def test_release_results_without_coverage_still_reconcile_trx_and_discovery(self) -> None:
        project = MODULE.CiDotnetProject("tests/Probe/Probe.Tests.csproj")
        with tempfile.TemporaryDirectory() as temporary:
            results = Path(temporary)
            discovery = results / "discovered-tests.txt"
            self.write_vstest_discovery(discovery, 3)
            trx = results / "test-results.trx"
            self.write_ci_trx(trx, total=3, skipped=0)
            MODULE.require_local_dotnet_project_evidence(
                project, results, discovery, require_coverage=False
            )
            with self.assertRaisesRegex(RuntimeError, "paired coverage"):
                MODULE.require_local_dotnet_project_evidence(project, results, discovery)
            for total, skipped in ((2, 0), (3, 1)):
                with self.subTest(total=total, skipped=skipped), self.assertRaises(RuntimeError):
                    self.write_ci_trx(trx, total=total, skipped=skipped)
                    MODULE.require_local_dotnet_project_evidence(
                        project, results, discovery, require_coverage=False
                    )
            self.write_ci_trx(trx, total=3, skipped=0)
            self.write_ci_trx(results / "extra.trx", total=3, skipped=0)
            with self.assertRaisesRegex(RuntimeError, "exactly one TRX"):
                MODULE.require_local_dotnet_project_evidence(
                    project, results, discovery, require_coverage=False
                )
            trx.unlink()
            (results / "extra.trx").unlink()
            with self.assertRaisesRegex(RuntimeError, "exactly one TRX"):
                MODULE.require_local_dotnet_project_evidence(
                    project, results, discovery, require_coverage=False
                )

    def test_release_collection_omits_adapter_but_preserves_freshness_and_cleanup(self) -> None:
        project = MODULE.CiDotnetProject("tests/Probe/Probe.Tests.csproj")
        stage = MagicMock(spec=MODULE.LocalDotnetCoverageStage)
        stage.project = project
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            work = root / "work"
            results = root / "results"
            with (
                patch.object(MODULE, "prepare_local_dotnet_coverage_stage", return_value=stage),
                patch.object(MODULE, "resolve_coverlet_adapter_path") as adapter,
                patch.object(MODULE, "run_local_dotnet_coverage_project") as run_project,
                patch.object(MODULE, "require_local_dotnet_sources_unchanged") as freshness,
                patch.object(MODULE, "verify_coverage") as coverage,
            ):
                MODULE.collect_local_dotnet_coverage(
                    "dotnet", results, work, {}, None,
                    repository_root=root, projects=(project,), collect_coverage=False,
                )
                adapter.assert_not_called()
                coverage.assert_not_called()
                self.assertEqual((stage, "dotnet", None, {}), run_project.call_args.args[:4])
                freshness.assert_called_once_with([stage], root, root)
                self.assertFalse(work.exists())
                with self.assertRaisesRegex(ValueError, "requires coverage"):
                    MODULE.collect_local_dotnet_coverage(
                        "dotnet", results, work, {}, None,
                        repository_root=root, collect_coverage=False,
                    )
                run_project.reset_mock()
                MODULE.collect_local_dotnet_coverage(
                    "dotnet", results, work, {}, None,
                    repository_root=root, projects=(project,), collect_coverage=False,
                    test_case_filters={project.name: "FullyQualifiedName~.Compare"},
                )
                self.assertEqual(
                    {"test_case_filter": "FullyQualifiedName~.Compare"},
                    run_project.call_args.kwargs,
                )
                with self.assertRaisesRegex(ValueError, "cannot filter"):
                    MODULE.collect_local_dotnet_coverage(
                        "dotnet", results, work, {}, None, repository_root=root,
                        test_case_filters={project.name: "FullyQualifiedName~.Compare"},
                    )

    def test_release_golden_filters_name_only_the_canonical_evidence_methods(self) -> None:
        with patch.object(MODULE, "current_dotnet_producer_platform", return_value="windows"):
            _projects, cases, _categories = MODULE.release_golden_plan()
        filters = MODULE.release_golden_test_filters(cases)
        expected: dict[str, set[str]] = {}
        for refs in cases.values():
            for project, symbol in refs:
                expected.setdefault(project, set()).add(f"FullyQualifiedName~.{symbol}")
        self.assertEqual(
            {"NvtFwCombiner.Bootstrap.Tests", "NvtFwCombiner.GoldenRegression.Tests"},
            set(filters),
        )
        self.assertEqual(expected, {project: set(value.split("|")) for project, value in filters.items()})
        for symbol in ("Compare(caseId)", "Compare|Other", "Golden.Compare", ""):
            with self.subTest(symbol=symbol), self.assertRaisesRegex(RuntimeError, "one method name"):
                MODULE.release_golden_test_filters({"case": (("Golden.Tests", symbol),)})

    def test_filtered_project_run_reconciles_selected_tests_and_their_approved_skips(self) -> None:
        project = MODULE.CiDotnetProject("tests/Probe/Probe.Tests.csproj")
        complete = ("Probe.Tests.Case0", "Probe.Tests.Case1", "Probe.Tests.Case2", "Probe.Tests.Other")
        selected = ("Probe.Tests.Case0", "Probe.Tests.Case2")
        commands: list[list[str]] = []
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            stage = MagicMock(spec=MODULE.LocalDotnetCoverageStage)
            stage.project = project
            stage.test_assembly = root / "Probe.Tests.dll"
            stage.discovery_report = root / "discovered-tests.txt"
            stage.results_directory = root / "results"

            def fake_run(command: list[str], *, environment: object, log_path: Path) -> None:
                commands.append(command)
                filtered = any(part.startswith("--TestCaseFilter:") for part in command)
                if "--ListTests" in command:
                    self.write_vstest_discovery(log_path, selected if filtered else complete)
                else:
                    self.write_ci_trx(
                        stage.results_directory / "test-results.trx", total=2, skipped=1,
                        identities=selected, outcomes=("Passed", "NotExecuted"),
                    )

            approved = Counter({"Probe.Tests.Case2": 1, "Probe.Tests.Other": 1})
            with (
                patch.object(MODULE, "run", side_effect=fake_run),
                patch.object(MODULE, "approved_platform_skip_identities", return_value=approved),
            ):
                MODULE.run_local_dotnet_coverage_project(
                    stage, "dotnet", None, {}, None,
                    test_case_filter="FullyQualifiedName~.Case0|FullyQualifiedName~.Case2",
                )
            self.assertEqual(3, len(commands))
            self.assertNotIn("--TestCaseFilter", " ".join(commands[0]))
            for command in commands[1:]:
                self.assertIn(
                    "--TestCaseFilter:FullyQualifiedName~.Case0|FullyQualifiedName~.Case2", command,
                )
            missing = Counter({"Probe.Tests.Absent": 1})
            commands.clear()
            with (
                patch.object(MODULE, "run", side_effect=fake_run),
                patch.object(MODULE, "approved_platform_skip_identities", return_value=missing),
                self.assertRaisesRegex(RuntimeError, "missing from the complete discovery"),
            ):
                MODULE.run_local_dotnet_coverage_project(
                    stage, "dotnet", None, {}, None,
                    test_case_filter="FullyQualifiedName~.Case0|FullyQualifiedName~.Case2",
                )
            self.assertEqual(2, len(commands))  # Fails before execution.

    def test_release_golden_run_keeps_test_output_off_the_public_log(self) -> None:
        secret = "DE-AD-BE-EF-13-37"
        method = "Probe.Tests.Cases.CompareGolden"
        identity = f'{method}(caseId: "{secret}")'
        trx = (
            '<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results>'
            f"<UnitTestResult testName='{identity}' outcome='Failed'><Output><ErrorInfo>"
            f"<Message>expected {secret}</Message></ErrorInfo></Output></UnitTestResult>"
            "</Results></TestRun>"
        )
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            stage = MagicMock(spec=MODULE.LocalDotnetCoverageStage)
            stage.project = MODULE.CiDotnetProject("tests/Probe/Probe.Tests.csproj")
            stage.test_assembly = root / "Probe.Tests.dll"
            stage.discovery_report = root / "discovered-tests.txt"
            stage.results_directory = root / "results"
            stage.results_directory.mkdir()

            def fake_run(command: list[str], *, environment: object, log_path: Path) -> None:
                if "--ListTests" in command:
                    self.write_vstest_discovery(log_path, (method,))
                    return
                log_path.write_text(f"Assert.Equal() failed: {secret}\n", encoding="utf-8")
                (stage.results_directory / "test-results.trx").write_text(trx, encoding="utf-8")
                raise subprocess.CalledProcessError(1, command)

            def lane_action(log_path: Path | None) -> None:
                MODULE.run_local_dotnet_coverage_project(
                    stage, "dotnet", None, {}, log_path,
                    test_case_filter="FullyQualifiedName~.CompareGolden",
                )

            # Only the hosted log is public. A re-run stays quiet; a local run prints all.
            for actions, attempt, public in (
                ("true", "1", True), ("true", "2", True), ("", "1", False),
            ):
                output = io.StringIO()
                with (
                    self.subTest(actions=actions, attempt=attempt),
                    patch.dict(os.environ, {"GITHUB_ACTIONS": actions, "GITHUB_RUN_ATTEMPT": attempt}),
                    patch.object(MODULE, "run", side_effect=fake_run),
                    patch.object(MODULE, "ci_partition_approved_skips"),
                    contextlib.redirect_stdout(output),
                ):
                    results = MODULE.run_lanes(
                        (MODULE.VerificationLane("Probe.Tests", lane_action),),
                        jobs=1,
                        log_directory=root / f"logs-{actions}-{attempt}",
                    )
                    MODULE.report_lane_results(results)
                    self.assertFalse(results[0].succeeded)
                    self.assertIn("Probe.Tests=FAIL", output.getvalue())
                    self.assertEqual(not public, secret in output.getvalue())
                    if public:
                        self.assertIn(f"Failed tests: 1\n  {method} (1)", output.getvalue())

    TEST_SESSION_ENVIRONMENT_VARIABLES = (
        "NFC_TEST_AREA_ROOT",
        "NFC_TEST_SESSION_ROOT",
        "NFC_TEST_REPOSITORY_ROOT",
        "GITHUB_ACTIONS",
        "RUNNER_TEMP",
        "TEMP",
        "TMP",
        "TMPDIR",
        "DOTNET_BUNDLE_EXTRACT_BASE_DIR",
        "RUFF_CACHE_DIR",
        "PYTHONPYCACHEPREFIX",
    )

    def test_ci_dotnet_verifier_contract_rejects_legacy_project_execution(self) -> None:
        verifier = SCRIPT.read_text(encoding="utf-8")
        errors: list[str] = []
        REPOSITORY_VALIDATOR.validate_ci_dotnet_verifier_contract(verifier, errors)
        self.assertEqual([], errors)

        for marker in (
            "def ci_bootstrap_partition(",
            "def require_ci_bootstrap_discovery(",
            "def discover_ci_ui_partition(",
            "CI_UI_PARTS",
            "CI shards do not cover every discovered test exactly once",
        ):
            with self.subTest(removed=marker):
                errors = []
                REPOSITORY_VALIDATOR.validate_ci_dotnet_verifier_contract(
                    verifier.replace(marker, ""),
                    errors,
                )
                self.assertTrue(
                    any("shared partition proof" in error for error in errors),
                    errors,
                )

        for marker in (
            "def ci_dotnet_test_command(",
            '"--collect:XPlat Code Coverage",',
            '"--results-directory",',
        ):
            with self.subTest(marker=marker):
                errors = []
                REPOSITORY_VALIDATOR.validate_ci_dotnet_verifier_contract(
                    f"{verifier}\n{marker}\n",
                    errors,
                )
                self.assertTrue(
                    any("obsolete project-level" in error for error in errors),
                    errors,
                )

    @contextlib.contextmanager
    def verifier_environment(self, **values: str):
        previous = {
            name: os.environ.get(name)
            for name in self.TEST_SESSION_ENVIRONMENT_VARIABLES
        }
        try:
            for name in self.TEST_SESSION_ENVIRONMENT_VARIABLES:
                os.environ.pop(name, None)
            os.environ.update(values)
            yield
        finally:
            for name in self.TEST_SESSION_ENVIRONMENT_VARIABLES:
                os.environ.pop(name, None)
            for name, value in previous.items():
                if value is not None:
                    os.environ[name] = value

    @contextlib.contextmanager
    def nested_public_verifier_invocation(self):
        inherited = os.environ.pop("NFC_TEST_SESSION_ROOT", None)
        try:
            yield
        finally:
            if inherited is not None:
                os.environ["NFC_TEST_SESSION_ROOT"] = inherited

    @staticmethod
    def timeout_after_file_exists(path: Path, timeout_seconds: float = 0.2):
        def wait_for_file(_requested_timeout: float | None = None) -> float:
            deadline = time.monotonic() + 5
            while time.monotonic() < deadline:
                if path.exists():
                    return timeout_seconds
                time.sleep(0.01)
            raise AssertionError(
                f"timed out waiting for child readiness marker: {path}"
            )

        return wait_for_file

    @staticmethod
    def write_ci_trx(
        path: Path,
        *,
        total: int,
        skipped: int,
        identities: tuple[str, ...] | None = None,
        outcomes: tuple[str, ...] | None = None,
        error_messages: dict[str, str] | None = None,
    ) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        identities = identities or tuple(
            f"Probe.Tests.Case{index}" for index in range(total)
        )
        outcomes = outcomes or (
            *("Passed" for _ in range(total - skipped)),
            *("NotExecuted" for _ in range(skipped)),
        )
        if len(identities) != total or len(outcomes) != total:
            raise AssertionError("TRX fixture identities/outcomes must match total")
        if outcomes.count("NotExecuted") != skipped:
            raise AssertionError("TRX fixture skipped count must match outcomes")
        passed = outcomes.count("Passed")
        failed = outcomes.count("Failed")
        root = MODULE.ET.Element(
            "TestRun",
            xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010",
        )
        results = MODULE.ET.SubElement(root, "Results")
        for identity, outcome in zip(identities, outcomes, strict=True):
            result = MODULE.ET.SubElement(
                results,
                "UnitTestResult",
                testName=identity,
                outcome=outcome,
            )
            if error_messages and identity in error_messages:
                error_info = MODULE.ET.SubElement(
                    MODULE.ET.SubElement(result, "Output"), "ErrorInfo"
                )
                MODULE.ET.SubElement(error_info, "Message").text = error_messages[
                    identity
                ]
        summary = MODULE.ET.SubElement(root, "ResultSummary")
        MODULE.ET.SubElement(
            summary,
            "Counters",
            total=str(total),
            executed=str(passed + failed),
            passed=str(passed),
            failed=str(failed),
            notExecuted=str(skipped),
        )
        MODULE.ET.ElementTree(root).write(path, encoding="utf-8", xml_declaration=True)

    @staticmethod
    def write_ci_manifest(path: Path, document: dict[str, object]) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(
            json.dumps(document, indent=2, sort_keys=True) + "\n",
            encoding="utf-8",
        )

    @staticmethod
    def write_vstest_discovery(path: Path, total: int | tuple[str, ...]) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        identities = (
            tuple(f"Probe.Tests.Case{index}" for index in range(total))
            if isinstance(total, int)
            else total
        )
        path.write_text(
            "VSTest test discovery\n"
            + "\n".join(f"    {identity}" for identity in identities)
            + "\n",
            encoding="utf-8",
        )

    @staticmethod
    def write_ci_coverage_pair(
        report_root: Path,
        json_document: dict[str, object],
        *,
        source_roots: tuple[str, ...] = (),
        class_filenames: tuple[str | None, ...] = (),
    ) -> tuple[Path, Path]:
        report_root.mkdir(parents=True, exist_ok=True)
        json_report = report_root / "coverage.json"
        json_report.write_text(json.dumps(json_document), encoding="utf-8")
        coverage = MODULE.ET.Element("coverage")
        sources = MODULE.ET.SubElement(coverage, "sources")
        for source_root in source_roots:
            MODULE.ET.SubElement(sources, "source").text = source_root
        packages = MODULE.ET.SubElement(coverage, "packages")
        classes = MODULE.ET.SubElement(
            MODULE.ET.SubElement(packages, "package"),
            "classes",
        )
        for index, filename in enumerate(class_filenames):
            attributes = {"name": f"Probe{index}"}
            if filename is not None:
                attributes["filename"] = filename
            MODULE.ET.SubElement(classes, "class", attributes)
        cobertura_report = report_root / "coverage.cobertura.xml"
        MODULE.ET.ElementTree(coverage).write(
            cobertura_report,
            encoding="utf-8",
            xml_declaration=True,
        )
        return json_report, cobertura_report

    CI_RUN_ID = "36115221320"

    @staticmethod
    def ci_artifact_root(download_root: Path, owner: str, attempt: int = 1) -> Path:
        return download_root / MODULE.ci_dotnet_evidence_artifact_name(owner, attempt)

    def ci_run_environment(self, source_sha: str, *, attempt: int = 1) -> dict[str, str]:
        return {
            "GITHUB_SHA": source_sha,
            "GITHUB_RUN_ID": self.CI_RUN_ID,
            "GITHUB_RUN_ATTEMPT": str(attempt),
        }

    def ci_finalizer_environment(
        self,
        source_sha: str,
        *,
        attempt: int = 1,
        build_result: str = "success",
        test_result: str = "success",
        download_outcome: str = "success",
    ) -> dict[str, str]:
        return {
            **self.ci_run_environment(source_sha, attempt=attempt),
            "NFC_CI_DOTNET_BUILD_RESULT": build_result,
            "NFC_CI_DOTNET_TEST_RESULT": test_result,
            "NFC_CI_DOTNET_DOWNLOAD_OUTCOME": download_outcome,
        }

    def stage_complete_ci_dotnet_evidence(
        self,
        download_root: Path,
        source_sha: str,
        *,
        golden_total: int = 3,
        attempt: int = 1,
        owners: tuple[str, ...] | None = None,
    ) -> None:
        sdk_version = "10.0.301"
        provenance = {"runId": self.CI_RUN_ID, "runAttempt": attempt}
        if owners is None or "build" in owners:
            build_root = self.ci_artifact_root(download_root, "build", attempt)
            build_log = build_root / "build/build.log"
            build_log.parent.mkdir(parents=True)
            build_log.write_text("build passed\n", encoding="utf-8")
            self.write_ci_manifest(
                build_root / "build/manifest.json",
                {
                    "schemaVersion": MODULE.CI_DOTNET_EVIDENCE_SCHEMA_VERSION,
                    "kind": "dotnet-build",
                    "sourceSha": source_sha,
                    **provenance,
                    "sdkVersion": sdk_version,
                    "success": True,
                    "files": {
                        "build/build.log": hashlib.sha256(
                            build_log.read_bytes()
                        ).hexdigest()
                    },
                },
            )
        for shard, projects in MODULE.CI_DOTNET_SHARDS.items():
            if owners is not None and shard not in owners:
                continue
            artifact_root = self.ci_artifact_root(download_root, shard, attempt)
            shard_root = artifact_root / "shards" / shard
            shard_log = shard_root / "shard.log"
            shard_log.parent.mkdir(parents=True)
            shard_log.write_text(f"{shard} passed\n", encoding="utf-8")
            files = {
                shard_log.relative_to(artifact_root).as_posix(): hashlib.sha256(
                    shard_log.read_bytes()
                ).hexdigest()
            }
            rows: list[dict[str, object]] = []
            for project in projects:
                total = (
                    golden_total
                    if project.name == "NvtFwCombiner.GoldenRegression.Tests"
                    else 3
                )
                identities = tuple(
                    f"Probe.Tests.Case{index}" for index in range(total)
                )
                partition_cases = self.ci_ui_cases() if shard in MODULE.CI_UI_PARTS else self.ci_bootstrap_cases()
                if MODULE.ci_dotnet_filter(shard) is not None:
                    identities = tuple(
                        case for case in partition_cases
                        if self.partition_filter_selects(MODULE.ci_dotnet_filter(shard), case)
                    )
                    total = len(identities)
                skipped = 0
                result_root = shard_root / "results" / project.name / "attempt-1"
                discovery = result_root / "discovered-tests.txt"
                trx = result_root / "test-results.trx"
                coverage_root = result_root / "coverage"
                coverage_json = coverage_root / "coverage.json"
                cobertura = coverage_root / "coverage.cobertura.xml"
                self.write_vstest_discovery(discovery, identities)
                partition_paths = ()
                if MODULE.ci_dotnet_filter(shard) is not None:
                    unfiltered = result_root / "unfiltered-tests.txt"
                    names = result_root / "unfiltered-fqn.txt"
                    self.write_vstest_discovery(unfiltered, partition_cases)
                    names.write_text("\n".join(MODULE.canonical_vstest_identity(case) for case in partition_cases) + "\n", encoding="utf-8")
                    partition_paths = (unfiltered, names)
                    if shard in MODULE.CI_UI_PARTS:
                        selected_names = result_root / "discovered-fqn.txt"
                        selected_names.write_text("\n".join(MODULE.canonical_vstest_identity(case) for case in identities) + "\n", encoding="utf-8")
                        partition_paths = (*partition_paths, selected_names)
                self.write_ci_trx(
                    trx,
                    total=total,
                    skipped=skipped,
                    identities=identities,
                )
                if shard in MODULE.CI_UI_PARTS:
                    self.write_partition_trx(trx, identities)
                coverage_root.mkdir()
                coverage_json.write_text("{}\n", encoding="utf-8")
                cobertura.write_text("<coverage />\n", encoding="utf-8")
                attempt_log = result_root / "attempt.log"
                attempt_log.write_text("test passed\n", encoding="utf-8")
                evidence_paths = (discovery, trx, coverage_json, cobertura, attempt_log, *partition_paths)
                for evidence in evidence_paths:
                    relative = evidence.relative_to(artifact_root).as_posix()
                    files[relative] = hashlib.sha256(evidence.read_bytes()).hexdigest()
                rows.append(
                    {
                        "relativePath": project.relative_path,
                        "total": total,
                        "passed": total - skipped,
                        "failed": 0,
                        "skipped": skipped,
                        "testAssemblySha256": "a" * 64,
                        "attemptLog": attempt_log.relative_to(artifact_root).as_posix(),
                        "retry": None,
                        "discovery": discovery.relative_to(artifact_root).as_posix(),
                        "trx": trx.relative_to(artifact_root).as_posix(),
                        "coverageJson": coverage_json.relative_to(
                            artifact_root
                        ).as_posix(),
                        "coverageCobertura": cobertura.relative_to(
                            artifact_root
                        ).as_posix(),
                    }
                )
            self.write_ci_manifest(
                shard_root / "manifest.json",
                {
                    "schemaVersion": MODULE.CI_DOTNET_EVIDENCE_SCHEMA_VERSION,
                    "kind": "dotnet-test-shard",
                    "sourceSha": source_sha,
                    **provenance,
                    "sdkVersion": sdk_version,
                    "success": True,
                    "shard": shard,
                    "producerPlatform": "windows",
                    "projects": rows,
                    "flakyTests": [],
                    "files": files,
                },
            )

    def test_full_plan_assigns_each_verification_owner_once(self) -> None:
        lanes = MODULE.selected_lanes(MODULE.parse_args(["--all"]))

        self.assertEqual(
            [
                "structure",
                "repository-scripts-a-g",
                "repository-scripts-h-q",
                "repository-scripts-r",
                "repository-scripts-s-z",
                "python",
                "dotnet",
            ],
            [lane.name for lane in lanes],
        )
        self.assertEqual(len(lanes), len({lane.name for lane in lanes}))
        self.assertTrue(all(lane.isolate_action for lane in lanes))

    def test_repository_script_shards_partition_discovery_is_exhaustive_and_fail_closed(
        self,
    ) -> None:
        shards = MODULE.repository_script_test_shards()
        test_paths = tuple(
            sorted(MODULE.REPOSITORY_SCRIPT_TESTS.rglob("test_*.py"))
        )
        matches = {
            path.relative_to(MODULE.REPOSITORY_SCRIPT_TESTS).as_posix(): tuple(
                name for name, pattern in shards if fnmatch(path.name, pattern)
            )
            for path in test_paths
        }

        self.assertEqual(
            [
                "repository-scripts-a-g",
                "repository-scripts-h-q",
                "repository-scripts-r",
                "repository-scripts-s-z",
            ],
            [name for name, _pattern in shards],
        )
        self.assertTrue(test_paths)
        self.assertTrue(all(len(names) == 1 for names in matches.values()), matches)
        self.assertEqual(
            {
                path.relative_to(MODULE.REPOSITORY_SCRIPT_TESTS).as_posix()
                for path in test_paths
            },
            {path for path, names in matches.items() if len(names) == 1},
        )
        with tempfile.TemporaryDirectory() as temporary:
            shard_root = Path(temporary)
            nested = shard_root / "nested"
            nested.mkdir()
            (nested / "test_agent_future.py").touch()
            with (
                patch.object(MODULE, "REPOSITORY_SCRIPT_TESTS", shard_root),
                self.assertRaisesRegex(
                    RuntimeError,
                    r"nested/test_agent_future.py=unsupported nesting",
                ),
            ):
                MODULE.repository_script_test_shards()

            (nested / "test_agent_future.py").unlink()
            (shard_root / "test_agent-future.py").touch()
            with (
                patch.object(MODULE, "REPOSITORY_SCRIPT_TESTS", shard_root),
                self.assertRaisesRegex(
                    RuntimeError,
                    r"test_agent-future.py=invalid module filename",
                ),
            ):
                MODULE.repository_script_test_shards()

            (shard_root / "test_agent-future.py").unlink()
            (shard_root / "test_0_future.py").touch()
            with (
                patch.object(MODULE, "REPOSITORY_SCRIPT_TESTS", shard_root),
                self.assertRaisesRegex(RuntimeError, r"test_0_future.py=<none>"),
            ):
                MODULE.repository_script_test_shards()

            (shard_root / "test_0_future.py").unlink()
            (shard_root / "test_agent_future.py").touch()
            with (
                patch.object(MODULE, "REPOSITORY_SCRIPT_TESTS", shard_root),
                patch.object(
                    MODULE,
                    "REPOSITORY_SCRIPT_TEST_SHARDS",
                    (("first", "test_*.py"), ("second", "test_a*.py")),
                ),
                self.assertRaisesRegex(
                    RuntimeError, r"test_agent_future.py=first,second"
                ),
            ):
                MODULE.repository_script_test_shards()

    def test_split_repository_script_shards_preserve_original_a_q_files(self) -> None:
        shards = MODULE.repository_script_test_shards()
        split = tuple(
            (name, pattern)
            for name, pattern in shards
            if name not in {"repository-scripts-r", "repository-scripts-s-z"}
        )
        self.assertEqual(2, len(split))
        original = {
            path.name
            for path in MODULE.REPOSITORY_SCRIPT_TESTS.glob("test_*.py")
            if fnmatch(path.name, "test_[a-q]*.py")
        }
        assignments = {
            path.name: tuple(
                name for name, pattern in split if fnmatch(path.name, pattern)
            )
            for path in MODULE.REPOSITORY_SCRIPT_TESTS.glob("test_*.py")
        }
        self.assertEqual(
            original, {name for name, owners in assignments.items() if owners}
        )
        self.assertTrue(all(len(assignments[name]) == 1 for name in original))

    def test_local_full_pool_restores_before_postchecks_and_runs_tests_without_waiting_for_structure(self) -> None:
        for structure_fails in (False, True):
            with self.subTest(structure_fails=structure_fails):
                restored = threading.Event()
                built = threading.Event()
                python_finished = threading.Event()
                structure_finished = threading.Event()
                observations = []

                def restore(*_args, **_kwargs):
                    restored.set()

                def build(*_args, **_kwargs):
                    self.assertTrue(restored.is_set())
                    built.set()

                def postchecks(_log):
                    self.assertTrue(restored.is_set(), "postchecks overlapped restore")
                    self.assertTrue(python_finished.wait(3), "Python waited for structure")
                    structure_finished.set()
                    if structure_fails:
                        raise RuntimeError("structure probe")

                def isolated(name, log):
                    if name in ("structure", "structure-postchecks"):
                        postchecks(log)
                    else:
                        self.assertTrue(built.is_set(), f"{name} preceded build")
                        if name == "python":
                            observations.append(structure_finished.is_set())
                            python_finished.set()

                with (
                    patch.dict(os.environ, {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""}),
                    patch.object(MODULE, "verify_structure_sync", create=True),
                    patch.object(MODULE, "verify_structure_postchecks", side_effect=postchecks, create=True),
                    patch.object(MODULE, "run_dotnet_restore_plan", side_effect=restore, create=True),
                    patch.object(MODULE, "run_dotnet_post_restore_build_plan", side_effect=build, create=True),
                    patch.object(MODULE, "run_dotnet_build_plan", side_effect=lambda *_args, **_kwargs: (restore(), build())),
                    patch.object(MODULE, "resolve_dotnet", return_value="selected-dotnet"),
                    patch.object(MODULE, "local_repository_script_lanes", return_value=()),
                    patch.object(MODULE, "run_isolated_lane", side_effect=isolated),
                    patch.object(MODULE, "cleanup_dotnet_batch") as cleanup,
                    contextlib.redirect_stdout(io.StringIO()),
                    contextlib.redirect_stderr(io.StringIO()),
                ):
                    result = MODULE.execute_verification(MODULE.parse_args(["--all"]))
                self.assertEqual(int(structure_fails), result)
                self.assertEqual([False], observations)
                cleanup.assert_called_once()

    def test_local_builder_and_coverage_each_inherit_requested_lane_deadline(self) -> None:
        clock = [100.0]
        deadlines = []

        def build(*_args, **_kwargs):
            deadlines.append(MODULE.LANE_DEADLINE.get())
            clock[0] += 57

        def isolated(name, _log):
            if name == "dotnet-coverage":
                deadlines.append(MODULE.LANE_DEADLINE.get())
                self.assertEqual(60, MODULE.remaining_timeout())
                clock[0] += 4

        with (
            patch.dict(os.environ, {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""}),
            patch.object(MODULE, "monotonic", side_effect=lambda: clock[0]),
            patch.object(MODULE, "resolve_dotnet", return_value="selected-dotnet"),
            patch.object(MODULE, "run_dotnet_restore_plan"),
            patch.object(MODULE, "run_dotnet_post_restore_build_plan", side_effect=build),
            patch.object(MODULE, "local_repository_script_lanes", return_value=()),
            patch.object(MODULE, "run_isolated_lane", side_effect=isolated),
            patch.object(MODULE, "cleanup_dotnet_batch") as cleanup,
            contextlib.redirect_stdout(io.StringIO()),
            contextlib.redirect_stderr(io.StringIO()),
        ):
            result = MODULE.execute_verification(MODULE.parse_args(
                ["--skip-structure", "--jobs=1", "--lane-timeout-seconds=60"]
            ))
        self.assertEqual(0, result)
        self.assertEqual([160.0, 217.0], deadlines)
        cleanup.assert_called_once()

    @contextlib.contextmanager
    def local_full_plan(self, *, scripts=(), isolated=None, restore=None, build=None):
        """Patch only the leaves of execute_verification's local full plan."""

        with (
            patch.dict(os.environ, {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""}),
            patch.object(MODULE, "resolve_dotnet", return_value="selected-dotnet"),
            patch.object(MODULE, "verify_structure_sync"),
            patch.object(MODULE, "run_dotnet_restore_plan", side_effect=restore) as restore_plan,
            patch.object(
                MODULE, "run_dotnet_post_restore_build_plan", side_effect=build
            ) as build_plan,
            patch.object(MODULE, "local_repository_script_lanes", return_value=scripts),
            patch.object(MODULE, "run_isolated_lane", side_effect=isolated),
            patch.object(MODULE, "cleanup_dotnet_batch") as cleanup,
        ):
            yield restore_plan, build_plan, cleanup

    def test_local_full_plan_overlaps_dotnet_coverage_with_script_lanes(self) -> None:
        barrier = threading.Barrier(2)
        met: list[str] = []

        def meet(name: str) -> None:
            barrier.wait(timeout=5)  # A serial schedule breaks the barrier.
            met.append(name)

        def isolated(name: str, _log: Path) -> None:
            if name == "dotnet-coverage":
                meet(name)

        with (
            self.local_full_plan(
                scripts=(MODULE.VerificationLane("script", lambda _log: meet("script")),),
                isolated=isolated,
            ) as (restore, build, cleanup),
            contextlib.redirect_stdout(io.StringIO()),
            contextlib.redirect_stderr(io.StringIO()),
        ):
            result = MODULE.execute_verification(MODULE.parse_args(["--skip-structure"]))

        self.assertEqual(0, result)
        self.assertCountEqual(["dotnet-coverage", "script"], met)
        self.assertEqual("selected-dotnet", restore.call_args.args[0])
        self.assertEqual("selected-dotnet", build.call_args.args[0])
        cleanup.assert_called_once()
        self.assertEqual("selected-dotnet", cleanup.call_args.args[0])

    def test_local_full_pool_counts_dotnet_against_jobs(self) -> None:
        for jobs in (3, 2):
            with self.subTest(jobs=jobs):
                lock = threading.Lock()
                starts: list[str] = []
                active: set[str] = set()
                maximum = 0
                together: list[set[str]] = []

                def snapshot() -> None:
                    with lock:
                        together.append(set(active))

                barrier = threading.Barrier(jobs, action=snapshot)

                def workload(name: str) -> None:
                    nonlocal maximum
                    with lock:
                        position = len(starts)
                        starts.append(name)
                        active.add(name)
                        maximum = max(maximum, len(active))
                    try:
                        if position < jobs:
                            barrier.wait(timeout=5)
                    finally:
                        with lock:
                            active.discard(name)

                scripts = tuple(
                    MODULE.VerificationLane(
                        f"script-{index}", lambda _log, i=index: workload(f"script-{i}")
                    )
                    for index in range(4)
                )
                with (
                    self.local_full_plan(
                        scripts=scripts, isolated=lambda name, _log: workload(name)
                    ),
                    contextlib.redirect_stdout(io.StringIO()),
                    contextlib.redirect_stderr(io.StringIO()),
                ):
                    result = MODULE.execute_verification(
                        MODULE.parse_args(["--skip-structure", f"--jobs={jobs}"])
                    )

                self.assertEqual(0, result)
                self.assertEqual(jobs, maximum)
                self.assertEqual(1, len(together))
                self.assertEqual(jobs, len(together[0]))
                self.assertIn("dotnet-coverage", together[0])
                self.assertCountEqual(
                    ["dotnet-coverage", *(f"script-{index}" for index in range(4)), "python"],
                    starts,
                )

    def test_local_full_pool_starts_no_lane_before_restore_and_build_finish(self) -> None:
        for failing in (None, "restore", "build"):
            with self.subTest(failing=failing):
                lock = threading.Lock()
                events: list[str] = []

                def record(event: str) -> None:
                    with lock:
                        events.append(event)

                def phase(name: str):
                    def action(*_args: object, **_kwargs: object) -> None:
                        if name == failing:
                            raise RuntimeError(f"{name} probe")
                        record(f"{name}-end")

                    return action

                with (
                    self.local_full_plan(
                        scripts=(
                            MODULE.VerificationLane("script", lambda _log: record("start:script")),
                        ),
                        isolated=lambda name, _log: record(f"start:{name}"),
                        restore=phase("restore"),
                        build=phase("build"),
                    ) as (_restore, _build, cleanup),
                    contextlib.redirect_stdout(io.StringIO()),
                    contextlib.redirect_stderr(io.StringIO()),
                ):
                    result = MODULE.execute_verification(MODULE.parse_args(["--all"]))

                self.assertEqual(0 if failing is None else 1, result)
                cleanup.assert_called_once()
                expected_prefix = {
                    None: ["restore-end", "build-end"],
                    "restore": [],
                    "build": ["restore-end"],
                }[failing]
                self.assertEqual(expected_prefix, events[:len(expected_prefix)])
                lane_starts = events[len(expected_prefix):]
                if failing is not None:
                    self.assertEqual([], lane_starts)
                else:
                    self.assertCountEqual(
                        ["start:dotnet-coverage", "start:structure-postchecks",
                         "start:script", "start:python"],
                        lane_starts,
                    )

    def test_local_full_pool_gives_only_dotnet_its_lane_budget(self) -> None:
        for flags, dotnet_budget, budget in (
            ([], MODULE.LOCAL_DOTNET_COVERAGE_LANE_TIMEOUT_SECONDS,
             MODULE.DEFAULT_LANE_TIMEOUT_SECONDS),
            (["--lane-timeout-seconds=60"], 60, 60),
            (["--lane-timeout-seconds=900"], 900, 900),
        ):
            with self.subTest(flags=flags):
                clock = [1000.0]
                budgets: dict[str, float] = {}

                def observe(name: str) -> None:
                    budgets[name] = MODULE.LANE_DEADLINE.get() - clock[0]
                    clock[0] += 10

                scripts = (
                    MODULE.VerificationLane(
                        "module-a", lambda _log: observe("module-a"), deadline_group="shard"
                    ),
                    MODULE.VerificationLane(
                        "module-b", lambda _log: observe("module-b"), deadline_group="shard"
                    ),
                )
                with (
                    self.local_full_plan(
                        scripts=scripts, isolated=lambda name, _log: observe(name)
                    ),
                    patch.object(MODULE, "monotonic", side_effect=lambda: clock[0]),
                    contextlib.redirect_stdout(io.StringIO()),
                    contextlib.redirect_stderr(io.StringIO()),
                ):
                    result = MODULE.execute_verification(
                        MODULE.parse_args(["--skip-structure", "--jobs=1", *flags])
                    )

                self.assertEqual(0, result)
                # The queued module keeps its shard's shared deadline, queue time included.
                self.assertEqual(
                    {"dotnet-coverage": dotnet_budget, "module-a": budget,
                     "module-b": budget - 10, "python": budget},
                    budgets,
                )

    def test_explicit_local_full_deadline_still_bounds_dotnet_coverage(self) -> None:
        for deadline in (60, 900):
            with self.subTest(deadline=deadline):
                calls: list[tuple[str, int]] = []

                def record_phase(lanes, *, jobs, lane_timeout_seconds):
                    del jobs
                    calls.append((lanes[0].name, lane_timeout_seconds))

                with (
                    patch.dict(os.environ, {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""}),
                    patch.object(MODULE, "run_selected_lanes", side_effect=record_phase),
                    patch.object(MODULE, "resolve_dotnet", return_value="selected-dotnet"),
                    patch.object(MODULE, "cleanup_dotnet_batch"),
                    contextlib.redirect_stdout(io.StringIO()),
                ):
                    self.assertEqual(0, MODULE.execute_verification(MODULE.parse_args(
                        ["--skip-structure", f"--lane-timeout-seconds={deadline}"]
                    )))

                self.assertEqual(deadline, dict(calls)["dotnet"])
                self.assertTrue(all(value == deadline for _, value in calls))

    def test_public_full_plan_stops_before_restore_when_structure_fails(self) -> None:
        calls: list[list[str]] = []

        def fail_structure(lanes, *, jobs, lane_timeout_seconds):
            del jobs, lane_timeout_seconds
            calls.append([lane.name for lane in lanes])
            raise RuntimeError("structure failed")

        with (
            patch.dict(
                os.environ,
                {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""},
                clear=False,
            ),
            patch.object(MODULE, "run_selected_lanes", side_effect=fail_structure),
            patch.object(MODULE, "resolve_dotnet", return_value="selected-dotnet"),
            patch.object(MODULE, "cleanup_dotnet_batch"),
            contextlib.redirect_stdout(io.StringIO()),
            contextlib.redirect_stderr(io.StringIO()),
        ):
            result = MODULE.execute_verification(MODULE.parse_args(["--all"]))

        self.assertEqual(1, result)
        self.assertEqual([["structure-sync"]], calls)

    def test_local_full_pool_reports_and_fails_in_declaration_order(self) -> None:
        lock = threading.Lock()
        completed: list[str] = []
        others_finished = threading.Event()
        stdout = io.StringIO()
        stderr = io.StringIO()

        def finish(name: str, *, fail: bool = False) -> None:
            with lock:
                completed.append(name)
                if {"script", "python"} <= set(completed):
                    others_finished.set()
            if fail:
                raise RuntimeError(f"{name} failed")

        def isolated(name: str, _log: Path) -> None:
            if name == "dotnet-coverage":
                if not others_finished.wait(5):
                    raise AssertionError("the other lanes did not finish before .NET")
            finish(name, fail=True)

        with (
            self.local_full_plan(
                scripts=(MODULE.VerificationLane("script", lambda _log: finish("script")),),
                isolated=isolated,
            ) as (_restore, _build, cleanup),
            contextlib.redirect_stdout(stdout),
            contextlib.redirect_stderr(stderr),
        ):
            self.assertEqual(1, MODULE.execute_verification(
                MODULE.parse_args(["--skip-structure"])
            ))

        self.assertEqual("dotnet-coverage", completed[-1])
        self.assertIn("verification lanes failed: dotnet, python", stderr.getvalue())
        output = stdout.getvalue()
        headers = [output.index(f"=== {name} lane") for name in ("dotnet", "script", "python")]
        self.assertEqual(sorted(headers), headers)
        self.assertRegex(
            output,
            r"Verification lane summary: dotnet=FAIL \([0-9.]+s\), "
            r"script=PASS \([0-9.]+s\), python=FAIL \([0-9.]+s\)",
        )
        cleanup.assert_called_once()

    def test_public_build_or_pool_setup_failure_and_cancellation_still_cleanup(self) -> None:
        for phase in ("dotnet-restore", "dotnet-build", "dotnet"):
            for error in (RuntimeError("probe"), OSError("launch probe"), KeyboardInterrupt()):
                with self.subTest(phase=phase, error=type(error).__name__):
                    phases = []

                    def fail_phase(lanes, **_kwargs):
                        phases.append(lanes[0].name)
                        if lanes[0].name == phase:
                            raise error

                    with (
                        patch.dict(os.environ, {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""}),
                        patch.object(MODULE, "resolve_dotnet", return_value="selected-dotnet"),
                        patch.object(MODULE, "run_selected_lanes", side_effect=fail_phase),
                        patch.object(MODULE, "cleanup_dotnet_batch") as cleanup,
                        contextlib.redirect_stderr(io.StringIO()),
                    ):
                        args = MODULE.parse_args(["--skip-structure"])
                        if isinstance(error, (KeyboardInterrupt, OSError)):
                            with self.assertRaises(type(error)):
                                MODULE.execute_verification(args)
                        else:
                            self.assertEqual(1, MODULE.execute_verification(args))
                    expected_phases = ["dotnet-restore"]
                    if phase != "dotnet-restore":
                        expected_phases.append("dotnet-build")
                    if phase == "dotnet":
                        expected_phases.append("dotnet")
                    self.assertEqual(expected_phases, phases)
                    cleanup.assert_called_once()

    def test_coverage_child_launch_failure_stops_before_independent_lanes(self) -> None:
        stderr = io.StringIO()
        script = MagicMock()
        with (
            patch.dict(os.environ, {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""}),
            patch.object(MODULE, "resolve_dotnet", return_value="selected-dotnet"),
            patch.object(MODULE, "run_dotnet_restore_plan"),
            patch.object(MODULE, "run_dotnet_post_restore_build_plan"),
            patch.object(MODULE, "local_repository_script_lanes", return_value=(
                MODULE.VerificationLane("script", script),
            )),
            patch.object(MODULE, "start_owned_process",
                         side_effect=OSError("coverage child launch probe")) as launch,
            patch.object(MODULE, "cleanup_dotnet_batch") as cleanup,
            contextlib.redirect_stdout(io.StringIO()),
            contextlib.redirect_stderr(stderr),
        ):
            # The serial form; the pool form is the admission-latch test below.
            self.assertEqual(1, MODULE.execute_verification(
                MODULE.parse_args(["--skip-structure", "--jobs=1"])
            ))
        self.assertEqual(1, launch.call_count)
        script.assert_not_called()
        self.assertIn("coverage child launch probe", stderr.getvalue())
        cleanup.assert_called_once()

    def test_setup_failure_closes_lane_admission_before_later_lanes_start(self) -> None:
        lock = threading.Lock()
        attempts: list[tuple[str, bool]] = []
        blocked_started = threading.Event()
        queued_attempted = threading.Event()
        ran: list[str] = []
        cancellation_seen: list[bool] = []
        stderr = io.StringIO()
        real_admission = MODULE.LaneAdmission
        real_as_completed = MODULE.as_completed

        class ObservedAdmission(real_admission):
            def admit(self, name: str) -> bool:
                admitted = super().admit(name)
                with lock:
                    attempts.append((name, admitted))
                    if {"queued", "python"} <= {attempt for attempt, _ in attempts}:
                        queued_attempted.set()
                return admitted

        def blocked(_log: Path) -> None:
            blocked_started.set()
            cancellation_seen.append(MODULE.PROCESS_CANCELLATION_REQUESTED.is_set())
            if not queued_attempted.wait(5):
                raise AssertionError("queued lanes were never attempted")
            ran.append("blocked")

        def isolated(name: str, _log: Path) -> None:
            if name == "dotnet-coverage":
                if not blocked_started.wait(5):
                    raise AssertionError("the blocked lane was never admitted")
                raise OSError("coverage child launch probe")
            ran.append(name)

        def hold_main_thread(futures):
            if not queued_attempted.wait(5):
                raise AssertionError("queued lanes were never attempted")
            return real_as_completed(futures)

        with (
            self.local_full_plan(
                scripts=(
                    MODULE.VerificationLane("blocked", blocked),
                    MODULE.VerificationLane("queued", lambda _log: ran.append("queued")),
                ),
                isolated=isolated,
            ) as (_restore, _build, cleanup),
            patch.object(MODULE, "LaneAdmission", ObservedAdmission),
            patch.object(MODULE, "as_completed", side_effect=hold_main_thread),
            contextlib.redirect_stdout(io.StringIO()),
            contextlib.redirect_stderr(stderr),
        ):
            result = MODULE.execute_verification(
                MODULE.parse_args(["--skip-structure", "--jobs=2"])
            )

        self.assertEqual(1, result)
        self.assertEqual(["blocked"], ran)
        # Restore and build are earlier single-lane pools with their own latches.
        self.assertEqual(
            {("dotnet-restore", True), ("dotnet-build", True), ("dotnet", True),
             ("blocked", True), ("queued", False), ("python", False)},
            set(attempts),
        )
        self.assertEqual(6, len(attempts))
        self.assertIn("dotnet coverage child launch/setup failed", stderr.getvalue())
        self.assertIn("coverage child launch probe", stderr.getvalue())
        self.assertNotIn("verification lanes failed", stderr.getvalue())
        self.assertEqual([False], cancellation_seen)
        self.assertFalse(MODULE.PROCESS_CANCELLATION_REQUESTED.is_set())
        cleanup.assert_called_once()

    @staticmethod
    def process_ended(pid: int, timeout_seconds: float = 5) -> bool:
        """Wait for a process to end without signalling it."""

        if sys.platform == "win32":
            import ctypes
            from ctypes import wintypes

            kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
            kernel32.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
            kernel32.OpenProcess.restype = wintypes.HANDLE
            kernel32.WaitForSingleObject.argtypes = [wintypes.HANDLE, wintypes.DWORD]
            kernel32.WaitForSingleObject.restype = wintypes.DWORD
            kernel32.CloseHandle.argtypes = [wintypes.HANDLE]
            synchronize_and_query = 0x00100000 | 0x00001000
            handle = kernel32.OpenProcess(synchronize_and_query, False, pid)
            if not handle:
                return True
            try:
                return kernel32.WaitForSingleObject(handle, int(timeout_seconds * 1000)) == 0
            finally:
                kernel32.CloseHandle(handle)
        deadline = time.monotonic() + timeout_seconds
        while True:
            try:
                os.kill(pid, 0)
            except ProcessLookupError:
                return True
            if time.monotonic() >= deadline:
                return False
            time.sleep(0.05)

    def test_local_full_pool_interruption_terminates_the_coverage_tree_without_cleanup_child(
        self,
    ) -> None:
        for mode in ("ctrl-c", "sigterm"):
            with self.subTest(mode=mode), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                pid_files = (root / "child.pid", root / "grandchild.pid")
                grandchild = (
                    "import os, pathlib, time; "
                    f"pathlib.Path({str(pid_files[1])!r}).write_text(str(os.getpid())); "
                    "time.sleep(20)"
                )
                child = (
                    "import os, pathlib, subprocess, sys, time; "
                    f"pathlib.Path({str(pid_files[0])!r}).write_text(str(os.getpid())); "
                    f"subprocess.Popen([sys.executable, '-c', {grandchild!r}]); "
                    "time.sleep(20)"
                )
                spawned: list[list[str]] = []
                cleanup_cancellation: list[bool] = []
                real_start = MODULE.start_owned_process
                real_cleanup = MODULE.cleanup_dotnet_batch
                expected = (
                    KeyboardInterrupt if mode == "ctrl-c"
                    else MODULE.VerificationTerminationRequested
                )

                def start(command, **kwargs):
                    spawned.append(command)
                    return real_start(command, **kwargs)

                def isolated(name: str, log: Path) -> None:
                    if name == "dotnet-coverage":
                        MODULE.run([sys.executable, "-c", child], log_path=log)

                def script(_log: Path) -> None:
                    deadline = time.monotonic() + 10
                    while not MODULE.PROCESS_CANCELLATION_REQUESTED.is_set():
                        if time.monotonic() > deadline:
                            raise AssertionError("the blocked script lane was never cancelled")
                        time.sleep(0.01)

                def interrupt_after_ready(_futures):
                    deadline = time.monotonic() + 10
                    while not all(path.exists() and path.read_text() for path in pid_files):
                        if time.monotonic() > deadline:
                            raise AssertionError("the coverage child tree never became ready")
                        time.sleep(0.01)
                    if self.process_ended(int(pid_files[0].read_text()), 0):
                        raise AssertionError("the coverage child ended before the interruption")
                    if mode == "ctrl-c":
                        _thread.interrupt_main()
                    else:
                        signal.raise_signal(signal.SIGTERM)
                    deadline = time.monotonic() + 5
                    while time.monotonic() < deadline:
                        time.sleep(0.01)
                    raise AssertionError("the interruption was not delivered")

                def cleanup(*args: object) -> None:
                    cleanup_cancellation.append(MODULE.PROCESS_CANCELLATION_REQUESTED.is_set())
                    real_cleanup(*args)

                try:
                    with (
                        MODULE.handle_external_termination(),
                        self.local_full_plan(
                            scripts=(MODULE.VerificationLane("script", script),),
                            isolated=isolated,
                        ),
                        patch.object(MODULE, "start_owned_process", side_effect=start),
                        patch.object(MODULE, "as_completed", side_effect=interrupt_after_ready),
                        patch.object(MODULE, "cleanup_dotnet_batch", side_effect=cleanup),
                        patch.object(MODULE, "stop_idle_build_workers") as stop_workers,
                        contextlib.redirect_stdout(io.StringIO()),
                        contextlib.redirect_stderr(io.StringIO()),
                        self.assertRaises(expected),
                    ):
                        MODULE.execute_verification(MODULE.parse_args(["--skip-structure"]))
                    self.assertTrue(all(
                        self.process_ended(int(path.read_text())) for path in pid_files
                    ))
                    self.assertEqual([[sys.executable, "-c", child]], spawned)
                    self.assertEqual([True], cleanup_cancellation)
                    stop_workers.assert_not_called()
                    self.assertFalse(MODULE.ACTIVE_PROCESSES)
                finally:
                    MODULE.PROCESS_CANCELLATION_REQUESTED.clear()

    def test_real_lane_interruption_keeps_cleanup_from_starting_a_child(self) -> None:
        for interruption in (KeyboardInterrupt(), MODULE.VerificationTerminationRequested(signal.SIGTERM)):
            with self.subTest(interruption=type(interruption).__name__):
                observed_cancellation: list[bool] = []
                actual_cleanup = MODULE.cleanup_dotnet_batch

                def cleanup(*args):
                    observed_cancellation.append(MODULE.PROCESS_CANCELLATION_REQUESTED.is_set())
                    actual_cleanup(*args)

                def cancel():
                    MODULE.PROCESS_CANCELLATION_REQUESTED.set()

                try:
                    with (
                        patch.dict(os.environ, {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""}),
                        patch.object(MODULE, "resolve_dotnet", return_value="selected-dotnet"),
                        patch.object(MODULE, "run_dotnet_restore_plan"),
                        patch.object(MODULE, "run_dotnet_post_restore_build_plan",
                                     side_effect=interruption),
                        patch.object(MODULE, "cancel_active_processes_after_handoffs",
                                     side_effect=cancel),
                        patch.object(MODULE, "cleanup_dotnet_batch", side_effect=cleanup),
                        patch.object(MODULE, "run") as process_run,
                        patch.object(MODULE, "stop_idle_build_workers") as stop_workers,
                        contextlib.redirect_stdout(io.StringIO()),
                    ):
                        with self.assertRaises(type(interruption)):
                            MODULE.execute_verification(MODULE.parse_args(["--skip-structure"]))
                    self.assertEqual([True], observed_cancellation)
                    process_run.assert_not_called()
                    stop_workers.assert_not_called()
                finally:
                    MODULE.PROCESS_CANCELLATION_REQUESTED.clear()

    def test_public_jobs_one_serializes_all_workloads_and_python_only_uses_pool(self) -> None:
        for flags in (["--skip-structure", "--jobs=1"],
                      ["--skip-structure", "--skip-dotnet", "--jobs=1"]):
            with self.subTest(flags=flags):
                calls = []
                with (
                    patch.dict(os.environ, {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""}),
                    patch.object(MODULE, "resolve_dotnet", return_value="selected-dotnet"),
                    patch.object(MODULE, "run_dotnet_restore_plan"),
                    patch.object(MODULE, "run_dotnet_post_restore_build_plan"),
                    patch.object(MODULE, "run_isolated_lane",
                                 side_effect=lambda name, _log: calls.append(name)),
                    patch.object(MODULE, "verify_repository_scripts",
                                 side_effect=lambda _log, pattern: calls.append(Path(pattern).stem)),
                    patch.object(MODULE, "cleanup_dotnet_batch") as cleanup,
                    contextlib.redirect_stdout(io.StringIO()),
                ):
                    self.assertEqual(0, MODULE.execute_verification(MODULE.parse_args(flags)))
                expected = [name for name, _ in MODULE.REPOSITORY_SCRIPT_TEST_SHARDS] + ["python"]
                if "--skip-dotnet" not in flags:
                    expected = ["dotnet-coverage", *(lane.name for lane in MODULE.local_repository_script_lanes()), "python"]
                    cleanup.assert_called_once()
                else:
                    cleanup.assert_not_called()
                self.assertEqual(expected, calls)

    def test_coverage_only_internal_owner_never_builds_or_shuts_down_sdk(self) -> None:
        with (
            patch.object(MODULE, "resolve_dotnet", return_value="selected-dotnet"),
            patch.object(MODULE, "reset_coverage_directory", return_value=Path("coverage")),
            patch.object(MODULE, "collect_local_dotnet_coverage") as collect,
            patch.object(MODULE, "run_dotnet_build_plan") as build,
            patch.object(MODULE, "cleanup_dotnet_batch") as cleanup,
        ):
            MODULE.run_internal_lane("dotnet-coverage")
        collect.assert_called_once()
        self.assertEqual("selected-dotnet", collect.call_args.args[0])
        self.assertIsNone(collect.call_args.kwargs.get("projects"))
        self.assertTrue(collect.call_args.kwargs.get("collect_coverage", True))
        build.assert_not_called()
        cleanup.assert_not_called()

    def test_public_single_phase_plans_keep_one_execution_phase(self) -> None:
        calls: list[list[str]] = []

        def record_phase(lanes, *, jobs, lane_timeout_seconds):
            del jobs, lane_timeout_seconds
            calls.append([lane.name for lane in lanes])

        with (
            patch.dict(
                os.environ,
                {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""},
                clear=False,
            ),
            patch.object(MODULE, "run_selected_lanes", side_effect=record_phase),
            contextlib.redirect_stdout(io.StringIO()),
        ):
            self.assertEqual(
                0,
                MODULE.execute_verification(MODULE.parse_args(["--structure-only"])),
            )
            self.assertEqual(
                0,
                MODULE.execute_verification(
                    MODULE.parse_args(["--skip-structure", "--skip-python"])
                ),
            )

        self.assertEqual([["structure"], ["dotnet"]], calls)

    def test_package_import_works_without_a_scripts_pythonpath_entry(self) -> None:
        environment = os.environ.copy()
        environment.pop("PYTHONPATH", None)

        result = subprocess.run(
            [sys.executable, "-c", "import scripts.verify"],
            cwd=ROOT,
            env=environment,
            capture_output=True,
            text=True,
            check=False,
        )

        self.assertEqual(0, result.returncode, result.stderr)

    def test_coverage_reset_rejects_symlinked_repository_ancestor(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            temporary_root = Path(temporary)
            root = temporary_root / "repo"
            external = temporary_root / "external"
            root.mkdir()
            report_directory = external / "coverage/python"
            report_directory.mkdir(parents=True)
            sentinel = report_directory / "keep.txt"
            sentinel.write_text("keep", encoding="utf-8")
            try:
                (root / "artifacts").symlink_to(external, target_is_directory=True)
            except OSError as error:
                self.skipTest(f"directory symlinks are unavailable: {error}")

            with (
                patch.object(MODULE, "ROOT", root),
                patch.object(MODULE, "COVERAGE_ROOT", root / "artifacts/coverage"),
                self.assertRaisesRegex(RuntimeError, "symbolic link"),
            ):
                MODULE.reset_coverage_directory("python")

            self.assertTrue(sentinel.is_file())

    @unittest.skipUnless(
        sys.platform == "win32" and hasattr(Path, "is_junction"),
        "Windows junction contract",
    )
    def test_coverage_reset_rejects_repository_internal_junction(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary) / "repo"
            target = root / "docs"
            report_directory = target / "coverage/python"
            report_directory.mkdir(parents=True)
            sentinel = report_directory / "keep.txt"
            sentinel.write_text("keep", encoding="utf-8")
            junction = root / "artifacts"
            created = subprocess.run(
                [
                    "cmd.exe",
                    "/d",
                    "/c",
                    "mklink",
                    "/J",
                    str(junction),
                    str(target),
                ],
                capture_output=True,
                text=True,
                check=False,
            )
            self.assertEqual(0, created.returncode, created.stderr or created.stdout)
            self.assertTrue(junction.is_junction())

            with (
                patch.object(MODULE, "ROOT", root),
                patch.object(MODULE, "COVERAGE_ROOT", junction / "coverage"),
                self.assertRaisesRegex(RuntimeError, "junction"),
            ):
                MODULE.reset_coverage_directory("python")

            self.assertTrue(sentinel.is_file())

    def test_jobs_one_runs_every_lane_once_in_declared_order(self) -> None:
        calls: list[str] = []

        def action(name: str):
            def run(log_path: Path) -> None:
                calls.append(name)
                log_path.write_text(f"{name}\n", encoding="utf-8")

            return run

        lanes = (
            MODULE.VerificationLane("structure", action("structure")),
            MODULE.VerificationLane("python", action("python")),
            MODULE.VerificationLane("dotnet", action("dotnet")),
        )
        with tempfile.TemporaryDirectory() as temporary:
            results = MODULE.run_lanes(lanes, jobs=1, log_directory=Path(temporary))

        self.assertEqual(["structure", "python", "dotnet"], calls)
        self.assertEqual(
            [("structure", True), ("python", True), ("dotnet", True)],
            [(result.name, result.succeeded) for result in results],
        )

    def test_local_module_inventory_executes_each_complete_module_once(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            names = (
                "test_alpha.py",
                "test_handoff.py",
                "test_release.py",
                "test_zeta.py",
            )
            for name in names:
                (root / name).touch()
            with patch.object(MODULE, "REPOSITORY_SCRIPT_TESTS", root):
                lanes = MODULE.local_repository_script_lanes()
                self.assertEqual([Path(name).stem for name in names], [lane.name for lane in lanes])
                self.assertEqual([name for name, _ in MODULE.REPOSITORY_SCRIPT_TEST_SHARDS],
                                 [lane.deadline_group for lane in lanes])
                with patch.object(MODULE, "verify_repository_scripts") as verify:
                    for lane in lanes:
                        self.assertFalse(lane.isolate_action)
                        lane.action(None)
                self.assertEqual(list(names), [call.args[1] for call in verify.call_args_list])
                (root / "test_future.py").touch()
                expanded = MODULE.local_repository_script_lanes()
                self.assertCountEqual([*names, "test_future.py"],
                                      [lane.name + ".py" for lane in expanded])
                (root / "test_0_unassigned.py").touch()
                with self.assertRaisesRegex(RuntimeError, "exactly once"):
                    MODULE.local_repository_script_lanes()

    def test_local_and_ci_script_owners_execute_mixed_framework_module_completely(self) -> None:
        for route in ("local", "ci"):
            with self.subTest(route=route), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                evidence = root / "executed"
                evidence.mkdir()
                (root / "test_a_mixed.py").write_text(
                    "from pathlib import Path\nimport unittest\nimport pytest\n"
                    f"EVIDENCE = Path({str(evidence)!r})\n"
                    "class ExistingTests(unittest.TestCase):\n"
                    "    def test_existing(self):\n"
                    "        (EVIDENCE / 'unittest').touch()\n"
                    "@pytest.mark.parametrize('value', [0, 1])\n"
                    "def test_free_function(tmp_path, value):\n"
                    "    assert tmp_path.is_dir()\n"
                    "    (tmp_path / 'fixture-used').touch()\n"
                    "    (EVIDENCE / f'pytest-{value}').touch()\n",
                    encoding="utf-8",
                )
                (root / "test_r_excluded.py").write_text(
                    "raise AssertionError('another shard was selected')\n", encoding="utf-8"
                )
                with patch.object(MODULE, "REPOSITORY_SCRIPT_TESTS", root):
                    lane = (MODULE.local_repository_script_lanes()[0] if route == "local"
                            else MODULE.ci_python_lane("repository-scripts-a-g"))
                    lane.action(root / "runner.log")
                self.assertCountEqual(["unittest", "pytest-0", "pytest-1"],
                                      [path.name for path in evidence.iterdir()])

    def test_script_owner_collects_only_within_selected_test_root(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            parent = Path(temporary)
            (parent / "conftest.py").write_text(
                "raise RuntimeError('parent scratch configuration was loaded')\n",
                encoding="utf-8",
            )
            root = parent / "selected"
            root.mkdir()
            marker = root / "executed"
            (root / "test_a_fixture.py").write_text(
                "from pathlib import Path\n"
                "def test_selected():\n"
                f"    Path({str(marker)!r}).touch()\n",
                encoding="utf-8",
            )
            with patch.object(MODULE, "REPOSITORY_SCRIPT_TESTS", root):
                MODULE.verify_repository_scripts(root / "runner.log", "test_a_fixture.py")
            self.assertTrue(marker.exists())

    def test_script_owner_rejects_free_test_failure_and_zero_collection(self) -> None:
        sources = {
            "failure": (
                "import unittest\n"
                "class ExistingTests(unittest.TestCase):\n"
                "    def test_existing(self):\n"
                "        pass\n"
                "def test_free_failure():\n"
                "    assert False, 'free-test failure must fail the owner'\n"
            ),
            "empty": "VALUE = 1\n",
        }
        for scenario, source in sources.items():
            with self.subTest(scenario=scenario), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                (root / "test_a_probe.py").write_text(source, encoding="utf-8")
                with patch.object(MODULE, "REPOSITORY_SCRIPT_TESTS", root):
                    with self.assertRaises(subprocess.CalledProcessError) as failure:
                        MODULE.verify_repository_scripts(root / "runner.log", "test_a_probe.py")
                self.assertNotEqual(0, failure.exception.returncode)

    def test_only_build_shard_and_its_module_lanes_print_running_test_names(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            (root / "test_r_probe.py").write_text("def test_running_name():\n    pass\n", encoding="utf-8")
            (root / "test_a_probe.py").touch()
            log = root / "runner.log"
            with patch.object(MODULE, "REPOSITORY_SCRIPT_TESTS", root):
                MODULE.verify_repository_scripts(log, "test_r*.py")
                # pytest omits the module part of the node id when the probe is on another drive than rootdir.
                self.assertIn("::test_running_name PASSED", log.read_text(encoding="utf-8"))
                for pattern, verbose in (("test_r*.py", True), ("test_r_probe.py", True),
                                         ("test_[a-g]*.py", False), ("test_*.py", False)):
                    with self.subTest(pattern=pattern), patch.object(MODULE, "run") as run:
                        MODULE.verify_repository_scripts(pattern=pattern)
                        self.assertEqual(verbose, "-v" in run.call_args.args[0])

    def test_every_repository_script_shard_prints_its_slowest_test_durations(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            (root / "test_r_probe.py").touch()
            (root / "test_a_probe.py").touch()
            with patch.object(MODULE, "REPOSITORY_SCRIPT_TESTS", root):
                for pattern in ("test_r*.py", "test_[a-g]*.py", "test_*.py"):
                    with self.subTest(pattern=pattern), patch.object(MODULE, "run") as run:
                        MODULE.verify_repository_scripts(pattern=pattern)
                        self.assertIn("--durations=25", run.call_args.args[0])

    def test_script_owner_without_build_shard_runs_without_verbose_names(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            (root / "test_p_probe.py").touch()
            with (
                patch.object(MODULE, "REPOSITORY_SCRIPT_TESTS", root),
                patch.object(MODULE, "REPOSITORY_SCRIPT_TEST_SHARDS",
                             (("repository-scripts-all", "test_*.py"),)),
                patch.object(MODULE, "run") as run,
            ):
                MODULE.verify_repository_scripts()
            self.assertNotIn("-v", run.call_args.args[0])

    def test_script_owner_rejects_selection_overrides_before_starting_process(self) -> None:
        for name in ("PYTEST_ADDOPTS", "COVERAGE_RCFILE", "COVERAGE_PROCESS_START"):
            with (
                self.subTest(name=name),
                patch.dict(os.environ, {name: "override"}),
                patch.object(MODULE, "run") as run,
                self.assertRaisesRegex(RuntimeError, name),
            ):
                MODULE.verify_repository_scripts()
            run.assert_not_called()
        with (
            patch.dict(os.environ, {name: " " for name in (
                "PYTEST_ADDOPTS", "COVERAGE_RCFILE", "COVERAGE_PROCESS_START")}),
            patch.object(MODULE, "run") as run,
        ):
            MODULE.verify_repository_scripts()
        run.assert_called_once()

    def test_script_owner_rejects_empty_or_external_selection_before_starting_process(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            (root / "test_a_valid.py").touch()
            for pattern in ("test_missing.py", "../test_*.py", str(root / "test_a_valid.py")):
                with (
                    self.subTest(pattern=pattern),
                    patch.object(MODULE, "REPOSITORY_SCRIPT_TESTS", root),
                    patch.object(MODULE, "run") as run,
                    self.assertRaises(RuntimeError),
                ):
                    MODULE.verify_repository_scripts(pattern=pattern)
                run.assert_not_called()

    def test_concurrent_script_owners_keep_pytest_scratch_independent_and_cleanup(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            evidence = root / "evidence"
            evidence.mkdir()
            (root / "test_a_fixture.py").write_text(
                "from pathlib import Path\nimport hashlib\n"
                f"EVIDENCE = Path({str(evidence)!r})\n"
                "def test_fixture(tmp_path):\n"
                "    marker = EVIDENCE / hashlib.sha256(str(tmp_path).encode()).hexdigest()\n"
                "    marker.write_text(str(tmp_path), encoding='utf-8')\n"
                "    assert tmp_path.is_dir()\n",
                encoding="utf-8",
            )
            lanes = tuple(MODULE.VerificationLane(
                name, MODULE.repository_script_test_action("test_a_fixture.py")
            ) for name in ("first", "second"))
            with patch.object(MODULE, "REPOSITORY_SCRIPT_TESTS", root):
                results = MODULE.run_lanes(lanes, jobs=2, log_directory=root / "logs")
            self.assertTrue(
                all(result.succeeded for result in results),
                f"{results}\n{self.failed_lane_logs(results)}",
            )
            scratch = [Path(path.read_text(encoding="utf-8")) for path in evidence.iterdir()]
            self.assertEqual(2, len(set(scratch)))
            for path in scratch:
                self.assertTrue(path.is_relative_to(Path(tempfile.gettempdir())))
                self.assertFalse(path.exists(), "pytest scratch was not cleaned")

    @staticmethod
    def failed_lane_logs(results) -> str:
        failure_logs = []
        for result in results:
            if result.succeeded or not result.log_path.is_file():
                continue
            raw = result.log_path.read_bytes()
            try:
                rendered = raw.decode("utf-8")
            except UnicodeDecodeError:
                rendered = raw.decode(locale.getpreferredencoding(False),
                                      errors="backslashreplace")
            failure_logs.append(f"{result.log_path}:\nraw={raw!r}\ntext={rendered}")
        return "\n".join(failure_logs)

    def test_failed_lane_preserves_non_utf8_child_bytes_and_original_exit(self) -> None:
        def failing_child(log_path):
            MODULE.run(
                [sys.executable, "-c", "import os,sys; os.write(1,b'\\xa8'); sys.exit(2)"],
                log_path=log_path,
            )

        with tempfile.TemporaryDirectory() as temporary:
            results = MODULE.run_lanes(
                (MODULE.VerificationLane("invalid-output", failing_child),),
                jobs=1,
                log_directory=Path(temporary),
            )
            self.assertFalse(results[0].succeeded)
            self.assertIn("CalledProcessError", results[0].error)
            self.assertIn("exit status 2", results[0].error)
            self.assertIn(b"\xa8Command timing:", results[0].log_path.read_bytes())
            with self.assertRaises(AssertionError) as failure:
                self.assertTrue(
                    all(result.succeeded for result in results),
                    f"{results}\n{self.failed_lane_logs(results)}",
                )
            self.assertIn("CalledProcessError", str(failure.exception))
            self.assertIn("raw=b", str(failure.exception))
            self.assertIn("\\xa8Command timing:", str(failure.exception))
            self.assertIn("text=", str(failure.exception))

    def test_group_budget_includes_queued_time_but_other_groups_get_fresh_budget(self) -> None:
        clock = [100.0]
        calls = []

        def consume_budget(_log):
            calls.append(("first", MODULE.LANE_DEADLINE.get()))
            clock[0] = 111.0

        def record(name):
            return lambda _log: calls.append((name, MODULE.LANE_DEADLINE.get()))

        lanes = (
            MODULE.VerificationLane("first", consume_budget, deadline_group="original-shard"),
            MODULE.VerificationLane("expired", record("expired"), deadline_group="original-shard"),
            MODULE.VerificationLane("other", record("other"), deadline_group="other-shard"),
            MODULE.VerificationLane("ungrouped", record("ungrouped")),
        )
        with tempfile.TemporaryDirectory() as temporary, patch.object(
            MODULE, "monotonic", side_effect=lambda: clock[0]
        ):
            results = MODULE.run_lanes(lanes, jobs=1, log_directory=Path(temporary),
                                       lane_timeout_seconds=10)
            again = MODULE.run_lanes(lanes[1:2], jobs=1, log_directory=Path(temporary),
                                     lane_timeout_seconds=10)
        self.assertEqual([False, False, True, True], [result.succeeded for result in results])
        self.assertIn("TimeoutExpired", results[1].error)
        self.assertEqual([("first", 110), ("other", 121), ("ungrouped", 121),
                          ("expired", 121)], calls)
        self.assertTrue(again[0].succeeded, "a later invocation must not inherit group state")

    def test_terminal_notification_covers_preaction_expiry_and_preserves_primary_failure(self) -> None:
        clock = [100.0]
        notifications = []
        actions = []

        def first(_log):
            clock[0] = 111.0

        def terminal(error):
            notifications.append(error)
            raise RuntimeError("notification probe")

        lanes = (
            MODULE.VerificationLane("first", first, deadline_group="shared"),
            MODULE.VerificationLane("expired", lambda _log: actions.append("expired"),
                                    deadline_group="shared", on_terminal=terminal),
            MODULE.VerificationLane("sibling", lambda _log: actions.append("sibling")),
        )
        with tempfile.TemporaryDirectory() as temporary, patch.object(
            MODULE, "monotonic", side_effect=lambda: clock[0]
        ):
            results = MODULE.run_lanes(lanes, jobs=1, log_directory=Path(temporary),
                                      lane_timeout_seconds=10)
        self.assertEqual(["sibling"], actions)
        self.assertEqual(1, len(notifications))
        self.assertIsInstance(notifications[0], subprocess.TimeoutExpired)
        self.assertIn("notification probe", results[1].error)
        self.assertIn("verification lane' timed out", results[1].error)
        self.assertTrue(results[2].succeeded)

    def test_serial_cancellation_notifies_queued_builder_once(self) -> None:
        notifications = []
        actions = []

        def interrupt(_log):
            raise KeyboardInterrupt()

        with tempfile.TemporaryDirectory() as temporary, patch.object(
            MODULE, "cancel_active_processes_after_handoffs"
        ):
            with self.assertRaises(KeyboardInterrupt):
                MODULE.run_lanes((
                    MODULE.VerificationLane("first", interrupt),
                    MODULE.VerificationLane("builder", lambda _log: actions.append("builder"),
                                            on_terminal=notifications.append),
                ), jobs=1, log_directory=Path(temporary))
        self.assertEqual([], actions)
        self.assertEqual(1, len(notifications))
        self.assertIsInstance(notifications[0], KeyboardInterrupt)

    def test_submission_failure_notifies_once_and_joins_active_waiter(self) -> None:
        released = threading.Event()
        finished = threading.Event()
        notifications = []
        executor_type = MODULE.ThreadPoolExecutor

        class FailingExecutor(executor_type):
            def submit(self, function, lane):
                if lane.name == "builder":
                    raise OSError("submission probe")
                return super().submit(function, lane)

        def waiter(_log):
            if not released.wait(3):
                raise RuntimeError("terminal notification did not release waiter")
            finished.set()

        def terminal(error):
            notifications.append(error)
            released.set()

        with tempfile.TemporaryDirectory() as temporary, patch.object(
            MODULE, "ThreadPoolExecutor", FailingExecutor
        ):
            with self.assertRaisesRegex(OSError, "submission probe"):
                MODULE.run_lanes((
                    MODULE.VerificationLane("waiter", waiter),
                    MODULE.VerificationLane("builder", lambda _log: None, on_terminal=terminal),
                ), jobs=2, log_directory=Path(temporary))
            snapshot = finished.is_set()
        self.assertTrue(snapshot, "pool returned before active waiter joined")
        self.assertEqual(1, len(notifications))
        self.assertIsInstance(notifications[0], OSError)

    def test_parallel_group_members_share_one_deadline_and_keep_failure_isolated(self) -> None:
        barrier = threading.Barrier(3)
        deadlines = []

        def member(log):
            deadlines.append(MODULE.LANE_DEADLINE.get())
            barrier.wait(timeout=5)
            log.write_text(log.stem, encoding="utf-8")
            if log.stem == "first":
                raise RuntimeError("member failed")

        lanes = tuple(MODULE.VerificationLane(name, member, deadline_group="shard")
                      for name in ("first", "second", "third"))
        with tempfile.TemporaryDirectory() as temporary:
            results = MODULE.run_lanes(lanes, jobs=3, log_directory=Path(temporary))
            self.assertEqual(["first", "second", "third"],
                             [result.log_path.read_text(encoding="utf-8") for result in results])
        self.assertEqual([False, True, True], [result.succeeded for result in results])
        self.assertEqual(3, len(deadlines))
        self.assertEqual(1, len(set(deadlines)))

    def test_grouped_module_timeout_and_cancellation_terminate_managed_descendants(self) -> None:
        for mode in ("timeout", "cancel"):
            with self.subTest(mode=mode), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                ready = root / "child-ready"
                orphan = root / "orphan"
                child = (
                    "from pathlib import Path; import time; "
                    f"Path({str(ready)!r}).touch(); time.sleep(0.8); "
                    f"Path({str(orphan)!r}).touch()"
                )
                (root / "test_a_probe.py").write_text(
                    "import subprocess, sys, time, unittest\n"
                    "class Probe(unittest.TestCase):\n"
                    "    def test_wait(self):\n"
                    f"        subprocess.Popen([sys.executable, '-c', {child!r}])\n"
                    "        time.sleep(10)\n",
                    encoding="utf-8",
                )
                owner = MODULE.repository_script_test_action("test_a_probe.py")

                def action(log):
                    if mode == "timeout":
                        with patch.object(MODULE, "remaining_timeout",
                                          side_effect=self.timeout_after_file_exists(ready, 0.1)):
                            owner(log)
                    else:
                        owner(log)

                def interrupt_after_ready(_futures):
                    self.timeout_after_file_exists(ready)()
                    raise KeyboardInterrupt

                lanes = (MODULE.VerificationLane("test_a_probe", action, deadline_group="shard"),
                         MODULE.VerificationLane("peer", lambda _log: None))
                with patch.object(MODULE, "REPOSITORY_SCRIPT_TESTS", root):
                    if mode == "cancel":
                        with patch.object(MODULE, "as_completed", side_effect=interrupt_after_ready):
                            with self.assertRaises(KeyboardInterrupt):
                                MODULE.run_lanes(lanes, jobs=3, log_directory=root / "logs")
                    else:
                        results = MODULE.run_lanes(lanes[:1], jobs=1, log_directory=root / "logs")
                        self.assertFalse(results[0].succeeded)
                        self.assertIn("TimeoutExpired", results[0].error)
                self.assertTrue(ready.exists())
                self.assertFalse(MODULE.ACTIVE_PROCESSES)
                time.sleep(0.9)
                self.assertFalse(orphan.exists(), "a managed module descendant survived")

    def test_four_workers_run_every_lane_once_without_exceeding_requested_capacity(self) -> None:
        barrier = threading.Barrier(4, timeout=5)
        lock = threading.Lock()
        active = maximum = 0
        calls = []

        def action(index, log_path):
            nonlocal active, maximum
            with lock:
                calls.append(index)
                active += 1
                maximum = max(maximum, active)
            try:
                if index < 4:
                    barrier.wait()
                log_path.write_text(str(index), encoding="utf-8")
            finally:
                with lock:
                    active -= 1

        lanes = tuple(
            MODULE.VerificationLane(str(index), lambda log, i=index: action(i, log))
            for index in range(8)
        )
        with tempfile.TemporaryDirectory() as temporary:
            results = MODULE.run_lanes(lanes, jobs=4, log_directory=Path(temporary))
            self.assertTrue(all(result.succeeded for result in results))
            self.assertEqual([str(i) for i in range(8)], [result.name for result in results])
            self.assertEqual([str(i) for i in range(8)],
                             [result.log_path.read_text(encoding="utf-8") for result in results])
        self.assertCountEqual(range(8), calls)
        self.assertEqual(4, maximum)
        self.assertEqual(0, active)

    def test_parallel_lanes_collect_all_results_and_keep_logs_isolated(self) -> None:
        calls: list[str] = []

        def failing(log_path: Path) -> None:
            calls.append("failing")
            log_path.write_text("failing\n", encoding="utf-8")
            raise RuntimeError("simulated lane failure")

        def passing(log_path: Path) -> None:
            calls.append("passing")
            log_path.write_text("passing\n", encoding="utf-8")

        lanes = (
            MODULE.VerificationLane("failing", failing),
            MODULE.VerificationLane("passing", passing),
        )
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            results = MODULE.run_lanes(lanes, jobs=2, log_directory=root)

            self.assertEqual({"failing", "passing"}, set(calls))
            self.assertEqual(
                ["failing", "passing"], [result.name for result in results]
            )
            self.assertFalse(results[0].succeeded)
            self.assertTrue(results[1].succeeded)
            self.assertEqual(
                "failing\n", (root / "failing.log").read_text(encoding="utf-8")
            )
            self.assertEqual(
                "passing\n", (root / "passing.log").read_text(encoding="utf-8")
            )

    def test_ctrl_c_waits_for_worker_process_handoff_before_cleanup(self) -> None:
        fake_process = MagicMock()
        activation_finished = threading.Event()
        process_creation_started = threading.Event()
        cleanup_observations: list[bool] = []

        def create_during_interrupt(*_args: object, **_kwargs: object) -> MagicMock:
            self.assertIsNot(threading.current_thread(), threading.main_thread())
            process_creation_started.set()
            self.assertTrue(MODULE.PROCESS_CANCELLATION_REQUESTED.wait(5))
            return fake_process

        def activate(_process: object) -> None:
            activation_finished.set()

        def cleanup() -> None:
            cleanup_observations.append(activation_finished.is_set())

        def start_process(_log_path: Path | None) -> None:
            MODULE.start_owned_process(
                [sys.executable, "-c", "pass"],
                cwd=ROOT,
                environment=None,
            )

        def await_cancellation(_log_path: Path | None) -> None:
            self.assertTrue(MODULE.PROCESS_CANCELLATION_REQUESTED.wait(5))
            with self.assertRaisesRegex(RuntimeError, "creation was cancelled"):
                MODULE.start_owned_process(
                    [sys.executable, "-c", "pass"],
                    cwd=ROOT,
                    environment=None,
                )

        def interrupt_after_submissions(_futures: object) -> None:
            self.assertTrue(process_creation_started.wait(5))
            raise KeyboardInterrupt

        lanes = (
            MODULE.VerificationLane("worker", start_process),
            MODULE.VerificationLane("peer", await_cancellation),
        )
        with (
            tempfile.TemporaryDirectory() as temporary,
            patch.object(
                MODULE.subprocess,
                "Popen",
                side_effect=create_during_interrupt,
            ) as popen,
            patch.object(
                MODULE,
                "activate_owned_process",
                side_effect=activate,
            ),
            patch.object(
                MODULE,
                "terminate_active_processes",
                side_effect=cleanup,
            ),
            patch.object(
                MODULE, "as_completed", side_effect=interrupt_after_submissions
            ),
            self.assertRaises(KeyboardInterrupt),
        ):
            MODULE.run_lanes(lanes, jobs=2, log_directory=Path(temporary))

        self.assertEqual([True], cleanup_observations)
        self.assertEqual(1, popen.call_count)
        self.assertFalse(MODULE.PROCESS_CANCELLATION_REQUESTED.is_set())

    def test_lane_deadline_terminates_a_hung_command(self) -> None:
        def sleeping(log_path: Path) -> None:
            MODULE.run(
                [sys.executable, "-c", "import time; time.sleep(2)"],
                log_path=log_path,
            )

        lanes = (MODULE.VerificationLane("sleeping", sleeping),)
        with tempfile.TemporaryDirectory() as temporary:
            results = MODULE.run_lanes(
                lanes,
                jobs=1,
                log_directory=Path(temporary),
                lane_timeout_seconds=0.2,
            )

        self.assertFalse(results[0].succeeded)
        self.assertIn("TimeoutExpired", results[0].error)

    def test_lane_deadline_rejects_an_action_that_returns_after_its_budget(
        self,
    ) -> None:
        def late_return(log_path: Path | None) -> None:
            del log_path
            time.sleep(0.05)

        lanes = (MODULE.VerificationLane("late", late_return),)
        with tempfile.TemporaryDirectory() as temporary:
            results = MODULE.run_lanes(
                lanes,
                jobs=1,
                log_directory=Path(temporary),
                lane_timeout_seconds=0.01,
            )

        self.assertFalse(results[0].succeeded)
        self.assertIn("TimeoutExpired", results[0].error)

    def test_isolated_lane_runs_inside_one_parent_owned_subprocess(self) -> None:
        def unexpected_action(log_path: Path | None) -> None:
            del log_path
            self.fail("isolated actions must run in the parent-owned subprocess")

        lane = MODULE.VerificationLane(
            "structure", unexpected_action, isolate_action=True
        )
        with tempfile.TemporaryDirectory() as temporary:
            log_path = Path(temporary) / "structure.log"
            with patch.object(MODULE, "run") as run_command:
                results = MODULE.run_lanes(
                    (lane,), jobs=1, log_directory=Path(temporary)
                )

        self.assertTrue(results[0].succeeded)
        run_command.assert_called_once()
        command = run_command.call_args.args[0]
        environment = run_command.call_args.kwargs["environment"]
        self.assertEqual("--internal-lane", command[-2])
        self.assertEqual("structure", command[-1])
        self.assertEqual("1", environment[MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE])
        self.assertEqual(log_path, run_command.call_args.kwargs["log_path"])

    def test_isolated_lane_uses_its_focused_internal_owner(self) -> None:
        lane = MODULE.VerificationLane(
            "dotnet",
            lambda _log_path: None,
            isolate_action=True,
            internal_name="dotnet-windows",
        )
        with tempfile.TemporaryDirectory() as temporary:
            with patch.object(MODULE, "run") as run_command:
                MODULE.run_lanes(
                    (lane,),
                    jobs=1,
                    log_directory=Path(temporary),
                )

        command = run_command.call_args.args[0]
        self.assertEqual(["--internal-lane", "dotnet-windows"], command[-2:])

    def test_internal_lanes_dispatch_each_canonical_owner_exactly_once(self) -> None:
        calls: list[str] = []
        with (
            patch.object(
                MODULE,
                "verify_structure",
                side_effect=lambda _log_path: calls.append("structure"),
            ),
            patch.object(
                MODULE,
                "verify_repository_scripts",
                side_effect=lambda _log_path, pattern: calls.append(pattern),
            ),
            patch.object(
                MODULE,
                "verify_python",
                side_effect=lambda _log_path: calls.append("python"),
            ),
            patch.object(
                MODULE,
                "verify_dotnet",
                side_effect=lambda _log_path: calls.append("dotnet"),
            ),
            patch.object(
                MODULE,
                "verify_windows_process_orchestration",
                side_effect=lambda _log_path: calls.append("windows-orchestration"),
                create=True,
            ),
        ):
            expected_calls = {
                "structure": ["structure"],
                "repository-scripts-a-g": ["test_[a-g]*.py"],
                "repository-scripts-h-q": ["test_[h-q]*.py"],
                "repository-scripts-r": ["test_r*.py"],
                "repository-scripts-s-z": ["test_[s-z]*.py"],
                "python": ["python"],
                "dotnet": ["dotnet"],
                "dotnet-windows": ["windows-orchestration", "dotnet"],
            }
            for lane_name, expected in expected_calls.items():
                calls.clear()
                MODULE.run_internal_lane(lane_name)
                self.assertEqual(expected, calls, lane_name)

    def test_keyboard_interrupt_terminates_the_active_command_before_reraising(
        self,
    ) -> None:
        fake_process = MagicMock()
        fake_process.wait.side_effect = KeyboardInterrupt
        fake_process.poll.return_value = None
        with (
            patch.object(MODULE.subprocess, "Popen", return_value=fake_process),
            patch.object(
                MODULE.WindowsKillOnCloseJob,
                "attach",
                return_value=MagicMock(),
            ),
            patch.object(MODULE, "resume_active_process"),
            patch.object(MODULE, "terminate_process_tree") as terminate,
        ):
            with self.assertRaises(KeyboardInterrupt):
                MODULE.run([sys.executable, "-c", "pass"])

        terminate.assert_called_once_with(fake_process)
        self.assertNotIn(fake_process, MODULE.ACTIVE_PROCESSES)

    def test_interrupt_before_registration_terminates_the_unowned_process(
        self,
    ) -> None:
        fake_process = MagicMock()
        with (
            patch.object(MODULE.subprocess, "Popen", return_value=fake_process),
            patch.object(
                MODULE,
                "activate_owned_process",
                side_effect=KeyboardInterrupt,
            ),
            patch.object(MODULE, "terminate_process_tree") as terminate,
            patch.object(MODULE, "unregister_active_process") as unregister,
            self.assertRaises(KeyboardInterrupt),
        ):
            MODULE.start_owned_process(
                [sys.executable, "-c", "pass"],
                cwd=ROOT,
                environment=None,
            )

        terminate.assert_called_once_with(fake_process)
        unregister.assert_called_once_with(fake_process)

    def test_ctrl_c_during_creation_is_replayed_after_process_ownership(
        self,
    ) -> None:
        fake_process = MagicMock()

        def create_then_interrupt(*_args: object, **_kwargs: object) -> MagicMock:
            signal.raise_signal(signal.SIGINT)
            return fake_process

        with (
            patch.object(
                MODULE.subprocess,
                "Popen",
                side_effect=create_then_interrupt,
            ),
            patch.object(MODULE, "activate_owned_process") as activate,
            patch.object(MODULE, "terminate_process_tree") as terminate,
            patch.object(MODULE, "unregister_active_process") as unregister,
            self.assertRaises(KeyboardInterrupt),
        ):
            MODULE.start_owned_process(
                [sys.executable, "-c", "pass"],
                cwd=ROOT,
                environment=None,
            )

        activate.assert_called_once_with(fake_process)
        terminate.assert_called_once_with(fake_process)
        unregister.assert_called_once_with(fake_process)

    def test_sigterm_during_creation_is_replayed_after_process_ownership(
        self,
    ) -> None:
        fake_process = MagicMock()
        cancellation = threading.Event()

        def create_then_terminate(*_args: object, **_kwargs: object) -> MagicMock:
            signal.raise_signal(signal.SIGTERM)
            return fake_process

        with (
            MODULE.handle_external_termination(),
            patch.object(MODULE, "PROCESS_CANCELLATION_REQUESTED", cancellation),
            patch.object(
                MODULE.subprocess,
                "Popen",
                side_effect=create_then_terminate,
            ),
            patch.object(MODULE, "activate_owned_process") as activate,
            patch.object(MODULE, "terminate_process_tree") as terminate,
            patch.object(MODULE, "unregister_active_process") as unregister,
            self.assertRaises(MODULE.VerificationTerminationRequested),
        ):
            MODULE.start_owned_process(
                [sys.executable, "-c", "pass"],
                cwd=ROOT,
                environment=None,
            )

        activate.assert_called_once_with(fake_process)
        terminate.assert_called_once_with(fake_process)
        unregister.assert_called_once_with(fake_process)
        self.assertTrue(cancellation.is_set())

    def test_sigterm_latches_cancellation_before_dotnet_cleanup_can_spawn(
        self,
    ) -> None:
        cancellation = threading.Event()
        commands: list[list[str]] = []

        def interrupt_first_command(command: list[str], **_kwargs: object) -> None:
            commands.append(command)
            if len(commands) == 1:
                signal.raise_signal(signal.SIGTERM)

        with (
            MODULE.handle_external_termination(),
            patch.object(MODULE, "PROCESS_CANCELLATION_REQUESTED", cancellation),
            patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
            patch.object(
                MODULE,
                "reset_coverage_directory",
                return_value=ROOT / "artifacts" / "test-dotnet-coverage",
            ),
            patch.object(MODULE, "run", side_effect=interrupt_first_command),
            patch.object(MODULE, "stop_idle_build_workers") as stop_idle_workers,
            self.assertRaises(MODULE.VerificationTerminationRequested),
        ):
            MODULE.verify_dotnet()

        self.assertTrue(cancellation.is_set())
        self.assertEqual([["dotnet", "--version"]], commands)
        stop_idle_workers.assert_not_called()

    def test_windows_process_is_suspended_until_job_boundary_is_attached(
        self,
    ) -> None:
        fake_process = MagicMock()
        fake_job = MagicMock()
        events: list[str] = []

        def attach(_process: object):
            events.append("attach")
            return fake_job

        def resume(_process: object) -> None:
            events.append("resume")

        with (
            patch.object(MODULE.sys, "platform", "win32"),
            patch.dict(
                os.environ,
                {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""},
            ),
            patch.object(
                MODULE.WindowsKillOnCloseJob,
                "attach",
                side_effect=attach,
            ),
            patch.object(MODULE, "resume_active_process", side_effect=resume),
        ):
            creation_flags = MODULE.process_group_options()["creationflags"]
            MODULE.activate_owned_process(fake_process)
            MODULE.unregister_active_process(fake_process)

        self.assertNotEqual(0, creation_flags & MODULE.WINDOWS_CREATE_SUSPENDED)
        self.assertEqual(["attach", "resume"], events)
        fake_job.close.assert_called_once_with()

    def test_windows_job_waits_for_all_active_processes_before_releasing_ownership(self) -> None:
        structure_size = MODULE.ctypes.sizeof(MODULE._JobObjectBasicAccountingInformation)
        if sys.platform == "win32":
            self.assertEqual(48, structure_size)
        for action in ("terminate", "close"):
            with self.subTest(action=action):
                kernel32 = MagicMock()
                events: list[str] = []
                active_counts = iter((2, 1, 0))

                def query(_handle, information_class, information, size, returned):
                    self.assertEqual(1, information_class)
                    self.assertEqual(structure_size, size)
                    self.assertIsNone(returned)
                    information._obj.ActiveProcesses = next(active_counts)
                    events.append(f"active:{information._obj.ActiveProcesses}")
                    return True

                kernel32.TerminateJobObject.side_effect = (
                    lambda *_args: events.append("terminate") or True
                )
                kernel32.QueryInformationJobObject.side_effect = query
                kernel32.CloseHandle.side_effect = lambda *_args: events.append("close") or True
                job = MODULE.WindowsKillOnCloseJob(123)
                with (
                    patch.object(job, "_kernel32", return_value=kernel32),
                    patch.object(MODULE, "monotonic", return_value=0),
                    patch.object(MODULE, "sleep") as sleep,
                ):
                    getattr(job, action)()
                    if action == "close":
                        job.close()

                self.assertEqual(["terminate", "active:2", "active:1", "active:0"]
                                 + (["close"] if action == "close" else []), events)
                self.assertEqual(2, sleep.call_count)

    def test_windows_job_close_reports_unconfirmed_termination_and_releases_handle(self) -> None:
        kernel32 = MagicMock()

        def query(_handle, _information_class, information, _size, _returned):
            information._obj.ActiveProcesses = 2
            return True

        kernel32.QueryInformationJobObject.side_effect = query
        job = MODULE.WindowsKillOnCloseJob(123)
        with (
            patch.object(job, "_kernel32", return_value=kernel32),
            patch.object(MODULE, "monotonic", side_effect=[
                0, MODULE.PROCESS_TERMINATION_TIMEOUT_SECONDS,
            ]),
            patch.object(MODULE, "sleep") as sleep,
        ):
            with self.assertRaisesRegex(RuntimeError, "2 active process"):
                job.close()
            job.close()

        kernel32.CloseHandle.assert_called_once()
        sleep.assert_not_called()

    def test_windows_job_close_propagates_native_cleanup_errors(self) -> None:
        for failed_operation in ("TerminateJobObject", "QueryInformationJobObject"):
            with self.subTest(failed_operation=failed_operation):
                kernel32 = MagicMock()
                getattr(kernel32, failed_operation).return_value = False
                job = MODULE.WindowsKillOnCloseJob(123)
                with (
                    patch.object(job, "_kernel32", return_value=kernel32),
                    patch.object(MODULE.ctypes, "get_last_error", return_value=5, create=True),
                    patch.object(MODULE.ctypes, "WinError",
                                 return_value=OSError("native cleanup failed"), create=True),
                ):
                    with self.assertRaisesRegex(OSError, "native cleanup failed"):
                        job.close()
                    job.close()
                kernel32.CloseHandle.assert_called_once()

    def test_interrupting_lane_orchestration_terminates_all_active_commands(
        self,
    ) -> None:
        def interrupt(log_path: Path | None) -> None:
            del log_path
            raise KeyboardInterrupt

        with (
            tempfile.TemporaryDirectory() as temporary,
            patch.object(MODULE, "terminate_active_processes") as terminate,
        ):
            with self.assertRaises(KeyboardInterrupt):
                MODULE.run_lanes(
                    (MODULE.VerificationLane("interrupt", interrupt),),
                    jobs=1,
                    log_directory=Path(temporary),
                )

        terminate.assert_called_once_with()

    def test_parallel_interrupt_terminates_commands_before_waiting_for_workers(
        self,
    ) -> None:
        events: list[str] = []
        futures = (MagicMock(), MagicMock())
        futures[0].result.side_effect = KeyboardInterrupt

        class RecordingExecutor:
            def __init__(self) -> None:
                self.submitted = 0

            def __enter__(self):
                return self

            def __exit__(self, *_args: object) -> None:
                self.shutdown(wait=True)

            def submit(self, *_args: object):
                future = futures[self.submitted]
                self.submitted += 1
                return future

            def shutdown(self, *, wait: bool, cancel_futures: bool = False) -> None:
                events.append(f"shutdown:{wait}:{cancel_futures}")

        executor = RecordingExecutor()
        lanes = (
            MODULE.VerificationLane("first", lambda _log_path: None),
            MODULE.VerificationLane("second", lambda _log_path: None),
        )
        with (
            tempfile.TemporaryDirectory() as temporary,
            patch.object(MODULE, "ThreadPoolExecutor", return_value=executor),
            patch.object(MODULE, "as_completed", return_value=[futures[0]]),
            patch.object(
                MODULE,
                "terminate_active_processes",
                side_effect=lambda: events.append("terminate"),
            ),
            self.assertRaises(KeyboardInterrupt),
        ):
            MODULE.run_lanes(
                lanes,
                jobs=2,
                log_directory=Path(temporary),
            )

        self.assertLess(events.index("terminate"), events.index("shutdown:True:True"))
        for future in futures:
            future.cancel.assert_called_once_with()

    def test_active_process_cleanup_attempts_every_tree_before_reporting_failure(
        self,
    ) -> None:
        first_process = MagicMock()
        second_process = MagicMock()
        attempted: list[object] = []

        def terminate(process: object) -> None:
            attempted.append(process)
            if process is first_process:
                raise RuntimeError("first tree cleanup failed")

        with (
            patch.object(MODULE, "ACTIVE_PROCESSES", [first_process, second_process]),
            patch.object(MODULE, "terminate_process_tree", side_effect=terminate),
            self.assertRaisesRegex(RuntimeError, "1 active process tree"),
        ):
            MODULE.terminate_active_processes()

        self.assertEqual([first_process, second_process], attempted)

    def test_windows_tree_termination_rejects_nonzero_taskkill_result(self) -> None:
        fake_process = MagicMock()
        fake_process.poll.return_value = None
        with (
            patch.object(MODULE.sys, "platform", "win32"),
            patch.object(
                MODULE.subprocess,
                "run",
                return_value=subprocess.CompletedProcess([], 1),
            ),
            self.assertRaisesRegex(
                RuntimeError, "Windows verification process-tree termination"
            ),
        ):
            MODULE.terminate_process_tree(fake_process)

        fake_process.kill.assert_called_once_with()
        fake_process.wait.assert_called_once_with(
            timeout=MODULE.PROCESS_TERMINATION_TIMEOUT_SECONDS
        )

    def test_windows_tree_termination_rejects_taskkill_launch_failure(self) -> None:
        fake_process = MagicMock()
        fake_process.poll.return_value = None
        with (
            patch.object(MODULE.sys, "platform", "win32"),
            patch.object(
                MODULE.subprocess,
                "run",
                side_effect=OSError("taskkill unavailable"),
            ),
            self.assertRaisesRegex(
                RuntimeError, "Windows verification process-tree termination"
            ),
        ):
            MODULE.terminate_process_tree(fake_process)

        fake_process.kill.assert_called_once_with()
        fake_process.wait.assert_called_once_with(
            timeout=MODULE.PROCESS_TERMINATION_TIMEOUT_SECONDS
        )

    def test_unix_graceful_termination_failure_still_forces_the_owned_group(
        self,
    ) -> None:
        fake_process = MagicMock()
        fake_process.poll.return_value = None
        boundary = MODULE.ProcessTerminationBoundary(
            unix_process_group_id=4321,
            unix_graceful_termination_seconds=2,
        )
        with (
            patch.object(MODULE.sys, "platform", "linux"),
            patch.object(
                MODULE.os,
                "killpg",
                side_effect=[OSError("SIGTERM denied"), None],
                create=True,
            ) as kill_group,
            patch.object(MODULE.signal, "SIGKILL", 9, create=True),
        ):
            MODULE.terminate_process_tree(fake_process, boundary)

        self.assertEqual(
            [
                call(4321, signal.SIGTERM),
                call(4321, 9),
            ],
            kill_group.call_args_list,
        )
        fake_process.wait.assert_called_once_with(
            timeout=MODULE.PROCESS_TERMINATION_TIMEOUT_SECONDS
        )

    def test_unix_group_kill_retries_after_root_fallback(self) -> None:
        fake_process = MagicMock()
        fake_process.poll.return_value = None
        boundary = MODULE.ProcessTerminationBoundary(unix_process_group_id=4321)
        with (
            patch.object(MODULE.sys, "platform", "linux"),
            patch.object(
                MODULE.os,
                "killpg",
                side_effect=[OSError("first SIGKILL denied"), None],
                create=True,
            ) as kill_group,
            patch.object(MODULE.signal, "SIGKILL", 9, create=True),
        ):
            MODULE.terminate_process_tree(fake_process, boundary)

        self.assertEqual([call(4321, 9), call(4321, 9)], kill_group.call_args_list)
        fake_process.kill.assert_called_once_with()
        fake_process.wait.assert_called_once_with(
            timeout=MODULE.PROCESS_TERMINATION_TIMEOUT_SECONDS
        )

    def test_unix_group_kill_reports_first_and_retry_failures(self) -> None:
        fake_process = MagicMock()
        fake_process.poll.return_value = None
        boundary = MODULE.ProcessTerminationBoundary(unix_process_group_id=4321)
        with (
            patch.object(MODULE.sys, "platform", "linux"),
            patch.object(
                MODULE.os,
                "killpg",
                side_effect=[
                    OSError("first SIGKILL denied"),
                    OSError("retry SIGKILL denied"),
                ],
                create=True,
            ) as kill_group,
            patch.object(MODULE.signal, "SIGKILL", 9, create=True),
            self.assertRaisesRegex(
                RuntimeError,
                "first SIGKILL denied; retry failed with OSError: retry SIGKILL denied",
            ),
        ):
            MODULE.terminate_process_tree(fake_process, boundary)

        self.assertEqual([call(4321, 9), call(4321, 9)], kill_group.call_args_list)
        self.assertEqual(2, fake_process.kill.call_count)
        fake_process.wait.assert_called_once_with(
            timeout=MODULE.PROCESS_TERMINATION_TIMEOUT_SECONDS
        )

    def test_unix_retry_kill_failure_is_reported_after_root_fallback(self) -> None:
        fake_process = MagicMock()
        fake_process.poll.return_value = None
        fake_process.wait.side_effect = [
            subprocess.TimeoutExpired("verification", 5),
            0,
        ]
        boundary = MODULE.ProcessTerminationBoundary(unix_process_group_id=4321)
        with (
            patch.object(MODULE.sys, "platform", "linux"),
            patch.object(
                MODULE.os,
                "killpg",
                side_effect=[ProcessLookupError, OSError("SIGKILL denied")],
                create=True,
            ),
            patch.object(MODULE.signal, "SIGKILL", 9, create=True),
            self.assertRaisesRegex(
                RuntimeError, "Unix verification process-group termination"
            ),
        ):
            MODULE.terminate_process_tree(fake_process, boundary)

        self.assertEqual(2, fake_process.kill.call_count)
        self.assertEqual(
            [
                call(timeout=MODULE.PROCESS_TERMINATION_TIMEOUT_SECONDS),
                call(timeout=MODULE.PROCESS_TERMINATION_TIMEOUT_SECONDS),
            ],
            fake_process.wait.call_args_list,
        )

    @unittest.skipUnless(
        sys.platform == "win32", "Windows Job Object behavior is Windows-specific"
    )
    def test_windows_owned_job_kills_descendants_after_root_exit(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            child_ready = root / "job-child-ready"
            orphan_output = root / "job-orphan-output"
            child = (
                "from pathlib import Path; import time; "
                f"Path({str(child_ready)!r}).write_text('ready'); "
                "time.sleep(0.8); "
                f"Path({str(orphan_output)!r}).write_text('orphan')"
            )
            parent = (
                "from pathlib import Path; import subprocess, sys, time; "
                f"subprocess.Popen([sys.executable, '-c', {child!r}]); "
                f"marker = Path({str(child_ready)!r}); "
                "deadline = time.monotonic() + 5; "
                'exec("while not marker.exists():\\n'
                "    assert time.monotonic() < deadline\\n"
                '    time.sleep(0.01)")'
            )

            MODULE.run(
                [sys.executable, "-c", parent],
                timeout_seconds=5,
            )

            self.assertTrue(child_ready.exists())
            time.sleep(0.9)
            self.assertFalse(orphan_output.exists())

    def test_timeout_terminates_the_entire_command_process_tree(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            child_ready = root / "child-ready"
            orphan_output = root / "orphan-output"
            child = (
                "from pathlib import Path; import time; "
                f"Path({str(child_ready)!r}).write_text('ready'); "
                "time.sleep(2); "
                f"Path({str(orphan_output)!r}).write_text('orphan')"
            )
            parent = (
                "import subprocess, sys, time; "
                f"subprocess.Popen([sys.executable, '-c', {child!r}]); "
                "time.sleep(5)"
            )

            with (
                patch.object(
                    MODULE,
                    "remaining_timeout",
                    side_effect=self.timeout_after_file_exists(child_ready),
                ),
                self.assertRaises(subprocess.TimeoutExpired),
            ):
                MODULE.run(
                    [sys.executable, "-c", parent],
                    log_path=root / "process-tree.log",
                    timeout_seconds=0.5,
                )
            self.assertTrue(child_ready.exists())
            time.sleep(2.25)
            self.assertFalse(orphan_output.exists())

    def test_internal_lane_timeout_terminates_descendants_in_a_new_group(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            child_ready = root / "internal-child-ready"
            orphan_output = root / "internal-orphan-output"
            child = (
                "from pathlib import Path; import time; "
                f"Path({str(child_ready)!r}).write_text('ready'); "
                "time.sleep(0.8); "
                f"Path({str(orphan_output)!r}).write_text('orphan')"
            )
            parent = (
                "import subprocess, sys, time; "
                f"subprocess.Popen([sys.executable, '-c', {child!r}]); "
                "time.sleep(2)"
            )

            with (
                patch.dict(
                    os.environ, {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: "1"}
                ),
                patch.object(
                    MODULE,
                    "remaining_timeout",
                    side_effect=self.timeout_after_file_exists(child_ready),
                ),
                self.assertRaises(subprocess.TimeoutExpired),
            ):
                MODULE.run(
                    [sys.executable, "-c", parent],
                    log_path=root / "internal-process-tree.log",
                    timeout_seconds=0.2,
                )
            self.assertTrue(child_ready.exists())
            time.sleep(0.9)
            self.assertFalse(orphan_output.exists())

    def test_internal_lane_commands_use_a_dedicated_unix_process_group(self) -> None:
        with (
            patch.object(MODULE.sys, "platform", "linux"),
            patch.dict(
                os.environ,
                {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: "1"},
            ),
        ):
            options = MODULE.process_group_options()

        self.assertEqual({"start_new_session": True}, options)

    def test_unix_group_termination_survives_an_exited_root_process(self) -> None:
        fake_process = MagicMock()
        fake_process.poll.return_value = 0
        boundary = MODULE.ProcessTerminationBoundary(unix_process_group_id=4321)
        with (
            patch.object(MODULE.sys, "platform", "linux"),
            patch.object(
                MODULE,
                "PROCESS_TERMINATION_BOUNDARIES",
                {fake_process: boundary},
            ),
            patch.object(MODULE.os, "killpg", create=True) as kill_group,
            patch.object(MODULE.signal, "SIGKILL", 9, create=True),
        ):
            MODULE.terminate_process_tree(fake_process)

        kill_group.assert_called_once_with(4321, 9)
        fake_process.kill.assert_not_called()
        fake_process.wait.assert_called_once_with(
            timeout=MODULE.PROCESS_TERMINATION_TIMEOUT_SECONDS
        )

    def test_unix_registration_uses_the_childs_actual_process_group(self) -> None:
        fake_process = MagicMock()
        fake_process.pid = 1234
        with (
            patch.object(MODULE.sys, "platform", "linux"),
            patch.dict(
                os.environ,
                {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: "1"},
            ),
            patch.object(MODULE.os, "getpgid", return_value=4321, create=True),
        ):
            MODULE.register_active_process(fake_process)
            try:
                boundary = MODULE.PROCESS_TERMINATION_BOUNDARIES[fake_process]
            finally:
                MODULE.unregister_active_process(fake_process)

        self.assertEqual(4321, boundary.unix_process_group_id)

    def test_unix_registration_falls_back_after_the_child_root_exits(self) -> None:
        fake_process = MagicMock()
        fake_process.pid = 1234
        with (
            patch.object(MODULE.sys, "platform", "linux"),
            patch.dict(
                os.environ,
                {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: "1"},
            ),
            patch.object(
                MODULE.os,
                "getpgid",
                side_effect=ProcessLookupError,
                create=True,
            ),
        ):
            MODULE.register_active_process(fake_process)
            try:
                boundary = MODULE.PROCESS_TERMINATION_BOUNDARIES[fake_process]
            finally:
                MODULE.unregister_active_process(fake_process)

        self.assertEqual(1234, boundary.unix_process_group_id)

    def test_cleanup_ceiling_is_shared_and_cannot_extend_the_current_lane_deadline(
        self,
    ) -> None:
        lane_token = MODULE.LANE_DEADLINE.set(200)
        cleanup_token = MODULE.CLEANUP_DEADLINE.set(130)
        try:
            with patch.object(MODULE, "monotonic", return_value=100):
                first_timeout = MODULE.remaining_timeout(MODULE.CLEANUP_TIMEOUT_SECONDS)
            with patch.object(MODULE, "monotonic", return_value=120):
                second_timeout = MODULE.remaining_timeout(
                    MODULE.CLEANUP_TIMEOUT_SECONDS
                )
        finally:
            MODULE.CLEANUP_DEADLINE.reset(cleanup_token)
            MODULE.LANE_DEADLINE.reset(lane_token)

        self.assertEqual(30, first_timeout)
        self.assertEqual(10, second_timeout)

    def test_report_uses_declared_lane_order_and_one_aggregate_summary(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            for name in ("structure", "python", "dotnet"):
                (root / f"{name}.log").write_text(f"{name}\n", encoding="utf-8")
            results = (
                MODULE.LaneResult("structure", True, 3.0, root / "structure.log"),
                MODULE.LaneResult(
                    "python",
                    False,
                    2.0,
                    root / "python.log",
                    "RuntimeError: simulated",
                ),
                MODULE.LaneResult("dotnet", True, 1.0, root / "dotnet.log"),
            )
            output = io.StringIO()
            with contextlib.redirect_stdout(output):
                MODULE.report_lane_results(results)

        report = output.getvalue()
        self.assertLess(
            report.index("=== structure lane"), report.index("=== python lane")
        )
        self.assertLess(
            report.index("=== python lane"), report.index("=== dotnet lane")
        )
        self.assertIn("[lane failed] RuntimeError: simulated", report)
        self.assertEqual(1, report.count("Verification lane summary:"))

    def test_report_replaces_invalid_log_bytes_without_losing_lane_summary(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            log_path = root / "python.log"
            log_path.write_bytes(b"before\xffafter\n")
            result = MODULE.LaneResult("python", True, 1.0, log_path)
            output = io.StringIO()
            with contextlib.redirect_stdout(output):
                MODULE.report_lane_results([result])

        self.assertIn("before\ufffdafter", output.getvalue())
        self.assertIn("Verification lane summary:", output.getvalue())

    def test_single_lane_capture_does_not_reread_the_complete_log(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            log_path = Path(temporary) / "single.log"
            with patch.object(
                Path,
                "read_bytes",
                side_effect=AssertionError("complete log reread"),
            ):
                MODULE._run_to_logs(
                    [sys.executable, "-c", "print('bounded output')"],
                    log_paths=(log_path,),
                    cwd=ROOT,
                    environment=None,
                    echo=False,
                )

            self.assertIn("bounded output", log_path.read_text(encoding="utf-8"))

    def test_uncaptured_command_emits_its_duration(self) -> None:
        fake_process = MagicMock()
        fake_process.wait.return_value = 0
        output = io.StringIO()
        with (
            patch.object(MODULE, "monotonic", side_effect=[10.0, 12.34]),
            patch.object(MODULE, "start_owned_process", return_value=fake_process),
            patch.object(MODULE, "unregister_active_process"),
            contextlib.redirect_stdout(output),
        ):
            MODULE.run(["tool", "check"])

        self.assertIn("Command timing: 2.3s", output.getvalue())

    def test_captured_failed_command_emits_its_duration(self) -> None:
        fake_process = MagicMock()
        fake_process.wait.return_value = 7
        with tempfile.TemporaryDirectory() as temporary:
            log_path = Path(temporary) / "failed.log"
            with (
                patch.object(MODULE, "monotonic", side_effect=[10.0, 12.34]),
                patch.object(MODULE, "start_owned_process", return_value=fake_process),
                patch.object(MODULE, "unregister_active_process"),
                self.assertRaises(subprocess.CalledProcessError),
            ):
                MODULE._run_to_logs(
                    ["tool", "check"],
                    log_paths=(log_path,),
                    cwd=ROOT,
                    environment=None,
                    echo=False,
                )

            logged = log_path.read_text(encoding="utf-8")

        self.assertIn("Command timing: 2.3s", logged)

    def test_lane_report_streams_logs_without_reading_the_complete_file(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            log_path = Path(temporary) / "python.log"
            log_path.write_bytes(b"before\xffafter\n")
            output = io.StringIO()
            with (
                patch.object(
                    Path,
                    "read_text",
                    side_effect=AssertionError("complete log read"),
                ),
                contextlib.redirect_stdout(output),
            ):
                MODULE.report_lane_results(
                    [MODULE.LaneResult("python", True, 1.0, log_path)]
                )

        self.assertIn("before\ufffdafter", output.getvalue())
        self.assertIn("Verification lane summary:", output.getvalue())

    def test_stream_log_tail_mirrors_only_appended_bytes_across_utf8_chunks(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            primary = root / "primary.log"
            mirror = root / "mirror.log"
            historical = b"historical|"
            appended = "before-\u20ac-after".encode()
            primary.write_bytes(historical + appended)
            mirror.write_bytes(b"mirror-prefix|")
            output = io.StringIO()
            with (
                patch.object(MODULE, "LOG_STREAM_CHUNK_BYTES", 2),
                contextlib.redirect_stdout(output),
            ):
                MODULE.stream_log_tail(
                    primary,
                    start_offset=len(historical),
                    mirror_paths=(mirror,),
                    echo=True,
                )

            mirrored = mirror.read_bytes()

        self.assertEqual(b"mirror-prefix|" + appended, mirrored)
        self.assertEqual(appended.decode(), output.getvalue())

    def test_stream_log_tail_preserves_replacement_for_split_invalid_utf8(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            primary = Path(temporary) / "invalid.log"
            invalid = b"before-\xe2\x82-after"
            primary.write_bytes(invalid)
            output = io.StringIO()
            with (
                patch.object(MODULE, "LOG_STREAM_CHUNK_BYTES", 2),
                contextlib.redirect_stdout(output),
            ):
                MODULE.stream_log_tail(
                    primary,
                    start_offset=0,
                    echo=True,
                )

        self.assertEqual(invalid.decode("utf-8", errors="replace"), output.getvalue())

    def test_stream_log_tail_escapes_text_the_console_cannot_encode(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            primary = Path(temporary) / "invalid.log"
            primary.write_bytes(b"before-\xff-after")
            raw_console = io.BytesIO()
            console = io.TextIOWrapper(
                raw_console,
                encoding="cp950",
                errors="strict",
                newline="",
            )
            try:
                with patch.object(MODULE.sys, "stdout", console):
                    MODULE.stream_log_tail(
                        primary,
                        start_offset=0,
                        echo=True,
                    )
                console.flush()
                rendered = raw_console.getvalue().decode("cp950")
            finally:
                console.detach()

        self.assertEqual(r"before-\ufffd-after", rendered)

    def test_windows_dotnet_only_plan_selects_platform_orchestration_owner(
        self,
    ) -> None:
        with patch.object(MODULE.sys, "platform", "win32"):
            lanes = MODULE.selected_lanes(
                MODULE.parse_args(["--skip-python", "--skip-structure"])
            )

        self.assertEqual(["dotnet"], [lane.name for lane in lanes])
        self.assertEqual("dotnet-windows", lanes[0].internal_name)

    def test_windows_platform_owner_runs_only_the_job_object_integration(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            log_path = Path(temporary) / "dotnet.log"
            with patch.object(MODULE, "run") as run_command:
                MODULE.verify_windows_process_orchestration(log_path)

        run_command.assert_called_once_with(
            [
                sys.executable,
                "-m",
                "unittest",
                MODULE.WINDOWS_PROCESS_ORCHESTRATION_TEST,
            ],
            log_path=log_path,
        )

    def test_public_invocation_rejects_an_empty_verification_plan(self) -> None:
        with (
            patch.object(
                sys,
                "argv",
                [
                    str(SCRIPT),
                    "--skip-structure",
                    "--skip-python",
                    "--skip-dotnet",
                ],
            ),
            patch.dict(
                os.environ,
                {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""},
            ),
            patch.object(MODULE, "run_lanes") as run_lanes,
            contextlib.redirect_stdout(io.StringIO()),
            contextlib.redirect_stderr(io.StringIO()),
            self.nested_public_verifier_invocation(),
        ):
            result = MODULE.main()

        self.assertEqual(1, result)
        run_lanes.assert_not_called()

    def test_main_returns_sigterm_exit_code_after_owned_cleanup_path(self) -> None:
        cancellation = threading.Event()
        owned_session: Path | None = None

        def request_sigterm(_args: argparse.Namespace) -> int:
            nonlocal owned_session
            owned_session = Path(os.environ["NFC_TEST_SESSION_ROOT"])
            signal.raise_signal(signal.SIGTERM)
            return 0

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            stale = root / "sessions" / "stale"
            stale.mkdir(parents=True)
            (stale / "keep.txt").write_text("keep", encoding="utf-8")
            coverage = root / "coverage"
            upload = root / "upload"
            coverage.mkdir()
            upload.mkdir()
            (coverage / "sentinel").write_text("coverage", encoding="utf-8")
            (upload / "sentinel").write_text("upload", encoding="utf-8")
            with self.verifier_environment(
                NFC_TEST_AREA_ROOT=str(root),
                TEMP="prior-temp",
                TMP="prior-tmp",
                TMPDIR="prior-tmpdir",
            ):
                original_tempdir = tempfile.tempdir
                original_dotnet_work = MODULE.DOTNET_COVERAGE_WORK_ROOT
                original_ci_work = MODULE.CI_DOTNET_EVIDENCE_ROOT
                with (
                    patch.object(
                        MODULE, "PROCESS_CANCELLATION_REQUESTED", cancellation
                    ),
                    patch.object(
                        MODULE,
                        "parse_args",
                        return_value=MagicMock(internal_lane=None),
                    ),
                    patch.object(
                        MODULE,
                        "execute_verification",
                        side_effect=request_sigterm,
                    ),
                    patch.object(MODULE, "COVERAGE_ROOT", coverage),
                    patch.object(MODULE, "CI_DOTNET_UPLOAD_ROOT", upload),
                ):
                    result = MODULE.main()
                self.assertEqual("prior-temp", os.environ["TEMP"])
                self.assertEqual("prior-tmp", os.environ["TMP"])
                self.assertEqual("prior-tmpdir", os.environ["TMPDIR"])
                self.assertEqual(original_tempdir, tempfile.tempdir)
                self.assertEqual(original_dotnet_work, MODULE.DOTNET_COVERAGE_WORK_ROOT)
                self.assertEqual(original_ci_work, MODULE.CI_DOTNET_EVIDENCE_ROOT)

            assert owned_session is not None
            self.assertFalse(owned_session.exists())
            self.assertEqual("keep", (stale / "keep.txt").read_text(encoding="utf-8"))
            self.assertEqual(
                "coverage", (coverage / "sentinel").read_text(encoding="utf-8")
            )
            self.assertEqual(
                "upload", (upload / "sentinel").read_text(encoding="utf-8")
            )

        self.assertEqual(128 + signal.SIGTERM, result)
        self.assertFalse(cancellation.is_set())

    def test_sigterm_main_does_not_poison_the_next_owned_command(self) -> None:
        def request_sigterm(_args: argparse.Namespace) -> int:
            signal.raise_signal(signal.SIGTERM)
            return 0

        MODULE.PROCESS_CANCELLATION_REQUESTED.clear()
        try:
            with tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                command_log = root / "after-sigterm.log"
                with (
                    self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)),
                    patch.object(
                        MODULE,
                        "parse_args",
                        return_value=MagicMock(internal_lane=None),
                    ),
                    patch.object(
                        MODULE,
                        "execute_verification",
                        side_effect=request_sigterm,
                    ),
                    contextlib.redirect_stdout(io.StringIO()),
                ):
                    self.assertEqual(128 + signal.SIGTERM, MODULE.main())
                    self.assertFalse(MODULE.PROCESS_CANCELLATION_REQUESTED.is_set())
                    MODULE.run(
                        [sys.executable, "-c", "print('after-sigterm')"],
                        cwd=root,
                        log_path=command_log,
                    )

                self.assertIn("after-sigterm", command_log.read_text(encoding="utf-8"))
        finally:
            MODULE.PROCESS_CANCELLATION_REQUESTED.clear()

    def test_idle_worker_cleanup_warnings_are_written_to_the_active_lane_log(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            log_path = Path(temporary) / "dotnet.log"
            with (
                patch.object(MODULE.sys, "platform", "win32"),
                patch.object(MODULE.shutil, "which", return_value="powershell"),
                patch.object(
                    MODULE,
                    "_run_to_logs",
                    side_effect=subprocess.TimeoutExpired("cleanup", 30),
                ),
            ):
                MODULE.stop_idle_build_workers(log_path, timeout_seconds=30)

            logged = log_path.read_text(encoding="utf-8")

        self.assertIn(
            "warning: idle Avalonia build worker cleanup exceeded its timeout.", logged
        )

    def test_idle_worker_cleanup_timeout_without_lane_log_remains_best_effort(
        self,
    ) -> None:
        with (
            patch.object(MODULE.sys, "platform", "win32"),
            patch.object(MODULE.shutil, "which", return_value="powershell"),
            patch.object(
                MODULE,
                "run",
                side_effect=subprocess.TimeoutExpired("cleanup", 30),
            ),
            patch.object(MODULE, "write_cleanup_warning") as write_warning,
        ):
            MODULE.stop_idle_build_workers(None, timeout_seconds=30)

        write_warning.assert_called_once_with(
            "warning: idle Avalonia build worker cleanup exceeded its timeout.",
            None,
        )

    def test_idle_worker_cleanup_without_lane_log_uses_timed_runner(self) -> None:
        with (
            patch.object(MODULE.sys, "platform", "win32"),
            patch.object(MODULE.shutil, "which", return_value="powershell"),
            patch.object(MODULE, "run") as timed_run,
        ):
            MODULE.stop_idle_build_workers(None, timeout_seconds=30)

        timed_run.assert_called_once()
        self.assertEqual(
            30,
            timed_run.call_args.kwargs["timeout_seconds"],
        )

    def test_idle_worker_cleanup_nonzero_without_lane_log_remains_a_warning(
        self,
    ) -> None:
        with (
            patch.object(MODULE.sys, "platform", "win32"),
            patch.object(MODULE.shutil, "which", return_value="powershell"),
            patch.object(
                MODULE,
                "run",
                side_effect=subprocess.CalledProcessError(7, ["powershell"]),
            ),
            patch.object(MODULE, "write_cleanup_warning") as write_warning,
        ):
            MODULE.stop_idle_build_workers(None, timeout_seconds=30)

        write_warning.assert_called_once_with(
            "warning: idle Avalonia build worker cleanup returned exit code 7.",
            None,
        )

    def test_dotnet_build_mirrors_the_ci_upload_log_once(self) -> None:
        calls: list[tuple[list[str], dict[str, object]]] = []

        def fake_run(command: list[str], **kwargs: object) -> None:
            calls.append((command, kwargs))
            mirror = kwargs.get("mirror_log_path")
            if isinstance(mirror, Path):
                mirror.write_text("build output\n", encoding="utf-8")

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            ci_log = root / "ci-build.log"
            with (
                patch.dict(os.environ, {"NFC_DOTNET_BUILD_LOG": str(ci_log)}),
                patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
                patch.object(
                    MODULE,
                    "reset_coverage_directory",
                    return_value=root / "coverage",
                ),
                patch.object(MODULE, "run", side_effect=fake_run),
                patch.object(MODULE, "collect_local_dotnet_coverage"),
                patch.object(MODULE, "stop_idle_build_workers"),
            ):
                MODULE.verify_dotnet(root / "dotnet.log")

            build_calls = [
                kwargs
                for command, kwargs in calls
                if len(command) > 1 and command[1] == "build"
            ]
            ci_log_text = ci_log.read_text(encoding="utf-8")

        self.assertEqual(1, len(build_calls))
        self.assertEqual(ci_log, build_calls[0]["mirror_log_path"])
        self.assertEqual("build output\n", ci_log_text)

    def test_dotnet_lane_owns_restore_source_evaluation_and_coverage_in_order(
        self,
    ) -> None:
        commands: list[list[str]] = []
        with tempfile.TemporaryDirectory() as temporary:
            coverage_directory = Path(temporary) / "dotnet"
            with (
                patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
                patch.object(
                    MODULE,
                    "reset_coverage_directory",
                    return_value=coverage_directory,
                ),
                patch.object(
                    MODULE,
                    "run",
                    side_effect=lambda command, **_kwargs: commands.append(command),
                ),
                patch.object(
                    MODULE,
                    "collect_local_dotnet_coverage",
                    side_effect=lambda *_args, **_kwargs: commands.append(
                        ["collect-local-dotnet-coverage"]
                    ),
                ) as collect_coverage,
                patch.object(MODULE, "stop_idle_build_workers"),
            ):
                MODULE.verify_dotnet()

        restore_index = commands.index(
            ["dotnet", "restore", str(MODULE.SOLUTION), "--locked-mode"]
        )
        ownership_index = commands.index(
            [
                sys.executable,
                "scripts/validate_repository.py",
                "--evaluated-source-ownership-only",
            ]
        )
        build_index = commands.index(
            [
                "dotnet",
                "build",
                str(MODULE.SOLUTION),
                "-c",
                "Release",
                "--no-restore",
            ]
        )
        format_index = next(
            index
            for index, command in enumerate(commands)
            if len(command) > 1 and command[1] == "format"
        )
        format_command = commands[format_index]
        collect_index = commands.index(["collect-local-dotnet-coverage"])

        self.assertLess(restore_index, ownership_index)
        self.assertLess(ownership_index, format_index)
        self.assertLess(format_index, build_index)
        self.assertLess(build_index, collect_index)
        self.assertEqual(
            [
                "dotnet",
                "format",
                str(MODULE.SOLUTION),
                "whitespace",
                "--verify-no-changes",
                "--no-restore",
            ],
            format_command,
        )
        self.assertFalse(any("test" in command for command in commands))
        collect_coverage.assert_called_once()
        self.assertEqual(
            coverage_directory,
            collect_coverage.call_args.args[1],
        )

    def test_locked_solution_restore_checks_inventory_then_fetches_before_restore(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            lock, solution = self.create_solution_lock_fixture(
                root, b'{"version":2,"dependencies":{"net10.0":{}}}'
            )
            execute = MagicMock()
            with patch.object(MODULE, "run", execute):
                MODULE.run_locked_solution_restore(
                    "dotnet",
                    environment={"PATH": "test"},
                    log_path=None,
                    repository_root=root,
                    solution=solution,
                )
            self.assertEqual(
                execute.call_args_list,
                [
                    call(
                        [sys.executable, "-B", str(root / "scripts/fetch_core_packages.py"),
                         "--manifest", str(root / "core-packages.json")],
                        environment={"PATH": "test"}, log_path=None,
                    ),
                    call(
                        ["dotnet", "restore", str(solution), "--locked-mode"],
                        environment={"PATH": "test"}, log_path=None,
                    ),
                ],
            )

            lock.unlink()
            execute.reset_mock()
            with (
                patch.object(MODULE, "run", execute),
                self.assertRaisesRegex(RuntimeError, "missing solution package lock"),
            ):
                MODULE.run_locked_solution_restore(
                    "dotnet",
                    environment={},
                    log_path=None,
                    repository_root=root,
                    solution=solution,
                )
            execute.assert_not_called()

    def test_core_fetch_failure_stops_restore_and_keeps_its_diagnostic(self) -> None:
        for exit_code in (1, 2):
            with self.subTest(exit_code=exit_code), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                _, solution = self.create_solution_lock_fixture(root, b'{"version":2}')
                fetch_script = root / "scripts/fetch_core_packages.py"
                fetch_script.parent.mkdir()
                fetch_script.write_text(
                    "import sys\nprint('core-packages: verification failed', file=sys.stderr)\n"
                    f"sys.exit({exit_code})\n", encoding="utf-8",
                )
                log = root / "restore.log"
                actual_run = MODULE.run

                def execute_fetch(command: list[str], **kwargs: object) -> None:
                    self.assertNotEqual(command[0], "dotnet", "restore ran after fetch failure")
                    actual_run(command, **kwargs)

                with patch.object(MODULE, "run", side_effect=execute_fetch) as execute:
                    with self.assertRaises(subprocess.CalledProcessError) as failure:
                        MODULE.run_locked_solution_restore(
                            "dotnet", environment=os.environ.copy(), log_path=log,
                            repository_root=root, solution=solution,
                        )
                self.assertEqual(failure.exception.returncode, exit_code)
                execute.assert_called_once()
                self.assertEqual(execute.call_args.args[0][0:2], [sys.executable, "-B"])
                self.assertIn("core-packages: verification failed", log.read_text(encoding="utf-8"))

    def test_solution_locks_reject_build_tools_outside_src_and_tests(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            _, solution = self.create_solution_lock_fixture(root, b'{"version":2,"dependencies":{"net10.0":{}}}')
            self.assertEqual(26, len(MODULE.solution_package_lock_paths(root, solution)))
            solution.write_text(solution.read_text(encoding="utf-8").replace(
                "src/Product24/Product24.csproj",
                "eng/unlisted/Unlisted.csproj"), encoding="utf-8")
            with self.assertRaisesRegex(RuntimeError, "invalid solution project path"):
                MODULE.solution_package_lock_paths(root, solution)

    def create_solution_lock_fixture(
        self, root: Path, lock_bytes: bytes
    ) -> tuple[Path, Path]:
        projects: list[Path] = []
        for index in range(26):
            name = "Product" if index == 0 else f"Product{index:02d}"
            project = root / "src" / name / f"{name}.csproj"
            if index == 25:
                project = root / "tests/NvtFwCombiner.CatalogProbe/NvtFwCombiner.CatalogProbe.csproj"
            project.parent.mkdir(parents=True)
            project.write_text("<Project />", encoding="utf-8")
            (project.parent / "packages.lock.json").write_bytes(lock_bytes)
            projects.append(project)
        lock = projects[0].parent / "packages.lock.json"
        solution = root / "NvtFwCombiner.slnx"
        solution.write_text(
            "<Solution>"
            + "".join(
                f'<Project Path="{project.relative_to(root).as_posix()}" />'
                for project in projects
            )
            + "</Solution>",
            encoding="utf-8",
        )
        return lock, solution

    def test_solution_lock_inventory_includes_catalog_probe_and_rejects_omission(self) -> None:
        locks = MODULE.solution_package_lock_paths()
        self.assertEqual(26, len(locks))
        self.assertIn(ROOT / "tests/NvtFwCombiner.CatalogProbe/packages.lock.json", locks)
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            _, solution = self.create_solution_lock_fixture(root, b'{"version":2,"dependencies":{}}')
            solution.write_text(solution.read_text(encoding="utf-8").replace(
                '<Project Path="tests/NvtFwCombiner.CatalogProbe/NvtFwCombiner.CatalogProbe.csproj" />',
                ''), encoding="utf-8")
            with self.assertRaisesRegex(RuntimeError, "exactly 26 projects and locks"):
                MODULE.solution_package_lock_paths(root, solution)

    def test_solution_restore_rejects_invalid_or_duplicate_project_inventory(
        self,
    ) -> None:
        for invalid_project in (
            "../Escape/Escape.csproj",
            "src/./Product/Product.csproj",
            "src/Product/Product.csproj",
        ):
            with (
                self.subTest(project=invalid_project),
                tempfile.TemporaryDirectory() as temporary,
            ):
                root = Path(temporary)
                _, solution = self.create_solution_lock_fixture(
                    root, b'{"version":1,"dependencies":{"net10.0":{}}}'
                )
                document = MODULE.ET.parse(solution)
                MODULE.ET.SubElement(
                    document.getroot(), "Project", Path=invalid_project
                )
                document.write(solution, encoding="utf-8")
                execute = MagicMock()
                with (
                    patch.object(MODULE, "run", execute),
                    self.assertRaises(RuntimeError),
                ):
                    MODULE.run_locked_solution_restore(
                        "dotnet",
                        environment={},
                        log_path=None,
                        repository_root=root,
                        solution=solution,
                    )
                execute.assert_not_called()

    def test_solution_restore_rejects_reparse_owned_lock_before_running(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            lock, solution = self.create_solution_lock_fixture(
                root, b'{"version":1,"dependencies":{"net10.0":{}}}'
            )
            execute = MagicMock()
            actual_is_reparse = MODULE.is_reparse_point

            with (
                patch.object(
                    MODULE,
                    "is_reparse_point",
                    side_effect=lambda path: path == lock or actual_is_reparse(path),
                ),
                patch.object(MODULE, "run", execute),
                self.assertRaisesRegex(RuntimeError, "reparse-point"),
            ):
                MODULE.run_locked_solution_restore(
                    "dotnet",
                    environment={},
                    log_path=None,
                    repository_root=root,
                    solution=solution,
                )
            execute.assert_not_called()

    def test_dotnet_build_plan_routes_restore_through_one_explicit_owner(self) -> None:
        restore = MagicMock()
        commands: list[list[str]] = []
        with (
            patch.object(MODULE, "run", side_effect=lambda command, **_k: commands.append(command)),
            patch.object(
                MODULE,
                "run_locked_solution_restore",
                restore,
            ),
        ):
            MODULE.run_dotnet_build_plan("dotnet", environment={}, log_path=None)

        restore.assert_called_once_with(
            "dotnet",
            environment={},
            log_path=None,
            repository_root=MODULE.ROOT,
            solution=MODULE.SOLUTION,
        )
        self.assertEqual(["dotnet", "--version"], commands[0])
        self.assertFalse(any(command[1] == "restore" for command in commands))

    def test_local_dotnet_preserves_primary_and_cleanup_failures(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            with (
                patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
                patch.object(
                    MODULE,
                    "reset_coverage_directory",
                    return_value=root / "coverage",
                ),
                patch.object(
                    MODULE,
                    "run_dotnet_build_plan",
                    side_effect=RuntimeError("primary probe"),
                ),
                patch.object(
                    MODULE,
                    "cleanup_dotnet_batch",
                    side_effect=RuntimeError("cleanup probe"),
                ),
                self.assertRaisesRegex(
                    RuntimeError,
                    "primary probe.*cleanup also failed.*cleanup probe",
                ),
            ):
                MODULE.verify_dotnet()

    def test_nested_dotnet_cancellation_stays_latched_through_outer_cleanup(
        self,
    ) -> None:
        projects = (
            MODULE.CiDotnetProject("tests/First/First.Tests.csproj"),
            MODULE.CiDotnetProject("tests/Second/Second.Tests.csproj"),
        )
        cancellation = threading.Event()
        cancellation_handoffs: list[str] = []

        def cancelled_project(*_args: object, **_kwargs: object) -> None:
            raise MODULE.VerificationTerminationRequested("cancel probe")

        def cancel_active() -> None:
            cancellation_handoffs.append("cancel")
            cancellation.set()

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            coverage = root / "coverage"
            coverage.mkdir()
            work = root / "work"
            with (
                patch.object(MODULE, "PROCESS_CANCELLATION_REQUESTED", cancellation),
                patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
                patch.object(
                    MODULE,
                    "reset_coverage_directory",
                    return_value=coverage,
                ),
                patch.object(MODULE, "DOTNET_COVERAGE_WORK_ROOT", work),
                patch.object(MODULE, "ROOT", root),
                patch.object(MODULE, "run_dotnet_build_plan"),
                patch.object(MODULE, "run_dotnet_commands"),
                patch.object(
                    MODULE, "flatten_ci_dotnet_projects", return_value=projects
                ),
                patch.object(
                    MODULE,
                    "resolve_coverlet_adapter_path",
                    return_value=root / "adapter",
                ),
                patch.object(
                    MODULE,
                    "prepare_local_dotnet_coverage_stage",
                    side_effect=lambda project, *_args, **_kwargs: (
                        MODULE.LocalDotnetCoverageStage(
                            project,
                            root / project.name / "source",
                            work / project.name / "shadow",
                            work / project.name / f"{project.name}.dll",
                            work / project.name / "discovered-tests.txt",
                            coverage / project.name,
                            {},
                            (),
                        )
                    ),
                ),
                patch.object(
                    MODULE,
                    "run_local_dotnet_coverage_project",
                    side_effect=cancelled_project,
                ),
                patch.object(
                    MODULE,
                    "cancel_active_processes_after_handoffs",
                    side_effect=cancel_active,
                ),
                patch.object(MODULE, "run") as run_command,
                patch.object(MODULE, "stop_idle_build_workers") as stop_idle_workers,
                self.assertRaises(MODULE.VerificationTerminationRequested),
            ):
                MODULE.verify_dotnet()

            self.assertTrue(cancellation.is_set())
            self.assertEqual(["cancel"], cancellation_handoffs)
            run_command.assert_not_called()
            stop_idle_workers.assert_not_called()

    def test_local_vstest_command_uses_one_shadow_assembly_and_pinned_collector(
        self,
    ) -> None:
        assembly = Path("shadow/Probe.Tests/bin/Release/net10.0/Probe.Tests.dll")
        adapter = Path(".packages/coverlet.collector/6.0.4/build/netstandard2.0")
        results = Path("artifacts/coverage/dotnet/Probe.Tests")

        command = MODULE.local_dotnet_vstest_command(
            "dotnet",
            assembly,
            adapter,
            results,
        )

        self.assertEqual(["dotnet", "vstest", str(assembly)], command[:3])
        self.assertIn(f"--TestAdapterPath:{adapter}", command)
        self.assertIn("--Collect:XPlat Code Coverage", command)
        self.assertIn(f"--ResultsDirectory:{results}", command)
        self.assertIn("--Logger:trx;LogFileName=test-results.trx", command)
        self.assertNotIn("--filter", tuple(part.casefold() for part in command))
        self.assertFalse(any("exclude" in part.casefold() for part in command))
        self.assertEqual(
            "DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Format=json,cobertura",
            command[-1],
        )
        self.assertEqual(
            ["dotnet", "vstest", str(assembly), "--ListTests"],
            MODULE.dotnet_vstest_discovery_command("dotnet", assembly),
        )

    def test_infrastructure_vstest_discovery_and_execution_share_xunit_settings(
        self,
    ) -> None:
        assembly = Path(
            "shadow/NvtFwCombiner.Infrastructure.Tests/bin/Release/net10.0/"
            "NvtFwCombiner.Infrastructure.Tests.dll"
        )
        adapter = Path(".packages/coverlet.collector/6.0.4/build/netstandard2.0")
        results = Path("artifacts/coverage/dotnet/NvtFwCombiner.Infrastructure.Tests")
        expected_settings = [
            "DataCollectionRunSettings.DataCollectors.DataCollector."
            "Configuration.Format=json,cobertura",
            "xUnit.ParallelizeTestCollections=false",
            "xUnit.MaxParallelThreads=1",
            "xUnit.DiagnosticMessages=true",
            "xUnit.LongRunningTestSeconds=30",
        ]

        local_command = MODULE.local_dotnet_vstest_command(
            "dotnet",
            assembly,
            adapter,
            results,
        )
        discovery_command = MODULE.dotnet_vstest_discovery_command(
            "dotnet",
            assembly,
        )
        self.assertEqual(expected_settings, local_command[-len(expected_settings):])
        self.assertEqual(["--", *expected_settings[1:]], discovery_command[-5:])
        self.assertFalse(any(part.startswith("xUnit.Seed=") for part in local_command))
        self.assertFalse(
            any(part.startswith("xUnit.Seed=") for part in discovery_command)
        )

        ordinary_assembly = Path(
            "shadow/NvtFwCombiner.Domain.Tests/bin/Release/net10.0/"
            "NvtFwCombiner.Domain.Tests.dll"
        )
        ordinary_local = MODULE.local_dotnet_vstest_command(
            "dotnet",
            ordinary_assembly,
            adapter,
            results,
        )
        ordinary_discovery = MODULE.dotnet_vstest_discovery_command(
            "dotnet",
            ordinary_assembly,
        )
        self.assertFalse(any(part.startswith("xUnit.Seed=") for part in ordinary_local))
        self.assertFalse(
            any(part.startswith("xUnit.Seed=") for part in ordinary_discovery)
        )
        self.assertFalse(any(part.startswith("xUnit.") for part in ordinary_local))
        self.assertFalse(any(part.startswith("xUnit.") for part in ordinary_discovery))

    def test_coverlet_adapter_comes_only_from_baseline_and_repository_packages(
        self,
    ) -> None:
        with (
            patch.dict(os.environ, {"NUGET_PACKAGES": ""}),
            tempfile.TemporaryDirectory() as temporary,
        ):
            root = Path(temporary)
            adapter = root / ".packages/coverlet.collector/6.0.4/build/netstandard2.0"
            adapter.mkdir(parents=True)
            (adapter / "coverlet.collector.dll").write_bytes(b"collector")
            (adapter / "coverlet.collector.deps.json").write_text(
                "{}", encoding="utf-8"
            )

            resolved = MODULE.resolve_coverlet_adapter_path(
                root,
                {
                    "collection": {
                        "dotnet": {
                            "collector": "coverlet.collector",
                            "version": "6.0.4",
                            "format": "json,cobertura",
                        }
                    }
                },
            )

            self.assertEqual(adapter, resolved)

            with self.assertRaisesRegex(RuntimeError, "collector version"):
                MODULE.resolve_coverlet_adapter_path(
                    root,
                    {
                        "collection": {
                            "dotnet": {
                                "collector": "coverlet.collector",
                                "version": "../global-cache",
                                "format": "json,cobertura",
                            }
                        }
                    },
                )

            (adapter / "coverlet.collector.dll").unlink()
            with self.assertRaisesRegex(RuntimeError, "coverlet.collector.dll"):
                MODULE.resolve_coverlet_adapter_path(
                    root,
                    {
                        "collection": {
                            "dotnet": {
                                "collector": "coverlet.collector",
                                "version": "6.0.4",
                                "format": "json,cobertura",
                            }
                        }
                    },
                )

    def test_coverlet_adapter_rejects_a_link_before_vstest(self) -> None:
        with (
            patch.dict(os.environ, {"NUGET_PACKAGES": ""}),
            tempfile.TemporaryDirectory() as temporary,
        ):
            root = Path(temporary)
            external = root / "external"
            external.mkdir()
            (external / "coverlet.collector.dll").write_bytes(b"collector")
            (external / "coverlet.collector.deps.json").write_text(
                "{}", encoding="utf-8"
            )
            adapter = root / ".packages/coverlet.collector/6.0.4/build/netstandard2.0"
            adapter.parent.mkdir(parents=True)
            try:
                adapter.symlink_to(external, target_is_directory=True)
            except OSError as error:
                self.skipTest(f"directory symlinks are unavailable: {error}")

            with self.assertRaisesRegex(RuntimeError, "reparse|symbolic|junction"):
                MODULE.resolve_coverlet_adapter_path(
                    root,
                    {
                        "collection": {
                            "dotnet": {
                                "collector": "coverlet.collector",
                                "version": "6.0.4",
                                "format": "json,cobertura",
                            }
                        }
                    },
                )

    def test_shadow_snapshot_is_exact_and_detects_source_or_destination_mutation(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            source = root / "source/bin/Release/net10.0"
            destination = root / "work/Probe.Tests/bin/Release/net10.0"
            source.mkdir(parents=True)
            (source / "Probe.Tests.dll").write_bytes(b"test")
            (source / "Probe.Tests.pdb").write_bytes(b"symbols")
            (source / "fixture.bin").write_bytes(b"fixture")

            hashes = MODULE.snapshot_regular_tree(
                source,
                destination,
                source_boundary=root / "source",
                destination_boundary=root / "work",
            )

            self.assertEqual(
                hashes,
                MODULE.regular_tree_hashes(
                    destination,
                    boundary=root / "work",
                    description="shadow output",
                ),
            )
            (destination / "Probe.Tests.dll").write_bytes(b"mutated")
            with self.assertRaisesRegex(RuntimeError, "changed|hash|inventory"):
                MODULE.require_regular_tree_hashes(
                    destination,
                    hashes,
                    boundary=root / "work",
                    description="shadow output",
                )

            original_copy = MODULE.shutil.copyfile
            mutation_done = False

            def mutate_source_after_copy(
                from_path: Path,
                to_path: Path,
                *,
                follow_symlinks: bool = True,
            ) -> str:
                nonlocal mutation_done
                result = original_copy(
                    from_path,
                    to_path,
                    follow_symlinks=follow_symlinks,
                )
                if not mutation_done:
                    Path(from_path).write_bytes(b"changed during copy")
                    mutation_done = True
                return result

            second_destination = root / "work/Second/bin/Release/net10.0"
            with (
                patch.object(
                    MODULE.shutil,
                    "copyfile",
                    side_effect=mutate_source_after_copy,
                ),
                self.assertRaisesRegex(RuntimeError, "changed during snapshot"),
            ):
                MODULE.snapshot_regular_tree(
                    source,
                    second_destination,
                    source_boundary=root / "source",
                    destination_boundary=root / "work",
                )

    def test_shadow_snapshot_rejects_links_and_path_escape(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            source = root / "source/bin/Release/net10.0"
            source.mkdir(parents=True)
            (source / "Probe.Tests.dll").write_bytes(b"test")
            outside = root / "outside"
            outside.mkdir()
            with self.assertRaisesRegex(RuntimeError, "outside|escapes"):
                MODULE.snapshot_regular_tree(
                    source,
                    outside / "shadow",
                    source_boundary=root / "source",
                    destination_boundary=root / "work",
                )

            link = source / "linked.dll"
            try:
                link.symlink_to(root / "outside.dll")
            except OSError as error:
                self.skipTest(f"file symlinks are unavailable: {error}")
            with self.assertRaisesRegex(RuntimeError, "reparse|symbolic|junction"):
                MODULE.regular_tree_hashes(
                    source,
                    boundary=root / "source",
                    description="test output",
                )

    def test_production_dll_and_pdb_must_match_canonical_release(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            test_output = root / "test-output"
            canonical_output = root / "canonical"
            test_output.mkdir()
            canonical_output.mkdir()
            for suffix, content in (("dll", b"binary"), ("pdb", b"symbols")):
                (test_output / f"NvtFwCombiner.Probe.{suffix}").write_bytes(content)
                (canonical_output / f"NvtFwCombiner.Probe.{suffix}").write_bytes(
                    content
                )

            MODULE.require_production_release_matches(
                test_output,
                {"NvtFwCombiner.Probe": canonical_output},
            )

            (test_output / "NvtFwCombiner.Probe.pdb").write_bytes(b"stale")
            with self.assertRaisesRegex(RuntimeError, "PDB|pdb|hash"):
                MODULE.require_production_release_matches(
                    test_output,
                    {"NvtFwCombiner.Probe": canonical_output},
                )

    def test_post_collector_freshness_rejects_canonical_output_mutation(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            source = root / "source"
            source.mkdir()
            source_file = source / "Probe.Tests.dll"
            source_file.write_bytes(b"test")
            canonical = root / "canonical/NvtFwCombiner.Probe.dll"
            canonical.parent.mkdir()
            canonical.write_bytes(b"product")
            shadow = root / "shadow"
            source_hashes = MODULE.snapshot_regular_tree(
                source,
                shadow,
                source_boundary=root,
                destination_boundary=root,
            )
            stage = MODULE.LocalDotnetCoverageStage(
                MODULE.CiDotnetProject("tests/Probe/Probe.Tests.csproj"),
                source,
                shadow,
                shadow / "Probe.Tests.dll",
                root / "discovered-tests.txt",
                root / "results",
                source_hashes,
                ((canonical, MODULE.sha256_file(canonical)),),
            )

            MODULE.require_local_dotnet_sources_unchanged((stage,), root)

            canonical.write_bytes(b"mutated")
            with self.assertRaisesRegex(RuntimeError, "production output hash changed"):
                MODULE.require_local_dotnet_sources_unchanged((stage,), root)

    def test_post_collector_freshness_uses_distinct_repository_and_work_roots(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            owner = Path(temporary)
            repository_root = owner / "repository"
            work_owner_root = owner / "test-area"
            source = repository_root / "source"
            source.mkdir(parents=True)
            source_file = source / "Probe.Tests.dll"
            source_file.write_bytes(b"test")
            canonical = repository_root / "canonical/NvtFwCombiner.Probe.dll"
            canonical.parent.mkdir()
            canonical.write_bytes(b"product")
            shadow = work_owner_root / "work/shadow"
            source_hashes = MODULE.snapshot_regular_tree(
                source,
                shadow,
                source_boundary=repository_root,
                destination_boundary=work_owner_root,
            )
            stage = MODULE.LocalDotnetCoverageStage(
                MODULE.CiDotnetProject("tests/Probe/Probe.Tests.csproj"),
                source,
                shadow,
                shadow / "Probe.Tests.dll",
                work_owner_root / "work/discovered-tests.txt",
                work_owner_root / "results",
                source_hashes,
                ((canonical, MODULE.sha256_file(canonical)),),
            )

            MODULE.require_local_dotnet_sources_unchanged(
                (stage,),
                repository_root,
                work_owner_root,
            )

            source_file.write_bytes(b"mutated")
            with self.assertRaisesRegex(RuntimeError, "canonical test output"):
                MODULE.require_local_dotnet_sources_unchanged(
                    (stage,),
                    repository_root,
                    work_owner_root,
                )
            source_file.write_bytes(b"test")
            (shadow / "Probe.Tests.dll").write_bytes(b"mutated")
            with self.assertRaisesRegex(
                RuntimeError,
                "shadow test output inventory or hash changed",
            ):
                MODULE.require_local_dotnet_sources_unchanged(
                    (stage,),
                    repository_root,
                    work_owner_root,
                )

    def test_post_collector_freshness_rejects_shadow_output_mutation(self) -> None:
        project = MODULE.CiDotnetProject("tests/Probe/Probe.Tests.csproj")
        with tempfile.TemporaryDirectory() as temporary:
            owner = Path(temporary)
            repository_root = owner / "repository"
            work_owner_root = owner / "test-area"
            work = work_owner_root / "work"
            coverage = repository_root / "coverage"
            coverage.mkdir(parents=True)
            source = repository_root / "source/bin/Release/net10.0"
            source.mkdir(parents=True)
            (source / "Probe.Tests.dll").write_bytes(b"test")
            (source / "NvtFwCombiner.Probe.dll").write_bytes(b"product")
            canonical = repository_root / "canonical/NvtFwCombiner.Probe.dll"
            canonical.parent.mkdir()
            canonical.write_bytes(b"product")

            def prepare(*_args: object, **_kwargs: object):
                shadow = work / "12345678/bin/Release/net10.0"
                hashes = MODULE.snapshot_regular_tree(
                    source,
                    shadow,
                    source_boundary=repository_root,
                    destination_boundary=work_owner_root,
                )
                results = coverage / project.name
                results.mkdir()
                return MODULE.LocalDotnetCoverageStage(
                    project,
                    source,
                    shadow,
                    shadow / "Probe.Tests.dll",
                    work / "12345678/discovered-tests.txt",
                    results,
                    hashes,
                    ((canonical, MODULE.sha256_file(canonical)),),
                )

            def mutate_shadow(stage: MODULE.LocalDotnetCoverageStage, *_args: object):
                (stage.shadow_output / "NvtFwCombiner.Probe.dll").write_bytes(
                    b"mutated"
                )

            with (
                patch.object(
                    MODULE, "flatten_ci_dotnet_projects", return_value=(project,)
                ),
                patch.object(
                    MODULE,
                    "resolve_coverlet_adapter_path",
                    return_value=repository_root / "adapter",
                ),
                patch.object(
                    MODULE,
                    "prepare_local_dotnet_coverage_stage",
                    side_effect=prepare,
                ),
                patch.object(
                    MODULE,
                    "run_local_dotnet_coverage_project",
                    side_effect=mutate_shadow,
                ),
                patch.object(MODULE, "verify_coverage") as verify_coverage,
                self.assertRaisesRegex(
                    RuntimeError,
                    "shadow test output inventory or hash changed",
                ),
            ):
                MODULE.collect_local_dotnet_coverage(
                    "dotnet",
                    coverage,
                    work,
                    {},
                    None,
                    repository_root=repository_root,
                    work_owner_root=work_owner_root,
                )

            verify_coverage.assert_not_called()
            self.assertFalse(work.exists())

    def test_canonical_hash_snapshot_cannot_move_between_equality_and_baseline(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            test_output = root / "test-output"
            canonical_output = root / "canonical"
            source = root / "source"
            test_output.mkdir()
            canonical_output.mkdir()
            source.mkdir()
            test_dll = test_output / "NvtFwCombiner.Probe.dll"
            canonical_dll = canonical_output / "NvtFwCombiner.Probe.dll"
            test_dll.write_bytes(b"accepted")
            canonical_dll.write_bytes(b"accepted")
            source_file = source / "Probe.Tests.dll"
            source_file.write_bytes(b"test")
            shadow = root / "shadow"
            source_hashes = MODULE.snapshot_regular_tree(
                source,
                shadow,
                source_boundary=root,
                destination_boundary=root,
            )
            original_hash = MODULE.sha256_file
            canonical_calls = 0

            def mutate_after_first_canonical_hash(path: Path) -> str:
                nonlocal canonical_calls
                value = original_hash(path)
                if Path(path) == canonical_dll:
                    canonical_calls += 1
                    if canonical_calls == 1:
                        canonical_dll.write_bytes(b"changed")
                return value

            with patch.object(
                MODULE,
                "sha256_file",
                side_effect=mutate_after_first_canonical_hash,
            ):
                canonical_hashes = MODULE.require_production_release_matches(
                    test_output,
                    {"NvtFwCombiner.Probe": canonical_output},
                )

            stage = MODULE.LocalDotnetCoverageStage(
                MODULE.CiDotnetProject("tests/Probe/Probe.Tests.csproj"),
                source,
                shadow,
                shadow / "Probe.Tests.dll",
                root / "discovered-tests.txt",
                root / "results",
                source_hashes,
                canonical_hashes,
            )
            with self.assertRaisesRegex(RuntimeError, "production output hash changed"):
                MODULE.require_local_dotnet_sources_unchanged((stage,), root)

    def test_optional_production_pdb_presence_must_be_exact_and_regular(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            test_output = root / "test-output"
            canonical_output = root / "canonical"
            test_output.mkdir()
            canonical_output.mkdir()
            for output in (test_output, canonical_output):
                (output / "NvtFwCombiner.Probe.dll").write_bytes(b"binary")
            test_pdb = test_output / "NvtFwCombiner.Probe.pdb"
            canonical_pdb = canonical_output / "NvtFwCombiner.Probe.pdb"

            canonical_pdb.write_bytes(b"symbols")
            with self.assertRaisesRegex(RuntimeError, "PDB pairing mismatch"):
                MODULE.require_production_release_matches(
                    test_output,
                    {"NvtFwCombiner.Probe": canonical_output},
                )
            canonical_pdb.unlink()
            test_pdb.write_bytes(b"symbols")
            with self.assertRaisesRegex(RuntimeError, "PDB pairing mismatch"):
                MODULE.require_production_release_matches(
                    test_output,
                    {"NvtFwCombiner.Probe": canonical_output},
                )
            test_pdb.unlink()
            canonical_pdb.mkdir()
            with self.assertRaisesRegex(RuntimeError, "non-regular.*PDB"):
                MODULE.require_production_release_matches(
                    test_output,
                    {"NvtFwCombiner.Probe": canonical_output},
                )

    def test_optional_production_pdb_rejects_a_symbolic_link(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            test_output = root / "test-output"
            canonical_output = root / "canonical"
            test_output.mkdir()
            canonical_output.mkdir()
            for output in (test_output, canonical_output):
                (output / "NvtFwCombiner.Probe.dll").write_bytes(b"binary")
            target = root / "symbols.pdb"
            target.write_bytes(b"symbols")
            canonical_pdb = canonical_output / "NvtFwCombiner.Probe.pdb"
            try:
                canonical_pdb.symlink_to(target)
            except OSError as error:
                self.skipTest(f"file symlinks are unavailable: {error}")

            with self.assertRaisesRegex(RuntimeError, "link|reparse"):
                MODULE.require_production_release_matches(
                    test_output,
                    {"NvtFwCombiner.Probe": canonical_output},
                )

    def test_local_shadow_path_is_short_stable_and_preserves_release_suffix(
        self,
    ) -> None:
        project = MODULE.CiDotnetProject(
            "tests/Deep/NvtFwCombiner.DeepFixture.Tests/"
            "NvtFwCombiner.DeepFixture.Tests.csproj",
        )
        expected_token = hashlib.sha256(
            project.relative_path.encode("utf-8")
        ).hexdigest()[:8]
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            source = root / "source/bin/Release/net10.0"
            source.mkdir(parents=True)
            (source / f"{project.name}.dll").write_bytes(b"test")
            work = root / "work"
            coverage = root / "coverage"
            coverage.mkdir()
            release_suffix = Path("bin/Release/net10.0")
            with (
                patch.object(
                    MODULE,
                    "find_project_release_output",
                    return_value=(source, release_suffix),
                ),
                patch.object(
                    MODULE,
                    "canonical_production_release_outputs",
                    return_value={},
                ),
                patch.object(
                    MODULE,
                    "require_production_release_matches",
                    return_value=(),
                ),
            ):
                stage = MODULE.prepare_local_dotnet_coverage_stage(
                    project,
                    work,
                    coverage,
                    repository_root=root,
                )

            self.assertEqual(
                (expected_token, "bin", "Release", "net10.0"),
                stage.shadow_output.relative_to(work).parts,
            )
            self.assertRegex(expected_token, r"^[0-9a-f]{8}$")
            self.assertEqual(
                stage.shadow_output / f"{project.name}.dll",
                stage.test_assembly,
            )
            self.assertNotIn("NvtFwCombiner.DeepFixture.Tests", expected_token)

    def test_local_stage_copies_external_tools_only_for_flagged_project(self) -> None:
        flagged = MODULE.CiDotnetProject(
            "tests/Flagged/Flagged.Tests.csproj",
            requires_external_tools_fixture=True,
        )
        unflagged = MODULE.CiDotnetProject("tests/Plain/Plain.Tests.csproj")
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            external_tools = root / "external-tools"
            (external_tools / "bindings").mkdir(parents=True)
            (external_tools / "bindings/manifest.json").write_text(
                "{}",
                encoding="utf-8",
            )
            work = root / "work"
            coverage = root / "coverage"
            coverage.mkdir()
            release_suffix = Path("bin/Release/net10.0")

            def prepare(
                project: MODULE.CiDotnetProject,
            ) -> MODULE.LocalDotnetCoverageStage:
                source = root / project.name / release_suffix
                source.mkdir(parents=True)
                (source / f"{project.name}.dll").write_bytes(b"test")
                with (
                    patch.object(
                        MODULE,
                        "find_project_release_output",
                        return_value=(source, release_suffix),
                    ),
                    patch.object(
                        MODULE,
                        "canonical_production_release_outputs",
                        return_value={},
                    ),
                    patch.object(
                        MODULE,
                        "require_production_release_matches",
                        return_value=(),
                    ),
                ):
                    return MODULE.prepare_local_dotnet_coverage_stage(
                        project,
                        work,
                        coverage,
                        repository_root=root,
                    )

            flagged_stage = prepare(flagged)
            unflagged_stage = prepare(unflagged)

            self.assertEqual(external_tools, flagged_stage.external_tools_source_root)
            self.assertEqual(
                flagged_stage.shadow_output.parents[2] / "external-tools",
                flagged_stage.external_tools_shadow_root,
            )
            self.assertEqual(
                {
                    "bindings/manifest.json": MODULE.sha256_file(
                        external_tools / "bindings/manifest.json"
                    )
                },
                flagged_stage.external_tools_hashes,
            )
            self.assertEqual(
                b"{}",
                (
                    flagged_stage.external_tools_shadow_root / "bindings/manifest.json"
                ).read_bytes(),
            )
            self.assertIsNone(unflagged_stage.external_tools_source_root)
            self.assertIsNone(unflagged_stage.external_tools_shadow_root)
            self.assertIsNone(unflagged_stage.external_tools_hashes)
            self.assertFalse(
                (unflagged_stage.shadow_output.parents[2] / "external-tools").exists()
            )

    def test_post_collector_freshness_rejects_external_tools_fixture_mutation(
        self,
    ) -> None:
        project = MODULE.CiDotnetProject(
            "tests/Probe/Probe.Tests.csproj",
            requires_external_tools_fixture=True,
        )
        with tempfile.TemporaryDirectory() as temporary:
            owner = Path(temporary)
            repository_root = owner / "repository"
            work_owner_root = owner / "test-area"
            source = repository_root / "source"
            source.mkdir(parents=True)
            (source / "Probe.Tests.dll").write_bytes(b"test")
            shadow = work_owner_root / "work/project/bin/Release/net10.0"
            source_hashes = MODULE.snapshot_regular_tree(
                source,
                shadow,
                source_boundary=repository_root,
                destination_boundary=work_owner_root,
            )
            fixture_source = repository_root / "external-tools"
            fixture_source.mkdir()
            fixture_file = fixture_source / "manifest.json"
            fixture_file.write_bytes(b"accepted")
            fixture_shadow = work_owner_root / "work/project/external-tools"
            fixture_hashes = MODULE.snapshot_regular_tree(
                fixture_source,
                fixture_shadow,
                source_boundary=repository_root,
                destination_boundary=work_owner_root,
            )
            stage = MODULE.LocalDotnetCoverageStage(
                project,
                source,
                shadow,
                shadow / "Probe.Tests.dll",
                work_owner_root / "work/project/discovered-tests.txt",
                work_owner_root / "results",
                source_hashes,
                (),
                fixture_source,
                fixture_shadow,
                fixture_hashes,
            )

            MODULE.require_local_dotnet_sources_unchanged(
                (stage,),
                repository_root,
                work_owner_root,
            )

            incomplete_stage = MODULE.LocalDotnetCoverageStage(
                stage.project,
                stage.source_output,
                stage.shadow_output,
                stage.test_assembly,
                stage.discovery_report,
                stage.results_directory,
                stage.source_hashes,
                stage.canonical_hashes,
                stage.external_tools_source_root,
                stage.external_tools_shadow_root,
                None,
            )
            with self.assertRaisesRegex(
                RuntimeError,
                "external-tools fixture evidence is incomplete",
            ):
                MODULE.require_local_dotnet_sources_unchanged(
                    (incomplete_stage,),
                    repository_root,
                    work_owner_root,
                )

            fixture_file.write_bytes(b"source-mutated")
            with self.assertRaisesRegex(RuntimeError, "external-tools source fixture"):
                MODULE.require_local_dotnet_sources_unchanged(
                    (stage,),
                    repository_root,
                    work_owner_root,
                )
            fixture_file.write_bytes(b"accepted")
            (fixture_shadow / "manifest.json").write_bytes(b"shadow-mutated")
            with self.assertRaisesRegex(RuntimeError, "external-tools shadow fixture"):
                MODULE.require_local_dotnet_sources_unchanged(
                    (stage,),
                    repository_root,
                    work_owner_root,
                )

    def test_local_project_evidence_requires_exact_counter_trx_and_pair(self) -> None:
        project = MODULE.CiDotnetProject("tests/Probe/Probe.Tests.csproj")
        with tempfile.TemporaryDirectory() as temporary:
            results = Path(temporary)
            discovery = results / "discovered-tests.txt"
            self.write_vstest_discovery(discovery, 3)
            self.write_ci_trx(results / "test-results.trx", total=3, skipped=0)
            report = results / "coverage"
            report.mkdir()
            (report / "coverage.json").write_text("{}", encoding="utf-8")
            (report / "coverage.cobertura.xml").write_text(
                "<coverage />", encoding="utf-8"
            )

            MODULE.require_local_dotnet_project_evidence(project, results, discovery)

            self.write_ci_trx(results / "extra.trx", total=3, skipped=0)
            with self.assertRaisesRegex(RuntimeError, "exactly one TRX"):
                MODULE.require_local_dotnet_project_evidence(
                    project, results, discovery
                )
            (results / "extra.trx").unlink()

            (report / "coverage.cobertura.xml").unlink()
            with self.assertRaisesRegex(RuntimeError, "paired coverage"):
                MODULE.require_local_dotnet_project_evidence(
                    project, results, discovery
                )

            (report / "coverage.cobertura.xml").write_text(
                "<coverage />", encoding="utf-8"
            )
            self.write_ci_trx(results / "test-results.trx", total=4, skipped=0)
            with self.assertRaisesRegex(RuntimeError, "discovered/executed"):
                MODULE.require_local_dotnet_project_evidence(
                    project,
                    results,
                    discovery,
                )

    def test_duplicate_coverage_attachments_must_be_identical_before_collapse(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            results = Path(temporary)
            self.write_ci_trx(results / "test-results.trx", total=1, skipped=0)
            for parent in (results / "attachment", results / "trx/In/host"):
                parent.mkdir(parents=True)
                (parent / "coverage.json").write_text("{}", encoding="utf-8")
                (parent / "coverage.cobertura.xml").write_text(
                    "<coverage />", encoding="utf-8"
                )

            _, json_report, cobertura_report = (
                MODULE.canonicalize_dotnet_project_reports("Probe", results)
            )

            self.assertEqual(results / "attachment/coverage.json", json_report)
            self.assertEqual(
                results / "attachment/coverage.cobertura.xml",
                cobertura_report,
            )
            self.assertEqual(1, len(tuple(results.rglob("coverage.json"))))
            self.assertEqual(1, len(tuple(results.rglob("coverage.cobertura.xml"))))

            for divergent_name, divergent_content in (
                ("coverage.json", '{"different": true}'),
                ("coverage.cobertura.xml", '<coverage branch-rate="1" />'),
            ):
                with self.subTest(divergent_name=divergent_name):
                    duplicate = results / "other"
                    duplicate.mkdir()
                    (duplicate / "coverage.json").write_text("{}", encoding="utf-8")
                    (duplicate / "coverage.cobertura.xml").write_text(
                        "<coverage />", encoding="utf-8"
                    )
                    (duplicate / divergent_name).write_text(
                        divergent_content, encoding="utf-8"
                    )
                    with self.assertRaisesRegex(RuntimeError, "divergent"):
                        MODULE.canonicalize_dotnet_project_reports("Probe", results)
                    MODULE.shutil.rmtree(duplicate)

    def test_local_coverage_isolates_opted_in_ui_and_uses_three_workers_for_rest(
        self,
    ) -> None:
        projects = tuple(
            MODULE.CiDotnetProject(
                f"tests/P{index}/P{index}.Tests.csproj",
                requires_exclusive_local_coverage=index == 0,
            )
            for index in range(8)
        )
        attempted: list[str] = []
        active = 0
        maximum_active = 0
        exclusive_active = False
        overlapped_exclusive = False
        lock = threading.Lock()

        def successful_run(
            stage: MODULE.LocalDotnetCoverageStage,
            *_args: object,
        ) -> None:
            nonlocal active, maximum_active, exclusive_active, overlapped_exclusive
            with lock:
                overlapped_exclusive |= exclusive_active or (
                    stage.project.requires_exclusive_local_coverage and active > 0
                )
                attempted.append(stage.project.name)
                active += 1
                maximum_active = max(maximum_active, active)
                exclusive_active |= stage.project.requires_exclusive_local_coverage
            time.sleep(0.03)
            with lock:
                active -= 1
                exclusive_active &= not stage.project.requires_exclusive_local_coverage

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            work = root / "work"
            coverage = root / "coverage"
            coverage.mkdir()
            with (
                patch.object(
                    MODULE,
                    "flatten_ci_dotnet_projects",
                    return_value=projects,
                ),
                patch.object(
                    MODULE,
                    "resolve_coverlet_adapter_path",
                    return_value=root / "adapter",
                ),
                patch.object(
                    MODULE,
                    "prepare_local_dotnet_coverage_stage",
                    side_effect=lambda project, *_args, **_kwargs: (
                        MODULE.LocalDotnetCoverageStage(
                            project,
                            root / project.name / "source",
                            root / project.name / "shadow",
                            root / project.name / f"{project.name}.dll",
                            root / project.name / "discovered-tests.txt",
                            root / project.name / "results",
                            {},
                            (),
                        )
                    ),
                ),
                patch.object(
                    MODULE,
                    "run_local_dotnet_coverage_project",
                    side_effect=successful_run,
                ),
                patch.object(MODULE, "run_lanes", wraps=MODULE.run_lanes) as run_lanes,
                patch.object(MODULE, "require_local_dotnet_sources_unchanged"),
                patch.object(MODULE, "verify_coverage") as verify_coverage,
            ):
                MODULE.collect_local_dotnet_coverage(
                    "dotnet",
                    coverage,
                    work,
                    {},
                    None,
                    repository_root=root,
                )

            self.assertEqual(
                {project.name for project in projects},
                set(attempted),
            )
            self.assertEqual(len(projects), len(attempted))
            self.assertEqual(3, maximum_active)
            self.assertFalse(overlapped_exclusive)
            self.assertTrue(all(
                call.kwargs["lane_timeout_seconds"] == 600
                for call in run_lanes.call_args_list
            ))
            verify_coverage.assert_called_once_with("dotnet", coverage)
            self.assertFalse(work.exists())

    def test_infrastructure_coverage_shares_project_pool_with_core_peer(self) -> None:
        core = MODULE.CI_DOTNET_SHARDS["core"]
        infrastructure = next(
            project for project in core
            if project.name == MODULE.INFRASTRUCTURE_TEST_PROJECT
        )
        domain = next(
            project for project in core
            if project.name == "NvtFwCombiner.Domain.Tests"
        )
        rendezvous = threading.Barrier(2)
        started: list[str] = []
        lock = threading.Lock()

        def run_project(stage: MODULE.LocalDotnetCoverageStage, *_args: object) -> None:
            with lock:
                started.append(stage.project.name)
            rendezvous.wait(timeout=3)

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            coverage = root / "coverage"
            coverage.mkdir()

            def prepare(
                project: MODULE.CiDotnetProject, *_args: object, **_kwargs: object
            ) -> MODULE.LocalDotnetCoverageStage:
                return MODULE.LocalDotnetCoverageStage(
                    project,
                    root / project.name / "source",
                    root / project.name / "shadow",
                    root / project.name / f"{project.name}.dll",
                    root / project.name / "discovered-tests.txt",
                    root / project.name / "results",
                    {},
                    (),
                )

            with (
                patch.object(
                    MODULE, "flatten_ci_dotnet_projects",
                    return_value=(infrastructure, domain),
                ),
                patch.object(
                    MODULE, "resolve_coverlet_adapter_path",
                    return_value=root / "adapter",
                ),
                patch.object(
                    MODULE, "prepare_local_dotnet_coverage_stage",
                    side_effect=prepare,
                ),
                patch.object(
                    MODULE, "run_local_dotnet_coverage_project",
                    side_effect=run_project,
                ),
                patch.object(MODULE, "require_local_dotnet_sources_unchanged"),
                patch.object(MODULE, "verify_coverage"),
            ):
                MODULE.collect_local_dotnet_coverage(
                    "dotnet", coverage, root / "work", {}, None,
                    repository_root=root,
                )

        self.assertCountEqual(
            (MODULE.INFRASTRUCTURE_TEST_PROJECT, "NvtFwCombiner.Domain.Tests"),
            started,
        )

    def test_invalid_collector_blocks_every_project_runner(self) -> None:
        project = MODULE.CiDotnetProject("tests/Probe/Probe.Tests.csproj")
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            work = root / "work"
            work.mkdir()
            (work / "stale.txt").write_text("stale", encoding="utf-8")
            with (
                patch.object(
                    MODULE,
                    "flatten_ci_dotnet_projects",
                    return_value=(project,),
                ),
                patch.object(
                    MODULE,
                    "resolve_coverlet_adapter_path",
                    side_effect=RuntimeError("collector missing"),
                ),
                patch.object(MODULE, "prepare_local_dotnet_coverage_stage") as prepare,
                patch.object(MODULE, "run_local_dotnet_coverage_project") as run,
                patch.object(MODULE, "verify_coverage") as verify_coverage,
                self.assertRaisesRegex(RuntimeError, "collector missing"),
            ):
                MODULE.collect_local_dotnet_coverage(
                    "dotnet",
                    root / "coverage",
                    work,
                    {},
                    None,
                    repository_root=root,
                )

            prepare.assert_not_called()
            run.assert_not_called()
            verify_coverage.assert_not_called()
            self.assertFalse(work.exists())

    def test_stage_preparation_overlaps_three_workers_and_returns_inventory_order(self) -> None:
        projects = tuple(MODULE.CiDotnetProject(f"tests/P{i}/P{i}.Tests.csproj") for i in range(8))
        barrier = threading.Barrier(3)
        reverse_finished = [threading.Event() for _ in range(3)]
        completed = []
        active = 0
        maximum = 0
        lock = threading.Lock()

        def prepare(project, work, *_args):
            nonlocal active, maximum
            with lock:
                active += 1
                maximum = max(maximum, active)
            try:
                if project in projects[:3]:
                    barrier.wait(timeout=3)
                    index = projects.index(project)
                    if index < 2:
                        self.assertTrue(reverse_finished[index + 1].wait(3))
                return MODULE.LocalDotnetCoverageStage(project, work, work, work, work, work, {}, ())
            finally:
                with lock:
                    completed.append(project.name)
                    active -= 1
                    if project in projects[:3]:
                        reverse_finished[projects.index(project)].set()

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            with patch.object(MODULE, "prepare_local_dotnet_coverage_stage", side_effect=prepare):
                stages = MODULE.prepare_local_dotnet_coverage_stages(projects, root, root, root)
        self.assertEqual(3, maximum)
        self.assertEqual([project.name for project in projects], [stage.project.name for stage in stages])
        self.assertCountEqual([project.name for project in projects], completed)
        self.assertEqual([project.name for project in reversed(projects[:3])],
                         [name for name in completed if name in {project.name for project in projects[:3]}])

    def test_stage_cancellation_after_successful_prepare_never_starts_tests(self) -> None:
        project = MODULE.CiDotnetProject("tests/P/P.Tests.csproj")
        was_cancelled = MODULE.PROCESS_CANCELLATION_REQUESTED.is_set()
        try:
            MODULE.PROCESS_CANCELLATION_REQUESTED.clear()
            with tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                work = root / "work"

                def prepare(*_args):
                    MODULE.PROCESS_CANCELLATION_REQUESTED.set()
                    return MODULE.LocalDotnetCoverageStage(project, work, work, work, work, work, {}, ())

                with (
                    patch.object(MODULE, "flatten_ci_dotnet_projects", return_value=(project,)),
                    patch.object(MODULE, "resolve_coverlet_adapter_path", return_value=root),
                    patch.object(MODULE, "prepare_local_dotnet_coverage_stage", side_effect=prepare),
                    patch.object(MODULE, "run_local_dotnet_coverage_project") as run,
                    patch.object(MODULE, "require_local_dotnet_sources_unchanged"),
                    patch.object(MODULE, "verify_coverage"),
                    contextlib.redirect_stdout(io.StringIO()),
                ):
                    with self.assertRaisesRegex(RuntimeError, "cancelled"):
                        MODULE.collect_local_dotnet_coverage(
                            "dotnet", root / "coverage", work, {}, None, repository_root=root,
                        )
                run.assert_not_called()
                self.assertFalse(work.exists())
        finally:
            if was_cancelled:
                MODULE.PROCESS_CANCELLATION_REQUESTED.set()
            else:
                MODULE.PROCESS_CANCELLATION_REQUESTED.clear()

    def test_stage_preparation_propagates_parent_deadline_and_rejects_late_return(self) -> None:
        project = MODULE.CiDotnetProject("tests/P/P.Tests.csproj")
        clock = [100.0]
        observed = []

        def prepare(*_args):
            observed.append(MODULE.LANE_DEADLINE.get())
            clock[0] = 111.0
            return None

        token = MODULE.LANE_DEADLINE.set(110.0)
        try:
            with (
                tempfile.TemporaryDirectory() as temporary,
                patch.object(MODULE, "monotonic", side_effect=lambda: clock[0]),
                patch.object(MODULE, "prepare_local_dotnet_coverage_stage", side_effect=prepare),
                self.assertRaises(subprocess.TimeoutExpired),
            ):
                root = Path(temporary)
                MODULE.prepare_local_dotnet_coverage_stages((project,), root, root, root)
            self.assertEqual([110.0], observed)
            with (
                tempfile.TemporaryDirectory() as temporary,
                patch.object(MODULE, "monotonic", return_value=111.0),
                patch.object(MODULE, "prepare_local_dotnet_coverage_stage") as prepare_call,
                self.assertRaises(subprocess.TimeoutExpired),
            ):
                root = Path(temporary)
                MODULE.prepare_local_dotnet_coverage_stages((project,), root, root, root)
            prepare_call.assert_not_called()
        finally:
            MODULE.LANE_DEADLINE.reset(token)

    def test_stage_preparation_rejects_duplicate_names_and_shadow_tokens_before_copy(self) -> None:
        for collision in ("name", "token"):
            projects = (MODULE.CiDotnetProject("tests/A/Same.Tests.csproj"),
                        MODULE.CiDotnetProject("tests/B/" + ("Same" if collision == "name" else "Other") + ".Tests.csproj"))
            with (
                self.subTest(collision=collision),
                tempfile.TemporaryDirectory() as temporary,
                patch.object(MODULE, "prepare_local_dotnet_coverage_stage") as prepare,
                contextlib.ExitStack() as stack,
            ):
                if collision == "token":
                    stack.enter_context(patch.object(MODULE.hashlib, "sha256",
                        return_value=MagicMock(hexdigest=lambda: "a" * 64)))
                root = Path(temporary)
                with self.assertRaisesRegex(RuntimeError, "duplicate|collision"):
                    MODULE.prepare_local_dotnet_coverage_stages(projects, root, root, root)
                prepare.assert_not_called()

    def test_stage_failure_and_cancellation_join_writers_before_cleanup_and_never_test(self) -> None:
        projects = tuple(MODULE.CiDotnetProject(f"tests/P{i}/P{i}.Tests.csproj") for i in range(16))
        for cancellation in (False, True):
            with self.subTest(cancellation=cancellation), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                work = root / "work"
                started = threading.Event()
                release = threading.Event()
                lock = threading.Lock()
                active = 0
                maximum = 0
                futures = []
                cancelled_counts = []
                cleanup_active = []
                real_executor = MODULE.ThreadPoolExecutor
                real_rmtree = MODULE.shutil.rmtree

                class ObservedExecutor(real_executor):
                    def submit(self, *args, **kwargs):
                        future = super().submit(*args, **kwargs)
                        futures.append(future)
                        return future

                    def shutdown(self, *args, **kwargs):
                        cancelled_counts.append(sum(future.cancelled() for future in futures))
                        release.set()
                        return super().shutdown(*args, **kwargs)

                def prepare(project, *_args):
                    nonlocal active, maximum
                    with lock:
                        active += 1
                        maximum = max(maximum, active)
                        if active == 3:
                            started.set()
                    try:
                        if project == projects[0] and not cancellation:
                            self.assertTrue(started.wait(3))
                            raise RuntimeError("snapshot probe")
                        self.assertTrue(release.wait(3))
                        (work / project.name).touch()
                        return MODULE.LocalDotnetCoverageStage(project, work, work, work, work, work, {}, ())
                    finally:
                        with lock:
                            active -= 1

                def interrupt(_futures):
                    self.assertTrue(started.wait(3))
                    raise KeyboardInterrupt

                def cleanup(path, *args, **kwargs):
                    if Path(path) == work:
                        cleanup_active.append(active)
                    return real_rmtree(path, *args, **kwargs)

                with (
                    patch.object(MODULE, "flatten_ci_dotnet_projects", return_value=projects),
                    patch.object(MODULE, "resolve_coverlet_adapter_path", return_value=root),
                    patch.object(MODULE, "prepare_local_dotnet_coverage_stage", side_effect=prepare),
                    patch.object(MODULE, "ThreadPoolExecutor", ObservedExecutor),
                    patch.object(MODULE.shutil, "rmtree", side_effect=cleanup),
                    patch.object(MODULE, "run_local_dotnet_coverage_project") as run,
                    contextlib.ExitStack() as stack,
                ):
                    if cancellation:
                        stack.enter_context(patch.object(MODULE, "as_completed", side_effect=interrupt))
                    with self.assertRaises(KeyboardInterrupt if cancellation else RuntimeError):
                        MODULE.collect_local_dotnet_coverage(
                            "dotnet", root / "coverage", work, {}, None, repository_root=root,
                        )
                self.assertEqual(3, maximum)
                self.assertTrue(any(count > 0 for count in cancelled_counts))
                self.assertEqual([0], cleanup_active)
                self.assertTrue(all(future.done() for future in futures))
                run.assert_not_called()
                self.assertFalse(work.exists())

    def test_local_coverage_orchestration_aggregates_failures_before_policy(
        self,
    ) -> None:
        projects = (
            MODULE.CiDotnetProject("tests/First/First.Tests.csproj",
                                   requires_exclusive_local_coverage=True),
            MODULE.CiDotnetProject("tests/Second/Second.Tests.csproj",
                                   requires_exclusive_local_coverage=True),
            MODULE.CiDotnetProject("tests/Third/Third.Tests.csproj"),
        )
        attempted: list[str] = []

        def fail_two(stage: MODULE.LocalDotnetCoverageStage, *_args: object) -> None:
            attempted.append(stage.project.name)
            if stage.project.name != "Third.Tests":
                raise RuntimeError(f"{stage.project.name} failed")

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            work = root / "work"
            work.mkdir()
            with (
                patch.object(
                    MODULE,
                    "flatten_ci_dotnet_projects",
                    return_value=projects,
                ),
                patch.object(
                    MODULE,
                    "prepare_local_dotnet_coverage_stage",
                    side_effect=lambda project, *_args, **_kwargs: (
                        MODULE.LocalDotnetCoverageStage(
                            project,
                            root / project.name / "source",
                            root / project.name / "shadow",
                            root / project.name / f"{project.name}.dll",
                            root / project.name / "discovered-tests.txt",
                            root / project.name / "results",
                            {},
                            (),
                        )
                    ),
                ),
                patch.object(
                    MODULE,
                    "resolve_coverlet_adapter_path",
                    return_value=root / "adapter",
                ),
                patch.object(
                    MODULE,
                    "run_local_dotnet_coverage_project",
                    side_effect=fail_two,
                ),
                patch.object(MODULE, "require_local_dotnet_sources_unchanged"),
                patch.object(MODULE, "verify_coverage") as verify_coverage,
                self.assertRaisesRegex(RuntimeError, "First.Tests.*Second.Tests"),
            ):
                MODULE.collect_local_dotnet_coverage(
                    "dotnet",
                    root / "coverage",
                    work,
                    {},
                    None,
                    repository_root=root,
                )

            self.assertEqual(
                {project.name for project in projects},
                set(attempted),
            )
            verify_coverage.assert_not_called()
            self.assertFalse(work.exists())

    # Local UiSmoke partition (VERIFY-UISMOKE-PARTITION-1113-01, ADR 0079 item 9).

    PARTITION_NAMESPACE = "Probe.Ui.Tests"

    def partition_declaration(self, *listed_parts: tuple[str, ...]):
        return MODULE.DotnetTestPartition(
            self.PARTITION_NAMESPACE, listed_parts or (("Alpha",), ("Beta", "Gamma"))
        )

    def partition_cases(self, namespace: str | None = None) -> tuple[str, ...]:
        namespace = namespace or self.PARTITION_NAMESPACE
        return (
            f"{namespace}.Alpha.One",
            f"{namespace}.Alpha.Rows(value: 1)",
            f"{namespace}.Alpha.Rows(value: 2)",
            f"{namespace}.Beta.Two",
            f"{namespace}.Gamma.Three",
            f"{namespace}.AlphaBeta.Four",
            f"{namespace}.Delta.Five",
        )

    @staticmethod
    def partition_filter_selects(expression: str, fully_qualified_name: str) -> bool:
        """Model VSTest's case-insensitive contains terms of the two filter shapes."""

        folded = fully_qualified_name.casefold()
        if "!~" in expression:
            terms = expression.split("&")
            if not all(term.startswith("FullyQualifiedName!~") for term in terms):
                raise AssertionError(f"unexpected complement filter: {expression}")
            return all(
                term.removeprefix("FullyQualifiedName!~").casefold() not in folded
                for term in terms
            )
        terms = expression.split("|")
        if not all(term.startswith("FullyQualifiedName~") for term in terms):
            raise AssertionError(f"unexpected listed filter: {expression}")
        return any(
            term.removeprefix("FullyQualifiedName~").casefold() in folded for term in terms
        )

    def write_partition_listing(
        self,
        directory: Path,
        displays: tuple[str, ...],
        fully_qualified: tuple[str, ...] | None = None,
    ):
        directory.mkdir(parents=True, exist_ok=True)
        display = directory / "discovered-tests.txt"
        self.write_vstest_discovery(display, displays)
        names = (
            sorted({MODULE.canonical_vstest_identity(case) for case in displays})
            if fully_qualified is None
            else fully_qualified
        )
        listing = directory / "discovered-fqn.txt"
        listing.write_text("".join(f"{name}\r\n" for name in names), encoding="utf-8")
        return MODULE.VstestDiscoveryListing(display, listing)

    def write_partition_discoveries(self, root: Path, declaration, displays=None):
        displays = displays or self.partition_cases()
        unfiltered = self.write_partition_listing(root / "unfiltered", displays)
        filtered = {}
        for index in range(1, declaration.part_count + 1):
            expression = MODULE.dotnet_partition_filter(
                MODULE.DotnetPartitionPart(declaration, index)
            )
            filtered[index] = self.write_partition_listing(
                root / f"part-{index}",
                tuple(
                    case
                    for case in displays
                    if self.partition_filter_selects(
                        expression, MODULE.canonical_vstest_identity(case)
                    )
                ),
            )
        return unfiltered, filtered

    @staticmethod
    def write_partition_trx(
        path: Path,
        displays: tuple[str, ...],
        *,
        methods: tuple[tuple[str, str], ...] | None = None,
        outcomes: tuple[str, ...] | None = None,
        result_test_ids: tuple[str, ...] | None = None,
        duplicate_definitions: bool = False,
    ) -> None:
        """Write a TRX whose results bind to UnitTest definitions through testId."""

        path.parent.mkdir(parents=True, exist_ok=True)
        outcomes = outcomes or tuple("Passed" for _ in displays)
        root = MODULE.ET.Element(
            "TestRun", xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"
        )
        definitions = MODULE.ET.SubElement(root, "TestDefinitions")
        results = MODULE.ET.SubElement(root, "Results")
        for index, display in enumerate(displays):
            test_id = f"{index:08x}-0000-0000-0000-000000000000"
            class_name, method_name = (
                methods[index]
                if methods is not None
                else MODULE.canonical_vstest_identity(display).rsplit(".", 1)
            )
            for _copy in range(2 if duplicate_definitions else 1):
                definition = MODULE.ET.SubElement(
                    definitions, "UnitTest", name=display, id=test_id
                )
                MODULE.ET.SubElement(
                    definition, "TestMethod", className=class_name, name=method_name
                )
            MODULE.ET.SubElement(
                results,
                "UnitTestResult",
                testId=test_id if result_test_ids is None else result_test_ids[index],
                testName=display,
                outcome=outcomes[index],
            )
        passed = outcomes.count("Passed")
        failed = outcomes.count("Failed")
        MODULE.ET.SubElement(
            MODULE.ET.SubElement(root, "ResultSummary"),
            "Counters",
            total=str(len(displays)),
            executed=str(passed + failed),
            passed=str(passed),
            failed=str(failed),
        )
        MODULE.ET.ElementTree(root).write(path, encoding="utf-8", xml_declaration=True)

    def write_partition_executions(self, root: Path, filtered) -> dict[int, Path]:
        executed = {}
        for index, listing in filtered.items():
            displays = tuple(
                line[4:]
                for line in listing.display.read_text(encoding="utf-8").splitlines()
                if line.startswith("    ")
            )
            executed[index] = root / f"executed-{index}" / "test-results.trx"
            self.write_partition_trx(executed[index], displays)
        return executed

    def test_partition_grammar_binds_only_real_fully_qualified_names(self) -> None:
        namespace = self.PARTITION_NAMESPACE
        self.assertEqual(
            {f"{namespace}.Foo.M": "Foo"},
            MODULE.require_partition_identity_types(
                namespace, frozenset({f"{namespace}.Foo.M"}), description="probe"
            ),
        )
        for name in (
            f"Other.{namespace}.Foo.M",
            f"{namespace}.Sub.Foo.M",
            f"{namespace}.Outer+Inner.M",
            f"{namespace}.Gen`1.M",
            f"{namespace}.F\u00f6\u00f6.M",
            f"{namespace}.Foo.M(value: 1)",
            f"{namespace}.Foo.M ",
            f"{namespace}.Foo",
        ):
            with self.subTest(name=name), self.assertRaisesRegex(RuntimeError, "grammar"):
                MODULE.require_partition_identity_types(
                    namespace, frozenset({name}), description="probe"
                )
        for names in (
            {f"{namespace}.Foo.A", f"{namespace}.foo.B"},
            {f"{namespace}.Foo.A", f"{namespace}.Foo.a"},
        ):
            with self.subTest(names=names), self.assertRaisesRegex(RuntimeError, "only by case"):
                MODULE.require_partition_identity_types(
                    namespace, frozenset(names), description="probe"
                )
        with tempfile.TemporaryDirectory() as temporary:
            listing = Path(temporary) / "discovered-fqn.txt"
            with self.assertRaisesRegex(RuntimeError, "could not be read"):
                MODULE.parse_vstest_fully_qualified_listing(listing)
            listing.write_text("\r\n\r\n", encoding="utf-8")
            with self.assertRaisesRegex(RuntimeError, "empty"):
                MODULE.parse_vstest_fully_qualified_listing(listing)
            listing.write_bytes(b"\xff\xfeP\x00")
            with self.assertRaisesRegex(RuntimeError, "not UTF-8"):
                MODULE.parse_vstest_fully_qualified_listing(listing)
            # A name repeated across discovery batches is one set member.
            listing.write_text(
                f"{namespace}.Foo.M\r\n{namespace}.Foo.M\r\n", encoding="utf-8"
            )
            self.assertEqual(
                frozenset({f"{namespace}.Foo.M"}),
                MODULE.parse_vstest_fully_qualified_listing(listing),
            )

    def test_partition_filters_select_exact_types_and_the_complement(self) -> None:
        namespace = self.PARTITION_NAMESPACE
        declaration = self.partition_declaration()
        filters = [
            MODULE.dotnet_partition_filter(MODULE.DotnetPartitionPart(declaration, index))
            for index in (1, 2, 3)
        ]
        self.assertEqual(
            [
                f"FullyQualifiedName~{namespace}.Alpha.",
                f"FullyQualifiedName~{namespace}.Beta.|FullyQualifiedName~{namespace}.Gamma.",
                f"FullyQualifiedName!~{namespace}.Alpha.&FullyQualifiedName!~{namespace}.Beta."
                f"&FullyQualifiedName!~{namespace}.Gamma.",
            ],
            filters,
        )
        identities = sorted({
            MODULE.canonical_vstest_identity(case) for case in self.partition_cases()
        })
        selected = {
            identity: [
                index
                for index, expression in enumerate(filters, 1)
                if self.partition_filter_selects(expression, identity)
            ]
            for identity in identities
        }
        # "NS.Alpha." never selects the "NS.AlphaBeta" type; every identity lands once.
        self.assertEqual([3], selected[f"{namespace}.AlphaBeta.Four"])
        self.assertEqual([1], selected[f"{namespace}.Alpha.One"])
        self.assertTrue(all(len(parts) == 1 for parts in selected.values()), selected)
        with self.assertRaises(ValueError):
            MODULE.dotnet_partition_filter(MODULE.DotnetPartitionPart(declaration, 4))
        command = MODULE.local_dotnet_vstest_command(
            "dotnet",
            Path("NvtFwCombiner.Infrastructure.Tests.dll"),
            Path("adapter"),
            Path("results"),
            test_case_filter=filters[0],
        )
        self.assertLess(
            command.index(f"--TestCaseFilter:{filters[0]}"), command.index("--")
        )
        for invalid, message in (
            ((("Alpha",), ("Alpha",)), "appear once"),
            ((("Alpha",), ("alpha",)), "appear once"),
            ((("Alpha", "Alpha"),), "appear once"),
            ((("Outer+Inner",),), "invalid partition type"),
            ((("Alpha",), ()), "lists no type"),
            ((), "2 to"),
            ((("A",), ("B",), ("C",)), "2 to"),
        ):
            with self.subTest(invalid=invalid), self.assertRaisesRegex(RuntimeError, message):
                MODULE.validate_dotnet_test_partition(
                    MODULE.DotnetTestPartition(namespace, invalid)
                )
        with self.assertRaisesRegex(RuntimeError, "namespace"):
            MODULE.validate_dotnet_test_partition(
                MODULE.DotnetTestPartition("Probe..Tests", (("Alpha",),))
            )

        inventory = {project.name for project in MODULE.flatten_ci_dotnet_projects()}
        self.assertEqual({MODULE.UISMOKE_TEST_PROJECT}, set(MODULE.DOTNET_TEST_PARTITIONS))
        self.assertLessEqual(set(MODULE.DOTNET_TEST_PARTITIONS), inventory)
        uismoke = MODULE.DOTNET_TEST_PARTITIONS[MODULE.UISMOKE_TEST_PROJECT]
        MODULE.validate_dotnet_test_partition(uismoke)
        self.assertEqual(MODULE.UISMOKE_TEST_PROJECT, uismoke.namespace)
        self.assertEqual(3, uismoke.part_count)
        self.assertLessEqual(uismoke.part_count, MODULE.MAXIMUM_LOCAL_DOTNET_JOBS)
        for index in range(1, uismoke.part_count + 1):
            self.assertLess(
                len(MODULE.dotnet_partition_filter(MODULE.DotnetPartitionPart(uismoke, index))),
                8192,
            )

    def test_exact_partition_admits_and_reconciles_the_declared_parts(self) -> None:
        namespace = self.PARTITION_NAMESPACE
        project = MODULE.CiDotnetProject("tests/Probe/Probe.Ui.Tests.csproj")
        for declaration, stale in (
            (self.partition_declaration(), ()),
            (self.partition_declaration(("Alpha", "Missing"), ("Beta", "Gamma")), ("Missing",)),
        ):
            with self.subTest(stale=stale), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                unfiltered, filtered = self.write_partition_discoveries(root, declaration)
                hashes = MODULE.DotnetPartitionAssemblyHashes("a" * 64, dict.fromkeys((1, 2, 3), "a" * 64))
                inventory = MODULE.require_exact_partition(
                    declaration, unfiltered, filtered, assembly_hashes=hashes, project=project
                )
                self.assertEqual(stale, inventory.stale_types)
                self.assertEqual(
                    [{"Alpha"}, {"Beta", "Gamma"}, {"AlphaBeta", "Delta"}],
                    [set(types) for types in inventory.part_types],
                )
                # Theory rows keep their multiplicity and are never split.
                self.assertEqual(2, inventory.part_cases[0][f"{namespace}.Alpha.Rows"])
                self.assertEqual([3, 2, 2], [sum(cases.values()) for cases in inventory.part_cases])
                executed = self.write_partition_executions(root, filtered)
                MODULE.require_exact_partition(
                    declaration,
                    unfiltered,
                    filtered,
                    executed,
                    hashes,
                    project=project,
                    producer_platform="windows",
                )

    def test_exact_partition_rejects_every_inexact_discovery_or_execution(self) -> None:
        namespace = self.PARTITION_NAMESPACE
        project = MODULE.CiDotnetProject("tests/Probe/Probe.Ui.Tests.csproj")
        declaration = self.partition_declaration()
        hashes = MODULE.DotnetPartitionAssemblyHashes("a" * 64, dict.fromkeys((1, 2, 3), "a" * 64))
        cases = self.partition_cases()

        def admission(root, unfiltered, filtered, **_kwargs):
            MODULE.require_exact_partition(
                declaration, unfiltered, filtered, assembly_hashes=hashes, project=project
            )

        def unscheduled(root, unfiltered, filtered):
            admission(root, unfiltered, {1: filtered[1], 2: filtered[2]})

        def rewrite(index, displays, names=None):
            def mutate(root, unfiltered, filtered):
                target = unfiltered if index == 0 else filtered[index]
                target.display.unlink()
                target.fully_qualified.unlink()
                self.write_partition_listing(target.display.parent, displays, names)
                admission(root, unfiltered, filtered)

            return mutate

        def remove(kind):
            def mutate(root, unfiltered, filtered):
                getattr(filtered[2] if kind != "unfiltered" else unfiltered,
                        "fully_qualified" if kind != "display" else "display").unlink()
                admission(root, unfiltered, filtered)

            return mutate

        def post_run(change):
            def mutate(root, unfiltered, filtered):
                executed = self.write_partition_executions(root, filtered)
                assembly = change(executed) or hashes
                MODULE.require_exact_partition(
                    declaration, unfiltered, filtered, executed, assembly,
                    project=project, producer_platform="windows",
                )

            return mutate

        def trx(index, displays, **options):
            def change(executed):
                self.write_partition_trx(executed[index], displays, **options)

            return change

        beta, gamma = f"{namespace}.Beta.Two", f"{namespace}.Gamma.Three"
        part_one = cases[:3]
        negatives = {
            "declared part never scheduled": (unscheduled, "cover exactly parts"),
            "unfiltered FQN listing missing": (remove("unfiltered"), "could not be read"),
            "part discovery listing missing": (remove("display"), "could not be read"),
            "part FQN listing missing": (remove("fully_qualified"), "could not be read"),
            "filter not applied": (rewrite(1, cases), "filter was not applied"),
            "identity in two parts": (rewrite(2, (beta, gamma, cases[0])), "differs from the declaration"),
            "dropped identity": (rewrite(3, (f"{namespace}.AlphaBeta.Four",)), "differs from the declaration"),
            "theory multiplicity drift": (rewrite(1, part_one[:2]), "differs from the declaration"),
            "display imitates another part's type": (
                rewrite(1, (*part_one, beta)), "differs from the declaration"),
            "hidden sub-namespace type behind a display alias": (
                rewrite(0, (*cases[:-1], f"{namespace}.Unlisted.M"),
                        (*sorted({MODULE.canonical_vstest_identity(case) for case in cases[:-1]}),
                         f"{namespace}.Sub.Hidden.M")),
                "grammar"),
            "real FQN differs from its display": (
                rewrite(0, (*cases[:-1], f"{namespace}.Unlisted.M"),
                        (*sorted({MODULE.canonical_vstest_identity(case) for case in cases[:-1]}),
                         f"{namespace}.Hidden.M")),
                "differ from the real fully qualified names"),
            "nested type behind a legal display": (
                rewrite(0, (*cases[:-1], f"{namespace}.Legal.M"),
                        (*sorted({MODULE.canonical_vstest_identity(case) for case in cases[:-1]}),
                         f"{namespace}.Outer+Inner.M")),
                "grammar"),
            "unparsable FQN listing line": (
                rewrite(2, (beta, gamma), (beta, gamma, "not a test name")), "grammar"),
            "assembly hash mismatch": (
                post_run(lambda _executed: MODULE.DotnetPartitionAssemblyHashes(
                    "a" * 64, {1: "a" * 64, 2: "b" * 64, 3: "a" * 64})),
                "hash differs"),
            "part TRX missing": (post_run(lambda executed: executed[2].unlink()), "TRX is missing"),
            "part TRX extra identity": (
                post_run(trx(2, (beta, gamma, f"{namespace}.Beta.Extra"))), "part 2:.*changed"),
            "part TRX missing identity": (post_run(trx(2, (beta,))), "part 2:.*changed"),
            "part TRX failed case": (
                post_run(trx(2, (beta, gamma), outcomes=("Passed", "Failed"))), "failed test"),
            "swapped display names": (
                post_run(trx(2, (beta, gamma), methods=(
                    (f"{namespace}.Gamma", "Three"), (f"{namespace}.Beta", "Two")))),
                "is bound to test method"),
            "result without a definition": (
                post_run(trx(2, (beta, gamma), result_test_ids=("", "x"))),
                "no unique test definition"),
            "ambiguous definition": (
                post_run(trx(2, (beta, gamma), duplicate_definitions=True)),
                "no unique test definition"),
        }
        with self.assertRaisesRegex(RuntimeError, "selects no discovered type"), \
                tempfile.TemporaryDirectory() as temporary:
            empty = self.partition_declaration(("Alpha",), ("Missing",))
            unfiltered, filtered = self.write_partition_discoveries(Path(temporary), empty)
            MODULE.require_exact_partition(empty, unfiltered, filtered, project=project)
        with self.assertRaisesRegex(RuntimeError, "only by case"), \
                tempfile.TemporaryDirectory() as temporary:
            unfiltered, filtered = self.write_partition_discoveries(Path(temporary), declaration)
            MODULE.require_exact_partition(
                self.partition_declaration(("alpha",), ("Beta", "Gamma")),
                unfiltered, filtered, project=project,
            )
        for case, (mutate, message) in negatives.items():
            with self.subTest(case=case), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                unfiltered, filtered = self.write_partition_discoveries(root, declaration)
                with self.assertRaisesRegex(RuntimeError, message):
                    mutate(root, unfiltered, filtered)

    def test_partitioned_collector_runs_exact_parts_concurrently_and_exclusively(self) -> None:
        names = tuple(f"P{index}.Tests" for index in range(5))
        projects = tuple(
            MODULE.CiDotnetProject(
                f"tests/{name}/{name}.csproj",
                requires_exclusive_local_coverage=name in {"P0.Tests", "P1.Tests"},
            )
            for name in names
        )
        declaration = MODULE.DotnetTestPartition("P0.Tests", (("Alpha",), ("Beta", "Gamma")))
        displays = {
            name: (
                self.partition_cases("P0.Tests") if name == "P0.Tests"
                else (f"{name}.Case.One", f"{name}.Case.Two")
            )
            for name in names
        }
        part_filters = {
            MODULE.dotnet_partition_filter(MODULE.DotnetPartitionPart(declaration, index)): index
            for index in (1, 2, 3)
        }
        for failing_part in (None, 2):
            with self.subTest(failing_part=failing_part), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                repository = root / "repository"
                coverage = root / "coverage"
                coverage.mkdir()
                work = root / "work"
                for name in names:
                    output = repository / "tests" / name / "bin/Release/net10.0"
                    output.mkdir(parents=True)
                    (output / f"{name}.dll").write_bytes(name.encode("utf-8"))
                    (output / "dependency.dll").write_bytes(b"dependency")
                barrier = threading.Barrier(3)
                lock = threading.Lock()
                executions: list[tuple[str, int | None, Path, Path]] = []
                active: list[str] = []
                violations: list[str] = []
                freshness: list[tuple[int, list[Path]]] = []
                real_freshness = MODULE.require_local_dotnet_sources_unchanged

                def option(command, prefix):
                    return next(
                        (part.removeprefix(prefix) for part in command if part.startswith(prefix)),
                        None,
                    )

                def fake_run(command, *, environment=None, log_path=None, **_kwargs):
                    del environment
                    if command[1:] == ["--version"]:
                        with log_path.open("a", encoding="utf-8") as log:
                            log.write("10.0.303\n")
                        return
                    assembly = Path(command[2])
                    name = assembly.stem
                    expression = option(command, "--TestCaseFilter:")
                    selected = tuple(
                        case for case in displays[name]
                        if expression is None or self.partition_filter_selects(
                            expression, MODULE.canonical_vstest_identity(case))
                    )
                    if "--ListTests" in command:
                        with log_path.open("a", encoding="utf-8") as log:
                            log.write("VSTest version 18.6.0 (x64)\n")
                            log.writelines(f"    {case}\n" for case in selected)
                        return
                    if "--ListFullyQualifiedTests" in command:
                        Path(option(command, "--ListTestsTargetPath:")).write_text(
                            "".join(f"{identity}\r\n" for identity in sorted(
                                {MODULE.canonical_vstest_identity(case) for case in selected})),
                            encoding="utf-8",
                        )
                        return
                    part = part_filters.get(expression) if expression is not None else None
                    results = Path(option(command, "--ResultsDirectory:"))
                    with lock:
                        partitioned = name == "P0.Tests"
                        if any((other == "P0.Tests") != partitioned for other in active):
                            violations.append(f"{name} overlapped {active}")
                        active.append(name)
                        executions.append((name, part, assembly, results))
                    try:
                        if part is not None:
                            barrier.wait(timeout=5)
                        failed = part is not None and part == failing_part
                        self.write_partition_trx(
                            results / "test-results.trx", selected,
                            outcomes=tuple(
                                "Failed" if failed and index == 0 else "Passed"
                                for index in range(len(selected))),
                        )
                        self.write_ci_coverage_pair(results / "attachment", {})
                    finally:
                        with lock:
                            active.remove(name)
                    if failed:
                        raise subprocess.CalledProcessError(1, command)

                def observed_freshness(stages, *args):
                    with lock:
                        freshness.append((len(executions), [stage.shadow_output for stage in stages]))
                    return real_freshness(stages, *args)

                stdout = io.StringIO()
                with (
                    patch.object(MODULE, "DOTNET_TEST_PARTITIONS", {"P0.Tests": declaration}),
                    patch.object(MODULE, "flatten_ci_dotnet_projects", return_value=projects),
                    patch.object(MODULE, "resolve_coverlet_adapter_path", return_value=root / "adapter"),
                    patch.object(
                        MODULE, "find_project_release_output",
                        side_effect=lambda project, repository_root: (
                            repository_root / "tests" / project.name / "bin/Release/net10.0",
                            Path("bin/Release/net10.0"),
                        ),
                    ),
                    patch.object(MODULE, "canonical_production_release_outputs", return_value={}),
                    patch.object(MODULE, "require_production_release_matches", return_value=()),
                    patch.object(MODULE, "run", side_effect=fake_run),
                    patch.object(MODULE, "run_lanes", wraps=MODULE.run_lanes) as run_lanes,
                    patch.object(MODULE, "require_local_dotnet_sources_unchanged",
                                 side_effect=observed_freshness),
                    patch.object(MODULE, "verify_coverage") as verify_coverage,
                    contextlib.redirect_stdout(stdout),
                    contextlib.ExitStack() as stack,
                ):
                    if failing_part is not None:
                        stack.enter_context(self.assertRaisesRegex(
                            RuntimeError, r"local \.NET coverage projects failed: P0\.Tests\.part-2-of-3$"))
                    MODULE.collect_local_dotnet_coverage(
                        "dotnet", coverage, work, {}, None,
                        repository_root=repository, work_owner_root=root,
                    )

                self.assertEqual([], violations)
                order = [name for name, *_rest in executions]
                self.assertEqual(["P0.Tests"] * 3 + ["P1.Tests"], order[:4])
                self.assertCountEqual(names[2:], order[4:])
                parts = [(part, assembly, results) for name, part, assembly, results in executions
                         if name == "P0.Tests"]
                self.assertCountEqual([1, 2, 3], [part for part, *_rest in parts])
                self.assertEqual(3, len({assembly.parent for _part, assembly, _results in parts}))
                self.assertEqual(
                    {coverage / "P0.Tests" / f"part-{index}-of-3" for index in (1, 2, 3)},
                    {results for *_rest, results in parts},
                )
                self.assertTrue(all(
                    call.kwargs["lane_timeout_seconds"] == MODULE.LOCAL_DOTNET_COVERAGE_TIMEOUT_SECONDS
                    for call in run_lanes.call_args_list
                ))
                part_calls = [call for call in run_lanes.call_args_list
                              if call.args[0][0].name.startswith("P0.Tests.part-")]
                self.assertEqual([3, 3], [call.kwargs["jobs"] for call in part_calls])
                self.assertEqual(1, len(freshness))
                self.assertEqual(len(executions), freshness[0][0])
                self.assertEqual(len(names) + 2, len(set(freshness[0][1])))
                evidence = json.loads(
                    (coverage / "P0.Tests" / "partition.json").read_text(encoding="utf-8")
                )
                self.assertEqual(
                    ("failed" if failing_part else "passed", 3, "10.0.303", "18.6.0", [3, 2, 2]),
                    (evidence["verdict"], evidence["partCount"], evidence["sdkVersion"],
                     evidence["vstestVersion"], [part["cases"] for part in evidence["parts"]]),
                )
                self.assertEqual(
                    hashlib.sha256(b"P0.Tests").hexdigest(), evidence["assemblySha256"]
                )
                self.assertIn("P0.Tests partition admitted", stdout.getvalue())
                if failing_part is None:
                    verify_coverage.assert_called_once_with("dotnet", coverage)
                else:
                    verify_coverage.assert_not_called()
                self.assertFalse(work.exists())

    def run_partition_wiring_scenario(self, scenario: str, failure: str):
        """Run the real collector over a fake VSTest for one wiring negative."""

        name = "P0.Tests"
        project = MODULE.CiDotnetProject(
            f"tests/{name}/{name}.csproj", requires_exclusive_local_coverage=True
        )
        declaration = MODULE.DotnetTestPartition(name, (("Alpha",), ("Beta", "Gamma")))
        cases = self.partition_cases(name)
        swapped = ((f"{name}.Gamma", "Three"), (f"{name}.Beta", "Two"))
        part_two = MODULE.dotnet_partition_filter(MODULE.DotnetPartitionPart(declaration, 2))
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            repository = root / "repository"
            coverage = root / "coverage"
            output = repository / "tests" / name / "bin/Release/net10.0"
            output.mkdir(parents=True)
            (output / f"{name}.dll").write_bytes(b"assembly")
            unfiltered_names = "".join(
                f"{identity}\r\n"
                for identity in sorted({MODULE.canonical_vstest_identity(case) for case in cases})
            )
            if scenario == "stale listing":
                # A leftover with valid content; the fake VSTest then ignores the
                # listing option, so only the fresh-listing guard can reject it.
                (coverage / name).mkdir(parents=True)
                (coverage / name / "discovered-fqn.txt").write_text(
                    unfiltered_names, encoding="utf-8"
                )
            else:
                coverage.mkdir()
            executions: list[str | None] = []

            def option(command, prefix):
                return next(
                    (part.removeprefix(prefix) for part in command if part.startswith(prefix)),
                    None,
                )

            def fake_run(command, *, environment=None, log_path=None, **_kwargs):
                del environment
                if command[1:] == ["--version"]:
                    with log_path.open("a", encoding="utf-8") as log:
                        log.write("10.0.303\n")
                    return
                expression = option(command, "--TestCaseFilter:")
                selected = tuple(
                    case for case in cases
                    if expression is None or self.partition_filter_selects(
                        expression, MODULE.canonical_vstest_identity(case))
                )
                if "--ListTests" in command:
                    with log_path.open("a", encoding="utf-8") as log:
                        log.writelines(f"    {case}\n" for case in selected)
                    return
                if "--ListFullyQualifiedTests" in command:
                    if scenario == "stale listing" and expression is None:
                        return  # The option was ignored; no fresh listing appears.
                    Path(option(command, "--ListTestsTargetPath:")).write_text(
                        "".join(f"{identity}\r\n" for identity in sorted(
                            {MODULE.canonical_vstest_identity(case) for case in selected})),
                        encoding="utf-8",
                    )
                    return
                executions.append(expression)
                results = Path(option(command, "--ResultsDirectory:"))
                # Exit 0 and a correct identity Counter; part 2 binds its two
                # cases to each other's test methods in the swapped scenario.
                self.write_partition_trx(
                    results / "test-results.trx",
                    selected,
                    methods=(
                        swapped
                        if scenario == "swapped case" and expression == part_two
                        else None
                    ),
                )
                self.write_ci_coverage_pair(results / "attachment", {})

            with (
                patch.object(MODULE, "DOTNET_TEST_PARTITIONS", {name: declaration}),
                patch.object(MODULE, "flatten_ci_dotnet_projects", return_value=(project,)),
                patch.object(MODULE, "resolve_coverlet_adapter_path", return_value=root / "adapter"),
                patch.object(
                    MODULE, "find_project_release_output",
                    return_value=(output, Path("bin/Release/net10.0")),
                ),
                patch.object(MODULE, "canonical_production_release_outputs", return_value={}),
                patch.object(MODULE, "require_production_release_matches", return_value=()),
                patch.object(MODULE, "run", side_effect=fake_run),
                patch.object(MODULE, "verify_coverage") as verify_coverage,
                contextlib.redirect_stdout(io.StringIO()) as stdout,
                self.assertRaisesRegex(RuntimeError, failure),
            ):
                MODULE.collect_local_dotnet_coverage(
                    "dotnet", coverage, root / "work", {}, None,
                    repository_root=repository, work_owner_root=root,
                )

            verify_coverage.assert_not_called()
            self.assertFalse((root / "work").exists())
            evidence = json.loads(
                (coverage / name / "partition.json").read_text(encoding="utf-8")
            )
            self.assertEqual("failed", evidence["verdict"])
            return evidence, executions, stdout.getvalue()

    def test_partitioned_collector_rejects_a_stale_listing_before_any_part_runs(self) -> None:
        _evidence, executions, output = self.run_partition_wiring_scenario(
            "stale listing", r"P0\.Tests\.part-1-of-3\.discovery"
        )
        self.assertEqual([], executions, "a part ran after a stale listing")
        self.assertIn("VSTest listing exists before its discovery ran", output)

    def test_partitioned_collector_fails_a_swapped_case_binding_after_a_clean_run(self) -> None:
        evidence, executions, _output = self.run_partition_wiring_scenario(
            "swapped case", "is bound to test method"
        )
        self.assertEqual(3, len(executions))
        self.assertIn("is bound to test method", evidence["failure"])

    def test_partitioned_collector_rejects_caller_set_overrides_before_discovery(self) -> None:
        values = ("", "   ", "D:/capture")
        names = list(MODULE.LOCAL_PARTITION_OVERRIDE_ENVIRONMENT_VARIABLES)
        if sys.platform == "win32":
            names.append("nfc_visual_output_dir")
        for name in names:
            for value in values:
                with self.subTest(name=name, value=value), tempfile.TemporaryDirectory() as temporary:
                    root = Path(temporary)
                    work = root / "work"
                    with (
                        patch.object(MODULE, "resolve_coverlet_adapter_path") as adapter,
                        patch.object(MODULE, "prepare_local_dotnet_coverage_stage") as prepare,
                        patch.object(MODULE, "run") as run_command,
                        patch.object(MODULE, "verify_coverage") as verify_coverage,
                        self.assertRaisesRegex(RuntimeError, "forbids caller-set overrides: NFC_"),
                    ):
                        MODULE.collect_local_dotnet_coverage(
                            "dotnet", root / "coverage", work, {name: value}, None,
                            repository_root=root,
                        )
                    adapter.assert_not_called()
                    prepare.assert_not_called()
                    run_command.assert_not_called()
                    verify_coverage.assert_not_called()
                    self.assertFalse(work.exists())
        self.assertEqual(
            {"NFC_VISUAL_OUTPUT_DIR", "NFC_VISUAL_STAGE", "NFC_UI_REFERENCE_CAPTURE_DIR", "NFC_REPORT_VISUAL_INPUT"},
            set(MODULE.LOCAL_PARTITION_OVERRIDE_ENVIRONMENT_VARIABLES),
        )
        # A subset such as release Golden is never partitioned, so it keeps the overrides.
        project = next(
            project for project in MODULE.flatten_ci_dotnet_projects()
            if project.name == MODULE.UISMOKE_TEST_PROJECT
        )
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            stage = MODULE.LocalDotnetCoverageStage(
                project, root, root, root / f"{project.name}.dll", root, root, {}, ()
            )
            with (
                patch.object(MODULE, "prepare_local_dotnet_coverage_stage",
                             return_value=stage) as prepare,
                patch.object(MODULE, "run_local_dotnet_coverage_project") as run_project,
                patch.object(MODULE, "run_local_dotnet_partition") as partition,
                patch.object(MODULE, "require_local_dotnet_sources_unchanged"),
                contextlib.redirect_stdout(io.StringIO()),
            ):
                MODULE.collect_local_dotnet_coverage(
                    "dotnet", root / "coverage", root / "work",
                    {"NFC_VISUAL_OUTPUT_DIR": ""}, None, repository_root=root,
                    projects=(project,), collect_coverage=False,
                )
            partition.assert_not_called()
            self.assertNotIn("part", prepare.call_args.kwargs)
            run_project.assert_called_once()

    def test_release_golden_owners_never_consult_the_partition(self) -> None:
        for owner in (
            MODULE.release_golden_plan,
            MODULE.require_release_golden_results,
        ):
            source = inspect.getsource(owner)
            with self.subTest(owner=owner.__name__):
                for marker in (
                    "DOTNET_TEST_PARTITIONS",
                    "dotnet_partition",
                    "local_dotnet_test_partitions",
                    "require_exact_partition",
                ):
                    self.assertNotIn(marker, source)
                self.assertNotIn("test_case_filter", source)

    @staticmethod
    def uismoke_sources() -> list[Path]:
        project_root = ROOT / "tests" / MODULE.UISMOKE_TEST_PROJECT
        return sorted(
            path for path in project_root.rglob("*.cs")
            if not {"bin", "obj"} & set(path.relative_to(project_root).parts)
        )

    def test_uismoke_partition_lists_only_classes_with_tests(self) -> None:
        test_classes = set()
        for path in self.uismoke_sources():
            lines = code_lines(tuple(path.read_text(encoding="utf-8").splitlines()))
            test_classes.update(
                class_at(lines, index)
                for index, line in enumerate(lines)
                if has_test_attributes((line,))
            )
        uismoke = MODULE.DOTNET_TEST_PARTITIONS[MODULE.UISMOKE_TEST_PROJECT]
        self.assertEqual(set(), set().union(*uismoke.listed_parts) - test_classes)

    def test_uismoke_writers_outside_the_session_are_isolated_per_compiled_type(self) -> None:
        type_pattern = re.compile(
            r"^(?:(?:public|internal|private|protected|sealed|static|abstract|partial|file)\s+)*"
            r"(?:class|record|struct)\s+([A-Za-z_][A-Za-z0-9_]*)",
            re.MULTILINE,
        )
        variable_pattern = re.compile(r'"(NFC_[A-Z0-9_]+)"')
        root_pattern = re.compile(r'GetEnvironmentVariable\("NFC_TEST_AREA_ROOT"\)')
        directory_pattern = re.compile(r'"evidence"\s*,\s*"([^"]+)"')
        # ProfileCatalogProbeTests sets the child's trace path inside its own
        # TempWorkspace to detect forbidden writes; it is not a caller override.
        # NFC_TESTDATA_ROOT names a read-only fixture root, like NFC_TEST_REPOSITORY_ROOT.
        process_local = {
            "NFC_TEST_AREA_ROOT", "NFC_TEST_REPOSITORY_ROOT", "NFC_TESTDATA_ROOT", "NFC_STARTUP_TRACE_PATH",
        }
        allowed = process_local | set(MODULE.LOCAL_PARTITION_OVERRIDE_ENVIRONMENT_VARIABLES)
        writers: dict[str, set[str]] = {}
        variables: dict[str, set[str]] = {}
        sources = self.uismoke_sources()
        self.assertGreater(len(sources), 100)
        for path in sources:
            text = path.read_text(encoding="utf-8")
            declarations = [(match.start(), match[1]) for match in type_pattern.finditer(text)]
            for match in variable_pattern.finditer(text):
                variables.setdefault(match[1], set()).add(path.name)
            for match in root_pattern.finditer(text):
                directory = directory_pattern.search(text, match.end(), match.end() + 200)
                if directory is None:
                    continue  # The root is read without naming a fixed directory.
                owners = [name for start, name in declarations if start < match.start()]
                self.assertTrue(owners, f"no compiled type owns {directory[0]} in {path.name}")
                writers.setdefault(directory[1], set()).add(owners[-1])
        self.assertEqual(set(), set(variables) - allowed, "unlisted NFC_* variable read by UiSmoke")
        self.assertEqual(
            set(MODULE.LOCAL_PARTITION_OVERRIDE_ENVIRONMENT_VARIABLES),
            set(variables) - process_local,
        )
        self.assertEqual(
            {name: owners for name, owners in writers.items() if len(owners) > 1}, {},
            "a fixed test-area directory has more than one writer type",
        )
        self.assertLessEqual(
            {
                "v114-ctrlram-slot47": {"CtrlRamLaunchTests"},
                "nav-focus-underline": {"NavigationFocusIndicatorTests"},
            }.items(),
            writers.items(),
        )

    def test_python_lane_emits_one_json_report_before_policy_validation(self) -> None:
        commands: list[list[str]] = []
        python_collection = {
            "coveragePyVersion": "7.14.3",
            "pytestCovVersion": "6.3.0",
        }
        with tempfile.TemporaryDirectory() as temporary:
            coverage_directory = Path(temporary) / "python"
            coverage_report = coverage_directory / "coverage.json"
            with (
                patch.object(MODULE, "require_python_modules"),
                patch.object(
                    MODULE,
                    "load_baseline",
                    return_value={"collection": {"python": python_collection}},
                ),
                patch.object(
                    MODULE,
                    "require_python_distribution_versions",
                ) as require_versions,
                patch.object(
                    MODULE,
                    "reset_coverage_directory",
                    return_value=coverage_directory,
                ),
                patch.object(
                    MODULE,
                    "run",
                    side_effect=lambda command, **_kwargs: commands.append(command),
                ),
                patch.object(MODULE, "verify_coverage") as verify_coverage,
            ):
                MODULE.verify_python()

        pytest_command = next(command for command in commands if "pytest" in command)
        self.assertIn(f"--cov-report=json:{coverage_report}", pytest_command)
        require_versions.assert_called_once_with(
            {"coverage": "7.14.3", "pytest-cov": "6.3.0"}
        )
        verify_coverage.assert_called_once_with("python", coverage_report)

    def test_python_lane_rejects_coverage_environment_overrides_before_commands(
        self,
    ) -> None:
        overrides = {
            "PYTEST_ADDOPTS": "--no-cov",
            "COVERAGE_RCFILE": "coverage-alt.ini",
            "COVERAGE_PROCESS_START": "coverage-alt.ini",
        }
        for variable, value in overrides.items():
            with (
                self.subTest(variable=variable),
                patch.dict(os.environ, {variable: value}, clear=True),
                patch.object(MODULE, "require_python_modules") as require_modules,
                patch.object(MODULE, "run") as run_command,
                self.assertRaisesRegex(RuntimeError, variable),
            ):
                MODULE.verify_python()

            require_modules.assert_not_called()
            run_command.assert_not_called()

    def test_python_coverage_collector_versions_must_match_baseline(self) -> None:
        expected = {"coverage": "7.14.3", "pytest-cov": "6.3.0"}
        with patch.object(
            MODULE.importlib_metadata,
            "version",
            side_effect=lambda distribution: expected[distribution],
        ):
            MODULE.require_python_distribution_versions(expected)

        with (
            patch.object(
                MODULE.importlib_metadata,
                "version",
                side_effect=lambda distribution: (
                    "7.14.2" if distribution == "coverage" else expected[distribution]
                ),
            ),
            self.assertRaisesRegex(
                RuntimeError,
                "coverage expected 7.14.3, found 7.14.2",
            ),
        ):
            MODULE.require_python_distribution_versions(expected)

    def test_ci_dotnet_shards_form_one_closed_exact_project_partition(self) -> None:
        expected = {
            "bootstrap": (
                "tests/NvtFwCombiner.Bootstrap.Tests/"
                "NvtFwCombiner.Bootstrap.Tests.csproj",
            ),
            "ui": (
                "tests/NvtFwCombiner.UiSmoke.Tests/NvtFwCombiner.UiSmoke.Tests.csproj",
            ),
            "core": (
                "tests/NvtFwCombiner.Domain.Tests/NvtFwCombiner.Domain.Tests.csproj",
                "tests/NvtFwCombiner.Application.Tests/"
                "NvtFwCombiner.Application.Tests.csproj",
                "tests/NvtFwCombiner.Infrastructure.Tests/"
                "NvtFwCombiner.Infrastructure.Tests.csproj",
                "tests/NvtFwCombiner.ProfileContract.Tests/"
                "NvtFwCombiner.ProfileContract.Tests.csproj",
                "tests/NvtFwCombiner.GoldenRegression.Tests/"
                "NvtFwCombiner.GoldenRegression.Tests.csproj",
                "tests/NvtFwCombiner.Architecture.Tests/"
                "NvtFwCombiner.Architecture.Tests.csproj",
            ),
        }

        expected = {
            "bootstrap": expected["bootstrap"],
            **{name: expected["bootstrap"] for name in MODULE.CI_BOOTSTRAP_PARTS},
            **{name: expected["ui"] for name in MODULE.CI_UI_PARTS},
            "core": expected["core"],
        }
        actual = {
            shard: tuple(project.relative_path for project in projects)
            for shard, projects in MODULE.CI_DOTNET_SHARDS.items()
        }

        self.assertEqual(expected, actual)
        self.assertEqual(
            [
                "tests/NvtFwCombiner.UiSmoke.Tests/NvtFwCombiner.UiSmoke.Tests.csproj",
            ],
            [
                project.relative_path
                for project in MODULE.flatten_ci_dotnet_projects()
                if project.requires_exclusive_local_coverage
            ],
        )
        self.assertEqual(
            [
                "tests/NvtFwCombiner.Bootstrap.Tests/"
                "NvtFwCombiner.Bootstrap.Tests.csproj",
                "tests/NvtFwCombiner.UiSmoke.Tests/NvtFwCombiner.UiSmoke.Tests.csproj",
            ],
            [
                project.relative_path
                for project in MODULE.flatten_ci_dotnet_projects()
                if project.requires_external_tools_fixture
            ],
        )
        flattened = [path for projects in actual.values() for path in projects]
        solution_test_projects = {
            project.attrib["Path"].replace("\\", "/")
            for project in MODULE.ET.parse(MODULE.SOLUTION).findall(".//Project")
            if (
                MODULE.PurePosixPath(project.attrib["Path"]).parts[0] == "tests"
                and MODULE.PurePosixPath(project.attrib["Path"]).stem.endswith(".Tests")
            )
        }
        self.assertEqual(22, len(flattened))
        self.assertEqual(8, len(set(flattened)))
        self.assertEqual(solution_test_projects, set(flattened))
        self.assertFalse(hasattr(MODULE.CiDotnetProject, "expected_total"))
        self.assertFalse(hasattr(MODULE.CiDotnetProject, "expected_skipped"))

    @staticmethod
    def ci_bootstrap_cases() -> tuple[str, ...]:
        prefix = MODULE.CI_BOOTSTRAP_COMPARISON
        return (
            *(f"NvtFwCombiner.Bootstrap.Tests.Other.Case{index}" for index in range(3)),
            *(f"{prefix}+Group{index:02}.Case" for index in range(1, 9)),
            f"{prefix}.EdgeCascadePartitionsPreserveEveryOriginalRowExactlyOnce",
            f"{prefix}.ParallelComparisonGroupsReuseOneProductCompilation",
            *(
                term + "Case"
                for terms in MODULE.CI_BOOTSTRAP_PARTS.values()
                for term in terms
                if not term.startswith(prefix)
            ),
        )

    @staticmethod
    def ci_ui_cases() -> tuple[str, ...]:
        declaration = MODULE.DOTNET_TEST_PARTITIONS[MODULE.UISMOKE_TEST_PROJECT]
        return (
            f"{declaration.namespace}.{declaration.listed_parts[0][0]}.Case",
            f"{declaration.namespace}.{declaration.listed_parts[1][0]}.Case",
            f"{declaration.namespace}.FutureTests.Theory(value: 1)",
            f"{declaration.namespace}.FutureTests.Theory(value: 2)",
        )

    def test_ci_ui_reuses_local_declaration_and_filter_with_seventeen_shards(self) -> None:
        self.assertEqual(17, len(MODULE.CI_DOTNET_SHARDS))
        self.assertNotIn("ui", MODULE.CI_DOTNET_SHARDS)
        declaration = MODULE.DOTNET_TEST_PARTITIONS[MODULE.UISMOKE_TEST_PROJECT]
        self.assertEqual(3, len(MODULE.CI_UI_PARTS))
        for shard, part in MODULE.CI_UI_PARTS.items():
            self.assertIs(declaration, part.declaration)
            self.assertEqual(MODULE.dotnet_partition_filter(part), MODULE.ci_dotnet_filter(shard))
            self.assertEqual(MODULE.UISMOKE_TEST_PROJECT, MODULE.CI_DOTNET_SHARDS[shard][0].name)
        self.assertEqual(tuple(MODULE.CI_DOTNET_SHARDS), REPOSITORY_VALIDATOR.CI_DOTNET_TEST_SHARDS)

    def test_ci_ui_refuses_capture_overrides_before_any_work(self) -> None:
        for name in MODULE.LOCAL_PARTITION_OVERRIDE_ENVIRONMENT_VARIABLES:
            with (
                self.subTest(name=name),
                patch.dict(os.environ, {name: ""}),
                patch.object(MODULE, "resolve_dotnet") as resolve,
                self.assertRaisesRegex(RuntimeError, "caller-set overrides"),
            ):
                MODULE.verify_ci_dotnet_test_shard("ui-part1")
            resolve.assert_not_called()

    def test_ci_ui_aggregate_rejects_missing_empty_duplicate_and_changed_complete(self) -> None:
        source_sha = "3" * 40
        shard = "ui-part1"
        for defect in ("missing", "empty", "duplicate", "complete", "fqn"):
            with self.subTest(defect=defect), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                downloads = root / "downloads"
                self.stage_complete_ci_dotnet_evidence(downloads, source_sha)
                artifact = self.ci_artifact_root(downloads, shard)
                manifest_path = artifact / f"shards/{shard}/manifest.json"
                manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
                result = artifact / f"shards/{shard}/results/{MODULE.UISMOKE_TEST_PROJECT}/attempt-1"
                target = result / ("unfiltered-tests.txt" if defect == "complete" else "discovered-fqn.txt" if defect == "fqn" else "discovered-tests.txt")
                if defect == "missing":
                    target.unlink()
                elif defect == "empty":
                    self.write_vstest_discovery(target, ())
                elif defect == "fqn":
                    target.write_text("Other.Tests.Hidden.Case\n", encoding="utf-8")
                else:
                    cases = MODULE.parse_vstest_discovery(target)
                    self.write_vstest_discovery(target, (*cases.elements(), next(iter(cases))))
                if target.exists():
                    manifest["files"][target.relative_to(artifact).as_posix()] = hashlib.sha256(target.read_bytes()).hexdigest()
                    self.write_ci_manifest(manifest_path, manifest)
                with (
                    patch.object(MODULE, "ROOT", root),
                    patch.object(MODULE, "COVERAGE_ROOT", root / "coverage"),
                    patch.object(MODULE, "repository_sdk_version", return_value="10.0.301"),
                    patch.object(MODULE, "verify_coverage") as coverage,
                    patch.dict(os.environ, self.ci_finalizer_environment(source_sha)),
                    self.assertRaises(RuntimeError),
                ):
                    MODULE.finalize_ci_dotnet_evidence(downloads)
                coverage.assert_not_called()

    def test_ci_bootstrap_filters_assign_each_id_once_and_fail_closed(self) -> None:
        cases = (*self.ci_bootstrap_cases(), self.ci_bootstrap_cases()[3])
        parts = MODULE.ci_bootstrap_partition(Counter(cases))
        self.assertEqual(Counter(cases), sum(parts.values(), Counter()))
        for identity in cases:
            selected = [
                shard for shard in parts
                if self.partition_filter_selects(MODULE.ci_dotnet_filter(shard), identity)
            ]
            self.assertEqual(1, len(selected))
            self.assertIn(identity, parts[selected[0]])
        for suffix in ("+Group09.Case", "+Group010.Case", "+EdgeCounts07.Case"):
            with self.subTest(suffix=suffix), self.assertRaisesRegex(RuntimeError, "exactly one"):
                MODULE.ci_bootstrap_partition(Counter((*cases, MODULE.CI_BOOTSTRAP_COMPARISON + suffix)))
        with (
            patch.dict(MODULE.CI_BOOTSTRAP_PARTS, {"duplicate": MODULE.CI_BOOTSTRAP_PARTS["bootstrap-group01"]}),
            self.assertRaisesRegex(RuntimeError, "exactly one"),
        ):
            MODULE.ci_bootstrap_partition(Counter(cases))
        # Remainder tests alone leave every declared term stale; that error names them first.
        with self.assertRaisesRegex(RuntimeError, "select no discovered test: .*bootstrap-group01: "):
            MODULE.ci_bootstrap_partition(Counter(cases[:3]))
        # Every term selects a test but the remainder is empty.
        with self.assertRaisesRegex(RuntimeError, "zero tests"):
            MODULE.ci_bootstrap_partition(Counter(cases[3:]))

    def test_ci_bootstrap_partition_names_each_declared_term_that_selects_no_test(self) -> None:
        # The complete discovery keeps the real names; only one declared term or C# type drifts.
        cases = self.ci_bootstrap_cases()
        namespace = "NvtFwCombiner.Bootstrap.Tests."
        mutations = {
            "wrong type name": lambda term: term.removesuffix("s.") + ".",
            "dropped IcFiles prefix": lambda term: term.replace(".IcFiles.", ".", 1),
            "wrong namespace": lambda term: term.replace(namespace, "NvtFwCombiner.Bootstrap.Test.", 1),
        }
        declared = [
            (part, term)
            for part, terms in MODULE.CI_BOOTSTRAP_PARTS.items()
            for term in terms
            if not term.startswith(MODULE.CI_BOOTSTRAP_COMPARISON)
        ]
        applied: set[str] = set()
        for part, term in declared:
            self.assertTrue(term.startswith(namespace) and term.endswith("Tests."), term)
            for mutation, mutate in mutations.items():
                stale = mutate(term)
                if stale == term:
                    continue
                applied.add(mutation)
                terms = tuple(stale if entry == term else entry for entry in MODULE.CI_BOOTSTRAP_PARTS[part])
                with (
                    self.subTest(mutation=mutation, term=stale),
                    patch.dict(MODULE.CI_BOOTSTRAP_PARTS, {part: terms}),
                    self.assertRaisesRegex(RuntimeError, re.escape(f"{part}: {stale}")),
                ):
                    MODULE.ci_bootstrap_partition(Counter(cases))
            renamed = tuple(case.replace(term, mutations["wrong type name"](term)) for case in cases)
            with (
                self.subTest(renamed=term),
                self.assertRaisesRegex(RuntimeError, re.escape(f"{part}: {term}")),
            ):
                MODULE.ci_bootstrap_partition(Counter(renamed))
        self.assertEqual(set(mutations), applied)
        outer = MODULE.CI_BOOTSTRAP_COMPARISON + "."
        with self.assertRaisesRegex(RuntimeError, re.escape(f"bootstrap-group06: {outer}")):
            MODULE.ci_bootstrap_partition(Counter(case for case in cases if not case.startswith(outer)))

    def test_ci_bootstrap_discovery_rejects_filtered_or_real_identity_drift(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            unfiltered = root / "all.txt"
            names = root / "fqn.txt"
            selected = root / "selected.txt"
            cases = self.ci_bootstrap_cases()
            self.write_vstest_discovery(unfiltered, cases)
            names.write_text("\n".join(cases), encoding="utf-8")
            shard = "bootstrap-group01"
            comparison = "NvtFwCombiner.Bootstrap.Tests.IcFiles.IcRuleRouteComparisonTests"
            self.write_vstest_discovery(selected, (f"{comparison}+Group01.Case",))
            self.assertEqual(Counter(cases), MODULE.require_ci_bootstrap_discovery(shard, selected, unfiltered, names))
            self.write_vstest_discovery(selected, (f"{comparison}+Group02.Case",))
            with self.assertRaisesRegex(RuntimeError, "declared Bootstrap partition"):
                MODULE.require_ci_bootstrap_discovery(shard, selected, unfiltered, names)
            self.write_vstest_discovery(selected, cases)
            with self.assertRaisesRegex(RuntimeError, "declared Bootstrap partition"):
                MODULE.require_ci_bootstrap_discovery(shard, selected, unfiltered, names)
            names.write_text("Probe.Other.Test\n", encoding="utf-8")
            with self.assertRaisesRegex(RuntimeError, "real fully qualified"):
                MODULE.require_ci_bootstrap_discovery(shard, selected, unfiltered, names)

    def test_ci_partition_approved_skips_must_exist_in_the_complete_discovery(self) -> None:
        project = MODULE.CI_DOTNET_SHARDS["bootstrap"][0]
        complete = Counter(self.ci_bootstrap_cases())
        parts = MODULE.ci_bootstrap_partition(complete)
        private = "NvtFwCombiner.Bootstrap.Tests.Other.Case1"
        with (
            patch.object(MODULE, "PRIVATE_REFERENCE_BOOTSTRAP_SKIPS", (private,)),
            patch.dict(os.environ, {MODULE.PRIVATE_ASSETS_ENVIRONMENT_VARIABLE: ""}),
        ):
            self.assertEqual(
                Counter((private,)),
                MODULE.ci_partition_approved_skips(project, complete, parts["bootstrap"]),
            )
            self.assertEqual(
                Counter(),
                MODULE.ci_partition_approved_skips(project, complete, parts["bootstrap-group01"]),
            )
            without_private = complete - Counter((private,))
            for shard, selected in parts.items():
                with (
                    self.subTest(shard=shard),
                    self.assertRaisesRegex(RuntimeError, "approved skipped tests are missing"),
                ):
                    MODULE.ci_partition_approved_skips(project, without_private, selected)

    def test_pre_push_quick_filter_selects_inventory_and_exact_count_tests(self) -> None:
        self.assertEqual(
            "FullyQualifiedName~Inventory|FullyQualifiedName~HasExact|FullyQualifiedName~Exactly"
            "|FullyQualifiedName~IcMetadataConsumerInspectionTests"
            "|FullyQualifiedName~IcMetadataProjectionComparisonTests",
            MODULE.PRE_PUSH_QUICK_FILTER,
        )
        for selected in (
            "NvtFwCombiner.Bootstrap.Tests.AbGroupTests.AbGroupInventoryHasExactly23Rows",
            "NvtFwCombiner.Bootstrap.Tests.FormatTests.FormatConsumerInventoryHasExactCounts",
            "NvtFwCombiner.Bootstrap.Tests.IcFiles.IcMetadataConsumerInspectionTests.Case",
            "NvtFwCombiner.Bootstrap.Tests.IcFiles.IcMetadataProjectionComparisonTests.Case",
        ):
            self.assertTrue(self.partition_filter_selects(MODULE.PRE_PUSH_QUICK_FILTER, selected))
        self.assertFalse(self.partition_filter_selects(
            MODULE.PRE_PUSH_QUICK_FILTER, "NvtFwCombiner.Bootstrap.Tests.Other.Case1",
        ))
        self.assertEqual(MODULE.BOOTSTRAP_TEST_PROJECT, MODULE.bootstrap_test_project().name)

    def test_pre_push_checks_structure_builds_then_runs_the_quick_filter_then_optional_shards(self) -> None:
        project = MODULE.bootstrap_test_project()
        for shard_jobs in (None, 4):
            with self.subTest(shard_jobs=shard_jobs), tempfile.TemporaryDirectory() as temporary:
                coverage = Path(temporary)
                steps = MagicMock()
                with (
                    patch.object(MODULE, "verify_structure", steps.structure),
                    patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
                    patch.object(MODULE, "reset_coverage_directory", return_value=coverage),
                    patch.object(MODULE, "dotnet_batch_environment", return_value={}),
                    patch.object(MODULE, "run_dotnet_build_plan", steps.build),
                    patch.object(MODULE, "collect_local_dotnet_coverage", steps.quick),
                    patch.object(MODULE, "run_local_bootstrap_shards", steps.shards),
                    patch.object(MODULE, "cleanup_dotnet_batch", steps.cleanup),
                ):
                    MODULE.verify_pre_push(shard_jobs=shard_jobs)

                self.assertEqual(
                    ["structure", "build", "quick", *(("shards",) if shard_jobs else ()), "cleanup"],
                    [name for name, _args, _kwargs in steps.mock_calls],
                )
                steps.structure.assert_called_once_with(None)
                # The full plan keeps the repository and format prechecks.
                steps.build.assert_called_once_with("dotnet", environment={}, log_path=None)
                quick = steps.quick.call_args.kwargs
                self.assertEqual((project,), quick["projects"])
                self.assertFalse(quick["collect_coverage"])
                self.assertEqual({project.name: MODULE.PRE_PUSH_QUICK_FILTER}, quick["test_case_filters"])
                if shard_jobs:
                    steps.shards.assert_called_once_with(
                        "dotnet", {}, coverage / "bootstrap-shards", jobs=shard_jobs,
                    )

    def test_pre_push_structure_failure_stops_before_the_build(self) -> None:
        with (
            patch.object(MODULE, "verify_structure",
                         side_effect=RuntimeError("confidential path in docs/references")),
            patch.object(MODULE, "resolve_dotnet") as resolve,
            patch.object(MODULE, "run_dotnet_build_plan") as build,
            patch.object(MODULE, "cleanup_dotnet_batch") as cleanup,
            self.assertRaisesRegex(RuntimeError, "confidential path"),
        ):
            MODULE.verify_pre_push()
        resolve.assert_not_called()
        build.assert_not_called()
        cleanup.assert_not_called()

    def test_pre_push_quick_failure_skips_shards_and_still_cleans_up(self) -> None:
        with (
            patch.object(MODULE, "verify_structure"),
            patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
            patch.object(MODULE, "reset_coverage_directory", return_value=Path("coverage")),
            patch.object(MODULE, "dotnet_batch_environment", return_value={}),
            patch.object(MODULE, "run_dotnet_build_plan"),
            patch.object(MODULE, "collect_local_dotnet_coverage",
                         side_effect=RuntimeError("local .NET coverage projects failed")),
            patch.object(MODULE, "run_local_bootstrap_shards") as shards,
            patch.object(MODULE, "cleanup_dotnet_batch") as cleanup,
            self.assertRaisesRegex(RuntimeError, "coverage projects failed"),
        ):
            MODULE.verify_pre_push(shard_jobs=3)
        shards.assert_not_called()
        cleanup.assert_called_once()

    def test_pre_push_rejects_other_modes_and_passes_jobs_only_with_shards(self) -> None:
        with patch.object(MODULE, "verify_pre_push") as verify:
            with self.assertRaisesRegex(SystemExit, "requires --pre-push"):
                MODULE.execute_verification(MODULE.parse_args(["--bootstrap-shards"]))
            for flag in ("--all", "--skip-python", "--skip-dotnet", "--skip-structure",
                         "--structure-only", "--release-golden", "--ci-dotnet-build",
                         "--ci-dotnet-test-shard=bootstrap", "--ci-python-shard=python",
                         f"--lane-timeout-seconds={MODULE.DEFAULT_LANE_TIMEOUT_SECONDS}",
                         "--jobs=2"):
                with self.subTest(flag=flag), self.assertRaises(SystemExit):
                    MODULE.execute_verification(MODULE.parse_args(["--pre-push", flag]))
            verify.assert_not_called()
            with self.assertRaisesRegex(SystemExit, "public verification flags"):
                MODULE.validate_internal_lane_arguments(
                    MODULE.parse_args(["--internal-lane=dotnet", "--pre-push"])
                )
            for arguments, shard_jobs in (
                (["--pre-push"], None),
                (["--pre-push", "--bootstrap-shards"], MODULE.DEFAULT_VERIFY_JOBS),
                (["--pre-push", "--bootstrap-shards", "--jobs=4"], 4),
            ):
                with self.subTest(arguments=arguments), contextlib.redirect_stdout(io.StringIO()):
                    verify.reset_mock()
                    self.assertEqual(0, MODULE.execute_verification(MODULE.parse_args(arguments)))
                    verify.assert_called_once_with(shard_jobs=shard_jobs)
            verify.side_effect = RuntimeError("Bootstrap CI shards failed: bootstrap")
            with contextlib.redirect_stderr(io.StringIO()) as stderr:
                self.assertEqual(1, MODULE.execute_verification(MODULE.parse_args(["--pre-push"])))
            self.assertIn("VERIFICATION FAILED: Bootstrap CI shards failed", stderr.getvalue())

    def run_fake_bootstrap_shards(
        self, root: Path, cases: tuple[str, ...], *, jobs: int, failing: frozenset[str] = frozenset(),
    ) -> tuple[list[str], MagicMock]:
        """Run the shard runner with a fake VSTest that lists and runs ``cases``."""

        executed: list[str] = []
        output = root / "bin"
        output.mkdir()

        def argument(arguments: list[str], prefix: str) -> str | None:
            return next((item.removeprefix(prefix) for item in arguments if item.startswith(prefix)), None)

        def fake_run(command, *, environment, log_path, **_kwargs) -> None:
            del environment
            arguments = [str(item) for item in command]
            test_filter = argument(arguments, "--TestCaseFilter:")
            selected = tuple(
                case for case in cases
                if test_filter is None or self.partition_filter_selects(test_filter, case)
            )
            if "--ListFullyQualifiedTests" in arguments:
                Path(argument(arguments, "--ListTestsTargetPath:")).write_text(
                    "\n".join(selected), encoding="utf-8",
                )
            elif "--ListTests" in arguments:
                self.write_vstest_discovery(log_path, selected)
            else:
                outcomes = tuple("Failed" if case in failing else "Passed" for case in selected)
                self.write_ci_trx(
                    Path(argument(arguments, "--ResultsDirectory:")) / "test-results.trx",
                    total=len(selected), skipped=0, identities=selected, outcomes=outcomes,
                )
                executed.extend(selected)
                if "Failed" in outcomes:
                    raise subprocess.CalledProcessError(1, command)

        with (
            patch.object(MODULE, "find_project_release_output", return_value=(output, Path("net10.0"))),
            patch.object(MODULE, "regular_tree_hashes", return_value={"a.dll": "1"}),
            patch.object(MODULE, "require_regular_tree_hashes") as require_hashes,
            patch.object(MODULE, "current_dotnet_producer_platform", return_value="this-host"),
            patch.object(
                MODULE, "approved_platform_skip_identities", return_value=Counter(),
            ) as approved_skips,
            patch.object(MODULE, "run", side_effect=fake_run),
            contextlib.redirect_stdout(io.StringIO()),
        ):
            try:
                MODULE.run_local_bootstrap_shards("dotnet", {}, root / "shards", jobs=jobs)
            finally:
                require_hashes.assert_called_once_with(
                    output, {"a.dll": "1"}, boundary=MODULE.ROOT,
                    description=f"{MODULE.BOOTSTRAP_TEST_PROJECT} pre-push Release output",
                )
                self.assertTrue(approved_skips.call_args_list)
                self.assertEqual(
                    {"this-host"},
                    {call.args[1] for call in approved_skips.call_args_list},
                )
        return executed, require_hashes

    def test_bootstrap_shards_run_every_ci_shard_once_and_keep_the_output(self) -> None:
        cases = self.ci_bootstrap_cases()
        for jobs in (1, 3):
            with self.subTest(jobs=jobs), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                with patch.object(MODULE, "run_lanes", wraps=MODULE.run_lanes) as run_lanes:
                    executed, _ = self.run_fake_bootstrap_shards(root, cases, jobs=jobs)
                self.assertEqual(Counter(cases), Counter(executed))
                self.assertEqual(jobs, run_lanes.call_args.kwargs["jobs"])
                self.assertEqual(
                    ["bootstrap", *MODULE.CI_BOOTSTRAP_PARTS],
                    [lane.name for lane in run_lanes.call_args.args[0]],
                )
                self.assertEqual(
                    sorted(("bootstrap", *MODULE.CI_BOOTSTRAP_PARTS)),
                    sorted(path.name for path in (root / "shards").iterdir()
                           if path.is_dir() and path.name != "logs"),
                )

    def test_bootstrap_shards_report_every_failed_shard_and_a_changed_output(self) -> None:
        cases = self.ci_bootstrap_cases()
        failing = frozenset((f"{MODULE.CI_BOOTSTRAP_COMPARISON}+Group01.Case", cases[0]))
        with tempfile.TemporaryDirectory() as temporary:
            with self.assertRaisesRegex(
                RuntimeError, r"^Bootstrap CI shards failed: bootstrap, bootstrap-group01$",
            ):
                self.run_fake_bootstrap_shards(Path(temporary), cases, jobs=3, failing=failing)
        with tempfile.TemporaryDirectory() as temporary, patch.object(
            MODULE, "require_regular_tree_hashes",
            side_effect=RuntimeError("pre-push Release output inventory or hash changed"),
        ):
            root = Path(temporary)
            (root / "bin").mkdir()
            with (
                patch.object(MODULE, "find_project_release_output",
                             return_value=(root / "bin", Path("net10.0"))),
                patch.object(MODULE, "regular_tree_hashes", return_value={}),
                patch.object(MODULE, "run_lanes", return_value=()),
                patch.object(MODULE, "run"),
                patch.object(MODULE, "parse_vstest_discovery", return_value=Counter()),
                patch.object(MODULE, "ci_bootstrap_partition"),
                contextlib.redirect_stdout(io.StringIO()),
                self.assertRaisesRegex(RuntimeError, "hash changed"),
            ):
                MODULE.run_local_bootstrap_shards("dotnet", {}, root / "shards", jobs=3)

    def test_ci_bootstrap_aggregate_rejects_a_removed_approved_skip(self) -> None:
        source_sha = "3" * 40
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            downloads = root / "d"
            self.stage_complete_ci_dotnet_evidence(downloads, source_sha)
            with (
                patch.object(
                    MODULE,
                    "PRIVATE_REFERENCE_BOOTSTRAP_SKIPS",
                    ("NvtFwCombiner.Bootstrap.Tests.Removed.PrivateCase",),
                ),
                patch.dict(
                    os.environ,
                    {
                        **self.ci_finalizer_environment(source_sha),
                        MODULE.PRIVATE_ASSETS_ENVIRONMENT_VARIABLE: "",
                    },
                ),
                patch.object(MODULE, "ROOT", root),
                patch.object(MODULE, "COVERAGE_ROOT", root / "coverage"),
                patch.object(MODULE, "repository_sdk_version", return_value="10.0.301"),
                patch.object(MODULE, "verify_coverage") as coverage,
                self.assertRaisesRegex(RuntimeError, "approved skipped tests are missing"),
            ):
                MODULE.finalize_ci_dotnet_evidence(downloads)
            coverage.assert_not_called()

    def test_vstest_discovery_drives_expected_inventory_without_manual_totals(
        self,
    ) -> None:
        project = MODULE.CiDotnetProject("tests/Probe/Probe.Tests.csproj")
        with tempfile.TemporaryDirectory() as temporary:
            discovery = Path(temporary) / "discovered-tests.txt"
            trx = Path(temporary) / "test-results.trx"
            self.write_vstest_discovery(discovery, 3)
            self.write_ci_trx(trx, total=3, skipped=0)
            counters = {"total": 3, "passed": 3, "failed": 0, "skipped": 0}

            MODULE.require_discovered_test_results(
                project, discovery, trx, counters, "windows"
            )

            counters["total"] = 2
            with self.assertRaisesRegex(RuntimeError, "discovered/executed"):
                MODULE.require_discovered_test_results(
                    project, discovery, trx, counters, "windows"
                )

            discovery_identities = (
                'Probe.Tests.Theory(value: "console-truncated…")',
                'Probe.Tests.Theory(value: "second-console-truncated…")',
            )
            trx_identities = (
                'Probe.Tests.Theory(value: "complete-long-value-a")',
                'Probe.Tests.Theory(value: "complete-long-value-b")',
            )
            self.write_vstest_discovery(discovery, discovery_identities)
            self.write_ci_trx(
                trx,
                total=2,
                skipped=0,
                identities=trx_identities,
            )
            MODULE.require_discovered_test_results(
                project,
                discovery,
                trx,
                {"total": 2, "passed": 2, "failed": 0, "skipped": 0},
                "windows",
            )

    def test_trx_placeholder_result_uses_its_exact_test_definition(self) -> None:
        test_id = "ddf21aca-0ac4-b253-2683-07db54c563b2"
        placeholder = (
            "<unknown test ID "
            "7319304e40d766aa6b0fbff5fa1c07f149c0b3ee9f65fece7100f329d87d7e20>"
        )
        identity = (
            "NvtFwCombiner.Infrastructure.Tests.Bundles."
            "ProfileBundleSchemaValidatorTests."
            "ValidateEntriesRejectsMissingOrNullCompositionProfileShape"
            '(mutation: "clone-source")'
        )
        with tempfile.TemporaryDirectory() as temporary:
            trx = Path(temporary) / "test-results.trx"
            root = MODULE.ET.Element(
                "TestRun",
                xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010",
            )
            results = MODULE.ET.SubElement(root, "Results")
            MODULE.ET.SubElement(
                results,
                "UnitTestResult",
                testId=test_id,
                testName=placeholder,
                outcome="Passed",
            )
            definitions = MODULE.ET.SubElement(root, "TestDefinitions")
            definition = MODULE.ET.SubElement(
                definitions,
                "UnitTest",
                id=test_id,
                name=identity,
            )
            MODULE.ET.ElementTree(root).write(
                trx,
                encoding="utf-8",
                xml_declaration=True,
            )

            outcomes = MODULE.parse_trx_test_outcomes(trx)
            self.assertEqual(
                {identity: 1},
                MODULE.parse_trx_test_outcomes(trx, preserve_case_identity=True)["Passed"],
            )
            definition.set("id", "different-test-id")
            MODULE.ET.ElementTree(root).write(
                trx,
                encoding="utf-8",
                xml_declaration=True,
            )
            with self.assertRaisesRegex(RuntimeError, "no unique test definition"):
                MODULE.parse_trx_test_outcomes(trx)
            with self.assertRaisesRegex(RuntimeError, "no unique test definition"):
                MODULE.parse_trx_test_outcomes(trx, preserve_case_identity=True)

        self.assertEqual(
            MODULE.Counter(
                {
                    "NvtFwCombiner.Infrastructure.Tests.Bundles."
                    "ProfileBundleSchemaValidatorTests."
                    "ValidateEntriesRejectsMissingOrNullCompositionProfileShape": 1
                }
            ),
            outcomes["Passed"],
        )

    def test_private_reference_skips_are_approved_only_without_private_assets(self) -> None:
        bootstrap = MODULE.CiDotnetProject(
            "tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj"
        )
        infrastructure = MODULE.CiDotnetProject(
            "tests/NvtFwCombiner.Infrastructure.Tests/NvtFwCombiner.Infrastructure.Tests.csproj"
        )
        private = Counter(
            MODULE.canonical_vstest_identity(identity)
            for identity in PRIVATE_REFERENCE_BOOTSTRAP_SKIPS
        )
        restored = patch.object(MODULE, "PRIVATE_REFERENCE_BOOTSTRAP_SKIPS", PRIVATE_REFERENCE_BOOTSTRAP_SKIPS)
        with restored, patch.dict(os.environ, {MODULE.PRIVATE_ASSETS_ENVIRONMENT_VARIABLE: ""}):
            self.assertEqual(private, MODULE.approved_platform_skip_identities(bootstrap, "windows"))
            self.assertEqual(
                private + Counter(
                    MODULE.canonical_vstest_identity(identity)
                    for identity in MODULE.WINDOWS_PROCESSOR_BOOTSTRAP_SKIPS
                ),
                MODULE.approved_platform_skip_identities(bootstrap, "non-windows"),
            )
            self.assertEqual(
                Counter(),
                MODULE.approved_platform_skip_identities(infrastructure, "windows"),
            )
        with restored, patch.dict(os.environ, {MODULE.PRIVATE_ASSETS_ENVIRONMENT_VARIABLE: "configured"}):
            self.assertEqual(
                Counter(),
                MODULE.approved_platform_skip_identities(bootstrap, "windows"),
            )

    def test_nt51925_golden_skips_require_an_absent_or_blank_mirror_on_every_producer(
        self,
    ) -> None:
        expected = Counter(
            (
                "NvtFwCombiner.Bootstrap.Tests.Nt51925CanonicalGoldenTests.Fw200StandardMergeMatchesTheCompleteOwnerOutput",
                "NvtFwCombiner.Bootstrap.Tests.Nt51925CanonicalGoldenTests.Fw200CtrlRamReplaceMatchesOutsideTheFourDeclaredCrcWords",
                "NvtFwCombiner.Bootstrap.Tests.Nt51925CanonicalGoldenTests.Fw1xStandardMergeRejectsTheOwnerTpWithZeroChipCount",
                "NvtFwCombiner.Bootstrap.Tests.IcFiles.IcRuleGoldenExecutionTests.PrivateFooterCaseMatchesCompleteGoldenAsync",
            )
        )
        bootstrap = MODULE.CI_DOTNET_SHARDS["bootstrap"][0]
        with patch.object(
            MODULE, "MIRROR_GOLDEN_BOOTSTRAP_SKIPS", MIRROR_GOLDEN_BOOTSTRAP_SKIPS
        ):
            for configured in (None, "", " \t ", "configured"):
                with patch.dict(os.environ):
                    os.environ.pop("NFC_TESTDATA_ROOT", None)
                    if configured is not None:
                        os.environ["NFC_TESTDATA_ROOT"] = configured
                    for producer in ("windows", "non-windows"):
                        with self.subTest(configured=configured, producer=producer):
                            platform = (
                                Counter(
                                    MODULE.canonical_vstest_identity(identity)
                                    for identity in MODULE.WINDOWS_PROCESSOR_BOOTSTRAP_SKIPS
                                )
                                if producer == "non-windows" else Counter()
                            )
                            golden = Counter() if configured == "configured" else expected
                            self.assertEqual(
                                platform + golden,
                                MODULE.approved_platform_skip_identities(bootstrap, producer),
                            )
                            for project in MODULE.flatten_ci_dotnet_projects():
                                if project.name != bootstrap.name:
                                    self.assertEqual(
                                        Counter(),
                                        MODULE.approved_platform_skip_identities(project, producer),
                                        project.name,
                                    )

    def test_nt51925_golden_reconciliation_requires_exact_skips_or_mirror_passes(
        self,
    ) -> None:
        bootstrap = MODULE.CI_DOTNET_SHARDS["bootstrap"][0]
        with (
            tempfile.TemporaryDirectory() as temporary,
            patch.object(
                MODULE, "MIRROR_GOLDEN_BOOTSTRAP_SKIPS", MIRROR_GOLDEN_BOOTSTRAP_SKIPS
            ),
        ):
            discovery = Path(temporary) / "discovered-tests.txt"
            trx = Path(temporary) / "test-results.trx"
            for configured in (None, "", " \t ", "configured"):
                with patch.dict(os.environ):
                    os.environ.pop("NFC_TESTDATA_ROOT", None)
                    if configured is not None:
                        os.environ["NFC_TESTDATA_ROOT"] = configured
                    for producer in ("windows", "non-windows"):
                        with self.subTest(configured=configured, producer=producer):
                            platform = (
                                MODULE.WINDOWS_PROCESSOR_BOOTSTRAP_SKIPS
                                if producer == "non-windows" else ()
                            )
                            identities = (*platform, *MIRROR_GOLDEN_BOOTSTRAP_SKIPS)
                            golden_outcome = (
                                "Passed" if configured == "configured" else "NotExecuted"
                            )
                            outcomes = (
                                *("NotExecuted" for _ in platform),
                                *(golden_outcome for _ in MIRROR_GOLDEN_BOOTSTRAP_SKIPS),
                            )
                            self.write_vstest_discovery(discovery, identities)
                            self.write_ci_trx(
                                trx, total=len(identities),
                                skipped=outcomes.count("NotExecuted"),
                                identities=identities, outcomes=outcomes,
                            )
                            MODULE.require_discovered_test_results(
                                bootstrap, discovery, trx,
                                MODULE.parse_trx_counters(trx), producer,
                            )
                            # A mirror skip or an extra plain-producer skip must fail closed.
                            rejected = (
                                identities if configured == "configured"
                                else (
                                    *identities,
                                    "NvtFwCombiner.Bootstrap.Tests.Other.Unlisted",
                                )
                            )
                            self.write_vstest_discovery(discovery, rejected)
                            self.write_ci_trx(
                                trx, total=len(rejected), skipped=len(rejected),
                                identities=rejected,
                            )
                            with self.assertRaisesRegex(RuntimeError, "unapproved skipped"):
                                MODULE.require_discovered_test_results(
                                    bootstrap, discovery, trx,
                                    MODULE.parse_trx_counters(trx), producer,
                                )

    def test_nt51925_golden_ci_skips_project_onto_the_plain_bootstrap_shard(
        self,
    ) -> None:
        bootstrap = MODULE.CI_DOTNET_SHARDS["bootstrap"][0]
        complete = Counter((*self.ci_bootstrap_cases(), *MIRROR_GOLDEN_BOOTSTRAP_SKIPS))
        parts = MODULE.ci_bootstrap_partition(complete)
        with (
            patch.object(
                MODULE, "MIRROR_GOLDEN_BOOTSTRAP_SKIPS", MIRROR_GOLDEN_BOOTSTRAP_SKIPS
            ),
            patch.dict(os.environ),
        ):
            os.environ.pop("NFC_TESTDATA_ROOT", None)
            # Each skip projects onto the shard that owns its test type.
            owning_shard = {
                identity: (
                    "bootstrap-edgecounts03"
                    if ".IcFiles.IcRuleGoldenExecutionTests." in identity
                    else "bootstrap"
                )
                for identity in MIRROR_GOLDEN_BOOTSTRAP_SKIPS
            }
            for shard, selected in parts.items():
                with self.subTest(shard=shard):
                    self.assertEqual(
                        Counter(
                            identity
                            for identity in MIRROR_GOLDEN_BOOTSTRAP_SKIPS
                            if owning_shard[identity] == shard
                        ),
                        MODULE.ci_partition_approved_skips(bootstrap, complete, selected),
                    )
            for identity in MIRROR_GOLDEN_BOOTSTRAP_SKIPS:
                with (
                    self.subTest(missing=identity),
                    self.assertRaisesRegex(RuntimeError, "approved skipped tests are missing"),
                ):
                    MODULE.ci_partition_approved_skips(
                        bootstrap, complete - Counter((identity,)), parts[owning_shard[identity]]
                    )
            os.environ["NFC_TESTDATA_ROOT"] = "configured"
            for shard in set(owning_shard.values()):
                with self.subTest(configured=shard):
                    self.assertEqual(
                        Counter(),
                        MODULE.ci_partition_approved_skips(bootstrap, complete, parts[shard]),
                    )

    def test_compiled_inventory_admits_only_exact_producer_platform_skips(self) -> None:
        project = MODULE.CiDotnetProject(
            "tests/NvtFwCombiner.Infrastructure.Tests/NvtFwCombiner.Infrastructure.Tests.csproj"
        )
        identities = ("Probe.Tests.Pass", "Probe.Tests.Second", "Probe.Tests.Third")
        counters = {"total": 3, "passed": 3, "failed": 0, "skipped": 0}
        with tempfile.TemporaryDirectory() as temporary:
            discovery = Path(temporary) / "discovered-tests.txt"
            trx = Path(temporary) / "test-results.trx"
            self.write_vstest_discovery(discovery, identities)
            self.write_ci_trx(
                trx,
                total=3,
                skipped=0,
                identities=identities,
            )

            MODULE.require_discovered_test_results(
                project, discovery, trx, counters, "windows"
            )
            self.write_ci_trx(
                trx,
                total=3,
                skipped=1,
                identities=identities,
                outcomes=("Passed", "Passed", "NotExecuted"),
            )
            with self.assertRaisesRegex(RuntimeError, "unapproved skipped"):
                MODULE.require_discovered_test_results(
                    project,
                    discovery,
                    trx,
                    {"total": 3, "passed": 2, "failed": 0, "skipped": 1},
                    "windows",
                )

            bootstrap = MODULE.CiDotnetProject(
                "tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj"
            )
            bootstrap_identities = MODULE.WINDOWS_PROCESSOR_BOOTSTRAP_SKIPS
            self.write_vstest_discovery(discovery, bootstrap_identities)
            self.write_ci_trx(
                trx,
                total=len(bootstrap_identities),
                skipped=len(bootstrap_identities),
                identities=bootstrap_identities,
            )
            bootstrap_counters = {
                "total": len(bootstrap_identities),
                "passed": 0,
                "failed": 0,
                "skipped": len(bootstrap_identities),
            }
            MODULE.require_discovered_test_results(
                bootstrap,
                discovery,
                trx,
                bootstrap_counters,
                "non-windows",
            )
            with self.assertRaisesRegex(RuntimeError, "unapproved skipped"):
                MODULE.require_discovered_test_results(
                    bootstrap,
                    discovery,
                    trx,
                    bootstrap_counters,
                    "windows",
                )

    def test_compiled_inventory_rejects_unapproved_skip_and_identity_substitution(
        self,
    ) -> None:
        project = MODULE.CiDotnetProject("tests/Probe/Probe.Tests.csproj")
        with tempfile.TemporaryDirectory() as temporary:
            discovery = Path(temporary) / "discovered-tests.txt"
            trx = Path(temporary) / "test-results.trx"
            self.write_vstest_discovery(discovery, ("Probe.A", "Probe.B"))
            self.write_ci_trx(
                trx,
                total=2,
                skipped=1,
                identities=("Probe.A", "Probe.B"),
                outcomes=("Passed", "NotExecuted"),
            )
            counters = {"total": 2, "passed": 1, "failed": 0, "skipped": 1}
            with self.assertRaisesRegex(RuntimeError, "unapproved skipped"):
                MODULE.require_discovered_test_results(
                    project, discovery, trx, counters, "windows"
                )

            self.write_ci_trx(
                trx,
                total=2,
                skipped=0,
                identities=("Probe.A", "Probe.C"),
            )
            counters = {"total": 2, "passed": 2, "failed": 0, "skipped": 0}
            with self.assertRaisesRegex(RuntimeError, "identities changed"):
                MODULE.require_discovered_test_results(
                    project, discovery, trx, counters, "windows"
                )

    def test_ci_dotnet_build_command_prepares_the_immutable_snapshot(self) -> None:
        project = MODULE.CI_DOTNET_SHARDS["bootstrap"][0]
        assembly = Path(
            "tests/NvtFwCombiner.Bootstrap.Tests/bin/Release/net10.0/"
            "NvtFwCombiner.Bootstrap.Tests.dll"
        )
        adapter = Path(".packages/coverlet.collector/6.0.4/build/netstandard2.0")
        results = Path("artifacts/ci-dotnet-work/results")

        command = MODULE.ci_dotnet_build_command("dotnet", project)
        test_command = MODULE.local_dotnet_vstest_command(
            "dotnet",
            assembly,
            adapter,
            results,
        )

        self.assertEqual("build", command[1])
        self.assertEqual(str(MODULE.ROOT / project.relative_path), command[2])
        self.assertIn("--no-restore", command)
        self.assertNotIn("--filter", command)
        self.assertEqual(["dotnet", "vstest", str(assembly)], test_command[:3])
        self.assertIn(f"--TestAdapterPath:{adapter}", test_command)
        self.assertIn("--Collect:XPlat Code Coverage", test_command)
        self.assertIn(f"--ResultsDirectory:{results}", test_command)

    def test_ci_coverage_normalization_removes_the_windows_producer_root(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            repository_root = Path(temporary) / "repository"
            report_root = repository_root / "artifacts/coverage"
            report_root.mkdir(parents=True)
            source = repository_root / "src/Probe/Probe.cs"
            json_report = report_root / "coverage.json"
            json_report.write_text(
                json.dumps({"Probe.dll": {str(source): {"Probe": {}}}}),
                encoding="utf-8",
            )
            cobertura_report = report_root / "coverage.cobertura.xml"
            cobertura_report.write_text(
                "<coverage><sources><source>"
                + str(repository_root)
                + "</source></sources><packages><package><classes>"
                '<class name="Probe" filename="src\\Probe\\Probe.cs" />'
                "</classes></package></packages></coverage>",
                encoding="utf-8",
            )

            MODULE.normalize_ci_dotnet_coverage_reports(
                json_report,
                cobertura_report,
                repository_root,
            )

            normalized_json = json.loads(json_report.read_text(encoding="utf-8"))
            self.assertEqual(
                ["src/Probe/Probe.cs"],
                list(normalized_json["Probe.dll"]),
            )
            normalized_xml = MODULE.ET.parse(cobertura_report).getroot()
            self.assertEqual(".", normalized_xml.findtext("./sources/source"))
            self.assertEqual(
                "src/Probe/Probe.cs",
                normalized_xml.find(".//class").get("filename"),
            )
            normalized_bytes = (json_report.read_bytes(), cobertura_report.read_bytes())

            MODULE.normalize_ci_dotnet_coverage_reports(
                json_report,
                cobertura_report,
                repository_root,
            )

            self.assertEqual(
                normalized_bytes,
                (json_report.read_bytes(), cobertura_report.read_bytes()),
            )

    def test_ci_coverage_normalization_rejects_sources_outside_the_repository(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            repository_root = root / "repository"
            report_root = repository_root / "artifacts/coverage"
            report_root.mkdir(parents=True)
            json_report = report_root / "coverage.json"
            json_report.write_text(
                json.dumps(
                    {"Probe.dll": {str(root / "outside/Probe.cs"): {"Probe": {}}}}
                ),
                encoding="utf-8",
            )
            cobertura_report = report_root / "coverage.cobertura.xml"
            cobertura_report.write_text("<coverage />", encoding="utf-8")

            with self.assertRaisesRegex(
                RuntimeError, "outside the producer repository"
            ):
                MODULE.normalize_ci_dotnet_coverage_reports(
                    json_report,
                    cobertura_report,
                    repository_root,
                )

    def test_ci_coverage_normalization_rejects_json_source_aliases(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            repository_root = Path(temporary) / "repository"
            source = repository_root / "src/Probe/Probe.cs"
            json_report, cobertura_report = self.write_ci_coverage_pair(
                repository_root / "artifacts/coverage",
                {
                    "Probe.dll": {
                        str(source): {"Absolute": {}},
                        "src/Probe/Probe.cs": {"Relative": {}},
                    }
                },
            )

            with self.assertRaisesRegex(RuntimeError, "identity collides"):
                MODULE.normalize_ci_dotnet_coverage_reports(
                    json_report,
                    cobertura_report,
                    repository_root,
                )

    def test_ci_coverage_normalization_rejects_duplicate_json_keys(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            repository_root = Path(temporary) / "repository"
            json_report, cobertura_report = self.write_ci_coverage_pair(
                repository_root / "artifacts/coverage",
                {},
            )
            json_report.write_text(
                '{"Probe.dll": {}, "Probe.dll": {}}',
                encoding="utf-8",
            )

            with self.assertRaisesRegex(RuntimeError, "duplicate JSON key"):
                MODULE.normalize_ci_dotnet_coverage_reports(
                    json_report,
                    cobertura_report,
                    repository_root,
                )

    def test_ci_coverage_normalization_rejects_cobertura_root_outside_repository(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            repository_root = root / "repository"
            json_report, cobertura_report = self.write_ci_coverage_pair(
                repository_root / "artifacts/coverage",
                {},
                source_roots=(str(root / "outside"),),
                class_filenames=("Probe.cs",),
            )

            with self.assertRaisesRegex(RuntimeError, "not a unique"):
                MODULE.normalize_ci_dotnet_coverage_reports(
                    json_report,
                    cobertura_report,
                    repository_root,
                )

    def test_ci_coverage_normalization_accepts_deterministic_virtual_root(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            repository_root = Path(temporary) / "repository"
            json_report, cobertura_report = self.write_ci_coverage_pair(
                repository_root / "artifacts/coverage",
                {
                    "Probe.dll": {
                        "/_/src/Probe/Probe.cs": {"Probe": {}},
                    }
                },
                source_roots=("\\",),
                class_filenames=("/_/src/Probe/Probe.cs",),
            )

            MODULE.normalize_ci_dotnet_coverage_reports(
                json_report,
                cobertura_report,
                repository_root,
            )

            normalized_json = json.loads(json_report.read_text(encoding="utf-8"))
            self.assertEqual(
                ["src/Probe/Probe.cs"],
                list(normalized_json["Probe.dll"]),
            )
            self.assertEqual(
                "src/Probe/Probe.cs",
                MODULE.ET.parse(cobertura_report)
                .getroot()
                .find(".//class")
                .get("filename"),
            )

    def test_ci_coverage_normalization_rejects_ambiguous_cobertura_roots(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            repository_root = Path(temporary) / "repository"
            json_report, cobertura_report = self.write_ci_coverage_pair(
                repository_root / "artifacts/coverage",
                {},
                source_roots=(
                    str(repository_root / "src/First"),
                    str(repository_root / "src/Second"),
                ),
                class_filenames=("Probe.cs",),
            )

            with self.assertRaisesRegex(RuntimeError, "not a unique"):
                MODULE.normalize_ci_dotnet_coverage_reports(
                    json_report,
                    cobertura_report,
                    repository_root,
                )

    def test_ci_coverage_normalization_rejects_cobertura_source_aliases(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            repository_root = Path(temporary) / "repository"
            source = repository_root / "src/Probe/Probe.cs"
            json_report, cobertura_report = self.write_ci_coverage_pair(
                repository_root / "artifacts/coverage",
                {},
                source_roots=(str(repository_root),),
                class_filenames=(str(source), "src/Probe/Probe.cs"),
            )

            with self.assertRaisesRegex(RuntimeError, "identity collides"):
                MODULE.normalize_ci_dotnet_coverage_reports(
                    json_report,
                    cobertura_report,
                    repository_root,
                )

    def test_ci_coverage_normalization_rejects_missing_cobertura_filename(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            repository_root = Path(temporary) / "repository"
            json_report, cobertura_report = self.write_ci_coverage_pair(
                repository_root / "artifacts/coverage",
                {},
                class_filenames=(None,),
            )

            with self.assertRaisesRegex(RuntimeError, "missing its source filename"):
                MODULE.normalize_ci_dotnet_coverage_reports(
                    json_report,
                    cobertura_report,
                    repository_root,
                )

    def test_ci_coverage_normalization_rejects_multiple_source_containers(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            repository_root = Path(temporary) / "repository"
            json_report, cobertura_report = self.write_ci_coverage_pair(
                repository_root / "artifacts/coverage",
                {},
                source_roots=(str(repository_root),),
                class_filenames=("src/Probe/Probe.cs",),
            )
            coverage = MODULE.ET.parse(cobertura_report)
            extra_sources = MODULE.ET.SubElement(coverage.getroot(), "sources")
            MODULE.ET.SubElement(extra_sources, "source").text = str(
                repository_root / "second-runner-root"
            )
            coverage.write(cobertura_report, encoding="utf-8", xml_declaration=True)

            with self.assertRaisesRegex(
                RuntimeError, "multiple source-root containers"
            ):
                MODULE.normalize_ci_dotnet_coverage_reports(
                    json_report,
                    cobertura_report,
                    repository_root,
                )

    def test_ci_project_evidence_hashes_normalized_coverage_bytes(self) -> None:
        project = MODULE.CiDotnetProject("tests/Probe/Probe.csproj")
        with tempfile.TemporaryDirectory() as temporary:
            repository_root = Path(temporary) / "repository"
            results = repository_root / "artifacts/ci-dotnet-work/results"
            discovery = results / "discovered-tests.txt"
            self.write_vstest_discovery(discovery, 1)
            self.write_ci_trx(results / "test-results.trx", total=1, skipped=0)
            source = repository_root / "src/Probe/Probe.cs"
            self.write_ci_coverage_pair(
                results / "collector",
                {"Probe.dll": {str(source): {"Probe": {}}}},
                source_roots=(str(repository_root),),
                class_filenames=("src/Probe/Probe.cs",),
            )

            with patch.object(MODULE, "ROOT", repository_root):
                row, paths = MODULE.collect_ci_project_evidence(
                    project,
                    results,
                    repository_root,
                    discovery,
                    "a" * 64,
                    "windows",
                )
            hashes = MODULE.ci_file_hashes(paths, repository_root)
            json_path = repository_root / str(row["coverageJson"])
            cobertura_path = repository_root / str(row["coverageCobertura"])

            self.assertNotIn(
                str(repository_root), json_path.read_text(encoding="utf-8")
            )
            self.assertNotIn(
                str(repository_root),
                cobertura_path.read_text(encoding="utf-8"),
            )
            self.assertEqual(MODULE.sha256_file(json_path), hashes[row["coverageJson"]])
            self.assertEqual(
                MODULE.sha256_file(cobertura_path),
                hashes[row["coverageCobertura"]],
            )

    def test_ci_project_evidence_collapses_only_identical_trx_attachment_copies(
        self,
    ) -> None:
        project = MODULE.CiDotnetProject("tests/Probe/Probe.csproj")
        with tempfile.TemporaryDirectory() as temporary:
            evidence_root = Path(temporary)
            results = evidence_root / "results"
            discovery = results / "discovered-tests.txt"
            self.write_vstest_discovery(discovery, 1)
            self.write_ci_trx(results / "test-results.trx", total=1, skipped=0)
            for relative in ("collector", "trx/In/machine"):
                parent = results / relative
                parent.mkdir(parents=True)
                (parent / "coverage.json").write_text("{}\n", encoding="utf-8")
                (parent / "coverage.cobertura.xml").write_text(
                    "<coverage />\n", encoding="utf-8"
                )

            row, paths = MODULE.collect_ci_project_evidence(
                project,
                results,
                evidence_root,
                discovery,
                "a" * 64,
                "windows",
            )

            self.assertEqual(4, len(paths))
            self.assertEqual(1, len(tuple(results.rglob("coverage.json"))))
            self.assertEqual(1, len(tuple(results.rglob("coverage.cobertura.xml"))))
            self.assertIn("collector/coverage.json", row["coverageJson"])

            duplicate = results / "trx/In/machine/coverage.json"
            duplicate.write_text('{"different": true}\n', encoding="utf-8")
            (duplicate.parent / "coverage.cobertura.xml").write_text(
                "<coverage />\n", encoding="utf-8"
            )
            with self.assertRaisesRegex(RuntimeError, "divergent coverage"):
                MODULE.collect_ci_project_evidence(
                    project,
                    results,
                    evidence_root,
                    discovery,
                    "a" * 64,
                    "windows",
                )

    def test_ci_project_evidence_rejects_reparse_points_before_reading(self) -> None:
        project = MODULE.CiDotnetProject("tests/Probe/Probe.csproj")
        with tempfile.TemporaryDirectory() as temporary:
            evidence_root = Path(temporary)
            results = evidence_root / "results"
            discovery = results / "discovered-tests.txt"
            self.write_vstest_discovery(discovery, 1)
            coverage = results / "collector/coverage.json"
            coverage.parent.mkdir(parents=True)
            coverage.write_text("{}\n", encoding="utf-8")

            with (
                patch.object(
                    MODULE,
                    "is_reparse_point",
                    side_effect=lambda path: path.name == "coverage.json",
                ),
                self.assertRaisesRegex(RuntimeError, "reparse-point"),
            ):
                MODULE.collect_ci_project_evidence(
                    project,
                    results,
                    evidence_root,
                    discovery,
                    "a" * 64,
                    "windows",
                )

    def test_ci_artifact_publication_copies_only_declared_regular_files(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            source = root / "work"
            upload = root / "upload"
            declared = source / "build/build.log"
            declared.parent.mkdir(parents=True)
            declared.write_text("build passed\n", encoding="utf-8")
            manifest = source / "build/manifest.json"
            manifest.write_text("{}\n", encoding="utf-8")
            (source / "private.bin").write_bytes(b"not upload evidence")
            hashes = {
                "build/build.log": hashlib.sha256(declared.read_bytes()).hexdigest()
            }

            with patch.object(MODULE, "ROOT", root):
                MODULE.publish_ci_dotnet_artifact(
                    source,
                    upload,
                    "build/manifest.json",
                    hashes,
                )

            self.assertEqual(
                {"build/build.log", "build/manifest.json"},
                {
                    path.relative_to(upload).as_posix()
                    for path in upload.rglob("*")
                    if path.is_file()
                },
            )
            self.assertFalse((upload / "private.bin").exists())

    def test_ci_dotnet_modes_are_explicit_and_mutually_exclusive(self) -> None:
        build = MODULE.parse_args(["--ci-dotnet-build"])
        shard = MODULE.parse_args(["--ci-dotnet-test-shard", "core"])
        finalize = MODULE.parse_args(
            ["--ci-dotnet-finalize", "artifacts/ci-dotnet-downloads"]
        )

        self.assertTrue(build.ci_dotnet_build)
        self.assertEqual("core", shard.ci_dotnet_test_shard)
        self.assertEqual(
            Path("artifacts/ci-dotnet-downloads"),
            finalize.ci_dotnet_finalize,
        )
        with self.assertRaisesRegex(SystemExit, "CI modes cannot be combined"):
            MODULE.execute_verification(
                MODULE.parse_args(["--ci-dotnet-build", "--ci-dotnet-test-shard", "ui-part1"])
            )

    def test_ci_dotnet_finalizer_fails_closed_when_evidence_is_missing(self) -> None:
        with (
            tempfile.TemporaryDirectory() as temporary,
            patch.dict(
                os.environ, self.ci_finalizer_environment("7" * 40), clear=False
            ),
        ):
            with self.assertRaisesRegex(RuntimeError, r"missing.*\.NET CI evidence"):
                MODULE.finalize_ci_dotnet_evidence(Path(temporary))

    def test_ci_dotnet_finalizer_rejects_manifest_reparse_before_reading(self) -> None:
        source_sha = "7" * 40
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            # A short download root keeps the shard report paths below the Windows limit.
            download_root = root / "d"
            self.stage_complete_ci_dotnet_evidence(download_root, source_sha)
            load_manifest = MagicMock()
            build_artifact = MODULE.ci_dotnet_evidence_artifact_name("build", 1)

            with (
                patch.dict(
                    os.environ,
                    self.ci_finalizer_environment(source_sha),
                    clear=False,
                ),
                patch.object(
                    MODULE,
                    "is_reparse_point",
                    side_effect=lambda path: (
                        path.name == "manifest.json" and build_artifact in path.parts
                    ),
                ),
                patch.object(MODULE, "load_ci_manifest", load_manifest),
                self.assertRaisesRegex(RuntimeError, "reparse-point"),
            ):
                MODULE.finalize_ci_dotnet_evidence(download_root)

            load_manifest.assert_not_called()

    def test_ci_dotnet_finalizer_validates_exact_evidence_before_coverage(self) -> None:
        source_sha = "1" * 40
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            download_root = root / "d"
            self.stage_complete_ci_dotnet_evidence(
                download_root, source_sha, golden_total=5
            )
            events: list[str] = []
            output = io.StringIO()
            with (
                contextlib.redirect_stdout(output),
                patch.dict(
                    os.environ,
                    self.ci_finalizer_environment(source_sha),
                    clear=False,
                ),
                patch.object(MODULE, "ROOT", root),
                patch.object(MODULE, "COVERAGE_ROOT", root / "coverage"),
                patch.object(MODULE, "repository_sdk_version", return_value="10.0.301"),
                patch.object(
                    MODULE,
                    "verify_coverage",
                    side_effect=lambda *_args: events.append("coverage"),
                ) as verify_coverage,
            ):
                MODULE.finalize_ci_dotnet_evidence(download_root)

            coverage_root = root / "coverage/dotnet"
            self.assertEqual(22, len(tuple(coverage_root.rglob("coverage.json"))))
            self.assertEqual(
                22, len(tuple(coverage_root.rglob("coverage.cobertura.xml")))
            )
            verify_coverage.assert_called_once_with("dotnet", coverage_root)
            self.assertEqual(["coverage"], events)
            self.assertEqual(
                ".NET CI evidence: 8 projects, 50 active tests, 0 excluded skips, "
                "50 discovered, GoldenRegression 5/5.\n",
                output.getvalue(),
            )

    def test_ci_dotnet_finalizer_rejects_hash_extra_and_job_result_drift(self) -> None:
        source_sha = "2" * 40
        mutations = ("hash", "extra", "job")
        for mutation in mutations:
            with (
                self.subTest(mutation=mutation),
                tempfile.TemporaryDirectory() as temporary,
            ):
                root = Path(temporary)
                download_root = root / "d"
                self.stage_complete_ci_dotnet_evidence(download_root, source_sha)
                build_root = self.ci_artifact_root(download_root, "build")
                build_result = "success"
                if mutation == "hash":
                    (build_root / "build/build.log").write_text(
                        "mutated\n", encoding="utf-8"
                    )
                elif mutation == "extra":
                    (build_root / "unexpected.txt").write_text(
                        "unexpected\n", encoding="utf-8"
                    )
                else:
                    build_result = "failure"
                with (
                    patch.dict(
                        os.environ,
                        self.ci_finalizer_environment(
                            source_sha, build_result=build_result
                        ),
                        clear=False,
                    ),
                    patch.object(MODULE, "ROOT", root),
                    patch.object(MODULE, "COVERAGE_ROOT", root / "coverage"),
                    patch.object(
                        MODULE, "repository_sdk_version", return_value="10.0.301"
                    ),
                    patch.object(MODULE, "verify_coverage") as verify_coverage,
                    patch.object(MODULE, "run") as run_command,
                    self.assertRaises(RuntimeError),
                ):
                    MODULE.finalize_ci_dotnet_evidence(download_root)
                verify_coverage.assert_not_called()
                run_command.assert_not_called()

    def test_ci_bootstrap_aggregate_rejects_missing_empty_skipped_and_misassigned_parts(self) -> None:
        source_sha = "2" * 40
        shard = "bootstrap-group01"
        for mutation in ("missing", "empty", "skipped", "overlap", "new-class", "job-skipped"):
            with self.subTest(mutation=mutation), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                downloads = root / "downloads"
                self.stage_complete_ci_dotnet_evidence(downloads, source_sha)
                artifact = self.ci_artifact_root(downloads, shard)
                manifest_path = artifact / f"shards/{shard}/manifest.json"
                manifest = MODULE.load_ci_manifest(manifest_path)
                row = manifest["projects"][0]
                discovery = artifact / row["discovery"]
                trx = artifact / row["trx"]
                if mutation == "missing":
                    manifest["success"] = False
                elif mutation == "empty":
                    discovery.write_text("No test matches\n", encoding="utf-8")
                elif mutation == "skipped":
                    identities = tuple(MODULE.parse_vstest_discovery(discovery).elements())
                    self.write_ci_trx(trx, total=1, skipped=1, identities=identities)
                    row.update(passed=0, skipped=1)
                elif mutation == "overlap":
                    self.write_vstest_discovery(discovery, self.ci_bootstrap_cases())
                elif mutation == "new-class":
                    complete = discovery.parent / "unfiltered-tests.txt"
                    cases = (*self.ci_bootstrap_cases(), MODULE.CI_BOOTSTRAP_COMPARISON + "+Group09.NewCase")
                    self.write_vstest_discovery(complete, cases)
                    (discovery.parent / "unfiltered-fqn.txt").write_text("\n".join(cases), encoding="utf-8")
                manifest["files"] = MODULE.ci_file_hashes(
                    tuple(artifact / path for path in manifest["files"]), artifact,
                )
                self.write_ci_manifest(manifest_path, manifest)
                environment = self.ci_finalizer_environment(source_sha)
                if mutation == "job-skipped":
                    environment["NFC_CI_DOTNET_TEST_RESULT"] = "skipped"
                with (
                    patch.dict(os.environ, environment),
                    patch.object(MODULE, "ROOT", root),
                    patch.object(MODULE, "COVERAGE_ROOT", root / "coverage"),
                    patch.object(MODULE, "repository_sdk_version", return_value="10.0.301"),
                    patch.object(MODULE, "verify_coverage") as coverage,
                    self.assertRaises(RuntimeError),
                ):
                    MODULE.finalize_ci_dotnet_evidence(downloads)
                coverage.assert_not_called()

    def test_ci_dotnet_finalizer_rejects_cross_artifact_and_report_reuse(self) -> None:
        source_sha = "5" * 40
        mutations = ("cross-artifact", "reuse", "cross-parent")
        for mutation in mutations:
            with (
                self.subTest(mutation=mutation),
                tempfile.TemporaryDirectory() as temporary,
            ):
                root = Path(temporary)
                download_root = root / "d"
                self.stage_complete_ci_dotnet_evidence(download_root, source_sha)
                core_manifest_path = (
                    self.ci_artifact_root(download_root, "core")
                    / "shards/core/manifest.json"
                )
                if mutation == "cross-artifact":
                    collision = (
                        self.ci_artifact_root(download_root, "ui-part1") / "build/build.log"
                    )
                    collision.parent.mkdir(parents=True)
                    collision.write_text("collision\n", encoding="utf-8")
                else:
                    core_manifest = json.loads(
                        core_manifest_path.read_text(encoding="utf-8")
                    )
                    first, second = core_manifest["projects"][:2]
                    if mutation == "reuse":
                        second["coverageJson"] = first["coverageJson"]
                        second["coverageCobertura"] = first["coverageCobertura"]
                    else:
                        first["coverageCobertura"] = second["coverageCobertura"]
                    self.write_ci_manifest(core_manifest_path, core_manifest)
                with (
                    patch.dict(
                        os.environ,
                        self.ci_finalizer_environment(source_sha),
                        clear=False,
                    ),
                    patch.object(MODULE, "ROOT", root),
                    patch.object(
                        MODULE, "repository_sdk_version", return_value="10.0.301"
                    ),
                    patch.object(MODULE, "verify_coverage") as verify_coverage,
                    patch.object(MODULE, "run") as run_command,
                    self.assertRaises(RuntimeError),
                ):
                    MODULE.finalize_ci_dotnet_evidence(download_root)
                verify_coverage.assert_not_called()
                run_command.assert_not_called()

    def test_ci_dotnet_finalizer_rejects_discovery_schema_platform_and_assembly_drift(
        self,
    ) -> None:
        source_sha = "8" * 40
        mutations = (
            "missing-discovery",
            "tampered-discovery",
            "wrong-discovery-path",
            "legacy-schema",
            "wrong-producer",
            "invalid-assembly-sha",
        )
        for mutation in mutations:
            with (
                self.subTest(mutation=mutation),
                tempfile.TemporaryDirectory() as temporary,
            ):
                root = Path(temporary)
                download_root = root / "d"
                self.stage_complete_ci_dotnet_evidence(download_root, source_sha)
                artifact_root = self.ci_artifact_root(download_root, "core")
                manifest_path = artifact_root / "shards/core/manifest.json"
                manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
                first = manifest["projects"][0]
                discovery = artifact_root / first["discovery"]
                if mutation == "missing-discovery":
                    discovery.unlink()
                elif mutation == "tampered-discovery":
                    discovery.write_text("tampered\n", encoding="utf-8")
                elif mutation == "wrong-discovery-path":
                    first["discovery"] = manifest["projects"][1]["discovery"]
                    self.write_ci_manifest(manifest_path, manifest)
                elif mutation == "legacy-schema":
                    manifest["schemaVersion"] = 1
                    self.write_ci_manifest(manifest_path, manifest)
                elif mutation == "wrong-producer":
                    manifest["producerPlatform"] = "non-windows"
                    self.write_ci_manifest(manifest_path, manifest)
                else:
                    first["testAssemblySha256"] = "0" * 63
                    self.write_ci_manifest(manifest_path, manifest)
                with (
                    patch.dict(
                        os.environ,
                        self.ci_finalizer_environment(source_sha),
                        clear=False,
                    ),
                    patch.object(MODULE, "ROOT", root),
                    patch.object(MODULE, "COVERAGE_ROOT", root / "coverage"),
                    patch.object(
                        MODULE, "repository_sdk_version", return_value="10.0.301"
                    ),
                    patch.object(MODULE, "verify_coverage") as verify_coverage,
                    self.assertRaises(RuntimeError),
                ):
                    MODULE.finalize_ci_dotnet_evidence(download_root)
                verify_coverage.assert_not_called()

    def test_ci_dotnet_finalizer_reaches_coverage_after_closed_evidence_validation(
        self,
    ) -> None:
        source_sha = "6" * 40
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            download_root = root / "d"
            self.stage_complete_ci_dotnet_evidence(download_root, source_sha)
            events: list[str] = []

            def fail_coverage(*_args: object) -> None:
                events.append("coverage")
                raise RuntimeError("coverage probe")

            with (
                patch.dict(
                    os.environ,
                    self.ci_finalizer_environment(source_sha),
                    clear=False,
                ),
                patch.object(MODULE, "ROOT", root),
                patch.object(MODULE, "COVERAGE_ROOT", root / "coverage"),
                patch.object(MODULE, "repository_sdk_version", return_value="10.0.301"),
                patch.object(MODULE, "verify_coverage", side_effect=fail_coverage),
                self.assertRaisesRegex(RuntimeError, "coverage probe"),
            ):
                MODULE.finalize_ci_dotnet_evidence(download_root)

            self.assertEqual(["coverage"], events)

    def test_ci_dotnet_finalizer_names_newest_failed_evidence_beside_successful_jobs(
        self,
    ) -> None:
        source_sha = "c" * 40
        for producer in ("build", "core"):
            with (
                self.subTest(producer=producer),
                tempfile.TemporaryDirectory() as temporary,
            ):
                root = Path(temporary)
                download_root = root / "d"
                self.stage_complete_ci_dotnet_evidence(download_root, source_sha)
                manifest_path = self.ci_artifact_root(download_root, producer) / (
                    "build/manifest.json"
                    if producer == "build"
                    else "shards/core/manifest.json"
                )
                manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
                manifest["success"] = False
                self.write_ci_manifest(manifest_path, manifest)
                with (
                    # Attempt 2 re-ran the producer, but only attempt 1 was downloaded.
                    patch.dict(
                        os.environ,
                        self.ci_finalizer_environment(source_sha, attempt=2),
                        clear=False,
                    ),
                    patch.object(MODULE, "ROOT", root),
                    patch.object(MODULE, "COVERAGE_ROOT", root / "coverage"),
                    patch.object(
                        MODULE, "repository_sdk_version", return_value="10.0.301"
                    ),
                    patch.object(MODULE, "verify_coverage") as verify_coverage,
                    self.assertRaisesRegex(
                        RuntimeError,
                        rf"^{producer} .NET CI evidence of run attempt 1, the newest "
                        r"downloaded, reports a failed producer although its producer "
                        r"job succeeded; .* start a new workflow run$",
                    ),
                ):
                    MODULE.finalize_ci_dotnet_evidence(download_root)
                verify_coverage.assert_not_called()

    def test_ci_dotnet_finalizer_verifies_each_producers_newest_attempt(self) -> None:
        # "Re-run failed jobs": core re-ran in attempt 3; the other producers carry over.
        source_sha = "d" * 40
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            download_root = root / "d"
            self.stage_complete_ci_dotnet_evidence(download_root, source_sha)
            failed_path = (
                self.ci_artifact_root(download_root, "core")
                / "shards/core/manifest.json"
            )
            failed = json.loads(failed_path.read_text(encoding="utf-8"))
            failed["success"] = False
            failed["projects"] = []
            self.write_ci_manifest(failed_path, failed)
            self.stage_complete_ci_dotnet_evidence(
                download_root, source_sha, attempt=3, owners=("core",)
            )
            output = io.StringIO()
            with (
                contextlib.redirect_stdout(output),
                patch.dict(
                    os.environ,
                    self.ci_finalizer_environment(source_sha, attempt=3),
                    clear=False,
                ),
                patch.object(MODULE, "ROOT", root),
                patch.object(MODULE, "COVERAGE_ROOT", root / "coverage"),
                patch.object(MODULE, "repository_sdk_version", return_value="10.0.301"),
                patch.object(MODULE, "verify_coverage") as verify_coverage,
            ):
                MODULE.finalize_ci_dotnet_evidence(download_root)

            verify_coverage.assert_called_once_with("dotnet", root / "coverage/dotnet")
            self.assertIn(".NET CI evidence: 8 projects,", output.getvalue())

    def test_ci_dotnet_finalizer_rejects_unverifiable_attempt_provenance(self) -> None:
        source_sha = "e" * 40
        run_id = self.CI_RUN_ID
        cases = {
            "download-failed": ".NET CI evidence download did not succeed: failure",
            "no-run-attempt": "GITHUB_RUN_ID and GITHUB_RUN_ATTEMPT must name",
            "unsuffixed-name": "unknown .NET CI evidence artifact: dotnet-test-core-evidence",
            "unknown-producer": (
                "unknown .NET CI evidence artifact: dotnet-test-extra-evidence-attempt-1"
            ),
            "zero-padded": (
                "unknown .NET CI evidence artifact: dotnet-build-evidence-attempt-01"
            ),
            "future-attempt": (
                ".NET CI evidence artifact is newer than run attempt 2: "
                "dotnet-test-ui-part1-evidence-attempt-3"
            ),
            "missing-producer": (
                "missing .NET CI evidence producer artifacts: "
                "dotnet-test-bootstrap-evidence"
            ),
            "manifest-attempt": (
                f"core .NET CI evidence provenance does not match run {run_id} attempt 2"
            ),
            "manifest-run": (
                f"build .NET CI evidence provenance does not match run {run_id} attempt 1"
            ),
            "boolean-attempt": (
                f"build .NET CI evidence provenance does not match run {run_id} attempt 1"
            ),
        }
        for case, message in cases.items():
            with (
                self.subTest(case=case),
                tempfile.TemporaryDirectory() as temporary,
            ):
                root = Path(temporary)
                download_root = root / "d"
                self.stage_complete_ci_dotnet_evidence(download_root, source_sha)
                self.stage_complete_ci_dotnet_evidence(
                    download_root, source_sha, attempt=2, owners=("core",)
                )
                environment = self.ci_finalizer_environment(source_sha, attempt=2)
                build_manifest_path = (
                    self.ci_artifact_root(download_root, "build") / "build/manifest.json"
                )
                if case == "download-failed":
                    environment["NFC_CI_DOTNET_DOWNLOAD_OUTCOME"] = "failure"
                elif case == "no-run-attempt":
                    environment["GITHUB_RUN_ATTEMPT"] = ""
                elif case in {
                    "unsuffixed-name",
                    "unknown-producer",
                    "zero-padded",
                    "future-attempt",
                }:
                    name = message.rsplit(": ", 1)[1]
                    (download_root / name).mkdir()
                elif case == "missing-producer":
                    shutil.rmtree(self.ci_artifact_root(download_root, "bootstrap"))
                elif case == "manifest-attempt":
                    core_manifest_path = (
                        self.ci_artifact_root(download_root, "core", 2)
                        / "shards/core/manifest.json"
                    )
                    core_manifest = json.loads(
                        core_manifest_path.read_text(encoding="utf-8")
                    )
                    core_manifest["runAttempt"] = 1
                    self.write_ci_manifest(core_manifest_path, core_manifest)
                else:
                    build_manifest = json.loads(
                        build_manifest_path.read_text(encoding="utf-8")
                    )
                    if case == "manifest-run":
                        build_manifest["runId"] = "1"
                    else:
                        build_manifest["runAttempt"] = True
                    self.write_ci_manifest(build_manifest_path, build_manifest)
                with (
                    patch.dict(os.environ, environment, clear=False),
                    patch.object(MODULE, "ROOT", root),
                    patch.object(MODULE, "COVERAGE_ROOT", root / "coverage"),
                    patch.object(
                        MODULE, "repository_sdk_version", return_value="10.0.301"
                    ),
                    patch.object(MODULE, "verify_coverage") as verify_coverage,
                    self.assertRaisesRegex(RuntimeError, f"^{re.escape(message)}"),
                ):
                    MODULE.finalize_ci_dotnet_evidence(download_root)
                verify_coverage.assert_not_called()

    def test_ci_dotnet_shard_uploads_normalized_failed_evidence_and_names_failed_tests(
        self,
    ) -> None:
        project = MODULE.CiDotnetProject("tests/First/First.csproj")
        failed_identity = "Probe.Tests.Broken(value: 1)"
        sentinel = "NFC-TRX-MESSAGE-SENTINEL"

        def fake_run(command: list[str], **kwargs: object) -> None:
            if "--ListTests" in command:
                self.write_vstest_discovery(
                    Path(str(kwargs["log_path"])),
                    ("Probe.Tests.Passing", "Probe.Tests.Broken"),
                )
            elif "--Collect:XPlat Code Coverage" in command:
                results = Path(
                    next(
                        argument.split(":", 1)[1]
                        for argument in command
                        if argument.startswith("--ResultsDirectory:")
                    )
                )
                # A runner-absolute source path inside the producer repository.
                source = str(MODULE.ROOT / "src/Probe/Probe.cs")
                self.write_ci_trx(
                    results / "test-results.trx",
                    total=2,
                    skipped=0,
                    identities=("Probe.Tests.Passing", failed_identity),
                    outcomes=("Passed", "Failed"),
                    error_messages={failed_identity: f"{sentinel} at {source}:line 7"},
                )
                self.write_ci_coverage_pair(
                    results / "attempt",
                    {"Probe.dll": {source: {}}},
                    class_filenames=(source,),
                )
                (results / "attempt/sequence.dmp").write_bytes(b"not evidence")
                (results / "attempt/Sequence_af6bc426faab481fa504c42e3d52afd2.xml").write_text(
                    "<TestSequence />", encoding="utf-8"
                )
                (results / "testhost.log").write_text("not evidence\n", encoding="utf-8")
                raise subprocess.CalledProcessError(1, command)

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            evidence_root = root / "artifacts/ci-dotnet-work"
            upload_root = root / "artifacts/ci-dotnet-upload"
            summary_path = root / "step-summary.md"
            output = root / "output"
            output.mkdir()
            (output / f"{project.name}.dll").write_bytes(b"test assembly")
            console = io.StringIO()
            with (
                contextlib.redirect_stdout(console),
                patch.dict(
                    os.environ,
                    {
                        **self.ci_run_environment("d" * 40, attempt=2),
                        "GITHUB_STEP_SUMMARY": str(summary_path),
                    },
                    clear=False,
                ),
                patch.object(MODULE, "ROOT", root),
                patch.object(MODULE, "SOLUTION", root / "NvtFwCombiner.slnx"),
                patch.object(MODULE, "CI_DOTNET_EVIDENCE_ROOT", evidence_root),
                patch.object(MODULE, "CI_DOTNET_UPLOAD_ROOT", upload_root),
                patch.dict(MODULE.CI_DOTNET_SHARDS, {"probe": (project,)}),
                patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
                patch.object(
                    MODULE,
                    "resolve_coverlet_adapter_path",
                    return_value=root / "adapter",
                ),
                patch.object(MODULE, "repository_sdk_version", return_value="10.0.301"),
                patch.object(MODULE, "require_logged_sdk_version"),
                patch.object(MODULE, "run", side_effect=fake_run),
                patch.object(
                    MODULE, "run_locked_solution_restore"
                ),
                patch.object(
                    MODULE,
                    "find_project_release_output",
                    return_value=(output, Path("bin/Release/net10.0")),
                ),
                patch.object(MODULE, "cleanup_dotnet_batch"),
                self.assertRaisesRegex(RuntimeError, "First: CI hang/crash"),
            ):
                MODULE.verify_ci_dotnet_test_shard("probe")

            project_root = "shards/probe/results/First/attempt-1"
            expected_evidence = {
                f"{project_root}/discovered-tests.txt",
                f"{project_root}/test-results.trx",
                f"{project_root}/attempt/coverage.json",
                f"{project_root}/attempt/coverage.cobertura.xml",
                f"{project_root}/attempt.log",
                f"{project_root}/attempt/Sequence_af6bc426faab481fa504c42e3d52afd2.xml",
            }
            uploaded = {
                path.relative_to(upload_root).as_posix()
                for path in upload_root.rglob("*")
                if path.is_file()
            }
            self.assertEqual(
                {"shards/probe/manifest.json", *expected_evidence}, uploaded
            )
            manifest = json.loads(
                (upload_root / "shards/probe/manifest.json").read_text(encoding="utf-8")
            )
            self.assertIs(False, manifest["success"])
            self.assertEqual([], manifest["projects"])
            self.assertEqual(expected_evidence, set(manifest["files"]))
            self.assertEqual(
                (self.CI_RUN_ID, 2), (manifest["runId"], manifest["runAttempt"])
            )
            # A re-run keeps the failure text in the uploaded TRX.
            uploaded_trx = (upload_root / project_root / "test-results.trx").read_bytes()
            self.assertEqual(
                (evidence_root / project_root / "test-results.trx").read_bytes(),
                uploaded_trx,
            )
            self.assertIn(sentinel.encode("utf-8"), uploaded_trx)
            # Coverage is uploaded only after the passing-evidence path normalization.
            self.assertEqual(
                {"Probe.dll": {"src/Probe/Probe.cs": {}}},
                json.loads(
                    (upload_root / project_root / "attempt/coverage.json").read_text(
                        encoding="utf-8"
                    )
                ),
            )
            cobertura = MODULE.ET.parse(
                upload_root / project_root / "attempt/coverage.cobertura.xml"
            ).getroot()
            self.assertEqual(
                ["src/Probe/Probe.cs"],
                [node.get("filename") for node in cobertura.iter("class")],
            )
            self.assertEqual(["."], [node.text for node in cobertura.iter("source")])
            self.assertIn(
                "  First: 1 failed test(s) in TRX\n"
                "    - Probe.Tests.Broken\n",
                console.getvalue(),
            )
            summary = summary_path.read_text(encoding="utf-8")
            self.assertIn("### .NET CI shard `probe` failures", summary)
            self.assertIn("```text\nProbe.Tests.Broken\n```", summary)
            for report in (console.getvalue(), summary):
                # Decision 243 projects bounded failed ErrorInfo into log/summary.
                self.assertIn(sentinel, report)
                self.assertIn("(attempt-1)", report)
                self.assertIn("(no stack trace in TRX)", report)

    def test_ci_dotnet_shard_keeps_its_failure_when_failed_evidence_has_a_reparse_point(
        self,
    ) -> None:
        project = MODULE.CiDotnetProject("tests/First/First.csproj")

        def fake_run(command: list[str], **kwargs: object) -> None:
            if "--ListTests" in command:
                self.write_vstest_discovery(
                    Path(str(kwargs["log_path"])), ("Probe.Tests.Broken",)
                )
            elif "--Collect:XPlat Code Coverage" in command:
                results = Path(
                    next(
                        argument.split(":", 1)[1]
                        for argument in command
                        if argument.startswith("--ResultsDirectory:")
                    )
                )
                self.write_ci_trx(
                    results / "test-results.trx",
                    total=1,
                    skipped=0,
                    identities=("Probe.Tests.Broken",),
                    outcomes=("Failed",),
                )
                (results / "linked-attachment.xml").write_text("link\n", encoding="utf-8")
                raise subprocess.CalledProcessError(1, command)

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary) / "NFC-RUNNER-ROOT-SENTINEL"
            upload_root = root / "artifacts/ci-dotnet-upload"
            summary_path = Path(temporary) / "step-summary.md"
            output = root / "output"
            output.mkdir(parents=True)
            (output / f"{project.name}.dll").write_bytes(b"test assembly")
            console = io.StringIO()
            with (
                contextlib.redirect_stdout(console),
                patch.dict(
                    os.environ,
                    {
                        **self.ci_run_environment("f" * 40),
                        "GITHUB_STEP_SUMMARY": str(summary_path),
                    },
                    clear=False,
                ),
                patch.object(MODULE, "ROOT", root),
                patch.object(MODULE, "SOLUTION", root / "NvtFwCombiner.slnx"),
                patch.object(
                    MODULE, "CI_DOTNET_EVIDENCE_ROOT", root / "artifacts/ci-dotnet-work"
                ),
                patch.object(MODULE, "CI_DOTNET_UPLOAD_ROOT", upload_root),
                patch.dict(MODULE.CI_DOTNET_SHARDS, {"probe": (project,)}),
                patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
                patch.object(
                    MODULE,
                    "resolve_coverlet_adapter_path",
                    return_value=root / "adapter",
                ),
                patch.object(MODULE, "repository_sdk_version", return_value="10.0.301"),
                patch.object(MODULE, "require_logged_sdk_version"),
                patch.object(MODULE, "run", side_effect=fake_run),
                patch.object(
                    MODULE, "run_locked_solution_restore"
                ),
                patch.object(
                    MODULE,
                    "find_project_release_output",
                    return_value=(output, Path("bin/Release/net10.0")),
                ),
                patch.object(MODULE, "cleanup_dotnet_batch"),
                patch.object(
                    MODULE,
                    "is_reparse_point",
                    side_effect=lambda path: path.name == "linked-attachment.xml",
                ),
                self.assertRaisesRegex(
                    RuntimeError,
                    r"^First: .*reparse-point .*; First failure evidence not uploaded: "
                    r"results failed the regular-file checks \(see shard\.log\)$",
                ),
            ):
                MODULE.verify_ci_dotnet_test_shard("probe")

            uploaded = {
                path.relative_to(upload_root).as_posix()
                for path in upload_root.rglob("*")
                if path.is_file()
            }
            self.assertEqual(
                {"shards/probe/manifest.json", "shards/probe/shard.log"}, uploaded
            )
            manifest = json.loads(
                (upload_root / "shards/probe/manifest.json").read_text(encoding="utf-8")
            )
            self.assertIs(False, manifest["success"])
            self.assertEqual({"shards/probe/shard.log"}, set(manifest["files"]))
            # The raw diagnostic, runner path included, stays in the shard's own log.
            shard_log = (upload_root / "shards/probe/shard.log").read_text(
                encoding="utf-8"
            )
            self.assertIn(
                f"First failure evidence: {MODULE.CI_FAILURE_EVIDENCE_REJECTED}: ",
                shard_log,
            )
            self.assertIn("reparse-point", shard_log)
            self.assertIn("NFC-RUNNER-ROOT-SENTINEL", shard_log)
            report = console.getvalue()
            self.assertIn(
                "  First: no readable TRX; see shard.log in "
                "dotnet-test-probe-evidence-attempt-1\n"
                f"    note: {MODULE.CI_FAILURE_EVIDENCE_REJECTED} (details in shard.log)\n",
                report,
            )
            for text in (report, summary_path.read_text(encoding="utf-8")):
                self.assertNotIn("NFC-RUNNER-ROOT-SENTINEL", text)
                self.assertNotIn("reparse-point", text)

    def test_ci_dotnet_shard_keeps_raw_coverage_paths_out_of_the_log_and_summary(
        self,
    ) -> None:
        project = MODULE.CiDotnetProject("tests/First/First.csproj")

        def fake_run(command: list[str], **kwargs: object) -> None:
            if "--ListTests" in command:
                self.write_vstest_discovery(
                    Path(str(kwargs["log_path"])), ("Probe.Tests.Broken",)
                )
            elif "--Collect:XPlat Code Coverage" in command:
                results = Path(
                    next(
                        argument.split(":", 1)[1]
                        for argument in command
                        if argument.startswith("--ResultsDirectory:")
                    )
                )
                self.write_ci_trx(
                    results / "test-results.trx",
                    total=1,
                    skipped=0,
                    identities=("Probe.Tests.Broken",),
                    outcomes=("Failed",),
                )
                # A source path outside the repository cannot be normalized.
                outside = str(
                    MODULE.ROOT.parent / "NFC-SOURCE-PATH-SENTINEL" / "Probe.cs"
                )
                self.write_ci_coverage_pair(
                    results / "attempt",
                    {"Probe.dll": {outside: {}}},
                    class_filenames=(outside,),
                )
                raise subprocess.CalledProcessError(1, command)

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary) / "NFC-RUNNER-ROOT-SENTINEL" / "repository"
            upload_root = root / "artifacts/ci-dotnet-upload"
            summary_path = Path(temporary) / "step-summary.md"
            output = root / "output"
            output.mkdir(parents=True)
            (output / f"{project.name}.dll").write_bytes(b"test assembly")
            console = io.StringIO()
            with (
                contextlib.redirect_stdout(console),
                patch.dict(
                    os.environ,
                    {
                        **self.ci_run_environment("a" * 40),
                        "GITHUB_STEP_SUMMARY": str(summary_path),
                    },
                    clear=False,
                ),
                patch.object(MODULE, "ROOT", root),
                patch.object(MODULE, "SOLUTION", root / "NvtFwCombiner.slnx"),
                patch.object(
                    MODULE, "CI_DOTNET_EVIDENCE_ROOT", root / "artifacts/ci-dotnet-work"
                ),
                patch.object(MODULE, "CI_DOTNET_UPLOAD_ROOT", upload_root),
                patch.dict(MODULE.CI_DOTNET_SHARDS, {"probe": (project,)}),
                patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
                patch.object(
                    MODULE,
                    "resolve_coverlet_adapter_path",
                    return_value=root / "adapter",
                ),
                patch.object(MODULE, "repository_sdk_version", return_value="10.0.301"),
                patch.object(MODULE, "require_logged_sdk_version"),
                patch.object(MODULE, "run", side_effect=fake_run),
                patch.object(
                    MODULE, "run_locked_solution_restore"
                ),
                patch.object(
                    MODULE,
                    "find_project_release_output",
                    return_value=(output, Path("bin/Release/net10.0")),
                ),
                patch.object(MODULE, "cleanup_dotnet_batch"),
                self.assertRaisesRegex(RuntimeError, r"^First: Coverlet JSON source is outside"),
            ):
                MODULE.verify_ci_dotnet_test_shard("probe")

            project_root = "shards/probe/results/First/attempt-1"
            uploaded = {
                path.relative_to(upload_root).as_posix()
                for path in upload_root.rglob("*")
                if path.is_file()
            }
            self.assertEqual(
                {
                    "shards/probe/manifest.json",
                    "shards/probe/shard.log",
                    f"{project_root}/discovered-tests.txt",
                    f"{project_root}/test-results.trx",
                    f"{project_root}/attempt.log",
                },
                uploaded,
            )
            shard_log = (upload_root / "shards/probe/shard.log").read_text(
                encoding="utf-8"
            )
            self.assertIn(
                f"First failure evidence: {MODULE.CI_COVERAGE_NOT_NORMALIZED}: ",
                shard_log,
            )
            self.assertIn("NFC-SOURCE-PATH-SENTINEL", shard_log)
            summary = summary_path.read_text(encoding="utf-8")
            for text in (console.getvalue(), summary):
                self.assertIn(
                    f"note: {MODULE.CI_COVERAGE_NOT_NORMALIZED} (details in shard.log)",
                    text,
                )
                self.assertIn("Probe.Tests.Broken", text)
                for sentinel in ("NFC-SOURCE-PATH-SENTINEL", "NFC-RUNNER-ROOT-SENTINEL"):
                    self.assertNotIn(sentinel, text)

    def test_ci_failed_project_evidence_keeps_only_canonical_normalized_reports(
        self,
    ) -> None:
        identity = "Probe.Tests.Broken"
        canonical = {"discovered-tests.txt", "test-results.trx"}
        coverage = {"attempt/coverage.json", "attempt/coverage.cobertura.xml"}
        unpaired = MODULE.CI_COVERAGE_NOT_PAIRED
        unnormalized = MODULE.CI_COVERAGE_NOT_NORMALIZED
        pairing_error = "exactly one TRX and one paired coverage"
        cases: dict[str, tuple[set[str], bool, str | None, str | None]] = {
            "extra-names": (canonical | coverage, True, None, None),
            "second-trx": (canonical, True, unpaired, pairing_error),
            "broken-trx": (canonical | coverage, False, None, None),
            "partial-coverage": (canonical, True, unpaired, pairing_error),
            "divergent-coverage": (
                canonical,
                True,
                unpaired,
                "divergent coverage attachments",
            ),
            "invalid-coverage": (
                canonical,
                True,
                unnormalized,
                "invalid Coverlet JSON evidence",
            ),
            "absolute-inside": (canonical | coverage, True, None, None),
            "absolute-outside": (
                canonical,
                True,
                unnormalized,
                "NFC-SOURCE-PATH-SENTINEL",
            ),
            "empty-results": (set(), False, None, None),
        }
        for case, (expected, names_failure, reason, raw_detail) in cases.items():
            with (
                self.subTest(case=case),
                tempfile.TemporaryDirectory() as temporary,
            ):
                root = Path(temporary) / "repository"
                results = root / "artifacts/ci-dotnet-work/results/First"
                results.mkdir(parents=True)
                source = "src/Probe/Probe.cs"
                if case == "absolute-inside":
                    source = str(root / "src/Probe/Probe.cs")
                elif case == "absolute-outside":
                    source = str(Path(temporary) / "NFC-SOURCE-PATH-SENTINEL/Probe.cs")
                if case != "empty-results":
                    self.write_vstest_discovery(
                        results / "discovered-tests.txt", (identity,)
                    )
                    self.write_ci_trx(
                        results / "test-results.trx",
                        total=1,
                        skipped=0,
                        identities=(identity,),
                        outcomes=("Failed",),
                    )
                    self.write_ci_coverage_pair(
                        results / "attempt",
                        {"Probe.dll": {source: {}}},
                        class_filenames=(source,),
                    )
                if case == "extra-names":
                    (results / "attempt/sequence.dmp").write_bytes(b"dump")
                    (results / "attempt/coverage.json.bak").write_text("{}\n", encoding="utf-8")
                    (results / "testhost.log").write_text("log\n", encoding="utf-8")
                    (results / "nested").mkdir()
                    (results / "nested/discovered-tests.txt").write_text(
                        "other\n", encoding="utf-8"
                    )
                elif case == "second-trx":
                    self.write_ci_trx(results / "nested/other.trx", total=1, skipped=0)
                elif case == "broken-trx":
                    (results / "test-results.trx").write_text("<TestRun", encoding="utf-8")
                elif case == "partial-coverage":
                    (results / "attempt/coverage.cobertura.xml").unlink()
                elif case == "divergent-coverage":
                    self.write_ci_coverage_pair(results / "other", {"Other.dll": {}})
                elif case == "invalid-coverage":
                    (results / "attempt/coverage.json").write_text(
                        "not json", encoding="utf-8"
                    )
                with patch.object(MODULE, "ROOT", root):
                    evidence = MODULE.collect_ci_failed_project_evidence(
                        "First", results
                    )

                self.assertEqual(
                    expected,
                    {path.relative_to(results).as_posix() for path in evidence.paths},
                )
                self.assertEqual(
                    (identity,) if names_failure else None, evidence.failed_tests
                )
                if reason is None or raw_detail is None:
                    self.assertEqual((), evidence.omissions)
                    self.assertEqual((), evidence.diagnostics)
                else:
                    # The public reason is fixed; only the diagnostic carries raw text.
                    self.assertEqual((reason,), evidence.omissions)
                    self.assertEqual(1, len(evidence.diagnostics))
                    self.assertTrue(evidence.diagnostics[0].startswith(f"{reason}: "))
                    self.assertIn(raw_detail, evidence.diagnostics[0])
                    self.assertNotIn(raw_detail, evidence.omissions[0])
                if coverage <= expected:
                    self.assertEqual(
                        {"Probe.dll": {"src/Probe/Probe.cs": {}}},
                        json.loads(
                            (results / "attempt/coverage.json").read_text(
                                encoding="utf-8"
                            )
                        ),
                    )
                    cobertura = MODULE.ET.parse(
                        results / "attempt/coverage.cobertura.xml"
                    ).getroot()
                    self.assertEqual(
                        ["src/Probe/Probe.cs"],
                        [node.get("filename") for node in cobertura.iter("class")],
                    )

    def test_ci_failed_test_report_is_bounded_and_sanitized(self) -> None:
        many = tuple(f"Probe.Tests.Case{index:02d}" for index in range(55))
        evidence = MODULE.CiFailedProjectEvidence
        with tempfile.TemporaryDirectory() as temporary:
            summary_path = Path(temporary) / "summary.md"
            console = io.StringIO()
            with (
                contextlib.redirect_stdout(console),
                patch.dict(
                    os.environ, {"GITHUB_STEP_SUMMARY": str(summary_path)}, clear=False
                ),
            ):
                MODULE.report_ci_failed_tests(
                    "core",
                    "dotnet-test-core-evidence-attempt-2",
                    (
                        ("Many.Tests", evidence((), many)),
                        ("Crashed.Tests", evidence((), None)),
                        ("Empty.Tests", evidence((), ())),
                        ("Odd.Tests", evidence((), ("Probe.`Odd`\n```Case",))),
                        (
                            "Partial.Tests",
                            evidence(
                                (),
                                ("Probe.Tests.Partial",),
                                ("coverage not uploaded: invalid `x`\nevidence",),
                            ),
                        ),
                    ),
                )
            summary = summary_path.read_text(encoding="utf-8")
            for text in (console.getvalue(), summary):
                self.assertIn("Probe.Tests.Case49", text)
                self.assertNotIn("Probe.Tests.Case50", text)
                self.assertIn("... 5 more in the TRX", text)
                self.assertIn(
                    "Crashed.Tests: no readable TRX; see shard.log in "
                    "dotnet-test-core-evidence-attempt-2",
                    text.replace("**", ""),
                )
                self.assertIn(
                    "Empty.Tests: no failed test in TRX; see shard.log",
                    text.replace("**", ""),
                )
                self.assertIn("Probe.'Odd' '''Case", text)
                self.assertIn("note: coverage not uploaded: invalid 'x' evidence", text)
            self.assertEqual(3, summary.count("```text"))

        with (
            patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": ""}, clear=False),
            contextlib.redirect_stdout(io.StringIO()) as quiet,
        ):
            MODULE.report_ci_failed_tests(
                "core", "dotnet-test-core-evidence-attempt-1", ()
            )
        self.assertEqual("", quiet.getvalue())

    def test_ci_failed_test_report_names_the_failing_source_line(self) -> None:
        with (
            patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": ""}, clear=False),
            contextlib.redirect_stdout(io.StringIO()) as console,
        ):
            MODULE.report_ci_failed_tests(
                "core",
                "dotnet-test-core-evidence-attempt-1",
                (("Probe.Tests", MODULE.CiFailedProjectEvidence((), ("Probe.Tests.Fails", "Probe.Tests.Bare"))),),
                {"Probe.Tests.Fails": ["System.AggregateException"]},
                failure_locations={"Probe.Tests.Fails": ["ProbeTests.cs:12"]},
            )
        self.assertIn(
            "- Probe.Tests.Fails (System.AggregateException, ProbeTests.cs:12)",
            console.getvalue(),
        )
        self.assertIn("- Probe.Tests.Bare\n", console.getvalue())

    def test_ci_dotnet_shard_continues_after_ordinary_project_failure(self) -> None:
        first = MODULE.CiDotnetProject("tests/First/First.csproj")
        second = MODULE.CiDotnetProject("tests/Second/Second.csproj")
        commands: list[list[str]] = []
        restore = MagicMock()

        def fake_run(command: list[str], **_kwargs: object) -> None:
            commands.append(command)
            if "--ListTests" in command:
                self.write_vstest_discovery(Path(str(_kwargs["log_path"])), 1)
            if (
                len(command) > 2
                and command[1] == "build"
                and "First.csproj" in command[2]
            ):
                raise subprocess.CalledProcessError(1, command)

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            evidence_root = root / "artifacts/ci-dotnet-work"
            adapter = root / "adapter"
            resolve_adapter = MagicMock(return_value=adapter)
            output = root / "output"
            output.mkdir()
            (output / f"{second.name}.dll").write_bytes(b"test assembly")
            with (
                patch.dict(
                    os.environ, self.ci_run_environment("3" * 40), clear=False
                ),
                patch.object(MODULE, "ROOT", root),
                patch.object(MODULE, "SOLUTION", root / "NvtFwCombiner.slnx"),
                patch.object(MODULE, "CI_DOTNET_EVIDENCE_ROOT", evidence_root),
                patch.object(
                    MODULE,
                    "CI_DOTNET_UPLOAD_ROOT",
                    root / "artifacts/ci-dotnet-upload",
                ),
                patch.dict(MODULE.CI_DOTNET_SHARDS, {"probe": (first, second)}),
                patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
                patch.object(
                    MODULE,
                    "resolve_coverlet_adapter_path",
                    resolve_adapter,
                ),
                patch.object(MODULE, "repository_sdk_version", return_value="10.0.301"),
                patch.object(MODULE, "require_logged_sdk_version"),
                patch.object(MODULE, "run", side_effect=fake_run),
                patch.object(
                    MODULE,
                    "run_locked_solution_restore",
                    restore,
                ),
                patch.object(
                    MODULE,
                    "find_project_release_output",
                    return_value=(output, Path("bin/Release/net10.0")),
                ),
                patch.object(
                    MODULE,
                    "cleanup_dotnet_batch",
                    side_effect=RuntimeError("cleanup probe"),
                ),
                patch.object(
                    MODULE,
                    "collect_ci_project_evidence",
                    return_value=(
                        {
                            "relativePath": second.relative_path,
                            "total": 1,
                            "passed": 1,
                            "failed": 0,
                            "skipped": 0,
                            "testAssemblySha256": "a" * 64,
                            "discovery": "discovery",
                            "trx": "trx",
                            "coverageJson": "json",
                            "coverageCobertura": "xml",
                        },
                        (),
                    ),
                ),
                self.assertRaisesRegex(
                    RuntimeError,
                    "First.*cleanup also failed.*cleanup probe",
                ),
            ):
                MODULE.verify_ci_dotnet_test_shard("probe")

        resolve_adapter.assert_called_once_with(root)
        restore.assert_called_once()
        self.assertEqual("dotnet", restore.call_args.args[0])
        self.assertEqual(
            str(root),
            restore.call_args.kwargs["environment"][
                MODULE.TEST_REPOSITORY_ROOT_ENVIRONMENT_VARIABLE
            ],
        )
        self.assertEqual(
            evidence_root / "shards/probe/shard.log",
            restore.call_args.kwargs["log_path"],
        )
        self.assertEqual(root, restore.call_args.kwargs["repository_root"])
        self.assertEqual(
            root / "NvtFwCombiner.slnx", restore.call_args.kwargs["solution"]
        )
        build_commands = [command for command in commands if "build" in command]
        self.assertEqual(2, len(build_commands))
        self.assertIn("First.csproj", build_commands[0][2])
        self.assertIn("Second.csproj", build_commands[1][2])
        vstest_commands = [command for command in commands if command[1] == "vstest"]
        self.assertEqual(2, len(vstest_commands))
        expected_assembly = str(output / "Second.dll")
        self.assertTrue(all(command[2] == expected_assembly for command in vstest_commands))
        execution_commands = [
            command
            for command in vstest_commands
            if "--Collect:XPlat Code Coverage" in command
        ]
        self.assertEqual(1, len(execution_commands))
        self.assertIn(f"--TestAdapterPath:{adapter}", execution_commands[0])

    def test_ci_dotnet_shard_rejects_snapshot_hash_drift_before_evidence(self) -> None:
        project = MODULE.CiDotnetProject("tests/Probe/Probe.csproj")
        def fake_run(command: list[str], **kwargs: object) -> None:
            if "--ListTests" in command:
                self.write_vstest_discovery(Path(str(kwargs["log_path"])), 1)

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            collect = MagicMock()
            resolve_adapter = MagicMock(return_value=root / "adapter")
            output = root / "output"
            output.mkdir()
            (output / f"{project.name}.dll").write_bytes(b"test assembly")
            with (
                patch.dict(
                    os.environ, self.ci_run_environment("9" * 40), clear=False
                ),
                patch.object(MODULE, "ROOT", root),
                patch.object(MODULE, "SOLUTION", root / "NvtFwCombiner.slnx"),
                patch.object(
                    MODULE,
                    "CI_DOTNET_EVIDENCE_ROOT",
                    root / "artifacts/ci-dotnet-work",
                ),
                patch.object(
                    MODULE,
                    "CI_DOTNET_UPLOAD_ROOT",
                    root / "artifacts/ci-dotnet-upload",
                ),
                patch.dict(MODULE.CI_DOTNET_SHARDS, {"probe": (project,)}),
                patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
                patch.object(
                    MODULE,
                    "resolve_coverlet_adapter_path",
                    resolve_adapter,
                ),
                patch.object(MODULE, "repository_sdk_version", return_value="10.0.301"),
                patch.object(MODULE, "require_logged_sdk_version"),
                patch.object(MODULE, "run", side_effect=fake_run),
                patch.object(
                    MODULE, "run_locked_solution_restore"
                ),
                patch.object(
                    MODULE,
                    "find_project_release_output",
                    return_value=(output, Path("bin/Release/net10.0")),
                ),
                patch.object(
                    MODULE,
                    "require_regular_tree_hashes",
                    side_effect=RuntimeError("snapshot hash drift"),
                ),
                patch.object(MODULE, "collect_ci_project_evidence", collect),
                patch.object(MODULE, "cleanup_dotnet_batch"),
                patch.object(MODULE, "ci_file_hashes", return_value={}),
                patch.object(MODULE, "publish_ci_dotnet_artifact"),
                self.assertRaisesRegex(RuntimeError, "snapshot hash drift"),
            ):
                MODULE.verify_ci_dotnet_test_shard("probe")

            resolve_adapter.assert_called_once_with(root)
            collect.assert_not_called()

    def test_ci_dotnet_shard_timeout_stops_before_the_next_project(self) -> None:
        first = MODULE.CiDotnetProject("tests/First/First.csproj")
        second = MODULE.CiDotnetProject("tests/Second/Second.csproj")
        commands: list[list[str]] = []

        def fake_run(command: list[str], **_kwargs: object) -> None:
            commands.append(command)
            if len(command) > 1 and command[1] == "build":
                raise subprocess.TimeoutExpired(command, 30)

        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            resolve_adapter = MagicMock(return_value=root / "adapter")
            with (
                patch.dict(
                    os.environ, self.ci_run_environment("4" * 40), clear=False
                ),
                patch.object(MODULE, "ROOT", root),
                patch.object(MODULE, "SOLUTION", root / "NvtFwCombiner.slnx"),
                patch.object(
                    MODULE,
                    "CI_DOTNET_EVIDENCE_ROOT",
                    root / "artifacts/ci-dotnet-work",
                ),
                patch.object(
                    MODULE,
                    "CI_DOTNET_UPLOAD_ROOT",
                    root / "artifacts/ci-dotnet-upload",
                ),
                patch.dict(MODULE.CI_DOTNET_SHARDS, {"probe": (first, second)}),
                patch.object(MODULE, "resolve_dotnet", return_value="dotnet"),
                patch.object(MODULE, "repository_sdk_version", return_value="10.0.301"),
                patch.object(MODULE, "run", side_effect=fake_run),
                patch.object(
                    MODULE, "run_locked_solution_restore"
                ),
                patch.object(
                    MODULE,
                    "resolve_coverlet_adapter_path",
                    resolve_adapter,
                ),
                patch.object(MODULE, "cleanup_dotnet_batch"),
                self.assertRaises(subprocess.TimeoutExpired),
            ):
                MODULE.verify_ci_dotnet_test_shard("probe")

        resolve_adapter.assert_called_once_with(root)
        self.assertEqual(1, sum(command[1] == "build" for command in commands))

    def test_parser_defaults_to_bounded_parallelism_and_rejects_excessive_jobs(
        self,
    ) -> None:
        parsed = MODULE.parse_args([])
        self.assertEqual(3, parsed.jobs)
        self.assertEqual(4, MODULE.parse_args(["--jobs", "4"]).jobs)
        self.assertEqual(900, parsed.lane_timeout_seconds)
        self.assertEqual(
            600,
            MODULE.parse_args(["--lane-timeout-seconds", "600"]).lane_timeout_seconds,
        )
        with contextlib.redirect_stderr(io.StringIO()):
            with self.assertRaises(SystemExit):
                MODULE.parse_args(["--jobs", "5"])
            with self.assertRaises(SystemExit):
                MODULE.parse_args(["--jobs", "0"])
            with self.assertRaises(SystemExit):
                MODULE.parse_args(["--lane-timeout-seconds", "59"])
            with self.assertRaises(SystemExit):
                MODULE.parse_args(["--lane-timeout-seconds", "901"])

    def test_local_public_session_requires_an_explicit_absolute_test_area(
        self,
    ) -> None:
        with self.verifier_environment():
            with self.assertRaisesRegex(RuntimeError, "NFC_TEST_AREA_ROOT"):
                with MODULE.verification_test_session(internal_lane=False):
                    self.fail("missing test area must fail closed")

        with self.verifier_environment(NFC_TEST_AREA_ROOT="relative-test-area"):
            with self.assertRaisesRegex(RuntimeError, "absolute"):
                with MODULE.verification_test_session(internal_lane=False):
                    self.fail("relative test area must fail closed")

    def test_test_area_normalizes_dot_segments_before_session_creation(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary) / "declared"
            nested = root / "nested"
            nested.mkdir(parents=True)
            declared = nested / ".."
            with self.verifier_environment(NFC_TEST_AREA_ROOT=str(declared)):
                with MODULE.verification_test_session(internal_lane=False) as session:
                    self.assertEqual(
                        root.resolve(), Path(os.environ["NFC_TEST_AREA_ROOT"])
                    )
                    self.assertEqual(root.resolve() / "sessions", session.parent)
                    self.assertNotIn("..", session.parts)

    def test_main_reports_test_area_admission_failure_without_a_traceback(self) -> None:
        environment = os.environ.copy()
        environment["NFC_TEST_AREA_ROOT"] = "relative-test-area"
        environment.pop("NFC_TEST_SESSION_ROOT", None)
        result = subprocess.run(
            [sys.executable, str(SCRIPT), "--structure-only"],
            cwd=MODULE.ROOT,
            env=environment,
            text=True,
            capture_output=True,
            check=False,
        )

        self.assertEqual(1, result.returncode)
        self.assertIn("VERIFICATION FAILED", result.stderr)
        self.assertNotIn("Traceback", result.stderr)

    def test_session_setup_failure_removes_the_exact_unmarked_child(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            with (
                self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)),
                patch.object(
                    MODULE,
                    "test_session_marker_bytes",
                    side_effect=RuntimeError("marker setup probe"),
                ),
                self.assertRaisesRegex(RuntimeError, "marker setup probe"),
            ):
                with MODULE.verification_test_session(internal_lane=False):
                    self.fail("session setup failure must not enter the workload")

            self.assertEqual((), tuple((root / "sessions").iterdir()))

    def test_session_identity_probe_failure_removes_the_exact_unmarked_child(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            actual_identity = MODULE.filesystem_identity
            failed = False

            def fail_first_session_probe(path: Path) -> tuple[int, int]:
                nonlocal failed
                if path.name.startswith("s-") and not failed:
                    failed = True
                    raise RuntimeError("identity setup probe")
                return actual_identity(path)

            with (
                self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)),
                patch.object(
                    MODULE,
                    "filesystem_identity",
                    side_effect=fail_first_session_probe,
                ),
                self.assertRaisesRegex(RuntimeError, "identity setup probe"),
            ):
                with MODULE.verification_test_session(internal_lane=False):
                    self.fail("session setup failure must not enter the workload")

            self.assertEqual((), tuple((root / "sessions").iterdir()))

    @unittest.skipUnless(sys.platform == "win32", "Windows custody contract")
    def test_provisional_session_reacquire_race_retains_marker_and_replacement(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            base = Path(temporary)
            root = base / "test-area"
            root.mkdir()
            external = base / "external"
            external.mkdir()
            (external / "sentinel").write_text("external", encoding="utf-8")
            actual_identity = MODULE.filesystem_identity
            identity_failed = False
            replacement_blocked = False
            replacement_succeeded = False
            displaced: Path | None = None
            session_path: Path | None = None

            def fail_session_probe(path: Path) -> tuple[int, int]:
                nonlocal identity_failed
                if (
                    path.parent.name == "sessions"
                    and path.name.startswith("s-")
                    and not identity_failed
                ):
                    identity_failed = True
                    raise RuntimeError("identity setup probe")
                return actual_identity(path)

            def replace_before_session_reacquire(
                path: Path,
                expected_identity: tuple[int, int],
                *,
                share_write: bool = True,
                read_data: bool = False,
            ) -> tuple[int, int, bool]:
                nonlocal displaced
                nonlocal replacement_blocked
                nonlocal replacement_succeeded
                nonlocal session_path
                if (
                    path.parent.name == "sessions"
                    and path.name.startswith("s-")
                    and session_path is None
                ):
                    displaced = path.with_name(f"{path.name}-original")
                    session_path = path
                    try:
                        path.rename(displaced)
                    except OSError:
                        replacement_blocked = True
                    else:
                        replacement_succeeded = True
                    raise RuntimeError("session reacquire probe")
                self.fail(
                    f"unexpected cleanup handle request during transition: {path}"
                )

            with (
                self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)),
                patch.object(
                    MODULE,
                    "filesystem_identity",
                    side_effect=fail_session_probe,
                ),
                patch.object(
                    MODULE,
                    "_require_windows_cleanup_handle",
                    side_effect=replace_before_session_reacquire,
                ),
                self.assertRaisesRegex(RuntimeError, "diagnostic residue"),
            ):
                with MODULE.verification_test_session(internal_lane=False):
                    self.fail("session setup race must not enter the workload")

            self.assertTrue(replacement_blocked)
            self.assertFalse(replacement_succeeded)
            assert displaced is not None
            assert session_path is not None
            marker = session_path / MODULE.TEST_SESSION_MARKER_NAME
            self.assertTrue(marker.is_file())
            self.assertEqual(
                session_path.name, json.loads(marker.read_text())["sessionId"]
            )
            self.assertFalse(displaced.exists())
            self.assertEqual(
                "external",
                (external / "sentinel").read_text(encoding="utf-8"),
            )

    @unittest.skipUnless(sys.platform == "win32", "Windows custody contract")
    def test_session_setup_retains_parent_custody_through_marker_write(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            base = Path(temporary)
            root = base / "test-area"
            root.mkdir()
            external = base / "external"
            external.mkdir()
            (external / "sentinel").write_text("external", encoding="utf-8")
            actual_marker_bytes = MODULE.test_session_marker_bytes
            displaced = root / "sessions-displaced"
            parent_swap_blocked = False

            def attempt_parent_swap(owner: Path, session: Path) -> bytes:
                nonlocal parent_swap_blocked
                sessions = owner / "sessions"
                try:
                    sessions.rename(displaced)
                except OSError:
                    parent_swap_blocked = True
                else:
                    displaced.rename(sessions)
                return actual_marker_bytes(owner, session)

            with (
                self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)),
                patch.object(
                    MODULE,
                    "test_session_marker_bytes",
                    side_effect=attempt_parent_swap,
                ),
            ):
                with MODULE.verification_test_session(internal_lane=False):
                    pass

            self.assertTrue(parent_swap_blocked)
            self.assertEqual((), tuple((root / "sessions").iterdir()))
            self.assertEqual(
                "external", (external / "sentinel").read_text(encoding="utf-8")
            )
            self.assertFalse((external / MODULE.TEST_SESSION_MARKER_NAME).exists())

    @unittest.skipUnless(sys.platform == "win32", "Windows custody contract")
    def test_sessions_root_creation_is_handle_relative_during_parent_swap(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            base = Path(temporary)
            root = base / "test-area"
            root.mkdir()
            external = base / "external"
            external.mkdir()
            (external / "sentinel").write_text("external", encoding="utf-8")
            displaced = base / "test-area-displaced"
            actual_create_relative = MODULE._create_windows_relative_path
            parent_swapped = False
            external_write_seen = False

            def swap_before_sessions_creation(
                root_handle: int,
                name: str,
                *,
                directory: bool,
            ) -> int:
                nonlocal parent_swapped
                nonlocal external_write_seen
                if name == "sessions" and not parent_swapped:
                    root.rename(displaced)
                    external.rename(root)
                    parent_swapped = True
                handle = actual_create_relative(
                    root_handle,
                    name,
                    directory=directory,
                )
                if parent_swapped:
                    external_write_seen = (root / "sessions").exists()
                return handle

            try:
                with (
                    self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)),
                    patch.object(
                        MODULE,
                        "_create_windows_relative_path",
                        side_effect=swap_before_sessions_creation,
                    ),
                    self.assertRaisesRegex(RuntimeError, "identity"),
                ):
                    with MODULE.verification_test_session(internal_lane=False):
                        self.fail("parent replacement must fail before workload")
            finally:
                if parent_swapped:
                    root.rename(external)
                    displaced.rename(root)

            self.assertTrue(parent_swapped)
            self.assertFalse(external_write_seen)
            self.assertEqual(
                "external", (external / "sentinel").read_text(encoding="utf-8")
            )

    @unittest.skipUnless(sys.platform == "win32", "Windows custody contract")
    def test_workload_custody_blocks_session_and_sessions_root_replacement(
        self,
    ) -> None:
        for target_kind in ("session", "sessions-root"):
            with self.subTest(target_kind=target_kind):
                with tempfile.TemporaryDirectory() as temporary:
                    base = Path(temporary)
                    root = base / "test-area"
                    root.mkdir()
                    stale = root / "sessions" / "stale"
                    stale.mkdir(parents=True)
                    (stale / "sentinel").write_text("stale", encoding="utf-8")
                    external = base / "external"
                    external.mkdir()
                    (external / "sentinel").write_text("external", encoding="utf-8")
                    session: Path | None = None
                    displaced: Path | None = None
                    escaped_write: Path | None = None
                    replacement_blocked = False
                    cleanup_error: BaseException | None = None
                    try:
                        with self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)):
                            try:
                                with MODULE.verification_test_session(
                                    internal_lane=False
                                ) as session:
                                    if target_kind == "session":
                                        displaced = session.with_name(
                                            f"{session.name}-displaced"
                                        )
                                        replacement = session
                                        external_temp = external / "temp"
                                    else:
                                        sessions_root = session.parent
                                        displaced = root / "sessions-displaced"
                                        replacement = sessions_root
                                        external_temp = external / session.name / "temp"
                                    external_temp.mkdir(parents=True)
                                    escaped_write = (
                                        external_temp / "first-workload-write.txt"
                                    )
                                    try:
                                        replacement.rename(displaced)
                                    except OSError:
                                        replacement_blocked = True
                                    else:
                                        subprocess.run(
                                            [
                                                "cmd",
                                                "/c",
                                                "mklink",
                                                "/J",
                                                str(replacement),
                                                str(external),
                                            ],
                                            check=True,
                                            capture_output=True,
                                            text=True,
                                        )
                                        Path(os.environ["TEMP"]).joinpath(
                                            "first-workload-write.txt"
                                        ).write_text("escaped", encoding="utf-8")
                            except BaseException as error:
                                cleanup_error = error
                    finally:
                        if not replacement_blocked and displaced is not None:
                            replacement = (
                                session
                                if target_kind == "session"
                                else root / "sessions"
                            )
                            if replacement.is_junction():
                                os.rmdir(replacement)
                            displaced.rename(replacement)
                            assert session is not None
                            MODULE.cleanup_test_session(
                                MODULE.validate_test_session(root, session)
                            )

                    self.assertTrue(replacement_blocked)
                    self.assertIsNone(cleanup_error)
                    assert escaped_write is not None
                    self.assertFalse(escaped_write.exists())
                    self.assertEqual(
                        "external",
                        (external / "sentinel").read_text(encoding="utf-8"),
                    )
                    self.assertEqual(
                        "stale", (stale / "sentinel").read_text(encoding="utf-8")
                    )

    def test_termination_boundary_wraps_session_setup_workload_and_cleanup(
        self,
    ) -> None:
        events: list[str] = []
        termination_active = False

        @contextlib.contextmanager
        def termination_boundary():
            nonlocal termination_active
            termination_active = True
            events.append("termination-enter")
            try:
                yield
            finally:
                events.append("termination-exit")
                termination_active = False

        @contextlib.contextmanager
        def session_boundary(*, internal_lane: bool):
            self.assertFalse(internal_lane)
            self.assertTrue(termination_active)
            events.append("session-enter")
            try:
                yield Path("session")
            finally:
                self.assertTrue(termination_active)
                events.append("session-exit")

        with (
            patch.object(
                MODULE,
                "parse_args",
                return_value=MagicMock(internal_lane=None),
            ),
            patch.object(MODULE, "handle_external_termination", termination_boundary),
            patch.object(MODULE, "verification_test_session", session_boundary),
            patch.object(MODULE, "execute_verification", return_value=0),
        ):
            self.assertEqual(0, MODULE.main())

        self.assertEqual(
            [
                "termination-enter",
                "session-enter",
                "session-exit",
                "termination-exit",
            ],
            events,
        )

    def test_sigterm_during_scratch_setup_cleans_the_owned_session(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            real_mkdir = MODULE.Path.mkdir

            def interrupt_scratch(path: Path, *args: object, **kwargs: object):
                result = real_mkdir(path, *args, **kwargs)
                if path.name == "ruff-cache":
                    signal.raise_signal(signal.SIGTERM)
                return result

            with (
                self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)),
                patch.object(
                    MODULE,
                    "parse_args",
                    return_value=MagicMock(internal_lane=None),
                ),
                patch.object(
                    MODULE.Path, "mkdir", autospec=True, side_effect=interrupt_scratch
                ),
                patch.object(MODULE, "execute_verification") as execute,
            ):
                result = MODULE.main()

            self.assertEqual(128 + signal.SIGTERM, result)
            execute.assert_not_called()
            self.assertEqual((), tuple((root / "sessions").iterdir()))

    def test_sigterm_during_cleanup_is_deferred_until_exact_session_removal(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            interrupted = False
            real_delete = MODULE._delete_windows_session_entry

            def interrupt_cleanup(path: Path) -> None:
                nonlocal interrupted
                if not interrupted:
                    interrupted = True
                    signal.raise_signal(signal.SIGTERM)
                real_delete(path)

            def create_cleanup_probe(_args: argparse.Namespace) -> int:
                session = Path(os.environ["NFC_TEST_SESSION_ROOT"])
                (session / "cleanup-probe.txt").write_text("probe", encoding="utf-8")
                return 0

            with (
                self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)),
                patch.object(
                    MODULE,
                    "parse_args",
                    return_value=MagicMock(internal_lane=None),
                ),
                patch.object(
                    MODULE,
                    "execute_verification",
                    side_effect=create_cleanup_probe,
                ),
                patch.object(
                    MODULE,
                    "_delete_windows_session_entry",
                    side_effect=interrupt_cleanup,
                ),
            ):
                result = MODULE.main()

            self.assertTrue(interrupted)
            self.assertEqual(128 + signal.SIGTERM, result)
            self.assertEqual((), tuple((root / "sessions").iterdir()))

    def test_public_session_rejects_an_externally_supplied_session(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            with self.verifier_environment(
                NFC_TEST_AREA_ROOT=str(root),
                NFC_TEST_SESSION_ROOT=str(root / "sessions" / "external"),
            ):
                with self.assertRaisesRegex(RuntimeError, "NFC_TEST_SESSION_ROOT"):
                    with MODULE.verification_test_session(internal_lane=False):
                        self.fail("public callers must not select a session")

    def test_local_test_area_rejects_files_roots_and_repository_overlap(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            file_root = root / "not-a-directory"
            file_root.write_text("probe", encoding="utf-8")
            candidates = (
                (file_root, "directory"),
                (Path(root.anchor), "filesystem root"),
                (MODULE.ROOT.parent, "overlap"),
                (MODULE.ROOT / "tests", "overlap"),
            )
            for candidate, expected in candidates:
                with (
                    self.subTest(candidate=candidate),
                    self.verifier_environment(NFC_TEST_AREA_ROOT=str(candidate)),
                    self.assertRaisesRegex(RuntimeError, expected),
                ):
                    with MODULE.verification_test_session(internal_lane=False):
                        self.fail("unsafe test area must fail closed")

    def test_test_area_rejects_an_existing_reparse_component_before_writing(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            with (
                self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)),
                patch.object(
                    MODULE,
                    "is_reparse_point",
                    side_effect=lambda path: path == root,
                ),
                self.assertRaisesRegex(RuntimeError, "reparse"),
            ):
                with MODULE.verification_test_session(internal_lane=False):
                    self.fail("reparse test area must fail closed")
            self.assertFalse((root / "sessions").exists())

    def test_reparse_detection_uses_the_windows_file_attribute(self) -> None:
        status = MagicMock(
            st_mode=MODULE.stat.S_IFDIR,
            st_file_attributes=MODULE.stat.FILE_ATTRIBUTE_REPARSE_POINT,
        )
        with (
            patch.object(MODULE.os, "lstat", return_value=status),
            patch.object(MODULE.Path, "is_symlink", return_value=False),
            patch.object(MODULE.Path, "is_junction", return_value=False),
        ):
            self.assertTrue(MODULE.is_reparse_point(Path("attribute-probe")))

    def test_reparse_probe_errors_fail_closed_before_test_area_writes(self) -> None:
        for error in (PermissionError("denied"), OSError("probe failed")):
            with self.subTest(error=type(error).__name__):
                with tempfile.TemporaryDirectory() as temporary:
                    root = Path(temporary)
                    with (
                        self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)),
                        patch.object(MODULE.os, "lstat", side_effect=error),
                        self.assertRaises(type(error)),
                    ):
                        with MODULE.verification_test_session(internal_lane=False):
                            self.fail("reparse probe failure must stop before writes")

                    self.assertFalse((root / "sessions").exists())

    @unittest.skipUnless(sys.platform == "win32", "Windows junction contract")
    def test_cleanup_rejects_a_real_descendant_junction_without_touching_target(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            external = root / "external"
            external.mkdir()
            (external / "sentinel").write_text("external", encoding="utf-8")
            with (
                self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)),
                self.assertRaisesRegex(RuntimeError, "reparse"),
            ):
                with MODULE.verification_test_session(internal_lane=False) as session:
                    junction = session / "junction"
                    subprocess.run(
                        ["cmd", "/c", "mklink", "/J", str(junction), str(external)],
                        check=True,
                        capture_output=True,
                        text=True,
                    )

            self.assertEqual(
                "external", (external / "sentinel").read_text(encoding="utf-8")
            )
            self.assertTrue(junction.is_junction())
            os.rmdir(junction)

    @unittest.skipUnless(sys.platform == "win32", "Windows cleanup contract")
    def test_windows_session_cleanup_never_uses_broad_rmtree(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            with (
                self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)),
                patch.object(
                    MODULE.shutil,
                    "rmtree",
                    side_effect=AssertionError("broad rmtree must not run"),
                ),
            ):
                with MODULE.verification_test_session(internal_lane=False) as session:
                    (session / "scratch.txt").write_text("scratch", encoding="utf-8")

            self.assertEqual((), tuple((root / "sessions").iterdir()))

    @unittest.skipUnless(sys.platform == "win32", "Windows readonly contract")
    def test_windows_cleanup_removes_readonly_file_and_directory_exactly(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            base = Path(temporary)
            root = base / "test-area"
            root.mkdir()
            external = base / "external"
            external.mkdir()
            (external / "sentinel").write_text("external", encoding="utf-8")
            stale = root / "sessions" / "stale"
            stale.mkdir(parents=True)
            (stale / "sentinel").write_text("stale", encoding="utf-8")
            session: Path | None = None
            readonly_directory: Path | None = None
            readonly_file: Path | None = None
            try:
                with self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)):
                    with MODULE.verification_test_session(
                        internal_lane=False
                    ) as session:
                        readonly_directory = session / "readonly-directory"
                        readonly_directory.mkdir()
                        readonly_file = readonly_directory / "readonly.txt"
                        readonly_file.write_text("readonly", encoding="utf-8")
                        subprocess.run(["attrib", "+R", str(readonly_file)], check=True)
                        subprocess.run(
                            ["attrib", "+R", str(readonly_directory)], check=True
                        )
                        self.assertTrue(
                            os.lstat(readonly_file).st_file_attributes
                            & MODULE.stat.FILE_ATTRIBUTE_READONLY
                        )
                        self.assertTrue(
                            os.lstat(readonly_directory).st_file_attributes
                            & MODULE.stat.FILE_ATTRIBUTE_READONLY
                        )
            finally:
                if session is not None and session.exists():
                    assert readonly_directory is not None
                    assert readonly_file is not None
                    subprocess.run(["attrib", "-R", str(readonly_file)], check=True)
                    subprocess.run(
                        ["attrib", "-R", str(readonly_directory)], check=True
                    )
                    MODULE.cleanup_test_session(
                        MODULE.validate_test_session(root, session)
                    )

            assert session is not None
            self.assertFalse(session.exists())
            self.assertEqual("stale", (stale / "sentinel").read_text(encoding="utf-8"))
            self.assertEqual(
                "external", (external / "sentinel").read_text(encoding="utf-8")
            )

    @unittest.skipUnless(sys.platform == "win32", "Windows long-path cleanup contract")
    def test_windows_file_api_path_uses_extended_length_namespace(self) -> None:
        drive = Path(r"C:\workspace\payload.bin")
        unc = Path(r"\\server\share\payload.bin")
        extended = Path(r"\\?\C:\workspace\payload.bin")
        extended_unc = Path(r"\\?\unc\server\share\payload.bin")
        relative = Path("relative-payload.bin")

        self.assertEqual(
            r"\\?\C:\workspace\payload.bin",
            MODULE._windows_file_api_path(drive),
        )
        self.assertEqual(
            r"\\?\UNC\server\share\payload.bin",
            MODULE._windows_file_api_path(unc),
        )
        self.assertEqual(str(extended), MODULE._windows_file_api_path(extended))
        self.assertEqual(
            str(extended_unc), MODULE._windows_file_api_path(extended_unc)
        )
        self.assertEqual(
            "\\\\?\\" + str(relative.absolute()),
            MODULE._windows_file_api_path(relative),
        )
        with self.assertRaisesRegex(RuntimeError, "device namespace"):
            MODULE._windows_file_api_path(Path(r"\\.\C:\payload.bin"))
        for forbidden in (
            Path(r"\\?\GLOBALROOT\Device\HarddiskVolume1\payload.bin"),
            Path(r"\\?\Volume{01234567-89ab-cdef-0123-456789abcdef}\payload.bin"),
            Path(r"\\?\pipe\nfc-cleanup-probe"),
        ):
            with self.subTest(forbidden=forbidden), self.assertRaisesRegex(
                RuntimeError, "extended namespace"
            ):
                MODULE._windows_file_api_path(forbidden)

    @unittest.skipUnless(sys.platform == "win32", "Windows long-path cleanup contract")
    def test_windows_cleanup_removes_extended_length_descendant_exactly(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            base = Path(temporary)
            root = base / "test-area"
            root.mkdir()
            external = base / "external"
            external.mkdir()
            (external / "sentinel").write_text("external", encoding="utf-8")
            stale = root / "sessions" / "stale"
            stale.mkdir(parents=True)
            (stale / "sentinel").write_text("stale", encoding="utf-8")

            with self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)):
                with MODULE.verification_test_session(
                    internal_lane=False
                ) as session:
                    long_parent = session / "long-path"
                    segment = "segment-xxxxxxxxxxxxxxxx"
                    while len(str(long_parent)) < 210:
                        long_parent /= segment
                    payload = long_parent / (
                        "payload-yyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyyy.bin"
                    )
                    self.assertLess(len(str(long_parent)), 260)
                    self.assertGreater(len(str(payload)), 260)
                    native_parent = Path("\\\\?\\" + str(long_parent.absolute()))
                    native_parent.mkdir(parents=True)
                    native_payload = native_parent / payload.name
                    native_payload.write_bytes(b"long-path")
                    self.assertEqual(b"long-path", native_payload.read_bytes())

            self.assertFalse(session.exists())
            self.assertEqual("stale", (stale / "sentinel").read_text(encoding="utf-8"))
            self.assertEqual(
                "external", (external / "sentinel").read_text(encoding="utf-8")
            )

    def test_github_session_uses_only_the_runner_temp_derived_test_area(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            runner_temp = Path(temporary)
            derived_root = runner_temp / "NvtFwCombiner-TestArea"
            with self.verifier_environment(
                GITHUB_ACTIONS="true",
                RUNNER_TEMP=str(runner_temp),
            ):
                with MODULE.verification_test_session(internal_lane=False) as session:
                    self.assertEqual(
                        derived_root.resolve(), session.parents[1].resolve()
                    )
                    self.assertRegex(session.name, r"^s-[a-z2-7]{26}$")
                    self.assertEqual("t", Path(os.environ["TEMP"]).name)

            self.assertTrue(derived_root.is_dir())
            self.assertTrue((derived_root / "sessions").is_dir())
            self.assertEqual((), tuple((derived_root / "sessions").iterdir()))

            conflicting_root = runner_temp / "conflict"
            conflicting_root.mkdir()
            with self.verifier_environment(
                GITHUB_ACTIONS="true",
                RUNNER_TEMP=str(runner_temp),
                NFC_TEST_AREA_ROOT=str(conflicting_root),
            ):
                with self.assertRaisesRegex(RuntimeError, "conflicts"):
                    with MODULE.verification_test_session(internal_lane=False):
                        self.fail("conflicting GitHub test root must fail closed")

    @unittest.skipUnless(sys.platform == "win32", "Windows custody contract")
    def test_created_session_custody_allows_nested_nondelete_custody(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            runner_temp = Path(temporary)
            with self.verifier_environment(
                GITHUB_ACTIONS="true",
                RUNNER_TEMP=str(runner_temp),
            ):
                with MODULE.verification_test_session(internal_lane=False) as session:
                    handles: list[int] = []
                    try:
                        for path in (session.parents[1], session.parent, session):
                            handles.append(
                                MODULE._open_windows_path(
                                    path,
                                    delete_access=False,
                                    share_delete=False,
                                )
                            )
                    finally:
                        for handle in reversed(handles):
                            MODULE._close_windows_handle(handle)

    @unittest.skipUnless(sys.platform == "win32", "Windows path budget contract")
    def test_session_path_budget_creates_previous_canonical_projection(self) -> None:
        root_value = os.environ.get("NFC_TEST_AREA_ROOT")
        self.assertIsNotNone(root_value)
        assert root_value is not None
        relative = Path(
            "outputs-precursor-map-mismatch",
            "route-7-nt51917-15-ctrlram-replace-4-1-ic-39-nt51927-ctrlram-fw141-single-full-flash",
            "workflow",
            "00-preview",
            "input-01-02-postbuild-mp-ctrlram.bin",
        )
        with self.verifier_environment(NFC_TEST_AREA_ROOT=root_value):
            with MODULE.verification_test_session(internal_lane=False) as session:
                target = Path(os.environ["TEMP"]) / "tmpfwezljm6" / relative
                self.assertRegex(session.name, r"^s-[a-z2-7]{26}$")
                self.assertLessEqual(len(str(target)), 259)
                target.parent.mkdir(parents=True)
                target.write_bytes(b"path-budget")
                self.assertEqual(b"path-budget", target.read_bytes())

    def test_public_session_owns_scratch_environment_and_restores_process_state(
        self,
    ) -> None:
        scratch_names = (
            "TEMP",
            "TMP",
            "TMPDIR",
            "DOTNET_BUNDLE_EXTRACT_BASE_DIR",
            "RUFF_CACHE_DIR",
            "PYTHONPYCACHEPREFIX",
        )
        original_tempdir = tempfile.tempdir
        original_dotnet_work = MODULE.DOTNET_COVERAGE_WORK_ROOT
        original_ci_work = MODULE.CI_DOTNET_EVIDENCE_ROOT
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            stale = root / "sessions" / "stale-sibling"
            stale.mkdir(parents=True)
            (stale / "keep.txt").write_text("keep", encoding="utf-8")
            with self.verifier_environment(
                NFC_TEST_AREA_ROOT=str(root),
                TEMP="prior-temp",
                TMP="prior-tmp",
                TMPDIR="prior-tmpdir",
            ):
                with MODULE.verification_test_session(internal_lane=False) as session:
                    self.assertEqual(session, Path(os.environ["NFC_TEST_SESSION_ROOT"]))
                    for name in scratch_names:
                        scratch = Path(os.environ[name])
                        self.assertTrue(scratch.is_dir(), name)
                        self.assertTrue(scratch.is_relative_to(session), name)
                    self.assertEqual(os.environ["TEMP"], tempfile.tempdir)
                    self.assertTrue(
                        MODULE.DOTNET_COVERAGE_WORK_ROOT.is_relative_to(session)
                    )
                    self.assertTrue(
                        MODULE.CI_DOTNET_EVIDENCE_ROOT.is_relative_to(session)
                    )
                    marker = json.loads(
                        (session / MODULE.TEST_SESSION_MARKER_NAME).read_text(
                            encoding="utf-8"
                        )
                    )
                    self.assertEqual(
                        MODULE.TEST_SESSION_MARKER_SCHEMA_VERSION,
                        marker["schemaVersion"],
                    )
                    self.assertEqual(session.name, marker["sessionId"])
                    self.assertEqual(
                        os.path.normcase(str(root.resolve())), marker["normalizedRoot"]
                    )
                self.assertFalse(session.exists())
                self.assertEqual("prior-temp", os.environ["TEMP"])
                self.assertEqual("prior-tmp", os.environ["TMP"])
                self.assertEqual("prior-tmpdir", os.environ["TMPDIR"])
                self.assertEqual(original_tempdir, tempfile.tempdir)
                self.assertEqual(original_dotnet_work, MODULE.DOTNET_COVERAGE_WORK_ROOT)
                self.assertEqual(original_ci_work, MODULE.CI_DOTNET_EVIDENCE_ROOT)
                self.assertEqual(
                    "keep", (stale / "keep.txt").read_text(encoding="utf-8")
                )

    def test_session_cleanup_restores_every_owner_for_terminal_failures(self) -> None:
        failures = (
            RuntimeError("runtime probe"),
            subprocess.TimeoutExpired(["probe"], 1),
            KeyboardInterrupt(),
        )
        for failure in failures:
            with self.subTest(failure=type(failure).__name__):
                original_dotnet_work = MODULE.DOTNET_COVERAGE_WORK_ROOT
                original_ci_work = MODULE.CI_DOTNET_EVIDENCE_ROOT
                with tempfile.TemporaryDirectory() as temporary:
                    original_tempdir = tempfile.tempdir
                    root = Path(temporary)
                    stale = root / "sessions" / "stale"
                    stale.mkdir(parents=True)
                    (stale / "keep.txt").write_text("keep", encoding="utf-8")
                    with self.verifier_environment(
                        NFC_TEST_AREA_ROOT=str(root),
                        TEMP="prior-temp",
                        TMP="prior-tmp",
                        TMPDIR="prior-tmpdir",
                    ):
                        with self.assertRaises(type(failure)):
                            with MODULE.verification_test_session(
                                internal_lane=False
                            ) as session:
                                raise failure
                        self.assertFalse(session.exists())
                        self.assertEqual("prior-temp", os.environ["TEMP"])
                        self.assertEqual("prior-tmp", os.environ["TMP"])
                        self.assertEqual("prior-tmpdir", os.environ["TMPDIR"])
                        self.assertEqual(original_tempdir, tempfile.tempdir)
                        self.assertEqual(
                            original_dotnet_work, MODULE.DOTNET_COVERAGE_WORK_ROOT
                        )
                        self.assertEqual(
                            original_ci_work, MODULE.CI_DOTNET_EVIDENCE_ROOT
                        )
                        self.assertEqual(
                            "keep", (stale / "keep.txt").read_text(encoding="utf-8")
                        )

    def test_workload_failure_remains_primary_when_session_cleanup_also_fails(
        self,
    ) -> None:
        failures = (
            RuntimeError("workload runtime"),
            subprocess.TimeoutExpired("workload", 1),
            KeyboardInterrupt("workload interrupt"),
        )
        for failure in failures:
            with self.subTest(failure=type(failure).__name__):
                with tempfile.TemporaryDirectory() as temporary:
                    root = Path(temporary)
                    session: Path | None = None
                    with self.verifier_environment(
                        NFC_TEST_AREA_ROOT=str(root),
                        TEMP="prior-temp",
                        TMP="prior-tmp",
                        TMPDIR="prior-tmpdir",
                    ):
                        with (
                            patch.object(
                                MODULE,
                                "cleanup_test_session",
                                side_effect=RuntimeError(
                                    "cleanup failed; exact residue retained"
                                ),
                            ),
                            self.assertRaises(type(failure)) as captured,
                        ):
                            with MODULE.verification_test_session(
                                internal_lane=False
                            ) as session:
                                raise failure

                        self.assertIs(failure, captured.exception)
                        notes = getattr(captured.exception, "__notes__", ())
                        self.assertTrue(
                            any(
                                "cleanup failed; exact residue retained" in note
                                for note in notes
                            )
                        )
                        self.assertEqual("prior-temp", os.environ["TEMP"])
                        self.assertEqual("prior-tmp", os.environ["TMP"])
                        self.assertEqual("prior-tmpdir", os.environ["TMPDIR"])

                    assert session is not None
                    MODULE.cleanup_test_session(
                        MODULE.validate_test_session(root, session)
                    )

    @unittest.skipUnless(sys.platform == "win32", "Windows custody contract")
    def test_custody_close_attempts_all_handles_and_restores_process_state(
        self,
    ) -> None:
        cases = (
            ("workload", RuntimeError("workload primary")),
            ("cleanup", None),
        )
        actual_create = MODULE._create_windows_test_session_child
        actual_close = MODULE._close_windows_handle
        for case, workload_error in cases:
            with self.subTest(case=case), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                cleanup_error = RuntimeError("cleanup primary")
                primary_error = workload_error or cleanup_error
                original_tempdir = tempfile.tempdir
                original_dotnet_work = MODULE.DOTNET_COVERAGE_WORK_ROOT
                original_ci_work = MODULE.CI_DOTNET_EVIDENCE_ROOT
                ownerships: list[MODULE.TestSessionOwnership] = []
                custody_handles: list[int] = []
                close_attempts: list[int] = []
                successfully_closed: set[int] = set()
                session: Path | None = None

                def capture_ownership(*args, **kwargs):
                    ownership = actual_create(*args, **kwargs)
                    custody = ownership.custody
                    assert custody is not None
                    handles = (
                        custody.marker_handle,
                        custody.session_handle,
                        custody.sessions.windows_handle,
                        custody.root.windows_handle,
                    )
                    assert all(handle is not None for handle in handles)
                    ownerships.append(ownership)
                    custody_handles.extend(int(handle) for handle in handles)
                    return ownership

                def fail_first_custody_close(handle: int) -> None:
                    if handle not in custody_handles:
                        actual_close(handle)
                        return
                    close_attempts.append(handle)
                    if handle == custody_handles[0]:
                        raise OSError("first custody close failed")
                    actual_close(handle)
                    successfully_closed.add(handle)

                try:
                    with self.verifier_environment(
                        NFC_TEST_AREA_ROOT=str(root),
                        TEMP="prior-temp",
                        TMP="prior-tmp",
                        TMPDIR="prior-tmpdir",
                    ):
                        with (
                            patch.object(
                                MODULE,
                                "_create_windows_test_session_child",
                                side_effect=capture_ownership,
                            ),
                            patch.object(
                                MODULE,
                                "cleanup_test_session",
                                side_effect=cleanup_error,
                            ),
                            patch.object(
                                MODULE,
                                "_close_windows_handle",
                                side_effect=fail_first_custody_close,
                            ),
                            self.assertRaises(type(primary_error)) as captured,
                        ):
                            with MODULE.verification_test_session(
                                internal_lane=False
                            ) as session:
                                if workload_error is not None:
                                    raise workload_error

                        self.assertIs(primary_error, captured.exception)
                        self.assertEqual(4, len(set(custody_handles)))
                        self.assertEqual(custody_handles, close_attempts)
                        for handle in custody_handles:
                            self.assertEqual(1, close_attempts.count(handle))
                        notes = getattr(captured.exception, "__notes__", ())
                        self.assertTrue(
                            any("first custody close failed" in note for note in notes)
                        )
                        if workload_error is not None:
                            self.assertTrue(
                                any("cleanup primary" in note for note in notes)
                            )
                        self.assertEqual("prior-temp", os.environ["TEMP"])
                        self.assertEqual("prior-tmp", os.environ["TMP"])
                        self.assertEqual("prior-tmpdir", os.environ["TMPDIR"])
                        self.assertEqual(original_tempdir, tempfile.tempdir)
                        self.assertEqual(
                            original_dotnet_work, MODULE.DOTNET_COVERAGE_WORK_ROOT
                        )
                        self.assertEqual(
                            original_ci_work, MODULE.CI_DOTNET_EVIDENCE_ROOT
                        )
                finally:
                    tempfile.tempdir = original_tempdir
                    MODULE.DOTNET_COVERAGE_WORK_ROOT = original_dotnet_work
                    MODULE.CI_DOTNET_EVIDENCE_ROOT = original_ci_work
                    for handle in custody_handles:
                        if handle not in successfully_closed:
                            actual_close(handle)
                    if session is not None and session.exists():
                        MODULE.cleanup_test_session(
                            MODULE.validate_test_session(root, session)
                        )

                self.assertEqual(1, len(ownerships))

    def test_cleanup_rejects_a_descendant_reparse_and_preserves_other_roots(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            stale = root / "sessions" / "stale"
            stale.mkdir(parents=True)
            (stale / "keep.txt").write_text("keep", encoding="utf-8")
            coverage = root / "coverage-final"
            upload = root / "upload-final"
            coverage.mkdir()
            upload.mkdir()
            (coverage / "sentinel").write_text("coverage", encoding="utf-8")
            (upload / "sentinel").write_text("upload", encoding="utf-8")
            actual_is_reparse = MODULE.is_reparse_point
            descendant: Path | None = None
            with (
                self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)),
                patch.object(MODULE, "COVERAGE_ROOT", coverage),
                patch.object(MODULE, "CI_DOTNET_UPLOAD_ROOT", upload),
                patch.object(
                    MODULE,
                    "is_reparse_point",
                    side_effect=lambda path: (
                        path == descendant or actual_is_reparse(path)
                    ),
                ),
                self.assertRaisesRegex(RuntimeError, "reparse"),
            ):
                with MODULE.verification_test_session(internal_lane=False) as session:
                    descendant = session / "descendant"
                    descendant.mkdir()

            self.assertTrue(session.is_dir())
            assert descendant is not None
            self.assertTrue(descendant.is_dir())
            self.assertEqual("keep", (stale / "keep.txt").read_text(encoding="utf-8"))
            self.assertEqual(
                "coverage", (coverage / "sentinel").read_text(encoding="utf-8")
            )
            self.assertEqual(
                "upload", (upload / "sentinel").read_text(encoding="utf-8")
            )

    def test_workload_custody_blocks_session_identity_replacement(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            with self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)):
                with MODULE.verification_test_session(internal_lane=False) as session:
                    original = session.with_name(f"{session.name}-original")
                    with self.assertRaises(OSError):
                        session.rename(original)

            self.assertFalse(original.exists())
            self.assertFalse(session.exists())

    def test_workload_custody_blocks_marker_identity_replacement_with_identical_bytes(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            with self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)):
                with MODULE.verification_test_session(internal_lane=False) as session:
                    marker = session / MODULE.TEST_SESSION_MARKER_NAME
                    original = session / "original-marker"
                    with self.assertRaises(OSError):
                        marker.replace(original)

            self.assertFalse(original.exists())
            self.assertFalse(marker.exists())

    def test_cleanup_rejects_descendant_identity_drift_before_deletion(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            drift = False
            real_identity = MODULE.filesystem_identity

            def observed_identity(path: Path):
                identity = real_identity(path)
                if drift and path.name == "race.txt":
                    return (identity[0], identity[1] + 1)
                return identity

            with (
                self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)),
                patch.object(
                    MODULE, "filesystem_identity", side_effect=observed_identity
                ),
                self.assertRaisesRegex(RuntimeError, "identity"),
            ):
                with MODULE.verification_test_session(internal_lane=False) as session:
                    raced = session / "race.txt"
                    raced.write_text("race", encoding="utf-8")
                    drift = True

            self.assertTrue(session.is_dir())
            self.assertTrue(raced.is_file())

    def test_internal_lane_inherits_the_exact_parent_session_and_never_cleans_it(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            with self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)):
                with MODULE.verification_test_session(internal_lane=False) as parent:
                    marker = parent / MODULE.TEST_SESSION_MARKER_NAME
                    with MODULE.verification_test_session(
                        internal_lane=True
                    ) as inherited:
                        self.assertEqual(parent, inherited)
                    self.assertTrue(parent.is_dir())
                    self.assertTrue(marker.is_file())

    def test_isolated_and_dotnet_descendants_receive_the_exact_session_environment(
        self,
    ) -> None:
        scratch_names = (
            "TEMP",
            "TMP",
            "TMPDIR",
            "DOTNET_BUNDLE_EXTRACT_BASE_DIR",
            "RUFF_CACHE_DIR",
            "PYTHONPYCACHEPREFIX",
        )
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            with self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)):
                with (
                    MODULE.verification_test_session(internal_lane=False) as parent,
                    patch.object(MODULE, "run") as run_command,
                ):
                    MODULE.run_isolated_lane("structure", parent / "lane.log")
                    isolated_environment = run_command.call_args.kwargs["environment"]
                    dotnet_environment = MODULE.dotnet_batch_environment()
                    for environment in (isolated_environment, dotnet_environment):
                        self.assertEqual(
                            str(parent),
                            environment[MODULE.TEST_SESSION_ENVIRONMENT_VARIABLE],
                        )
                        for name in scratch_names:
                            value = Path(environment[name])
                            self.assertTrue(value.is_relative_to(parent), name)
                    with MODULE.verification_test_session(
                        internal_lane=True
                    ) as inherited:
                        self.assertEqual(parent, inherited)
                    self.assertTrue(parent.is_dir())

    def test_dotnet_batch_environment_overwrites_repository_root_without_parent_mutation(
        self,
    ) -> None:
        variable = MODULE.TEST_REPOSITORY_ROOT_ENVIRONMENT_VARIABLE
        with patch.dict(
            os.environ,
            {variable: str(Path("Z:/inherited-wrong-repository"))},
            clear=False,
        ):
            parent_environment = os.environ.copy()

            child_environment = MODULE.dotnet_batch_environment()

            self.assertEqual(str(MODULE.ROOT), child_environment[variable])
            self.assertEqual(parent_environment, dict(os.environ))

    def test_repository_script_descendant_can_run_nested_main_under_parent_session(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            with self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)):
                with MODULE.verification_test_session(internal_lane=False):
                    result = subprocess.run(
                        [
                            sys.executable,
                            "-m",
                            "unittest",
                            (
                                "tests.scripts.test_verify_orchestration."
                                "VerifyOrchestrationTests."
                                "test_public_lane_rejects_the_parent_owned_marker"
                            ),
                        ],
                        cwd=MODULE.ROOT,
                        text=True,
                        capture_output=True,
                        check=False,
                    )
            self.assertEqual(0, result.returncode, result.stdout + result.stderr)

    def test_cleanup_refuses_a_marker_mismatch_but_restores_process_state(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            original_tempdir = tempfile.tempdir
            root = Path(temporary)
            with self.verifier_environment(
                NFC_TEST_AREA_ROOT=str(root), TEMP="prior-temp"
            ):
                with self.assertRaisesRegex(RuntimeError, "marker"):
                    with MODULE.verification_test_session(
                        internal_lane=False
                    ) as session:
                        (session / MODULE.TEST_SESSION_MARKER_NAME).write_text(
                            "tampered\n", encoding="utf-8"
                        )
                self.assertTrue(session.is_dir())
                self.assertEqual("prior-temp", os.environ["TEMP"])
                self.assertEqual(original_tempdir, tempfile.tempdir)

    def test_python_verification_pins_pytest_base_and_cache_to_the_session(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            commands: list[list[str]] = []
            with self.verifier_environment(NFC_TEST_AREA_ROOT=str(root)):
                with (
                    MODULE.verification_test_session(internal_lane=False) as session,
                    patch.object(MODULE, "require_python_modules"),
                    patch.object(MODULE, "require_python_distribution_versions"),
                    patch.object(
                        MODULE,
                        "load_baseline",
                        return_value={
                            "collection": {
                                "python": {
                                    "coveragePyVersion": "1",
                                    "pytestCovVersion": "1",
                                }
                            }
                        },
                    ),
                    patch.object(
                        MODULE,
                        "reset_coverage_directory",
                        return_value=MODULE.COVERAGE_ROOT / "python",
                    ),
                    patch.object(
                        MODULE,
                        "run",
                        side_effect=lambda command, **_kwargs: commands.append(command),
                    ),
                    patch.object(MODULE, "verify_coverage"),
                ):
                    MODULE.verify_python()

            pytest_command = next(
                command for command in commands if "pytest" in command
            )
            self.assertIn(f"--basetemp={session / 'pytest' / 'base'}", pytest_command)
            self.assertIn(
                f"cache_dir={session / 'pytest' / 'cache'}",
                pytest_command,
            )

    def test_parser_rejects_public_option_abbreviations(self) -> None:
        for arguments in (
            ["--job=3"],
            ["--lane-timeout=300"],
        ):
            with self.subTest(arguments=arguments):
                with contextlib.redirect_stderr(io.StringIO()):
                    with self.assertRaises(SystemExit):
                        MODULE.parse_args(arguments)

    def test_internal_lane_rejects_public_gate_flags(self) -> None:
        with (
            patch.object(
                sys,
                "argv",
                [str(SCRIPT), "--all", "--internal-lane", "structure"],
            ),
            patch.dict(
                os.environ,
                {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: "1"},
            ),
            self.assertRaisesRegex(SystemExit, "--internal-lane cannot be combined"),
        ):
            MODULE.main()

    def test_internal_lane_requires_the_parent_owned_marker(self) -> None:
        with (
            patch.object(
                sys,
                "argv",
                [str(SCRIPT), "--internal-lane", "structure"],
            ),
            patch.dict(
                os.environ,
                {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: ""},
            ),
            self.assertRaisesRegex(
                SystemExit, "--internal-lane requires a parent-owned process"
            ),
        ):
            MODULE.main()

    def test_public_lane_rejects_the_parent_owned_marker(self) -> None:
        with (
            patch.object(sys, "argv", [str(SCRIPT), "--structure-only"]),
            patch.dict(
                os.environ,
                {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: "1"},
            ),
            patch.object(MODULE, "run_selected_lanes") as run_selected,
            self.nested_public_verifier_invocation(),
            self.assertRaisesRegex(
                SystemExit, "process marker is reserved for --internal-lane"
            ),
        ):
            MODULE.main()

        run_selected.assert_not_called()

    def test_internal_lane_rejects_explicit_default_jobs(self) -> None:
        with (
            patch.object(
                sys,
                "argv",
                [
                    str(SCRIPT),
                    "--internal-lane",
                    "structure",
                    "--jobs",
                    str(MODULE.DEFAULT_VERIFY_JOBS),
                ],
            ),
            patch.dict(
                os.environ,
                {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: "1"},
            ),
            self.assertRaisesRegex(SystemExit, "--internal-lane cannot be combined"),
        ):
            MODULE.main()

    def test_internal_lane_rejects_explicit_default_lane_timeout(self) -> None:
        with (
            patch.object(
                sys,
                "argv",
                [
                    str(SCRIPT),
                    "--internal-lane",
                    "structure",
                    (f"--lane-timeout-seconds={MODULE.DEFAULT_LANE_TIMEOUT_SECONDS}"),
                ],
            ),
            patch.dict(
                os.environ,
                {MODULE.INTERNAL_LANE_ENVIRONMENT_VARIABLE: "1"},
            ),
            self.assertRaisesRegex(SystemExit, "--internal-lane cannot be combined"),
        ):
            MODULE.main()


if __name__ == "__main__":
    unittest.main()
