"""Tests for the memory-dump-free hang stack sampler."""

from __future__ import annotations

import io
import subprocess
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest import mock

from scripts import ci_hang_stacks, verify

REPORT = """
Thread (0x1A2B):
  [Native Frames]
  System.Private.CoreLib!System.Threading.ManualResetEventSlim.Wait(int,value class System.Threading.CancellationToken)
  System.Private.CoreLib!System.Collections.Generic.List`1[System.__Canon].Add(!0)
  NvtFwCombiner.Infrastructure.Tests!Sample.Type+<>c__DisplayClass1_0.<RunAsync>b__0()

Thread (0x3C):
  [Native Frames]
"""

LISTING = """
     12  testhost    C:\\secret\\path\\testhost.exe --port 1
     34  NvtFwCombiner.Bootstrap    C:\\secret\\path\\NvtFwCombiner.Bootstrap.exe
     56  dotnet-stack    C:\\secret\\NvtFwCombiner\\dotnet-stack.exe ps
     78  devenv    C:\\other\\devenv.exe
"""


class HangStackTextTests(unittest.TestCase):
    def test_report_keeps_only_thread_ids_and_method_names(self) -> None:
        self.assertEqual(
            [
                "thread 0x1A2B",
                "  System.Private.CoreLib!System.Threading.ManualResetEventSlim.Wait",
                "  System.Private.CoreLib!System.Collections.Generic.List`1.Add",
                "  NvtFwCombiner.Infrastructure.Tests!Sample.Type+<>c__DisplayClass1_0.<RunAsync>b__0",
            ],
            ci_hang_stacks.stack_lines(REPORT),
        )

    def test_a_frame_with_a_path_or_quote_is_dropped(self) -> None:
        self.assertIsNone(ci_hang_stacks.method_name("  C:\\secret\\file.dll!Type.Method()"))
        self.assertIsNone(ci_hang_stacks.method_name('  Type.Method "value"()'))
        self.assertIsNone(ci_hang_stacks.method_name("  [Native Frames]"))

    def test_only_test_processes_are_sampled(self) -> None:
        self.assertEqual(["12", "34"], ci_hang_stacks.process_ids(LISTING))


class _FakeProcess:
    def __init__(self, returncode: int | None) -> None:
        self.returncode = returncode

    def poll(self) -> int | None:
        return self.returncode

    def wait(self, timeout: float | None = None) -> int | None:
        return self.returncode


class _FakeTool:
    """Stand in for the verifier's process functions."""

    def __init__(self) -> None:
        self.fail_report = False
        self.never_ends = False
        self.terminated: list[_FakeProcess] = []
        self.released: list[_FakeProcess] = []

    def start(self, command: list[str], *, stdout: object, **_: object) -> _FakeProcess:
        if self.never_ends:
            return _FakeProcess(None)
        if command[1] == "ps":
            stdout.write(b"  12  testhost  testhost.exe\n")
            return _FakeProcess(0)
        if self.fail_report:
            return _FakeProcess(1)
        stdout.write(REPORT.encode("utf-8"))
        return _FakeProcess(0)

    def terminate(self, process: _FakeProcess) -> None:
        self.terminated.append(process)
        process.returncode = -1

    def release(self, process: _FakeProcess) -> None:
        self.released.append(process)

    def sampler(self, **options: object) -> ci_hang_stacks.HangStackSampler:
        return ci_hang_stacks.HangStackSampler(
            "dotnet", None, start=self.start, terminate=self.terminate, release=self.release,
            **options,
        )


class HangStackSamplerTests(unittest.TestCase):
    def sampled(self, tool: _FakeTool) -> ci_hang_stacks.HangStackSampler:
        sampler = tool.sampler(tool="stack")
        sampler._sample("stack", Path("."))
        return sampler

    def printed(self, sampler: ci_hang_stacks.HangStackSampler, *, hung: bool) -> str:
        output = io.StringIO()
        with redirect_stdout(output):
            sampler.print_report(hung=hung)
        return output.getvalue()

    def test_a_passing_run_prints_only_the_summary(self) -> None:
        tool = _FakeTool()

        text = self.printed(self.sampled(tool), hung=False)

        self.assertEqual("HANG-STACKS samples=1 processes=1 lines=4\n", text)
        self.assertEqual(2, len(tool.released))
        self.assertEqual([], tool.terminated)

    def test_a_hung_run_prints_the_latest_stacks(self) -> None:
        text = self.printed(self.sampled(_FakeTool()), hung=True)

        self.assertIn("HANG-STACKS process 1/1", text)
        self.assertIn("ManualResetEventSlim.Wait", text)
        self.assertNotIn("CancellationToken", text)

    def test_a_process_that_ended_is_skipped(self) -> None:
        tool = _FakeTool()
        tool.fail_report = True

        text = self.printed(self.sampled(tool), hung=True)

        self.assertEqual("HANG-STACKS samples=1 processes=0 lines=0\n", text)

    def test_the_end_of_the_run_terminates_a_command_that_is_still_running(self) -> None:
        tool = _FakeTool()
        tool.never_ends = True

        with redirect_stdout(io.StringIO()):
            with tool.sampler() as sampler:
                pass

        self.assertFalse(sampler._thread.is_alive())
        self.assertEqual(tool.terminated, tool.released)

    def test_an_exception_from_the_run_prints_no_stacks(self) -> None:
        tool = _FakeTool()
        output = io.StringIO()

        with redirect_stdout(output), self.assertRaises(OSError):
            with tool.sampler(tool="stack") as sampler:
                sampler._latest["12"] = ["thread 0x1", "  Type.Method"]
                raise OSError("the test command did not start")

        self.assertNotIn("Type.Method", output.getvalue())

    def test_a_failed_install_is_reported_by_type_and_does_not_raise(self) -> None:
        tool = _FakeTool()

        def refuse(command: list[str], **_: object) -> _FakeProcess:
            raise OSError("C:\\secret\\path is not usable")

        tool.start = refuse
        with tool.sampler() as sampler:
            sampler._thread.join(timeout=30)
        text = self.printed(sampler, hung=False)

        self.assertIn("HANG-STACKS unavailable: OSError", text)
        self.assertNotIn("secret", text)


class HangStackActivationTests(unittest.TestCase):
    def sampler(self, job: str | None, project: str) -> object:
        environment = {} if job is None else {"GITHUB_JOB": job}
        with mock.patch.dict("os.environ", environment, clear=True):
            with verify.ci_hang_stack_sampling("dotnet", {}, project) as stacks:
                return stacks

    def test_other_jobs_and_projects_are_not_sampled(self) -> None:
        core = verify.INFRASTRUCTURE_TEST_PROJECT

        self.assertIsNone(self.sampler(None, core))
        self.assertIsNone(self.sampler("repository-scripts", core))
        self.assertIsNone(self.sampler("dotnet-test", "NvtFwCombiner.UiSmoke.Tests"))

    def test_the_core_project_in_the_test_job_is_sampled(self) -> None:
        with mock.patch.object(verify, "HangStackSampler") as sampler:
            self.sampler("dotnet-test", verify.INFRASTRUCTURE_TEST_PROJECT)

        sampler.assert_called_once_with(
            "dotnet", {},
            start=verify.start_owned_process,
            terminate=verify.terminate_process_tree,
            release=verify.unregister_active_process,
        )


if __name__ == "__main__":
    unittest.main()
