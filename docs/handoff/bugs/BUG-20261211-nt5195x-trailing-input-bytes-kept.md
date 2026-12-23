# BUG-20261211-nt5195x-trailing-input-bytes-kept: NT51950/NT51951 keep extra trailing input bytes in the output

Status: fixed
Severity: P2
Found: 2026-12-11, PC-NFC (Claude Opus 5.5) with Codex gpt-6.1-sol, while assessing a general vendor-footer path, at 1.3.0@cf13aedb2 and v1.2.1@0cb57b907
Where: profiles/ic-files/ic/nt51950.yaml and nt51951.yaml (`source-envelope kind: "reference"`, warning-code `DP_NONSTANDARD_SIZE_WARNING`);
profiles/built-in/nt51950-nt51951-standard-merge/profiles/*.json (`sourceEnvelopeBinding`); src/NvtFwCombiner.Infrastructure/Composition/BuiltInCtrlRamRoute.ReferenceLength.cs
(`SelectReferenceTemplates`); src/NvtFwCombiner.Domain/Composition/CompositionEngine.Inputs.cs (unexpected length is only a warning).
Observed: A CtrlRAM Replace base or a Standard Merge DP input that is the flash capacity plus 16 bytes is accepted with only
`DP_NONSTANDARD_SIZE_WARNING`. The output is 16 bytes longer, and its last 16 bytes are the appended input bytes, unchanged. Bytes
[0, original length) equal the build from the original input. A vendor tool can append a 16-byte footer after the full flash image; such a
footer is copied into the output although the content it covers has changed.
Expected: A trailing vendor footer is either recognized and handled, or refused, not copied silently. The general footer path design
(Commander draft nfc-footer-path-1211, pending owner decision) covers this. No accepted contract states the current behavior.
Evidence: Synthetic inputs (Golden input plus the fixed pattern 20 26 12 11 15 30 00 00 01 00 00 00 00 00 00 00), CLI builds through
CliTestHarness.RunAsync, 16 builds, all exit 0. Same result on 1.3.0 and v1.2.1:
- NT51950 CtrlRAM Replace fw2.0.0 single (nt51950-fw200-single-auto-prj-676-20260717): 262144 -> 262160 bytes, last 16 = pattern.
- NT51951 CtrlRAM Replace fw2.0.0 single (nt51951-fw200-single-auto-prj-695-20260718): 524288 -> 524304, last 16 = pattern.
- NT51950 Standard Merge (51950-dp-256k): 262144 -> 262160, last 16 = pattern.
- NT51951 Standard Merge (51951-dp-512k): 524288 -> 524304, last 16 = pattern.
Original-input builds match their Golden or approved hash.
Added 2026-12-22 (N-125, CLI builds with a valid checksum32 footer, on 1.3.0@1599130b6):
- NT51950/NT51951 AB Merge with the footer on DP: 524288 -> 524304 and 1048576 -> 1048592 bytes, last 16 = the DP footer.
- NT51950/NT51951 Standard Merge with a FlashCode as TP, the footer on that TP, and the TP file longer than the DP: 16 more bytes, all
  `0xFF`, and no warning. The output length came from the longest file, footer included.
- NT51928BT Standard Merge with the footer on DP: refused with `standard-merge.dp-length-unsupported`.
Owner: PC-NFC-UI, feature/1.3.x/n125-footer-detect. Not fixed in 1.3.0 by Commander decision (12-11 15:43).
Resolution: Fixed in 1.3.x by N-125 PR1. Standard and AB Merge split a declared footer off every input before the map and the output length
are resolved, so the output equals the build from the original input. A footer with a wrong value, such as the fixed pattern above, is
refused with `input.vendor-footer.value-mismatch`. The CtrlRAM Replace Base was already handled in 1.3.0 by the Base footer path.
Tests: `MergeVendorFooterInputTests`, `Nt51928BtStandardMergeTests`, `FirmwareInspectionSlotTests` (merge input footer).
