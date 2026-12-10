# BUG-20261203-d3fix-count-pins: IC tests retain stale catalog census values

Status: open
Severity: P2
Found: 2026-12-03, primary Codex, during d3fix at feature/1.3.0/ic-d3fix@17535b098
Where: IcNamingConsumerDateTests.cs:70; IcRouteDeclarationTests.cs:37; IcRuleRouteComparisonTests.MapBoundPublication.cs:58
Observed: The date pin table has 32 entries but asserts 26; five routes have two selections but the test asserts four; map-bound compilation data has 22 selections but asserts 23.
Expected: Any census change requires the owner's approval; do not remove declarations or weaken assertions to hide drift.
Evidence: Original log reports 32/5/22. Read-only YAML parsing confirms the five two-selection routes. Six omitted-DP date entries explain 26 to 32. Removing the invalid NT51928 512-KiB-without-LDC publication explains 23 to 22 and changes that route from three selections to two.
Owner: integration host / owner
Resolution: Blocked; no pins changed. The older 14-refusal/80-available pins also require fresh measurement after the typed-refusal blockers are resolved; the original log never reaches those count assertions, so no replacement value is claimed.
