# BUG-20261130-ici-p2-nf-blocks: cascade commands omit catalog NF blocks

Status: fixed
Severity: P2
Found: 2026-11-30, primary Codex session, auditing the owner-delivered NF patch at `feature/1.3.0/ici-p1@18d86ab3b`.
Where: `profiles/ic-files/tools/legacy-combiner.yaml`, cascade merge/CRC commands.
Observed: The patch adds only NT51932 x7 and NT51951 x1 NF blocks. NT51919 x7, NT51929 x7 and NT51950 x1 remain absent, although all five commands declare NF in the built-in catalog.
Expected: Authoring block declarations match the catalog's explicit staged source offset, length and output range.
Evidence: Catalog NF records at lines 1463, 4814, 4979, 5144 and 5307; all 58 cascade command IDs and 96 invocation/command instances inspected. Added-block regression passes for the eight delivered blocks.
Owner: host and primary Codex session, `feature/1.3.0/ici-p1`.
Resolution: p2 applied eight blocks. The owner explicitly authorized the remaining fifteen in lane `nfc-ici-p3`; all NT51919 x7, NT51929 x7 and NT51950 x1 blocks are present in the committed p4 base with matching memory maps, source offsets/lengths, target ranges and order. Both checker modes pass 58 command IDs / 96 instances / 44 NF blocks / 43 layouts and 26 negative controls; both pytest files pass all 121 cases. No missing NF remains. Those corrections are present at the committed p4 base; the current follow-up patch awaits host review. Catalog `diff` versus IC `diff-write-*` representation remains recorded separately with lane `nfc-rx-bytes3`; no DiffDLM workspace or byte-parity change is claimed here.

Current delivery status (2026-11-30): the prior correction is present at base `e913ff16556032fbdc01f4e5043c6bacf45ab293`. See [Current state](../1.3.0/WS-IC-FILES-IN.md#current-state-second-independent-review-corrections-2026-11-30) for the local p4 patch and its scoped gates; this does not claim host integration of p4.
