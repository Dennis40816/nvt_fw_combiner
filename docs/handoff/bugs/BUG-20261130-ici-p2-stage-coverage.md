# BUG-20261130-ici-p2-stage-coverage: processor admission checks cover only General Merge

Status: fixed
Severity: P2
Found: 2026-11-30, primary Codex session, validating independent-review findings at `feature/1.3.0/ici-p1@18d86ab3b`.
Where: `scripts/check_ic_files.py:general_merge_checks`.
Observed: The ten General Merge comparisons do not detect extraneous NT51926 or NT51950 stages in other bindings, or missing stages.
Expected: Every binding with a same-ID built-in profile compares the complete non-footer integrity run set.
Evidence: Scratch NT51926 files from `bc12941c6` reject five extra stages; scratch NT51950 files from `18d86ab3b` reject `ab-header-crc`. Extra/missing/kind/invocation mutation regressions pass.
Owner: primary Codex session, `feature/1.3.0/ici-p1`.
Resolution: The correction present in the committed p4 base extends the checker: 86 bindings / 104 pairs compared; 49 unmatched bindings listed. Existing General Merge assertions remain.

Current delivery status (2026-11-30): the prior correction is present at base `e913ff16556032fbdc01f4e5043c6bacf45ab293`. See [Current state](../1.3.0/WS-IC-FILES-IN.md#current-state-second-independent-review-corrections-2026-11-30) for the local p4 patch and its scoped gates; this does not claim host integration of p4.
