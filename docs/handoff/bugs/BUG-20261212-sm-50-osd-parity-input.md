# BUG-20261212-sm-50-osd-parity-input: The Standard Merge OSD case also triggered overlap

Status: fixed
Severity: P2
Found: 2026-12-12, Codex GPT-6, while running item 09 on feature/1.3.0/09-cli-gui-parity@7192d5079 with local parity tests
Where: tests/NvtFwCombiner.TestSupport/FixedEntryCases.cs, SM-50-osd
Observed: A zero-filled 0x60000-byte DP conflicted with the selected TP in 6,583 ranges. CLI exited 1.
GUI enabled Build, then reported Build blocked and no output. Both reported DP_NONSTANDARD_SIZE_WARNING (warning),
execution.exclusive-merge.overlap (error) and DP_UNIFORM_CONTENT_WARNING (warning), in that order.
Expected: The OSD length case should exercise only the size warning, as specified by FixedEntryAdmissionParity.
Evidence: The UiSmoke filter FixedEntryAdmissionParity passed 17 of 18 cases twice with the original input.
Owner: Codex, feature/1.3.0/09-cli-gui-parity
Resolution: The local patch extends a copy of the 51950-dp-256k DP to 0x60000 as in StandardMerge5195xPublicHostsKeepV2BytesWarningsAndName.
All 18 cases passed with unchanged assertions. Both entries built successfully with only DP_NONSTANDARD_SIZE_WARNING in this case.
