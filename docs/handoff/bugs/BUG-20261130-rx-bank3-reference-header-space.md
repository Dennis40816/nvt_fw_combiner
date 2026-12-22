# BUG-20261130-rx-bank3-reference-header-space: Replace admission searches the Merge Header space

Status: fixing
Severity: P2
Found: 2026-11-30, Codex (runtime model not exposed), on `feature/1.3.0/rx-bank2` at base `30f51c5cb151b6466e6d2d113186be26b67be949` with the bank2 local patch.
Where: `src/NvtFwCombiner.Profiles/IcFiles/IcRuleCompiler.BankReplace.Reference.cs`, `ValidateBankReplaceReference`.
Observed: The supplied host run fails six Perfect-family comparison rows and the captured-reference positive test with `MissingFact unique A TP Flash Header`. The A-only mutation also fails for this unrelated reason.
Expected: Resolve the selected Replace layout's declared Header facts, then admit both banks even for A-only replacement.
Evidence: `profiles/ic-files/parts/nt51929.facts.yaml:1638` and `:1667` declare `type-ab-tp-flash-header` in `reference-base`; the Merge placement at `:214` uses `tp-a-input`. The local Merge placement at `:1328` uses `tp-input`.
Owner: Codex, lane `nfc-rx-bank3`, local patch in `feature/1.3.0/rx-bank2`.
Resolution: Local implementation resolves unique Headers contained in both declared bank facets, checks matching relative locators and scalar declarations, then reuses shared native address admission. Existing mutation expectations remain unchanged. Added missing, duplicate, wrong-space and one-byte-locator regression cases. Host build, tests and review remain required; no local test pass is claimed.
