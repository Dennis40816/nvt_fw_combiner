# BUG-20261222-n131-uismoke-ui-thread-stop: A UI test reports that the UI test thread did not stop

Status: suspected
Severity: P2
Found: 2026-12-22, Claude, during the local full UiSmoke run for pull request 1272, feature/1.3.0/n131-local-read@e6ce57e671970e8ba06de984925809a7e4950506
Where: tests/NvtFwCombiner.UiSmoke.Tests/UiThreadTestContext.cs:80, seen from tests/NvtFwCombiner.UiSmoke.Tests/ShellViewModelTests.GeneralAdmission.cs:230
Observed: GeneralWorkflowTests.GeneralMergeCanonicalAdmissionBlocksInvalidAndOverlappingMappings failed once with "System.InvalidOperationException : The UI test thread did not stop." from UiThreadTestContext.Dispose. The machine was running several other builds and test runs at the time.
Expected: The UI test thread stops when the test context is disposed.
Evidence: The same build then passed this method 3 of 3 runs alone. CI ran UiSmoke on the same commit and passed. The run output is local evidence only, not a committed repository file.
Owner: unassigned
Resolution: Not investigated. It is not known whether the cause is machine load, another test in the same run, or the shared test helper.
