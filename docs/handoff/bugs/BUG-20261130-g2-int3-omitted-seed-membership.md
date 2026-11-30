# BUG-20261130-g2-int3-omitted-seed-membership: IC declarations cannot prove omitted DP selection-group membership

Status: resolved
Severity: P2
Found: 2026-11-30, primary Codex session, lane nfc-g2-int3, at feature/1.3.0/g2-src@5277884147a0d982f38afe4bf36e44de8666f512.
Where: src/NvtFwCombiner.Profiles/V2/V2CompositionPlanCompiler.OperationLowering.cs:179; profiles/ic-files/parts/nt51950.facts.yaml:427; profiles/ic-files/parts/nt51951.facts.yaml:442.
Observed: The host reports six AbMergeWithoutDpMatchesProduct failures because the IC overlay retains ReplaceExisting without an earlier write. IC facts declare optional DP and count 0..1, but do not declare its selection-group membership.
Expected: Both compilers use one omitted-covering-seed decision. Product retains group membership at its call site; IC supplies the declared optional zero-or-one input fact without a new field.
Evidence: The product checks InputSelectionGroups at OperationLowering.cs:180. IcRuleModel.cs:78 defines IcInput without membership; schema/ic.schema.json:419 defines the input contract without it and rejects additional properties at :516. A scoped search for selection-group/member-slot identifiers in profiles/ic-files and the IC compiler found no declaration. Live layouts import these inputs at ic/nt51950.yaml:142 and :346 and ic/nt51951.yaml:435.
Owner: nfc-g2-int4; host retains build, test and review custody.
Resolution: The owner resolved the question on 2026-11-30. V2CompositionPlanCompiler.ContractLowering.cs:47-66 rejects every input space except required exactly-one or grouped optional zero-or-one slots. CompositionProfileDefinition.Graph.cs:259-262 permits only optional zero-or-one group members. Therefore membership adds no fact to an admitted optional singleton input. The existing IC Required/MinimumCount/MaximumCount declarations supply that fact. Product membership is retained; no IC data or schema change is needed or made. A product compiler rejection test and IC refusal tests were added in this lane. Runtime verification remains with the host; this status resolves the membership decision, not a claim of passing tests. See report-nfc-g2-int4.md.
