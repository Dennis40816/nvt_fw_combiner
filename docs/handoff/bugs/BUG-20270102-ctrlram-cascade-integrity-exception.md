# BUG-20270102-ctrlram-cascade-integrity-exception: Three CtrlRAM cascade routes still run through the integrity exception

Status: open
Severity: P2
Found: 2027-01-02, Claude Sonnet 5.6 (independent review of the P1 record closures), at 1.3.x@347bb4f16
Where: rule ctrlram-replace.nt51929, generated from profiles/ic-targets (nt51929); src/NvtFwCombiner.Infrastructure/Capabilities/IcCatalogPolicyProjection.cs:91-94
Observed: The supported CtrlRAM cascade routes for NT51919 and NT51929 FW1.x and for NT51932 FW2.00 (21 plan bindings, IC counts 2 to 8) keep `header-crc` as `unknown` without a preserve declaration. They run only because their plan equals the accepted host plan.
Expected: Per docs/adr/0087-one-rule-run-service.md, the exception ends when the IC files declare that the rule preserves the original value.
Evidence: The review loaded the IC documents with the repository Python loader and counted the bindings; the author did not recount them. This is a data and declaration gap, not an observed wrong output.
Owner: unassigned; firmware owner (IC data change, R3)
Resolution:
