# BUG-20261130-saved-rule-save-drops-comments: Normal Save drops opened-file comments

Status: closed (the save lifecycle it describes was removed in 1.3.0, v3 item 18)
Severity: P2
Found: 2026-11-30, Codex (runtime model not exposed), while addressing saved-rule step editor review fixes, at feature/1.3.0/saved-rule-steps-impl@a00cf171c
Where: src/NvtFwCombiner.Application/Authoring/SavedRuleDocumentLifecycleUseCase.File.cs:111-128
Observed: Opening a valid v1 file containing whole-line comments and performing a normal Save writes canonical text without the comments, even without a step edit.
Expected: Preserve non-edited comments or explicitly refuse a lossy Save, per docs/contracts/ui-ports-v1.md C3 (preserve all non-edited data).
Evidence: SaveFileCoreAsync validates session.Document.CanonicalText and passes document.CanonicalText to CompareExchangeAsync. SavedRuleFileCodec.Read canonicalizes through SavedRuleWriter; RestrictedYamlReader omits comments. Source inspection only; no runtime reproduction in this lane.
Owner: unassigned
Resolution: Open follow-up. The current lane protects step editing only and does not change normal Save.

Closed 2026-12-12: v3 item 18 deleted `SavedRuleDocumentLifecycleUseCase` and the file storage. No product Save path remains, so this defect cannot occur.
