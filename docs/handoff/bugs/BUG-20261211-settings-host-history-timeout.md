# BUG-20261211-settings-host-history-timeout: Settings capture host timed out before test behavior

Status: suspected
Severity: P3
Found: 2026-12-11, primary Codex runtime, during `interp-missing-after` at `feature/1.3.0/ui-interp-missing`@`c279ae1c5730eaf6ac705b484e69dcaa70cd58b0` plus the uncommitted interpreter recovery patch
Where: `tests/NvtFwCombiner.UiSmoke.Tests/ReportControlTestHost.cs:31`, `AwaitHistoryReadyAsync`
Observed: `SettingsGeneralWithoutCatalogCaptureShowsGroupedRail(width: 980, height: 640, darkChinese: true)` timed out waiting for the history startup stage. The UiSmoke run completed 72 cases: 71 passed, 1 failed.
Expected: The existing Settings host completes history startup before the Settings assertions.
Evidence: `<test area>/ui-r6shots/interp-missing-after-UiSmoke.txt`; the failing case passes no script catalog to the host and fails before selecting a Settings section. Similar history-stage timeouts were previously recorded in `BUG-20261209-ab-cascade-issue-count`; a common cause is unconfirmed.
Owner: unassigned
Resolution: No product or timeout change is authorized for this finding. The final run removes the temporary capture class and unsets visual output to check the existing class with less screenshot I/O; a passing retry would not establish the underlying cause or a fix.

Final verification: `interp-missing-final` passed the existing `ScriptSettingsTests` class, 68/68, including the previously timed-out case, with the capture file removed and visual output unset. Format, build and Architecture 702/702 also passed. The startup-timeout cause remains unconfirmed; no fix is claimed for this finding.
