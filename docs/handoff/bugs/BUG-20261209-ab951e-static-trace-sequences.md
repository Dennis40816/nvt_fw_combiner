# BUG-20261209-ab951e-static-trace-sequences: Native AB trace reused legacy sequence numbers

Status: fixing
Severity: P1
Found: 2026-12-09, Codex primary runtime, while implementing AB overlay, at feature/1.3.0/nt51951-overlay-ab@405f6a7e9
Where: profiles/ic-files/catalog/routes-nt51951-part1.yaml, native AB static-trace
Observed: Bootstrap source-tree loading returned DuplicateId static-trace because native TP placement entries reused the legacy sequences 200 and 400, even though their layout scopes were disjoint.
Expected: Every trace sequence is globally unique within the published profile, per IcPublishedRouteAdmission.ReadStaticTrace.
Evidence: ab951e-7 Bootstrap filtered run: 3 passed, 17 failed; native Golden tests stopped during catalog loading before executing any output comparison.
Owner: Codex primary runtime, feature/1.3.0/nt51951-overlay-ab
Resolution: Local declaration uses native sequences 201 and 401; legacy sequences remain 200 and 400. Formatter regenerated the lock. Fresh Bootstrap verification remains pending the lane's test-run limit.
