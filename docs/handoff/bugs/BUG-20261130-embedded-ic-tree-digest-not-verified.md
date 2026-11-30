# BUG-20261130-embedded-ic-tree-digest-not-verified: Capture admitted a false H3 tree digest

Status: fixing
Severity: P1
Found: 2026-11-30, Codex (model not exposed), while implementing nfc-src-gate, at feature/1.3.0/ic-src@040c7fcd10d685473109092c3f4638e6979dcfb4
Where: src/NvtFwCombiner.Infrastructure/IcFiles/BuiltInIcTreeSource.cs:126 (baseline)
Observed: receipt admission checked the TreeDigest syntax, but CaptureCore never recomputed H3 from the captured sources.
Expected: reject a well-formed false digest with both expected and actual values, per the nfc-src-gate owner brief.
Evidence: baseline CaptureCore verifies H1 and lock inventory, then adopts receipt.TreeDigest directly. Static evidence only; no runtime reproduction was authorized.
Owner: nfc-src-gate, feature/1.3.0/ic-src
Resolution: local patch computes H3 from the verified in-memory H1 values, using the Python owner's canonical form. Added wrong-digest regressions, a shared cross-language vector and lazy hash-count coverage. Host build, analyzers, tests and trust-owner review remain pending.
