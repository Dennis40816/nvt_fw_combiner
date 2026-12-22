# BUG-20261210-static-publication-review-p3: Three P3 items in the once-per-read static route compile (#857)

Status: open
Severity: P3
Found: 2026-12-10, Claude Sonnet 5.5 (PC-NFC), relayed from an independent review of #857, at feature/1.3.0/review-1210-fixes@db1a4792e
Where: `Static.Publication.cs:93-94`, `Static.Publication.cs:98`, `IcStaticCompilationOnceTests.cs:67`
Observed: The review reports three P3 items, not re-checked here.
- A fingerprint check at `Static.Publication.cs:93-94` is dead code.
- A second `Select` at `:98` repeats work.
- `IcStaticCompilationOnceTests.cs:67` compares by reference equality.
Expected: No dead check, one pass over the items, and a test that compares values.
Evidence: Review report of 2026-12-10 (coordinator's run notes); paths as the reviewer cited them.
Owner: PC-NFC, feature/1.3.0/review-1210-fixes
Resolution: Not fixed in this branch.
