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

Owner-approved presentation update (2026-12-16): one finding now retains the
decoded version/complement bytes and their absolute addresses. The declared
source field is `tp-firmware-version`; the related field is its complement,
as required by `FirmwareConfigGeneralParametersContract`. Admission is unchanged.
The shared `IssueListItem.Message` supplies the full list and the existing TP
card's icon tooltip. One eye opens the aligned 16-byte row with two decorations
and two legend entries. Unresolved primary structures retain the affected slot
without inventing values or addresses. Generic pair-resolution and artifact
identity failures keep the previous sentence in the new layout.

Owner search/disposition: reused `AbMergeFormatAdmission` for decoded evidence,
`IssueList` for issue rendering, `IssueHexRangeViewModel` / `HexViewportControl`
for read-only bytes, and `ReportCopyAction` for copying. Extended these owners;
removed the two per-byte finding/eye presentation for this diagnostic. No
parallel issue control, decoder, or admission path was added.

Separate observation, left unchanged: the baseline and updated synthetic-input
captures also show `input.inspection.result-unavailable` and peer cards still
checking while the primary input blocks compilation. This presentation change
does not add an assertion that requires that unrelated behavior.
