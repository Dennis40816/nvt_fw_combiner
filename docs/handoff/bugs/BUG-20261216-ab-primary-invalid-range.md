# BUG-20261216-ab-primary-invalid-range: Primary rejection loses checked fields

Status: fixed locally
Severity: P2
Found: 2026-12-16, primary Codex runtime, at `feature/1.3.0/ui-hex-issues` base `44b6aeaf2`.
Where: `AbMergeFormatAdmission.Assess` and `TryGetDecodedPrimary`.
Observed: `AB_FORMAT_PRIMARY_INVALID` discards the resolved complement relation
and supplies no source location, even when both checked field offsets are known.
Expected: N-28 retains the rejected fields and shows their ranges through the
existing eye action. Missing/unresolved structures have no invented location.
Evidence: `PrimaryDiscoveryFailsClosed` covers complement, short, missing and
ambiguous artifact cases. The existing code returned only `InvalidPrimary()`.
Owner: primary Codex runtime, `feature/1.3.0/ui-hex-issues`.
Resolution: `PrimaryDiscoveryFailsClosed` passed all seven cases; the real
AB host passed both primary-input eye cases in English and Traditional Chinese.
`PrimaryFinding` is reused for the two
fields of the failed declared relation. Keep the original short-circuit order:
only the primary that caused refusal receives evidence; no peer is blamed.
