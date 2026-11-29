# BUG-20261129-row7a-ambiguous-occurrence-lookup: ambiguous cause lookup selects the first occurrence

Status: fixed on `feature/1.3.0/ui-row7a`; merge pending
Severity: P2
Found: 2026-11-29, primary Codex, while implementing lane `nfc-row7a` at `feature/1.3.0/ui-row7a@e02f01df4fd85cffe904693b2aebd01d7b8064bc`.
Where: `src/NvtFwCombiner.Application/Composition/CompositionIssueSnapshot.cs`, `FindOccurrence`.
Observed: `FirstOrDefault` selects one occurrence when the same producer reference aliases multiple distinct range causes. Reordering the occurrences changes the returned identity.
Expected: the agreed row 7a contract requires a unique match; absent or ambiguous references return null without discarding either occurrence.
Evidence: static source inspection; new `CompositionOutputConfirmationIssueTests.FindOccurrenceReturnsNullForAmbiguousReference` covers both candidate orders. 
Owner: primary Codex, `feature/1.3.0/ui-row7a`.
Resolution: the lookup returns null on the second matching occurrence. Unique and absent cases also have coverage. Host Application (2,025), Architecture (300), structure, Bootstrap (614, narrow filter) and UiSmoke (293, narrow filter) tests pass.
