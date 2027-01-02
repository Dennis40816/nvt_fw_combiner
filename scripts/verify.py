"""Canonical cross-platform verification entry point for NFC and Codex."""

from __future__ import annotations

import argparse
import base64
import codecs
import ctypes
from fnmatch import fnmatch
import hashlib
import importlib.util
import json
import os
import re
import secrets
import shutil
import signal
import stat
import subprocess
import sys
import tempfile
import threading
import xml.etree.ElementTree as ET
from collections import Counter
from collections.abc import Callable, Iterator, Mapping, Sequence
from concurrent.futures import ThreadPoolExecutor, as_completed
from contextlib import ExitStack, contextmanager, nullcontext
from contextvars import ContextVar, copy_context
from ctypes import wintypes
from dataclasses import dataclass
from importlib import metadata as importlib_metadata
from pathlib import Path, PurePosixPath
from time import monotonic, sleep
from unittest.loader import VALID_MODULE_NAME

try:
    from scripts.testdata_paths import resolve_testdata_root
except ModuleNotFoundError as error:
    if error.name != "scripts":
        raise
    from testdata_paths import resolve_testdata_root


if __package__:
    from .canonical_golden_validation import validate_canonical_golden
    from .ci_hang_stacks import HangStackSampler
    from .testdata_mirror_check import FOREIGN_MIRROR_ENTRIES
    from .ci_scope import validated_scope
    from .nuget_paths import resolve_nuget_packages_root
    from .coverage_policy import (
        load_baseline,
        repository_relative_coverage_source,
        verify_coverage,
    )
else:
    from canonical_golden_validation import validate_canonical_golden
    from ci_hang_stacks import HangStackSampler
    from testdata_mirror_check import FOREIGN_MIRROR_ENTRIES
    from ci_scope import validated_scope
    from nuget_paths import resolve_nuget_packages_root
    from coverage_policy import (
        load_baseline,
        repository_relative_coverage_source,
        verify_coverage,
    )

ROOT = Path(__file__).resolve().parents[1]
WORKER_ROOT = ROOT / "tools" / "crc-worker"
SOLUTION = ROOT / "NvtFwCombiner.slnx"
CTRL_RAM_SENTINEL_CREATOR = ROOT / "scripts" / "create_ctrlram_universal_sentinel.py"
IDLE_BUILD_WORKER_STOPPER = ROOT / "scripts" / "stop-idle-build-workers.ps1"
REPOSITORY_SCRIPT_TESTS = ROOT / "tests" / "scripts"
REPOSITORY_SCRIPT_TEST_SHARDS = (
    ("repository-scripts-a-g", "test_[a-g]*.py"),
    ("repository-scripts-h-q", "test_[h-q]*.py"),
    ("repository-scripts-r", "test_r*.py"),
    ("repository-scripts-s-z", "test_[s-z]*.py"),
)
COVERAGE_ROOT = ROOT / "artifacts" / "coverage"
DOTNET_COVERAGE_WORK_ROOT = ROOT / "artifacts" / "cov-shadow"
CI_DOTNET_EVIDENCE_ROOT = ROOT / "artifacts" / "ci-dotnet-work"
CI_DOTNET_UPLOAD_ROOT = ROOT / "artifacts" / "ci-dotnet-upload"
WINDOWS_PROCESS_ORCHESTRATION_TEST = (
    "tests.scripts.test_verify_orchestration."
    "VerifyOrchestrationTests.test_windows_owned_job_kills_descendants_after_root_exit"
)
DEFAULT_VERIFY_JOBS = 3
MAXIMUM_VERIFY_JOBS = 4
MAXIMUM_LOCAL_DOTNET_JOBS = 3
DEFAULT_LANE_TIMEOUT_SECONDS = 900
# Hosted runners differ a lot: the CI repository-script shards usually take 300 to 820
# seconds, and a slow runner cut one off at 900. The workflow job must allow more.
CI_REPOSITORY_SCRIPT_LANE_TIMEOUT_SECONDS = 1500
LOCAL_DOTNET_COVERAGE_TIMEOUT_SECONDS = 600
LOCAL_DOTNET_COVERAGE_LANE_TIMEOUT_SECONDS = 1200
MINIMUM_LANE_TIMEOUT_SECONDS = 60
MAXIMUM_LANE_TIMEOUT_SECONDS = 900
CLEANUP_TIMEOUT_SECONDS = 30
PROCESS_TERMINATION_TIMEOUT_SECONDS = 5
UNIX_LANE_GRACEFUL_TERMINATION_SECONDS = 2
WINDOWS_CREATE_SUSPENDED = 0x00000004
WINDOWS_CREATE_NEW_PROCESS_GROUP = 0x00000200
LOG_STREAM_CHUNK_BYTES = 64 * 1024
LANE_DEADLINE: ContextVar[float | None] = ContextVar(
    "verification_lane_deadline", default=None
)
CLEANUP_DEADLINE: ContextVar[float | None] = ContextVar(
    "verification_cleanup_deadline", default=None
)
INTERNAL_LANE_ENVIRONMENT_VARIABLE = "NFC_VERIFY_INTERNAL_LANE"
TEST_AREA_ENVIRONMENT_VARIABLE = "NFC_TEST_AREA_ROOT"
TEST_SESSION_ENVIRONMENT_VARIABLE = "NFC_TEST_SESSION_ROOT"
TEST_REPOSITORY_ROOT_ENVIRONMENT_VARIABLE = "NFC_TEST_REPOSITORY_ROOT"
TEST_SESSION_MARKER_NAME = ".nfc-test-session.json"
TEST_SESSION_MARKER_SCHEMA_VERSION = 1
TEST_SESSION_SCRATCH_DIRECTORIES = {
    "TEMP": "t",
    "TMP": "t",
    "TMPDIR": "t",
    "DOTNET_BUNDLE_EXTRACT_BASE_DIR": "dotnet-bundle",
    "RUFF_CACHE_DIR": "ruff-cache",
    "PYTHONPYCACHEPREFIX": "python-bytecode",
}
PYTHON_COVERAGE_OVERRIDE_ENVIRONMENT_VARIABLES = (
    "PYTEST_ADDOPTS",
    "COVERAGE_RCFILE",
    "COVERAGE_PROCESS_START",
)
CI_DOTNET_EVIDENCE_SCHEMA_VERSION = 4
# Reserve five minutes of the 30-minute job for setup, cleanup and upload.
CI_SHARD_RETRY_BUDGET_SECONDS = 25 * 60
CI_RETRY_REQUIRED_SECONDS = 5 * 60 + 2 * 60
CI_RETRY_MAX_FQNS = 20
CI_FAILURE_MESSAGE_MAX_CHARS = 1500
CI_FAILURE_STACK_MAX_LINES = 15
# A failure message can quote the bytes an assertion compared. These shapes are
# removed from every message a CI re-run publishes. Hashes are removed too: a hex
# string does not say whether it is a digest or the bytes themselves.
CI_BYTE_LIST_PATTERN = re.compile(
    r"\[(?:\s*(?:···|\.\.\.|0x[0-9A-Fa-f]{1,2}|\d{1,3})\s*,)+"
    r"\s*(?:···|\.\.\.|0x[0-9A-Fa-f]{1,2}|\d{1,3})\s*\]"
)
CI_BYTE_RUN_PATTERN = re.compile(
    r"(?<![0-9A-Za-z])(?:[0-9A-Fa-f]{2}[ :-]){7,}[0-9A-Fa-f]{2}(?![0-9A-Za-z])"
    r"|(?:0x[0-9A-Fa-f]{2}\s*,\s*){3,}0x[0-9A-Fa-f]{2}"
)
CI_HEX_STRING_PATTERN = re.compile(r"(?<![0-9A-Za-z])[0-9A-Fa-f]{32,}(?![0-9A-Za-z])")
CI_BYTES_REMOVED = "[bytes removed]"
CI_FAILURE_KIND_PATTERN = re.compile(
    r"\s*(?:(Assert\.\w+)\(\) Failure|([A-Za-z_][\w.+`]*(?:Exception|Error))(?![\w.]))"
)
# The first stack frame with source information; only the file name is kept.
CI_FAILURE_LOCATION_PATTERN = re.compile(r" in (?:[^\r\n]*[\\/])?([\w.+-]+\.cs):line (\d+)")
CI_RERUN_HINT = "Re-run this job to print the full failure messages."
CI_HANG_SEQUENCE_MAX_BYTES = 1024 * 1024
CI_DOTNET_ARTIFACT_ATTEMPT_SEPARATOR = "-attempt-"
CI_FAILED_TEST_REPORT_LIMIT = 50
# Fixed public reasons; the raw exception text can hold runner or source paths.
CI_COVERAGE_NOT_PAIRED = "coverage not uploaded: no canonical TRX and coverage pair"
CI_COVERAGE_NOT_NORMALIZED = (
    "coverage not uploaded: coverage failed repository-path normalization"
)
CI_FAILURE_EVIDENCE_REJECTED = (
    "failure evidence not uploaded: results failed the regular-file checks"
)
CI_HANG_ATTACHMENTS_REJECTED = "hang attachments not uploaded: attachment validation failed"
DOTNET_PRODUCER_WINDOWS = "windows"
DOTNET_PRODUCER_NON_WINDOWS = "non-windows"
CI_DOTNET_PRODUCER_PLATFORM = DOTNET_PRODUCER_WINDOWS
CI_SOURCE_SHA_PATTERN = re.compile(r"[0-9a-f]{40}")
CI_RUN_NUMBER_PATTERN = re.compile(r"[1-9][0-9]*")
NUGET_VERSION_PATTERN = re.compile(r"[0-9]+(?:\.[0-9]+){2}(?:[-+][0-9A-Za-z.-]+)?")


class _JobObjectBasicAccountingInformation(ctypes.Structure):
    _fields_ = [
        ("TotalUserTime", ctypes.c_longlong),
        ("TotalKernelTime", ctypes.c_longlong),
        ("ThisPeriodTotalUserTime", ctypes.c_longlong),
        ("ThisPeriodTotalKernelTime", ctypes.c_longlong),
        ("TotalPageFaultCount", wintypes.DWORD),
        ("TotalProcesses", wintypes.DWORD),
        ("ActiveProcesses", wintypes.DWORD),
        ("TotalTerminatedProcesses", wintypes.DWORD),
    ]


class _JobObjectBasicLimitInformation(ctypes.Structure):
    _fields_ = [
        ("PerProcessUserTimeLimit", ctypes.c_longlong),
        ("PerJobUserTimeLimit", ctypes.c_longlong),
        ("LimitFlags", wintypes.DWORD),
        ("MinimumWorkingSetSize", ctypes.c_size_t),
        ("MaximumWorkingSetSize", ctypes.c_size_t),
        ("ActiveProcessLimit", wintypes.DWORD),
        ("Affinity", ctypes.c_size_t),
        ("PriorityClass", wintypes.DWORD),
        ("SchedulingClass", wintypes.DWORD),
    ]


class _IoCounters(ctypes.Structure):
    _fields_ = [
        ("ReadOperationCount", ctypes.c_ulonglong),
        ("WriteOperationCount", ctypes.c_ulonglong),
        ("OtherOperationCount", ctypes.c_ulonglong),
        ("ReadTransferCount", ctypes.c_ulonglong),
        ("WriteTransferCount", ctypes.c_ulonglong),
        ("OtherTransferCount", ctypes.c_ulonglong),
    ]


class _ByHandleFileInformation(ctypes.Structure):
    _fields_ = [
        ("FileAttributes", wintypes.DWORD),
        ("CreationTime", wintypes.FILETIME),
        ("LastAccessTime", wintypes.FILETIME),
        ("LastWriteTime", wintypes.FILETIME),
        ("VolumeSerialNumber", wintypes.DWORD),
        ("FileSizeHigh", wintypes.DWORD),
        ("FileSizeLow", wintypes.DWORD),
        ("NumberOfLinks", wintypes.DWORD),
        ("FileIndexHigh", wintypes.DWORD),
        ("FileIndexLow", wintypes.DWORD),
    ]


class _FileBasicInformation(ctypes.Structure):
    _fields_ = [
        ("CreationTime", ctypes.c_longlong),
        ("LastAccessTime", ctypes.c_longlong),
        ("LastWriteTime", ctypes.c_longlong),
        ("ChangeTime", ctypes.c_longlong),
        ("FileAttributes", wintypes.DWORD),
    ]


class _FileDispositionInformation(ctypes.Structure):
    _fields_ = [("DeleteFile", wintypes.BOOL)]


class _UnicodeString(ctypes.Structure):
    _fields_ = [
        ("Length", wintypes.USHORT),
        ("MaximumLength", wintypes.USHORT),
        ("Buffer", wintypes.LPWSTR),
    ]


class _ObjectAttributes(ctypes.Structure):
    _fields_ = [
        ("Length", wintypes.ULONG),
        ("RootDirectory", wintypes.HANDLE),
        ("ObjectName", ctypes.POINTER(_UnicodeString)),
        ("Attributes", wintypes.ULONG),
        ("SecurityDescriptor", ctypes.c_void_p),
        ("SecurityQualityOfService", ctypes.c_void_p),
    ]


class _IoStatusBlock(ctypes.Structure):
    _fields_ = [
        ("Status", ctypes.c_void_p),
        ("Information", ctypes.c_size_t),
    ]


class _JobObjectExtendedLimitInformation(ctypes.Structure):
    _fields_ = [
        ("BasicLimitInformation", _JobObjectBasicLimitInformation),
        ("IoInfo", _IoCounters),
        ("ProcessMemoryLimit", ctypes.c_size_t),
        ("JobMemoryLimit", ctypes.c_size_t),
        ("PeakProcessMemoryUsed", ctypes.c_size_t),
        ("PeakJobMemoryUsed", ctypes.c_size_t),
    ]


class WindowsKillOnCloseJob:
    """Own a Windows process tree after its root process exits."""

    JOB_OBJECT_BASIC_ACCOUNTING_INFORMATION = 1
    JOB_OBJECT_EXTENDED_LIMIT_INFORMATION = 9
    JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x00002000

    def __init__(self, handle: int) -> None:
        self._handle: int | None = handle
        self._lock = threading.Lock()

    @classmethod
    def attach(cls, process: subprocess.Popen[bytes]) -> WindowsKillOnCloseJob:
        kernel32 = cls._kernel32()
        job_handle = kernel32.CreateJobObjectW(None, None)
        if not job_handle:
            raise ctypes.WinError(ctypes.get_last_error())

        try:
            information = _JobObjectExtendedLimitInformation()
            information.BasicLimitInformation.LimitFlags = (
                cls.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
            )
            if not kernel32.SetInformationJobObject(
                job_handle,
                cls.JOB_OBJECT_EXTENDED_LIMIT_INFORMATION,
                ctypes.byref(information),
                ctypes.sizeof(information),
            ):
                raise ctypes.WinError(ctypes.get_last_error())

            process_handle = wintypes.HANDLE(int(process._handle))
            if not kernel32.AssignProcessToJobObject(job_handle, process_handle):
                raise ctypes.WinError(ctypes.get_last_error())
            return cls(int(job_handle))
        except BaseException:
            kernel32.CloseHandle(job_handle)
            raise

    @staticmethod
    def _kernel32():
        kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
        kernel32.CreateJobObjectW.argtypes = [ctypes.c_void_p, wintypes.LPCWSTR]
        kernel32.CreateJobObjectW.restype = wintypes.HANDLE
        kernel32.SetInformationJobObject.argtypes = [
            wintypes.HANDLE,
            ctypes.c_int,
            ctypes.c_void_p,
            wintypes.DWORD,
        ]
        kernel32.SetInformationJobObject.restype = wintypes.BOOL
        kernel32.AssignProcessToJobObject.argtypes = [
            wintypes.HANDLE,
            wintypes.HANDLE,
        ]
        kernel32.AssignProcessToJobObject.restype = wintypes.BOOL
        kernel32.TerminateJobObject.argtypes = [wintypes.HANDLE, wintypes.UINT]
        kernel32.TerminateJobObject.restype = wintypes.BOOL
        kernel32.QueryInformationJobObject.argtypes = [
            wintypes.HANDLE,
            ctypes.c_int,
            ctypes.c_void_p,
            wintypes.DWORD,
            ctypes.POINTER(wintypes.DWORD),
        ]
        kernel32.QueryInformationJobObject.restype = wintypes.BOOL
        kernel32.CloseHandle.argtypes = [wintypes.HANDLE]
        kernel32.CloseHandle.restype = wintypes.BOOL
        return kernel32

    def terminate(self) -> None:
        with self._lock:
            if self._handle is None:
                return
            self._terminate_and_wait(self._kernel32())

    def _terminate_and_wait(self, kernel32) -> None:
        handle = wintypes.HANDLE(self._handle)
        if not kernel32.TerminateJobObject(handle, 1):
            raise ctypes.WinError(ctypes.get_last_error())
        deadline = monotonic() + PROCESS_TERMINATION_TIMEOUT_SECONDS
        information = _JobObjectBasicAccountingInformation()
        while True:
            if not kernel32.QueryInformationJobObject(
                handle,
                self.JOB_OBJECT_BASIC_ACCOUNTING_INFORMATION,
                ctypes.byref(information),
                ctypes.sizeof(information),
                None,
            ):
                raise ctypes.WinError(ctypes.get_last_error())
            if information.ActiveProcesses == 0:
                return
            remaining = deadline - monotonic()
            if remaining <= 0:
                raise RuntimeError(
                    "Windows verification process-tree termination was not confirmed: "
                    f"Job Object still has {information.ActiveProcesses} active process(es)"
                )
            sleep(min(0.01, remaining))

    def close(self) -> None:
        with self._lock:
            if self._handle is None:
                return
            kernel32 = self._kernel32()
            try:
                # Closing the last handle only requests asynchronous termination.
                # Retain it until descendants release their output handles/CWD.
                self._terminate_and_wait(kernel32)
            finally:
                if not kernel32.CloseHandle(wintypes.HANDLE(self._handle)):
                    raise ctypes.WinError(ctypes.get_last_error())
                self._handle = None


@dataclass(frozen=True)
class ProcessTerminationBoundary:
    """Platform ownership retained until every verifier subprocess is released."""

    unix_process_group_id: int | None = None
    unix_graceful_termination_seconds: float = 0
    windows_job: WindowsKillOnCloseJob | None = None

    def close(self) -> None:
        if self.windows_job is not None:
            self.windows_job.close()


class VerificationTerminationRequested(KeyboardInterrupt):
    """Cancellation raised when an external termination signal is received."""

    def __init__(self, signal_number: int) -> None:
        super().__init__(f"verification received signal {signal_number}")
        self.signal_number = signal_number


ACTIVE_PROCESSES: set[subprocess.Popen[bytes]] = set()
PROCESS_TERMINATION_BOUNDARIES: dict[
    subprocess.Popen[bytes], ProcessTerminationBoundary
] = {}
ACTIVE_PROCESSES_LOCK = threading.Lock()
PROCESS_HANDOFF_LOCK = threading.Lock()
PROCESS_CANCELLATION_REQUESTED = threading.Event()


LaneAction = Callable[[Path | None], None]


@dataclass(frozen=True)
class VerificationLane:
    """One independently executable owner in the canonical verification plan."""

    name: str
    action: LaneAction
    isolate_action: bool = False
    internal_name: str | None = None
    deadline_group: str | None = None
    on_terminal: Callable[[BaseException | None], None] | None = None
    # A lane-specific wall-clock budget; None uses the pool's lane timeout.
    timeout_seconds: float | None = None


class LaneAdmission:
    """Pool-local latch: after a lane setup failure no later lane is admitted.

    A lane is admitted before its action starts; a worker whose action raised
    ``VerificationLaneSetupFailure`` closes the latch before the failure is
    published through its future, so every other lane was either admitted
    before the close or never starts, however late the main thread observes it.
    """

    def __init__(self) -> None:
        self._lock = threading.Lock()
        self._closed = False

    def admit(self, name: str) -> bool:
        del name  # Named for diagnostics and observation only.
        with self._lock:
            return not self._closed

    def close(self) -> None:
        with self._lock:
            self._closed = True


@dataclass(frozen=True)
class LaneResult:
    """Stable outcome and isolated output location for one verification lane."""

    name: str
    succeeded: bool
    duration_seconds: float
    log_path: Path
    error: str | None = None


class VerificationLanesFailed(RuntimeError):
    """Selected lanes ran to completion but at least one reported failure."""


class VerificationLaneSetupFailure(RuntimeError):
    """A parent-side lane launch/setup failure before usable child results."""


@dataclass(frozen=True)
class CiDotnetProject:
    """One exact test-project owner in the closed CI shard map."""

    relative_path: str
    requires_exclusive_local_coverage: bool = False
    requires_external_tools_fixture: bool = False

    @property
    def name(self) -> str:
        return Path(self.relative_path).stem


@dataclass(frozen=True)
class TrxTestFailure:
    """One resolved failed TRX result's error text, without captured test output."""

    identity: str
    message: str
    stack_trace: str


@dataclass(frozen=True)
class CiFailedProjectEvidence:
    """A failed CI project's uploadable diagnostics and what its report names.

    ``omissions`` are fixed public reasons; ``diagnostics`` hold the raw
    exception text and go only to the shard's own ``shard.log``.
    """

    paths: tuple[Path, ...]
    failed_tests: tuple[str, ...] | None
    omissions: tuple[str, ...] = ()
    diagnostics: tuple[str, ...] = ()


@dataclass(frozen=True)
class LocalDotnetCoverageStage:
    """One immutable test-output snapshot and its retained evidence location."""

    project: CiDotnetProject
    source_output: Path
    shadow_output: Path
    test_assembly: Path
    discovery_report: Path
    results_directory: Path
    source_hashes: dict[str, str]
    canonical_hashes: tuple[tuple[Path, str], ...]
    external_tools_source_root: Path | None = None
    external_tools_shadow_root: Path | None = None
    external_tools_hashes: dict[str, str] | None = None
    partition_part: DotnetPartitionPart | None = None
    fully_qualified_report: Path | None = None


@dataclass(frozen=True)
class DotnetTestPartition:
    """Declared exact type partition of one test project (ADR 0079 item 9)."""

    namespace: str
    listed_parts: tuple[tuple[str, ...], ...]  # parts 1..k-1; part k is every other type

    @property
    def part_count(self) -> int:
        return len(self.listed_parts) + 1


@dataclass(frozen=True)
class DotnetPartitionPart:
    """One 1-based part of a declared partition."""

    declaration: DotnetTestPartition
    index: int

    @property
    def label(self) -> str:
        return f"part-{self.index}-of-{self.declaration.part_count}"


@dataclass(frozen=True)
class VstestDiscoveryListing:
    """One fresh discovery of one assembly: ``--ListTests`` and real FQN listings."""

    display: Path
    fully_qualified: Path


@dataclass(frozen=True)
class DotnetPartitionAssemblyHashes:
    """The snapshot manifest's test-assembly hash and each part's current hash."""

    source: str
    parts: Mapping[int, str]


@dataclass(frozen=True)
class DotnetPartitionInventory:
    """Admitted identities of an exact partition, unfiltered and per part."""

    discovered: Counter[str]
    fully_qualified: frozenset[str]
    part_types: tuple[frozenset[str], ...]
    part_cases: tuple[Counter[str], ...]
    part_fully_qualified: tuple[frozenset[str], ...]
    stale_types: tuple[str, ...]


@dataclass(frozen=True)
class TestSessionOwnership:
    root: Path
    session: Path
    marker_bytes: bytes
    root_identity: tuple[int, int]
    sessions_identity: tuple[int, int]
    session_identity: tuple[int, int]
    marker_identity: tuple[int, int]
    custody: TestSessionCustody | None = None


@dataclass
class DirectoryCustody:
    path: Path
    identity: tuple[int, int]
    windows_handle: int | None


@dataclass
class TestSessionCustody:
    root: DirectoryCustody
    sessions: DirectoryCustody
    session_handle: int | None
    marker_handle: int | None


CI_DOTNET_SHARDS: dict[str, tuple[CiDotnetProject, ...]] = {
    "bootstrap": (
        CiDotnetProject(
            "tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj",
            requires_external_tools_fixture=True,
        ),
    ),
    "ui": (
        CiDotnetProject(
            "tests/NvtFwCombiner.UiSmoke.Tests/NvtFwCombiner.UiSmoke.Tests.csproj",
            requires_exclusive_local_coverage=True,
            requires_external_tools_fixture=True,
        ),
    ),
    "core": (
        CiDotnetProject(
            "tests/NvtFwCombiner.Domain.Tests/NvtFwCombiner.Domain.Tests.csproj",
        ),
        CiDotnetProject(
            "tests/NvtFwCombiner.Application.Tests/"
            "NvtFwCombiner.Application.Tests.csproj",
        ),
        CiDotnetProject(
            "tests/NvtFwCombiner.Infrastructure.Tests/"
            "NvtFwCombiner.Infrastructure.Tests.csproj",
        ),
        CiDotnetProject(
            "tests/NvtFwCombiner.ProfileContract.Tests/"
            "NvtFwCombiner.ProfileContract.Tests.csproj",
        ),
        CiDotnetProject(
            "tests/NvtFwCombiner.GoldenRegression.Tests/"
            "NvtFwCombiner.GoldenRegression.Tests.csproj",
        ),
        CiDotnetProject(
            "tests/NvtFwCombiner.Architecture.Tests/"
            "NvtFwCombiner.Architecture.Tests.csproj",
        ),
    ),
}
CI_BOOTSTRAP_COMPARISON = (
    "NvtFwCombiner.Bootstrap.Tests.IcFiles.IcRuleRouteComparisonTests"
)
# Exact nested types; the trailing dot excludes similarly named future types.
CI_BOOTSTRAP_PARTS: dict[str, tuple[str, ...]] = {
    **{
        f"bootstrap-group{index:02}": (
            f"{CI_BOOTSTRAP_COMPARISON}+Group{index:02}.",
            *((f"{CI_BOOTSTRAP_COMPARISON}.",) if index == 6 else ()),
        )
        for index in range(1, 9)
    },
    # The native-count theory ran V2 comparisons that item 53 deletes, so the
    # EdgeCounts types hold no tests. These parts take only the moved classes below.
    **{f"bootstrap-edgecounts{index:02}": () for index in range(1, 7)},
}
# Merge measured comparison pairs; three released slots admit two extra UI
# parts and the slow non-comparison catalog/CLI group without adding a job.
for merged, originals in (
    ("bootstrap-group03-08", ("bootstrap-group03", "bootstrap-group08")),
    ("bootstrap-group04-ec04", ("bootstrap-group04", "bootstrap-edgecounts04")),
    ("bootstrap-ec02-05", ("bootstrap-edgecounts02", "bootstrap-edgecounts05")),
):
    CI_BOOTSTRAP_PARTS[merged] = tuple(
        term for original in originals for term in CI_BOOTSTRAP_PARTS.pop(original)
    )
CI_BOOTSTRAP_PARTS["bootstrap-catalog-cli"] = tuple(
    f"NvtFwCombiner.Bootstrap.Tests.{type_name}."
    for type_name in (
        "IcFiles.IcRuleToolCommandComparisonTests",
        "AbMergeFormatRuntimeTests",
        "ReplaceCliCommandTests",
        "SavedRuleCliCommandTests",
        "AbMergeCliCommandTests",
        "BundleCliCommandTests",
        "StandardMergeCliCommandTests",
        "CliReportReceiptTests",
    )
)
# Move the four heaviest remainder classes into the four lightest measured
# parts (ADR 0079 amendment 2026-12-10); the remainder keeps every other type.
for part, type_name in (
    ("bootstrap-group05", "FirmwareInspectionSnapshotTests"),
    ("bootstrap-edgecounts06", "AcceptedSessionFileIdentityTests"),
    ("bootstrap-edgecounts01", "HeadlessInputSlotInspectionContractTests"),
    ("bootstrap-edgecounts03", "IcFiles.IcRuleGoldenExecutionTests"),
    ("bootstrap-ec02-05", "Nt51950Nt51951DiffDlmMaskCascade2GoldenTests"),
):
    CI_BOOTSTRAP_PARTS[part] += (f"NvtFwCombiner.Bootstrap.Tests.{type_name}.",)
BOOTSTRAP_TEST_PROJECT = "NvtFwCombiner.Bootstrap.Tests"
# The pre-push gate runs the Bootstrap tests that pin inventories and exact
# counts. Pull request #913 went red twice in CI on such counts.
PRE_PUSH_QUICK_TERMS = (
    "Inventory",
    "HasExact",
    "Exactly",
    "IcMetadataConsumerInspectionTests",
    "IcMetadataProjectionComparisonTests",
)
PRE_PUSH_QUICK_FILTER = "|".join(
    f"FullyQualifiedName~{term}" for term in PRE_PUSH_QUICK_TERMS
)


def ci_bootstrap_filter(shard: str) -> str | None:
    """Project the existing CI shard inventory onto one Bootstrap test filter."""

    if shard == "bootstrap":
        # The remainder excludes the comparison prefix and every named non-comparison type.
        return "&".join(
            f"FullyQualifiedName!~{term}"
            for term in dict.fromkeys((
                CI_BOOTSTRAP_COMPARISON,
                *(
                    term
                    for terms in CI_BOOTSTRAP_PARTS.values()
                    for term in terms
                    if not term.startswith(CI_BOOTSTRAP_COMPARISON)
                ),
            ))
        )
    if shard in CI_BOOTSTRAP_PARTS:
        return "|".join(f"FullyQualifiedName~{term}" for term in CI_BOOTSTRAP_PARTS[shard])
    return None


def ci_bootstrap_partition(discovered: Counter[str]) -> dict[str, Counter[str]]:
    """Assign every Bootstrap identity once, rejecting unlisted comparison classes.

    Every declared term must select a discovered test; otherwise a renamed or
    mistyped type would run unnoticed in the remainder.
    """

    parts: dict[str, Counter[str]] = {name: Counter() for name in ("bootstrap", *CI_BOOTSTRAP_PARTS)}
    unmatched = {(name, term) for name, terms in CI_BOOTSTRAP_PARTS.items() for term in terms}
    for identity, count in discovered.items():
        selecting = [
            (name, term)
            for name, terms in CI_BOOTSTRAP_PARTS.items()
            for term in terms
            if term.lower() in identity.lower()
        ]
        unmatched.difference_update(selecting)
        owners = list(dict.fromkeys(name for name, _term in selecting))
        if not owners and CI_BOOTSTRAP_COMPARISON.lower() not in identity.lower():
            owners = ["bootstrap"]
        if len(owners) != 1:
            raise RuntimeError(f"Bootstrap identity must select exactly one CI shard: {identity!r}: {owners}")
        parts[owners[0]][identity] += count
    stale = [
        f"{name}: {term}"
        for name, terms in CI_BOOTSTRAP_PARTS.items()
        for term in terms
        if (name, term) in unmatched
    ]
    if stale:
        raise RuntimeError(
            "Bootstrap CI declared terms select no discovered test: " + ", ".join(stale)
        )
    if any(not selected for selected in parts.values()):
        raise RuntimeError("Bootstrap CI partition selects zero tests")
    return parts


def require_ci_bootstrap_discovery(
    shard: str, discovery: Path, unfiltered: Path, fully_qualified: Path,
) -> Counter[str]:
    """Bind real filter identities to the complete listing and admit this part."""

    complete = parse_vstest_discovery(unfiltered)
    names = parse_vstest_fully_qualified_listing(fully_qualified)
    require_partition_binding(set(complete), names, description="Bootstrap CI")
    selected = ci_bootstrap_partition(complete)[shard]
    if parse_vstest_discovery(discovery) != selected:
        raise RuntimeError(f"{shard} discovery differs from its declared Bootstrap partition")
    return complete


def ci_partition_approved_skips(
    project: CiDotnetProject,
    complete: Counter[str],
    selected: Counter[str],
    producer_platform: str = CI_DOTNET_PRODUCER_PLATFORM,
) -> Counter[str]:
    """Require every approved skip in the complete discovery, then keep this part's."""

    approved = approved_platform_skip_identities(project, producer_platform)
    missing = approved - complete
    if missing:
        raise RuntimeError(
            f"{project.name} approved skipped tests are missing from the complete "
            f"discovery: {sorted(missing)}"
        )
    return approved & selected


INFRASTRUCTURE_TEST_PROJECT = "NvtFwCombiner.Infrastructure.Tests"
INFRASTRUCTURE_VSTEST_SETTINGS = (
    "xUnit.ParallelizeTestCollections=false",
    "xUnit.MaxParallelThreads=1",
    "xUnit.DiagnosticMessages=true",
    "xUnit.LongRunningTestSeconds=30",
)
UISMOKE_TEST_PROJECT = "NvtFwCombiner.UiSmoke.Tests"
# Caller-set capture and input overrides of UiSmoke; the verifier never sets them.
LOCAL_PARTITION_OVERRIDE_ENVIRONMENT_VARIABLES = (
    "NFC_VISUAL_OUTPUT_DIR",
    "NFC_VISUAL_STAGE",
    "NFC_UI_REFERENCE_CAPTURE_DIR",
    "NFC_REPORT_VISUAL_INPUT",
)
DOTNET_PARTITION_EVIDENCE_SCHEMA_VERSION = 1
VSTEST_IDENTIFIER_SEGMENT = r"[A-Za-z_][A-Za-z0-9_]*"
# Board decision 128 declares k=3; the 2026-12-05 ADR 0079 amendment balances
# these same lists using Release/Coverlet TRX. New types enter the complement.
# On 2026-12-19 four whole types moved out of part 3 (the complement) after a
# local Release TRX showed part 3 at 45% of the UiSmoke test time.
UISMOKE_PARTITION_PART_1 = (
    "CtrlRamExternalGoldenTests",
    "CustomizedMergeMappingTests",
    "DesktopCaptureProcessTests",
    "FirmwareBrowseProcessSmokeTests",
    "FirmwareInspectionSlotTests",
    "FirstWorkflowActivationTests",
    "ForegroundLoadingStateTests",
    "GeneralWorkflowTests",
    "HexEditorLoadOrderingTests",
    "HexViewportVisibleCellTests",
    "NavigationCheckedStateTests",
    "ReportHistoryPersistenceTests",
    "ReportInputFeedbackTests",
    "ReportProjectionConcurrencyTests",
    "ReportRawCopyTests",
    "ReportReviewHistoryTests",
    "RunAndHexEditorTests",
    "ScriptSettingsTests",
    "ShellNavigationSystemTests",
    "ShellScreenInventoryTests",
    "SpaciousPanelTests",
    "ToolchainSettingsTests",
    "VendorOptionsDialogTests",
    "WorkflowInspectionLifecycleTests",
)
UISMOKE_PARTITION_PART_2 = (
    "AbDpMetadataTests",
    "AbMemoryLayoutControlTests",
    "BuildCompletionToastTests",
    "BuildOutcomeTests",
    "CtrlRamDpVersionTests",
    "CtrlRamIssueTests",
    "CtrlRamLaunchTests",
    "CtrlRamWorkflowTests",
    "FirmwareMismatchNoticeTests",
    "HexEditorBorderRoleTests",
    "HomeWorkflowCardVerticalAlignmentDiagnosticTests",
    "LocalStateIsolationTests",
    "LocalStateSaveNoticeTests",
    "MergeIssueHostTests",
    "MergeIssueProjectionTests",
    "MergeWorkflowTests",
    "MergeWorkspaceLayoutTests",
    "MergeWorkspaceNarrowTests",
    "ModeSelectorBindingTests",
    "NavigationFocusIndicatorTests",
    "Nt51925AdmissionSettingsTests",
    "OutputConfirmationTests",
    "OutputDeliveryReferenceTests",
    "ReleaseExampleScreenshots",
    "ReplaceSurfaceCompatibilityTests",
    "ReportChangesLayoutTests",
    "ReportHexDiffViewportAdapterTests",
    "ReportImportOutcomeControlTests",
    "ReportWindowedListViewModelTests",
    "RepositoryPathsTests",
    "RunReportsListTests",
    "StandardMemoryLayoutControlTests",
    "SupportMatrixInteractionTests",
    "VersionManagementSettingsTests",
)
# One declaration for the local collector and hosted CI producers.
DOTNET_TEST_PARTITIONS: dict[str, DotnetTestPartition] = {
    UISMOKE_TEST_PROJECT: DotnetTestPartition(
        UISMOKE_TEST_PROJECT,
        (UISMOKE_PARTITION_PART_1, UISMOKE_PARTITION_PART_2),
    ),
}

CI_UI_PARTS: dict[str, DotnetPartitionPart] = {
    f"ui-part{index}": DotnetPartitionPart(DOTNET_TEST_PARTITIONS[UISMOKE_TEST_PROJECT], index)
    for index in range(1, DOTNET_TEST_PARTITIONS[UISMOKE_TEST_PROJECT].part_count + 1)
}
CI_DOTNET_SHARDS = {
    "bootstrap": CI_DOTNET_SHARDS["bootstrap"],
    **{name: CI_DOTNET_SHARDS["bootstrap"] for name in CI_BOOTSTRAP_PARTS},
    **{name: CI_DOTNET_SHARDS["ui"] for name in CI_UI_PARTS},
    "core": CI_DOTNET_SHARDS["core"],
}


def ci_dotnet_filter(shard: str) -> str | None:
    """Use the declared owner of each hosted partition's filter."""

    return (
        dotnet_partition_filter(CI_UI_PARTS[shard])
        if shard in CI_UI_PARTS else ci_bootstrap_filter(shard)
    )


def discover_ci_ui_partition(
    dotnet: str, test_assembly: Path, project: CiDotnetProject, shard: str,
    results_directory: Path, environment: dict[str, str], log_path: Path,
) -> tuple[Counter[str], tuple[Path, ...]]:
    """Admit every real filtered listing with the local exact checker before tests.

    Other parts' admission listings stay local; each producer uploads its own
    listing pair, and the finalizer repeats the proof across those producers.
    """

    unfiltered = VstestDiscoveryListing(
        results_directory / "unfiltered-tests.txt", results_directory / "unfiltered-fqn.txt",
    )
    listings: dict[int, VstestDiscoveryListing] = {}
    for name, part in CI_UI_PARTS.items():
        directory = results_directory if name == shard else results_directory / "admission" / name
        directory.mkdir(parents=True, exist_ok=True)
        listing = VstestDiscoveryListing(
            directory / "discovered-tests.txt", directory / "discovered-fqn.txt",
        )
        expression = dotnet_partition_filter(part)
        if name != shard:
            run(
                dotnet_vstest_discovery_command(dotnet, test_assembly, test_case_filter=expression),
                environment=environment, log_path=require_fresh_listing_path(listing.display),
            )
        run(
            dotnet_vstest_fully_qualified_discovery_command(
                dotnet, test_assembly, require_fresh_listing_path(listing.fully_qualified),
                test_case_filter=expression,
            ),
            environment=environment, log_path=log_path,
        )
        listings[part.index] = listing
    inventory = require_exact_partition(
        DOTNET_TEST_PARTITIONS[project.name], unfiltered, listings, project=project,
    )
    return inventory.discovered, (listings[CI_UI_PARTS[shard].index].fully_qualified,)


def remaining_timeout(timeout_seconds: float | None = None) -> float | None:
    """Return a command timeout bounded by every active verification deadline."""

    deadlines = tuple(
        deadline
        for deadline in (LANE_DEADLINE.get(), CLEANUP_DEADLINE.get())
        if deadline is not None
    )
    if not deadlines:
        return timeout_seconds
    remaining = min(deadline - monotonic() for deadline in deadlines)
    if remaining <= 0:
        raise subprocess.TimeoutExpired("verification lane", 0)
    return min(timeout_seconds, remaining) if timeout_seconds is not None else remaining


def force_kill_unix_process_group(
    process: subprocess.Popen[bytes],
    process_group_id: int,
) -> OSError | None:
    """Attempt one group-wide SIGKILL, retaining a root fallback and its error."""

    try:
        os.killpg(process_group_id, signal.SIGKILL)
    except ProcessLookupError:
        if process.poll() is None:
            process.kill()
    except OSError as error:
        if process.poll() is None:
            process.kill()
        return error
    return None


def terminate_process_tree(
    process: subprocess.Popen[bytes],
    boundary: ProcessTerminationBoundary | None = None,
) -> None:
    """Terminate a timed-out verifier command together with every descendant."""

    if boundary is None:
        with ACTIVE_PROCESSES_LOCK:
            boundary = PROCESS_TERMINATION_BOUNDARIES.get(process)
    root_is_running = process.poll() is None
    tree_termination_error: RuntimeError | None = None
    if sys.platform == "win32":
        if boundary is not None and boundary.windows_job is not None:
            try:
                boundary.windows_job.terminate()
            except OSError as error:
                tree_termination_error = RuntimeError(
                    "Windows verification process-tree termination was not "
                    f"confirmed: Job Object termination failed with {error}"
                )
        else:
            try:
                result = subprocess.run(
                    ["taskkill", "/PID", str(process.pid), "/T", "/F"],
                    check=False,
                    stdout=subprocess.DEVNULL,
                    stderr=subprocess.DEVNULL,
                    timeout=PROCESS_TERMINATION_TIMEOUT_SECONDS,
                )
                if result.returncode != 0:
                    tree_termination_error = RuntimeError(
                        "Windows verification process-tree termination was not "
                        f"confirmed: taskkill returned exit code {result.returncode}"
                    )
            except (OSError, subprocess.TimeoutExpired) as error:
                tree_termination_error = RuntimeError(
                    "Windows verification process-tree termination was not "
                    f"confirmed: taskkill failed with {type(error).__name__}: {error}"
                )
        if tree_termination_error is not None and root_is_running:
            process.kill()
    else:
        process_group_id = (
            boundary.unix_process_group_id if boundary is not None else process.pid
        )
        graceful_seconds = (
            boundary.unix_graceful_termination_seconds if boundary is not None else 0
        )
        if graceful_seconds > 0:
            try:
                os.killpg(process_group_id, signal.SIGTERM)
            except ProcessLookupError:
                pass
            except OSError:
                # Graceful shutdown is best-effort; the owned group must still
                # reach the mandatory SIGKILL boundary below.
                pass
            else:
                try:
                    process.wait(timeout=graceful_seconds)
                except subprocess.TimeoutExpired:
                    pass
        first_kill_error = force_kill_unix_process_group(process, process_group_id)
        if first_kill_error is not None:
            retry_kill_error = force_kill_unix_process_group(process, process_group_id)
            if retry_kill_error is not None:
                tree_termination_error = RuntimeError(
                    "Unix verification process-group termination was not "
                    "confirmed: killpg failed with "
                    f"{type(first_kill_error).__name__}: {first_kill_error}; "
                    "retry failed with "
                    f"{type(retry_kill_error).__name__}: {retry_kill_error}"
                )
    try:
        process.wait(timeout=PROCESS_TERMINATION_TIMEOUT_SECONDS)
    except subprocess.TimeoutExpired:
        if sys.platform == "win32":
            process.kill()
        else:
            process_group_id = (
                boundary.unix_process_group_id if boundary is not None else process.pid
            )
            retry_kill_error = force_kill_unix_process_group(process, process_group_id)
            if retry_kill_error is not None:
                if tree_termination_error is None:
                    tree_termination_error = RuntimeError(
                        "Unix verification process-group termination was not "
                        "confirmed: retry killpg failed with "
                        f"{type(retry_kill_error).__name__}: {retry_kill_error}"
                    )
        process.wait(timeout=PROCESS_TERMINATION_TIMEOUT_SECONDS)
    if tree_termination_error is not None:
        raise tree_termination_error


def terminate_active_processes() -> None:
    """Terminate every detached command currently owned by interrupted verification."""

    with ACTIVE_PROCESSES_LOCK:
        active_processes = tuple(
            (process, PROCESS_TERMINATION_BOUNDARIES.get(process))
            for process in ACTIVE_PROCESSES
        )
    errors: list[Exception] = []
    for process, boundary in active_processes:
        try:
            if boundary is None:
                terminate_process_tree(process)
            else:
                terminate_process_tree(process, boundary)
        except Exception as error:
            errors.append(error)
    if errors:
        details = "; ".join(f"{type(error).__name__}: {error}" for error in errors)
        raise RuntimeError(
            f"failed to terminate {len(errors)} active process tree(s): {details}"
        ) from errors[0]


def cancel_active_processes_after_handoffs() -> None:
    """Block new process creation and clean up after in-flight handoffs finish."""

    PROCESS_CANCELLATION_REQUESTED.set()
    with PROCESS_HANDOFF_LOCK:
        terminate_active_processes()


def process_group_options() -> dict[str, int] | dict[str, bool]:
    """Give every owned command a race-free platform termination boundary."""

    if sys.platform == "win32":
        if os.environ.get(INTERNAL_LANE_ENVIRONMENT_VARIABLE) == "1":
            return {"creationflags": WINDOWS_CREATE_SUSPENDED}
        return {
            "creationflags": (
                WINDOWS_CREATE_NEW_PROCESS_GROUP | WINDOWS_CREATE_SUSPENDED
            )
        }
    return {"start_new_session": True}


def register_active_process(
    process: subprocess.Popen[bytes],
    *,
    graceful_termination_seconds: float = 0,
) -> None:
    if sys.platform == "win32":
        boundary = ProcessTerminationBoundary(
            windows_job=WindowsKillOnCloseJob.attach(process)
        )
    else:
        try:
            process_group_id = os.getpgid(process.pid)
        except ProcessLookupError:
            process_group_id = process.pid
        boundary = ProcessTerminationBoundary(
            unix_process_group_id=process_group_id,
            unix_graceful_termination_seconds=graceful_termination_seconds,
        )
    with ACTIVE_PROCESSES_LOCK:
        PROCESS_TERMINATION_BOUNDARIES[process] = boundary
        ACTIVE_PROCESSES.add(process)


def resume_active_process(process: subprocess.Popen[bytes]) -> None:
    """Start a Windows process only after its kill-on-close Job Object is attached."""

    if sys.platform != "win32":
        return
    ntdll = ctypes.WinDLL("ntdll")
    ntdll.NtResumeProcess.argtypes = [wintypes.HANDLE]
    ntdll.NtResumeProcess.restype = wintypes.LONG
    status = ntdll.NtResumeProcess(wintypes.HANDLE(int(process._handle)))
    if status < 0:
        raise OSError(
            f"NtResumeProcess failed with NTSTATUS 0x{status & 0xFFFFFFFF:08x}"
        )


def activate_owned_process(
    process: subprocess.Popen[bytes],
    *,
    graceful_termination_seconds: float = 0,
) -> None:
    """Register the termination boundary before allowing a verifier process to run."""

    register_active_process(
        process,
        graceful_termination_seconds=graceful_termination_seconds,
    )
    resume_active_process(process)


@contextmanager
def handle_external_termination():
    """Translate SIGTERM into the verifier's owned-process cancellation path."""

    cancellation_was_requested = PROCESS_CANCELLATION_REQUESTED.is_set()

    def restore_cancellation_state() -> None:
        if cancellation_was_requested:
            PROCESS_CANCELLATION_REQUESTED.set()
        else:
            PROCESS_CANCELLATION_REQUESTED.clear()

    if threading.current_thread() is not threading.main_thread():
        try:
            yield
        finally:
            restore_cancellation_state()
        return

    def request_termination(signal_number: int, _frame: object) -> None:
        PROCESS_CANCELLATION_REQUESTED.set()
        raise VerificationTerminationRequested(signal_number)

    previous_handler = signal.signal(signal.SIGTERM, request_termination)
    try:
        yield
    finally:
        signal.signal(signal.SIGTERM, previous_handler)
        restore_cancellation_state()


@contextmanager
def defer_termination_signals_during_process_handoff():
    """Replay main-thread interrupts only after a created process has an owner."""

    if threading.current_thread() is not threading.main_thread():
        yield
        return

    deferred_signal: int | None = None

    def remember_interrupt(signal_number: int, _frame: object) -> None:
        nonlocal deferred_signal
        if deferred_signal is None:
            deferred_signal = signal_number

    signal_numbers = (signal.SIGINT, signal.SIGTERM)
    previous_handlers = {
        signal_number: signal.signal(signal_number, remember_interrupt)
        for signal_number in signal_numbers
    }
    try:
        yield
    finally:
        for signal_number, previous_handler in previous_handlers.items():
            signal.signal(signal_number, previous_handler)
        if deferred_signal is not None:
            signal.raise_signal(deferred_signal)


def unregister_active_process(process: subprocess.Popen[bytes]) -> None:
    with ACTIVE_PROCESSES_LOCK:
        ACTIVE_PROCESSES.discard(process)
        boundary = PROCESS_TERMINATION_BOUNDARIES.pop(process, None)
    if boundary is not None:
        boundary.close()


def start_owned_process(
    command: list[str],
    *,
    cwd: Path,
    environment: dict[str, str] | None,
    stdout: object | None = None,
    stderr: object | None = None,
    graceful_termination_seconds: float = 0,
) -> subprocess.Popen[bytes]:
    """Create and register a process inside one cancellation-safe exception scope."""

    process: subprocess.Popen[bytes] | None = None
    try:
        with PROCESS_HANDOFF_LOCK:
            if PROCESS_CANCELLATION_REQUESTED.is_set():
                raise RuntimeError("verification process creation was cancelled")
            with defer_termination_signals_during_process_handoff():
                process = subprocess.Popen(
                    command,
                    cwd=cwd,
                    stdout=stdout,
                    stderr=stderr,
                    env=environment,
                    **process_group_options(),
                )
                if graceful_termination_seconds > 0:
                    activate_owned_process(
                        process,
                        graceful_termination_seconds=graceful_termination_seconds,
                    )
                else:
                    activate_owned_process(process)
        return process
    except BaseException:
        if process is not None:
            try:
                terminate_process_tree(process)
            finally:
                unregister_active_process(process)
        raise


def command_timing_line(started_at: float) -> str:
    """Render one stable duration record for the immediately preceding command."""

    return f"Command timing: {monotonic() - started_at:.1f}s"


def run(
    command: list[str],
    *,
    cwd: Path = ROOT,
    environment: dict[str, str] | None = None,
    log_path: Path | None = None,
    mirror_log_path: Path | None = None,
    timeout_seconds: float | None = None,
    graceful_termination_seconds: float = 0,
) -> None:
    if log_path is None:
        command_started_at = monotonic()
        print(f"\n> {' '.join(command)}", flush=True)
        try:
            process = start_owned_process(
                command,
                cwd=cwd,
                environment=environment,
                graceful_termination_seconds=graceful_termination_seconds,
            )
            try:
                return_code = process.wait(timeout=remaining_timeout(timeout_seconds))
            except (subprocess.TimeoutExpired, KeyboardInterrupt):
                terminate_process_tree(process)
                raise
            finally:
                unregister_active_process(process)
            if return_code != 0:
                raise subprocess.CalledProcessError(return_code, command)
        finally:
            print(command_timing_line(command_started_at), flush=True)
        return

    _run_to_logs(
        command,
        log_paths=(log_path, mirror_log_path),
        cwd=cwd,
        environment=environment,
        echo=False,
        timeout_seconds=timeout_seconds,
        graceful_termination_seconds=graceful_termination_seconds,
    )


def write_console_text(text: str) -> None:
    """Write diagnostics without letting a legacy console encoding fail the gate."""

    encoding = getattr(sys.stdout, "encoding", None)
    if encoding:
        text = text.encode(encoding, errors="backslashreplace").decode(encoding)
    sys.stdout.write(text)


def stream_log_tail(
    primary_path: Path,
    *,
    start_offset: int,
    mirror_paths: Sequence[Path] = (),
    echo: bool,
) -> None:
    """Stream an appended log segment to mirrors and optional console output."""

    if not mirror_paths and not echo:
        return
    for mirror_path in mirror_paths:
        mirror_path.parent.mkdir(parents=True, exist_ok=True)
    decoder = codecs.getincrementaldecoder("utf-8")(errors="replace") if echo else None
    with primary_path.open("rb") as source, ExitStack() as stack:
        source.seek(start_offset)
        mirrors = tuple(
            stack.enter_context(mirror_path.open("ab")) for mirror_path in mirror_paths
        )
        while chunk := source.read(LOG_STREAM_CHUNK_BYTES):
            for mirror in mirrors:
                mirror.write(chunk)
            if decoder is not None:
                write_console_text(decoder.decode(chunk))
        if decoder is not None:
            write_console_text(decoder.decode(b"", final=True))


def _run_to_logs(
    command: list[str],
    *,
    log_paths: tuple[Path | None, ...],
    cwd: Path,
    environment: dict[str, str] | None,
    echo: bool,
    timeout_seconds: float | None = None,
    graceful_termination_seconds: float = 0,
) -> None:
    """Run one command while writing identical output to one or two log files."""

    unique_paths = tuple(dict.fromkeys(path for path in log_paths if path is not None))
    if not unique_paths:
        raise ValueError("captured verification command requires at least one log path")
    primary_path = unique_paths[0]
    primary_path.parent.mkdir(parents=True, exist_ok=True)
    start_offset = primary_path.stat().st_size if primary_path.exists() else 0
    command_started_at = monotonic()
    try:
        with primary_path.open("a", encoding="utf-8", newline="\n") as primary:
            print(f"\n> {' '.join(command)}", file=primary, flush=True)
            try:
                process = start_owned_process(
                    command,
                    cwd=cwd,
                    stdout=primary,
                    stderr=subprocess.STDOUT,
                    environment=environment,
                    graceful_termination_seconds=graceful_termination_seconds,
                )
                try:
                    return_code = process.wait(
                        timeout=remaining_timeout(timeout_seconds)
                    )
                except (subprocess.TimeoutExpired, KeyboardInterrupt):
                    terminate_process_tree(process)
                    raise
                finally:
                    unregister_active_process(process)
            finally:
                print(
                    command_timing_line(command_started_at),
                    file=primary,
                    flush=True,
                )
        stream_log_tail(
            primary_path,
            start_offset=start_offset,
            mirror_paths=unique_paths[1:],
            echo=echo,
        )
        if return_code != 0:
            raise subprocess.CalledProcessError(return_code, command)
    except (subprocess.TimeoutExpired, KeyboardInterrupt):
        stream_log_tail(
            primary_path,
            start_offset=start_offset,
            mirror_paths=unique_paths[1:],
            echo=echo,
        )
        raise


def run_with_log(
    command: list[str],
    log_path: Path,
    *,
    cwd: Path = ROOT,
    environment: dict[str, str] | None = None,
) -> None:
    print(f"\n> {' '.join(command)}", flush=True)
    log_path.unlink(missing_ok=True)
    _run_to_logs(
        command,
        log_paths=(log_path,),
        cwd=cwd,
        environment=environment,
        echo=True,
    )


def verify_structure(log_path: Path | None = None) -> None:
    verify_structure_sync(log_path)
    verify_structure_postchecks(log_path)


def verify_structure_sync(log_path: Path | None = None) -> None:
    run([sys.executable, "scripts/sync_derived.py"], log_path=log_path)


def verify_structure_postchecks(log_path: Path | None = None) -> None:
    run([sys.executable, "eng/ic-tree/build_receipt.py", "--root", "profiles/ic-files", "--check"], log_path=log_path)
    verify_confidential_reference_paths()
    verify_confidential_reference_manifest()
    run([sys.executable, "scripts/validate_repository.py"], log_path=log_path)
    run([sys.executable, "scripts/polytail_check.py"], log_path=log_path)
    run(
        [sys.executable, str(CTRL_RAM_SENTINEL_CREATOR), "--dry-run"],
        log_path=log_path,
    )


# Spreadsheets, scripts and memory-map headers follow the intake classification (scripts/intake_ic_reference.py).
# These patterns add the source files that intake treats by name only.
CONFIDENTIAL_REFERENCE_PATTERNS = (
    "**/Combiner.c",
    "**/ap_fwconfig.c",
    "refcode/flashmap/**",
)


_INTAKE_REFERENCE_MODULE = None


def _intake_reference_module():
    global _INTAKE_REFERENCE_MODULE
    if _INTAKE_REFERENCE_MODULE is None:
        spec = importlib.util.spec_from_file_location(
            "intake_ic_reference", Path(__file__).resolve().parent / "intake_ic_reference.py"
        )
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        _INTAKE_REFERENCE_MODULE = module
    return _INTAKE_REFERENCE_MODULE


def is_confidential_reference_path(path: str) -> bool:
    if _intake_reference_module().is_confidential_path(path):
        return True
    normalized = path.replace("\\", "/").casefold()
    return any(
        fnmatch(normalized, pattern.casefold())
        or fnmatch(normalized, pattern.replace("**/", "").casefold())
        for pattern in CONFIDENTIAL_REFERENCE_PATTERNS
    )


def verify_confidential_reference_paths() -> None:
    tracked = subprocess.check_output(
        ["git", "ls-files", "--cached", "-z"], cwd=ROOT
    ).decode("utf-8").split("\0")
    blocked = sorted(
        path for path in tracked
        if path and is_confidential_reference_path(path)
    )
    if blocked:
        raise RuntimeError(
            "confidential reference files must be held privately: "
            + ", ".join(blocked)
        )


def verify_confidential_reference_manifest() -> None:
    schema = json.loads((ROOT / "docs/contracts/confidential-references-v1.schema.json").read_text(encoding="utf-8"))
    manifest = json.loads((ROOT / "docs/references/confidential-references.json").read_text(encoding="utf-8"))
    properties = schema["properties"]
    item_schema = properties["entries"]["items"]
    if not isinstance(manifest, dict) or set(manifest) != set(schema["required"]):
        raise RuntimeError("invalid confidential reference manifest fields")
    if type(manifest["schemaVersion"]) is not int or manifest["schemaVersion"] != properties["schemaVersion"]["const"]:
        raise RuntimeError("invalid confidential reference manifest version")
    entries = manifest["entries"]
    if not isinstance(entries, list) or len(entries) < properties["entries"]["minItems"]:
        raise RuntimeError("confidential reference manifest must contain entries")
    ids: set[str] = set()
    entry_properties = item_schema["properties"]
    for entry in entries:
        if not isinstance(entry, dict) or set(entry) != set(item_schema["required"]):
            raise RuntimeError("invalid confidential reference entry fields")
        identifier = entry["id"]
        digest = entry["sha256"]
        size = entry["sizeBytes"]
        if (
            not isinstance(identifier, str)
            or re.fullmatch(entry_properties["id"]["pattern"], identifier) is None
            or identifier in ids
            or not isinstance(digest, str)
            or re.fullmatch(entry_properties["sha256"]["pattern"], digest) is None
            or type(size) is not int
            or size < entry_properties["sizeBytes"]["minimum"]
            or entry["kind"] not in entry_properties["kind"]["enum"]
        ):
            raise RuntimeError("invalid or duplicate confidential reference entry")
        ids.add(identifier)


def verify_repository_scripts(
    log_path: Path | None = None,
    pattern: str = "test_*.py",
) -> None:
    overrides = [
        name
        for name in PYTHON_COVERAGE_OVERRIDE_ENVIRONMENT_VARIABLES
        if os.environ.get(name, "").strip()
    ]
    if overrides:
        raise RuntimeError(
            "Python test environment overrides are forbidden: " + ", ".join(overrides)
        )
    repository_script_test_shards()
    paths = tuple(
        path
        for path in sorted(REPOSITORY_SCRIPT_TESTS.glob("test_*.py"))
        if fnmatch(path.name, pattern)
    )
    if not paths:
        raise RuntimeError(f"no repository-script tests match: {pattern}")
    # This shard runs the SDK catalog builds. Test names show which one a timeout hit.
    build_pattern = dict(REPOSITORY_SCRIPT_TEST_SHARDS).get("repository-scripts-r")
    verbosity = ["-v"] if build_pattern is not None and all(
        fnmatch(path.name, build_pattern) for path in paths
    ) else []
    with tempfile.TemporaryDirectory(prefix="nfc-script-pytest-") as temporary:
        run(
            [
                sys.executable,
                "-m",
                "pytest",
                *verbosity,
                # The 25 slowest tests of each shard go to the CI log, so shard balance uses measured seconds.
                "--durations=25",
                "-p",
                "no:cacheprovider",
                f"--confcutdir={REPOSITORY_SCRIPT_TESTS}",
                f"--basetemp={Path(temporary) / 'base'}",
                *(str(path) for path in paths),
            ],
            log_path=log_path,
        )


def is_reparse_point(path: Path) -> bool:
    """Return whether a path is a symbolic link or Windows junction."""

    try:
        status = os.lstat(path)
    except FileNotFoundError:
        return False
    attributes = getattr(status, "st_file_attributes", 0)
    return stat.S_ISLNK(status.st_mode) or bool(
        attributes & getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400)
    )


def normalized_filesystem_path(path: Path) -> str:
    """Return one stable host-native identity for an already absolute path."""

    return os.path.normcase(str(path.resolve(strict=False)))


def validate_existing_path_components(path: Path, *, description: str) -> Path:
    """Reject every existing link, junction, or reparse component without writes."""

    absolute = path.absolute()
    anchor = Path(absolute.anchor)
    current = anchor
    try:
        relative = absolute.relative_to(anchor)
    except ValueError as error:
        raise RuntimeError(f"invalid absolute {description}: {path}") from error
    for part in relative.parts:
        current = current.parent if part == ".." else current / part
        if is_reparse_point(current):
            raise RuntimeError(
                f"symbolic link or junction/reparse-point {description} is forbidden: "
                f"{current}"
            )
    resolved = path.resolve(strict=False)
    resolved_anchor = Path(resolved.anchor)
    current = resolved_anchor
    for part in resolved.relative_to(resolved_anchor).parts:
        current /= part
        if is_reparse_point(current):
            raise RuntimeError(
                f"symbolic link or junction/reparse-point {description} is forbidden: "
                f"{current}"
            )
    return resolved


def filesystem_paths_overlap(first: Path, second: Path) -> bool:
    """Return whether either normalized path contains the other."""

    first_identity = normalized_filesystem_path(first)
    second_identity = normalized_filesystem_path(second)
    try:
        common = os.path.commonpath((first_identity, second_identity))
    except ValueError:
        return False
    return common in {first_identity, second_identity}


def validate_test_area_root(path: Path, *, may_create: bool) -> Path:
    """Validate one canonical test area before any verifier-owned write."""

    if not path.is_absolute():
        raise RuntimeError(f"{TEST_AREA_ENVIRONMENT_VARIABLE} must be absolute")
    root = validate_existing_path_components(path, description="test-area root")
    if root == Path(root.anchor).resolve(strict=False):
        raise RuntimeError("test-area root cannot be a filesystem root")
    if filesystem_paths_overlap(root, ROOT):
        raise RuntimeError("test-area root and repository must not overlap")
    if root.exists():
        if not root.is_dir():
            raise RuntimeError("test-area root must be a directory")
    elif not may_create:
        raise RuntimeError("local test-area root must be an existing directory")
    return root


def resolve_test_area_root() -> tuple[Path, bool]:
    """Resolve the local declaration or the exact GitHub runner-derived root."""

    declared = os.environ.get(TEST_AREA_ENVIRONMENT_VARIABLE)
    if os.environ.get("GITHUB_ACTIONS") != "true":
        if declared is None or not declared.strip():
            raise RuntimeError(
                f"local verification requires explicit {TEST_AREA_ENVIRONMENT_VARIABLE}"
            )
        return validate_test_area_root(Path(declared), may_create=False), False

    runner_temp_value = os.environ.get("RUNNER_TEMP")
    if runner_temp_value is None or not runner_temp_value.strip():
        raise RuntimeError("GitHub Actions verification requires RUNNER_TEMP")
    runner_temp = Path(runner_temp_value)
    if not runner_temp.is_absolute():
        raise RuntimeError("RUNNER_TEMP must be absolute")
    runner_temp = validate_existing_path_components(
        runner_temp, description="GitHub runner temporary root"
    )
    if not runner_temp.is_dir():
        raise RuntimeError("RUNNER_TEMP must be an existing directory")
    derived = validate_test_area_root(
        runner_temp / "NvtFwCombiner-TestArea", may_create=True
    )
    if declared is not None and declared.strip():
        declared_root = validate_test_area_root(Path(declared), may_create=True)
        if normalized_filesystem_path(declared_root) != normalized_filesystem_path(
            derived
        ):
            raise RuntimeError(
                f"{TEST_AREA_ENVIRONMENT_VARIABLE} conflicts with RUNNER_TEMP-derived root"
            )
    return derived, True


def test_session_marker_bytes(root: Path, session: Path) -> bytes:
    """Bind one session marker to its schema, normalized owner, and identity."""

    document = {
        "normalizedRoot": normalized_filesystem_path(root),
        "schemaVersion": TEST_SESSION_MARKER_SCHEMA_VERSION,
        "sessionId": session.name,
    }
    return (json.dumps(document, sort_keys=True) + "\n").encode("utf-8")


def _windows_file_api():
    kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel32.CreateFileW.argtypes = [
        wintypes.LPCWSTR,
        wintypes.DWORD,
        wintypes.DWORD,
        ctypes.c_void_p,
        wintypes.DWORD,
        wintypes.DWORD,
        wintypes.HANDLE,
    ]
    kernel32.CreateFileW.restype = wintypes.HANDLE
    kernel32.GetFileInformationByHandle.argtypes = [
        wintypes.HANDLE,
        ctypes.POINTER(_ByHandleFileInformation),
    ]
    kernel32.GetFileInformationByHandle.restype = wintypes.BOOL
    kernel32.GetFileInformationByHandleEx.argtypes = [
        wintypes.HANDLE,
        ctypes.c_int,
        ctypes.c_void_p,
        wintypes.DWORD,
    ]
    kernel32.GetFileInformationByHandleEx.restype = wintypes.BOOL
    kernel32.SetFileInformationByHandle.argtypes = [
        wintypes.HANDLE,
        ctypes.c_int,
        ctypes.c_void_p,
        wintypes.DWORD,
    ]
    kernel32.SetFileInformationByHandle.restype = wintypes.BOOL
    kernel32.SetFilePointerEx.argtypes = [
        wintypes.HANDLE,
        ctypes.c_longlong,
        ctypes.POINTER(ctypes.c_longlong),
        wintypes.DWORD,
    ]
    kernel32.SetFilePointerEx.restype = wintypes.BOOL
    kernel32.ReadFile.argtypes = [
        wintypes.HANDLE,
        ctypes.c_void_p,
        wintypes.DWORD,
        ctypes.POINTER(wintypes.DWORD),
        ctypes.c_void_p,
    ]
    kernel32.ReadFile.restype = wintypes.BOOL
    kernel32.WriteFile.argtypes = [
        wintypes.HANDLE,
        ctypes.c_void_p,
        wintypes.DWORD,
        ctypes.POINTER(wintypes.DWORD),
        ctypes.c_void_p,
    ]
    kernel32.WriteFile.restype = wintypes.BOOL
    kernel32.FlushFileBuffers.argtypes = [wintypes.HANDLE]
    kernel32.FlushFileBuffers.restype = wintypes.BOOL
    kernel32.CloseHandle.argtypes = [wintypes.HANDLE]
    kernel32.CloseHandle.restype = wintypes.BOOL
    return kernel32


def _windows_file_api_path(path: Path) -> str:
    """Return an absolute extended-length path without resolving filesystem state."""

    absolute = str(path.absolute())
    if absolute.startswith("\\\\.\\"):
        raise RuntimeError("Windows device namespace paths are forbidden")
    if absolute.startswith("\\\\?\\"):
        extended = absolute[4:]
        is_drive = re.match(r"^[A-Za-z]:\\", extended) is not None
        unc_parts = (
            extended[4:].split("\\")
            if extended[:4].casefold() == "unc\\"
            else []
        )
        is_unc = len(unc_parts) >= 2 and all(unc_parts[:2])
        if not (is_drive or is_unc):
            raise RuntimeError("Windows extended namespace paths are forbidden")
        return absolute
    if absolute.startswith("\\\\"):
        return "\\\\?\\UNC\\" + absolute[2:]
    return "\\\\?\\" + absolute


def _open_windows_path(
    path: Path,
    *,
    delete_access: bool,
    share_delete: bool,
    share_write: bool = True,
    read_data: bool = False,
) -> int:
    kernel32 = _windows_file_api()
    desired_access = (
        0x00000080
        | (0x00010100 if delete_access else 0)
        | (0x80000000 if read_data else 0)
    )
    share_mode = 0x00000001
    if share_write:
        share_mode |= 0x00000002
    if share_delete:
        share_mode |= 0x00000004
    flags = 0x02000000 | 0x00200000
    handle = kernel32.CreateFileW(
        _windows_file_api_path(path),
        desired_access,
        share_mode,
        None,
        3,
        flags,
        None,
    )
    invalid_handle = ctypes.c_void_p(-1).value
    if handle == invalid_handle:
        raise ctypes.WinError(ctypes.get_last_error())
    return int(handle)


def _create_windows_relative_path(
    root_handle: int,
    name: str,
    *,
    directory: bool,
) -> int:
    """Create one exclusive direct child bound to an already-owned directory."""

    if not name or Path(name).name != name or name in {".", ".."}:
        raise RuntimeError(f"relative Windows child name is invalid: {name}")
    ntdll = ctypes.WinDLL("ntdll")
    ntdll.NtCreateFile.argtypes = [
        ctypes.POINTER(wintypes.HANDLE),
        wintypes.DWORD,
        ctypes.POINTER(_ObjectAttributes),
        ctypes.POINTER(_IoStatusBlock),
        ctypes.c_void_p,
        wintypes.ULONG,
        wintypes.ULONG,
        wintypes.ULONG,
        wintypes.ULONG,
        ctypes.c_void_p,
        wintypes.ULONG,
    ]
    ntdll.NtCreateFile.restype = ctypes.c_long
    ntdll.RtlNtStatusToDosError.argtypes = [ctypes.c_long]
    ntdll.RtlNtStatusToDosError.restype = wintypes.ULONG
    buffer = ctypes.create_unicode_buffer(name)
    object_name = _UnicodeString(
        len(name) * ctypes.sizeof(ctypes.c_wchar),
        (len(name) + 1) * ctypes.sizeof(ctypes.c_wchar),
        ctypes.cast(buffer, wintypes.LPWSTR),
    )
    attributes = _ObjectAttributes(
        ctypes.sizeof(_ObjectAttributes),
        wintypes.HANDLE(root_handle),
        ctypes.pointer(object_name),
        0x00000040,
        None,
        None,
    )
    io_status = _IoStatusBlock()
    child_handle = wintypes.HANDLE()
    desired_access = 0x00100180 | (0x00000001 if directory else 0x00000003)
    create_options = 0x00200020 | (0x00000001 if directory else 0x00000040)
    status = ntdll.NtCreateFile(
        ctypes.byref(child_handle),
        desired_access,
        ctypes.byref(attributes),
        ctypes.byref(io_status),
        None,
        0,
        0x00000003,
        2,
        create_options,
        None,
        0,
    )
    if status < 0:
        raise ctypes.WinError(int(ntdll.RtlNtStatusToDosError(status)))
    return int(child_handle.value)


def _windows_handle_facts(handle: int) -> tuple[tuple[int, int], int]:
    information = _ByHandleFileInformation()
    if not _windows_file_api().GetFileInformationByHandle(
        wintypes.HANDLE(handle), ctypes.byref(information)
    ):
        raise ctypes.WinError(ctypes.get_last_error())
    identity = (
        int(information.VolumeSerialNumber),
        (int(information.FileIndexHigh) << 32) | int(information.FileIndexLow),
    )
    return identity, int(information.FileAttributes)


def _close_windows_handle(handle: int | None) -> None:
    if handle is not None and not _windows_file_api().CloseHandle(
        wintypes.HANDLE(handle)
    ):
        raise ctypes.WinError(ctypes.get_last_error())


def _mark_windows_handle_for_deletion(handle: int) -> None:
    disposition = _FileDispositionInformation(True)
    if not _windows_file_api().SetFileInformationByHandle(
        wintypes.HANDLE(handle),
        4,
        ctypes.byref(disposition),
        ctypes.sizeof(disposition),
    ):
        raise ctypes.WinError(ctypes.get_last_error())


def _clear_windows_readonly(handle: int) -> None:
    information = _FileBasicInformation()
    kernel32 = _windows_file_api()
    if not kernel32.GetFileInformationByHandleEx(
        wintypes.HANDLE(handle),
        0,
        ctypes.byref(information),
        ctypes.sizeof(information),
    ):
        raise ctypes.WinError(ctypes.get_last_error())
    readonly = getattr(stat, "FILE_ATTRIBUTE_READONLY", 0x1)
    if not information.FileAttributes & readonly:
        return
    information.FileAttributes &= ~readonly
    if not kernel32.SetFileInformationByHandle(
        wintypes.HANDLE(handle),
        0,
        ctypes.byref(information),
        ctypes.sizeof(information),
    ):
        raise ctypes.WinError(ctypes.get_last_error())


def _read_windows_handle(handle: int) -> bytes:
    kernel32 = _windows_file_api()
    position = ctypes.c_longlong()
    if not kernel32.SetFilePointerEx(
        wintypes.HANDLE(handle),
        0,
        ctypes.byref(position),
        0,
    ):
        raise ctypes.WinError(ctypes.get_last_error())
    chunks: list[bytes] = []
    while True:
        buffer = ctypes.create_string_buffer(4096)
        read = wintypes.DWORD()
        if not kernel32.ReadFile(
            wintypes.HANDLE(handle),
            buffer,
            len(buffer),
            ctypes.byref(read),
            None,
        ):
            raise ctypes.WinError(ctypes.get_last_error())
        if read.value == 0:
            return b"".join(chunks)
        chunks.append(buffer.raw[: read.value])


def _write_windows_handle(handle: int, content: bytes) -> None:
    kernel32 = _windows_file_api()
    buffer = ctypes.create_string_buffer(content)
    written = wintypes.DWORD()
    if not kernel32.WriteFile(
        wintypes.HANDLE(handle),
        buffer,
        len(content),
        ctypes.byref(written),
        None,
    ):
        raise ctypes.WinError(ctypes.get_last_error())
    if written.value != len(content):
        raise OSError(
            f"short write for test session marker: {written.value}/{len(content)}"
        )
    if not kernel32.FlushFileBuffers(wintypes.HANDLE(handle)):
        raise ctypes.WinError(ctypes.get_last_error())


def _prepare_windows_handle_for_deletion(
    handle: int,
    expected_identity: tuple[int, int],
    *,
    description: str,
) -> None:
    reparse = getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400)
    readonly = getattr(stat, "FILE_ATTRIBUTE_READONLY", 0x1)
    identity, attributes = _windows_handle_facts(handle)
    if identity != expected_identity:
        raise RuntimeError(f"{description} identity changed before deletion")
    if attributes & reparse:
        raise RuntimeError(f"reparse-point {description} is forbidden")
    _clear_windows_readonly(handle)
    identity, attributes = _windows_handle_facts(handle)
    if identity != expected_identity:
        raise RuntimeError(f"{description} identity changed before deletion")
    if attributes & reparse:
        raise RuntimeError(f"reparse-point {description} is forbidden")
    if attributes & readonly:
        raise RuntimeError(f"readonly {description} could not be cleared")


def filesystem_identity(path: Path) -> tuple[int, int]:
    """Return the stable host identity used to reject path replacement."""

    if sys.platform != "win32":
        status = os.lstat(path)
        return int(status.st_dev), int(status.st_ino)
    handle = _open_windows_path(path, delete_access=False, share_delete=True)
    try:
        identity, _attributes = _windows_handle_facts(handle)
        return identity
    finally:
        _close_windows_handle(handle)


def directory_custody_from_windows_handle(
    path: Path,
    handle: int,
) -> DirectoryCustody:
    try:
        identity, attributes = _windows_handle_facts(handle)
        if attributes & getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400):
            raise RuntimeError(f"reparse-point custody directory is forbidden: {path}")
        if not attributes & getattr(stat, "FILE_ATTRIBUTE_DIRECTORY", 0x10):
            raise RuntimeError(f"custody path must be a directory: {path}")
        return DirectoryCustody(path, identity, handle)
    except BaseException:
        _close_windows_handle(handle)
        raise


def acquire_directory_custody(path: Path) -> DirectoryCustody:
    """Retain one verified directory identity across child creation writes."""

    if is_reparse_point(path):
        raise RuntimeError(f"reparse-point custody directory is forbidden: {path}")
    identity = filesystem_identity(path)
    if sys.platform != "win32":
        if not path.is_dir():
            raise RuntimeError(f"custody path must be a directory: {path}")
        return DirectoryCustody(path, identity, None)
    handle = _open_windows_path(
        path,
        delete_access=False,
        share_delete=False,
    )
    custody = directory_custody_from_windows_handle(path, handle)
    if custody.identity != identity:
        release_directory_custody(custody)
        raise RuntimeError(f"custody directory identity changed: {path}")
    return custody


def revalidate_directory_custody(custody: DirectoryCustody) -> None:
    if is_reparse_point(custody.path):
        raise RuntimeError(
            f"reparse-point custody directory is forbidden: {custody.path}"
        )
    if filesystem_identity(custody.path) != custody.identity:
        raise RuntimeError(f"custody directory identity changed: {custody.path}")
    if custody.windows_handle is None:
        if not custody.path.is_dir():
            raise RuntimeError(f"custody path must be a directory: {custody.path}")
        return
    identity, attributes = _windows_handle_facts(custody.windows_handle)
    if identity != custody.identity:
        raise RuntimeError(f"custody directory identity changed: {custody.path}")
    if attributes & getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400):
        raise RuntimeError(
            f"reparse-point custody directory is forbidden: {custody.path}"
        )
    if not attributes & getattr(stat, "FILE_ATTRIBUTE_DIRECTORY", 0x10):
        raise RuntimeError(f"custody path must be a directory: {custody.path}")


def release_directory_custody(custody: DirectoryCustody | None) -> None:
    if custody is not None and custody.windows_handle is not None:
        _close_windows_handle(custody.windows_handle)
        custody.windows_handle = None


def release_test_session_custody(ownership: TestSessionOwnership) -> None:
    custody = ownership.custody
    if custody is None:
        return
    handles = (
        ("marker", custody.marker_handle),
        ("session", custody.session_handle),
        ("sessions root", custody.sessions.windows_handle),
        ("test-area root", custody.root.windows_handle),
    )
    custody.marker_handle = None
    custody.session_handle = None
    custody.sessions.windows_handle = None
    custody.root.windows_handle = None
    failures: list[tuple[str, int, BaseException]] = []
    for label, handle in handles:
        if handle is None:
            continue
        try:
            _close_windows_handle(handle)
        except BaseException as error:
            failures.append((label, handle, error))
    if failures:
        details = "; ".join(
            f"{label} handle {handle}: {type(error).__name__}: {error}"
            for label, handle, error in failures
        )
        raise RuntimeError(f"test session custody release failed: {details}") from (
            failures[0][2]
        )


def revalidate_test_session_custody(ownership: TestSessionOwnership) -> None:
    custody = ownership.custody
    if custody is None:
        return
    revalidate_directory_custody(custody.root)
    revalidate_directory_custody(custody.sessions)
    if custody.session_handle is None or custody.marker_handle is None:
        raise RuntimeError("test session custody was released before workload exit")
    session_identity, session_attributes = _windows_handle_facts(custody.session_handle)
    if session_identity != ownership.session_identity:
        raise RuntimeError("test session custody identity changed")
    if session_attributes & getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400):
        raise RuntimeError("test session custody became a reparse point")
    marker_identity, marker_attributes = _windows_handle_facts(custody.marker_handle)
    if marker_identity != ownership.marker_identity:
        raise RuntimeError("test session marker custody identity changed")
    if marker_attributes & getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400):
        raise RuntimeError("test session marker custody became a reparse point")
    if _read_windows_handle(custody.marker_handle) != ownership.marker_bytes:
        raise RuntimeError("test session marker custody content changed")
    if filesystem_identity(ownership.session) != ownership.session_identity:
        raise RuntimeError("test session path identity changed")
    marker = ownership.session / TEST_SESSION_MARKER_NAME
    if filesystem_identity(marker) != ownership.marker_identity:
        raise RuntimeError("test session marker path identity changed")


def _require_windows_cleanup_handle(
    path: Path,
    expected_identity: tuple[int, int],
    *,
    share_write: bool = True,
    read_data: bool = False,
) -> tuple[int, int, bool]:
    if is_reparse_point(path):
        raise RuntimeError(f"reparse-point test session entry is forbidden: {path}")
    handle = _open_windows_path(
        path,
        delete_access=True,
        share_delete=False,
        share_write=share_write,
        read_data=read_data,
    )
    try:
        identity, attributes = _windows_handle_facts(handle)
        if identity != expected_identity:
            raise RuntimeError(f"test session entry identity changed: {path}")
        if attributes & getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400):
            raise RuntimeError(f"reparse-point test session entry is forbidden: {path}")
        is_directory = bool(
            attributes & getattr(stat, "FILE_ATTRIBUTE_DIRECTORY", 0x10)
        )
        return handle, attributes, is_directory
    except BaseException:
        _close_windows_handle(handle)
        raise


def _delete_windows_session_entry(path: Path) -> None:
    expected_identity = filesystem_identity(path)
    handle, _attributes, is_directory = _require_windows_cleanup_handle(
        path, expected_identity
    )
    try:
        if is_directory:
            for entry in sorted(
                os.scandir(path), key=lambda item: item.name.casefold()
            ):
                _delete_windows_session_entry(Path(entry.path))
        _prepare_windows_handle_for_deletion(
            handle,
            expected_identity,
            description=f"test session entry: {path}",
        )
        _mark_windows_handle_for_deletion(handle)
    finally:
        _close_windows_handle(handle)


def _delete_owned_windows_session(
    ownership: TestSessionOwnership,
    *,
    require_marker: bool,
) -> None:
    root = ownership.root
    sessions_root = root / "sessions"
    hierarchy: list[int] = []
    marker_handle: int | None = None
    retained = ownership.custody
    marker_deleted = False
    session_deleted = False
    try:
        if retained is not None:
            revalidate_test_session_custody(ownership)
            if (
                retained.root.windows_handle is None
                or retained.sessions.windows_handle is None
                or retained.session_handle is None
                or retained.marker_handle is None
            ):
                raise RuntimeError("test session custody was released before cleanup")
            _close_windows_handle(retained.session_handle)
            retained.session_handle = None
            session_handle, _attributes, is_directory = _require_windows_cleanup_handle(
                ownership.session,
                ownership.session_identity,
            )
            if not is_directory:
                _close_windows_handle(session_handle)
                raise RuntimeError(
                    f"test session directory identity changed: {ownership.session}"
                )
            retained.session_handle = session_handle
            hierarchy.extend(
                (
                    retained.root.windows_handle,
                    retained.sessions.windows_handle,
                    session_handle,
                )
            )
            if require_marker:
                _close_windows_handle(retained.marker_handle)
                retained.marker_handle = None
                marker_handle, _attributes, is_directory = (
                    _require_windows_cleanup_handle(
                        ownership.session / TEST_SESSION_MARKER_NAME,
                        ownership.marker_identity,
                        share_write=False,
                        read_data=True,
                    )
                )
                if is_directory:
                    raise RuntimeError("test session marker became a directory")
        else:
            for path, expected in (
                (root, ownership.root_identity),
                (sessions_root, ownership.sessions_identity),
            ):
                custody = acquire_directory_custody(path)
                if custody.identity != expected:
                    release_directory_custody(custody)
                    raise RuntimeError(
                        f"test session directory identity changed: {path}"
                    )
                assert custody.windows_handle is not None
                hierarchy.append(custody.windows_handle)

            session_handle, _attributes, is_directory = _require_windows_cleanup_handle(
                ownership.session, ownership.session_identity
            )
            if not is_directory:
                _close_windows_handle(session_handle)
                raise RuntimeError(
                    f"test session directory identity changed: {ownership.session}"
                )
            hierarchy.append(session_handle)

        marker = ownership.session / TEST_SESSION_MARKER_NAME
        if require_marker and retained is None:
            marker_handle, _attributes, is_directory = _require_windows_cleanup_handle(
                marker,
                ownership.marker_identity,
                share_write=False,
                read_data=True,
            )
            if (
                is_directory
                or _read_windows_handle(marker_handle) != ownership.marker_bytes
            ):
                raise RuntimeError("test session marker does not match its owner")

        for entry in sorted(
            os.scandir(ownership.session), key=lambda item: item.name.casefold()
        ):
            path = Path(entry.path)
            if require_marker and os.path.normcase(path.name) == os.path.normcase(
                TEST_SESSION_MARKER_NAME
            ):
                continue
            _delete_windows_session_entry(path)

        remaining = tuple(os.scandir(ownership.session))
        expected_remaining = (TEST_SESSION_MARKER_NAME,) if require_marker else ()
        if tuple(entry.name for entry in remaining) != expected_remaining:
            raise RuntimeError("test session inventory changed during cleanup")

        if marker_handle is not None:
            if _read_windows_handle(marker_handle) != ownership.marker_bytes:
                raise RuntimeError("test session marker does not match its owner")
            _prepare_windows_handle_for_deletion(
                marker_handle,
                ownership.marker_identity,
                description="test session marker",
            )
            _mark_windows_handle_for_deletion(marker_handle)
            _close_windows_handle(marker_handle)
            if retained is not None:
                retained.marker_handle = None
            marker_handle = None
            marker_deleted = True

        session_handle = hierarchy[-1]
        _prepare_windows_handle_for_deletion(
            session_handle,
            ownership.session_identity,
            description="test session",
        )
        _mark_windows_handle_for_deletion(session_handle)
        _close_windows_handle(session_handle)
        if retained is not None:
            retained.session_handle = None
        hierarchy.pop()
        session_deleted = True
    except BaseException as cleanup_error:
        if (
            marker_deleted
            and not session_deleted
            and not (ownership.session / TEST_SESSION_MARKER_NAME).exists()
        ):
            try:
                (ownership.session / TEST_SESSION_MARKER_NAME).write_bytes(
                    ownership.marker_bytes
                )
            except OSError as restore_error:
                raise RuntimeError(
                    f"test session cleanup failed; exact unmarked diagnostic "
                    f"residue retained at {ownership.session}: {restore_error}"
                ) from cleanup_error
        raise
    finally:
        if retained is not None:
            if marker_handle is not None:
                _close_windows_handle(marker_handle)
            release_test_session_custody(ownership)
        else:
            if marker_handle is not None:
                _close_windows_handle(marker_handle)
            for handle in reversed(hierarchy):
                _close_windows_handle(handle)


def _delete_owned_session(
    ownership: TestSessionOwnership,
    *,
    require_marker: bool,
) -> None:
    if sys.platform == "win32":
        _delete_owned_windows_session(ownership, require_marker=require_marker)
        return
    if not shutil.rmtree.avoids_symlink_attacks:
        raise RuntimeError("safe test session cleanup is unavailable on this platform")
    if filesystem_identity(ownership.root) != ownership.root_identity:
        raise RuntimeError("test-area root identity changed before cleanup")
    if filesystem_identity(ownership.root / "sessions") != ownership.sessions_identity:
        raise RuntimeError("test sessions root identity changed before cleanup")
    if filesystem_identity(ownership.session) != ownership.session_identity:
        raise RuntimeError("test session identity changed before cleanup")
    if require_marker:
        validate_test_session(
            ownership.root,
            ownership.session,
            ownership.marker_bytes,
            expected_root_identity=ownership.root_identity,
            expected_sessions_identity=ownership.sessions_identity,
            expected_session_identity=ownership.session_identity,
            expected_marker_identity=ownership.marker_identity,
        )
    for current, directories, files in os.walk(
        ownership.session, topdown=True, followlinks=False
    ):
        for name in (*directories, *files):
            if is_reparse_point(Path(current) / name):
                raise RuntimeError("reparse-point test session entry is forbidden")
    shutil.rmtree(ownership.session)


def validate_test_session(
    root: Path,
    session: Path,
    expected_marker: bytes | None = None,
    *,
    expected_root_identity: tuple[int, int] | None = None,
    expected_sessions_identity: tuple[int, int] | None = None,
    expected_session_identity: tuple[int, int] | None = None,
    expected_marker_identity: tuple[int, int] | None = None,
) -> TestSessionOwnership:
    """Validate the exact direct child and marker without inspecting siblings."""

    root = validate_existing_path_components(root, description="test-area root")
    sessions_root = validate_existing_path_components(
        root / "sessions", description="test sessions root"
    )
    root_identity = filesystem_identity(root)
    sessions_identity = filesystem_identity(sessions_root)
    if expected_root_identity is not None and root_identity != expected_root_identity:
        raise RuntimeError("test-area root identity changed")
    if (
        expected_sessions_identity is not None
        and sessions_identity != expected_sessions_identity
    ):
        raise RuntimeError("test sessions root identity changed")
    session = validate_existing_path_components(session, description="test session")
    if session.parent != sessions_root or not session.name:
        raise RuntimeError("test session must be a direct child of the sessions root")
    if not session.is_dir():
        raise RuntimeError("test session must be an existing directory")
    session_identity = filesystem_identity(session)
    if (
        expected_session_identity is not None
        and session_identity != expected_session_identity
    ):
        raise RuntimeError("test session identity changed")
    marker_bytes = expected_marker or test_session_marker_bytes(root, session)
    marker = session / TEST_SESSION_MARKER_NAME
    if is_reparse_point(marker):
        raise RuntimeError("test session marker cannot be a reparse point")
    try:
        mode = marker.stat(follow_symlinks=False).st_mode
        actual_marker = marker.read_bytes()
    except OSError as error:
        raise RuntimeError("test session marker is missing or unreadable") from error
    if not stat.S_ISREG(mode) or actual_marker != marker_bytes:
        raise RuntimeError("test session marker does not match its owner")
    marker_identity = filesystem_identity(marker)
    if (
        expected_marker_identity is not None
        and marker_identity != expected_marker_identity
    ):
        raise RuntimeError("test session marker identity changed")
    return TestSessionOwnership(
        root,
        session,
        marker_bytes,
        root_identity,
        sessions_identity,
        session_identity,
        marker_identity,
    )


def _create_windows_test_session_child(
    root: Path,
    root_custody: DirectoryCustody,
    sessions_custody: DirectoryCustody,
    session_name: str,
) -> TestSessionOwnership:
    assert sessions_custody.windows_handle is not None
    session = root / "sessions" / session_name
    session_handle: int | None = None
    marker_handle: int | None = None
    session_identity: tuple[int, int] | None = None
    marker_identity: tuple[int, int] | None = None
    marker_bytes = b""
    try:
        session_handle = _create_windows_relative_path(
            sessions_custody.windows_handle,
            session_name,
            directory=True,
        )
        session_identity, session_attributes = _windows_handle_facts(session_handle)
        if session_attributes & getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400):
            raise RuntimeError("created test session cannot be a reparse point")
        marker_bytes = test_session_marker_bytes(root, session)
        marker_handle = _create_windows_relative_path(
            session_handle,
            TEST_SESSION_MARKER_NAME,
            directory=False,
        )
        marker_identity, marker_attributes = _windows_handle_facts(marker_handle)
        if marker_attributes & getattr(stat, "FILE_ATTRIBUTE_REPARSE_POINT", 0x400):
            raise RuntimeError("created test session marker cannot be a reparse point")
        _write_windows_handle(marker_handle, marker_bytes)
        revalidate_directory_custody(root_custody)
        revalidate_directory_custody(sessions_custody)
        if filesystem_identity(session) != session_identity:
            raise RuntimeError("test session identity changed during setup")
        marker = session / TEST_SESSION_MARKER_NAME
        if filesystem_identity(marker) != marker_identity:
            raise RuntimeError("test session marker identity changed during setup")
        if _read_windows_handle(marker_handle) != marker_bytes:
            raise RuntimeError("test session marker changed during setup")
        ownership = TestSessionOwnership(
            root,
            session,
            marker_bytes,
            root_custody.identity,
            sessions_custody.identity,
            session_identity,
            marker_identity,
            TestSessionCustody(
                root_custody,
                sessions_custody,
                session_handle,
                marker_handle,
            ),
        )
        session_handle = None
        marker_handle = None
        return ownership
    except BaseException as setup_error:
        try:
            if session_handle is not None and session_identity is not None:
                _close_windows_handle(session_handle)
                session_handle = None
                session_handle, _attributes, is_directory = (
                    _require_windows_cleanup_handle(
                        session,
                        session_identity,
                    )
                )
                if not is_directory:
                    raise RuntimeError(
                        "provisional test session became a non-directory"
                    )
            if marker_handle is not None and marker_identity is not None:
                _close_windows_handle(marker_handle)
                marker_handle = None
                marker_handle, _attributes, is_directory = (
                    _require_windows_cleanup_handle(
                        session / TEST_SESSION_MARKER_NAME,
                        marker_identity,
                        share_write=False,
                        read_data=True,
                    )
                )
                if is_directory:
                    raise RuntimeError(
                        "provisional test session marker became a directory"
                    )
                _prepare_windows_handle_for_deletion(
                    marker_handle,
                    marker_identity,
                    description="provisional test session marker",
                )
                _mark_windows_handle_for_deletion(marker_handle)
                _close_windows_handle(marker_handle)
                marker_handle = None
            if session_handle is not None and session_identity is not None:
                _prepare_windows_handle_for_deletion(
                    session_handle,
                    session_identity,
                    description="provisional test session",
                )
                _mark_windows_handle_for_deletion(session_handle)
                _close_windows_handle(session_handle)
                session_handle = None
        except BaseException as cleanup_error:
            raise RuntimeError(
                f"test session setup failed; exact handle-owned diagnostic residue "
                f"retained for {session}: {cleanup_error}"
            ) from setup_error
        raise
    finally:
        if marker_handle is not None:
            _close_windows_handle(marker_handle)
        if session_handle is not None:
            _close_windows_handle(session_handle)


def create_test_session(root: Path, *, create_root: bool) -> TestSessionOwnership:
    """Create one exclusive random direct child and write its marker first."""

    parent_custody: DirectoryCustody | None = None
    root_custody: DirectoryCustody | None = None
    sessions_custody: DirectoryCustody | None = None
    try:
        if create_root:
            parent_custody = acquire_directory_custody(root.parent)
            revalidate_directory_custody(parent_custody)
            if not root.exists():
                if sys.platform == "win32":
                    assert parent_custody.windows_handle is not None
                    try:
                        handle = _create_windows_relative_path(
                            parent_custody.windows_handle,
                            root.name,
                            directory=True,
                        )
                    except FileExistsError:
                        pass
                    else:
                        root_custody = directory_custody_from_windows_handle(
                            root, handle
                        )
                else:
                    root.mkdir()
        root = validate_test_area_root(root, may_create=False)
        if root_custody is None:
            root_custody = acquire_directory_custody(root)
        if parent_custody is not None:
            revalidate_directory_custody(parent_custody)
        revalidate_directory_custody(root_custody)

        sessions_root = root / "sessions"
        if sessions_root.exists():
            if not sessions_root.is_dir() or is_reparse_point(sessions_root):
                raise RuntimeError("test sessions root must be a non-reparse directory")
        else:
            if sys.platform == "win32":
                assert root_custody.windows_handle is not None
                try:
                    handle = _create_windows_relative_path(
                        root_custody.windows_handle,
                        "sessions",
                        directory=True,
                    )
                except FileExistsError:
                    pass
                else:
                    sessions_custody = directory_custody_from_windows_handle(
                        sessions_root, handle
                    )
            else:
                sessions_root.mkdir()
        sessions_root = validate_existing_path_components(
            sessions_root, description="test sessions root"
        )
        if sessions_custody is None:
            sessions_custody = acquire_directory_custody(sessions_root)
        revalidate_directory_custody(root_custody)
        revalidate_directory_custody(sessions_custody)

        for _attempt in range(16):
            revalidate_directory_custody(root_custody)
            revalidate_directory_custody(sessions_custody)
            session_token = (
                base64.b32encode(secrets.token_bytes(16))
                .decode("ascii")
                .rstrip("=")
                .lower()
            )
            session_name = f"s-{session_token}"
            if sys.platform == "win32":
                try:
                    ownership = _create_windows_test_session_child(
                        root,
                        root_custody,
                        sessions_custody,
                        session_name,
                    )
                except FileExistsError:
                    continue
                root_custody = None
                sessions_custody = None
                return ownership
            session = (sessions_root / session_name).resolve(strict=False)
            try:
                session.mkdir()
            except FileExistsError:
                continue
            session_identity: tuple[int, int] | None = None
            marker_bytes = b""
            try:
                session_identity = filesystem_identity(session)
                marker_bytes = test_session_marker_bytes(root, session)
                with (session / TEST_SESSION_MARKER_NAME).open("xb") as marker:
                    marker.write(marker_bytes)
                marker_identity = filesystem_identity(
                    session / TEST_SESSION_MARKER_NAME
                )
                ownership = validate_test_session(
                    root,
                    session,
                    marker_bytes,
                    expected_root_identity=root_custody.identity,
                    expected_sessions_identity=sessions_custody.identity,
                    expected_session_identity=session_identity,
                    expected_marker_identity=marker_identity,
                )
                revalidate_directory_custody(root_custody)
                revalidate_directory_custody(sessions_custody)
                return ownership
            except BaseException as setup_error:
                if session_identity is None:
                    try:
                        session_identity = filesystem_identity(session)
                    except BaseException as identity_error:
                        raise RuntimeError(
                            f"test session setup failed; exact unmarked diagnostic "
                            f"residue retained at {session}: {identity_error}"
                        ) from setup_error
                provisional = TestSessionOwnership(
                    root,
                    session,
                    marker_bytes,
                    root_custody.identity,
                    sessions_custody.identity,
                    session_identity,
                    (0, 0),
                )
                try:
                    _delete_owned_session(provisional, require_marker=False)
                except BaseException as cleanup_error:
                    raise RuntimeError(
                        f"test session setup failed; exact diagnostic residue "
                        f"retained at {session}: {cleanup_error}"
                    ) from setup_error
                raise
        raise RuntimeError("could not allocate an exclusive test session")
    finally:
        release_directory_custody(sessions_custody)
        release_directory_custody(root_custody)
        release_directory_custody(parent_custody)


def cleanup_test_session(ownership: TestSessionOwnership) -> None:
    """Delete only one exact marker-bound session after immediate revalidation."""

    if ownership.custody is not None:
        revalidate_test_session_custody(ownership)
    else:
        validate_test_session(
            ownership.root,
            ownership.session,
            ownership.marker_bytes,
            expected_root_identity=ownership.root_identity,
            expected_sessions_identity=ownership.sessions_identity,
            expected_session_identity=ownership.session_identity,
            expected_marker_identity=ownership.marker_identity,
        )
    _delete_owned_session(ownership, require_marker=True)


@contextmanager
def verification_test_session(*, internal_lane: bool):
    """Own one canonical verifier session and restore all process state on exit."""

    global DOTNET_COVERAGE_WORK_ROOT
    global CI_DOTNET_EVIDENCE_ROOT

    root, create_root = resolve_test_area_root()
    owns_session = not internal_lane
    if owns_session:
        if TEST_SESSION_ENVIRONMENT_VARIABLE in os.environ:
            raise RuntimeError(
                f"public verification forbids externally supplied "
                f"{TEST_SESSION_ENVIRONMENT_VARIABLE}"
            )
        ownership = create_test_session(root, create_root=create_root)
    else:
        inherited = os.environ.get(TEST_SESSION_ENVIRONMENT_VARIABLE)
        if inherited is None or not inherited.strip():
            raise RuntimeError(
                f"internal verification requires {TEST_SESSION_ENVIRONMENT_VARIABLE}"
            )
        ownership = validate_test_session(root, Path(inherited))
    session = ownership.session

    managed_names = (
        TEST_AREA_ENVIRONMENT_VARIABLE,
        TEST_SESSION_ENVIRONMENT_VARIABLE,
        *TEST_SESSION_SCRATCH_DIRECTORIES,
    )
    missing = object()
    previous_environment: dict[str, str | object] = {
        name: os.environ.get(name, missing) for name in managed_names
    }
    previous_tempdir = tempfile.tempdir
    previous_dotnet_root = DOTNET_COVERAGE_WORK_ROOT
    previous_ci_root = CI_DOTNET_EVIDENCE_ROOT
    primary_error: BaseException | None = None
    try:
        revalidate_test_session_custody(ownership)
        os.environ[TEST_AREA_ENVIRONMENT_VARIABLE] = str(root)
        os.environ[TEST_SESSION_ENVIRONMENT_VARIABLE] = str(session)
        for name, relative in TEST_SESSION_SCRATCH_DIRECTORIES.items():
            scratch = session / relative
            scratch.mkdir(parents=True, exist_ok=True)
            os.environ[name] = str(scratch)
        tempfile.tempdir = os.environ["TEMP"]
        work_root = session / "work"
        DOTNET_COVERAGE_WORK_ROOT = work_root / "dotnet-coverage"
        CI_DOTNET_EVIDENCE_ROOT = work_root / "ci-dotnet"
        revalidate_test_session_custody(ownership)
        yield session
    except BaseException as error:
        primary_error = error
        raise
    finally:
        cleanup_error: BaseException | None = None
        release_error: BaseException | None = None
        try:
            if owns_session:
                with defer_termination_signals_during_process_handoff():
                    cleanup_test_session(ownership)
        except BaseException as error:
            cleanup_error = error
        try:
            if owns_session:
                try:
                    release_test_session_custody(ownership)
                except BaseException as error:
                    release_error = error
        finally:
            tempfile.tempdir = previous_tempdir
            DOTNET_COVERAGE_WORK_ROOT = previous_dotnet_root
            CI_DOTNET_EVIDENCE_ROOT = previous_ci_root
            for name, value in previous_environment.items():
                if value is missing:
                    os.environ.pop(name, None)
                else:
                    assert isinstance(value, str)
                    os.environ[name] = value
        if primary_error is not None:
            if cleanup_error is not None:
                primary_error.add_note(
                    f"test session cleanup also failed; exact residue may remain at "
                    f"{session}: {type(cleanup_error).__name__}: {cleanup_error}"
                )
            if release_error is not None:
                primary_error.add_note(
                    f"test session custody release also failed; exact residue may "
                    f"remain at {session}: {type(release_error).__name__}: "
                    f"{release_error}"
                )
        elif cleanup_error is not None:
            if release_error is not None:
                cleanup_error.add_note(
                    f"test session custody release also failed; exact residue may "
                    f"remain at {session}: {type(release_error).__name__}: "
                    f"{release_error}"
                )
            raise cleanup_error
        elif release_error is not None:
            raise release_error


def validated_path_within_root(
    path: Path,
    root: Path,
    *,
    description: str,
) -> Path:
    """Resolve one lexical path without following a link or escaping its owner."""

    lexical_root = root.absolute()
    lexical_path = path.absolute()
    try:
        relative = lexical_path.relative_to(lexical_root)
    except ValueError as error:
        raise RuntimeError(f"{description} path escapes its root: {path}") from error

    candidate = lexical_root
    if is_reparse_point(candidate):
        raise RuntimeError(
            f"symbolic link or junction/reparse-point {description} is forbidden: "
            f"{candidate}"
        )
    for part in relative.parts:
        candidate /= part
        if is_reparse_point(candidate):
            raise RuntimeError(
                f"symbolic link or junction/reparse-point {description} is forbidden: "
                f"{candidate}"
            )

    resolved_root = lexical_root.resolve()
    resolved_path = lexical_path.resolve(strict=False)
    try:
        resolved_path.relative_to(resolved_root)
    except ValueError as error:
        raise RuntimeError(f"{description} path escapes its root: {path}") from error
    return lexical_path


def validated_disposable_directory(directory: Path, root: Path) -> Path:
    """Resolve a disposable directory without following repository-internal links."""

    target = validated_path_within_root(
        directory,
        root,
        description="disposable directory",
    )
    if target == root.absolute():
        raise RuntimeError("refusing to delete the repository root")
    return target


def reset_coverage_directory(language: str) -> Path:
    """Create one known disposable report directory below ignored artifacts."""

    if language not in {"dotnet", "python"}:
        raise ValueError(f"unsupported coverage directory: {language}")
    directory = validated_disposable_directory(COVERAGE_ROOT / language, ROOT)
    if directory.exists():
        shutil.rmtree(directory)
    directory.mkdir(parents=True, exist_ok=True)
    return directory


def require_python_modules(
    names: tuple[str, ...], *, install_hint: str | None = None
) -> None:
    missing = [name for name in names if importlib.util.find_spec(name) is None]
    if missing:
        install_command = (
            f"{sys.executable} -m pip install {install_hint}"
            if install_hint is not None
            else f"{sys.executable} -m pip install -e '{WORKER_ROOT}[dev]'"
        )
        raise RuntimeError(
            "missing Python verification modules: "
            + ", ".join(missing)
            + f". Install them with: {install_command}"
        )


def require_python_distribution_versions(expected: dict[str, str]) -> None:
    """Require the active environment to match the recorded collector versions."""

    mismatches: list[str] = []
    for distribution, expected_version in sorted(expected.items()):
        try:
            actual_version = importlib_metadata.version(distribution)
        except importlib_metadata.PackageNotFoundError:
            actual_version = "<missing>"
        if actual_version != expected_version:
            mismatches.append(
                f"{distribution} expected {expected_version}, found {actual_version}"
            )
    if mismatches:
        raise RuntimeError(
            "Python coverage collector version mismatch: " + "; ".join(mismatches)
        )


def verify_python(log_path: Path | None = None) -> None:
    coverage_overrides = [
        name
        for name in PYTHON_COVERAGE_OVERRIDE_ENVIRONMENT_VARIABLES
        if os.environ.get(name, "").strip()
    ]
    if coverage_overrides:
        raise RuntimeError(
            "Python coverage environment overrides are forbidden: "
            + ", ".join(coverage_overrides)
        )
    require_python_modules(
        ("ruff", "pyright", "pylint", "pytest", "pytest_cov", "coverage")
    )
    python_collection = load_baseline()["collection"]["python"]
    require_python_distribution_versions(
        {
            "coverage": python_collection["coveragePyVersion"],
            "pytest-cov": python_collection["pytestCovVersion"],
        }
    )
    coverage_report = reset_coverage_directory("python") / "coverage.json"
    active_session_value = os.environ.get(TEST_SESSION_ENVIRONMENT_VARIABLE)
    pytest_scratch = (
        Path(active_session_value) / "pytest"
        if active_session_value is not None and active_session_value.strip()
        else None
    )
    commands = (
        [
            sys.executable,
            "-m",
            "ruff",
            "format",
            "--check",
            "src",
            "tests",
            "packaging",
        ],
        [sys.executable, "-m", "ruff", "check", "src", "tests", "packaging"],
        [sys.executable, "-m", "pyright", "src", "tests", "packaging"],
        [sys.executable, "-m", "pylint", "src/nfc_crc_worker"],
        [
            sys.executable,
            "-m",
            "pytest",
            "--cov=nfc_crc_worker",
            "--cov-branch",
            "--cov-report=term-missing",
            f"--cov-report=json:{coverage_report}",
            *(
                (
                    f"--basetemp={pytest_scratch / 'base'}",
                    "-o",
                    f"cache_dir={pytest_scratch / 'cache'}",
                )
                if pytest_scratch is not None
                else ()
            ),
        ],
    )
    for command in commands:
        run(command, cwd=WORKER_ROOT, log_path=log_path)
    verify_coverage("python", coverage_report)


def resolve_dotnet() -> str:
    executable_name = "dotnet.exe" if sys.platform == "win32" else "dotnet"
    repository_dotnet = ROOT / ".dotnet" / executable_name
    if repository_dotnet.is_file():
        return str(repository_dotnet)
    system_dotnet = shutil.which("dotnet")
    if system_dotnet is not None:
        return system_dotnet
    install_command = (
        ".\\scripts\\install-dotnet.ps1 -Scope Repository"
        if sys.platform == "win32"
        else "./scripts/install-dotnet.sh --scope repository"
    )
    raise RuntimeError(f".NET SDK is not installed. Run: {install_command}")


def stop_idle_build_workers(
    log_path: Path | None = None, *, timeout_seconds: float | None = None
) -> None:
    """Stops only the repo-bound Avalonia collector left after a batch build on Windows."""
    if sys.platform != "win32":
        return

    powershell = shutil.which("powershell") or shutil.which("pwsh")
    if powershell is None:
        write_cleanup_warning(
            "warning: PowerShell was unavailable; idle Avalonia build worker cleanup was skipped.",
            log_path,
        )
        return

    command = [
        powershell,
        "-NoProfile",
        "-File",
        str(IDLE_BUILD_WORKER_STOPPER),
        "-RepositoryRoot",
        str(ROOT),
    ]
    if log_path is None:
        try:
            run(command, timeout_seconds=timeout_seconds)
            return
        except subprocess.CalledProcessError as error:
            result = error
        except subprocess.TimeoutExpired:
            write_cleanup_warning(
                "warning: idle Avalonia build worker cleanup exceeded its timeout.",
                log_path,
            )
            return
    else:
        try:
            _run_to_logs(
                command,
                log_paths=(log_path,),
                cwd=ROOT,
                environment=None,
                echo=False,
                timeout_seconds=timeout_seconds,
            )
            return
        except subprocess.CalledProcessError as error:
            result = error
        except subprocess.TimeoutExpired:
            write_cleanup_warning(
                "warning: idle Avalonia build worker cleanup exceeded its timeout.",
                log_path,
            )
            return
    if result.returncode != 0:
        write_cleanup_warning(
            f"warning: idle Avalonia build worker cleanup returned exit code {result.returncode}.",
            log_path,
        )


def write_cleanup_warning(message: str, log_path: Path | None) -> None:
    """Keep optional cleanup diagnostics inside the active lane log when one exists."""

    if log_path is None:
        print(message)
        return
    log_path.parent.mkdir(parents=True, exist_ok=True)
    with log_path.open("a", encoding="utf-8", newline="\n") as log:
        print(message, file=log)


def dotnet_batch_environment() -> dict[str, str]:
    """Return the shared non-interactive MSBuild environment for every .NET owner."""

    environment = os.environ.copy()
    environment[TEST_REPOSITORY_ROOT_ENVIRONMENT_VARIABLE] = str(ROOT)
    environment["MSBUILDDISABLENODEREUSE"] = "1"
    environment["DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER"] = "1"
    return environment


def dotnet_build_commands(
    dotnet: str, *, include_prebuild_checks: bool = True
) -> tuple[list[str], ...]:
    """Return the canonical post-restore Release plan, with optional source prechecks."""

    release_build = [dotnet, "build", str(SOLUTION), "-c", "Release", "--no-restore"]
    if not include_prebuild_checks:
        return (release_build,)
    return (
        [
            sys.executable,
            "scripts/validate_repository.py",
            "--evaluated-source-ownership-only",
        ],
        [
            dotnet,
            "format",
            str(SOLUTION),
            "whitespace",
            "--verify-no-changes",
            "--no-restore",
        ],
        release_build,
    )


def solution_package_lock_paths(
    repository_root: Path = ROOT,
    solution: Path = SOLUTION,
) -> tuple[Path, ...]:
    """Return the exact ordinary package locks owned by the solution projects."""

    solution = require_regular_file(
        solution,
        repository_root,
        description="canonical solution package-lock inventory",
    )
    paths: list[Path] = []
    projects: set[Path] = set()
    for node in ET.parse(solution).findall(".//Project"):
        project_path = node.attrib.get("Path")
        if not isinstance(project_path, str) or not project_path:
            raise RuntimeError("solution project is missing its Path attribute")
        relative_text = project_path.replace("\\", "/")
        relative = PurePosixPath(relative_text)
        if (
            relative.is_absolute()
            or relative.as_posix() != relative_text
            or not relative.parts
            or relative.parts[0] not in {"src", "tests"}
            or any(part in {"", ".", ".."} for part in relative_text.split("/"))
            or relative.suffix.casefold() != ".csproj"
        ):
            raise RuntimeError(f"invalid solution project path: {relative}")
        project = require_regular_file(
            repository_root.joinpath(*relative.parts),
            repository_root,
            description="solution project",
        )
        if project in projects:
            raise RuntimeError(f"duplicate solution project: {project}")
        projects.add(project)
        lock = require_regular_file(
            project.parent / "packages.lock.json",
            repository_root,
            description="solution package lock",
        )
        if lock in paths:
            raise RuntimeError(f"duplicate solution package lock: {lock}")
        paths.append(lock)
    if len(projects) != 26 or len(paths) != 26:
        raise RuntimeError(
            "solution package-lock inventory must contain exactly 26 projects and locks"
        )
    return tuple(paths)


def run_locked_solution_restore(
    dotnet: str,
    *,
    environment: dict[str, str],
    log_path: Path | None,
    repository_root: Path = ROOT,
    solution: Path = SOLUTION,
) -> None:
    """Check the exact lock inventory, then restore the solution in locked mode."""

    solution_package_lock_paths(repository_root, solution)
    run(
        [sys.executable, "-B", str(repository_root / "scripts/fetch_core_packages.py"),
         "--manifest", str(repository_root / "core-packages.json")],
        environment=environment,
        log_path=log_path,
    )
    run(
        [dotnet, "restore", str(solution), "--locked-mode"],
        environment=environment,
        log_path=log_path,
    )


def flatten_ci_dotnet_projects() -> tuple[CiDotnetProject, ...]:
    """Return the one closed local/CI project-and-counter inventory."""

    projects = tuple(dict.fromkeys(
        project for shard_projects in CI_DOTNET_SHARDS.values() for project in shard_projects
    ))
    paths = tuple(project.relative_path for project in projects)
    names = tuple(project.name for project in projects)
    if (
        len(projects) != 8
        or len(paths) != len(set(paths))
        or len(names) != len(set(names))
    ):
        raise RuntimeError("invalid closed .NET test project inventory")
    return projects


def resolve_coverlet_adapter_path(
    repository_root: Path = ROOT,
    baseline: dict[str, object] | None = None,
) -> Path:
    """Resolve the exact repository-pinned Coverlet adapter without fallback."""

    document = load_baseline() if baseline is None else baseline
    try:
        collection = document["collection"]
        dotnet = collection["dotnet"]  # type: ignore[index]
        collector = dotnet["collector"]  # type: ignore[index]
        version = dotnet["version"]  # type: ignore[index]
        report_format = dotnet["format"]  # type: ignore[index]
    except (KeyError, TypeError) as error:
        raise RuntimeError(
            "coverage baseline is missing .NET collector authority"
        ) from error
    if collector != "coverlet.collector":
        raise RuntimeError(f"unsupported .NET coverage collector: {collector}")
    if not isinstance(version, str) or NUGET_VERSION_PATTERN.fullmatch(version) is None:
        raise RuntimeError(f"invalid .NET coverage collector version: {version}")
    if report_format != "json,cobertura":
        raise RuntimeError(f"unsupported .NET coverage format: {report_format}")

    packages_root = resolve_nuget_packages_root(repository_root)
    adapter = (
        packages_root
        / "coverlet.collector"
        / version
        / "build"
        / "netstandard2.0"
    )
    hashes = regular_tree_hashes(
        adapter,
        boundary=packages_root,
        description="Coverlet adapter",
    )
    for required in ("coverlet.collector.dll", "coverlet.collector.deps.json"):
        if required not in hashes:
            raise RuntimeError(f"Coverlet adapter is missing {required}")
    return adapter


def local_dotnet_vstest_command(
    dotnet: str,
    test_assembly: Path,
    adapter_path: Path | None,
    results_directory: Path,
    *,
    test_case_filter: str | None = None,
    ci_blame_hang: bool = False,
) -> list[str]:
    """Build one exact-assembly command, optionally collecting coverage.

    Filters belong to declared local partitions or the CI failed-test retry.
    CI hang collection is opt-in; local and release commands are unchanged.
    """

    command = [dotnet, "vstest", str(test_assembly)]
    settings: list[str] = []
    if adapter_path is not None:
        command.extend([
            f"--TestAdapterPath:{adapter_path}",
            "--Collect:XPlat Code Coverage",
        ])
        settings.append(
            "DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Format=json,cobertura"
        )
    command.extend([
        f"--ResultsDirectory:{results_directory}",
        "--Logger:trx;LogFileName=test-results.trx",
    ])
    if test_case_filter is not None:
        command.append(f"--TestCaseFilter:{test_case_filter}")
    if ci_blame_hang:
        command.append("--Blame:CollectHangDump;TestTimeout=5m;HangDumpType=None")
    if test_assembly.stem == INFRASTRUCTURE_TEST_PROJECT:
        settings.extend(INFRASTRUCTURE_VSTEST_SETTINGS)
    if settings:
        command.extend(["--", *settings])
    return command


def dotnet_vstest_discovery_command(
    dotnet: str,
    test_assembly: Path,
    *,
    test_case_filter: str | None = None,
) -> list[str]:
    """Return the compiled-test discovery command used by local and CI gates."""

    command = [dotnet, "vstest", str(test_assembly), "--ListTests"]
    if test_case_filter is not None:
        command.append(f"--TestCaseFilter:{test_case_filter}")
    if test_assembly.stem == INFRASTRUCTURE_TEST_PROJECT:
        command.append("--")
        command.extend(INFRASTRUCTURE_VSTEST_SETTINGS)
    return command


def dotnet_vstest_fully_qualified_discovery_command(
    dotnet: str,
    test_assembly: Path,
    target_path: Path,
    *,
    test_case_filter: str | None = None,
) -> list[str]:
    """List each real ``FullyQualifiedName`` (the value a filter evaluates) to a file.

    The two listing options are accepted by VSTest but absent from its help, so
    every run validates the listing fail-closed instead of trusting the version.
    """

    command = [
        dotnet,
        "vstest",
        str(test_assembly),
        "--ListFullyQualifiedTests",
        f"--ListTestsTargetPath:{target_path}",
    ]
    if test_case_filter is not None:
        command.append(f"--TestCaseFilter:{test_case_filter}")
    if test_assembly.stem == INFRASTRUCTURE_TEST_PROJECT:
        command.append("--")
        command.extend(INFRASTRUCTURE_VSTEST_SETTINGS)
    return command


def canonical_vstest_identity(display_name: str) -> str:
    """Return the stable fully-qualified method identity, preserving case multiplicity."""

    identity = display_name.split("(", 1)[0].strip()
    if "." not in identity or any(character.isspace() for character in identity):
        raise RuntimeError(f"invalid VSTest identity: {display_name!r}")
    return identity


def parse_vstest_discovery(path: Path) -> Counter[str]:
    """Read VSTest's discovered method-identity multiset."""

    try:
        lines = path.read_text(encoding="utf-8", errors="replace").splitlines()
    except OSError as error:
        raise RuntimeError(
            f"VSTest discovery evidence could not be read: {path}"
        ) from error
    discovered = Counter(
        canonical_vstest_identity(line[4:])
        for line in lines
        if re.fullmatch(r" {4}\S.*", line)
    )
    if not discovered:
        raise RuntimeError(f"VSTest discovery produced no active inventory: {path}")
    return discovered


def current_dotnet_producer_platform() -> str:
    """Return the closed producer identity used by local verification."""

    return DOTNET_PRODUCER_WINDOWS if os.name == "nt" else DOTNET_PRODUCER_NON_WINDOWS


WINDOWS_PROCESSOR_BOOTSTRAP_SKIPS = (
    'NvtFwCombiner.Bootstrap.Tests.AbMergeGoldenRegressionTests.Nt51950CandidateMatchesOwnerApprovedAbGoldenWithCombinerAsync(caseId: "nt51950-ab-boe-d82t80")',
    'NvtFwCombiner.Bootstrap.Tests.AbMergeGoldenRegressionTests.Nt51950CandidateMatchesOwnerApprovedAbGoldenWithCombinerAsync(caseId: "nt51950-ab-hiway-d82t80")',
    "NvtFwCombiner.Bootstrap.Tests.AbMergeGoldenRegressionTests.Nt51951CandidatePlanWithCombinerMatchesPythonReferenceAsync",
    "NvtFwCombiner.Bootstrap.Tests.AbMergeGoldenRegressionTests.Nt51950PublicHostBuildAcceptsOneCanonicalTpFileForBothLogicalSlotsAsync",
    "NvtFwCombiner.Bootstrap.Tests.AbMergeGoldenRegressionTests.Nt51951PublicHostBuildAcceptsOneTpFileForBothLogicalSlotsAsync",
)


# Owner 2026-10-08 09:00 (A2): 「1. 核准略過，報告看得到 (Recommended)」. These tests read private
# reference bytes. Without NVT_PRIVATE_ASSETS they skip on every producer and stay listed as skipped;
# with it they must run.
PRIVATE_REFERENCE_BOOTSTRAP_SKIPS = (
    "NvtFwCombiner.Bootstrap.Tests.ConfidentialReferenceTestDataTests.PrivateHeldCanonicalProvenanceMatchesPinnedBytes",
    "NvtFwCombiner.Bootstrap.Tests.Nt51932CtrlRamFw200EvidenceTests.PrivatePostbuildReferenceRetainsCommandOrder",
)
PRIVATE_ASSETS_ENVIRONMENT_VARIABLE = "NVT_PRIVATE_ASSETS"


def private_reference_skip_identities(project: CiDotnetProject) -> tuple[str, ...]:
    """Return the private-reference tests that skip because private data is absent."""

    if project.name != "NvtFwCombiner.Bootstrap.Tests":
        return ()
    if os.environ.get(PRIVATE_ASSETS_ENVIRONMENT_VARIABLE, "").strip():
        return ()
    return PRIVATE_REFERENCE_BOOTSTRAP_SKIPS


# Golden tests whose owner case exists only in nvt-testdata. Plain producers lack the mirror and may
# skip exactly these. Producers with NFC_TESTDATA_ROOT configured must execute them.
# Owner 2026-12-06 20:14: 「核准」 the NT51925 group. The NT51929 footer row follows the owner decision
# of 2026-12-08 (that case stays in nvt-testdata only); its skip needs the owner's approval of PR #902.
MIRROR_GOLDEN_BOOTSTRAP_SKIPS = (
    "NvtFwCombiner.Bootstrap.Tests.Nt51925CanonicalGoldenTests.Fw200StandardMergeMatchesTheCompleteOwnerOutput",
    "NvtFwCombiner.Bootstrap.Tests.Nt51925CanonicalGoldenTests.Fw200CtrlRamReplaceMatchesOutsideTheFourDeclaredCrcWords",
    "NvtFwCombiner.Bootstrap.Tests.Nt51925CanonicalGoldenTests.Fw1xStandardMergeRejectsTheOwnerTpWithZeroChipCount",
    "NvtFwCombiner.Bootstrap.Tests.IcFiles.IcRuleGoldenExecutionTests.PrivateFooterCaseMatchesCompleteGoldenAsync",
)


def mirror_golden_skip_identities(project: CiDotnetProject) -> tuple[str, ...]:
    """Return the Golden tests that need the absent test-data mirror."""

    if project.name != "NvtFwCombiner.Bootstrap.Tests":
        return ()
    if os.environ.get("NFC_TESTDATA_ROOT", "").strip():
        return ()
    return MIRROR_GOLDEN_BOOTSTRAP_SKIPS


def approved_platform_skip_identities(
    project: CiDotnetProject,
    producer_platform: str,
) -> Counter[str]:
    """Return the exact owner-approved omissions for one producer and project."""

    if producer_platform == DOTNET_PRODUCER_WINDOWS:
        identities = ()
    elif producer_platform == DOTNET_PRODUCER_NON_WINDOWS:
        identities = (
            WINDOWS_PROCESSOR_BOOTSTRAP_SKIPS
            if project.name == "NvtFwCombiner.Bootstrap.Tests"
            else ()
        )
    else:
        raise RuntimeError(f"unsupported .NET producer platform: {producer_platform}")
    identities = (
        *identities,
        *private_reference_skip_identities(project),
        *mirror_golden_skip_identities(project),
    )
    return Counter(canonical_vstest_identity(identity) for identity in identities)


@dataclass(frozen=True)
class TrxReport:
    path: Path
    document: ET.ElementTree


def read_trx(path: Path | TrxReport) -> TrxReport:
    if isinstance(path, TrxReport):
        return path
    try:
        return TrxReport(path, ET.parse(path))
    except ET.ParseError as error:
        raise RuntimeError(f"TRX result is invalid XML: {path}") from error


def parse_trx_test_outcomes(
    path: Path | TrxReport,
    *,
    preserve_case_identity: bool = False,
    failed_results: list[TrxTestFailure] | None = None,
) -> dict[str, Counter[str]]:
    """Read outcomes and optionally carry failed ErrorInfo through the same identities."""

    report = read_trx(path)
    path, document = report.path, report.document
    results = document.findall(".//{*}UnitTestResult")
    if not results:
        raise RuntimeError(f"TRX result has no test identities: {path}")
    definitions: dict[str, list[str]] = {}
    for definition in document.findall(".//{*}UnitTest"):
        test_id = definition.attrib.get("id", "").strip()
        identity = definition.attrib.get("name", "").strip()
        if test_id and identity:
            definitions.setdefault(test_id, []).append(identity)
    outcomes = {name: Counter() for name in ("Passed", "Failed", "NotExecuted")}
    for result in results:
        identity = result.attrib.get("testName", "").strip()
        outcome = result.attrib.get("outcome", "").strip()
        if not identity or outcome not in outcomes:
            raise RuntimeError(f"TRX result has an unsupported test outcome: {path}")
        if re.fullmatch(r"<unknown test ID [0-9a-f]{64}>", identity):
            test_id = result.attrib.get("testId", "").strip()
            candidates = definitions.get(test_id, [])
            if len(candidates) != 1:
                raise RuntimeError(
                    f"TRX placeholder identity has no unique test definition: {path}"
                )
            identity = candidates[0]
        method = canonical_vstest_identity(identity)
        resolved_identity = identity if preserve_case_identity else method
        outcomes[outcome][resolved_identity] += 1
        if outcome == "Failed" and failed_results is not None:
            failed_results.append(
                TrxTestFailure(
                    resolved_identity,
                    result.findtext("{*}Output/{*}ErrorInfo/{*}Message", default=""),
                    result.findtext("{*}Output/{*}ErrorInfo/{*}StackTrace", default=""),
                )
            )
    return outcomes


def require_discovered_test_results(
    project: CiDotnetProject,
    discovery_report: Path,
    trx_report: Path | TrxReport,
    counters: dict[str, int],
    producer_platform: str,
    *,
    approved_skips: Counter[str] | None = None,
    allow_failed: bool = False,
) -> None:
    """Reconcile exact compiled discovery and owner-admitted TRX outcomes.

    A partition part passes the project's approved skips projected onto its types.
    CI may inspect a complete failed first attempt before its bounded retry.
    """

    discovered = parse_vstest_discovery(discovery_report)
    outcomes = parse_trx_test_outcomes(trx_report)
    observed = outcomes["Passed"] + outcomes["Failed"] + outcomes["NotExecuted"]
    if observed != discovered:
        raise RuntimeError(
            f"{project.name} discovered/executed test identities changed"
        )
    if outcomes["Failed"] and not allow_failed:
        raise RuntimeError(f"{project.name} contains failed test identities")
    if approved_skips is None:
        approved_skips = approved_platform_skip_identities(project, producer_platform)
    if outcomes["NotExecuted"] != approved_skips:
        raise RuntimeError(
            f"{project.name} contains unapproved skipped test identities for "
            f"{producer_platform}"
        )
    expected_counters = {
        "total": sum(discovered.values()),
        "passed": sum(outcomes["Passed"].values()),
        "failed": sum(outcomes["Failed"].values()),
        "skipped": sum(approved_skips.values()),
    }
    if counters != expected_counters:
        raise RuntimeError(
            f"{project.name} discovered/executed test inventory changed: "
            f"expected {expected_counters}, observed {counters}"
        )


def validate_dotnet_test_partition(declaration: DotnetTestPartition) -> None:
    """Reject a declaration that cannot select exact, disjoint type parts."""

    segment = re.compile(VSTEST_IDENTIFIER_SEGMENT)
    if not all(segment.fullmatch(part) for part in declaration.namespace.split(".")):
        raise RuntimeError(f"invalid partition namespace: {declaration.namespace!r}")
    if not 2 <= declaration.part_count <= MAXIMUM_LOCAL_DOTNET_JOBS:
        raise RuntimeError(
            f"{declaration.namespace} partition must declare 2 to "
            f"{MAXIMUM_LOCAL_DOTNET_JOBS} parts"
        )
    declared: dict[str, str] = {}
    for index, types in enumerate(declaration.listed_parts, 1):
        if not types:
            raise RuntimeError(
                f"{declaration.namespace} partition part {index} lists no type"
            )
        for type_name in types:
            if segment.fullmatch(type_name) is None:
                raise RuntimeError(f"invalid partition type: {type_name!r}")
            prior = declared.get(type_name.lower())
            if prior is not None:
                raise RuntimeError(
                    "partition types must appear once and be unique under ASCII "
                    f"casefold: {prior!r}, {type_name!r}"
                )
            declared[type_name.lower()] = type_name


def dotnet_partition_filter(part: DotnetPartitionPart) -> str:
    """Return the one ``--TestCaseFilter`` value that selects exactly this part.

    Under grammar G a term ``NS.T.`` can only match at offset 0 of a real FQN,
    so it selects exactly type ``T``; the last part negates every listed term.
    """

    declaration = part.declaration
    namespace = declaration.namespace
    if 1 <= part.index < declaration.part_count:
        return "|".join(
            f"FullyQualifiedName~{namespace}.{type_name}."
            for type_name in declaration.listed_parts[part.index - 1]
        )
    if part.index == declaration.part_count:
        return "&".join(
            f"FullyQualifiedName!~{namespace}.{type_name}."
            for types in declaration.listed_parts
            for type_name in types
        )
    raise ValueError(f"invalid partition part: {part.index}")


def dotnet_partition_identity_pattern(namespace: str) -> re.Pattern[str]:
    """Return grammar G: ``NS "." T "." M`` with ASCII identifier segments."""

    return re.compile(
        rf"{re.escape(namespace)}\.({VSTEST_IDENTIFIER_SEGMENT})"
        rf"\.({VSTEST_IDENTIFIER_SEGMENT})"
    )


def parse_vstest_fully_qualified_listing(path: Path) -> frozenset[str]:
    """Read one fresh ``--ListFullyQualifiedTests`` file as a set of real FQNs.

    The listing is a set: a name repeated across discovery batches counts once.
    """

    try:
        raw = path.read_bytes()
    except OSError as error:
        raise RuntimeError(
            f"VSTest fully qualified listing could not be read: {path}"
        ) from error
    try:
        text = raw.decode("utf-8-sig")
    except UnicodeDecodeError as error:
        raise RuntimeError(
            f"VSTest fully qualified listing is not UTF-8: {path}"
        ) from error
    names = frozenset(line for line in text.splitlines() if line)
    if not names:
        raise RuntimeError(f"VSTest fully qualified listing is empty: {path}")
    return names


def require_partition_identity_types(
    namespace: str,
    names: frozenset[str],
    *,
    description: str,
) -> dict[str, str]:
    """Map each real FQN to its type under grammar G, rejecting case aliases."""

    pattern = dotnet_partition_identity_pattern(namespace)
    types: dict[str, str] = {}
    folded_names: dict[str, str] = {}
    folded_types: dict[str, str] = {}
    for name in sorted(names):
        match = pattern.fullmatch(name)
        if match is None:
            raise RuntimeError(f"{description} is outside the partition grammar: {name!r}")
        type_name = match[1]
        for folded, value, owner in (
            (folded_names, name, "test names"),
            (folded_types, type_name, "types"),
        ):
            prior = folded.setdefault(value.lower(), value)
            if prior != value:
                raise RuntimeError(
                    f"{description} {owner} differ only by case: {prior!r}, {value!r}"
                )
        types[name] = type_name
    return types


def require_partition_binding(
    display_methods: set[str],
    names: frozenset[str],
    *,
    description: str,
) -> None:
    """Bind display-derived method identities to the real FQN set, exactly."""

    if display_methods != names:
        raise RuntimeError(
            f"{description}: display-derived method identities differ from the "
            f"real fully qualified names (display only: "
            f"{sorted(display_methods - names)[:5]}; fully qualified only: "
            f"{sorted(names - display_methods)[:5]})"
        )


def partition_approved_skips(
    declaration: DotnetTestPartition,
    approved: Counter[str],
    types: frozenset[str],
) -> Counter[str]:
    """Project a project's approved skips onto the types of one part."""

    pattern = dotnet_partition_identity_pattern(declaration.namespace)
    projected: Counter[str] = Counter()
    for identity, count in approved.items():
        match = pattern.fullmatch(identity)
        if match is None:
            raise RuntimeError(
                f"approved skip is outside the partition grammar: {identity!r}"
            )
        if match[1] in types:
            projected[identity] = count
    return projected


def require_trx_case_bindings(
    trx_report: Path,
    fully_qualified: frozenset[str],
    *,
    description: str,
) -> None:
    """Bind every TRX case through its ``testId`` to one real test method of its part."""

    try:
        document = ET.parse(trx_report)
    except (OSError, ET.ParseError) as error:
        raise RuntimeError(f"{description} TRX is missing or invalid: {trx_report}") from error
    definitions: dict[str, list[ET.Element]] = {}
    for definition in document.findall(".//{*}UnitTest"):
        definitions.setdefault(definition.attrib.get("id", "").strip(), []).append(
            definition
        )
    results = document.findall(".//{*}UnitTestResult")
    if not results:
        raise RuntimeError(f"{description} TRX has no test results: {trx_report}")
    for result in results:
        test_id = result.attrib.get("testId", "").strip()
        candidates = definitions.get(test_id, []) if test_id else []
        if len(candidates) != 1:
            raise RuntimeError(
                f"{description} TRX result has no unique test definition: "
                f"{test_id or '<missing testId>'}"
            )
        methods = candidates[0].findall("{*}TestMethod")
        class_name = methods[0].attrib.get("className", "").strip() if methods else ""
        method_name = methods[0].attrib.get("name", "").strip() if methods else ""
        if len(methods) != 1 or not class_name or not method_name:
            raise RuntimeError(
                f"{description} TRX definition has no unique test method: {test_id}"
            )
        display = result.attrib.get("testName", "").strip()
        if re.fullmatch(r"<unknown test ID [0-9a-f]{64}>", display):
            display = candidates[0].attrib.get("name", "").strip()
        identity = canonical_vstest_identity(display)
        method_identity = f"{class_name}.{method_name}"
        if identity != method_identity:
            raise RuntimeError(
                f"{description} TRX case {display!r} is bound to test method "
                f"{method_identity!r}"
            )
        if method_identity not in fully_qualified:
            raise RuntimeError(
                f"{description} TRX test method is outside the part's filtered "
                f"discovery: {method_identity!r}"
            )


def require_exact_partition(
    declaration: DotnetTestPartition,
    unfiltered: VstestDiscoveryListing,
    filtered_by_part: Mapping[int, VstestDiscoveryListing],
    executed_by_part: Mapping[int, Path] | None = None,
    assembly_hashes: DotnetPartitionAssemblyHashes | None = None,
    *,
    project: CiDotnetProject,
    producer_platform: str | None = None,
) -> DotnetPartitionInventory:
    """Prove a declared partition exact; every failure is fail-closed.

    Without ``executed_by_part`` this is the admission before any part runs
    tests: grammar G and FQN binding, the declared part set, each filtered
    discovery equal to the declaration applied to the unfiltered one, non-empty
    disjoint parts summing to the whole. With it, each part's TRX must also equal
    its own filtered discovery, with no failure or unapproved skip, and bind
    every case to a real test method of that part.
    """

    validate_dotnet_test_partition(declaration)
    name = project.name
    part_numbers = tuple(range(1, declaration.part_count + 1))
    if set(filtered_by_part) != set(part_numbers):
        raise RuntimeError(
            f"{name} partition discovery must cover exactly parts "
            f"1-{declaration.part_count}: observed {sorted(filtered_by_part)}"
        )
    discovered = parse_vstest_discovery(unfiltered.display)
    fully_qualified = parse_vstest_fully_qualified_listing(unfiltered.fully_qualified)
    type_of = require_partition_identity_types(
        declaration.namespace,
        fully_qualified,
        description=f"{name} fully qualified test name",
    )
    require_partition_binding(
        set(discovered), fully_qualified, description=f"{name} unfiltered discovery"
    )
    discovered_types = frozenset(type_of.values())
    discovered_by_fold = {type_name.lower(): type_name for type_name in discovered_types}
    stale_types: list[str] = []
    for types in declaration.listed_parts:
        for type_name in types:
            actual = discovered_by_fold.get(type_name.lower())
            if actual is None:
                stale_types.append(type_name)
            elif actual != type_name:
                raise RuntimeError(
                    f"{name} declared partition type {type_name!r} differs from "
                    f"discovered type {actual!r} only by case"
                )
    listed_types = tuple(
        frozenset(types) & discovered_types for types in declaration.listed_parts
    )
    part_types = (*listed_types, discovered_types.difference(*listed_types))
    part_cases: list[Counter[str]] = []
    part_names: list[frozenset[str]] = []
    for number, types in zip(part_numbers, part_types, strict=True):
        if not types:
            raise RuntimeError(f"{name} partition part {number} selects no discovered type")
        expected_cases = Counter({
            identity: count
            for identity, count in discovered.items()
            if type_of[identity] in types
        })
        expected_names = frozenset(
            identity for identity in fully_qualified if type_of[identity] in types
        )
        listing = filtered_by_part[number]
        cases = parse_vstest_discovery(listing.display)
        names = parse_vstest_fully_qualified_listing(listing.fully_qualified)
        require_partition_identity_types(
            declaration.namespace,
            names,
            description=f"{name} part {number} fully qualified test name",
        )
        require_partition_binding(
            set(cases), names, description=f"{name} part {number} discovery"
        )
        if cases == discovered and expected_cases != discovered:
            raise RuntimeError(
                f"{name} part {number} filtered discovery equals the unfiltered "
                "discovery; the filter was not applied"
            )
        if cases != expected_cases or names != expected_names:
            raise RuntimeError(
                f"{name} part {number} filtered discovery differs from the "
                "declaration applied to the unfiltered discovery"
            )
        part_cases.append(expected_cases)
        part_names.append(expected_names)
    for first, second in (
        (first, second)
        for first in range(len(part_numbers))
        for second in range(first + 1, len(part_numbers))
    ):
        if (
            set(part_cases[first]) & set(part_cases[second])
            or part_names[first] & part_names[second]
        ):
            raise RuntimeError(
                f"{name} partition parts {first + 1} and {second + 1} overlap"
            )
    if (
        sum(part_cases, Counter()) != discovered
        or frozenset().union(*part_names) != fully_qualified
    ):
        raise RuntimeError(f"{name} partition parts do not sum to the unfiltered discovery")
    if assembly_hashes is not None:
        if set(assembly_hashes.parts) != set(part_numbers):
            raise RuntimeError(f"{name} partition assembly hashes do not cover every part")
        for number in part_numbers:
            if assembly_hashes.parts[number] != assembly_hashes.source:
                raise RuntimeError(
                    f"{name} part {number} test assembly hash differs from the "
                    "snapshot manifest"
                )
    if executed_by_part is not None:
        if assembly_hashes is None:
            raise ValueError("executed partition evidence requires assembly hashes")
        if set(executed_by_part) != set(part_numbers):
            raise RuntimeError(
                f"{name} partition execution must cover exactly parts "
                f"1-{declaration.part_count}: observed {sorted(executed_by_part)}"
            )
        platform = (
            current_dotnet_producer_platform()
            if producer_platform is None
            else producer_platform
        )
        approved = approved_platform_skip_identities(project, platform)
        for number, types, names in zip(part_numbers, part_types, part_names, strict=True):
            trx_report = executed_by_part[number]
            try:
                if not trx_report.is_file():
                    raise RuntimeError(f"TRX is missing: {trx_report}")
                require_discovered_test_results(
                    project,
                    filtered_by_part[number].display,
                    trx_report,
                    parse_trx_counters(trx_report),
                    platform,
                    approved_skips=partition_approved_skips(declaration, approved, types),
                )
            except RuntimeError as error:
                raise RuntimeError(f"{name} part {number}: {error}") from error
            require_trx_case_bindings(
                trx_report, names, description=f"{name} part {number}"
            )
    return DotnetPartitionInventory(
        discovered,
        fully_qualified,
        part_types,
        tuple(part_cases),
        tuple(part_names),
        tuple(stale_types),
    )


def find_project_release_output(
    project: CiDotnetProject,
    repository_root: Path = ROOT,
) -> tuple[Path, Path]:
    """Find the one built Release output and its project-relative layout suffix."""

    project_file = validated_path_within_root(
        repository_root / project.relative_path,
        repository_root,
        description=".NET test project",
    )
    project_directory = project_file.parent
    release_root = project_directory / "bin" / "Release"
    candidates = tuple(sorted(release_root.glob(f"*/{project.name}.dll")))
    if len(candidates) != 1:
        raise RuntimeError(
            f"{project.name} must have exactly one canonical Release test assembly"
        )
    output = validated_path_within_root(
        candidates[0].parent,
        project_directory,
        description=f"{project.name} Release output",
    )
    suffix = output.relative_to(project_directory)
    if len(suffix.parts) != 3 or suffix.parts[:2] != ("bin", "Release"):
        raise RuntimeError(f"unexpected {project.name} Release output layout: {suffix}")
    return output, suffix


def canonical_production_release_outputs(
    release_suffix: Path,
    repository_root: Path = ROOT,
    solution: Path = SOLUTION,
) -> dict[str, Path]:
    """Map solution-owned production assembly names to canonical Release outputs."""

    outputs: dict[str, Path] = {}
    for node in ET.parse(solution).findall(".//Project"):
        relative_text = node.attrib["Path"].replace("\\", "/")
        relative = PurePosixPath(relative_text)
        if not relative.parts or relative.parts[0] != "src":
            continue
        name = relative.stem
        output = repository_root.joinpath(*relative.parent.parts) / release_suffix
        dll = validated_path_within_root(
            output / f"{name}.dll",
            repository_root,
            description="canonical production DLL",
        )
        try:
            mode = dll.stat(follow_symlinks=False).st_mode
        except OSError as error:
            raise RuntimeError(f"missing canonical production DLL: {dll}") from error
        if is_reparse_point(dll) or not stat.S_ISREG(mode):
            raise RuntimeError(f"invalid canonical production DLL: {dll}")
        if name in outputs:
            raise RuntimeError(f"duplicate canonical production assembly: {name}")
        outputs[name] = output
    if not outputs:
        raise RuntimeError("solution contains no canonical production outputs")
    return outputs


def require_production_release_matches(
    test_output: Path,
    canonical_outputs: dict[str, Path],
) -> tuple[tuple[Path, str], ...]:
    """Require every referenced production DLL and optional PDB to be canonical."""

    canonical_hashes: dict[Path, str] = {}
    for name, canonical_output in sorted(canonical_outputs.items()):
        test_dll = test_output / f"{name}.dll"
        test_pdb = test_output / f"{name}.pdb"
        canonical_dll = canonical_output / f"{name}.dll"
        canonical_pdb = canonical_output / f"{name}.pdb"
        test_dll_file = optional_regular_file(
            test_dll,
            test_output,
            description="referenced production DLL",
        )
        test_pdb_file = optional_regular_file(
            test_pdb,
            test_output,
            description="referenced production PDB",
        )
        if test_dll_file is None and test_pdb_file is None:
            continue
        if test_dll_file is None:
            raise RuntimeError(f"invalid referenced production DLL: {test_dll}")
        canonical_dll_file = optional_regular_file(
            canonical_dll,
            canonical_output,
            description="canonical production DLL",
        )
        if canonical_dll_file is None:
            raise RuntimeError(f"missing canonical production DLL: {canonical_dll}")
        canonical_dll_hash = sha256_file(canonical_dll_file)
        if sha256_file(test_dll_file) != canonical_dll_hash:
            raise RuntimeError(f"referenced production DLL hash mismatch: {name}")
        canonical_hashes[canonical_dll_file] = canonical_dll_hash
        canonical_pdb_file = optional_regular_file(
            canonical_pdb,
            canonical_output,
            description="canonical production PDB",
        )
        if (canonical_pdb_file is None) != (test_pdb_file is None):
            raise RuntimeError(f"referenced production PDB pairing mismatch: {name}")
        if canonical_pdb_file is not None and test_pdb_file is not None:
            canonical_pdb_hash = sha256_file(canonical_pdb_file)
            if sha256_file(test_pdb_file) != canonical_pdb_hash:
                raise RuntimeError(f"referenced production PDB hash mismatch: {name}")
            canonical_hashes[canonical_pdb_file] = canonical_pdb_hash
    return tuple(sorted(canonical_hashes.items(), key=lambda item: str(item[0])))


def local_dotnet_project_token(project: CiDotnetProject) -> str:
    """Own the project-relative snapshot directory identity."""

    return hashlib.sha256(project.relative_path.encode("utf-8")).hexdigest()[:8]


def prepare_local_dotnet_coverage_stage(
    project: CiDotnetProject,
    work_root: Path,
    coverage_directory: Path,
    repository_root: Path = ROOT,
    *,
    part: DotnetPartitionPart | None = None,
) -> LocalDotnetCoverageStage:
    """Validate and snapshot one project's immutable Release test output.

    A partition part gets its own complete, link-free copy (Coverlet instruments
    modules in place), its own results directory and fresh listing paths.
    """

    source_output, release_suffix = find_project_release_output(
        project,
        repository_root,
    )
    canonical_outputs = canonical_production_release_outputs(
        release_suffix,
        repository_root,
        repository_root / "NvtFwCombiner.slnx",
    )
    canonical_hashes = require_production_release_matches(
        source_output,
        canonical_outputs,
    )
    project_token = local_dotnet_project_token(project)
    shadow_root = work_root / (
        project_token if part is None else f"{project_token}-{part.index}"
    )
    shadow_output = shadow_root / release_suffix
    source_hashes = snapshot_regular_tree(
        source_output,
        shadow_output,
        source_boundary=repository_root,
        destination_boundary=work_root,
    )
    external_tools_source_root: Path | None = None
    external_tools_shadow_root: Path | None = None
    external_tools_hashes: dict[str, str] | None = None
    if project.requires_external_tools_fixture:
        external_tools_source_root = repository_root / "external-tools"
        external_tools_shadow_root = shadow_root / "external-tools"
        external_tools_hashes = snapshot_regular_tree(
            external_tools_source_root,
            external_tools_shadow_root,
            source_boundary=repository_root,
            destination_boundary=work_root,
        )
    test_assembly = shadow_output / f"{project.name}.dll"
    if not test_assembly.is_file() or is_reparse_point(test_assembly):
        raise RuntimeError(f"missing shadow test assembly: {test_assembly}")
    fully_qualified_report: Path | None = None
    if part is None:
        results_directory = coverage_directory / project.name
        discovery_report = work_root / project_token / "discovered-tests.txt"
    else:
        results_directory = coverage_directory / project.name / part.label
        discovery_report = results_directory / "discovered-tests.txt"
        fully_qualified_report = results_directory / "discovered-fqn.txt"
    if results_directory.exists():
        raise RuntimeError(
            f"duplicate local .NET results directory: {project.name}"
            + ("" if part is None else f" {part.label}")
        )
    results_directory.mkdir(parents=True)
    return LocalDotnetCoverageStage(
        project,
        source_output,
        shadow_output,
        test_assembly,
        discovery_report,
        results_directory,
        source_hashes,
        canonical_hashes,
        external_tools_source_root,
        external_tools_shadow_root,
        external_tools_hashes,
        part,
        fully_qualified_report,
    )


def require_local_dotnet_project_evidence(
    project: CiDotnetProject,
    results_directory: Path,
    discovery_report: Path,
    *,
    require_coverage: bool = True,
    approved_skips: Counter[str] | None = None,
) -> None:
    """Validate one exact TRX, its discovery counters, and optional coverage evidence."""

    regular_files = enumerate_ci_regular_files(results_directory)
    if require_coverage:
        trx_report, _, _ = canonicalize_dotnet_project_reports_from_files(
            project.name,
            results_directory,
            regular_files,
        )
    else:
        trx_reports = tuple(
            path for path in regular_files if path.suffix.casefold() == ".trx"
        )
        if len(trx_reports) != 1 or trx_reports[0].name != "test-results.trx":
            raise RuntimeError(f"{project.name} must emit exactly one TRX")
        trx_report = trx_reports[0]
    counters = parse_trx_counters(trx_report)
    require_discovered_test_results(
        project,
        discovery_report,
        trx_report,
        counters,
        current_dotnet_producer_platform(),
        approved_skips=approved_skips,
    )


def append_failed_test_names(results_directory: Path, log_path: Path | None) -> None:
    """Report a run whose output was discarded: failed method names and counts only."""

    try:
        reports = tuple(results_directory.rglob("*.trx"))
        if len(reports) != 1:
            raise RuntimeError("expected one TRX")
        failed = parse_trx_test_outcomes(reports[0])["Failed"]
        lines = [f"Failed tests: {sum(failed.values())}"]
        lines += [f"  {name} ({count})" for name, count in sorted(failed.items())]
    except (RuntimeError, ValueError, OSError):
        # The parser's message can quote the report, so none of it is printed.
        lines = ["Failed tests: unknown (no readable TRX)"]
    text = "\n".join(["Test output is not printed here: this job log is public.", *lines])
    if log_path is None:
        print(text, flush=True)
        return
    with log_path.open("a", encoding="utf-8", newline="\n") as report:
        print(text, file=report)


def run_local_dotnet_coverage_project(
    stage: LocalDotnetCoverageStage,
    dotnet: str,
    adapter_path: Path | None,
    environment: dict[str, str],
    log_path: Path | None,
    *,
    test_case_filter: str | None = None,
) -> None:
    """Run and validate one isolated test-project producer.

    A filter (release Golden only) reconciles the filtered discovery with its TRX
    and keeps the approved skips that the complete discovery also lists.
    """

    approved_skips = None
    if test_case_filter is not None:
        complete_report = stage.discovery_report.with_name("unfiltered-tests.txt")
        run(
            dotnet_vstest_discovery_command(dotnet, stage.test_assembly),
            environment=environment,
            log_path=complete_report,
        )
    run(
        dotnet_vstest_discovery_command(
            dotnet, stage.test_assembly, test_case_filter=test_case_filter,
        ),
        environment=environment,
        log_path=stage.discovery_report,
    )
    if test_case_filter is not None:
        approved_skips = ci_partition_approved_skips(
            stage.project,
            parse_vstest_discovery(complete_report),
            parse_vstest_discovery(stage.discovery_report),
        )
    command = local_dotnet_vstest_command(
        dotnet,
        stage.test_assembly,
        adapter_path,
        stage.results_directory,
        test_case_filter=test_case_filter,
    )
    if test_case_filter is not None and os.environ.get("GITHUB_ACTIONS") == "true":
        # The release job log is public and the lane log is printed into it, so
        # the raw test output is discarded and only failed test names remain.
        with tempfile.TemporaryDirectory(
            prefix="nfc-test-output-", ignore_cleanup_errors=True
        ) as discarded:
            try:
                run(command, environment=environment, log_path=Path(discarded) / "output.log")
            finally:
                append_failed_test_names(stage.results_directory, log_path)
    else:
        run(command, environment=environment, log_path=log_path)
    require_local_dotnet_project_evidence(
        stage.project,
        stage.results_directory,
        stage.discovery_report,
        require_coverage=adapter_path is not None,
        approved_skips=approved_skips,
    )


def local_dotnet_test_partitions(
    projects: Sequence[CiDotnetProject],
) -> dict[str, DotnetTestPartition]:
    """Select and validate the declared partitions of the complete local inventory."""

    selected = {
        project.name: DOTNET_TEST_PARTITIONS[project.name]
        for project in projects
        if project.name in DOTNET_TEST_PARTITIONS
    }
    for declaration in selected.values():
        validate_dotnet_test_partition(declaration)
    return selected


def require_no_local_partition_overrides(environment: Mapping[str, str]) -> None:
    """Reject caller-set UiSmoke capture and input overrides before discovery.

    Presence alone fails, including an empty or whitespace-only value.
    """

    names = {
        name.upper() if sys.platform == "win32" else name for name in environment
    }
    present = [
        name for name in LOCAL_PARTITION_OVERRIDE_ENVIRONMENT_VARIABLES if name in names
    ]
    if present:
        raise RuntimeError(
            "partitioned local .NET coverage forbids caller-set overrides: "
            + ", ".join(present)
        )


def require_fresh_listing_path(path: Path) -> Path:
    """Refuse a leftover listing so that only this run's discovery can be read."""

    if path.exists() or is_reparse_point(path):
        raise RuntimeError(f"VSTest listing exists before its discovery ran: {path}")
    return path


def dotnet_partition_declaration_sha256(declaration: DotnetTestPartition) -> str:
    document = {
        "listedParts": [list(types) for types in declaration.listed_parts],
        "namespace": declaration.namespace,
    }
    return hashlib.sha256(
        json.dumps(document, sort_keys=True, separators=(",", ":")).encode("utf-8")
    ).hexdigest()


def first_version_in_report(path: Path, pattern: str) -> str | None:
    """Return the first recorded version in a command log, for evidence only."""

    try:
        text = path.read_text(encoding="utf-8", errors="replace")
    except OSError:
        return None
    match = re.search(pattern, text, re.MULTILINE)
    return match[1] if match else None


def run_local_dotnet_partition_part(
    stage: LocalDotnetCoverageStage,
    dotnet: str,
    adapter_path: Path | None,
    environment: dict[str, str],
    log_path: Path | None,
    approved_skips: Counter[str],
) -> None:
    """Run one admitted part from its own tree and validate its own evidence."""

    if stage.partition_part is None:
        raise ValueError("partition part stage is required")
    run(
        local_dotnet_vstest_command(
            dotnet,
            stage.test_assembly,
            adapter_path,
            stage.results_directory,
            test_case_filter=dotnet_partition_filter(stage.partition_part),
        ),
        environment=environment,
        log_path=log_path,
    )
    require_local_dotnet_project_evidence(
        stage.project,
        stage.results_directory,
        stage.discovery_report,
        require_coverage=adapter_path is not None,
        approved_skips=approved_skips,
    )


def dotnet_partition_part_summaries(
    inventory: DotnetPartitionInventory,
) -> list[dict[str, int]]:
    return [
        {
            "part": index,
            "types": len(types),
            "cases": sum(cases.values()),
            "fullyQualifiedTests": len(names),
        }
        for index, (types, cases, names) in enumerate(
            zip(
                inventory.part_types,
                inventory.part_cases,
                inventory.part_fully_qualified,
                strict=True,
            ),
            1,
        )
    ]


def run_local_dotnet_partition(
    declaration: DotnetTestPartition,
    stages: Sequence[LocalDotnetCoverageStage],
    dotnet: str,
    adapter_path: Path | None,
    environment: dict[str, str],
    coverage_directory: Path,
) -> tuple[tuple[LaneResult, ...], BaseException | None]:
    """Admit, run and prove one declared partition; parts run only after admission.

    Lane failures are returned as results and check failures as the returned
    error; either fails the project. Cancellation propagates unchanged.
    """

    project = stages[0].project
    parts = tuple(stage.partition_part for stage in stages)
    if (
        any(stage.project != project for stage in stages)
        or any(part is None or part.declaration != declaration for part in parts)
        or [part.index for part in parts if part is not None]
        != list(range(1, declaration.part_count + 1))
    ):
        raise RuntimeError(f"{project.name} partition stages do not match the declaration")
    evidence_directory = coverage_directory / project.name
    unfiltered = VstestDiscoveryListing(
        evidence_directory / "discovered-tests.txt",
        evidence_directory / "discovered-fqn.txt",
    )
    filtered: dict[int, VstestDiscoveryListing] = {}
    for stage in stages:
        assert stage.partition_part is not None
        if stage.fully_qualified_report is None:
            raise RuntimeError(f"{project.name} partition part has no FQN listing path")
        filtered[stage.partition_part.index] = VstestDiscoveryListing(
            stage.discovery_report, stage.fully_qualified_report
        )
    sdk_report = evidence_directory / "dotnet-version.txt"
    jobs = min(MAXIMUM_LOCAL_DOTNET_JOBS, len(stages))
    log_directory = coverage_directory / "logs"
    results: tuple[LaneResult, ...] = ()
    failure: BaseException | None = None
    inventory: DotnetPartitionInventory | None = None
    verdict_failure: str | None = None
    executed: dict[int, dict[str, int]] = {}
    source_hash: str | None = None

    def discover(stage: LocalDotnetCoverageStage) -> LaneAction:
        part = stage.partition_part
        assert part is not None
        listings: list[tuple[str | None, VstestDiscoveryListing]] = []
        if part.index == 1:
            listings.append((None, unfiltered))
        listings.append((dotnet_partition_filter(part), filtered[part.index]))

        def action(log_path: Path | None) -> None:
            if part.index == 1:
                run(
                    [dotnet, "--version"],
                    environment=environment,
                    log_path=require_fresh_listing_path(sdk_report),
                )
            for test_case_filter, listing in listings:
                run(
                    dotnet_vstest_discovery_command(
                        dotnet, stage.test_assembly, test_case_filter=test_case_filter
                    ),
                    environment=environment,
                    log_path=require_fresh_listing_path(listing.display),
                )
                run(
                    dotnet_vstest_fully_qualified_discovery_command(
                        dotnet,
                        stage.test_assembly,
                        require_fresh_listing_path(listing.fully_qualified),
                        test_case_filter=test_case_filter,
                    ),
                    environment=environment,
                    log_path=log_path,
                )

        return action

    def assembly_hashes() -> DotnetPartitionAssemblyHashes:
        assert source_hash is not None
        return DotnetPartitionAssemblyHashes(
            source_hash,
            {
                stage.partition_part.index: sha256_file(stage.test_assembly)
                for stage in stages
                if stage.partition_part is not None
            },
        )

    try:
        manifests = {json.dumps(stage.source_hashes, sort_keys=True) for stage in stages}
        source_hash = stages[0].source_hashes.get(f"{project.name}.dll")
        if len(manifests) != 1 or source_hash is None:
            raise RuntimeError(
                f"{project.name} partition parts do not share one snapshot manifest"
            )
        admission_hashes = assembly_hashes()
        discovery_results = run_lanes(
            tuple(
                VerificationLane(
                    f"{project.name}.{stage.partition_part.label}.discovery",
                    discover(stage),
                )
                for stage in stages
                if stage.partition_part is not None
            ),
            jobs=jobs,
            log_directory=log_directory,
            lane_timeout_seconds=LOCAL_DOTNET_COVERAGE_TIMEOUT_SECONDS,
            preserve_cancellation_request=True,
        )
        results += discovery_results
        if not all(result.succeeded for result in discovery_results):
            verdict_failure = "partition discovery failed; no part ran"
        else:
            inventory = require_exact_partition(
                declaration,
                unfiltered,
                filtered,
                assembly_hashes=admission_hashes,
                project=project,
            )
            if inventory.stale_types:
                print(
                    f"{project.name} partition: stale declared types (not discovered): "
                    + ", ".join(inventory.stale_types),
                    flush=True,
                )
            print(
                f"{project.name} partition admitted: "
                + "; ".join(
                    f"part {summary['part']} {summary['types']} types, "
                    f"{summary['cases']} cases, {summary['fullyQualifiedTests']} tests"
                    for summary in dotnet_partition_part_summaries(inventory)
                ),
                flush=True,
            )
            remaining_timeout()
            if PROCESS_CANCELLATION_REQUESTED.is_set():
                raise RuntimeError("local .NET coverage was cancelled")
            approved = approved_platform_skip_identities(
                project, current_dotnet_producer_platform()
            )
            admitted = inventory
            part_results = run_lanes(
                tuple(
                    VerificationLane(
                        f"{project.name}.{stage.partition_part.label}",
                        lambda part_log, current=stage: run_local_dotnet_partition_part(
                            current,
                            dotnet,
                            adapter_path,
                            environment,
                            part_log,
                            partition_approved_skips(
                                declaration,
                                approved,
                                admitted.part_types[current.partition_part.index - 1],
                            ),
                        ),
                    )
                    for stage in stages
                    if stage.partition_part is not None
                ),
                jobs=jobs,
                log_directory=log_directory,
                lane_timeout_seconds=LOCAL_DOTNET_COVERAGE_TIMEOUT_SECONDS,
                preserve_cancellation_request=True,
            )
            results += part_results
            if not all(result.succeeded for result in part_results):
                verdict_failure = "partition parts failed"
            else:
                executed_reports = {
                    stage.partition_part.index: stage.results_directory / "test-results.trx"
                    for stage in stages
                    if stage.partition_part is not None
                }
                require_exact_partition(
                    declaration,
                    unfiltered,
                    filtered,
                    executed_reports,
                    assembly_hashes(),
                    project=project,
                )
                executed = {
                    index: parse_trx_counters(report)
                    for index, report in executed_reports.items()
                }
    except Exception as error:
        failure = error
        verdict_failure = f"{type(error).__name__}: {error}"
    document: dict[str, object] = {
        "schemaVersion": DOTNET_PARTITION_EVIDENCE_SCHEMA_VERSION,
        "project": project.name,
        "namespace": declaration.namespace,
        "declarationSha256": dotnet_partition_declaration_sha256(declaration),
        "partCount": declaration.part_count,
        "assemblySha256": source_hash,
        "sdkVersion": first_version_in_report(
            sdk_report, r"^\s*([0-9]+\.[0-9]+\.[0-9]+\S*)\s*$"
        ),
        "vstestVersion": first_version_in_report(
            unfiltered.display, r"\bVSTest\b\D*?([0-9]+\.[0-9]+\.[0-9]+)"
        ),
        "discovered": None if inventory is None else {
            "cases": sum(inventory.discovered.values()),
            "fullyQualifiedTests": len(inventory.fully_qualified),
            "types": len(frozenset().union(*inventory.part_types)),
        },
        "parts": [] if inventory is None else [
            {**summary, "executed": executed.get(summary["part"])}
            for summary in dotnet_partition_part_summaries(inventory)
        ],
        "staleTypes": [] if inventory is None else list(inventory.stale_types),
        "verdict": "failed" if verdict_failure is not None else "passed",
        "failure": verdict_failure,
    }
    try:
        write_ci_manifest(evidence_directory / "partition.json", document)
    except OSError as error:
        failure = combine_failures(failure, error, secondary_label="partition evidence")
    return results, failure


def local_dotnet_coverage_batches(
    stages: Sequence[LocalDotnetCoverageStage],
    partitions: Mapping[str, DotnetTestPartition],
) -> tuple[tuple[LocalDotnetCoverageStage, ...], ...]:
    """Order batches: each partition's parts and each exclusive project run alone,
    in inventory order; then every other project runs together."""

    exclusive: list[list[LocalDotnetCoverageStage]] = []
    partition_batches: dict[str, list[LocalDotnetCoverageStage]] = {}
    shared: list[LocalDotnetCoverageStage] = []
    for stage in stages:
        name = stage.project.name
        if name in partitions:
            if name not in partition_batches:
                partition_batches[name] = []
                exclusive.append(partition_batches[name])
            partition_batches[name].append(stage)
        elif stage.project.requires_exclusive_local_coverage:
            exclusive.append([stage])
        else:
            shared.append(stage)
    return tuple(tuple(batch) for batch in (*exclusive, shared) if batch)


def require_local_dotnet_sources_unchanged(
    stages: Sequence[LocalDotnetCoverageStage],
    repository_root: Path,
    work_owner_root: Path | None = None,
) -> None:
    """Prove source, execution shadow, and canonical production stayed immutable."""

    shadow_owner_root = repository_root if work_owner_root is None else work_owner_root
    for stage in stages:
        external_tools_evidence = (
            stage.external_tools_source_root,
            stage.external_tools_shadow_root,
            stage.external_tools_hashes,
        )
        has_external_tools_evidence = all(
            evidence is not None for evidence in external_tools_evidence
        )
        has_any_external_tools_evidence = any(
            evidence is not None for evidence in external_tools_evidence
        )
        if (
            has_any_external_tools_evidence != has_external_tools_evidence
            or stage.project.requires_external_tools_fixture
            != has_external_tools_evidence
        ):
            raise RuntimeError(
                f"{stage.project.name} external-tools fixture evidence is incomplete"
            )
        require_regular_tree_hashes(
            stage.source_output,
            stage.source_hashes,
            boundary=repository_root,
            description=f"{stage.project.name} canonical test output",
        )
        require_regular_tree_hashes(
            stage.shadow_output,
            stage.source_hashes,
            boundary=shadow_owner_root,
            description=f"{stage.project.name} shadow test output",
        )
        if (
            stage.external_tools_source_root is not None
            and stage.external_tools_shadow_root is not None
            and stage.external_tools_hashes is not None
        ):
            require_regular_tree_hashes(
                stage.external_tools_source_root,
                stage.external_tools_hashes,
                boundary=repository_root,
                description=f"{stage.project.name} external-tools source fixture",
            )
            require_regular_tree_hashes(
                stage.external_tools_shadow_root,
                stage.external_tools_hashes,
                boundary=shadow_owner_root,
                description=f"{stage.project.name} external-tools shadow fixture",
            )
        for path, expected_hash in stage.canonical_hashes:
            current = optional_regular_file(
                path,
                repository_root,
                description="canonical production output",
            )
            if current is None:
                raise RuntimeError(f"canonical production output changed: {path}")
            if sha256_file(current) != expected_hash:
                raise RuntimeError(f"canonical production output hash changed: {path}")


def prepare_local_dotnet_coverage_stages(
    projects: Sequence[CiDotnetProject],
    work_root: Path,
    coverage_directory: Path,
    repository_root: Path,
    *,
    partitions: Mapping[str, DotnetTestPartition] | None = None,
) -> tuple[LocalDotnetCoverageStage, ...]:
    """Prepare disjoint snapshots, joining every writer before the caller can clean up.

    A partitioned project yields one complete snapshot per part, in part order.
    """

    names = [project.name.casefold() for project in projects]
    tokens = [local_dotnet_project_token(project) for project in projects]
    if len(set(names)) != len(names) or len(set(tokens)) != len(tokens):
        raise RuntimeError("duplicate local .NET project name or shadow token collision")
    if not projects:
        return ()
    units: list[tuple[CiDotnetProject, DotnetPartitionPart | None]] = []
    for project in projects:
        declaration = None if partitions is None else partitions.get(project.name)
        if declaration is None:
            units.append((project, None))
        else:
            units.extend(
                (project, DotnetPartitionPart(declaration, index))
                for index in range(1, declaration.part_count + 1)
            )

    def prepare(
        unit: tuple[CiDotnetProject, DotnetPartitionPart | None],
    ) -> LocalDotnetCoverageStage:
        project, part = unit
        remaining_timeout()
        if PROCESS_CANCELLATION_REQUESTED.is_set():
            raise RuntimeError("local .NET snapshot preparation was cancelled")
        if part is None:
            stage = prepare_local_dotnet_coverage_stage(
                project, work_root, coverage_directory, repository_root,
            )
        else:
            stage = prepare_local_dotnet_coverage_stage(
                project, work_root, coverage_directory, repository_root, part=part,
            )
        remaining_timeout()
        return stage

    results: dict[int, LocalDotnetCoverageStage] = {}
    with ThreadPoolExecutor(max_workers=min(MAXIMUM_LOCAL_DOTNET_JOBS, len(units))) as executor:
        futures = {}
        try:
            for index, unit in enumerate(units):
                futures[executor.submit(copy_context().run, prepare, unit)] = index
            for future in as_completed(futures):
                results[futures[future]] = future.result()
        except BaseException:
            for future in futures:
                future.cancel()
            raise
    remaining_timeout()
    if PROCESS_CANCELLATION_REQUESTED.is_set():
        raise RuntimeError("local .NET snapshot preparation was cancelled")
    return tuple(results[index] for index in range(len(units)))


def collect_local_dotnet_coverage(
    dotnet: str,
    coverage_directory: Path,
    work_root: Path,
    environment: dict[str, str],
    _aggregate_log_path: Path | None,
    *,
    repository_root: Path = ROOT,
    work_owner_root: Path | None = None,
    projects: tuple[CiDotnetProject, ...] | None = None,
    collect_coverage: bool = True,
    test_case_filters: Mapping[str, str] | None = None,
) -> None:
    """Run private project snapshots; apply aggregate policy only for the full inventory."""

    full_coverage = projects is None
    if full_coverage and not collect_coverage:
        raise ValueError("full .NET verification requires coverage collection")
    if full_coverage and test_case_filters:
        raise ValueError("full .NET verification cannot filter test projects")
    test_case_filters = {} if test_case_filters is None else dict(test_case_filters)
    projects = flatten_ci_dotnet_projects() if projects is None else projects
    owner_root = repository_root if work_owner_root is None else work_owner_root
    work = validated_disposable_directory(
        work_root,
        owner_root,
    )
    if work.exists():
        shutil.rmtree(work)
    work.mkdir(parents=True)
    stages: list[LocalDotnetCoverageStage] = []
    failure: BaseException | None = None
    try:
        # Only the complete local inventory is partitioned; subsets stay unfiltered.
        partitions = local_dotnet_test_partitions(projects) if full_coverage else {}
        if partitions:
            require_no_local_partition_overrides(environment)
        adapter_path = (
            resolve_coverlet_adapter_path(repository_root) if collect_coverage else None
        )
        stages = list(prepare_local_dotnet_coverage_stages(
            projects, work, coverage_directory, repository_root, partitions=partitions,
        ))

        batches = local_dotnet_coverage_batches(stages, partitions)
        results = ()
        partition_failures: list[BaseException] = []
        for batch in batches:
            remaining_timeout()
            if PROCESS_CANCELLATION_REQUESTED.is_set():
                raise RuntimeError("local .NET coverage was cancelled")
            declaration = partitions.get(batch[0].project.name)
            if declaration is not None:
                partition_results, partition_failure = run_local_dotnet_partition(
                    declaration,
                    batch,
                    dotnet,
                    adapter_path,
                    environment,
                    coverage_directory,
                )
                results += partition_results
                if partition_failure is not None:
                    partition_failures.append(partition_failure)
                continue
            lanes = tuple(
                VerificationLane(
                    stage.project.name,
                    lambda project_log, current=stage: (
                        run_local_dotnet_coverage_project(
                            current,
                            dotnet,
                            adapter_path,
                            environment,
                            project_log,
                            **(
                                {"test_case_filter": test_case_filters[current.project.name]}
                                if current.project.name in test_case_filters
                                else {}
                            ),
                        )
                    ),
                )
                for stage in batch
            )
            batch_results = run_lanes(
                lanes,
                jobs=min(MAXIMUM_LOCAL_DOTNET_JOBS, len(lanes)),
                log_directory=coverage_directory / "logs",
                lane_timeout_seconds=LOCAL_DOTNET_COVERAGE_TIMEOUT_SECONDS,
                preserve_cancellation_request=True,
            )
            results += batch_results
        report_lane_results(results)
        for partition_failure in partition_failures:
            failure = combine_failures(
                failure, partition_failure, secondary_label="partition"
            )
        try:
            require_local_dotnet_sources_unchanged(
                stages,
                repository_root,
                owner_root,
            )
        except BaseException as error:
            failure = combine_failures(failure, error, secondary_label="freshness gate")
        failed_projects = tuple(
            result.name for result in results if not result.succeeded
        )
        if failed_projects:
            failure = combine_failures(
                failure,
                RuntimeError(
                    "local .NET coverage projects failed: " + ", ".join(failed_projects)
                ),
                secondary_label="project collection",
            )
    except BaseException as error:
        failure = combine_failures(failure, error, secondary_label="collection")
    finally:
        try:
            if work.exists():
                shutil.rmtree(work)
        except BaseException as error:
            failure = combine_failures(failure, error, secondary_label="shadow cleanup")
    if failure is not None:
        raise failure
    if full_coverage:
        verify_coverage("dotnet", coverage_directory)


def run_dotnet_commands(
    commands: Sequence[list[str]],
    *,
    environment: dict[str, str],
    log_path: Path | None,
) -> None:
    """Run one .NET plan while retaining the optional CI build-log mirror."""

    build_log = os.environ.get("NFC_DOTNET_BUILD_LOG")
    for command in commands:
        if build_log and len(command) > 1 and command[1] == "build":
            build_log_path = Path(build_log)
            build_log_path.unlink(missing_ok=True)
            if log_path is None:
                run_with_log(command, build_log_path, environment=environment)
            else:
                run(
                    command,
                    environment=environment,
                    log_path=log_path,
                    mirror_log_path=build_log_path,
                )
        else:
            run(command, environment=environment, log_path=log_path)


def run_dotnet_build_plan(
    dotnet: str,
    *,
    environment: dict[str, str],
    log_path: Path | None,
    include_prebuild_checks: bool = True,
) -> None:
    """Run the SDK, solution-restore, and Release-build owner."""

    run_dotnet_restore_plan(dotnet, environment=environment, log_path=log_path)
    run_dotnet_post_restore_build_plan(
        dotnet, environment=environment, log_path=log_path,
        include_prebuild_checks=include_prebuild_checks,
    )


def run_dotnet_restore_plan(
    dotnet: str, *, environment: dict[str, str], log_path: Path | None,
) -> None:
    """Complete the locked solution restore before checkout readers."""

    run([dotnet, "--version"], environment=environment, log_path=log_path)
    run_locked_solution_restore(
        dotnet,
        environment=environment,
        log_path=log_path,
        repository_root=ROOT,
        solution=SOLUTION,
    )
def run_dotnet_post_restore_build_plan(
    dotnet: str, *, environment: dict[str, str], log_path: Path | None,
    include_prebuild_checks: bool = True,
) -> None:
    """Run the existing no-restore build checks against restored assets."""

    run_dotnet_commands(
        dotnet_build_commands(dotnet, include_prebuild_checks=include_prebuild_checks),
        environment=environment,
        log_path=log_path,
    )


def cleanup_dotnet_batch(
    dotnet: str,
    environment: dict[str, str],
    log_path: Path | None,
) -> None:
    """Stop repository-owned build servers within the shared cleanup ceiling."""

    if PROCESS_CANCELLATION_REQUESTED.is_set():
        return
    cleanup_timeout = remaining_timeout(CLEANUP_TIMEOUT_SECONDS)
    if cleanup_timeout is None:
        cleanup_timeout = CLEANUP_TIMEOUT_SECONDS
    cleanup_deadline_token = CLEANUP_DEADLINE.set(monotonic() + cleanup_timeout)
    try:
        run(
            [dotnet, "build-server", "shutdown"],
            environment=environment,
            log_path=log_path,
            timeout_seconds=CLEANUP_TIMEOUT_SECONDS,
        )
        stop_idle_build_workers(log_path, timeout_seconds=CLEANUP_TIMEOUT_SECONDS)
    finally:
        CLEANUP_DEADLINE.reset(cleanup_deadline_token)


def release_golden_plan(*, require_private_golden: bool = False) -> tuple[
    tuple[CiDotnetProject, ...], dict[str, tuple[tuple[str, str], ...]],
    dict[str, list[str]],
]:
    """Reuse canonical evidence ownership, then close the selected project inventory."""
    if current_dotnet_producer_platform() != DOTNET_PRODUCER_WINDOWS:
        raise RuntimeError("release Golden execution requires Windows")
    if require_private_golden and not os.environ.get("NFC_TESTDATA_ROOT", "").strip():
        raise RuntimeError(
            "release Golden requires NFC_TESTDATA_ROOT; private Golden tests would be skipped: "
            + ", ".join(MIRROR_GOLDEN_BOOTSTRAP_SKIPS)
        )
    errors: list[str] = []
    validate_canonical_golden(ROOT, errors)
    if errors:
        raise RuntimeError("release Golden canonical evidence invalid: " + "; ".join(errors))
    required = {"NvtFwCombiner.Bootstrap.Tests", "NvtFwCombiner.GoldenRegression.Tests"}
    projects = tuple(project for project in flatten_ci_dotnet_projects() if project.name in required)
    if len(projects) != len(required) or {project.name for project in projects} != required:
        raise RuntimeError("release Golden project inventory is incomplete or duplicated")
    canonical = resolve_testdata_root(ROOT) / "golden/canonical"
    cases: dict[str, tuple[tuple[str, str], ...]] = {}
    categories: dict[str, list[str]] = {
        "output-compared": [], "expected-refusal": [], "input-only": [], "alias": [],
    }
    roots = [canonical]
    if os.environ.get("NFC_TESTDATA_ROOT", "").strip():
        roots.extend(
            canonical.joinpath(*path.parts[2:])
            for path, _ in FOREIGN_MIRROR_ENTRIES
            if path.parts[:2] == ("golden", "canonical")
        )
    for root in roots:
        manifest = json.loads((root / "manifest.json").read_text(encoding="utf-8"))
        if root != canonical and not manifest["cases"]:
            raise RuntimeError(f"release Golden private inventory is empty: {root.name}")
        for entry in manifest["cases"]:
            case = json.loads((root / entry["manifestPath"]).read_text(encoding="utf-8"))
            if any(case["caseId"] in ids for ids in categories.values()):
                raise RuntimeError(f"release Golden has a duplicate declared case: {case['caseId']}")
            disposition = case["testDisposition"]
            if "expectedRejection" in case:
                category = "expected-refusal"
            elif disposition["kind"] in {"direct-full-output", "allowed-byte-difference"}:
                category = "output-compared"
            elif disposition["kind"] == "input-only-evidence":
                category = "input-only"
            elif disposition["kind"] == "fact-scoped-alias":
                category = "alias"
            else:
                raise RuntimeError(f"release Golden case cannot execute output comparison: {case['caseId']}")
            categories[category].append(case["caseId"])
            if category in {"input-only", "alias"}:
                continue  # These declarations are not required output executions.
            refs = []
            for reference in disposition["evidenceRefs"]:
                path, _, symbol = reference.partition("#")
                project = PurePosixPath(path).parts[1]
                if project not in required:
                    raise RuntimeError(f"release Golden case outside selected projects: {case['caseId']}")
                refs.append((project, symbol))
            if not refs:
                raise RuntimeError(f"release Golden case has empty evidence: {case['caseId']}")
            cases[case["caseId"]] = tuple(refs)
    if not cases:
        raise RuntimeError("release Golden plan contains no direct output cases")
    return projects, cases, categories


def release_golden_test_filters(
    cases: Mapping[str, tuple[tuple[str, str], ...]],
) -> dict[str, str]:
    """Select only the evidence methods each Golden case names, per project.

    The exact-source push CI already executed both complete projects before
    release admission; the release run re-executes the certified cases only.
    """

    segment = re.compile(VSTEST_IDENTIFIER_SEGMENT)
    symbols: dict[str, set[str]] = {}
    for case_id, refs in cases.items():
        for project, symbol in refs:
            if segment.fullmatch(symbol) is None:
                raise RuntimeError(
                    f"release Golden evidence symbol is not one method name: {case_id}: {symbol!r}"
                )
            symbols.setdefault(project, set()).add(symbol)
    return {
        project: "|".join(f"FullyQualifiedName~.{symbol}" for symbol in sorted(names))
        for project, names in sorted(symbols.items())
    }


def require_release_golden_results(
    coverage_directory: Path, cases: dict[str, tuple[tuple[str, str], ...]],
    categories: dict[str, list[str]] | None = None,
    *, run_failure: BaseException | None = None,
) -> None:
    """Require one fresh passed execution per case, including shared theory methods."""
    outcomes = {}
    failures: list[str] = [] if run_failure is None else [f"release Golden run failed: {run_failure}"]
    for project in sorted({project for refs in cases.values() for project, _symbol in refs}):
        reports = tuple((coverage_directory / project).rglob("*.trx"))
        if len(reports) != 1:
            failures.append(f"release Golden needs one fresh TRX: {project}")
            outcomes[project] = {}
            continue
        try:
            outcomes[project] = parse_trx_test_outcomes(reports[0], preserve_case_identity=True)
        except (RuntimeError, ValueError, OSError, ET.ParseError) as error:
            failures.append(f"release Golden invalid TRX: {project}: {error}")
            outcomes[project] = {}
    references: dict[tuple[str, str], list[str]] = {}
    for case_id, refs in cases.items():
        if len(set(refs)) != len(refs):
            failures.append(f"release Golden case has a duplicate evidence reference: {case_id}")
        for reference in dict.fromkeys(refs):
            references.setdefault(reference, []).append(case_id)
    passed_references: Counter[str] = Counter()
    for (project, symbol), case_ids in references.items():
        rows = [(identity, outcome, count)
                for outcome, identities in outcomes[project].items()
                for identity, count in identities.items()
                if canonical_vstest_identity(identity).endswith("." + symbol)]
        if len({canonical_vstest_identity(identity) for identity, _, _ in rows}) != 1:
            failures.append("release Golden case lacks unique method: " + ", ".join(case_ids))
            continue
        terminals: dict[str, Counter[str]] = {case_id: Counter() for case_id in case_ids}
        for identity, outcome, count in rows:
            case_id = case_ids[0]
            if len(case_ids) > 1:
                match = re.match(r'^[^(]+\(caseId: "([^"]+)"(?:, |\))', identity)
                if match is None or match[1] not in terminals:
                    failures.append(f"release Golden has an undeclared case identity: {symbol}")
                    continue
                case_id = match[1]
            terminals[case_id][outcome] += count
        for case_id, counts in terminals.items():
            if counts != Counter({"Passed": 1}):
                failures.append(f"release Golden case lacks unique passed execution: {case_id} ({dict(counts)})")
            else:
                passed_references[case_id] += 1
    passed = {case_id for case_id, refs in cases.items()
              if passed_references[case_id] == len(refs)}
    if categories is None:
        categories = {"output-compared": list(cases)}
    ledger = {
        "schemaVersion": 1,
        "succeeded": not failures and passed == set(cases),
        "approvedSkippedTests": list(mirror_golden_skip_identities(
            CiDotnetProject("tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj")
        )),
        "categories": {
            category: {
                "declaredCaseIds": sorted(ids),
                "executedPassedCaseIds": sorted(passed.intersection(ids)),
                "declaredCount": len(ids),
                "executedPassedCount": len(passed.intersection(ids)),
                "required": category in {"output-compared", "expected-refusal"},
            }
            for category, ids in categories.items()
        },
        "failures": failures,
    }
    ledger_path = coverage_directory / "release-golden-ledger.json"
    ledger_path.write_text(json.dumps(ledger, indent=2) + "\n", encoding="utf-8")
    print(f"Release Golden ledger: {ledger_path}")
    if failures:
        raise RuntimeError("; ".join(failures))
    for case_id in sorted(passed):
        print(f"Release Golden executed: {case_id}")
    print(f"Release Golden: {len(passed)} required cases passed; not a full-suite coverage gate.")


def verify_local_dotnet_coverage(log_path: Path | None = None) -> None:
    """Collect the already-built local inventory; the parent owns SDK cleanup."""

    collect_local_dotnet_coverage(
        resolve_dotnet(),
        reset_coverage_directory("dotnet"),
        DOTNET_COVERAGE_WORK_ROOT,
        dotnet_batch_environment(),
        log_path,
        work_owner_root=(
            Path(os.environ[TEST_SESSION_ENVIRONMENT_VARIABLE])
            if os.environ.get(TEST_SESSION_ENVIRONMENT_VARIABLE)
            else ROOT
        ),
    )


def verify_dotnet(
    log_path: Path | None = None, *, release_golden: bool = False,
    require_private_golden: bool = False,
) -> None:
    golden_plan = release_golden_plan(require_private_golden=require_private_golden) if release_golden else None
    dotnet = resolve_dotnet()
    coverage_directory = reset_coverage_directory("dotnet")
    environment = dotnet_batch_environment()
    failure: BaseException | None = None
    try:
        run_dotnet_build_plan(
            dotnet, environment=environment, log_path=log_path,
            **({"include_prebuild_checks": False} if golden_plan is not None else {}),
        )
        collect_local_dotnet_coverage(
            dotnet,
            coverage_directory,
            DOTNET_COVERAGE_WORK_ROOT,
            environment,
            log_path,
            work_owner_root=(
                Path(os.environ[TEST_SESSION_ENVIRONMENT_VARIABLE])
                if os.environ.get(TEST_SESSION_ENVIRONMENT_VARIABLE)
                else ROOT
            ),
            **({"projects": golden_plan[0], "collect_coverage": False,
                "test_case_filters": release_golden_test_filters(golden_plan[1])}
               if golden_plan is not None else {}),
        )
    except BaseException as error:
        failure = error
    finally:
        # Avalonia/Roslyn may start compiler servers even with node reuse disabled.
        # Stop only servers from the repository-selected SDK after every verification run.
        try:
            cleanup_dotnet_batch(dotnet, environment, log_path)
        except BaseException as error:
            failure = combine_failures(failure, error)
        if golden_plan is not None and not isinstance(failure, KeyboardInterrupt):
            try:
                require_release_golden_results(
                    coverage_directory, golden_plan[1], golden_plan[2], run_failure=failure,
                )
            except BaseException as error:
                failure = combine_failures(failure, error, secondary_label="Golden ledger")
    if failure is not None:
        raise failure


def bootstrap_test_project() -> CiDotnetProject:
    """Return the one Bootstrap test project of the closed CI inventory."""

    matches = tuple(
        project for project in flatten_ci_dotnet_projects()
        if project.name == BOOTSTRAP_TEST_PROJECT
    )
    if len(matches) != 1:
        raise RuntimeError(f"{BOOTSTRAP_TEST_PROJECT} must appear once in the CI project inventory")
    return matches[0]


def bootstrap_shard_lane(
    shard: str,
    project: CiDotnetProject,
    dotnet: str,
    test_assembly: Path,
    environment: dict[str, str],
    unfiltered: VstestDiscoveryListing,
    results_root: Path,
) -> VerificationLane:
    """Admit one CI Bootstrap shard with the CI check, then run it and check its TRX."""

    def action(log_path: Path | None) -> None:
        results_directory = results_root / shard
        results_directory.mkdir(parents=True)
        discovery_report = results_directory / "discovered-tests.txt"
        test_case_filter = ci_bootstrap_filter(shard)
        run(
            dotnet_vstest_discovery_command(
                dotnet, test_assembly, test_case_filter=test_case_filter,
            ),
            environment=environment,
            log_path=discovery_report,
        )
        complete = require_ci_bootstrap_discovery(
            shard, discovery_report, unfiltered.display, unfiltered.fully_qualified,
        )
        run(
            local_dotnet_vstest_command(
                dotnet, test_assembly, None, results_directory,
                test_case_filter=test_case_filter,
            ),
            environment=environment,
            log_path=log_path,
        )
        require_local_dotnet_project_evidence(
            project,
            results_directory,
            discovery_report,
            require_coverage=False,
            # The shard runs on this host, so the skips approved for this host apply.
            approved_skips=ci_partition_approved_skips(
                project, complete, parse_vstest_discovery(discovery_report),
                current_dotnet_producer_platform(),
            ),
        )

    return VerificationLane(shard, action)


def run_local_bootstrap_shards(
    dotnet: str,
    environment: dict[str, str],
    results_root: Path,
    *,
    jobs: int,
) -> None:
    """Run every CI Bootstrap shard from the built Release output, ``jobs`` at a time.

    Each shard uses its CI filter and the CI admission check, so the shards
    together run the complete discovery once. The output must not change.
    """

    project = bootstrap_test_project()
    source_output, _ = find_project_release_output(project)
    description = f"{project.name} pre-push Release output"
    source_hashes = regular_tree_hashes(source_output, boundary=ROOT, description=description)
    test_assembly = source_output / f"{project.name}.dll"
    results_root.mkdir(parents=True)
    unfiltered = VstestDiscoveryListing(
        results_root / "unfiltered-tests.txt", results_root / "unfiltered-fqn.txt",
    )
    run(
        dotnet_vstest_discovery_command(dotnet, test_assembly),
        environment=environment,
        log_path=unfiltered.display,
    )
    run(
        dotnet_vstest_fully_qualified_discovery_command(
            dotnet, test_assembly, unfiltered.fully_qualified,
        ),
        environment=environment,
        log_path=results_root / "discovery.log",
    )
    # A stale or overlapping term fails here, before any shard starts.
    ci_bootstrap_partition(parse_vstest_discovery(unfiltered.display))
    results = run_lanes(
        tuple(
            bootstrap_shard_lane(
                shard, project, dotnet, test_assembly, environment, unfiltered, results_root,
            )
            for shard in ("bootstrap", *CI_BOOTSTRAP_PARTS)
        ),
        jobs=jobs,
        log_directory=results_root / "logs",
        lane_timeout_seconds=LOCAL_DOTNET_COVERAGE_LANE_TIMEOUT_SECONDS,
        preserve_cancellation_request=True,
    )
    report_lane_results(results)
    failure: BaseException | None = None
    try:
        require_regular_tree_hashes(
            source_output, source_hashes, boundary=ROOT, description=description,
        )
    except BaseException as error:
        failure = error
    failed = [result.name for result in results if not result.succeeded]
    if failed:
        failure = combine_failures(
            failure,
            RuntimeError("Bootstrap CI shards failed: " + ", ".join(failed)),
            secondary_label="Bootstrap shards",
        )
    if failure is not None:
        raise failure


def verify_pre_push(*, shard_jobs: int | None = None) -> None:
    """Check structure, build, run the quick Bootstrap inventory tests, then optionally every CI shard.

    This is a local check before a push, not a full verifier pass. The structure
    lane runs first because it takes seconds and catches confidential-path and
    reference-provenance failures before the build.
    """

    verify_structure(None)
    project = bootstrap_test_project()
    dotnet = resolve_dotnet()
    coverage_directory = reset_coverage_directory("dotnet")
    environment = dotnet_batch_environment()
    failure: BaseException | None = None
    try:
        run_dotnet_build_plan(dotnet, environment=environment, log_path=None)
        collect_local_dotnet_coverage(
            dotnet,
            coverage_directory,
            DOTNET_COVERAGE_WORK_ROOT,
            environment,
            None,
            work_owner_root=(
                Path(os.environ[TEST_SESSION_ENVIRONMENT_VARIABLE])
                if os.environ.get(TEST_SESSION_ENVIRONMENT_VARIABLE)
                else ROOT
            ),
            projects=(project,),
            collect_coverage=False,
            test_case_filters={project.name: PRE_PUSH_QUICK_FILTER},
        )
        if shard_jobs is not None:
            run_local_bootstrap_shards(
                dotnet, environment, coverage_directory / "bootstrap-shards", jobs=shard_jobs,
            )
    except BaseException as error:
        failure = error
    finally:
        try:
            cleanup_dotnet_batch(dotnet, environment, None)
        except BaseException as error:
            failure = combine_failures(failure, error)
    if failure is not None:
        raise failure


def ci_dotnet_build_command(
    dotnet: str,
    project: CiDotnetProject,
) -> list[str]:
    """Build one Release test project before taking its immutable snapshot."""

    return [
        dotnet,
        "build",
        str(ROOT / project.relative_path),
        "-c",
        "Release",
        "--no-restore",
    ]


def require_ci_source_sha() -> str:
    source_sha = os.environ.get("GITHUB_SHA", "").strip().casefold()
    if CI_SOURCE_SHA_PATTERN.fullmatch(source_sha) is None:
        raise RuntimeError(
            "GITHUB_SHA must contain the exact 40-character CI source SHA"
        )
    return source_sha


def require_ci_run_provenance() -> tuple[str, int]:
    """Return the exact GitHub Actions run id and run attempt of this CI job."""

    run_id = os.environ.get("GITHUB_RUN_ID", "").strip()
    run_attempt = os.environ.get("GITHUB_RUN_ATTEMPT", "").strip()
    if (
        CI_RUN_NUMBER_PATTERN.fullmatch(run_id) is None
        or CI_RUN_NUMBER_PATTERN.fullmatch(run_attempt) is None
    ):
        raise RuntimeError(
            "GITHUB_RUN_ID and GITHUB_RUN_ATTEMPT must name the exact CI run attempt"
        )
    return run_id, int(run_attempt)


def ci_dotnet_evidence_artifact_base(owner: str) -> str:
    """Return one producer's ci.yml evidence artifact name without its attempt suffix."""

    return "dotnet-build-evidence" if owner == "build" else f"dotnet-test-{owner}-evidence"


def ci_dotnet_evidence_artifact_name(owner: str, run_attempt: int) -> str:
    """Return the per-attempt evidence artifact name that ci.yml uploads for one producer."""

    return (
        f"{ci_dotnet_evidence_artifact_base(owner)}"
        f"{CI_DOTNET_ARTIFACT_ATTEMPT_SEPARATOR}{run_attempt}"
    )


def repository_sdk_version() -> str:
    document = json.loads((ROOT / "global.json").read_text(encoding="utf-8"))
    version = document.get("sdk", {}).get("version")
    if not isinstance(version, str) or not version:
        raise RuntimeError("global.json is missing the pinned SDK version")
    return version


def require_logged_sdk_version(log_path: Path, expected: str) -> None:
    lines = {line.strip() for line in log_path.read_text(encoding="utf-8").splitlines()}
    if expected not in lines:
        raise RuntimeError(
            f"resolved .NET SDK does not match global.json: expected {expected}"
        )


def reset_ci_dotnet_evidence_directory(
    directory: Path, *, boundary: Path | None = None
) -> Path:
    target = validated_disposable_directory(
        directory,
        ROOT if boundary is None else boundary,
    )
    if target.exists():
        shutil.rmtree(target)
    target.mkdir(parents=True)
    return target


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as source:
        while chunk := source.read(1024 * 1024):
            digest.update(chunk)
    return digest.hexdigest()


def regular_tree_hashes(
    directory: Path,
    *,
    boundary: Path,
    description: str,
) -> dict[str, str]:
    """Hash one closed regular-file tree without following reparse points."""

    root = directory.absolute()
    return {
        path.relative_to(root).as_posix(): sha256_file(path)
        for path in enumerate_regular_files(
            directory,
            boundary=boundary,
            description=description,
        )
    }


def require_regular_tree_hashes(
    directory: Path,
    expected: dict[str, str],
    *,
    boundary: Path,
    description: str,
) -> None:
    """Fail closed when a regular-file inventory or any content hash changed."""

    observed = regular_tree_hashes(
        directory,
        boundary=boundary,
        description=description,
    )
    if observed != expected:
        raise RuntimeError(f"{description} inventory or hash changed")


def snapshot_regular_tree(
    source: Path,
    destination: Path,
    *,
    source_boundary: Path,
    destination_boundary: Path,
) -> dict[str, str]:
    """Copy one immutable regular-file snapshot and verify both sides exactly."""

    source_hashes = regular_tree_hashes(
        source,
        boundary=source_boundary,
        description="coverage source output",
    )
    target = validated_path_within_root(
        destination,
        destination_boundary,
        description="coverage shadow output",
    )
    if target.exists():
        raise RuntimeError(f"coverage shadow output already exists: {target}")
    target.mkdir(parents=True)
    for relative_path in source_hashes:
        source_file = source.joinpath(*PurePosixPath(relative_path).parts)
        destination_file = target.joinpath(*PurePosixPath(relative_path).parts)
        destination_file.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source_file, destination_file, follow_symlinks=False)
    require_regular_tree_hashes(
        source,
        source_hashes,
        boundary=source_boundary,
        description="coverage source output changed during snapshot",
    )
    require_regular_tree_hashes(
        target,
        source_hashes,
        boundary=destination_boundary,
        description="coverage shadow output",
    )
    return source_hashes


def require_regular_file(path: Path, root: Path, *, description: str) -> Path:
    current = validated_path_within_root(path, root, description=description)
    relative = current.relative_to(root.absolute())
    try:
        mode = current.stat(follow_symlinks=False).st_mode
    except OSError as error:
        raise RuntimeError(
            f"missing {description} file: {relative.as_posix()}"
        ) from error
    if not stat.S_ISREG(mode):
        raise RuntimeError(f"non-regular {description} is forbidden: {current}")
    return current


def optional_regular_file(
    path: Path,
    root: Path,
    *,
    description: str,
) -> Path | None:
    """Return an optional regular file while rejecting every invalid entry."""

    current = validated_path_within_root(path, root, description=description)
    try:
        mode = current.stat(follow_symlinks=False).st_mode
    except FileNotFoundError:
        return None
    except OSError as error:
        raise RuntimeError(f"invalid {description}: {current}") from error
    if not stat.S_ISREG(mode):
        raise RuntimeError(f"non-regular {description} is forbidden: {current}")
    return current


def enumerate_regular_files(
    directory: Path,
    *,
    boundary: Path,
    description: str,
) -> tuple[Path, ...]:
    root = validated_path_within_root(directory, boundary, description=description)
    if not root.is_dir() or is_reparse_point(root):
        raise RuntimeError(f"invalid {description} directory: {directory}")
    files: list[Path] = []
    for current_text, directory_names, file_names in os.walk(
        root,
        topdown=True,
        followlinks=False,
    ):
        current = Path(current_text)
        for name in directory_names:
            child = current / name
            if is_reparse_point(child) or not child.is_dir():
                raise RuntimeError(f"reparse-point {description} is forbidden: {child}")
        for name in file_names:
            files.append(
                require_regular_file(current / name, root, description=description)
            )
    return tuple(sorted(files))


def require_ci_regular_file(path: Path, evidence_root: Path) -> Path:
    return require_regular_file(path, evidence_root, description=".NET CI evidence")


def enumerate_ci_regular_files(directory: Path) -> tuple[Path, ...]:
    return enumerate_regular_files(
        directory,
        boundary=directory,
        description=".NET CI evidence",
    )


def ci_relative_path(path: Path, evidence_root: Path) -> str:
    return path.absolute().relative_to(evidence_root.absolute()).as_posix()


def write_ci_manifest(path: Path, document: dict[str, object]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(
        json.dumps(document, indent=2, sort_keys=True) + "\n",
        encoding="utf-8",
        newline="\n",
    )


def ci_file_hashes(paths: Sequence[Path], evidence_root: Path) -> dict[str, str]:
    hashes: dict[str, str] = {}
    for path in sorted(paths):
        if not path.exists() and not is_reparse_point(path):
            continue
        regular = require_ci_regular_file(path, evidence_root)
        hashes[ci_relative_path(regular, evidence_root)] = sha256_file(regular)
    return hashes


def publish_ci_dotnet_artifact(
    source_root: Path,
    upload_root: Path,
    manifest_relative_path: str,
    file_hashes: dict[str, str],
    *,
    upload_boundary: Path | None = None,
) -> None:
    """Copy only declared regular evidence into a clean upload tree."""

    expected_paths = {manifest_relative_path, *file_hashes}
    target = reset_ci_dotnet_evidence_directory(
        upload_root,
        boundary=ROOT if upload_boundary is None else upload_boundary,
    )
    source_files: dict[str, Path] = {}
    for relative_path in sorted(expected_paths):
        source = resolve_ci_evidence_file(source_root, relative_path)
        if (
            relative_path in file_hashes
            and sha256_file(source) != file_hashes[relative_path]
        ):
            raise RuntimeError(
                f".NET CI evidence hash changed before upload: {relative_path}"
            )
        source_files[relative_path] = source

    for relative_path, source in source_files.items():
        destination = target.joinpath(*PurePosixPath(relative_path).parts)
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source, destination, follow_symlinks=False)

    actual_paths = {
        ci_relative_path(path, target) for path in enumerate_ci_regular_files(target)
    }
    if actual_paths != expected_paths:
        raise RuntimeError(".NET CI upload staging contains missing or extra files")
    for relative_path, expected_hash in file_hashes.items():
        staged = resolve_ci_evidence_file(target, relative_path)
        if sha256_file(staged) != expected_hash:
            raise RuntimeError(
                f"staged .NET CI evidence hash mismatch: {relative_path}"
            )


def parse_trx_counters(path: Path | TrxReport) -> dict[str, int]:
    report = read_trx(path)
    path = report.path
    counters = report.document.find(".//{*}Counters")
    if counters is None:
        raise RuntimeError(f"TRX result has no counters: {path}")
    names = ("total", "executed", "passed", "failed")
    try:
        values = {name: int(counters.attrib[name]) for name in names}
    except (KeyError, ValueError) as error:
        raise RuntimeError(f"TRX result has invalid counters: {path}") from error
    skipped = values["total"] - values["executed"]
    if skipped < 0 or values["passed"] + values["failed"] != values["executed"]:
        raise RuntimeError(f"TRX result has inconsistent counters: {path}")
    return {
        "total": values["total"],
        "passed": values["passed"],
        "failed": values["failed"],
        "skipped": skipped,
    }


def reject_duplicate_json_keys(pairs: list[tuple[str, object]]) -> dict[str, object]:
    document: dict[str, object] = {}
    for key, value in pairs:
        if key in document:
            raise RuntimeError(f"duplicate JSON key in .NET CI evidence: {key}")
        document[key] = value
    return document


def normalize_ci_dotnet_coverage_reports(
    json_report: Path,
    cobertura_report: Path,
    repository_root: Path | None = None,
) -> None:
    """Remove runner-specific roots while preserving exact coverage evidence."""

    repository_root = ROOT if repository_root is None else repository_root
    try:
        with json_report.open(encoding="utf-8") as handle:
            json_document = json.load(
                handle,
                object_pairs_hook=reject_duplicate_json_keys,
            )
    except (OSError, UnicodeError, json.JSONDecodeError) as error:
        raise RuntimeError(f"invalid Coverlet JSON evidence: {json_report}") from error
    if not isinstance(json_document, dict):
        raise RuntimeError(f"invalid Coverlet JSON evidence: {json_report}")
    normalized_document: dict[str, object] = {}
    json_source_identities: dict[str, str] = {}
    for module_name, raw_sources in json_document.items():
        if not isinstance(module_name, str) or not isinstance(raw_sources, dict):
            raise RuntimeError(f"invalid Coverlet JSON evidence: {json_report}")
        normalized_sources: dict[str, object] = {}
        for source_path, classes in raw_sources.items():
            if not isinstance(source_path, str) or not isinstance(classes, dict):
                raise RuntimeError(f"invalid Coverlet JSON evidence: {json_report}")
            try:
                relative_path = repository_relative_coverage_source(
                    source_path,
                    repository_root,
                )
            except ValueError as error:
                raise RuntimeError(
                    f"Coverlet JSON source is outside the producer repository: {source_path}"
                ) from error
            prior_identity = json_source_identities.setdefault(
                relative_path,
                source_path,
            )
            if prior_identity != source_path or relative_path in normalized_sources:
                raise RuntimeError(
                    f"Coverlet JSON source identity collides after normalization: {relative_path}"
                )
            normalized_sources[relative_path] = classes
        normalized_document[module_name] = normalized_sources
    normalized_json = (
        json.dumps(normalized_document, indent=2, ensure_ascii=False) + "\n"
    )

    try:
        cobertura_tree = ET.parse(cobertura_report)
    except (OSError, ET.ParseError) as error:
        raise RuntimeError(f"invalid Cobertura evidence: {cobertura_report}") from error
    cobertura_root = cobertura_tree.getroot()
    source_containers = cobertura_root.findall("./sources")
    if len(source_containers) > 1:
        raise RuntimeError("Cobertura evidence has multiple source-root containers")
    source_roots = tuple(
        source.text.strip()
        for source in cobertura_root.findall("./sources/source")
        if source.text and source.text.strip()
    )
    cobertura_source_identities: dict[str, str] = {}
    for class_node in cobertura_root.findall(".//class"):
        filename = class_node.get("filename")
        if not filename:
            raise RuntimeError("Cobertura class is missing its source filename")
        try:
            relative_path = repository_relative_coverage_source(
                filename,
                repository_root,
                source_roots,
            )
        except ValueError as error:
            raise RuntimeError(
                f"Cobertura source is not a unique producer repository path: {filename}"
            ) from error
        prior_identity = cobertura_source_identities.setdefault(
            relative_path,
            filename,
        )
        if prior_identity != filename:
            raise RuntimeError(
                f"Cobertura source identity collides after normalization: {relative_path}"
            )
        class_node.set("filename", relative_path)
    if source_containers:
        sources_node = source_containers[0]
    else:
        sources_node = ET.Element("sources")
        cobertura_root.insert(0, sources_node)
    sources_node.clear()
    ET.SubElement(sources_node, "source").text = "."
    ET.indent(cobertura_tree, space="  ")
    json_report.write_text(
        normalized_json,
        encoding="utf-8",
        newline="\n",
    )
    cobertura_tree.write(
        cobertura_report,
        encoding="utf-8",
        xml_declaration=True,
    )


def canonicalize_dotnet_project_reports(
    owner_name: str,
    results_directory: Path,
) -> tuple[Path, Path, Path]:
    regular_files = enumerate_ci_regular_files(results_directory)
    return canonicalize_dotnet_project_reports_from_files(
        owner_name,
        results_directory,
        regular_files,
    )


def canonicalize_dotnet_project_reports_from_files(
    owner_name: str,
    results_directory: Path,
    regular_files: Sequence[Path],
) -> tuple[Path, Path, Path]:
    """Retain one exact TRX and one hash-identical coverage attachment pair."""

    trx_reports = tuple(
        path for path in regular_files if path.suffix.casefold() == ".trx"
    )
    json_reports = tuple(path for path in regular_files if path.name == "coverage.json")
    cobertura_reports = tuple(
        path for path in regular_files if path.name == "coverage.cobertura.xml"
    )
    if (
        len(trx_reports) != 1
        or trx_reports[0].name != "test-results.trx"
        or not json_reports
        or {report.parent for report in json_reports}
        != {report.parent for report in cobertura_reports}
    ):
        raise RuntimeError(
            f"{owner_name} must emit exactly one TRX and one paired coverage report"
        )
    json_hashes = {sha256_file(report) for report in json_reports}
    cobertura_hashes = {sha256_file(report) for report in cobertura_reports}
    if len(json_hashes) != 1 or len(cobertura_hashes) != 1:
        raise RuntimeError(f"{owner_name} emitted divergent coverage attachments")
    canonical_parent = min(
        (report.parent for report in json_reports),
        key=lambda parent: len(parent.relative_to(results_directory).parts),
    )
    for report in (*json_reports, *cobertura_reports):
        if report.parent != canonical_parent:
            report.unlink()
    json_report = canonical_parent / "coverage.json"
    cobertura_report = canonical_parent / "coverage.cobertura.xml"
    return trx_reports[0], json_report, cobertura_report


def collect_ci_project_evidence(
    project: CiDotnetProject,
    results_directory: Path,
    evidence_root: Path,
    discovery_report: Path,
    test_assembly_sha256: str,
    producer_platform: str,
    *,
    allow_failed: bool = False,
    approved_skips: Counter[str] | None = None,
) -> tuple[dict[str, object], tuple[Path, ...]]:
    trx_report, json_report, cobertura_report = canonicalize_dotnet_project_reports(
        project.name,
        results_directory,
    )
    normalize_ci_dotnet_coverage_reports(json_report, cobertura_report)

    report = read_trx(trx_report)
    counters = parse_trx_counters(report)
    require_discovered_test_results(
        project, discovery_report, report, counters, producer_platform,
        allow_failed=allow_failed,
        approved_skips=approved_skips,
    )

    evidence_paths = (discovery_report, trx_report, json_report, cobertura_report)
    return (
        {
            "relativePath": project.relative_path,
            "total": counters["total"],
            "passed": counters["passed"],
            "failed": counters["failed"],
            "skipped": counters["skipped"],
            "testAssemblySha256": test_assembly_sha256,
            "discovery": ci_relative_path(discovery_report, evidence_root),
            "trx": ci_relative_path(trx_report, evidence_root),
            "coverageJson": ci_relative_path(json_report, evidence_root),
            "coverageCobertura": ci_relative_path(cobertura_report, evidence_root),
        },
        evidence_paths,
    )


def collect_ci_failed_project_evidence(
    project_name: str,
    results_directory: Path,
    *,
    include_hang: bool = False,
) -> CiFailedProjectEvidence:
    """Keep a failed project's diagnostics under the passing-evidence rules.

    Only the canonical discovery list and TRX are kept, unchanged, plus one
    coverage pair that passes the same pairing and runner-path normalization as
    passing evidence. Coverage that fails those rules is omitted under a fixed
    reason; a reparse point or non-regular entry rejects the whole directory.
    CI attempts also retain their log and bounded blame attachments when requested.
    """

    root = results_directory.absolute()
    if not root.exists() and not is_reparse_point(root):
        return CiFailedProjectEvidence((), None)
    regular_files = enumerate_ci_regular_files(root)
    discovery = root / "discovered-tests.txt"
    trx_report = root / "test-results.trx"
    paths = [path for path in (discovery, trx_report) if path in regular_files]
    omissions: list[str] = []
    diagnostics: list[str] = []
    if include_hang:
        try:
            paths.extend(collect_ci_hang_attachments(root, regular_files=regular_files))
        except (RuntimeError, OSError) as error:
            # The tree passed custody above. Invalid regular attachments must
            # not discard the independent original TRX and attempt log.
            omissions.append(CI_HANG_ATTACHMENTS_REJECTED)
            diagnostics.append(f"{CI_HANG_ATTACHMENTS_REJECTED}: {error}")
        attempt_log = root / "attempt.log"
        if attempt_log in regular_files:
            paths.append(attempt_log)
    if any(
        path.name in {"coverage.json", "coverage.cobertura.xml"} for path in regular_files
    ):
        reason = CI_COVERAGE_NOT_PAIRED
        try:
            _, json_report, cobertura_report = (
                canonicalize_dotnet_project_reports_from_files(
                    project_name, root, regular_files
                )
            )
            reason = CI_COVERAGE_NOT_NORMALIZED
            normalize_ci_dotnet_coverage_reports(json_report, cobertura_report)
        except (RuntimeError, OSError) as error:
            omissions.append(reason)
            diagnostics.append(f"{reason}: {error}")
        else:
            paths.extend((json_report, cobertura_report))
    failed_tests: tuple[str, ...] | None = None
    if trx_report in regular_files:
        try:
            outcomes = parse_trx_test_outcomes(trx_report, preserve_case_identity=True)
        except (RuntimeError, OSError):
            pass
        else:
            failed_tests = tuple(sorted(outcomes["Failed"].elements()))
    return CiFailedProjectEvidence(
        tuple(paths), failed_tests, tuple(omissions), tuple(diagnostics)
    )


def append_ci_shard_diagnostics(
    log_path: Path, project_name: str, diagnostics: Sequence[str]
) -> None:
    """Keep raw failure-evidence diagnostics in shard.log, out of the public report."""

    if not diagnostics:
        return
    try:
        with log_path.open("a", encoding="utf-8", newline="\n") as log:
            for diagnostic in diagnostics:
                line = re.sub(r"[\x00-\x1f\x7f]", " ", diagnostic)
                log.write(f"{project_name} failure evidence: {line}\n")
    except OSError:
        print(
            f"{project_name} failure-evidence diagnostics could not be added to shard.log",
            file=sys.stderr,
            flush=True,
        )


def append_ci_step_summary(markdown: str) -> None:
    """Append to the GitHub step summary when the runner provides one."""

    summary_path = os.environ.get("GITHUB_STEP_SUMMARY", "").strip()
    if not summary_path:
        return
    try:
        with open(summary_path, "a", encoding="utf-8", newline="\n") as summary:
            summary.write(markdown)
    except OSError as error:
        print(f"GitHub step summary could not be written: {error}", file=sys.stderr, flush=True)


def ci_report_line(text: str) -> str:
    """Return one report line without control characters or Markdown code fences."""

    return re.sub(r"[\x00-\x1f\x7f]", " ", text).replace("`", "'")


def ci_workflow_command_data(text: str) -> str:
    """Escape workflow-command data, including unverified producer diagnostics."""

    return text.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")


def ci_prints_failure_messages() -> bool:
    """A re-run of a workflow run prints failure messages; its first run does not."""

    attempt = os.environ.get("GITHUB_RUN_ATTEMPT", "").strip()
    return CI_RUN_NUMBER_PATTERN.fullmatch(attempt) is not None and int(attempt) > 1


def remove_ci_byte_dumps(text: str) -> str:
    """Remove byte lists and long hex runs that could quote firmware content."""

    text = CI_BYTE_LIST_PATTERN.sub(CI_BYTES_REMOVED, text)
    text = CI_BYTE_RUN_PATTERN.sub(CI_BYTES_REMOVED, text)
    return CI_HEX_STRING_PATTERN.sub(CI_BYTES_REMOVED, text)


def scrub_ci_test_output(
    evidence_paths: Sequence[Path], *, keep_messages: bool
) -> list[Path]:
    """Clean raw test output from evidence before it is hashed and published.

    The job log and artifacts are public. Console logs, captured output and
    RunInfos are never published. A re-run keeps each result's ErrorInfo, without
    byte dumps. Test names and outcomes always stay, so every evidence check
    still applies. An unreadable TRX cannot be cleaned and is not published.
    """

    ET.register_namespace("", "http://microsoft.com/schemas/VisualStudio/TeamTest/2010")
    published: list[Path] = []
    for path in evidence_paths:
        if path.name == "attempt.log":
            path.write_text("Test output scrubbed.\n", encoding="utf-8")
        elif path.suffix.casefold() == ".trx":
            try:
                document = ET.parse(path)
            except (ET.ParseError, LookupError, ValueError):
                continue
            for element in document.iter():
                for child in list(element):
                    name = child.tag.rsplit("}", 1)[-1]
                    if name == "RunInfos" or (name == "Output" and not keep_messages):
                        element.remove(child)
                    elif name == "Output":
                        for captured in list(child):
                            if captured.tag.rsplit("}", 1)[-1] != "ErrorInfo":
                                child.remove(captured)
                        for quoted in child.iter():
                            if quoted.text:
                                quoted.text = remove_ci_byte_dumps(quoted.text)
            document.write(path, encoding="utf-8", xml_declaration=True)
        published.append(path)
    return published


def collect_ci_failure_kinds(evidence_paths: Sequence[Path]) -> dict[str, list[str]]:
    """Name each failed method's exception type or assertion, never its message."""

    kinds: dict[str, list[str]] = {}
    for method, failure in iter_ci_trx_failures(evidence_paths):
        found = CI_FAILURE_KIND_PATTERN.match(failure.message)
        if found is None:
            continue
        names = kinds.setdefault(method, [])
        if (name := found[1] or found[2]) not in names:
            names.append(name)
    return kinds


def collect_ci_failure_locations(evidence_paths: Sequence[Path]) -> dict[str, list[str]]:
    """Name each failed method's source file and line, never a directory or message."""

    locations: dict[str, list[str]] = {}
    for method, failure in iter_ci_trx_failures(evidence_paths):
        found = CI_FAILURE_LOCATION_PATTERN.search(failure.stack_trace)
        if found is None:
            continue
        places = locations.setdefault(method, [])
        if (place := f"{found[1]}:{found[2]}") not in places:
            places.append(place)
    return locations


def iter_ci_trx_failures(evidence_paths: Sequence[Path]) -> Iterator[tuple[str, TrxTestFailure]]:
    """Yield each failed method and result from the readable TRX files."""

    for path in evidence_paths:
        if path.suffix.casefold() != ".trx":
            continue
        failures: list[TrxTestFailure] = []
        try:
            parse_trx_test_outcomes(path, failed_results=failures)
        except (RuntimeError, OSError, ValueError, LookupError):
            continue
        for failure in failures:
            yield failure.identity.split("(", 1)[0], failure


def report_ci_test_failure_details(
    label: str,
    reports: Sequence[tuple[str, str, Path]],
) -> None:
    """Project bounded failed ErrorInfo from retained TRX; never decide a verdict.

    Callers supply canonical regular files under existing evidence custody. A
    missing/unreadable TRX adds no details and does not change its caller's gate.
    Both attempts share the identity cap; duplicate results cannot multiply output.
    """

    failures: dict[tuple[str, str], dict[str, TrxTestFailure]] = {}
    for project, attempt, trx in reports:
        details: list[TrxTestFailure] = []
        try:
            parse_trx_test_outcomes(
                trx, preserve_case_identity=True, failed_results=details
            )
        # LookupError: a TRX that declares an unknown XML encoding.
        except (RuntimeError, OSError, ValueError, LookupError):
            continue
        for failure in details:
            failures.setdefault((project, failure.identity), {}).setdefault(
                attempt, failure
            )
    if not failures:
        return
    summary = [
        f"### .NET CI {ci_report_line(label)}: failed test details",
        "",
        "```text",
    ]
    marker = "... [truncated]"
    for (project, identity), attempts in list(failures.items())[:CI_RETRY_MAX_FQNS]:
        for attempt, failure in attempts.items():
            message = failure.message
            if len(message) > CI_FAILURE_MESSAGE_MAX_CHARS:
                message = message[: CI_FAILURE_MESSAGE_MAX_CHARS - len(marker)] + marker
            stack_lines = failure.stack_trace.splitlines(keepends=True)
            stack = "".join(stack_lines[:CI_FAILURE_STACK_MAX_LINES])
            if len(stack_lines) > CI_FAILURE_STACK_MAX_LINES:
                stack += marker
            lines = [
                f"{project} {identity} ({attempt})",
                "Message:",
                message or "(no message in TRX)",
                "Stack trace:",
                stack or "(no stack trace in TRX)",
            ]
            # Only this command carries raw TRX text into the log. In particular,
            # a line beginning with :: stays data inside the escaped command.
            # Notices do not consume the warning quota used by the release's
            # existing Flaky test annotations, even in the early aggregate report.
            data = ci_workflow_command_data("\n".join(lines))
            write_console_text(f"::notice title=Failed test::{data}\n")
            summary.extend(
                ci_report_line(line) for line in "\n".join(lines).splitlines()
            )
            summary.append("")
    omitted = len(failures) - CI_RETRY_MAX_FQNS
    if omitted > 0:
        note = f"... {omitted} more failed identities in the TRX [truncated]"
        write_console_text(note + "\n")
        summary.append(note)
    summary.extend(["```", ""])
    append_ci_step_summary("\n".join(summary))


def report_ci_failed_tests(
    shard: str,
    artifact_name: str,
    failed_projects: Sequence[tuple[str, CiFailedProjectEvidence]],
    failure_kinds: dict[str, list[str]] | None = None,
    *,
    failure_locations: dict[str, list[str]] | None = None,
    hang_attachments: Sequence[Path] = (),
) -> None:
    """Name failed tests and omitted evidence in the job log and step summary.

    This prints only test method names, exception types, source file names with
    line numbers and fixed omission reasons. Failure messages are projected separately by
    report_ci_test_failure_details, and only on a re-run.
    Bounded hang attachments name only tests that did not finish.
    """

    if not failed_projects:
        return
    console = [f"\n.NET CI shard {shard} failed projects:"]
    summary = [f"### .NET CI shard `{shard}` failures", ""]
    for project_name, evidence in failed_projects:
        identities = evidence.failed_tests or ()
        source = "TRX"
        if hang_attachments:
            source = "hang/crash sequence"
            unfinished = []
            for path in hang_attachments:
                try:
                    document = ET.parse(path)
                except (ET.ParseError, OSError):
                    continue
                unfinished.extend(
                    test.get("Name", "")
                    for test in document.iter("Test")
                    if test.get("Completed") == "False" and test.get("Name")
                )
            # VSTest may keep a second copy of one sequence file beside the TRX.
            identities = tuple(dict.fromkeys(unfinished))
            detail = f"{len(identities)} unfinished test(s) in {source}"
        elif evidence.failed_tests is None:
            detail = f"no readable TRX; see shard.log in {artifact_name}"
        elif not identities:
            detail = f"no failed test in TRX; see shard.log in {artifact_name}"
        else:
            detail = f"{len(identities)} failed test(s) in TRX"
        console.append(f"  {project_name}: {detail}")
        summary.append(f"**{project_name}**: {detail}")
        summary.append("")
        methods = list(dict.fromkeys(identity.split("(", 1)[0] for identity in identities))
        shown = []
        for method in methods[:CI_FAILED_TEST_REPORT_LIMIT]:
            parts = [*(failure_kinds or {}).get(method, []), *(failure_locations or {}).get(method, [])]
            suffix = f" ({', '.join(parts)})" if parts else ""
            shown.append(ci_report_line(method + suffix))
        if len(methods) > len(shown):
            shown.append(f"... {len(methods) - len(shown)} more in the {source}")
        notes = [
            f"note: {ci_report_line(note)} (details in shard.log)"
            for note in evidence.omissions
        ]
        if not shown and not notes:
            continue
        console.extend(f"    - {identity}" for identity in shown)
        console.extend(f"    {note}" for note in notes)
        summary.extend(("```text", *shown, *notes, "```", ""))
    if not ci_prints_failure_messages():
        console.append(f"  {CI_RERUN_HINT}")
        summary.extend((CI_RERUN_HINT, ""))
    write_console_text("\n".join(console) + "\n")
    sys.stdout.flush()
    append_ci_step_summary("\n".join(summary) + "\n")


def require_ci_evidence_provenance(
    document: dict[str, object], label: str, run_id: str, attempt: int
) -> None:
    """Require a producer manifest to name this run and its artifact's attempt."""

    run_attempt = document.get("runAttempt")
    if (
        document.get("runId") != run_id
        or isinstance(run_attempt, bool)
        or not isinstance(run_attempt, int)
        or run_attempt != attempt
    ):
        raise RuntimeError(
            f"{label} .NET CI evidence provenance does not match run {run_id} "
            f"attempt {attempt}, the attempt its artifact name declares"
        )


def require_current_ci_producer_evidence(
    document: dict[str, object], label: str, job_result: str | None, attempt: int
) -> None:
    """Name newest evidence that contradicts its successful producer job."""

    if document.get("success") is False and job_result == "success":
        raise RuntimeError(
            f"{label} .NET CI evidence of run attempt {attempt}, the newest downloaded, "
            "reports a failed producer although its producer job succeeded; the "
            "producer's latest evidence is missing, so start a new workflow run"
        )


def combine_failures(
    primary: BaseException | None,
    secondary: BaseException,
    *,
    secondary_label: str = "cleanup",
) -> BaseException:
    if primary is None:
        return secondary
    if isinstance(primary, KeyboardInterrupt):
        primary.add_note(f"{secondary_label} also failed: {secondary}")
        return primary
    if isinstance(secondary, KeyboardInterrupt):
        secondary.add_note(f"prior failure: {primary}")
        return secondary
    return RuntimeError(f"{primary}; {secondary_label} also failed: {secondary}")


def verify_ci_dotnet_build() -> None:
    """Produce the full Release-build evidence independently of test shards."""

    evidence_root = reset_ci_dotnet_evidence_directory(
        CI_DOTNET_EVIDENCE_ROOT,
        boundary=(
            Path(os.environ[TEST_SESSION_ENVIRONMENT_VARIABLE])
            if os.environ.get(TEST_SESSION_ENVIRONMENT_VARIABLE)
            else ROOT
        ),
    )
    reset_ci_dotnet_evidence_directory(CI_DOTNET_UPLOAD_ROOT)
    output = evidence_root / "build"
    output.mkdir(parents=True)
    log_path = output / "build.log"
    dotnet = resolve_dotnet()
    environment = dotnet_batch_environment()
    failure: BaseException | None = None
    try:
        verify_windows_process_orchestration(log_path)
        run_dotnet_build_plan(dotnet, environment=environment, log_path=log_path)
        require_logged_sdk_version(log_path, repository_sdk_version())
    except BaseException as error:
        failure = error
    try:
        cleanup_dotnet_batch(dotnet, environment, log_path)
    except BaseException as error:
        failure = combine_failures(failure, error)

    file_hashes = ci_file_hashes((log_path,), evidence_root)
    run_id, run_attempt = require_ci_run_provenance()
    document = {
        "schemaVersion": CI_DOTNET_EVIDENCE_SCHEMA_VERSION,
        "kind": "dotnet-build",
        "sourceSha": require_ci_source_sha(),
        "runId": run_id,
        "runAttempt": run_attempt,
        "sdkVersion": repository_sdk_version(),
        "success": failure is None,
        "files": file_hashes,
    }
    write_ci_manifest(output / "manifest.json", document)
    try:
        publish_ci_dotnet_artifact(
            evidence_root,
            CI_DOTNET_UPLOAD_ROOT,
            "build/manifest.json",
            file_hashes,
        )
    except BaseException as error:
        failure = combine_failures(
            failure,
            error,
            secondary_label="evidence staging",
        )
    if failure is not None:
        raise failure


def collect_ci_hang_attachments(
    results_directory: Path,
    *,
    regular_files: Sequence[Path] | None = None,
) -> tuple[Path, ...]:
    """Allow only bounded VSTest sequence files; never stage memory dumps."""

    attachments = []
    if regular_files is None:
        regular_files = enumerate_ci_regular_files(results_directory)
    for path in regular_files:
        if re.fullmatch(r"Sequence_[0-9a-fA-F]{32}\.xml", path.name) is None:
            continue
        limit = CI_HANG_SEQUENCE_MAX_BYTES
        if not 0 < path.stat().st_size <= limit:
            raise RuntimeError("CI hang attachment is empty or oversized")
        attachments.append(path)
    if len(attachments) > 8:
        raise RuntimeError("CI hang attachment count exceeds eight")
    return tuple(attachments)


def _ci_result_identity_or_none(test_name: str) -> str | None:
    """Return a result's method identity, or None for an unrelated placeholder name."""

    # An unrelated `<unknown test ID ...>` row must not veto a failed-method filter;
    # such rows are matched through their TestMethod definition instead.
    try:
        return canonical_vstest_identity(test_name)
    except RuntimeError:
        return None


def ci_trx_method_identities(
    document: ET.ElementTree,
    failed: Counter[str],
    *,
    selected_fqns: set[str] | None = None,
) -> dict[str, str]:
    """Resolve a completed TRX's case names to safe, unique TestMethod FQNs."""

    summary = document.find(".//{*}ResultSummary")
    if summary is None or summary.get("outcome") not in {
        "Completed",
        "Passed",
        "Failed",
    }:
        raise RuntimeError("CI retry requires a completed TRX run")
    counters = summary.find("{*}Counters")
    fatal_counters = (
        "error",
        "timeout",
        "aborted",
        "inconclusive",
        "passedButRunAborted",
        "notRunnable",
        "disconnected",
        "inProgress",
        "pending",
    )
    try:
        if counters is None or any(
            int(counters.get(name, "0")) != 0 for name in fatal_counters
        ):
            raise ValueError("non-test terminal counters")
    except ValueError as error:
        raise RuntimeError("CI retry cannot hide a test-platform error") from error
    for info in document.findall(".//{*}RunInfo"):
        severity = info.get("outcome")
        if severity == "Error":
            # xUnit reports ordinary assertions as Error RunInfo. Admit only
            # its exact [FAIL] notification for an actually failed TRX case;
            # unknown adapter/host errors remain fatal, even with zero counters.
            notification = re.fullmatch(
                r"\[xUnit\.net \d{2}:\d{2}:\d{2}(?:\.\d+)?\]\s+(.+) \[FAIL\]",
                (info.findtext("{*}Text") or "").strip(),
            )
            if notification is None or notification[1] not in failed:
                raise RuntimeError("CI retry cannot hide a test-platform error")
        elif severity in {"Aborted", "Timeout"}:
            raise RuntimeError("CI retry cannot hide a test-platform error")
    results = document.findall(".//{*}UnitTestResult")
    raw_definitions = document.findall(".//{*}UnitTest")
    selected_ids = None
    if selected_fqns is not None:
        # Include every row of failed methods, plus metadata claiming that method.
        # Unrelated passing definitions cannot veto a safe failed-method filter.
        selected_ids = {
            result.get("testId")
            for result in results
            if _ci_result_identity_or_none(result.get("testName", "")) in selected_fqns
        }
        for definition in raw_definitions:
            method = definition.find("{*}TestMethod")
            if method is not None and (
                f"{method.get('className', '')}.{method.get('name', '')}"
                in selected_fqns
            ):
                selected_ids.add(definition.get("id"))
        results = [result for result in results if result.get("testId") in selected_ids]
    definitions: dict[str, tuple[str, str]] = {}
    for definition in raw_definitions:
        test_id = definition.get("id")
        if selected_ids is not None and test_id not in selected_ids:
            continue
        method = definition.find("{*}TestMethod")
        if not test_id or test_id in definitions or method is None:
            raise RuntimeError("CI retry requires unique TRX TestMethod definitions")
        fqn = f"{method.get('className', '')}.{method.get('name', '')}"
        # Do not interpolate display names or filter operators into VSTest syntax.
        if not re.fullmatch(r"[A-Za-z_][A-Za-z0-9_.+`]*\.[A-Za-z_][A-Za-z0-9_]*", fqn):
            raise RuntimeError("CI retry has an unsupported fully-qualified test name")
        definitions[test_id] = (fqn, definition.get("name", ""))
    identities: dict[str, str] = {}
    for result in results:
        entry = definitions.get(result.get("testId", ""))
        if entry is None:
            raise RuntimeError(
                "CI retry result has no unique TRX TestMethod definition"
            )
        fqn, definition_name = entry
        identity = result.get("testName", "")
        if re.fullmatch(r"<unknown test ID [0-9a-f]{64}>", identity):
            identity = definition_name
        if canonical_vstest_identity(identity) != fqn:
            raise RuntimeError("CI retry TestMethod and execution identity disagree")
        if identity in identities:
            raise RuntimeError("CI retry requires unique theory case identities")
        identities[identity] = fqn
    return identities


def ci_retry_selection(trx: Path | TrxReport) -> tuple[str, tuple[str, ...], Counter[str]]:
    """Select only failed FQNs; theory cases of the same FQN run together."""

    report = read_trx(trx)
    failed = parse_trx_test_outcomes(report, preserve_case_identity=True)["Failed"]
    if not failed:
        raise RuntimeError("CI retry requires failed test identities")
    identities = ci_trx_method_identities(
        report.document, failed, selected_fqns={canonical_vstest_identity(identity) for identity in failed}
    )
    if any(identity not in identities for identity in failed):
        raise RuntimeError("CI retry result has no unique TRX TestMethod definition")
    names = tuple(sorted({identities[identity] for identity in failed}))
    if len(names) > CI_RETRY_MAX_FQNS:
        raise RuntimeError("too many failures for a flaky retry")
    cases = Counter(identity for identity, fqn in identities.items() if fqn in names)
    return "|".join(f"FullyQualifiedName={name}" for name in names), names, cases


def require_ci_retry_results(
    first_trx: Path,
    retry_trx: Path,
    *,
    allow_failed: bool = False,
) -> tuple[str, ...]:
    """Require the exact failed-FQN selection to pass; no missing or extra cases."""

    _, names, selected = ci_retry_selection(first_trx)
    return require_ci_retry_cases(names, selected, retry_trx, allow_failed=allow_failed)


def require_ci_retry_cases(
    names: tuple[str, ...], selected: Counter[str], retry_trx: Path, *, allow_failed: bool = False,
) -> tuple[str, ...]:
    report = read_trx(retry_trx)
    retry = parse_trx_test_outcomes(report, preserve_case_identity=True)
    retry_identities = ci_trx_method_identities(report.document, retry["Failed"])
    observed = retry["Passed"] + retry["Failed"] + retry["NotExecuted"]
    if observed != selected or set(retry_identities.values()) != set(names):
        raise RuntimeError("CI retry executed missing or extra test identities")
    counters = parse_trx_counters(report)
    expected = {
        "total": sum(selected.values()),
        "passed": sum(retry["Passed"].values()),
        "failed": sum(retry["Failed"].values()),
        "skipped": 0,
    }
    if (
        (retry["Failed"] and not allow_failed)
        or retry["NotExecuted"]
        or counters != expected
    ):
        raise RuntimeError(
            "CI retry contains failed, skipped or inconsistent test results"
        )
    still_failed = {retry_identities[identity] for identity in retry["Failed"]}
    return tuple(name for name in names if name not in still_failed)


def report_ci_flaky_tests(
    label: str,
    flaky: Sequence[dict[str, str]],
    failure_kinds: dict[str, list[str]] | None = None,
    failure_locations: dict[str, list[str]] | None = None,
) -> None:
    if not flaky:
        return

    def why(item: dict[str, str]) -> str:
        name = item["fullyQualifiedName"]
        parts = [*(failure_kinds or {}).get(name, []), *(failure_locations or {}).get(name, [])]
        return f" ({', '.join(parts)})" if parts else ""

    for item in flaky:
        message = f"{item['project']} {item['fullyQualifiedName']}{why(item)}"
        message = ci_workflow_command_data(message)
        write_console_text(f"::warning title=Flaky test::{message}\n")
    lines = [
        f"### .NET CI {label}: flaky tests",
        "",
        "WARNING: every flaky test requires a bug record before merge. The PR commander",
        "must link each identity to docs/handoff/bugs/; a passing retry is not a fix.",
        "",
        "```text",
    ]
    lines.extend(
        ci_report_line(f"{item['project']}: {item['fullyQualifiedName']}{why(item)}")
        for item in flaky
    )
    lines.extend(["```", ""])
    report = "\n".join(lines)
    write_console_text(report + "\n")
    append_ci_step_summary(report)


CI_CLOSED_BUG_STATUSES = ("fixed", "closed", "wontfix", "duplicate")


def ci_bug_record_is_open(text: str) -> bool:
    """A bug record is closed only when its Status line starts with a closed status."""

    status = re.search(r"^Status:\s*(.+)$", text, re.MULTILINE)
    return status is None or not status[1].strip().lower().startswith(CI_CLOSED_BUG_STATUSES)


def require_ci_flaky_bug_records(flaky: Sequence[dict[str, str]]) -> None:
    """Require a case-sensitive, token-bounded full FQN in one checkout bug file."""

    if not flaky:
        return
    # Only open records count: a flake that recurs after its record was closed as
    # fixed, wontfix or duplicate must reopen that record (decision 193).
    bugs = [
        text
        for path in sorted((ROOT / "docs/handoff/bugs").glob("BUG-*.md"))
        if path.is_file()
        for text in (path.read_text(encoding="utf-8"),)
        if ci_bug_record_is_open(text)
    ]
    for item in flaky:
        fqn = item["fullyQualifiedName"]
        # Markdown backticks delimit code and are not part of the surrounding token.
        pattern = rf"(?<![A-Za-z0-9_.+]){re.escape(fqn)}(?![A-Za-z0-9_.+])"
        if not any(re.search(pattern, bug) for bug in bugs):
            raise RuntimeError(
                "flaky test has no bug record in docs/handoff/bugs/BUG-*.md "
                f"(add one or reopen a closed one): {item['project']} {fqn}"
            )


def require_ci_retry_project(project: CiDotnetProject) -> None:
    if project.name == "NvtFwCombiner.GoldenRegression.Tests":
        raise RuntimeError("GoldenRegression tests are never retried")


def ci_hang_stack_sampling(dotnet: str, environment: dict[str, str], project_name: str):
    """Sample the stacks of hung tests, only in the CI job that runs the core tests."""

    if project_name != INFRASTRUCTURE_TEST_PROJECT or os.environ.get("GITHUB_JOB") != "dotnet-test":
        return nullcontext()
    return HangStackSampler(
        dotnet,
        environment,
        start=start_owned_process,
        terminate=terminate_process_tree,
        release=unregister_active_process,
    )


def verify_ci_dotnet_test_shard(shard: str) -> None:
    """Run every project in one closed shard and retain all ordinary failures."""

    if shard in CI_UI_PARTS:
        require_no_local_partition_overrides(os.environ)
    retry_deadline = monotonic() + CI_SHARD_RETRY_BUDGET_SECONDS
    if LANE_DEADLINE.get() is not None:
        retry_deadline = min(retry_deadline, LANE_DEADLINE.get())
    projects = CI_DOTNET_SHARDS[shard]
    evidence_root = reset_ci_dotnet_evidence_directory(
        CI_DOTNET_EVIDENCE_ROOT,
        boundary=(
            Path(os.environ[TEST_SESSION_ENVIRONMENT_VARIABLE])
            if os.environ.get(TEST_SESSION_ENVIRONMENT_VARIABLE)
            else ROOT
        ),
    )
    reset_ci_dotnet_evidence_directory(CI_DOTNET_UPLOAD_ROOT)
    output = evidence_root / "shards" / shard
    output.mkdir(parents=True)
    results_root = output / "results"
    log_path = output / "shard.log"
    dotnet = resolve_dotnet()
    environment = dotnet_batch_environment()
    project_rows: list[dict[str, object]] = []
    evidence_paths: list[Path] = [log_path]
    failures: list[str] = []
    failed_projects: list[tuple[str, CiFailedProjectEvidence]] = []
    flaky_tests: list[dict[str, str]] = []
    fatal_failure: BaseException | None = None
    try:
        run(
            [dotnet, "--version"],
            environment=environment,
            log_path=log_path,
        )
        run_locked_solution_restore(
            dotnet,
            environment=environment,
            log_path=log_path,
            repository_root=ROOT,
            solution=SOLUTION,
        )
        adapter_path = resolve_coverlet_adapter_path(ROOT)
        for project in projects:
            results_directory = results_root / project.name / "attempt-1"
            results_directory.mkdir(parents=True)
            discovery_report = results_directory / "discovered-tests.txt"
            attempt_directories = [results_directory]
            recovered: tuple[str, ...] = ()
            try:
                run(
                    ci_dotnet_build_command(dotnet, project),
                    environment=environment,
                    log_path=log_path,
                )
                source_output, _ = find_project_release_output(project)
                source_hashes = regular_tree_hashes(
                    source_output,
                    boundary=ROOT,
                    description=f"{project.name} CI Release output",
                )
                test_assembly = source_output / f"{project.name}.dll"
                test_assembly_sha256 = sha256_file(test_assembly)
                test_case_filter = ci_dotnet_filter(shard)
                unfiltered = results_directory / "unfiltered-tests.txt"
                run(
                    dotnet_vstest_discovery_command(dotnet, test_assembly),
                    environment=environment,
                    log_path=unfiltered if test_case_filter is not None else discovery_report,
                )
                partition_paths: tuple[Path, ...] = ()
                approved_skips = None
                if test_case_filter is not None:
                    fully_qualified = results_directory / "unfiltered-fqn.txt"
                    run(
                        dotnet_vstest_fully_qualified_discovery_command(
                            dotnet, test_assembly, fully_qualified,
                        ),
                        environment=environment,
                        log_path=log_path,
                    )
                    run(
                        dotnet_vstest_discovery_command(
                            dotnet, test_assembly, test_case_filter=test_case_filter,
                        ),
                        environment=environment,
                        log_path=discovery_report,
                    )
                    if shard in CI_UI_PARTS:
                        complete, ui_paths = discover_ci_ui_partition(
                            dotnet, test_assembly, project, shard, results_directory, environment, log_path,
                        )
                    else:
                        complete = require_ci_bootstrap_discovery(
                            shard, discovery_report, unfiltered, fully_qualified,
                        )
                        ui_paths = ()
                    partition_paths = (unfiltered, fully_qualified, *ui_paths)
                    approved_skips = ci_partition_approved_skips(
                        project, complete, parse_vstest_discovery(discovery_report),
                    )
                else:
                    parse_vstest_discovery(discovery_report)
                attempt_log = results_directory / "attempt.log"
                attempt_log.touch()
                first_error: subprocess.CalledProcessError | None = None
                with ci_hang_stack_sampling(dotnet, environment, project.name) as stacks:
                    try:
                        run(
                            local_dotnet_vstest_command(
                                dotnet,
                                test_assembly,
                                adapter_path,
                                results_directory,
                                test_case_filter=test_case_filter,
                                ci_blame_hang=True,
                            ),
                            environment=environment,
                            log_path=attempt_log,
                        )
                    except subprocess.CalledProcessError as error:
                        first_error = error
                hang_attachments = collect_ci_hang_attachments(results_directory)
                if stacks is not None:
                    stacks.print_report(hung=bool(hang_attachments))
                if hang_attachments:
                    report_ci_failed_tests(
                        shard,
                        ci_dotnet_evidence_artifact_name(
                            shard, require_ci_run_provenance()[1]
                        ),
                        ((project.name, CiFailedProjectEvidence((), None)),),
                        hang_attachments=hang_attachments,
                    )
                    raise RuntimeError(
                        "CI hang/crash evidence prohibits retry; see attempt-1"
                    )
                require_regular_tree_hashes(
                    source_output,
                    source_hashes,
                    boundary=ROOT,
                    description=f"{project.name} CI Release output",
                )
                row, paths = collect_ci_project_evidence(
                    project,
                    results_directory,
                    evidence_root,
                    discovery_report,
                    test_assembly_sha256,
                    CI_DOTNET_PRODUCER_PLATFORM,
                    allow_failed=True,
                    approved_skips=approved_skips,
                )
                if shard in CI_UI_PARTS:
                    require_trx_case_bindings(
                        results_directory / "test-results.trx",
                        parse_vstest_fully_qualified_listing(results_directory / "discovered-fqn.txt"),
                        description=f"{project.name} CI {shard}",
                    )
                paths = (*paths, *partition_paths)
                row["attemptLog"] = ci_relative_path(attempt_log, evidence_root)
                row["retry"] = None
                paths = (*paths, attempt_log)
                if row["failed"]:
                    require_ci_retry_project(project)
                    # A complete TRX + coverage + discovery must validate before retry.
                    # VSTest returns 1 for failed tests; other exits are infrastructure failures.
                    if first_error is None or first_error.returncode != 1:
                        raise RuntimeError(
                            "CI failed-test retry requires VSTest exit code 1"
                        )
                    first_trx = results_directory / "test-results.trx"
                    test_filter, _, _ = ci_retry_selection(first_trx)
                    if retry_deadline - monotonic() < CI_RETRY_REQUIRED_SECONDS:
                        raise RuntimeError(
                            "insufficient shard time for a flaky retry: requires 5 minutes plus 2 minutes margin"
                        )
                    retry_directory = results_directory.parent / "attempt-2"
                    retry_directory.mkdir()
                    attempt_directories.append(retry_directory)
                    retry_log = retry_directory / "attempt.log"
                    retry_log.touch()
                    retry_error: subprocess.CalledProcessError | None = None
                    with ci_hang_stack_sampling(dotnet, environment, project.name) as stacks:
                        try:
                            run(
                                local_dotnet_vstest_command(
                                    dotnet,
                                    test_assembly,
                                    None,
                                    retry_directory,
                                    test_case_filter=test_filter,
                                    ci_blame_hang=True,
                                ),
                                environment=environment,
                                log_path=retry_log,
                            )
                        except subprocess.CalledProcessError as error:
                            retry_error = error
                    hang_attachments = collect_ci_hang_attachments(retry_directory)
                    if stacks is not None:
                        stacks.print_report(hung=bool(hang_attachments))
                    if hang_attachments:
                        report_ci_failed_tests(
                            shard,
                            ci_dotnet_evidence_artifact_name(
                                shard, require_ci_run_provenance()[1]
                            ),
                            ((project.name, CiFailedProjectEvidence((), None)),),
                            hang_attachments=hang_attachments,
                        )
                        raise RuntimeError("CI retry produced hang/crash evidence")
                    retry_trx = retry_directory / "test-results.trx"
                    require_regular_tree_hashes(
                        source_output,
                        source_hashes,
                        boundary=ROOT,
                        description=f"{project.name} CI Release output",
                    )
                    if retry_error is not None:
                        if retry_error.returncode == 1:
                            recovered = require_ci_retry_results(
                                first_trx,
                                retry_trx,
                                allow_failed=True,
                            )
                            if parse_trx_counters(retry_trx)["failed"]:
                                flaky_tests.extend(
                                    {
                                        "project": project.relative_path,
                                        "fullyQualifiedName": name,
                                    }
                                    for name in recovered
                                )
                        raise retry_error
                    recovered = require_ci_retry_results(first_trx, retry_trx)
                    row["retry"] = {
                        "filter": test_filter,
                        "trx": ci_relative_path(retry_trx, evidence_root),
                        "log": ci_relative_path(retry_log, evidence_root),
                    }
                    paths = (*paths, retry_trx, retry_log)
                elif first_error is not None:
                    # Passing test outcomes cannot mask a failed VSTest process.
                    raise first_error
                if sha256_file(test_assembly) != test_assembly_sha256:
                    raise RuntimeError(
                        f"{project.name} captured test assembly hash changed"
                    )
            except (
                subprocess.CalledProcessError,
                RuntimeError,
                ValueError,
                OSError,
                subprocess.TimeoutExpired,
            ) as error:
                failures.append(f"{project.name}: {error}")
                # Keep the failed project's diagnostics under the passing-evidence rules.
                attempts = []
                for directory in attempt_directories:
                    try:
                        attempt = collect_ci_failed_project_evidence(
                            project.name, directory, include_hang=True
                        )
                    except (RuntimeError, OSError) as evidence_error:
                        failures.append(
                            f"{project.name} {CI_FAILURE_EVIDENCE_REJECTED} (see shard.log)"
                        )
                        attempt = CiFailedProjectEvidence(
                            (),
                            None,
                            (CI_FAILURE_EVIDENCE_REJECTED,),
                            (f"{CI_FAILURE_EVIDENCE_REJECTED}: {evidence_error}",),
                        )
                    attempts.append(attempt)
                failed_evidence = CiFailedProjectEvidence(
                    tuple(path for attempt in attempts for path in attempt.paths),
                    tuple(
                        sorted(
                            {
                                identity
                                for attempt in attempts
                                for identity in (attempt.failed_tests or ())
                            }
                        )
                    )
                    if any(attempt.failed_tests is not None for attempt in attempts)
                    else None,
                    tuple(note for attempt in attempts for note in attempt.omissions),
                    tuple(note for attempt in attempts for note in attempt.diagnostics),
                )
                append_ci_shard_diagnostics(
                    log_path, project.name, failed_evidence.diagnostics
                )
                evidence_paths.extend(failed_evidence.paths)
                failed_projects.append((project.name, failed_evidence))
                if isinstance(error, subprocess.TimeoutExpired):
                    raise
                continue
            project_rows.append(row)
            evidence_paths.extend(paths)
            flaky_tests.extend(
                {"project": project.relative_path, "fullyQualifiedName": name}
                for name in recovered
            )
        require_logged_sdk_version(log_path, repository_sdk_version())
    except BaseException as error:
        fatal_failure = error
    if fatal_failure is None and failures:
        fatal_failure = RuntimeError("; ".join(failures))
    try:
        cleanup_dotnet_batch(dotnet, environment, log_path)
    except BaseException as error:
        fatal_failure = combine_failures(fatal_failure, error)

    failure_kinds = collect_ci_failure_kinds(evidence_paths)
    # Read before scrubbing removes the stack traces of a first run.
    failure_locations = collect_ci_failure_locations(evidence_paths)
    print_messages = ci_prints_failure_messages()
    evidence_paths = scrub_ci_test_output(evidence_paths, keep_messages=print_messages)
    file_hashes = ci_file_hashes(evidence_paths, evidence_root)
    run_id, run_attempt = require_ci_run_provenance()
    document = {
        "schemaVersion": CI_DOTNET_EVIDENCE_SCHEMA_VERSION,
        "kind": "dotnet-test-shard",
        "sourceSha": require_ci_source_sha(),
        "runId": run_id,
        "runAttempt": run_attempt,
        "sdkVersion": repository_sdk_version(),
        "success": fatal_failure is None,
        "shard": shard,
        "producerPlatform": CI_DOTNET_PRODUCER_PLATFORM,
        "projects": project_rows,
        "flakyTests": flaky_tests,
        "files": file_hashes,
    }
    write_ci_manifest(output / "manifest.json", document)
    try:
        publish_ci_dotnet_artifact(
            evidence_root,
            CI_DOTNET_UPLOAD_ROOT,
            f"shards/{shard}/manifest.json",
            file_hashes,
        )
    except BaseException as error:
        fatal_failure = combine_failures(
            fatal_failure,
            error,
            secondary_label="evidence staging",
        )
    report_ci_failed_tests(
        shard,
        ci_dotnet_evidence_artifact_name(shard, run_attempt),
        failed_projects,
        failure_kinds,
        failure_locations=failure_locations,
    )
    report_ci_flaky_tests(f"shard {shard}", flaky_tests, failure_kinds, failure_locations)
    if print_messages:
        report_ci_test_failure_details(
            f"shard {shard}",
            [
                (project.relative_path, attempt, trx)
                for project in projects
                for attempt in ("attempt-1", "attempt-2")
                if (trx := results_root / project.name / attempt / "test-results.trx")
                in evidence_paths
            ],
        )
    if fatal_failure is not None:
        raise fatal_failure


def load_ci_manifest(path: Path) -> dict[str, object]:
    try:
        document = json.loads(
            path.read_text(encoding="utf-8"),
            object_pairs_hook=reject_duplicate_json_keys,
        )
    except (OSError, UnicodeError, json.JSONDecodeError) as error:
        raise RuntimeError(f"invalid .NET CI evidence manifest: {path}") from error
    if not isinstance(document, dict):
        raise RuntimeError(f".NET CI evidence manifest must be an object: {path}")
    return document


def resolve_ci_evidence_file(evidence_root: Path, relative_path: object) -> Path:
    if not isinstance(relative_path, str) or "\\" in relative_path:
        raise RuntimeError(".NET CI evidence paths must be canonical relative paths")
    pure = PurePosixPath(relative_path)
    if (
        pure.is_absolute()
        or not pure.parts
        or pure.as_posix() != relative_path
        or any(part in {"", ".", ".."} for part in pure.parts)
    ):
        raise RuntimeError(f"unsafe .NET CI evidence path: {relative_path}")
    return require_ci_regular_file(
        evidence_root.joinpath(*pure.parts),
        evidence_root,
    )


def require_ci_dotnet_artifact_roots(
    download_root: Path, run_attempt: int
) -> dict[str, tuple[Path, int]]:
    """Select each producer's newest attempt artifact from every downloaded attempt.

    A producer that "Re-run failed jobs" did not re-run keeps the artifact of its
    earlier attempt; every re-run uploads a newer attempt that supersedes it.
    """

    owners = {
        ci_dotnet_evidence_artifact_base(owner): owner
        for owner in ("build", *CI_DOTNET_SHARDS)
    }
    root = download_root.absolute()
    if not root.is_dir() or is_reparse_point(root):
        raise RuntimeError(f"missing or invalid .NET CI evidence root: {download_root}")
    selected: dict[str, tuple[Path, int]] = {}
    for entry in sorted(root.iterdir()):
        base, separator, attempt_text = entry.name.rpartition(
            CI_DOTNET_ARTIFACT_ATTEMPT_SEPARATOR
        )
        owner = owners.get(base) if separator else None
        if owner is None or CI_RUN_NUMBER_PATTERN.fullmatch(attempt_text) is None:
            raise RuntimeError(f"unknown .NET CI evidence artifact: {entry.name}")
        attempt = int(attempt_text)
        if attempt > run_attempt:
            raise RuntimeError(
                f".NET CI evidence artifact is newer than run attempt {run_attempt}: "
                f"{entry.name}"
            )
        if is_reparse_point(entry) or not entry.is_dir():
            raise RuntimeError(f"invalid .NET CI producer artifact root: {entry.name}")
        if owner not in selected or attempt > selected[owner][1]:
            selected[owner] = (entry, attempt)
    missing = sorted(base for base, owner in owners.items() if owner not in selected)
    if missing:
        raise RuntimeError(
            f"missing .NET CI evidence producer artifacts: {', '.join(missing)}"
        )
    return selected


def require_manifest_keys(
    document: dict[str, object],
    expected: set[str],
    label: str,
) -> None:
    if set(document) != expected:
        raise RuntimeError(f"{label} manifest fields changed")


def validate_manifest_files(
    document: dict[str, object],
    evidence_root: Path,
    expected_paths: set[str],
) -> set[str]:
    files = document.get("files")
    if not isinstance(files, dict) or set(files) != expected_paths:
        raise RuntimeError(".NET CI evidence file inventory changed")
    for relative_path, expected_hash in files.items():
        if (
            not isinstance(expected_hash, str)
            or re.fullmatch(r"[0-9a-f]{64}", expected_hash) is None
        ):
            raise RuntimeError(f"invalid .NET CI evidence hash: {relative_path}")
        path = resolve_ci_evidence_file(evidence_root, relative_path)
        if sha256_file(path) != expected_hash:
            raise RuntimeError(f".NET CI evidence hash mismatch: {relative_path}")
    return set(files)


def require_ci_project_evidence_paths(
    row: dict[str, object],
    shard: str,
    project: CiDotnetProject,
    artifact_root: Path,
    seen_paths: set[str],
) -> tuple[Path, Path, Path, Path]:
    raw_discovery = row["discovery"]
    raw_trx = row["trx"]
    raw_json = row["coverageJson"]
    raw_cobertura = row["coverageCobertura"]
    if (
        not isinstance(raw_discovery, str)
        or not isinstance(raw_trx, str)
        or not isinstance(raw_json, str)
        or not isinstance(raw_cobertura, str)
    ):
        raise RuntimeError(f"{project.name} .NET CI evidence paths are invalid")
    discovery_path = PurePosixPath(raw_discovery)
    trx_path = PurePosixPath(raw_trx)
    json_path = PurePosixPath(raw_json)
    cobertura_path = PurePosixPath(raw_cobertura)
    project_root = PurePosixPath("shards", shard, "results", project.name, "attempt-1")
    if discovery_path != project_root / "discovered-tests.txt":
        raise RuntimeError(f"{project.name} discovery path changed")
    if trx_path != project_root / "test-results.trx":
        raise RuntimeError(f"{project.name} TRX path changed")
    if any(
        (
            json_path.name != "coverage.json",
            cobertura_path.name != "coverage.cobertura.xml",
            json_path.parent != cobertura_path.parent,
            not json_path.parent.is_relative_to(project_root),
        )
    ):
        raise RuntimeError(f"{project.name} coverage report pairing changed")
    row_paths = {raw_discovery, raw_trx, raw_json, raw_cobertura}
    if len(row_paths) != 4 or seen_paths.intersection(row_paths):
        raise RuntimeError(f"{project.name} reuses .NET CI evidence")
    seen_paths.update(row_paths)
    return (
        resolve_ci_evidence_file(artifact_root, raw_discovery),
        resolve_ci_evidence_file(artifact_root, raw_trx),
        resolve_ci_evidence_file(artifact_root, raw_json),
        resolve_ci_evidence_file(artifact_root, raw_cobertura),
    )


class CiDotnetPartitions:
    """Collect discovery across shards before checking the complete partition."""

    def __init__(self) -> None:
        self.complete: dict[str, Counter[str]] = {}
        self.selected: dict[str, Counter[str]] = {}
        self.ui_unfiltered: VstestDiscoveryListing | None = None
        self.ui_listings: dict[int, VstestDiscoveryListing] = {}
        self.ui_trx: dict[int, Path] = {}

    def record(
        self, shard: str, project: CiDotnetProject, artifact_root: Path,
        discovery: Path, trx: Path, expected_paths: set[str],
    ) -> Counter[str] | None:
        if ci_dotnet_filter(shard) is None:
            return None
        partition_root = PurePosixPath("shards", shard, "results", project.name, "attempt-1")
        partition_paths = tuple(
            (partition_root / name).as_posix()
            for name in ("unfiltered-tests.txt", "unfiltered-fqn.txt")
        )
        unfiltered, names = (
            resolve_ci_evidence_file(artifact_root, path) for path in partition_paths
        )
        if shard in CI_UI_PARTS:
            complete = parse_vstest_discovery(unfiltered)
            self.ui_unfiltered = VstestDiscoveryListing(unfiltered, names)
            filtered_fqn = (partition_root / "discovered-fqn.txt").as_posix()
            part = CI_UI_PARTS[shard]
            self.ui_listings[part.index] = VstestDiscoveryListing(
                discovery, resolve_ci_evidence_file(artifact_root, filtered_fqn),
            )
            self.ui_trx[part.index] = trx
            require_partition_binding(
                set(complete), parse_vstest_fully_qualified_listing(names),
                description=f"{project.name} CI complete discovery",
            )
            expected_paths.add(filtered_fqn)
        else:
            complete = require_ci_bootstrap_discovery(shard, discovery, unfiltered, names)
        previous = self.complete.setdefault(project.name, complete)
        if complete != previous:
            raise RuntimeError(f"{project.name} CI shards disagree on the complete discovery")
        selected = parse_vstest_discovery(discovery)
        self.selected.setdefault(project.name, Counter()).update(selected)
        approved_skips = ci_partition_approved_skips(project, complete, selected)
        expected_paths.update(partition_paths)
        return approved_skips

    def require_complete(self) -> None:
        for name, complete in self.complete.items():
            if self.selected[name] != complete:
                raise RuntimeError(f"{name} CI shards do not cover every discovered test exactly once")
        if self.ui_unfiltered is not None:
            project = CI_DOTNET_SHARDS[next(iter(CI_UI_PARTS))][0]
            inventory = require_exact_partition(
                DOTNET_TEST_PARTITIONS[project.name], self.ui_unfiltered, self.ui_listings, project=project,
            )
            for number, trx in self.ui_trx.items():
                require_trx_case_bindings(
                    trx, inventory.part_fully_qualified[number - 1],
                    description=f"{project.name} CI part {number}",
                )


@dataclass(frozen=True)
class CiValidatedProject:
    shard: str
    project: CiDotnetProject
    json_report: Path
    cobertura_report: Path
    counters: dict[str, int]


def require_ci_project_evidence(
    shard: str, project: CiDotnetProject, row: object, artifact_root: Path,
    seen_row_paths: set[str], expected_paths: set[str], partitions: CiDotnetPartitions,
    shard_flaky: list[dict[str, str]],
) -> CiValidatedProject:
    if not isinstance(row, dict):
        raise RuntimeError(f"{shard} .NET CI project row is invalid")
    require_manifest_keys(row, {
        "relativePath", "total", "passed", "failed", "skipped", "testAssemblySha256",
        "discovery", "trx", "coverageJson", "coverageCobertura", "attemptLog", "retry",
    }, project.name)
    if row.get("relativePath") != project.relative_path:
        raise RuntimeError(f"{project.name} .NET CI project identity changed")
    assembly_hash = row.get("testAssemblySha256")
    if not isinstance(assembly_hash, str) or re.fullmatch(r"[0-9a-f]{64}", assembly_hash) is None:
        raise RuntimeError(f"{project.name} captured test assembly hash changed")
    discovery, trx, json_report, cobertura_report = require_ci_project_evidence_paths(
        row, shard, project, artifact_root, seen_row_paths,
    )
    attempt_log = f"shards/{shard}/results/{project.name}/attempt-1/attempt.log"
    if row["attemptLog"] != attempt_log:
        raise RuntimeError(f"{project.name} attempt log path changed")
    resolve_ci_evidence_file(artifact_root, attempt_log)
    expected_paths.add(attempt_log)
    report = read_trx(trx)
    counters = parse_trx_counters(report)
    if {name: row[name] for name in ("total", "passed", "failed", "skipped")} != counters:
        raise RuntimeError(f"{project.name} manifest/TRX counters changed")
    approved_skips = partitions.record(shard, project, artifact_root, discovery, trx, expected_paths)
    require_discovered_test_results(
        project, discovery, report, counters, CI_DOTNET_PRODUCER_PLATFORM,
        allow_failed=True, approved_skips=approved_skips,
    )
    retry = row["retry"]
    if counters["failed"]:
        require_ci_retry_project(project)
        if not isinstance(retry, dict):
            raise RuntimeError(f"{project.name} failed tests have no retry evidence")
        require_manifest_keys(retry, {"filter", "trx", "log"}, project.name)
        test_filter, names, selected = ci_retry_selection(report)
        retry_root = f"shards/{shard}/results/{project.name}/attempt-2"
        if retry != {
            "filter": test_filter,
            "trx": f"{retry_root}/test-results.trx",
            "log": f"{retry_root}/attempt.log",
        }:
            raise RuntimeError(f"{project.name} retry filter or evidence paths changed")
        retry_trx = resolve_ci_evidence_file(artifact_root, retry["trx"])
        resolve_ci_evidence_file(artifact_root, retry["log"])
        recovered = require_ci_retry_cases(names, selected, retry_trx)
        expected_paths.update((retry["trx"], retry["log"]))
        shard_flaky.extend(
            {"project": project.relative_path, "fullyQualifiedName": name} for name in recovered
        )
        counters = {**counters, "passed": counters["passed"] + counters["failed"], "failed": 0}
    elif retry is not None:
        raise RuntimeError(f"{project.name} retried without failed tests")
    return CiValidatedProject(shard, project, json_report, cobertura_report, counters)


def finalize_ci_dotnet_evidence(download_root: Path) -> None:
    """Validate the complete build/test evidence set and publish canonical coverage."""

    scope_file = os.environ.get("NFC_CI_SCOPE_FILE")
    if scope_file:
        if os.environ.get("NFC_CI_SCOPE_RESULT") != "success":
            raise RuntimeError("CI scope job did not succeed")
        scope = validated_scope(Path(scope_file), ROOT, os.environ)
        if scope["dotnet"] is False:
            # Skipped producers are admitted only by a recomputed PR decision.
            # A cancellation/failure (or an unexpected producer run) still fails.
            if any(
                os.environ.get(key) != "skipped"
                for key in (
                    "NFC_CI_DOTNET_BUILD_RESULT",
                    "NFC_CI_DOTNET_TEST_RESULT",
                )
            ):
                raise RuntimeError("CI scope did not authorize the .NET producer results")
            message = (
                "This PR does not require .NET evidence under CI scope: "
                f"head {scope['headSha']}, diff digest {scope['diffDigest']}. "
                "No build, test or coverage pass is claimed."
            )
            print(message)
            append_ci_step_summary(message + "\n")
            return

    job_results = {
        "build": os.environ.get("NFC_CI_DOTNET_BUILD_RESULT"),
        "test": os.environ.get("NFC_CI_DOTNET_TEST_RESULT"),
    }
    producer_failure = next(
        (RuntimeError(f".NET CI {owner} producer failed: {result}")
         for owner, result in job_results.items() if result not in {None, "success"}),
        None,
    )
    try:
        download_outcome = os.environ.get("NFC_CI_DOTNET_DOWNLOAD_OUTCOME")
        if download_outcome != "success":
            # A partial download could hide a producer's newest attempt artifact.
            raise RuntimeError(
                f".NET CI evidence download did not succeed: {download_outcome}"
            )
        run_id, run_attempt = require_ci_run_provenance()
        selected_artifacts = require_ci_dotnet_artifact_roots(download_root, run_attempt)
        artifact_roots = {
            owner: artifact_root for owner, (artifact_root, _) in selected_artifacts.items()
        }
        artifact_attempts = {
            owner: attempt for owner, (_, attempt) in selected_artifacts.items()
        }
        manifests = {
            "build": resolve_ci_evidence_file(
                artifact_roots["build"],
                "build/manifest.json",
            ),
            **{
                shard: resolve_ci_evidence_file(
                    artifact_roots[shard],
                    f"shards/{shard}/manifest.json",
                )
                for shard in CI_DOTNET_SHARDS
            },
        }

        # Failed producers can omit project rows, but retain canonical attempt
        # TRX in the downloaded artifact. Diagnostics never validate that evidence.
        failure_reports: list[tuple[str, str, Path]] = []
        for shard, projects in CI_DOTNET_SHARDS.items():
            for project in projects:
                for attempt in ("attempt-1", "attempt-2"):
                    relative = (
                        f"shards/{shard}/results/{project.name}/{attempt}/test-results.trx"
                    )
                    try:
                        trx = resolve_ci_evidence_file(artifact_roots[shard], relative)
                    except (RuntimeError, OSError, ValueError):
                        continue
                    failure_reports.append((project.relative_path, attempt, trx))
        if ci_prints_failure_messages():
            report_ci_test_failure_details(
                "aggregate (producer evidence; unverified)", failure_reports
            )

        if producer_failure is not None:
            # Diagnostics only: never treat producer declarations as a validated
            # aggregate verdict. Even another failed project must not hide flakes.
            for shard in CI_DOTNET_SHARDS:
                declaration = load_ci_manifest(manifests[shard])
                require_ci_evidence_provenance(
                    declaration, shard, run_id, artifact_attempts[shard]
                )
                flaky = declaration.get("flakyTests")
                if isinstance(flaky, list) and all(
                    isinstance(item, dict)
                    and set(item) == {"project", "fullyQualifiedName"}
                    and all(isinstance(value, str) for value in item.values())
                    for item in flaky
                ):
                    report_ci_flaky_tests(
                        f"aggregate FAILED ({shard} producer declarations; unverified)",
                        flaky,
                    )
    except (RuntimeError, OSError, ValueError) as diagnostic_error:
        if producer_failure is not None:
            raise producer_failure from diagnostic_error
        raise
    if producer_failure is not None:
        raise producer_failure

    source_sha = require_ci_source_sha()
    sdk_version = repository_sdk_version()
    build = load_ci_manifest(manifests["build"])
    require_manifest_keys(
        build,
        {
            "schemaVersion",
            "kind",
            "sourceSha",
            "runId",
            "runAttempt",
            "sdkVersion",
            "success",
            "files",
        },
        "build",
    )
    require_ci_evidence_provenance(build, "build", run_id, artifact_attempts["build"])
    require_current_ci_producer_evidence(
        build, "build", job_results["build"], artifact_attempts["build"]
    )
    if build != {
        **build,
        "schemaVersion": CI_DOTNET_EVIDENCE_SCHEMA_VERSION,
        "kind": "dotnet-build",
        "sourceSha": source_sha,
        "sdkVersion": sdk_version,
        "success": True,
    }:
        raise RuntimeError("build .NET CI evidence identity or result changed")
    declared_files = validate_manifest_files(
        build,
        artifact_roots["build"],
        {"build/build.log"},
    )
    build_files = {"build/manifest.json", *declared_files}
    actual_build_files = {
        ci_relative_path(path, artifact_roots["build"])
        for path in enumerate_ci_regular_files(artifact_roots["build"])
    }
    if actual_build_files != build_files:
        raise RuntimeError("build .NET CI artifact contains missing or extra files")
    validated: list[CiValidatedProject] = []
    all_flaky: list[dict[str, str]] = []
    partitions = CiDotnetPartitions()

    for shard, projects in CI_DOTNET_SHARDS.items():
        artifact_root = artifact_roots[shard]
        manifest = load_ci_manifest(manifests[shard])
        require_manifest_keys(
            manifest,
            {
                "schemaVersion",
                "kind",
                "sourceSha",
                "runId",
                "runAttempt",
                "sdkVersion",
                "success",
                "shard",
                "producerPlatform",
                "projects",
                "flakyTests",
                "files",
            },
            shard,
        )
        require_ci_evidence_provenance(
            manifest, shard, run_id, artifact_attempts[shard]
        )
        require_current_ci_producer_evidence(
            manifest, shard, job_results["test"], artifact_attempts[shard]
        )
        if any(
            (
                manifest.get("schemaVersion") != CI_DOTNET_EVIDENCE_SCHEMA_VERSION,
                manifest.get("kind") != "dotnet-test-shard",
                manifest.get("sourceSha") != source_sha,
                manifest.get("sdkVersion") != sdk_version,
                manifest.get("success") is not True,
                manifest.get("shard") != shard,
                manifest.get("producerPlatform") != CI_DOTNET_PRODUCER_PLATFORM,
            )
        ):
            raise RuntimeError(f"{shard} .NET CI evidence identity or result changed")
        rows = manifest.get("projects")
        if not isinstance(rows, list) or len(rows) != len(projects):
            raise RuntimeError(f"{shard} .NET CI project inventory changed")
        expected_paths = {f"shards/{shard}/shard.log"}
        seen_row_paths: set[str] = set()
        shard_flaky: list[dict[str, str]] = []
        for project, row in zip(projects, rows, strict=True):
            validated.append(require_ci_project_evidence(
                shard, project, row, artifact_root, seen_row_paths, expected_paths, partitions, shard_flaky,
            ))
        expected_paths.update(seen_row_paths)
        shard_files = validate_manifest_files(
            manifest,
            artifact_root,
            expected_paths,
        )
        if declared_files.intersection(shard_files):
            raise RuntimeError("duplicate .NET CI evidence ownership")
        declared_files.update(shard_files)
        expected_artifact_files = {
            f"shards/{shard}/manifest.json",
            *shard_files,
        }
        actual_artifact_files = {
            ci_relative_path(path, artifact_root)
            for path in enumerate_ci_regular_files(artifact_root)
        }
        if actual_artifact_files != expected_artifact_files:
            raise RuntimeError(
                f"{shard} .NET CI artifact contains missing or extra files"
            )
        if manifest["flakyTests"] != shard_flaky:
            raise RuntimeError(f"{shard} flaky list disagrees with attempt evidence")
        all_flaky.extend(shard_flaky)

    partitions.require_complete()
    if any(result != "success" for result in job_results.values()):
        raise RuntimeError(f".NET CI producer jobs did not all succeed: {job_results}")

    report_ci_flaky_tests("aggregate", all_flaky)
    require_ci_flaky_bug_records(all_flaky)

    coverage_root = reset_coverage_directory("dotnet")
    totals: Counter[str] = Counter()
    for evidence in validated:
        destination = coverage_root / evidence.project.name / evidence.shard
        destination.mkdir(parents=True)
        shutil.copyfile(evidence.json_report, destination / "coverage.json")
        shutil.copyfile(evidence.cobertura_report, destination / "coverage.cobertura.xml")
        totals.update(evidence.counters)
    verify_coverage("dotnet", coverage_root)
    projects = flatten_ci_dotnet_projects()
    golden_counters = next(
        evidence.counters for evidence in validated
        if evidence.project.name == "NvtFwCombiner.GoldenRegression.Tests"
    )
    print(
        ".NET CI evidence: "
        f"{len(projects)} projects, "
        f"{totals['passed']} active tests, "
        f"{totals['skipped']} excluded skips, "
        f"{totals['total']} discovered, "
        f"GoldenRegression {golden_counters['passed']}/{golden_counters['total']}."
    )


def verify_windows_process_orchestration(log_path: Path | None = None) -> None:
    """Exercise the Windows-only Job Object integration when Python is skipped."""

    run(
        [
            sys.executable,
            "-m",
            "unittest",
            WINDOWS_PROCESS_ORCHESTRATION_TEST,
        ],
        log_path=log_path,
    )


def verify_windows_process_orchestration_and_dotnet(
    log_path: Path | None = None,
) -> None:
    """Retain one Windows platform-test owner before the normal .NET lane."""

    verify_windows_process_orchestration(log_path)
    verify_dotnet(log_path)


def parse_lane_timeout(value: str) -> int:
    """Parse the bounded wall-clock budget for one top-level lane."""

    try:
        timeout = int(value)
    except ValueError as error:
        raise argparse.ArgumentTypeError(
            "lane timeout must be an integer number of seconds"
        ) from error
    if not MINIMUM_LANE_TIMEOUT_SECONDS <= timeout <= MAXIMUM_LANE_TIMEOUT_SECONDS:
        raise argparse.ArgumentTypeError(
            "lane timeout must be between "
            f"{MINIMUM_LANE_TIMEOUT_SECONDS} and {MAXIMUM_LANE_TIMEOUT_SECONDS} seconds"
        )
    return timeout


def parse_args(arguments: Sequence[str] | None = None) -> argparse.Namespace:
    raw_arguments = tuple(sys.argv[1:] if arguments is None else arguments)
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument(
        "--all",
        action="store_true",
        help="Run the complete local verification suite. Cannot be combined with skip flags.",
    )
    parser.add_argument(
        "--structure-only",
        action="store_true",
        help="Validate repository structure, contracts, governance, and reference provenance only.",
    )
    parser.add_argument("--skip-python", action="store_true")
    parser.add_argument("--skip-dotnet", action="store_true")
    parser.add_argument("--skip-structure", action="store_true")
    parser.add_argument(
        "--release-golden", action="store_true",
        help="Fresh complete Golden-owner projects on Windows; not a full verifier pass.",
    )
    parser.add_argument(
        "--require-private-golden", action="store_true",
        help="Require NFC_TESTDATA_ROOT for private Golden cases with --release-golden.",
    )
    parser.add_argument(
        "--pre-push", action="store_true",
        help=(
            "Build, then run the Bootstrap inventory and exact-count tests; "
            "not a full verifier pass."
        ),
    )
    parser.add_argument(
        "--bootstrap-shards", action="store_true",
        help="With --pre-push, also run every CI Bootstrap shard, --jobs at a time.",
    )
    parser.add_argument(
        "--internal-lane",
        choices=(
            "structure",
            "structure-postchecks",
            *(name for name, _pattern in REPOSITORY_SCRIPT_TEST_SHARDS),
            "python",
            "dotnet",
            "dotnet-coverage",
            "dotnet-windows",
        ),
        help=argparse.SUPPRESS,
    )
    parser.add_argument(
        "--ci-python-shard",
        choices=(*(name for name, _pattern in REPOSITORY_SCRIPT_TEST_SHARDS), "python"),
        help=argparse.SUPPRESS,
    )
    parser.add_argument(
        "--ci-dotnet-build",
        action="store_true",
        help=argparse.SUPPRESS,
    )
    parser.add_argument(
        "--ci-dotnet-test-shard",
        choices=tuple(CI_DOTNET_SHARDS),
        help=argparse.SUPPRESS,
    )
    parser.add_argument(
        "--ci-dotnet-finalize",
        type=Path,
        help=argparse.SUPPRESS,
    )
    parser.add_argument(
        "--jobs",
        type=int,
        choices=range(1, MAXIMUM_VERIFY_JOBS + 1),
        default=DEFAULT_VERIFY_JOBS,
        help=(
            "Maximum concurrent top-level verification lanes "
            f"(1-{MAXIMUM_VERIFY_JOBS}; default: {DEFAULT_VERIFY_JOBS})."
        ),
    )
    parser.add_argument(
        "--lane-timeout-seconds",
        type=parse_lane_timeout,
        default=DEFAULT_LANE_TIMEOUT_SECONDS,
        help=(
            "Wall-clock deadline for each top-level lane "
            f"({MINIMUM_LANE_TIMEOUT_SECONDS}-{MAXIMUM_LANE_TIMEOUT_SECONDS} seconds; "
            f"default: {DEFAULT_LANE_TIMEOUT_SECONDS})."
        ),
    )
    args = parser.parse_args(raw_arguments)
    args.jobs_was_supplied = any(
        argument == "--jobs" or argument.startswith("--jobs=")
        for argument in raw_arguments
    )
    args.lane_timeout_was_supplied = any(
        argument == "--lane-timeout-seconds"
        or argument.startswith("--lane-timeout-seconds=")
        for argument in raw_arguments
    )
    return args


def repository_script_test_shards() -> tuple[tuple[str, str], ...]:
    """Fail closed unless every repository-script test belongs to one shard."""

    test_paths = tuple(sorted(REPOSITORY_SCRIPT_TESTS.rglob("test_*.py")))
    invalid = []
    for path in test_paths:
        relative_path = path.relative_to(REPOSITORY_SCRIPT_TESTS).as_posix()
        if path.parent != REPOSITORY_SCRIPT_TESTS:
            invalid.append(f"{relative_path}=unsupported nesting")
            continue
        if VALID_MODULE_NAME.match(path.name) is None:
            invalid.append(f"{relative_path}=invalid module filename")
            continue
        matches = tuple(
            name
            for name, pattern in REPOSITORY_SCRIPT_TEST_SHARDS
            if fnmatch(path.name, pattern)
        )
        if len(matches) != 1:
            invalid.append(f"{relative_path}={','.join(matches) or '<none>'}")
    if not test_paths or invalid:
        details = "; ".join(invalid) if invalid else "no test_*.py files found"
        raise RuntimeError(
            "repository-script test shards must assign each test_*.py filename "
            f"exactly once: {details}"
        )
    return REPOSITORY_SCRIPT_TEST_SHARDS


def repository_script_test_action(pattern: str) -> LaneAction:
    """Project one discovered repository-script shard onto its existing owner."""

    def run_lane(log_path: Path | None) -> None:
        verify_repository_scripts(log_path, pattern)

    return run_lane


def local_repository_script_lanes() -> tuple[VerificationLane, ...]:
    """Split validated local shards into complete modules without extending their budget."""

    return tuple(
        VerificationLane(
            path.stem,
            repository_script_test_action(path.name),
            deadline_group=name,
        )
        for name, pattern in repository_script_test_shards()
        for path in sorted(REPOSITORY_SCRIPT_TESTS.glob(pattern))
    )


def ci_python_lane(name: str) -> VerificationLane:
    """Select one existing Python owner after validating the complete partition."""

    shards = dict(repository_script_test_shards())
    timeout_seconds = None
    if name == "python":
        action = verify_python
    elif name in shards:
        action = repository_script_test_action(shards[name])
        timeout_seconds = CI_REPOSITORY_SCRIPT_LANE_TIMEOUT_SECONDS
    else:
        raise ValueError(f"unknown CI Python shard: {name}")
    return VerificationLane(name, action, isolate_action=True, timeout_seconds=timeout_seconds)


def selected_lanes(args: argparse.Namespace) -> tuple[VerificationLane, ...]:
    """Resolve each enabled verification owner exactly once in stable order."""

    lanes: list[VerificationLane] = []
    if not args.skip_structure:
        lanes.append(
            VerificationLane("structure", verify_structure, isolate_action=True)
        )
    if not args.structure_only:
        if not args.skip_python:
            for name, pattern in repository_script_test_shards():
                lanes.append(
                    VerificationLane(
                        name,
                        repository_script_test_action(pattern),
                        isolate_action=True,
                    )
                )
            lanes.append(VerificationLane("python", verify_python, isolate_action=True))
        if not args.skip_dotnet:
            internal_name = (
                "dotnet-windows"
                if sys.platform == "win32" and args.skip_python
                else None
            )
            lanes.append(
                VerificationLane(
                    "dotnet",
                    verify_dotnet,
                    isolate_action=True,
                    internal_name=internal_name,
                )
            )
    return tuple(lanes)


def run_internal_lane(name: str) -> None:
    """Run one public lane directly inside the parent-owned lane process tree."""

    actions: dict[str, LaneAction] = {
        "structure": verify_structure,
        "structure-postchecks": verify_structure_postchecks,
        "python": verify_python,
        "dotnet": verify_dotnet,
        "dotnet-coverage": verify_local_dotnet_coverage,
        "dotnet-windows": verify_windows_process_orchestration_and_dotnet,
    }
    actions.update(
        {
            shard_name: repository_script_test_action(pattern)
            for shard_name, pattern in repository_script_test_shards()
        }
    )
    actions[name](None)


def run_isolated_lane(name: str, log_path: Path) -> None:
    """Give a whole lane one terminable process boundary and wall-clock deadline."""

    environment = os.environ.copy()
    environment[INTERNAL_LANE_ENVIRONMENT_VARIABLE] = "1"
    run(
        [sys.executable, str(Path(__file__).resolve()), "--internal-lane", name],
        environment=environment,
        log_path=log_path,
        graceful_termination_seconds=UNIX_LANE_GRACEFUL_TERMINATION_SECONDS,
    )


def run_lanes(
    lanes: Sequence[VerificationLane],
    *,
    jobs: int,
    log_directory: Path,
    lane_timeout_seconds: float = DEFAULT_LANE_TIMEOUT_SECONDS,
    preserve_cancellation_request: bool = False,
) -> tuple[LaneResult, ...]:
    """Run independent lanes once, preserving declared result order and isolated logs."""

    if not 1 <= jobs <= MAXIMUM_VERIFY_JOBS:
        raise ValueError(
            f"verification jobs must be between 1 and {MAXIMUM_VERIFY_JOBS}"
        )
    if lane_timeout_seconds <= 0 or any(
        lane.timeout_seconds is not None and lane.timeout_seconds <= 0 for lane in lanes
    ):
        raise ValueError("verification lane timeout must be positive")
    names = tuple(lane.name for lane in lanes)
    if len(names) != len(set(names)):
        raise ValueError("verification lane names must be unique")
    log_directory.mkdir(parents=True, exist_ok=True)
    group_deadlines: dict[str, float] = {}
    group_deadlines_lock = threading.Lock()
    notified: set[str] = set()
    notification_lock = threading.Lock()
    admission = LaneAdmission()

    def notify_terminal(lane: VerificationLane, failure: BaseException | None) -> BaseException | None:
        with notification_lock:
            if lane.name in notified:
                return failure
            notified.add(lane.name)
        if lane.on_terminal is not None:
            try:
                lane.on_terminal(failure)
            except BaseException as error:
                return combine_failures(failure, error, secondary_label="terminal notification")
        return failure

    def notify_aborted(failure: BaseException) -> BaseException:
        for lane in lanes:
            failure = notify_terminal(lane, failure) or failure
        return failure

    def run_lane(lane: VerificationLane) -> LaneResult:
        log_path = log_directory / f"{lane.name}.log"
        if not admission.admit(lane.name):
            refusal = "not started: lane admission closed after a setup failure"
            notify_terminal(lane, RuntimeError(refusal))
            return LaneResult(lane.name, False, 0.0, log_path, refusal)
        started = monotonic()
        deadline = started + (
            lane_timeout_seconds if lane.timeout_seconds is None else lane.timeout_seconds
        )
        if lane.deadline_group is not None:
            with group_deadlines_lock:
                deadline = group_deadlines.setdefault(lane.deadline_group, deadline)
        deadline_token = LANE_DEADLINE.set(deadline)
        failure: BaseException | None = None
        try:
            remaining_timeout()
            if lane.isolate_action:
                run_isolated_lane(lane.internal_name or lane.name, log_path)
            else:
                lane.action(log_path)
            remaining_timeout()
        except BaseException as error:
            if isinstance(error, VerificationLaneSetupFailure):
                admission.close()  # Before the failure is published through the future.
            failure = error
        finally:
            LANE_DEADLINE.reset(deadline_token)
        failure = notify_terminal(lane, failure)
        if isinstance(failure, VerificationLaneSetupFailure):
            raise failure
        if isinstance(failure, Exception):
            return LaneResult(
                lane.name,
                False,
                monotonic() - started,
                log_path,
                f"{type(failure).__name__}: {failure}",
            )
        if failure is not None:
            raise failure
        return LaneResult(lane.name, True, monotonic() - started, log_path)

    if jobs == 1 or len(lanes) < 2:
        PROCESS_CANCELLATION_REQUESTED.clear()
        try:
            return tuple(run_lane(lane) for lane in lanes)
        except BaseException as error:
            failure = notify_aborted(error)
            if isinstance(error, KeyboardInterrupt):
                try:
                    cancel_active_processes_after_handoffs()
                except BaseException as cleanup_error:
                    failure = combine_failures(failure, cleanup_error)
            raise failure
        finally:
            if not preserve_cancellation_request:
                PROCESS_CANCELLATION_REQUESTED.clear()

    PROCESS_CANCELLATION_REQUESTED.clear()
    results: dict[str, LaneResult] = {}
    executor: ThreadPoolExecutor | None = None
    futures = {}
    try:
        executor = ThreadPoolExecutor(max_workers=min(jobs, len(lanes)))
        for lane in lanes:
            futures[executor.submit(run_lane, lane)] = lane.name
        for future in as_completed(futures):
            result = future.result()
            results[result.name] = result
    except BaseException as error:
        failure = notify_aborted(error)
        if isinstance(error, KeyboardInterrupt):
            try:
                cancel_active_processes_after_handoffs()
            except BaseException as cleanup_error:
                failure = combine_failures(failure, cleanup_error)
        for future in futures:
            future.cancel()
        if executor is not None:
            executor.shutdown(wait=True, cancel_futures=True)
        raise failure
    else:
        executor.shutdown(wait=True)
        return tuple(results[lane.name] for lane in lanes)
    finally:
        if not preserve_cancellation_request:
            PROCESS_CANCELLATION_REQUESTED.clear()


def report_lane_results(results: Sequence[LaneResult]) -> None:
    """Emit isolated lane logs and a stable aggregate verdict in declaration order."""

    for result in results:
        print(f"\n=== {result.name} lane ({result.duration_seconds:.1f}s) ===")
        if result.log_path.is_file():
            stream_log_tail(
                result.log_path,
                start_offset=0,
                echo=True,
            )
        if not result.succeeded:
            print(f"[lane failed] {result.error}")
    summary = ", ".join(
        f"{result.name}={'PASS' if result.succeeded else 'FAIL'} ({result.duration_seconds:.1f}s)"
        for result in results
    )
    print(f"\nVerification lane summary: {summary}")


def run_selected_lanes(
    lanes: Sequence[VerificationLane], *, jobs: int, lane_timeout_seconds: int
) -> None:
    """Use temporary isolated logs and fail only after every selected lane reports."""

    if not lanes:
        raise RuntimeError("verification plan selected no lanes")
    with tempfile.TemporaryDirectory(prefix="nfc-verify-") as temporary:
        print(
            "Verification policy: "
            f"jobs={jobs}, lane-timeout={lane_timeout_seconds}s, "
            + "".join(
                f"{lane.name}-lane-timeout={lane.timeout_seconds:g}s, "
                for lane in lanes
                if lane.timeout_seconds is not None
            )
            + f"cleanup-ceiling={CLEANUP_TIMEOUT_SECONDS}s"
        )
        results = run_lanes(
            lanes,
            jobs=jobs,
            log_directory=Path(temporary),
            lane_timeout_seconds=lane_timeout_seconds,
            preserve_cancellation_request=True,
        )
        report_lane_results(results)
    failures = [result.name for result in results if not result.succeeded]
    if failures:
        raise VerificationLanesFailed(f"verification lanes failed: {', '.join(failures)}")


def validate_internal_lane_arguments(args: argparse.Namespace) -> None:
    """Reject public verifier policy from the parent-owned lane entry point."""

    if (
        args.all
        or args.release_golden
        or args.pre_push
        or args.bootstrap_shards
        or args.structure_only
        or args.skip_structure
        or args.skip_python
        or args.skip_dotnet
        or args.ci_dotnet_build
        or args.ci_python_shard is not None
        or args.ci_dotnet_test_shard is not None
        or args.ci_dotnet_finalize is not None
        or args.jobs_was_supplied
        or args.lane_timeout_was_supplied
        or args.jobs != DEFAULT_VERIFY_JOBS
        or args.lane_timeout_seconds != DEFAULT_LANE_TIMEOUT_SECONDS
    ):
        raise SystemExit(
            "--internal-lane cannot be combined with public verification flags"
        )
    if os.environ.get(INTERNAL_LANE_ENVIRONMENT_VARIABLE) != "1":
        raise SystemExit("--internal-lane requires a parent-owned process marker")


def run_local_full_verification(args: argparse.Namespace) -> None:
    """Run exclusive sync, restore and build, then every workload in one lane pool.

    The .NET coverage lane is submitted first and counts against ``--jobs``; its
    UiSmoke parts stay exclusive inside it. Infrastructure shares the remaining
    project pool while its xUnit collections stay serial. Results keep
    declaration order, and SDK cleanup runs once after the pool.
    """

    dotnet = resolve_dotnet()
    environment = dotnet_batch_environment()

    def collect_coverage(log_path: Path | None) -> None:
        assert log_path is not None
        try:
            run_isolated_lane("dotnet-coverage", log_path)
        except OSError as error:
            raise VerificationLaneSetupFailure(
                f"dotnet coverage child launch/setup failed: {error}"
            ) from error

    failure: BaseException | None = None
    try:
        if not args.skip_structure:
            run_selected_lanes(
                (VerificationLane("structure-sync", verify_structure_sync),),
                jobs=args.jobs, lane_timeout_seconds=args.lane_timeout_seconds,
            )
        run_selected_lanes(
            (VerificationLane("dotnet-restore", lambda log: run_dotnet_restore_plan(
                dotnet, environment=environment, log_path=log,
            )),),
            jobs=args.jobs, lane_timeout_seconds=args.lane_timeout_seconds,
        )
        run_selected_lanes(
            (VerificationLane("dotnet-build", lambda log: run_dotnet_post_restore_build_plan(
                dotnet, environment=environment, log_path=log,
            )),),
            jobs=1, lane_timeout_seconds=args.lane_timeout_seconds,
        )
        # An explicit --lane-timeout-seconds binds every lane, .NET included.
        lanes = [VerificationLane(
            "dotnet", collect_coverage,
            timeout_seconds=(
                None if args.lane_timeout_was_supplied
                else LOCAL_DOTNET_COVERAGE_LANE_TIMEOUT_SECONDS
            ),
        )]
        if not args.skip_structure:
            lanes.append(VerificationLane(
                "structure", verify_structure_postchecks,
                isolate_action=True, internal_name="structure-postchecks",
            ))
        lanes.extend(local_repository_script_lanes())
        lanes.append(VerificationLane(
            "python", verify_python, isolate_action=True,
        ))
        run_selected_lanes(lanes, jobs=args.jobs,
                           lane_timeout_seconds=args.lane_timeout_seconds)
    except BaseException as error:
        failure = error
    finally:
        try:
            cleanup_dotnet_batch(dotnet, environment, None)
        except BaseException as error:
            failure = combine_failures(failure, error)
    if failure is not None:
        raise failure


def execute_verification(args: argparse.Namespace) -> int:
    """Validate one parsed invocation inside an installed signal boundary."""

    if args.require_private_golden and not args.release_golden:
        raise SystemExit("--require-private-golden requires --release-golden")
    if args.bootstrap_shards and not args.pre_push:
        raise SystemExit("--bootstrap-shards requires --pre-push")
    if args.pre_push:
        if (
            args.all
            or args.structure_only
            or args.skip_structure
            or args.skip_python
            or args.skip_dotnet
            or args.release_golden
            or args.ci_dotnet_build
            or args.ci_python_shard is not None
            or args.ci_dotnet_test_shard is not None
            or args.ci_dotnet_finalize is not None
            or args.internal_lane is not None
            or args.lane_timeout_was_supplied
            or (args.jobs_was_supplied and not args.bootstrap_shards)
        ):
            raise SystemExit("--pre-push cannot be combined with other verification flags")
        try:
            verify_pre_push(shard_jobs=args.jobs if args.bootstrap_shards else None)
        except (
            RuntimeError,
            ValueError,
            OSError,
            subprocess.CalledProcessError,
        ) as exc:
            print(f"\nVERIFICATION FAILED: {exc}", file=sys.stderr)
            return 1
        print("\nPre-push check passed (not full verification).")
        return 0
    ci_modes = tuple(
        selected
        for selected in (
            args.ci_dotnet_build,
            args.release_golden,
            args.ci_python_shard is not None,
            args.ci_dotnet_test_shard is not None,
            args.ci_dotnet_finalize is not None,
        )
        if selected
    )
    if len(ci_modes) > 1:
        raise SystemExit("CI modes cannot be combined")
    if ci_modes:
        if (
            args.all
            or args.structure_only
            or args.skip_structure
            or args.skip_python
            or args.skip_dotnet
            or args.internal_lane is not None
            or args.jobs_was_supplied
            or args.lane_timeout_was_supplied
        ):
            raise SystemExit(
                "CI modes cannot be combined with public verification flags"
            )
        try:
            if args.ci_python_shard is not None:
                run_selected_lanes(
                    (ci_python_lane(args.ci_python_shard),),
                    jobs=1,
                    lane_timeout_seconds=DEFAULT_LANE_TIMEOUT_SECONDS,
                )
            elif args.release_golden:
                verify_dotnet(release_golden=True, require_private_golden=args.require_private_golden)
            elif args.ci_dotnet_build:
                verify_ci_dotnet_build()
            elif args.ci_dotnet_test_shard is not None:
                verify_ci_dotnet_test_shard(args.ci_dotnet_test_shard)
            else:
                assert args.ci_dotnet_finalize is not None
                finalize_ci_dotnet_evidence(args.ci_dotnet_finalize)
        except (
            RuntimeError,
            ValueError,
            OSError,
            subprocess.CalledProcessError,
        ) as exc:
            print(f"\nVERIFICATION FAILED: {exc}", file=sys.stderr)
            return 1
        print("\nRelease Golden verification passed (not full verification)."
              if args.release_golden else "\nVerification passed.")
        return 0

    if args.internal_lane:
        validate_internal_lane_arguments(args)
        run_internal_lane(args.internal_lane)
        return 0
    if os.environ.get(INTERNAL_LANE_ENVIRONMENT_VARIABLE) == "1":
        raise SystemExit("parent-owned process marker is reserved for --internal-lane")
    structure_only = args.structure_only
    if args.all and (args.skip_structure or args.skip_python or args.skip_dotnet):
        raise SystemExit("--all cannot be combined with skip flags")
    if structure_only and (
        args.all or args.skip_structure or args.skip_python or args.skip_dotnet
    ):
        raise SystemExit(
            "--structure-only cannot be combined with other selection flags"
        )

    try:
        lanes = selected_lanes(args)
        if not lanes:
            raise RuntimeError("verification plan selected no lanes")
        structure = tuple(lane for lane in lanes if lane.name == "structure")
        yaml_lane_names = {"structure", *(name for name, _ in REPOSITORY_SCRIPT_TEST_SHARDS)}
        if any(lane.name in yaml_lane_names for lane in lanes):
            require_python_modules(
                ("yaml",),
                install_hint="--disable-pip-version-check --only-binary=:all: PyYAML==6.0.3",
            )
        workloads = tuple(lane for lane in lanes if lane.name != "structure")
        full_local = not args.structure_only and not args.skip_dotnet and not args.skip_python
        if full_local:
            run_local_full_verification(args)
        elif structure:
            run_selected_lanes(
                structure,
                jobs=args.jobs,
                lane_timeout_seconds=args.lane_timeout_seconds,
            )
        if not full_local and workloads:
            run_selected_lanes(
                workloads,
                jobs=args.jobs,
                lane_timeout_seconds=args.lane_timeout_seconds,
            )
    except (RuntimeError, ValueError, subprocess.CalledProcessError) as exc:
        print(f"\nVERIFICATION FAILED: {exc}", file=sys.stderr)
        return 1

    print("\nVerification passed.")
    return 0


def main() -> int:
    args = parse_args()
    if args.internal_lane is not None:
        validate_internal_lane_arguments(args)
    try:
        with handle_external_termination():
            with verification_test_session(
                internal_lane=args.internal_lane is not None
            ):
                return execute_verification(args)
    except VerificationTerminationRequested as error:
        return 128 + error.signal_number
    except (RuntimeError, ValueError, OSError, subprocess.CalledProcessError) as error:
        print(f"\nVERIFICATION FAILED: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
