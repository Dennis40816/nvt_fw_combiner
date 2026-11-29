# BUG-20261129-ctrlram-unreadable-replacement-empty-statuses: unreadable CtrlRAM replacement erases every selected slot status

Status: open
Severity: P2
Found: 2026-11-29, Codex primary runtime (GPT-6 family; exact model identifier not exposed), during lane `nfc-ctrl-slots` phase 1 at `feature/1.3.0/ui-ctrl-slots@1b1edbcf0056783eaa54164d157c863c4e7b6cd6`.
Where: `src/NvtFwCombiner.Application/Authoring/CtrlRamAuthoringExperience.Inspection.cs:134`.
Owner: unassigned; phase 1 owns tests and diagnosis only.
Resolution: unresolved; no product fix or UI change in this phase.

## Observed and expected

The owner reports that CtrlRAM Replace shows Error on every selected card when one replacement cannot be read, including a readable Base. Static inspection confirms two independent barriers on the reported path:

- Application captures every selection, drops null byte values from `selectedInputBytes`, and calls the strict adapter. A missing replacement produces `input.artifact.read-failed`; capability resolution fails and the batch returns no statuses. Readable Base classification remains available.
- Presentation currently returns before applying the batch if any physical read has a null stamp. Its `finally` changes all pending cards to the generic inspection failure. Fixing the Application batch alone does not change this screen.

Expected, per the owner's 2026-11-29 phase-1 acceptance: every selected slot has its own typed result; unreadable replacement slots have terminal Error, `InputArtifactInspectionIssueCodes.SourceUnreadable`, null stamp/accepted bytes, and block Build. Readable Base and replacement slots retain their own inspection, including distinct content errors. Unreadable Base behavior remains unchanged.

## Cause and boundaries

- `CtrlRamAuthoringExperience.Inspection.cs:96`, `:134`, `:153`, `:175`: null captures are removed before compilation; failure returns before the existing batch inspector.
- `src/NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamAuthoringAdapter.Context.cs:205`, `:221`, `:257`: replacement existence and length are validated. Replacement contents are not decoded here; lengths determine the real copy prefix.
- `src/NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamAuthoringAdapter.V2.cs:135`, `:155`: actual selected source lengths determine input bindings and mapping lengths. A path alone is insufficient, and inventing execution lengths would change bytes.
- `src/NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamAuthoringAdapter.Ab.cs:190`: AB slices the readable Reference and runs the same strict local validation, returning at the first failing selected bank.
- `src/NvtFwCombiner.Application/Authoring/AuthoringInputSlotInspection.cs:375`, `:105`: an already retained coherent exact capability reaches the existing inspector and already produces the correct unreadable-slot result.
- `src/NvtFwCombiner.Presentation.Avalonia/ViewModels/WorkflowSessionPresentationViewModel.FirmwareInspection.cs:305`, `:312`, `:349`: the current UI rejects and marks the whole pending batch before applying those typed results.

## Reproduction evidence

New tests: `tests/NvtFwCombiner.Bootstrap.Tests/HeadlessInputSlotInspectionContractTests.CtrlRamUnreadable.cs`.
All go through the production `BuiltInFirmwareInspection.InspectFirmwareBatch`, with an injected read returning null for selected paths. Existing public NT51929 Standard/AB Golden references and synthetic one-byte/empty replacement inputs are used; no fixture or expected Golden bytes are changed.

Expected red on the stated base, by source tracing (not executed):

1. `CtrlRamStandardUnreadableReplacementPublishesEverySelectedSlot`.
2. `CtrlRamSoleUnreadableReplacementPublishesBaseAndReplacement`.
3. `CtrlRamAbUnreadableReplacementPublishesReferenceAndReplacement`.
4. `CtrlRamTwoUnreadableReplacementsPublishBothErrors`.
5. `CtrlRamEmptyReplacementAndUnreadablePeerPublishDistinctErrors`.

Separate preservation tests cover the unchanged unreadable-Base issue set, Base classification and one read per path (four cases), retained exact capability adoption/publication with Build blocked (Standard and AB), and the existing exact inspector's distinct empty-content error beside an unreadable peer. These eight cases are expected green on the base, also not executed. The five wanted-result tests also require coherent batch adoption and unavailable Build after terminal Error publication.

Validation limitation: the owner explicitly prohibited build, test, verifier and `dotnet` execution for this phase. These are authored reproductions and static predictions, not observed test-run failures. No output-byte parity or integration readiness is claimed.

## Follow-up

Choose the inspection-compilation contract before implementing. Prefer extending the existing owner and inspector over adding a second status classifier. Preserve strict execution admission, actual readable lengths, Base inspection/discovery, TP SVN retention, issue codes of other failures, naming and one read per path. Coordinate the Presentation null-stamp barrier separately; phase 1 does not authorize changing it.
