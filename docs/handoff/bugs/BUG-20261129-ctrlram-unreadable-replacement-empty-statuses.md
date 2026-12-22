# BUG-20261129-ctrlram-unreadable-replacement-empty-statuses: unreadable CtrlRAM replacement erases every selected slot status

Status: Application part fixed on `feature/1.3.0/ui-ctrl-slots`; merge pending; Presentation part open
Severity: P2
Found: 2026-11-29, Codex primary runtime (GPT-6 family; exact model identifier not exposed), during lane `nfc-ctrl-slots` phase 1 at `feature/1.3.0/ui-ctrl-slots@1b1edbcf0056783eaa54164d157c863c4e7b6cd6`.
Where: `src/NvtFwCombiner.Application/Authoring/CtrlRamAuthoringExperience.Inspection.cs:134`.
Owner: Application CtrlRAM authoring and canonical compilation/admission owners; lanes `nfc-ctrl-slots2` and `nfc-ctrl-slots3`, single writer per phase.
Resolution: phase-2 implementation on top of `7932bf48b684fc245603019a594cd16e2b40e7cf`; phase-3 follow-up on `0ce86a1229c253346b6a24e1688163c1121cf66e`; merge pending. The host test run is recorded in the pull request.

## Observed and expected

The UI session reports that CtrlRAM Replace shows Error on every selected card when one replacement cannot be read, including a readable Base. Static inspection confirms two independent barriers on the reported path:

- Application captures every selection, drops null byte values from `selectedInputBytes`, and calls the strict adapter. A missing replacement produces `input.artifact.read-failed`; capability resolution fails and the batch returns no statuses. Readable Base classification remains available.
- Presentation currently returns before applying the batch if any physical read has a null stamp. Its `finally` changes all pending cards to the generic inspection failure. Fixing the Application batch alone does not change this screen.

Expected, per Option A agreed with the UI session on 2026-11-29: when strict compilation fails only on unreadable selected replacements and the Base is accepted, every selected slot has its own typed result; unreadable replacements have terminal Error, `InputArtifactInspectionIssueCodes.SourceUnreadable`, `SelectReadableInput`, null stamp/accepted bytes, and block Build. Readable slots retain their own inspection. Any additional strict validation issue preserves the original empty-status compilation refusal with all original issues. Unreadable Base and retained executable-capability behavior remain unchanged.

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

Phase-1 expected red on its stated base, by source tracing (historical, not executed by that phase):

1. `CtrlRamStandardUnreadableReplacementPublishesEverySelectedSlot`.
2. `CtrlRamSoleUnreadableReplacementPublishesBaseAndReplacement`.
3. `CtrlRamAbUnreadableReplacementPublishesReferenceAndReplacement`.
4. `CtrlRamTwoUnreadableReplacementsPublishBothErrors`.
5. `CtrlRamEmptyReplacementAndUnreadablePeerPublishDistinctErrors`.

Separate preservation tests cover the unchanged unreadable-Base issue set, Base classification and one read per path (four cases), retained exact capability adoption/publication with Build blocked (Standard and AB), and the existing exact inspector's distinct empty-content error beside an unreadable peer. These eight cases are expected green on the base, also not executed. The five wanted-result tests also require coherent batch adoption and unavailable Build after terminal Error publication.

Validation limitation: the lane instructions prohibited build, test, verifier and `dotnet` execution for this phase. These are authored reproductions and static predictions, not observed test-run failures. No output-byte parity or integration readiness is claimed.

## Follow-up

Option A was agreed with the UI session for phase 2. The existing adapter now compiles the complete selection through the same compiler, using profile `RequiredLength` only for unreadable replacements when no other validation issue exists. No substitute file bytes, stamps or accepted bytes are created. Slot-local read failures are represented by the existing inspector rather than global batch issues; strict `Resolve`, CLI and `PrepareSession` retain their execution behavior.

`CompiledCompositionEligibility.InputInspectionOnly` participates in the existing compilation fingerprint. The shared execution admission, capability equivalence/adoption, session preparation, Preview/Build readiness, accepted execution input gate, run-request constructor and naming admission reject or distinguish it. AB uses the same guarded local contexts and checked bank proof; one or both selected banks keep the single captured Reference and shared replacement reads. A retained inspection-only capability is discarded on the next inspection so repaired files always compile from real lengths, including the declared-length case.

`GetActionReadinessAsync` still throws for a session that has an Error slot, as before. A first version returned null. The host UiSmoke run showed that this changes a screen state: `CtrlRamWorkflowTests.Nt51923RejectedExtensionKeepsTypedBlockingDiagnostic` adopts a replacement whose extension is refused, and the exception is what marks the check as Failed. The change was removed. The later Presentation change can replace the exception together with that case. Two API cases are covered by tests: an empty and a nonempty readable replacement that is shorter than the prefix of a retained executable capability. Both keep the terminal Error and block Build.

Phase-2 authored tests retain the four wanted terminal-status cases and change the empty-readable/unreadable-peer case to preserve strict refusal. Added cases cover AB A/B/Both and one read per path; Standard/AB short, declared-length and long repairs; replacement of the inspection capability/publication; complete hand-authored copy ranges and complete Build bytes through the production host with the existing constrained pass-through processor; and refusal of inspection-only capabilities even beside readable repaired bytes at preparation, execution and naming boundaries. Existing CLI preservation evidence is `ReplaceCliCommandTests.CtrlRamReplaceUsesGenericBaseFirmwareDiagnostic` (missing and unreadable replacement paths).

Phase-3 follow-up on `0ce86a1229c253346b6a24e1688163c1121cf66e` keeps the unreadable-replacement issue guard solely in Infrastructure. Application attempts inspection only after strict failure with a Base inspection and an uncaptured selection, and adopts that attempt only when it returns a capability; otherwise the original strict result survives, including when A's missing source masks an independent B-only Common FW issue. A selection without an uncaptured non-blank path uses ordinary execution compilation through `ResolveForInspection`. Repair and readiness-refusal tests use full paths, with executable same-path controls, rather than changing the product path rule. Added Domain and Application tests cover immutable restriction identity and invalid eligibility admission.

The implementing lanes did not build or test. The host test run and the independent R2 review are recorded in the pull request. Presentation and CLI source, Golden files, executable output naming and copy/processor semantics were not changed. The Presentation null-stamp barrier remains the separate UI session's responsibility.
