# BUG-20261130-ici-p4-nf-space: NF targets reference a flash region through output-image

Status: fixed
Severity: P2
Found: 2026-11-30, primary Codex session, correcting the second independent IC review at `feature/1.3.0/ici-p4@e913ff16556032fbdc01f4e5043c6bacf45ab293`.
Where: `profiles/ic-files/tools/legacy-combiner.yaml`, 25 cascade NF targets.
Observed: These are the only block endpoints whose declared space differs from the referenced region's space: output-image versus flash nf-ctrlram.
Expected: Follow the normal/VN/Diff block convention: explicit operation slices in the execution address space, with half-open bounds matching the catalog.
Evidence: Endpoint inventory found exactly 25 mismatches, all NF targets. The full 172-layout geometry projection is unchanged after replacing the references. Parametrized space mutations cover normal, VN, DiffDLM, NF and header-copy.
Owner: primary Codex session, `feature/1.3.0/ici-p4`; host reviews.
Resolution: Local p4 patch adds 25 output-image operation slices, retaining all expanded byte coordinates, and enforces space agreement for every catalog block. No canonical flash region, catalog or firmware byte changes. Final local checks are in `report-nfc-ici-p4.md`; host review/integration remains pending.

Final local evidence: both complete pytest modules pass, 185 tests in 297.71 s; formatter/check and both checker modes pass on this local patch. Host integration remains pending.
