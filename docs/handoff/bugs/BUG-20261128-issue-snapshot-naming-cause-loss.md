# BUG-20261128-issue-snapshot-naming-cause-loss: naming transports lose issue causes

Status: fixed (in the A2 issue snapshot PR; host Application, Architecture, Bootstrap and UiSmoke narrow tests pass)
Severity: P2
Found: 2026-11-28, independent Codex reviewer (gpt-6-astra), reviewing the uncommitted PR 2 patch on `feature/1.3.0/ui-a2-snapshot` at base `dcba4fea79bb99afc4586b97f6e85038c19a9b73`.
Where: `CompositionOutputNamePreview` input/advisory merge; `CompositionOutputBundleAdmission.PreparedOutputName`.
Observed: the first transport forwards only renderer causes, omitting input diagnostic causes already retained by `CompositionRunService`; the second transport drops all causes. The projector can duplicate one slot finding or reject repeated AB token issues as ambiguous.
Expected: the accepted PR 2 task requires one occurrence per cause, preserving producer references through existing naming results without parsing messages or evaluating rules again.
Evidence: independent static review of C# snapshot `cbf2b543d80f452484a23f5c6c6c5efcdd654b874c92936268ca309e78a4df34`; input-load issues already retain slot/evidence in `CompositionRunService.Inputs.cs`. No runtime reproduction or test execution was authorized.
Owner: Codex primary, `feature/1.3.0/ui-a2-snapshot`.
Resolution: the local patch now retains an independent `BoundInputs.IssueCauses` collection, including TP admission and every identified logical/exact/map-capacity/maximum length-error producer, without changing report diagnostics. Existing diagnostic geometry remains optional. Bundle admission preserves naming causes. Added `OutputNameInputWarningSharesTheInspectedOccurrence`, `OutputNameInputErrorSharesTheInspectedOccurrence`, and `PreparedBundleRoundTripRetainsNamingIssueCauses`. Independent static re-review of C# snapshot `e6f9aa88c77afcd922774528e7230b01b1c504f8b01c176b2af414463fff4705` confirmed the identified sites corrected, with a local `PASS-WITH-HUMAN-GATE` verdict. Host compilation and regression execution remain required; no test pass is claimed.
