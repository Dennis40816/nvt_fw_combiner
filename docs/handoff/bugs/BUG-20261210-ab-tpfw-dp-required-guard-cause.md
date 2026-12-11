# BUG-20261210-ab-tpfw-dp-required-guard-cause: the TP-only refusal always names DP

Status: open
Severity: P3
Found: 2026-12-10, Claude Opus, during the PR-B2 delta review of feature/1.3.0/ab-tpfw-intermediate (658859318..d20b50f20).
Where: src/NvtFwCombiner.Application/Authoring/AbMergeAuthoringExperience.Intermediate.cs:44-51.
Observed: The guard refuses TP-only intermediate preparation when any selection group has MinimumSelected > 0. Its issue always says the route requires a DP selection. NT51951 also declares the ldc-selection group (profiles/ic-files/rules/ab-merge.nt51951.yaml:582). If that group became mandatory, a Normal build would be refused with the wrong cause.
Expected: The refusal names the mandatory group that blocks the TP-only preparation, or the check is limited to DP selection groups.
Evidence: Every declared selection group is min: 0 today, so no current route reaches the wrong message. The guard itself is correct fail-closed behavior; only the reported cause is too narrow.
Owner: PC-NFC.
Resolution: Open. Not fixed in PR-B2 because no route can reach it; fix with the next change to AB selection groups.
