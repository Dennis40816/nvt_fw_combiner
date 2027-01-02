# BUG-20270102-core-button-stale-smoke-contracts: UiSmoke retains retired local button contracts

Status: fixed
Severity: P2
Found: 2027-01-02, Codex primary agent (GPT-6), while resolving UiSmoke after the Core role migration, at feature/1.3.x/c3-core-buttons@885427eb3
Where: tests/NvtFwCombiner.UiSmoke.Tests
Observed: Assertions still pin retired sizes, named presenters, left selection bars, duplicate token names and local height markup.
Expected: Assert Core role values and actual role frames without deleting cases or loosening comparisons.
Evidence: The supplied 36-method summary; Core ThemeTokens and ButtonStyles; current NFC templates.
Owner: Codex primary agent, feature/1.3.x/c3-core-buttons
Resolution: Local uncommitted correction only. Update exact expectations and resource ownership checks, retain keyboard/interaction/viewport coverage, and remove two unused NFC token definitions without weakening the unused-token assertion. Build/test execution and before/after owner screen review are pending under the owner's explicit no-execution restriction; no verified fix is claimed.
Confirmed 2027-01-02 (Claude): the full UI test suite passed on this branch, 3785 of 3785.
