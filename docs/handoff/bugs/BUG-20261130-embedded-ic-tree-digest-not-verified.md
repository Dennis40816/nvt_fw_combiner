# BUG-20261130-embedded-ic-tree-digest-not-verified: Capture admitted a false H3 tree digest

Status: fixed
Severity: P1
Found: 2026-11-30, Codex (model not exposed), while implementing nfc-src-gate, at feature/1.3.0/ic-src@040c7fcd10d685473109092c3f4638e6979dcfb4
Where: src/NvtFwCombiner.Infrastructure/IcFiles/BuiltInIcTreeSource.cs:126 (baseline)
Observed: receipt admission checked the TreeDigest syntax, but CaptureCore never recomputed H3 from the captured sources.
Expected: reject a well-formed false digest with both expected and actual values, per the nfc-src-gate owner brief.
Evidence: baseline CaptureCore verifies H1 and lock inventory, then adopts receipt.TreeDigest directly. Static evidence only; no runtime reproduction was authorized.
Owner: nfc-src-gate, feature/1.3.0/ic-src
Resolution: Fixed on the integration branch. The host build and the affected tests pass there.
