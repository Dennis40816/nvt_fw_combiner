# BUG-20261226-hex-editor-allocation-limit-flake: a Hex Editor allocation test exceeded its limit once in a full local run

Status: suspected
Severity: P3 (test flake; no product failure is known)
Found: 2026-12-26, Claude Code PC-Worker1 (Claude Sonnet 5.6), local commit `350a31c9f` on `1.3.x` at `864d2273f`. That commit
does not change the Hex Editor.
Where: `NvtFwCombiner.Application.Tests.HexEditor.RawBinaryEditorSessionTests.FragmentedSingleByteEditReusesUnchangedRangeRecords`,
`tests/NvtFwCombiner.Application.Tests/HexEditor/RawBinaryEditorSessionTests.cs:548`.
Observed: one full Application run (Release) measured 179048 bytes against the limit of 131072 bytes. The other 2240 tests passed.
Expected: one single-byte edit allocates less than the limit on every run.
Evidence: the same build measured 80696 bytes when only this class ran, and all 24 tests of the class passed. A full
Application run on the same day, on a tree with other changes, passed all 2241 tests.
Cause: unknown. The limit is unchanged, so a real regression still fails.
Owner: unassigned
Resolution: none. Record the measured value again when it recurs, before any change to the test or its limit.
