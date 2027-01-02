"""Decision 191 behavior through the real shard and aggregate, with a fake runner."""

from contextlib import ExitStack, contextmanager, nullcontext, redirect_stdout
import io
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest
from unittest.mock import patch

from tests.scripts import test_verify_orchestration as fixtures

MODULE = fixtures.MODULE


class CiFailureDetailsTests(unittest.TestCase):
    def write_trx(self, path, failures, *, passed=True):
        identities = tuple(failures) + (("Probe.Tests.Passed",) if passed else ())
        fixtures.VerifyOrchestrationTests().write_ci_trx(
            path,
            total=len(identities),
            skipped=0,
            identities=identities,
            outcomes=("Failed",) * len(failures) + (("Passed",) if passed else ()),
        )
        tree = MODULE.ET.parse(path)
        for result in tree.findall(".//{*}UnitTestResult"):
            output = MODULE.ET.SubElement(result, "Output")
            MODULE.ET.SubElement(output, "StdOut").text = "DO NOT REPORT STDOUT"
            info = MODULE.ET.SubElement(output, "ErrorInfo")
            message, stack = failures.get(
                result.get("testName"), ("DO NOT REPORT PASSED", "passed stack")
            )
            MODULE.ET.SubElement(info, "Message").text = message
            MODULE.ET.SubElement(info, "StackTrace").text = stack
        # Preserve CR in XML text, instead of XML's literal-CR normalization.
        path.write_bytes(MODULE.ET.tostring(tree.getroot()).replace(b"\r", b"&#13;"))

    def test_existing_outcome_parser_carries_only_failed_result_text(self):
        with tempfile.TemporaryDirectory() as temporary:
            path = Path(temporary) / "test-results.trx"
            self.write_trx(path, {"Probe.Tests.Case(value: 1)": ("failure", "frame")})
            before = MODULE.parse_trx_test_outcomes(path, preserve_case_identity=True)
            details = []
            after = MODULE.parse_trx_test_outcomes(
                path, preserve_case_identity=True, failed_results=details
            )
            self.assertEqual(before, after)
            self.assertEqual({"Probe.Tests.Case(value: 1)": 1}, after["Failed"])
            self.assertEqual({"Probe.Tests.Passed": 1}, after["Passed"])
            self.assertEqual(
                [("Probe.Tests.Case(value: 1)", "failure", "frame")],
                [(item.identity, item.message, item.stack_trace) for item in details],
            )

    def test_message_and_stack_are_bounded_escaped_and_summary_sanitized(self):
        message = "failure 100%\r\n::error::injected\n```message " + "x" * 1600
        stack = "frame 100%\r\n::warning::stack\n```frame\n" + "\n".join(
            f"frame-{index:02d}" for index in range(20)
        )
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            trx = root / "test-results.trx"
            summary_path = root / "summary.md"
            self.write_trx(trx, {"Probe.Tests.Failed": (message, stack)})
            console = io.StringIO()
            with (
                redirect_stdout(console),
                patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": str(summary_path)}),
            ):
                MODULE.report_ci_test_failure_details(
                    "shard core", [("Project", "attempt-1", trx)]
                )
            log = console.getvalue()
            summary = summary_path.read_text(encoding="utf-8")
            self.assertIn(
                "::notice title=Failed test::Project Probe.Tests.Failed", log
            )
            self.assertIn("failure 100%25%0D%0A::error::injected%0A```message", log)
            self.assertIn("frame 100%25%0D%0A::warning::stack%0A```frame", log)
            self.assertNotIn("\r", log)
            self.assertNotIn("\n::error::", log)
            self.assertEqual(1, len(log.splitlines()))
            decoded = log.replace("%0D", "\r").replace("%0A", "\n").replace("%25", "%")
            logged_message = decoded.split("Message:\n", 1)[1].split(
                "\nStack trace:", 1
            )[0]
            self.assertEqual(1500, len(logged_message))
            for output in (log, summary):
                self.assertIn("[truncated]", output)
                self.assertIn("frame-11", output)
                self.assertNotIn("frame-12", output)
                self.assertNotIn("DO NOT REPORT", output)
                self.assertNotIn("passed stack", output)
            summary_message = summary.split("Message:\n", 1)[1].split(
                "\nStack trace:", 1
            )[0]
            self.assertLessEqual(len(summary_message), 1500)
            self.assertEqual(2, summary.count("```"))
            self.assertIn("'''message", summary)
            self.assertIn("'''frame", summary)

    def test_twenty_identity_cap_keeps_both_attempts_of_each_failure(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            first, retry = root / "first.trx", root / "retry.trx"
            failures = {
                f"Probe.Tests.Case{index:02d}": (f"original-{index:02d}", "frame")
                for index in range(21)
            }
            self.write_trx(first, failures)
            self.write_trx(
                retry, {"Probe.Tests.Case00": ("retry failure", "retry frame")}
            )
            console = io.StringIO()
            with (
                redirect_stdout(console),
                patch.dict(
                    os.environ, {"GITHUB_STEP_SUMMARY": str(root / "summary.md")}
                ),
            ):
                MODULE.report_ci_test_failure_details(
                    "shard core",
                    [("Project", "attempt-1", first), ("Project", "attempt-2", retry)],
                )
            for output in (console.getvalue(), (root / "summary.md").read_text()):
                self.assertIn("Probe.Tests.Case19", output)
                self.assertNotIn("Probe.Tests.Case20", output)
                self.assertIn("original-00", output)
                self.assertIn("retry failure", output)
                self.assertIn("retry frame", output)
                self.assertIn(
                    "... 1 more failed identities in the TRX [truncated]", output
                )
            self.assertEqual(
                21, console.getvalue().count("::notice title=Failed test::")
            )

    def test_missing_invalid_or_passing_trx_adds_no_diagnostics(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            invalid, passed = root / "invalid.trx", root / "passed.trx"
            unknown_encoding = root / "unknown-encoding.trx"
            invalid.write_text("<broken", encoding="utf-8")
            unknown_encoding.write_text(
                '<?xml version="1.0" encoding="not-a-real-encoding"?><TestRun/>',
                encoding="utf-8",
            )
            self.write_trx(passed, {})
            console = io.StringIO()
            summary = root / "summary.md"
            with (
                redirect_stdout(console),
                patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": str(summary)}),
            ):
                MODULE.report_ci_test_failure_details(
                    "aggregate",
                    [
                        ("Project", "attempt-1", path)
                        for path in (
                            root / "missing.trx", invalid, unknown_encoding, passed
                        )
                    ],
                )
            self.assertEqual("", console.getvalue())
            self.assertFalse(summary.exists())

    def test_resolved_placeholder_identity_and_missing_errorinfo_remain_reportable(
        self,
    ):
        with tempfile.TemporaryDirectory() as temporary:
            path = Path(temporary) / "test-results.trx"
            self.write_trx(path, {"Probe.Tests.Case(value: 1)": ("failure", "frame")})
            tree = MODULE.ET.parse(path)
            failed = tree.find(".//{*}UnitTestResult")
            failed.set("testName", "<unknown test ID " + "a" * 64 + ">")
            failed.set("testId", "case-1")
            failed.remove(failed.find("{*}Output"))
            definitions = MODULE.ET.SubElement(tree.getroot(), "TestDefinitions")
            MODULE.ET.SubElement(
                definitions, "UnitTest", id="case-1", name="Probe.Tests.Case(value: 1)"
            )
            tree.write(path, encoding="utf-8")
            before = MODULE.parse_trx_test_outcomes(path)
            details = []
            self.assertEqual(
                before, MODULE.parse_trx_test_outcomes(path, failed_results=details)
            )
            self.assertEqual(
                ("Probe.Tests.Case", "", ""),
                (details[0].identity, details[0].message, details[0].stack_trace),
            )
            console = io.StringIO()
            with (
                redirect_stdout(console),
                patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": ""}),
            ):
                MODULE.report_ci_test_failure_details(
                    "shard core", [("Project", "attempt-1", path)]
                )
            self.assertIn("Probe.Tests.Case(value: 1)", console.getvalue())
            self.assertIn("(no message in TRX)", console.getvalue())
            self.assertIn("(no stack trace in TRX)", console.getvalue())

    def test_exact_message_and_stack_limits_do_not_truncate(self):
        with tempfile.TemporaryDirectory() as temporary:
            path = Path(temporary) / "test-results.trx"
            self.write_trx(
                path,
                {
                    "Probe.Tests.Case": (
                        "x" * 1500,
                        "\r\n".join(f"frame-{index}" for index in range(15)),
                    )
                },
            )
            console = io.StringIO()
            with (
                redirect_stdout(console),
                patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": ""}),
            ):
                MODULE.report_ci_test_failure_details(
                    "shard core", [("Project", "attempt-1", path)]
                )
            self.assertNotIn("[truncated]", console.getvalue())
            self.assertIn("x" * 1500, console.getvalue())
            self.assertIn("frame-13%0D%0Aframe-14", console.getvalue())

    def test_duplicate_results_do_not_multiply_details_and_projects_have_distinct_identities(
        self,
    ):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            path = root / "test-results.trx"
            self.write_trx(path, {"Probe.Tests.Case": ("original", "frame")})
            tree = MODULE.ET.parse(path)
            results = tree.find("{*}Results")
            duplicate = MODULE.ET.fromstring(MODULE.ET.tostring(results[0]))
            duplicate.find("{*}Output/{*}ErrorInfo/{*}Message").text = "duplicate"
            results.append(duplicate)
            tree.write(path, encoding="utf-8")
            details = []
            outcomes = MODULE.parse_trx_test_outcomes(path, failed_results=details)
            self.assertEqual(2, outcomes["Failed"]["Probe.Tests.Case"])
            self.assertEqual(2, len(details))
            console = io.StringIO()
            with (
                redirect_stdout(console),
                patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": ""}),
            ):
                MODULE.report_ci_test_failure_details(
                    "aggregate",
                    [("First", "attempt-1", path), ("Second", "attempt-1", path)],
                )
            self.assertEqual(
                2, console.getvalue().count("::notice title=Failed test::")
            )
            self.assertIn("First Probe.Tests.Case", console.getvalue())
            self.assertIn("Second Probe.Tests.Case", console.getvalue())
            self.assertNotIn("duplicate", console.getvalue())

    def test_scrub_on_a_first_run_drops_output_and_keeps_names_and_outcomes(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            trx, log = root / "test-results.trx", root / "attempt.log"
            coverage = root / "coverage.json"
            self.write_trx(trx, {"Probe.Tests.Case(value: 1)": ("SECRET message", "SECRET frame")})
            log.write_text("SECRET console", encoding="utf-8")
            coverage.write_text("{}", encoding="utf-8")
            outcomes = MODULE.parse_trx_test_outcomes(trx, preserve_case_identity=True)

            published = MODULE.scrub_ci_test_output(
                [trx, log, coverage], keep_messages=False
            )

            self.assertEqual([trx, log, coverage], published)
            self.assertEqual(
                outcomes, MODULE.parse_trx_test_outcomes(trx, preserve_case_identity=True)
            )
            for leaked in ("SECRET", "DO NOT REPORT", "<Output"):
                self.assertNotIn(leaked, trx.read_text(encoding="utf-8"))
            self.assertEqual("Test output scrubbed.\n", log.read_text(encoding="utf-8"))
            self.assertEqual("{}", coverage.read_text(encoding="utf-8"))

    def test_scrub_on_a_rerun_keeps_messages_without_bytes(self):
        dumps = (
            "Expected: [0, 1, 254, \u00b7\u00b7\u00b7] Actual: [0x1A, 0x2B]",
            "raw 0A 1B 2C 3D 4E 5F 60 71",
            "raw 0A-1B-2C-3D-4E-5F-60-71",
            "raw 0x0A, 0x1B, 0x2C, 0x3D",
            "hex " + "AB" * 24,
        )
        digests = ("c" * 64, "d" * 40)
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            trx, log = root / "test-results.trx", root / "attempt.log"
            message = "\n".join((*dumps, *digests, "offset 4096"))
            self.write_trx(trx, {"Probe.Tests.Case": (message, "frame at Probe")})
            tree = MODULE.ET.parse(trx)
            namespace = "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"
            output = tree.find(".//{*}UnitTestResult/{*}Output")
            MODULE.ET.SubElement(output, namespace + "StdOut").text = "SECRET stdout"
            info = MODULE.ET.SubElement(tree.find("{*}ResultSummary"), namespace + "RunInfos")
            MODULE.ET.SubElement(info, namespace + "Text").text = "SECRET run text"
            tree.write(trx, encoding="utf-8")
            log.write_text("SECRET console", encoding="utf-8")

            MODULE.scrub_ci_test_output([trx, log], keep_messages=True)

            text = trx.read_text(encoding="utf-8")
            for leaked in (
                "254", "0x1A", "0A 1B", "0A-1B", "0x2C", "ABAB", *digests,
                "SECRET", "RunInfos",
            ):
                self.assertNotIn(leaked, text)
            for kept in ("[bytes removed]", "offset 4096", "frame at Probe"):
                self.assertIn(kept, text)
            self.assertEqual("Test output scrubbed.\n", log.read_text(encoding="utf-8"))

    def test_scrub_does_not_publish_an_unreadable_trx(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            invalid, unknown = root / "invalid.trx", root / "unknown-encoding.trx"
            invalid.write_text("<broken SECRET", encoding="utf-8")
            unknown.write_text(
                '<?xml version="1.0" encoding="not-a-real-encoding"?><TestRun/>',
                encoding="utf-8",
            )
            for keep_messages in (False, True):
                self.assertEqual(
                    [],
                    MODULE.scrub_ci_test_output(
                        [invalid, unknown], keep_messages=keep_messages
                    ),
                )

    def test_failure_kinds_name_the_type_and_never_the_message(self):
        with tempfile.TemporaryDirectory() as temporary:
            path = Path(temporary) / "test-results.trx"
            self.write_trx(
                path,
                {
                    "Probe.Tests.Thrown(value: 1)": (
                        "System.InvalidOperationException : SECRET", "frame"
                    ),
                    "Probe.Tests.Asserted": ("Assert.Equal() Failure: SECRET", "frame"),
                    "Probe.Tests.Plain": ("SECRET custom message", "frame"),
                },
            )
            self.assertEqual(
                {
                    "Probe.Tests.Thrown": ["System.InvalidOperationException"],
                    "Probe.Tests.Asserted": ["Assert.Equal"],
                },
                MODULE.collect_ci_failure_kinds([path]),
            )

    def test_flaky_warning_keeps_existing_workflow_escaping(self):
        console = io.StringIO()
        with (
            redirect_stdout(console),
            patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": ""}),
        ):
            MODULE.report_ci_flaky_tests(
                "shard core",
                [
                    {
                        "project": "Project%\r\n::error::data",
                        "fullyQualifiedName": "Probe.Tests.Case",
                    }
                ],
            )
        self.assertTrue(
            console.getvalue().startswith(
                "::warning title=Flaky test::Project%25%0D%0A::error::data Probe.Tests.Case\n"
            )
        )

    def test_flaky_test_names_its_failure_kind_file_and_line_only(self):
        console = io.StringIO()
        flaky = [{"project": "Project", "fullyQualifiedName": "Probe.Tests.Case"}]
        with redirect_stdout(console), patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": ""}):
            MODULE.report_ci_flaky_tests(
                "shard core", flaky, {"Probe.Tests.Case": ["Assert.Equal"]},
                {"Probe.Tests.Case": ["CaseTests.cs:42"]},
            )
        self.assertIn("Project: Probe.Tests.Case (Assert.Equal, CaseTests.cs:42)", console.getvalue())

    def test_failure_location_keeps_the_file_name_and_line(self):
        for stack, expected in (
            ("   at A.B() in /home/runner/work/repo name/tests/CaseTests.cs:line 42\n", ("CaseTests.cs", "42")),
            ("   at A.B() in C:\\repo\\tests\\Case.Part.cs:line 7\r\n   at C.D()", ("Case.Part.cs", "7")),
            ("   at Xunit.Assert.Equal()\n", None),
        ):
            found = MODULE.CI_FAILURE_LOCATION_PATTERN.search(stack)
            self.assertEqual(expected, None if found is None else (found[1], found[2]))


class CiDotnetRetryTests(unittest.TestCase):
    def setUp(self):
        # The fake Bootstrap discovery lists neither the private-reference tests nor the
        # NT51925 Golden tests, so both approved skip groups are emptied here.
        for name in ("PRIVATE_REFERENCE_BOOTSTRAP_SKIPS", "MIRROR_GOLDEN_BOOTSTRAP_SKIPS"):
            skips = patch.object(MODULE, name, ())
            skips.start()
            self.addCleanup(skips.stop)

    @contextmanager
    def shard(
        self,
        scenario,
        *,
        bug_text="Probe.Tests.Case1",
        run_attempt=1,
        sequence_xml="<TestSequence />",
    ):
        fixture = fixtures.VerifyOrchestrationTests()
        partitioned = scenario.startswith("partition")
        ui_partition = scenario.startswith("partition-ui")
        shard_name = "ui-part1" if ui_partition else "bootstrap-group06" if partitioned else "core"
        project = MODULE.CiDotnetProject(
            "tests/NvtFwCombiner.Domain.Tests/NvtFwCombiner.Domain.Tests.csproj"
        )
        golden = MODULE.CiDotnetProject(
            "tests/NvtFwCombiner.GoldenRegression.Tests/NvtFwCombiner.GoldenRegression.Tests.csproj"
        )
        if scenario in {"golden", "golden-forged"}:
            project = golden
        if partitioned:
            project = MODULE.CI_DOTNET_SHARDS[shard_name][0]
        projects = (project,) if project == golden or partitioned else (project, golden)
        with tempfile.TemporaryDirectory() as temporary, ExitStack() as stack:
            root = Path(temporary)
            output = root / "output"
            output.mkdir()
            for item in projects:
                (output / f"{item.name}.dll").write_bytes(b"test assembly")
            if bug_text is not None:
                bug = root / "docs/handoff/bugs/BUG-probe.md"
                bug.parent.mkdir(parents=True)
                bug.write_text(bug_text, encoding="utf-8")
            commands = []
            attempts = []

            def fake_run(command, **kwargs):
                commands.append(command)
                companion = (
                    any(str(arg).endswith(f"{golden.name}.dll") for arg in command)
                    and project != golden
                )
                active_scenario = "green" if companion or partitioned else scenario
                partition_cases = fixture.ci_ui_cases() if ui_partition else fixture.ci_bootstrap_cases()
                if scenario == "partition-new-class":
                    partition_cases = (*partition_cases, MODULE.CI_BOOTSTRAP_COMPARISON + "+Group09.NewCase")
                log = Path(kwargs["log_path"])
                log.parent.mkdir(parents=True, exist_ok=True)
                with log.open("a", encoding="utf-8") as stream:
                    stream.write("retained command output\n")
                if "build" in command and active_scenario == "build":
                    raise subprocess.CalledProcessError(1, command)
                if "--ListTests" in command:
                    if partitioned:
                        expression = next(
                            (argument.split(":", 1)[1] for argument in command if argument.startswith("--TestCaseFilter:")),
                            None,
                        )
                        cases = tuple(
                            case for case in partition_cases
                            if expression is None or fixture.partition_filter_selects(expression, case)
                        )
                        if expression is not None and scenario in {"partition-empty", "partition-ui-empty"}:
                            cases = ()
                        fixture.write_vstest_discovery(log, cases)
                        return
                    fixture.write_vstest_discovery(
                        log,
                        (
                            "Probe.Tests.Case0",
                            "Probe.Tests.Case1(value: 1)",
                            "Probe.Tests.Case1(value: 2)",
                        )
                        if active_scenario in {"theory", "missing-theory"}
                        else (21 if active_scenario == "too-many" else 20)
                        if active_scenario in {"too-many", "twenty"} and not companion
                        else 3,
                    )
                    if active_scenario == "discovery":
                        raise subprocess.CalledProcessError(1, command)
                elif "--ListFullyQualifiedTests" in command:
                    target = Path(next(argument.split(":", 1)[1] for argument in command if argument.startswith("--ListTestsTargetPath:")))
                    expression = next((argument.split(":", 1)[1] for argument in command if argument.startswith("--TestCaseFilter:")), None)
                    target.write_text("\n".join(MODULE.canonical_vstest_identity(case) for case in partition_cases if expression is None or fixture.partition_filter_selects(expression, case)), encoding="utf-8")
                elif command[1] == "vstest":
                    results = Path(
                        next(
                            value.split(":", 1)[1]
                            for value in command
                            if value.startswith("--ResultsDirectory:")
                        )
                    )
                    if not companion:
                        attempts.append(results)
                    retry = not companion and len(attempts) == 2
                    if active_scenario == "retry-launch-error" and retry:
                        raise OSError("synthetic runner launch failure")
                    identities = (
                        ("Probe.Tests.Case1",)
                        if retry
                        else (
                            "Probe.Tests.Case0",
                            "Probe.Tests.Case1",
                            "Probe.Tests.Case2",
                        )
                    )
                    if active_scenario in {"theory", "missing-theory"}:
                        identities = (
                            (
                                "Probe.Tests.Case1(value: 1)",
                                "Probe.Tests.Case1(value: 2)",
                            )
                            if retry
                            else (
                                "Probe.Tests.Case0",
                                "Probe.Tests.Case1(value: 1)",
                                "Probe.Tests.Case1(value: 2)",
                            )
                        )
                        if retry and active_scenario == "missing-theory":
                            identities = identities[:1]
                    outcomes = ("Passed",) * len(identities)
                    if active_scenario != "green" and (
                        not retry or active_scenario == "twice"
                    ):
                        outcomes = (
                            ("Failed",) if retry else ("Passed", "Failed", "Passed")
                        )
                    if retry and active_scenario == "extra":
                        identities = ("Probe.Tests.Case1", "Probe.Tests.Case0")
                        outcomes = ("Passed", "Passed")
                    if active_scenario == "partial-recovery":
                        identities = (
                            ("Probe.Tests.Case1", "Probe.Tests.Case2")
                            if retry
                            else identities
                        )
                        outcomes = (
                            ("Passed", "Failed")
                            if retry
                            else ("Passed", "Failed", "Failed")
                        )
                    if active_scenario in {"too-many", "twenty"} and not companion:
                        count = 21 if active_scenario == "too-many" else 20
                        identities = tuple(f"Probe.Tests.Case{i}" for i in range(count))
                        outcomes = ("Passed" if retry else "Failed",) * count
                    if companion:
                        identities = tuple(f"Probe.Tests.Case{i}" for i in range(3))
                        outcomes = ("Passed",) * 3
                    if partitioned:
                        expression = MODULE.ci_dotnet_filter(shard_name)
                        if not retry and f"--TestCaseFilter:{expression}" not in command:
                            raise AssertionError("Partition execution omitted its declared filter")
                        identities = tuple(case for case in partition_cases if fixture.partition_filter_selects(expression, case))
                        if scenario in {"partition-leaked", "partition-ui-leaked"}:
                            identities = partition_cases
                        outcomes = ("Passed",) * len(identities)
                        if scenario == "partition-ui-retry" and not retry:
                            outcomes = ("Failed", *("Passed" for _ in identities[1:]))
                    fixture.write_ci_trx(
                        results / "test-results.trx",
                        total=len(identities),
                        skipped=0,
                        identities=identities,
                        outcomes=outcomes,
                    )
                    # Real TRX TestMethod metadata, not display-name filter inference.
                    tree = MODULE.ET.parse(results / "test-results.trx")
                    tree.find(".//{*}ResultSummary").set(
                        "outcome", "Failed" if "Failed" in outcomes else "Completed"
                    )
                    if "Failed" in outcomes:
                        summary = tree.find(".//{*}ResultSummary")
                        namespace = (
                            "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"
                        )
                        infos = MODULE.ET.SubElement(summary, namespace + "RunInfos")
                        for identity, outcome in zip(identities, outcomes, strict=True):
                            if outcome == "Failed":
                                info = MODULE.ET.SubElement(
                                    infos, namespace + "RunInfo", outcome="Error"
                                )
                                MODULE.ET.SubElement(
                                    info, namespace + "Text"
                                ).text = (
                                    f"[xUnit.net 00:00:01.45]     {identity} [FAIL]"
                                )
                        if active_scenario in {"unknown-error", "unmatched-error"}:
                            info = MODULE.ET.SubElement(
                                infos, namespace + "RunInfo", outcome="Error"
                            )
                            MODULE.ET.SubElement(info, namespace + "Text").text = (
                                "adapter discovery failed"
                                if active_scenario == "unknown-error"
                                else "[xUnit.net 00:00:01.45]     Probe.Tests.Unknown [FAIL]"
                            )
                        counters = summary.find("{*}Counters")
                        for name in (
                            "error",
                            "aborted",
                            "timeout",
                            "disconnected",
                            "notRunnable",
                            "inconclusive",
                        ):
                            counters.set(name, "0")
                        if active_scenario == "platform-error":
                            counters.set("error", "1")
                    if active_scenario == "aborted" and not retry:
                        tree.find(".//{*}ResultSummary").set("outcome", "Aborted")
                    ns = "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"
                    definitions = MODULE.ET.SubElement(
                        tree.getroot(), ns + "TestDefinitions"
                    )
                    for index, result in enumerate(
                        tree.findall(".//{*}UnitTestResult")
                    ):
                        identity = identities[index]
                        output = MODULE.ET.SubElement(result, ns + "Output")
                        info = MODULE.ET.SubElement(output, ns + "ErrorInfo")
                        MODULE.ET.SubElement(info, ns + "Message").text = (
                            f"attempt-{2 if retry else 1} failure for {identity}"
                            if result.get("outcome") == "Failed"
                            else "DO NOT REPORT PASSED"
                        )
                        MODULE.ET.SubElement(
                            info, ns + "StackTrace"
                        ).text = "at Probe.Tests.Run() in /repo/tests/ProbeTests.cs:line 12\n at Runner.Main()"
                        result.set("testId", str(index))
                        definition = MODULE.ET.SubElement(
                            definitions, ns + "UnitTest", id=str(index), name=identity
                        )
                        cls, name = identity.split("(", 1)[0].rsplit(".", 1)
                        MODULE.ET.SubElement(
                            definition, ns + "TestMethod", className=cls, name=name
                        )
                    if active_scenario == "incomplete" and not retry:
                        tree.getroot().find(ns + "Results").remove(
                            tree.findall(".//{*}UnitTestResult")[-1]
                        )
                    tree.write(
                        results / "test-results.trx",
                        encoding="utf-8",
                        xml_declaration=True,
                    )
                    if "--Collect:XPlat Code Coverage" in command:
                        fixture.write_ci_coverage_pair(results / "collector", {})
                    if active_scenario == "hang" or (
                        active_scenario == "retry-hang" and retry
                    ):
                        (results / "host.dmp").write_bytes(b"synthetic mini dump")
                        (
                            results / "Sequence_af6bc426faab481fa504c42e3d52afd2.xml"
                        ).write_text(sequence_xml, encoding="utf-8")
                    if active_scenario == "retry-invalid-attachment" and retry:
                        (
                            results / "Sequence_af6bc426faab481fa504c42e3d52afd2.xml"
                        ).write_bytes(b"")
                    if active_scenario == "timeout" and not retry:
                        raise subprocess.TimeoutExpired(command, 300)
                    if not companion and (
                        (active_scenario == "retry-exit-two" and retry)
                        or (active_scenario == "first-exit-two" and not retry)
                    ):
                        raise subprocess.CalledProcessError(2, command)
                    if "Failed" in outcomes and active_scenario != "zero-with-failures":
                        raise subprocess.CalledProcessError(1, command)

            env = fixture.ci_finalizer_environment("a" * 40)
            env["GITHUB_RUN_ATTEMPT"] = str(run_attempt)
            env["GITHUB_STEP_SUMMARY"] = str(root / "summary.md")
            stack.enter_context(patch.dict(os.environ, env))
            for name, value in {
                "ROOT": root,
                "SOLUTION": root / "solution.slnx",
                "CI_DOTNET_EVIDENCE_ROOT": root / "work",
                "CI_DOTNET_UPLOAD_ROOT": root / "upload",
                "COVERAGE_ROOT": root / "coverage",
                "CI_DOTNET_SHARDS": {shard_name: projects},
            }.items():
                stack.enter_context(patch.object(MODULE, name, value))
            for name, value in {
                "resolve_dotnet": "dotnet",
                "repository_sdk_version": "10.0.301",
                "resolve_coverlet_adapter_path": root / "adapter",
                "find_project_release_output": (output, Path("bin/Release/net10.0")),
                "flatten_ci_dotnet_projects": projects,
            }.items():
                stack.enter_context(patch.object(MODULE, name, return_value=value))
            for name in (
                "require_logged_sdk_version",
                "run_locked_solution_restore",
                "cleanup_dotnet_batch",
            ):
                stack.enter_context(patch.object(MODULE, name))
            stack.enter_context(patch.object(MODULE, "run", side_effect=fake_run))
            console = io.StringIO()
            stack.enter_context(redirect_stdout(console))
            if scenario in {"budget", "budget-at-limit"}:
                stack.enter_context(
                    patch.object(
                        MODULE,
                        "CI_SHARD_RETRY_BUDGET_SECONDS",
                        419 if scenario == "budget" else 420,
                    )
                )
                stack.enter_context(patch.object(MODULE, "monotonic", return_value=0))
            error = None
            try:
                with (
                    patch.object(MODULE, "require_ci_retry_project")
                    if scenario == "golden-forged"
                    else nullcontext()
                ):
                    MODULE.verify_ci_dotnet_test_shard(shard_name)
            except (
                RuntimeError,
                subprocess.CalledProcessError,
                subprocess.TimeoutExpired,
            ) as caught:
                error = caught
            manifest = json.loads(
                (root / f"upload/shards/{shard_name}/manifest.json").read_text(encoding="utf-8")
            )
            (root / "job.log").write_text(console.getvalue(), encoding="utf-8")
            yield root, project, commands, attempts, manifest, error

    def test_first_pass_does_not_retry(self):
        with self.shard("green") as (root, _, _, attempts, manifest, error):
            self.assertIsNone(error)
            self.assertEqual(1, len(attempts))
            self.assertTrue(manifest["success"])
            self.assertEqual([], manifest["flakyTests"])
            self.assertNotIn("Failed test", (root / "job.log").read_text())

    def test_ui_partition_producer_admits_all_real_parts_before_execution(self):
        with self.shard("partition-ui") as (_, _, commands, attempts, manifest, error):
            self.assertIsNone(error)
            self.assertTrue(manifest["success"])
            execution = next(i for i, command in enumerate(commands) if any(str(value).startswith("--ResultsDirectory:") for value in command))
            for part in MODULE.CI_UI_PARTS.values():
                expression = MODULE.dotnet_partition_filter(part)
                for option in ("--ListTests", "--ListFullyQualifiedTests"):
                    self.assertTrue(any(option in command and f"--TestCaseFilter:{expression}" in command for command in commands[:execution]))
            self.assertEqual(1, len(attempts))

    def test_ui_partition_producer_rejects_empty_and_leaked_discovery(self):
        for scenario in ("partition-ui-empty", "partition-ui-leaked"):
            with self.subTest(scenario=scenario), self.shard(scenario) as (_, _, _, _, manifest, error):
                self.assertIsNotNone(error)
                self.assertFalse(manifest["success"])

    def test_ui_partition_retains_the_ci_failed_test_retry(self):
        with self.shard("partition-ui-retry", bug_text=fixtures.VerifyOrchestrationTests.ci_ui_cases()[0]) as (_, _, _, attempts, manifest, error):
            self.assertIsNone(error)
            self.assertTrue(manifest["success"])
            self.assertEqual(2, len(attempts))
            self.assertEqual(1, len(manifest["flakyTests"]))

    def test_bootstrap_partition_producer_retains_complete_discovery_and_exact_filter(self):
        with self.shard("partition") as (_, _, commands, attempts, manifest, error):
            self.assertIsNone(error)
            self.assertEqual(1, len(attempts))
            self.assertTrue(manifest["success"])
            self.assertEqual(3, manifest["projects"][0]["total"])
            self.assertEqual(1, sum("--ListFullyQualifiedTests" in command for command in commands))
            self.assertEqual(2, sum("--ListTests" in command for command in commands))
            for filename in ("unfiltered-tests.txt", "unfiltered-fqn.txt"):
                self.assertTrue(any(path.endswith(filename) for path in manifest["files"]))

    def test_bootstrap_partition_producer_rejects_empty_new_and_leaked_tests(self):
        for scenario in ("partition-empty", "partition-new-class", "partition-leaked"):
            with self.subTest(scenario=scenario), self.shard(scenario) as (_, _, _, _, manifest, error):
                self.assertIsInstance(error, RuntimeError)
                self.assertFalse(manifest["success"])

    def test_bootstrap_partition_producer_rejects_a_removed_approved_skip(self):
        removed = ("NvtFwCombiner.Bootstrap.Tests.Removed.PrivateCase",)
        with (
            patch.object(MODULE, "PRIVATE_REFERENCE_BOOTSTRAP_SKIPS", removed),
            patch.dict(os.environ, {MODULE.PRIVATE_ASSETS_ENVIRONMENT_VARIABLE: ""}),
            self.shard("partition") as (_, _, _, _, manifest, error),
        ):
            self.assertIn("approved skipped tests are missing", str(error))
            self.assertFalse(manifest["success"])

    def test_first_run_flaky_report_keeps_the_location_that_scrubbing_removes(self):
        with self.shard("recover", run_attempt=1) as (root, _, _, attempts, manifest, error):
            self.assertIsNone(error)
            self.assertEqual(2, len(attempts))
            self.assertEqual(1, len(manifest["flakyTests"]))
            output = (root / "job.log").read_text(encoding="utf-8")
            self.assertIn("Probe.Tests.Case1 (ProbeTests.cs:12)", output)
            self.assertNotIn("/repo/tests", output)

    def test_failed_tests_only_retry_once_and_preserve_both_attempts(self):
        with self.shard("recover", run_attempt=2) as (
            root,
            project,
            commands,
            attempts,
            manifest,
            error,
        ):
            self.assertIsNone(error)
            self.assertEqual(2, len(attempts))
            filtered = [
                arg
                for command in commands
                for arg in command
                if arg.startswith("--TestCaseFilter:")
            ]
            self.assertEqual(
                ["--TestCaseFilter:FullyQualifiedName=Probe.Tests.Case1"], filtered
            )
            self.assertEqual(
                [
                    {
                        "project": project.relative_path,
                        "fullyQualifiedName": "Probe.Tests.Case1",
                    }
                ],
                manifest["flakyTests"],
            )
            for attempt in (1, 2):
                paths = [p for p in manifest["files"] if f"attempt-{attempt}/" in p]
                self.assertTrue(any(p.endswith(".trx") for p in paths))
                self.assertTrue(any(p.endswith(".log") for p in paths))
                for path in paths:
                    self.assertEqual(
                        (root / "work" / path).read_bytes(),
                        (root / "upload" / path).read_bytes(),
                    )
            summary = (root / "summary.md").read_text(encoding="utf-8")
            self.assertIn("Probe.Tests.Case1", summary)
            self.assertIn("bug record", summary)
            for output in (summary, (root / "job.log").read_text()):
                self.assertIn("attempt-1 failure for Probe.Tests.Case1", output)
                self.assertIn("at Probe.Tests.Run()", output)
                self.assertNotIn("DO NOT REPORT PASSED", output)

    def test_first_run_publishes_and_prints_no_failure_text(self):
        with self.shard("twice", run_attempt=1) as (root, project, _, _, _, error):
            self.assertIsNotNone(error)
            results = root / f"upload/shards/core/results/{project.name}"
            for attempt in ("attempt-1", "attempt-2"):
                self.assertEqual(
                    "Test output scrubbed.\n",
                    (results / attempt / "attempt.log").read_text(encoding="utf-8"),
                )
            published = [
                path.read_bytes().decode("utf-8", errors="replace")
                for path in (root / "upload").rglob("*") if path.is_file()
            ]
            printed = [
                (root / "job.log").read_text(encoding="utf-8"),
                (root / "summary.md").read_text(encoding="utf-8"),
            ]
            for output in printed:
                self.assertIn("Probe.Tests.Case1", output)
                self.assertIn(MODULE.CI_RERUN_HINT, output)
            for output in (*published, *printed):
                self.assertNotIn("failure for", output)
                self.assertNotIn("Probe.Tests.Run()", output)
                self.assertNotIn("DO NOT REPORT", output)

    def test_second_failure_fails_without_a_third_attempt(self):
        with self.shard("twice", run_attempt=2) as (root, _, _, attempts, manifest, error):
            self.assertIsNotNone(error)
            self.assertEqual(2, len(attempts))
            self.assertFalse(manifest["success"])
            self.assertEqual([], manifest["flakyTests"])
            for output in (
                (root / "summary.md").read_text(), (root / "job.log").read_text()
            ):
                self.assertIn("attempt-1 failure for Probe.Tests.Case1", output)
                self.assertIn("attempt-2 failure for Probe.Tests.Case1", output)
                self.assertIn("at Runner.Main()", output.replace("%0A", "\n"))

    def test_recovered_method_is_recorded_even_when_another_method_fails_twice(self):
        with self.shard("partial-recovery") as (
            root,
            project,
            _,
            attempts,
            manifest,
            error,
        ):
            self.assertIsNotNone(error)
            self.assertEqual(2, len(attempts))
            self.assertFalse(manifest["success"])
            self.assertEqual(
                [
                    {
                        "project": project.relative_path,
                        "fullyQualifiedName": "Probe.Tests.Case1",
                    }
                ],
                manifest["flakyTests"],
            )
            self.assertIn(
                "Probe.Tests.Case1", (root / "summary.md").read_text(encoding="utf-8")
            )

    def test_hang_has_blame_limit_and_sequence_evidence_but_no_dump_or_retry(self):
        with self.shard("hang") as (root, _, commands, attempts, manifest, error):
            self.assertIsNotNone(error)
            self.assertEqual(1, len(attempts))
            self.assertTrue(
                any(
                    "--Blame:CollectHangDump;TestTimeout=5m;HangDumpType=None"
                    in command
                    for command in commands
                )
            )
            dumps = [p for p in manifest["files"] if p.endswith(".dmp")]
            self.assertEqual([], dumps)
            self.assertFalse(list((root / "upload").rglob("*.dmp")))
            self.assertTrue(
                any(
                    p.endswith("Sequence_af6bc426faab481fa504c42e3d52afd2.xml")
                    for p in manifest["files"]
                )
            )

    def test_hang_refusal_reports_only_unfinished_method_names(self):
        sequence = """<?xml version="1.0"?>
<TestSequence>
  <Test Name="Probe.HangTests.Unfinished" DisplayName="Probe.HangTests.Unfinished(behavior: &quot;timeout-candidate&quot;)" Source="C:\\synthetic\\Some.Tests.dll" Completed="False" />
  <Test Name="Probe.HangTests.Finished" DisplayName="Probe.HangTests.Finished" Source="C:\\synthetic\\Some.Tests.dll" Completed="True" />
</TestSequence>
"""
        for scenario, count, refusal in (
            ("hang", 1, "CI hang/crash evidence prohibits retry; see attempt-1"),
            ("retry-hang", 2, "CI retry produced hang/crash evidence"),
        ):
            for xml in (sequence, "<TestSequence"):
                with (
                    self.subTest(scenario=scenario, readable=xml == sequence),
                    self.shard(scenario, sequence_xml=xml) as (
                        root,
                        _,
                        _,
                        attempts,
                        manifest,
                        error,
                    ),
                ):
                    self.assertIn(refusal, str(error))
                    self.assertEqual(count, len(attempts))
                    self.assertFalse(manifest["success"])
                    for report in ("job.log", "summary.md"):
                        text = (root / report).read_text(encoding="utf-8")
                        self.assertEqual(
                            int(xml == sequence), text.count("Probe.HangTests.Unfinished")
                        )
                        for private in (
                            "Probe.HangTests.Finished",
                            "timeout-candidate",
                            "C:\\synthetic",
                            "Some.Tests.dll",
                            "DisplayName",
                            "Source=",
                        ):
                            self.assertNotIn(private, text)

    def test_copies_of_one_sequence_file_are_counted_once(self):
        with tempfile.TemporaryDirectory() as temporary:
            copies = tuple(Path(temporary) / name for name in ("first.xml", "copy.xml"))
            for path in copies:
                path.write_text(
                    '<TestSequence><Test Name="Probe.HangTests.Unfinished" Completed="False" /></TestSequence>',
                    encoding="utf-8",
                )
            summary = Path(temporary) / "summary.md"
            console = io.StringIO()
            with (
                patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": str(summary)}),
                redirect_stdout(console),
            ):
                MODULE.report_ci_failed_tests(
                    "core",
                    "artifact",
                    [("probe", MODULE.CiFailedProjectEvidence((), None))],
                    hang_attachments=copies,
                )
            self.assertIn("1 unfinished test(s)", console.getvalue())

    def test_build_discovery_and_incomplete_inventory_do_not_retry(self):
        for scenario, expected in (
            ("build", 0),
            ("discovery", 0),
            ("incomplete", 1),
            ("aborted", 1),
            ("timeout", 1),
            ("zero-with-failures", 1),
            ("platform-error", 1),
            ("unknown-error", 1),
            ("unmatched-error", 1),
            ("first-exit-two", 1),
            ("retry-exit-two", 2),
        ):
            with (
                self.subTest(scenario=scenario),
                self.shard(scenario) as (_, _, _, attempts, manifest, error),
            ):
                self.assertIsNotNone(error)
                self.assertEqual(expected, len(attempts))
                self.assertFalse(manifest["success"])

    def test_retry_cannot_admit_extra_tests(self):
        with self.shard("extra") as (_, _, _, attempts, manifest, error):
            self.assertIsNotNone(error)
            self.assertEqual(2, len(attempts))
            self.assertFalse(manifest["success"])

    def test_theory_filter_repeats_only_failed_method_and_requires_all_its_rows(self):
        for scenario in ("theory", "missing-theory"):
            with (
                self.subTest(scenario=scenario),
                self.shard(scenario) as (_, _, commands, attempts, manifest, error),
            ):
                self.assertEqual(2, len(attempts))
                self.assertEqual(scenario == "theory", error is None)
                self.assertEqual(scenario == "theory", manifest["success"])
                self.assertEqual(
                    ["--TestCaseFilter:FullyQualifiedName=Probe.Tests.Case1"],
                    [
                        a
                        for c in commands
                        for a in c
                        if a.startswith("--TestCaseFilter:")
                    ],
                )

    def test_hang_in_retry_fails_and_keeps_both_attempts_and_sequence(self):
        with self.shard("retry-hang") as (_, _, _, attempts, manifest, error):
            self.assertIsNotNone(error)
            self.assertEqual(2, len(attempts))
            self.assertFalse(manifest["success"])
            self.assertEqual(
                2,
                len(
                    [
                        p
                        for p in manifest["files"]
                        if "Domain.Tests/" in p and p.endswith(".trx")
                    ]
                ),
            )
            self.assertTrue(
                any("attempt-2/" in p and "Sequence_" in p for p in manifest["files"])
            )

    def test_hang_attachment_allowlist_rejects_empty_oversized_and_excess_files(self):
        for scenario in ("empty", "oversized", "excess"):
            with (
                self.subTest(scenario=scenario),
                tempfile.TemporaryDirectory() as temporary,
            ):
                root = Path(temporary)
                for index in range(9 if scenario == "excess" else 1):
                    (root / f"Sequence_{index:032x}.xml").write_bytes(
                        b""
                        if scenario == "empty"
                        else b"12345"
                        if scenario == "oversized"
                        else b"1"
                    )
                with (
                    patch.object(MODULE, "CI_HANG_SEQUENCE_MAX_BYTES", 4),
                    self.assertRaisesRegex(
                        RuntimeError,
                        "CI hang attachment (is empty or oversized|count exceeds eight)",
                    ),
                ):
                    MODULE.collect_ci_hang_attachments(root)
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            (root / "private.bin").write_bytes(b"synthetic non-evidence")
            for name in (
                "host.dmp",
                "host_Sequence.xml",
                "Sequence_abc.xml",
                "Sequence_" + "a" * 33 + ".xml",
            ):
                (root / name).write_bytes(b"not allowed")
            self.assertEqual((), MODULE.collect_ci_hang_attachments(root))

    def test_invalid_second_attempt_does_not_discard_valid_first_attempt(self):
        for scenario in ("retry-launch-error", "retry-invalid-attachment"):
            with (
                self.subTest(scenario=scenario),
                self.shard(scenario) as (root, _, _, attempts, manifest, error),
            ):
                self.assertIsNotNone(error)
                self.assertEqual(2, len(attempts))
                self.assertFalse(manifest["success"])
                first_trx = [
                    p
                    for p in manifest["files"]
                    if "Domain.Tests/attempt-1/" in p and p.endswith(".trx")
                ]
                self.assertEqual(1, len(first_trx))
                self.assertTrue((root / "upload" / first_trx[0]).is_file())
                if scenario == "retry-invalid-attachment":
                    second = [p for p in manifest["files"] if "attempt-2/" in p]
                    self.assertTrue(any(p.endswith(".trx") for p in second))
                    self.assertTrue(any(p.endswith(".log") for p in second))
                    self.assertFalse(any(p.endswith(".dmp") for p in second))

    def test_aggregate_rejects_retry_filter_log_hash_and_attachment_drift(self):
        for mutation in ("filter", "missing-log", "hash", "hang", "third-attempt"):
            with (
                self.subTest(mutation=mutation),
                self.shard("recover") as (root, _, _, _, manifest, _),
            ):
                fixture = fixtures.VerifyOrchestrationTests()
                downloads = root / "downloads"
                fixture.stage_complete_ci_dotnet_evidence(
                    downloads, "a" * 40, owners=("build",)
                )
                artifact = fixture.ci_artifact_root(downloads, "core")
                shutil.copytree(root / "upload", artifact)
                retry = manifest["projects"][0]["retry"]
                if mutation == "filter":
                    retry["filter"] = "FullyQualifiedName~Probe.Tests"
                elif mutation == "missing-log":
                    (artifact / retry["log"]).unlink()
                elif mutation == "hash":
                    (artifact / retry["trx"]).write_text("changed", encoding="utf-8")
                else:
                    extra = Path(retry["trx"]).parent / (
                        "host.dmp"
                        if mutation == "hang"
                        else "attempt-3/test-results.trx"
                    )
                    (artifact / extra).parent.mkdir(parents=True, exist_ok=True)
                    (artifact / extra).write_bytes(b"unexpected evidence")
                    manifest["files"][extra.as_posix()] = MODULE.sha256_file(
                        artifact / extra
                    )
                fixture.write_ci_manifest(
                    artifact / "shards/core/manifest.json", manifest
                )
                with (
                    self.assertRaisesRegex(
                        RuntimeError,
                        {
                            "filter": "retry filter or evidence paths changed",
                            "missing-log": "missing",
                            "hash": "invalid|syntax error",
                            "hang": "file inventory changed",
                            "third-attempt": "file inventory changed",
                        }[mutation],
                    ),
                    patch.object(MODULE, "verify_coverage") as coverage,
                ):
                    MODULE.finalize_ci_dotnet_evidence(downloads)
                coverage.assert_not_called()

    def test_retry_filter_rejects_missing_or_unsafe_metadata(self):
        for mutation in ("missing", "operator", "duplicate", "different-method"):
            with (
                self.subTest(mutation=mutation),
                self.shard("recover") as (root, _, _, _, manifest, _),
            ):
                first = root / "upload" / manifest["projects"][0]["trx"]
                second = root / "upload" / manifest["projects"][0]["retry"]["trx"]
                target = second if mutation == "different-method" else first
                tree = MODULE.ET.parse(target)
                definitions = tree.find(".//{*}TestDefinitions")
                definition = (
                    definitions[0] if mutation == "different-method" else definitions[1]
                )
                if mutation == "missing":
                    definitions.remove(definition)
                elif mutation == "duplicate":
                    definitions.append(definition)
                else:
                    definition.find("{*}TestMethod").set(
                        "name",
                        "Other"
                        if mutation == "different-method"
                        else "Case0|FullyQualifiedName~Other",
                    )
                tree.write(target, encoding="utf-8", xml_declaration=True)
                with self.assertRaisesRegex(
                    RuntimeError,
                    {
                        "missing": "no unique TRX TestMethod definition",
                        "duplicate": "unique TRX TestMethod definitions",
                        "operator": "unsupported fully-qualified test name",
                        "different-method": "TestMethod and execution identity disagree",
                    }[mutation],
                ):
                    MODULE.require_ci_retry_results(first, second)

    def test_retry_limits_keep_original_failure(self):
        for scenario, reason in (
            ("golden", "GoldenRegression tests are never retried"),
            ("budget", "insufficient shard time for a flaky retry"),
            ("too-many", "too many failures for a flaky retry"),
        ):
            with (
                self.subTest(scenario=scenario),
                self.shard(scenario) as (_, _, _, attempts, manifest, error),
            ):
                self.assertEqual(1, len(attempts))
                self.assertFalse(manifest["success"])
                self.assertIn(reason, str(error))

    def test_retry_bounds_admit_twenty_fqns_and_exact_time_margin(self):
        for scenario in ("twenty", "budget-at-limit"):
            with (
                self.subTest(scenario=scenario),
                self.shard(scenario) as (_, _, _, attempts, manifest, error),
            ):
                self.assertIsNone(error)
                self.assertEqual(2, len(attempts))
                self.assertTrue(manifest["success"])
                self.assertEqual(
                    20 if scenario == "twenty" else 1, len(manifest["flakyTests"])
                )

    def test_finalizer_rejects_forged_successful_golden_retry(self):
        with self.shard("golden-forged") as (root, _, _, _, manifest, error):
            self.assertIsNone(error)
            self.assertTrue(manifest["success"])
            fixture = fixtures.VerifyOrchestrationTests()
            downloads = root / "downloads"
            fixture.stage_complete_ci_dotnet_evidence(
                downloads, "a" * 40, owners=("build",)
            )
            shutil.copytree(
                root / "upload", fixture.ci_artifact_root(downloads, "core")
            )
            with (
                self.assertRaisesRegex(
                    RuntimeError, "GoldenRegression tests are never retried"
                ),
                patch.object(MODULE, "verify_coverage") as coverage,
            ):
                MODULE.finalize_ci_dotnet_evidence(downloads)
            coverage.assert_not_called()

    def test_unrelated_unknown_identity_does_not_veto_failed_filter(self):
        ns = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"
        placeholder = "<unknown test ID " + "a" * 64 + ">"
        trx = f"""<?xml version="1.0" encoding="utf-8"?>
<TestRun xmlns="{ns}">
  <Results>
    <UnitTestResult testId="1" testName="Probe.Tests.Case1" outcome="Failed" />
    <UnitTestResult testId="2" testName="{placeholder.replace("<", "&lt;").replace(">", "&gt;")}" outcome="Passed" />
  </Results>
  <TestDefinitions>
    <UnitTest id="1" name="Probe.Tests.Case1"><TestMethod className="Probe.Tests" name="Case1" /></UnitTest>
    <UnitTest id="2" name="Probe.Tests.Other"><TestMethod className="Probe.Tests" name="Other" /></UnitTest>
  </TestDefinitions>
  <ResultSummary outcome="Failed"><Counters total="2" executed="2" passed="1" failed="1" /></ResultSummary>
</TestRun>
"""
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "test-results.trx"
            path.write_text(trx, encoding="utf-8")
            selection, names, _ = MODULE.ci_retry_selection(path)
        self.assertEqual("FullyQualifiedName=Probe.Tests.Case1", selection)
        self.assertEqual(("Probe.Tests.Case1",), names)

    def test_flaky_bug_gate_matches_exact_fqn_only(self):
        for bug_text, accepted in (
            (None, False),
            ("Probe.Tests.Case10", False),
            ("OtherProbe.Tests.Case1", False),
            ("Tests and Case1", False),
            ("`Probe.Tests.Case1`", True),
            # Only open records count (decision 193): a closed record must be reopened.
            ("Status: fixed on a branch\n`Probe.Tests.Case1`", False),
            ("Status: wontfix\n`Probe.Tests.Case1`", False),
            ("Status: closed, superseded\n`Probe.Tests.Case1`", False),
            ("Status: duplicate of BUG-x\n`Probe.Tests.Case1`", False),
            ("Status: open\n`Probe.Tests.Case1`", True),
            ("Status: Application part fixed; host follow-up reopened\n`Probe.Tests.Case1`", True),
        ):
            with (
                self.subTest(bug_text=bug_text),
                self.shard("recover", bug_text=bug_text) as (root, _, _, _, _, _),
            ):
                fixture = fixtures.VerifyOrchestrationTests()
                downloads = root / "downloads"
                fixture.stage_complete_ci_dotnet_evidence(
                    downloads, "a" * 40, owners=("build",)
                )
                shutil.copytree(
                    root / "upload", fixture.ci_artifact_root(downloads, "core")
                )
                console = io.StringIO()
                with (
                    redirect_stdout(console),
                    patch.object(MODULE, "verify_coverage") as coverage,
                ):
                    if accepted:
                        MODULE.finalize_ci_dotnet_evidence(downloads)
                        coverage.assert_called_once()
                    else:
                        with self.assertRaisesRegex(
                            RuntimeError,
                            "flaky test has no bug record.*Probe.Tests.Case1",
                        ):
                            MODULE.finalize_ci_dotnet_evidence(downloads)
                        coverage.assert_not_called()
                self.assertIn(
                    "::warning title=Flaky test::tests/NvtFwCombiner.Domain.Tests/NvtFwCombiner.Domain.Tests.csproj Probe.Tests.Case1",
                    console.getvalue(),
                )

    def test_producer_failure_wins_over_missing_or_broken_artifacts(self):
        for mutation in ("missing", "json", "download"):
            with (
                self.subTest(mutation=mutation),
                self.shard("recover") as (root, _, _, _, _, _),
            ):
                fixture = fixtures.VerifyOrchestrationTests()
                downloads = root / "downloads"
                fixture.stage_complete_ci_dotnet_evidence(
                    downloads, "a" * 40, owners=("build",)
                )
                artifact = fixture.ci_artifact_root(downloads, "core")
                if mutation != "missing":
                    shutil.copytree(root / "upload", artifact)
                    (artifact / "shards/core/manifest.json").write_text(
                        "broken", encoding="utf-8"
                    )
                env = {"NFC_CI_DOTNET_TEST_RESULT": "failure"}
                if mutation == "download":
                    env["NFC_CI_DOTNET_DOWNLOAD_OUTCOME"] = "failure"
                with (
                    patch.dict(os.environ, env),
                    self.assertRaisesRegex(
                        RuntimeError, "test producer failed: failure"
                    ),
                ):
                    MODULE.finalize_ci_dotnet_evidence(downloads)

    def test_retry_validation_reads_each_attempt_once(self):
        with self.shard("theory") as (root, _, _, _, manifest, error):
            self.assertIsNone(error)
            row = manifest["projects"][0]
            first = root / "upload" / row["trx"]
            second = root / "upload" / row["retry"]["trx"]
            with patch.object(MODULE.ET, "parse", wraps=MODULE.ET.parse) as parse:
                recovered = MODULE.require_ci_retry_results(first, second)
            self.assertEqual(("Probe.Tests.Case1",), recovered)
            self.assertEqual([first, second], [call.args[0] for call in parse.call_args_list])

    def test_unrelated_passing_definition_cannot_block_retry(self):
        with self.shard("recover") as (root, _, _, _, manifest, _):
            first = root / "upload" / manifest["projects"][0]["trx"]
            second = root / "upload" / manifest["projects"][0]["retry"]["trx"]
            tree = MODULE.ET.parse(first)
            definitions = tree.find(".//{*}TestDefinitions")
            definitions[0].find("{*}TestMethod").set("name", "Unsafe|Name")
            definitions.append(definitions[0])
            tree.write(first, encoding="utf-8", xml_declaration=True)
            self.assertEqual(
                ("Probe.Tests.Case1",), MODULE.require_ci_retry_results(first, second)
            )

    def test_local_and_release_command_default_has_no_blame_or_retry(self):
        command = MODULE.local_dotnet_vstest_command(
            "dotnet", Path("Probe.dll"), None, Path("results")
        )
        self.assertFalse(
            any("Blame" in arg or "TestCaseFilter" in arg for arg in command)
        )

    def test_aggregate_recomputes_and_reports_flaky_list(self):
        with self.shard("recover", run_attempt=2) as (root, project, _, _, manifest, error):
            self.assertIsNone(error)
            fixture = fixtures.VerifyOrchestrationTests()
            downloads = root / "downloads"
            fixture.stage_complete_ci_dotnet_evidence(
                downloads, "a" * 40, owners=("build",)
            )
            artifact = fixture.ci_artifact_root(downloads, "core", 2)
            shutil.copytree(root / "upload", artifact)
            console = io.StringIO()
            summary_path = root / "aggregate-summary.md"
            with (
                redirect_stdout(console),
                patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": str(summary_path)}),
                patch.object(
                    MODULE, "report_ci_flaky_tests", wraps=MODULE.report_ci_flaky_tests
                ) as report,
                patch.object(MODULE, "verify_coverage") as coverage,
            ):
                MODULE.finalize_ci_dotnet_evidence(downloads)
            coverage.assert_called_once()
            self.assertIn("Probe.Tests.Case1", console.getvalue())
            self.assertIn("bug record", console.getvalue())
            self.assertIn("GoldenRegression 3/3", console.getvalue())
            self.assertIn("attempt-1 failure for Probe.Tests.Case1", console.getvalue())
            self.assertIn("at Probe.Tests.Run()", console.getvalue())
            expected_flaky = [
                {
                    "project": project.relative_path,
                    "fullyQualifiedName": "Probe.Tests.Case1",
                }
            ]
            report.assert_called_once()
            self.assertEqual(expected_flaky, report.call_args[0][1])
            summary = summary_path.read_text(encoding="utf-8")
            for item in expected_flaky:
                identity = item["fullyQualifiedName"]
                self.assertIn(f"{item['project']}: {identity}", summary)
                self.assertIn(f"{item['project']} {identity} (attempt-1)", summary)
                self.assertIn(f"attempt-1 failure for {identity}", summary)
            self.assertIn("at Probe.Tests.Run()", summary)
            # Details use the separate notice quota; original Flaky test warning
            # annotations remain visible to the release zero-flaky evidence gate.
            self.assertIn("::notice title=Failed test::", console.getvalue())
            self.assertEqual(1, console.getvalue().count("::warning"))
            self.assertIn("::warning title=Flaky test::", console.getvalue())
            # Editing only the manifest must not erase evidence of a recovered failure.
            manifest["flakyTests"] = []
            fixture.write_ci_manifest(artifact / "shards/core/manifest.json", manifest)
            with (
                self.assertRaisesRegex(RuntimeError, "flaky"),
                patch.object(MODULE, "verify_coverage") as coverage,
            ):
                MODULE.finalize_ci_dotnet_evidence(downloads)
            coverage.assert_not_called()

    def test_failed_aggregate_still_shows_producer_flaky_declarations(self):
        with self.shard("recover", run_attempt=2) as (root, _, _, _, _, _):
            fixture = fixtures.VerifyOrchestrationTests()
            downloads = root / "downloads"
            fixture.stage_complete_ci_dotnet_evidence(
                downloads, "a" * 40, owners=("build",)
            )
            shutil.copytree(
                root / "upload", fixture.ci_artifact_root(downloads, "core", 2)
            )
            console = io.StringIO()
            with (
                patch.dict(os.environ, {"NFC_CI_DOTNET_TEST_RESULT": "failure"}),
                redirect_stdout(console),
                self.assertRaisesRegex(RuntimeError, "test producer failed"),
                patch.object(MODULE, "verify_coverage") as coverage,
            ):
                MODULE.finalize_ci_dotnet_evidence(downloads)
            coverage.assert_not_called()
            self.assertIn("Probe.Tests.Case1", console.getvalue())
            self.assertIn("unverified", console.getvalue())
            self.assertIn("attempt-1 failure for Probe.Tests.Case1", console.getvalue())

    def test_failed_aggregate_prints_both_attempts_without_changing_producer_failure(
        self,
    ):
        with self.shard("twice", run_attempt=2) as (root, _, _, _, _, error):
            self.assertIsNotNone(error)
            fixture = fixtures.VerifyOrchestrationTests()
            downloads = root / "downloads"
            fixture.stage_complete_ci_dotnet_evidence(
                downloads, "a" * 40, owners=("build",)
            )
            shutil.copytree(
                root / "upload", fixture.ci_artifact_root(downloads, "core", 2)
            )
            console = io.StringIO()
            summary = root / "aggregate-summary.md"
            with (
                patch.dict(
                    os.environ,
                    {
                        "NFC_CI_DOTNET_TEST_RESULT": "failure",
                        "GITHUB_STEP_SUMMARY": str(summary),
                    },
                ),
                redirect_stdout(console),
                self.assertRaisesRegex(RuntimeError, "test producer failed: failure"),
                patch.object(MODULE, "verify_coverage") as coverage,
            ):
                MODULE.finalize_ci_dotnet_evidence(downloads)
            coverage.assert_not_called()
            for output in (console.getvalue(), summary.read_text()):
                self.assertIn("attempt-1 failure for Probe.Tests.Case1", output)
                self.assertIn("attempt-2 failure for Probe.Tests.Case1", output)
                self.assertIn("at Probe.Tests.Run()", output)

    def test_failed_aggregate_without_readable_trx_keeps_identity_only_report(self):
        for case in ("missing", "invalid", "unknown-encoding"):
            with (
                self.subTest(case=case),
                self.shard("recover") as (root, project, _, _, _, _),
            ):
                fixture = fixtures.VerifyOrchestrationTests()
                downloads = root / "downloads"
                fixture.stage_complete_ci_dotnet_evidence(
                    downloads, "a" * 40, owners=("build",)
                )
                artifact = fixture.ci_artifact_root(downloads, "core")
                shutil.copytree(root / "upload", artifact)
                first = (
                    artifact
                    / f"shards/core/results/{project.name}/attempt-1/test-results.trx"
                )
                if case == "missing":
                    first.unlink()
                elif case == "unknown-encoding":
                    first.write_text(
                        '<?xml version="1.0" encoding="not-a-real-encoding"?>'
                        "<TestRun/>",
                        encoding="utf-8",
                    )
                else:
                    first.write_text("<broken", encoding="utf-8")
                console = io.StringIO()
                summary = root / "aggregate-summary.md"
                with (
                    patch.dict(
                        os.environ,
                        {
                            "NFC_CI_DOTNET_TEST_RESULT": "failure",
                            "GITHUB_STEP_SUMMARY": str(summary),
                        },
                    ),
                    redirect_stdout(console),
                    self.assertRaisesRegex(
                        RuntimeError, "test producer failed: failure"
                    ),
                    patch.object(MODULE, "verify_coverage") as coverage,
                ):
                    MODULE.finalize_ci_dotnet_evidence(downloads)
                coverage.assert_not_called()
                for output in (console.getvalue(), summary.read_text()):
                    self.assertIn("Probe.Tests.Case1", output)
                    self.assertIn("bug record", output)
                    self.assertNotIn("failed test details", output)
                    self.assertNotIn("attempt-1 failure", output)
                    self.assertNotIn("DO NOT REPORT PASSED", output)


if __name__ == "__main__":
    unittest.main()
