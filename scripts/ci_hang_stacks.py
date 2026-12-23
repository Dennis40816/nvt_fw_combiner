"""Diagnostic only, never merged: report where a hung test process is stopped.

Reads the hang dumps under a VSTest results directory and prints thread ids and managed method
names. It prints nothing else: no arguments, values, strings, paths or memory. Every dump is
deleted afterwards, also when the analysis fails, so none can reach the uploaded evidence.
"""

from __future__ import annotations

import re
import subprocess
import tempfile
from pathlib import Path

DOTNET_DUMP_VERSION = "10.0.745401"
MAX_LINES = 3000
ANALYZE_TIMEOUT_SECONDS = 600

THREAD_PATTERN = re.compile(r"^OS Thread Id: 0x(?P<thread>[0-9a-fA-F]{1,8})\b")
# "<child SP> <IP> <call site>". Helper frames have no IP column.
FRAME_PATTERN = re.compile(r"^\s*[0-9A-Fa-f]{16}\s+(?:[0-9A-Fa-f]{16}\s+)?(?P<site>\S.*)$")
ANNOTATION_PATTERN = re.compile(r"^\[[A-Za-z0-9_]+Frame[A-Za-z0-9_]*: [0-9A-Fa-f]+\]\s*")
GENERIC_PATTERN = re.compile(r"\[\[[^\[\]]*\]\]")
# A method name has no space, slash, backslash, colon or quote. Anything else is dropped.
NAME_PATTERN = re.compile(r"[A-Za-z0-9_.+<>`|$,!\[\]-]{1,300}")


def method_name(call_site: str) -> str | None:
    """Return only the method name of one clrstack call site, or None."""
    site = ANNOTATION_PATTERN.sub("", call_site)
    name, parenthesis, _ = site.partition("(")
    if not parenthesis:
        return None
    previous = None
    while previous != name:
        previous = name
        name = GENERIC_PATTERN.sub("", name)
    name = name.strip()
    return name if NAME_PATTERN.fullmatch(name) else None


def stack_lines(raw: str) -> list[str]:
    """Reduce clrstack output to thread headers and method names."""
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
        frame = FRAME_PATTERN.match(line)
        if frame and thread is not None:
            name = method_name(frame.group("site"))
            if name is not None:
                frames.append(name)
    flush()
    return lines


def install_dotnet_dump(dotnet: str, tool_directory: Path) -> str:
    subprocess.run(
        [dotnet, "tool", "install", "dotnet-dump", "--version", DOTNET_DUMP_VERSION,
         "--tool-path", str(tool_directory)],
        check=True, capture_output=True, timeout=300,
    )
    return str(tool_directory / "dotnet-dump.exe")


def print_hang_stacks(results_directory: Path, dotnet: str, *, tool: str | None = None) -> int:
    """Print the stacks of every hang dump and delete the dumps. Return the dump count."""
    dumps = sorted(results_directory.rglob("*.dmp"))
    if not dumps:
        return 0
    try:
        with tempfile.TemporaryDirectory() as temporary:
            analyzer = tool or install_dotnet_dump(dotnet, Path(temporary))
            for index, dump in enumerate(dumps, start=1):
                completed = subprocess.run(
                    [analyzer, "analyze", str(dump), "-c", "clrstack -all", "-c", "exit"],
                    capture_output=True, timeout=ANALYZE_TIMEOUT_SECONDS,
                )
                lines = stack_lines(completed.stdout.decode("utf-8", errors="replace"))
                print(f"HANG-STACKS dump {index}/{len(dumps)} exit={completed.returncode} lines={len(lines)}")
                for line in lines[:MAX_LINES]:
                    print(line)
    except (OSError, subprocess.SubprocessError) as error:
        # The exception text could name a path, so only its type is printed.
        print(f"HANG-STACKS failed: {type(error).__name__}")
    finally:
        for dump in dumps:
            dump.unlink(missing_ok=True)
    return len(dumps)


if __name__ == "__main__":
    import sys

    print_hang_stacks(Path(sys.argv[1]), "dotnet", tool=sys.argv[2] if len(sys.argv) > 2 else None)
