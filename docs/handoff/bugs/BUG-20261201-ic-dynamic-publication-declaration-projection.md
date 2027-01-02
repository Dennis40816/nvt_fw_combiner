# BUG-20261201-ic-dynamic-publication-declaration-projection: Dynamic publication requires unrelated runtime state

Status: fixed
Severity: P1
Found: 2026-12-01, primary Codex, during nfc-dynfacts at feature/1.3.0/ic-swdyn2@f35c50bff7552d4bb75b97ae4efd99467a7d9bd8
Where: IcBuiltInFirmwareSource.Dynamic.Publication.cs; Dynamic.BankPublication.cs; Runtime.MapCompilation.cs
Observed: Counterpart publication calls static-only entry points or requires captured metadata. Partial AB layout lookup compares a map-group route axis with a physical map and requires exactly one selection, rejecting declared format alternatives.
Expected: Resolve exact declared same-IC map and parent profile facts through their existing owners; publication must not invent captures or bypass current-plan admission (ADR 0087/0088).
Evidence: ReadDynamicCounterpart, FindDynamicBankLayouts, ReadBankDynamicPublication and ReadDynamicPhysicalFacts source paths; 73-route publication matrix remains the executable gate.
Owner: nfc-dynfacts
Resolution: Fixed in #820: dynamic publication admits 85 of 95 routes and pins exactly 10 expected refusals (`NonSupportedDiagnosticPolicyPreservesAllDynamicEntryRefusals`). Checked 2027-01-02 at 347bb4f16, where CI run 53094918962 passed 43 of 43 jobs. Earlier note: Reuse exact-map materialization, explicit envelope template, family common-format policy and canonical topology owner. Select counterpart metadata families by their declared family/version/content hash and retain the context-owned map instead of reselecting a duplicate map ID. Preserve runtime capture requirements and current-plan equality. Host build/matrix/review pending.

## Host failure audit (2026-12-01, nfc-dyfix)

The merged head 2227d252ad55b80663bc56734626c171e6bbfdbb still fails the
publication matrix. dy5-Bootstrap.txt records 62 publication refusals: 34
Context.TopologyRequirement, eight standard-merge.dp-length-unsupported, four
CompiledComposition, six profile.v2.plan.input-selection-invalid and ten
Dynamic.Publication.DeclaredBankLayout. The complete-composition matrix records
53 Dynamic.Physical.DeclaredMapOwnerAndCapture and ten
Dynamic.ReferenceBanks.DeclaredLayoutAssociation refusals.

The embedded metadata-family inventory does not declare the selected runtime
CtrlRAM/General Replace map IDs. Numeric topology is absent from IC declarations
other than NT51950, whereas ProjectPhysicalContext requires it. Bank association
requires an exact declared parent profile/map and active input selection; the
current declarations do not establish that match. The work-layout publication
paths also fail candidate/input selection or complete composition admission;
the underlying projection error for the four generic CompiledComposition
refusals remains undiagnosed without host execution. Do not call any of these
refusals equal products. The local patch preserves these fail-closed gates and
does not invent map owners, topology, bank links or captures.
