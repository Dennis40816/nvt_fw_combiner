"""Report where a hung CI test process is stopped, without taking a memory dump.

While the tests run, a background thread asks ``dotnet-stack`` for the managed stacks of the
test processes once a minute and keeps the latest snapshot of each. The snapshot is printed only
when the run ends with hang or crash evidence. Nothing is written into the results directory and
no memory dump is taken (ADR 0079 item 8).

Only thread ids and method names are printed: no arguments, values, strings or paths. A failure
of this diagnostic never fails the run.
"""

from __future__ import annotations

import os
import re
import subprocess
import tempfile
import threading
from collections.abc import Callable, Mapping
from pathlib import Path
from time import monotonic
from types import TracebackType

DOTNET_STACK_VERSION = "10.0.745401"
SAMPLE_INTERVAL_SECONDS = 60.0
COMMAND_TIMEOUT_SECONDS = 60.0
INSTALL_TIMEOUT_SECONDS = 180.0
# How quickly a running tool command notices that the test run ended.
POLL_SECONDS = 0.2
STOP_TIMEOUT_SECONDS = 60.0
MAX_LINES = 1500
# Test hosts, and the processes that the tests start from this repository.
PROCESS_MARKERS = ("testhost", "nvtfwcombiner")

PROCESS_PATTERN = re.compile(r"^\s*(?P<pid>\d{1,10})\s+(?P<rest>\S.*)$")
THREAD_PATTERN = re.compile(r"^Thread \(0x(?P<thread>[0-9A-Fa-f]{1,8})\):")
FRAME_PATTERN = re.compile(r"^\s+(?P<site>\S[^(]*)\(")
GENERIC_PATTERN = re.compile(r"\[[^\[\]]*\]")
# A method name has no space, slash, backslash, colon or quote. Anything else is dropped.
NAME_PATTERN = re.compile(r"[A-Za-z0-9_.+<>`|$!-]{1,300}")


def method_name(line: str) -> str | None:
    """Return only the method name of one dotnet-stack frame line, or None."""

    match = FRAME_PATTERN.match(line)
    if match is None:
        return None
    name = match.group("site").strip()
    previous = None
    while previous != name:
        previous = name
        name = GENERIC_PATTERN.sub("", name)
    return name if NAME_PATTERN.fullmatch(name) else None


def stack_lines(raw: str) -> list[str]:
    """Reduce a dotnet-stack report to thread headers and method names."""

    lines: list[str] = []
    thread: str | None = None
    frames: list[str] = []

    def flush() -> None:
        if thread is not None and frames:
            lines.append(f"thread 0x{thread}")
            lines.extend(f"  {name}" for name in frames)

    for line in raw.splitlines():
        header = THREAD_PATTERN.match(line)
        if header:
            flush()
            thread, frames = header.group("thread"), []
            continue
        if thread is not None:
            name = method_name(line)
            if name is not None:
                frames.append(name)
    flush()
    return lines


def process_ids(listing: str) -> list[str]:
    """Return the process ids of the test processes in a dotnet-stack process listing."""

    found = []
    for line in listing.splitlines():
        match = PROCESS_PATTERN.match(line)
        if match is None:
            continue
        rest = match.group("rest").lower()
        if "dotnet-stack" not in rest and any(marker in rest for marker in PROCESS_MARKERS):
            found.append(match.group("pid"))
    return found


class _RunEnded(Exception):
    """The test run ended while a tool command was still running."""


class HangStackSampler:
    """Keep the latest managed stacks of the test processes while one test run is active.

    ``start``, ``terminate`` and ``release`` are the verifier's process ownership functions, so
    every tool command and its descendants end with the same boundary as any other command.
    """

    def __init__(
        self,
        dotnet: str,
        environment: Mapping[str, str] | None,
        *,
        start: Callable[..., subprocess.Popen[bytes]],
        terminate: Callable[[subprocess.Popen[bytes]], None],
        release: Callable[[subprocess.Popen[bytes]], None],
        interval: float = SAMPLE_INTERVAL_SECONDS,
        tool: str | None = None,
    ) -> None:
        self._dotnet = dotnet
        # The tool targets an older runtime than the pinned SDK provides.
        self._environment = None if environment is None else {**environment, "DOTNET_ROLL_FORWARD": "Major"}
        self._interval = interval
        self._tool = tool
        self._start = start
        self._terminate = terminate
        self._release = release
        self._stop = threading.Event()
        self._thread = threading.Thread(target=self._work, name="ci-hang-stacks", daemon=True)
        self._samples = 0
        self._latest: dict[str, list[str]] = {}
        self._failure: str | None = None

    def __enter__(self) -> HangStackSampler:
        self._thread.start()
        return self

    def __exit__(
        self,
        exception_type: type[BaseException] | None,
        exception: BaseException | None,
        traceback: TracebackType | None,
    ) -> None:
        self._stop.set()
        self._thread.join(timeout=STOP_TIMEOUT_SECONDS)
        if exception_type is not None:
            # No hang or crash evidence was read, so only the summary line is printed.
            self.print_report(hung=False)

    def print_report(self, *, hung: bool) -> None:
        """Print one summary line, and the latest stacks when the run hung or crashed."""

        latest = list(self._latest.values())
        if self._failure is not None:
            print(f"HANG-STACKS unavailable: {self._failure}")
        print(
            f"HANG-STACKS samples={self._samples} processes={len(latest)} "
            f"lines={sum(len(lines) for lines in latest)}"
        )
        if not hung:
            return
        remaining = MAX_LINES
        for index, lines in enumerate(latest, start=1):
            print(f"HANG-STACKS process {index}/{len(latest)}")
            for line in lines[:remaining]:
                print(line)
            remaining = max(0, remaining - len(lines))

    def _run(self, command: list[str], timeout: float, cwd: Path) -> str:
        # A file, not a pipe: a descendant that keeps the handle cannot block the read.
        with tempfile.TemporaryFile() as output:
            process = self._start(
                command,
                cwd=cwd,
                environment=self._environment,
                stdout=output,
                stderr=subprocess.DEVNULL,
            )
            try:
                deadline = monotonic() + timeout
                while process.poll() is None:
                    if self._stop.wait(POLL_SECONDS):
                        raise _RunEnded
                    if monotonic() >= deadline:
                        raise subprocess.TimeoutExpired(command[1], timeout)
            finally:
                try:
                    if process.poll() is None:
                        self._terminate(process)
                        process.wait(timeout=STOP_TIMEOUT_SECONDS / 2)
                finally:
                    self._release(process)
            if process.returncode != 0:
                raise subprocess.CalledProcessError(process.returncode, command[1])
            output.seek(0)
            return output.read().decode("utf-8", errors="replace")

    def _install(self, directory: Path) -> str:
        # Run outside the repository so that its package sources and SDK pin do not apply.
        self._run(
            [self._dotnet, "tool", "install", "dotnet-stack", "--version", DOTNET_STACK_VERSION,
             "--tool-path", str(directory)],
            INSTALL_TIMEOUT_SECONDS,
            directory,
        )
        return str(directory / "dotnet-stack")

    def _sample(self, tool: str, directory: Path) -> None:
        listing = self._run([tool, "ps"], COMMAND_TIMEOUT_SECONDS, directory)
        for pid in process_ids(listing):
            try:
                lines = stack_lines(
                    self._run([tool, "report", "-p", pid], COMMAND_TIMEOUT_SECONDS, directory))
            except subprocess.SubprocessError:
                continue  # The process ended between the listing and the report.
            if lines:
                self._latest[pid] = lines
        self._samples += 1

    def _work(self) -> None:
        try:
            # The runner's own temporary directory, outside the verifier's strictly removed one.
            with tempfile.TemporaryDirectory(
                dir=os.environ.get("RUNNER_TEMP"), ignore_cleanup_errors=True,
            ) as temporary:
                directory = Path(temporary)
                tool = self._tool or self._install(directory)
                while not self._stop.wait(self._interval):
                    self._sample(tool, directory)
        except _RunEnded:
            return
        except (OSError, RuntimeError, subprocess.SubprocessError) as error:
            # The exception text could name a path, so only its type is printed.
            self._failure = type(error).__name__
