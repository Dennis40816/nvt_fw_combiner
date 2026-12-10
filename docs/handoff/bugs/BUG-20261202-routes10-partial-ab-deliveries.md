# BUG-20261202-routes10-partial-ab-deliveries: IC parent materialization rejects an empty V2 additional-delivery set

Status: open
Severity: P1
Found: 2026-12-02, primary Codex, during nfc-routes10, at feature/1.3.0/ic-routes10@b1ce59c8eb6f695296a70df730056280c129529f.
Where: src/NvtFwCombiner.Profiles/IcFiles/IcContractProjector.Dynamic.BankDefinition.cs:35.
Observed: Four NT51950/NT51951 AB Replace route selections refuse Profile.Ab/AdditionalDeliveries when materializing their AB Merge parent. Their four Both publication tests also report DIFF. The shared AbAdditionalDeliveryCompiler requires dp-a-before-cmi, a-cmi-dp-version, dp-a-after-cmi and tpa-code; these partial-family maps have only a-cmi-dp-version among those four IDs. It returns an empty set, which V2 accepts but the IC projector rejects.
Expected: Express the V2-authoritative absence of additional deliveries through the IC declaration/projector owner. Retain refusal for missing geometry when an additional delivery is required.
Evidence: Host routes-rt17.txt at 8ddbfc37c; AbAdditionalDeliveryCompiler.cs:14-18; V2CompositionPlanCompiler.ContractLowering.cs:172-179; profiles/built-in/nt51950-ab-merge/families/nt51950-ab-merge.json. Existing canonical data was inspected read-only.
Owner: unassigned; IC declaration and contract projector owner.
Resolution: Unresolved. No fabricated regions, V2 fallback or weakened guard was introduced. Lane stopped on the separate pin/identity blockers before product edits. A correction needs positive empty-delivery coverage and negative missing-required-geometry coverage.
