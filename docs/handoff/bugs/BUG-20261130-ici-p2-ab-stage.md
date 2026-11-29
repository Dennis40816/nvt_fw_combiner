# BUG-20261130-ici-p2-ab-stage: NT51950 AB layouts attach an undeclared processor

Status: fixed
Severity: P1
Found: 2026-11-30, primary Codex session, validating independent-review findings at `feature/1.3.0/ici-p1@18d86ab3b`.
Where: `profiles/ic-files/ic/nt51950.yaml`, `parts/nt51950.facts.yaml`, `tools/legacy-combiner.yaml`.
Observed: Eight AB layouts attach `ab-header-crc`; the 1024K variant uses the 512K B offset and writes inside DP.
Expected: The three built-in NT51950 AB profiles authorize only `nt51950-ab-combiner`.
Evidence: Profile stages, allowed-write views and `ExternalCombinerInvocationCatalog` agree on the retained run. A scratch copy of the old files is rejected by the new stage comparison.
Owner: primary Codex session, `feature/1.3.0/ici-p1`.
Resolution: Local uncommitted patch removes three invocations, three shared integrity records, twelve private slices and all eight attachments; retains the correct run and adds unknown records. Host review remains required.
