# BUG-20261226-uismoke-partition-names: UiSmoke lists retired test classes

Status: fixed
Severity: P3
Found: 2026-12-26, Codex/GPT-6, during the CI partition inventory on
`feature/1.3.x/stale-test-names` at `ab96a3d55c22`.
Where: `scripts/verify.py` in `UISMOKE_PARTITION_PART_1` and `UISMOKE_PARTITION_PART_2`.
Observed: Five entries in part 1 and seven in part 2 have no matching test
class. The orchestration test checks the lengths of the lists, so replacing
a live name with a retired one preserves its expected counts.
Expected: Each listed class has tests. ADR 0079 assigns unlisted classes to
the complement and keeps the same partition for local and hosted runs.
Evidence: Static comparison of the two lists with UiSmoke declarations and
test attributes found 24 and 34 live entries in their original order.
Owner: Codex, `feature/1.3.x/stale-test-names`.
Resolution: The retired entries are removed. The length assertion is replaced
by `test_uismoke_partition_lists_only_classes_with_tests`, which fails when a
listed class has no tests.
