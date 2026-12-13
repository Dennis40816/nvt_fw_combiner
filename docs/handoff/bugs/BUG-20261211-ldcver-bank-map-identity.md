# BUG-20261211-ldcver-bank-map-identity: Bank Replace inherits Merge-only metadata map

Status: fixed
Severity: P2
Found: 2026-12-11, Codex primary, while reproducing PR 913 at feature/1.3.0/nt51951-ldc-version-stack@2c38dab1476585295c9503150aae6174cba3c502.
Where: IcContractProjector.ProjectReferenceBankComposition.
Observed: The reused AB Merge layout has a profile-metadata map extension. Bank Replace copied that map alongside the original resolver result, violating map identity.
Expected: Bank Replace retains the exact resolver map; Merge retains its LDC display extension.
Evidence: All six selected NT51951 AbRuntimeBankAdmissionMatchesV2 cases failed Assert.Same before correction. All 193 cases of the three requested bank-route methods pass after correction, with no failures/skips.
Owner: Codex primary, feature/1.3.0/nt51951-ldc-version-stack.
Resolution: Local uncommitted one-expression correction in the existing bank composition owner; identity assertion unchanged. No map construction path added.
- Related normal-use witness: the first provenance-extra run passed 152/158; six metadata-batch host cases exposed the same Merge-only extension leaking into CtrlRAM memory counterparts. ReadDynamicCounterparts now reads the existing resolved map. The full typed map comparison stays unchanged.
- Final verification: 193/193 requested bank cases, 158/158 additional NT51951/provenance cases and 21/21 remaining fact cases pass. The memory-counterpart fix introduces no test comparison exemption. Source-size net is zero.
