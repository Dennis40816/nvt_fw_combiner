# BUG-20261210-ab951k-synthetic-dp-admission: Synthetic AB success tests require DP lengths rejected by restored admission

Status: open
Severity: P1
Found: 2026-12-10, Codex, while verifying ab951k on feature/1.3.0/nt51951-overlay-ab
Where: tests/NvtFwCombiner.ProfileContract.Tests/IcFiles/SyntheticAbOverlayTests.cs
Observed: Restoring shared DP sizes makes five existing synthetic success cases fail with InvalidField / dp-ab-input: two SyntheticNt51950RetainsCopiesWithFurthestEndAsync cases (DP lengths 1 and 0x100001), both SyntheticDpLengthIsUnrestrictedAsync cases, and SyntheticDifferingLdcRefusesAtomicallyAsync(address: 80, withDp: True), whose DP is only 81 bytes.
Expected: The ab951k brief explicitly restores base-layout DP admission without loosening AB capacity checks. Invalid DP must receive a typed refusal before overlay execution; valid inputs must retain the independent overlay oracle.
Evidence: ab951k-after-pin1 ProfileContract: 42 passed, 5 failed; all five errors are InvalidField / dp-ab-input. ab951k-final-pin1 geometry: 29 passed, including the three restored AB contracts. The failing synthetic inputs and expectations were left unchanged.
Owner: project owner / host, decision on updating conflicting synthetic cases
Resolution: Open. The brief forbids changing existing expected test values. A request for authority to update these cases remains unanswered; no input bytes, expected output or admission rule was weakened.
