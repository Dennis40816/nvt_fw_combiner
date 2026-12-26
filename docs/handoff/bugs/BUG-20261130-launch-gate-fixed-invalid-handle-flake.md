# BUG-20261130-launch-gate-fixed-invalid-handle-flake: the launch gate test assumes that one fixed handle value is never open

Status: fixed
Severity: P3 (test flake; no product failure is known)
Found: 2026-11-30, Claude Code NFC session (Claude Opus 5.5), from pull request 756 run `46341711333` at
`465b66e99` (Python checker and Python tests only; no C# change in that pull request). Job `dotnet / test (core)`: the
test failed on attempt 1 and passed on the in-job retry, so the decision 193 gate marked it flaky and
`dotnet / build-test` (`141600899215`) failed with "flaky test has no bug record".
Where: `NvtFwCombiner.Infrastructure.Tests.VersionManagement.ProcessLaunchGateTests.InvalidAllowlistHandleStartsNoChildAndDoesNotPoisonNextLaunch`,
`tests/NvtFwCombiner.Infrastructure.Tests/VersionManagement/ProcessLaunchGateTests.cs:72`.
Observed: on attempt 1 `Assert.Throws() Failure: No exception was thrown`, expected `Win32Exception`.
Expected: duplication of the invalid handle fails and no child starts.
Cause (read from the code, not reproduced): the test used the constant `0x12345` as the invalid handle. Windows ignores
the two low bits of a handle, so this value names the slot `0x12344`. The slot can be open when the shared test process
holds many handles. The duplication then succeeds and the gate starts the child, which is correct product behavior.
Owner: Codex, `feature/1.3.x/steady-tests`.
Resolution: local test correction on 2026-12-26. It passed five local runs and fails without the invalid
handle. The positive value `1` passes the constructor.
Masking the two tag bits selects slot zero, reserved for NULL in the process handle table. No live kernel object
can occupy it. `DuplicateHandle` fails with `ERROR_INVALID_HANDLE` (6) and the gate throws `Win32Exception`.
The valid handle still comes first so the pipe must reach EOF after failure. The next launch must still succeed.
