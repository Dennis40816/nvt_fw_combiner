# BUG-20261221-n118-parity-default: Omitted fill needs parity-model expansion

Status: fixing
Severity: P2
Found: 2026-12-21, Codex/GPT-6, during N-118 implementation on
feature/1.3.0/n118-fill-default@b0509f8f64baa94063954ee1dea2fe592246a0e0
Where: scripts/check_ic_files.py, Tree.select and general_merge_checks
Observed: The reference resolver copied the raw rule initializer. Removing its
explicit fill under N-118 would leave general_merge_checks reading a missing
initial.fill key. This is a source-inspection finding; execution is pending.
Expected: Valid omitted fill expands to FF, preserving existing parity values
and assertions under the N-118 requirement.
Evidence: Tree.select copied plans without expanding blank fill; Tree.resolve
copied that initializer; general_merge_checks indexes initial.fill directly.
Owner: Codex, feature/1.3.0/n118-fill-default
Resolution: Local patch adds omitted-default expansion in the independent
reference interpreter. Existing checks and expected values remain unchanged.
Behavior verification is blocked by the run's helper/path restrictions.
