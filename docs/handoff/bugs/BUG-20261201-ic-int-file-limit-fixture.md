# BUG-20261201-ic-int-file-limit-fixture: Per-file boundary fixture exceeds the aggregate tree limit

Status: fixing
Severity: P2
Found: 2026-12-01, primary Codex runtime, nfc-intfix at 253264bfd.
Where: tests/NvtFwCombiner.Infrastructure.Tests/IcFiles/BuiltInIcTreeSourceRefusalTests.cs
Observed: ExactFileLimitReachesHashAdmission returns TreeTooLarge instead of HashMismatch.
Expected: Exercise the inclusive per-file boundary independently of the aggregate limit, retaining both production bounds.
Evidence: Replacing the selected file with 1 MiB totals 4106061 bytes at a450b0195, but 4250556 bytes at 8e1e6c884 and the merge, above 4194304. The P1 parent already contains the fixture/data mismatch.
Owner: IC integration host
Resolution: The local fixture keeps the target and original receipt streams, empties sibling streams, and retains inventory, receipt, expected HashMismatch and all product refusals. Host tests are pending.
