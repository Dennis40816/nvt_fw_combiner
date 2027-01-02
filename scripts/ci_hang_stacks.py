"""Report where a hung CI test process is stopped, without taking a memory dump.

While the tests run, a background thread asks ``dotnet-stack`` for the managed stacks of the
test processes once a minute and keeps the latest snapshot of each. The snapshot is printed only
when the run ends with hang or crash evidence. Nothing is written into the results directory and
no memory dump is taken (ADR 0079 item 8).

Only thread ids and method names are printed: no arguments, values, strings or paths. A failure
of this diagnostic never fails the run.
"""

from __future__ import annotations

import re
import subprocess
import tempfile
import threading
from collections.abc import Callable, Mapping
from pathlib import Path
from types import TracebackType

DOTNET_STACK_VERSION = "10.0.745401"
SAMPLE_INTERVAL_SECONDS = 60.0
COMMAND_TIMEOUT_SECONDS = 60.0
INSTALL_TIMEOUT_SECONDS = 180.0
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


class HangStackSampler:
    """Keep the latest managed stacks of the test processes while one test run is active."""

    def __init__(
        self,
        dotnet: str,
        environment: Mapping[str, str] | None,
        *,
        interval: float = SAMPLE_INTERVAL_SECONDS,
        tool: str | None = None,
        execute: Callable[..., subprocess.CompletedProcess[bytes]] = subprocess.run,
    ) -> None:
        self._dotnet = dotnet
        # The tool targets an older runtime than the pinned SDK provides.
        self._environment = None if environment is None else {**environment, "DOTNET_ROLL_FORWARD": "Major"}
        self._interval = interval
        self._tool = tool
        self._execute = execute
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
        self._thread.join(timeout=COMMAND_TIMEOUT_SECONDS * 2)
        if exception_type is not None:
            self.print_report(hung=True)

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

    def _run(self, command: list[str], timeout: float, cwd: str | None = None) -> str:
        completed = self._execute(
            command,
            check=True,
            capture_output=True,
            timeout=timeout,
            env=self._environment,
            cwd=cwd,
        )
        return completed.stdout.decode("utf-8", errors="replace")

    def _install(self, directory: Path) -> str:
        # Run outside the repository so that its package sources and SDK pin do not apply.
        self._run(
            [self._dotnet, "tool", "install", "dotnet-stack", "--version", DOTNET_STACK_VERSION,
             "--tool-path", str(directory)],
            INSTALL_TIMEOUT_SECONDS,
            cwd=str(directory),
        )
        return str(directory / "dotnet-stack")

    def _sample(self, tool: str) -> None:
        listing = self._run([tool, "ps"], COMMAND_TIMEOUT_SECONDS)
        for pid in process_ids(listing):
            if self._stop.is_set():
                return
            try:
                lines = stack_lines(self._run([tool, "report", "-p", pid], COMMAND_TIMEOUT_SECONDS))
            except subprocess.SubprocessError:
                continue  # The process ended between the listing and the report.
            if lines:
                self._latest[pid] = lines
        self._samples += 1

    def _work(self) -> None:
        try:
            with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as temporary:
                tool = self._tool or self._install(Path(temporary))
                while not self._stop.wait(self._interval):
                    self._sample(tool)
        except (OSError, subprocess.SubprocessError) as error:
            # The exception text could name a path, so only its type is printed.
            self._failure = type(error).__name__
