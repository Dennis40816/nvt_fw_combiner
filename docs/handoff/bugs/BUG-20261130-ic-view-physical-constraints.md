# BUG-20261130-ic-view-physical-constraints: Authoring visibility loses physical write constraints

Status: fixing
Severity: P2
Found: 2026-11-30, primary Codex runtime (model identifier not exposed), lane nfc-ic-view3 at feature/1.3.0/ic-view@139eb4f42.
Where: src/NvtFwCombiner.Profiles/IcFiles/IcContractProjector.Memory.cs:70.
Observed: Hidden authoring regions project as physically forbidden, including headers, backups and processor-owned regions that their exact canonical family maps declare explicit-range.
Expected: Preserve canonical physical write constraints independently of authoring access; retain all existing ranges and access grants.
Evidence: Host full-contract comparisons report 53 memory and 52 governing-chain first differences. Complete geometry matching locates 95 affected source declarations; tests/scripts/test_ic_files_write_constraints.py compares their constraints with independent family JSON.
Owner: primary session, feature/1.3.0/ic-view; host owns C# validation and R3 review.
Resolution: Local optional write-constraint declaration, binder and projection prepared; Python owner checks pass. No production wiring or byte-parity claim.
