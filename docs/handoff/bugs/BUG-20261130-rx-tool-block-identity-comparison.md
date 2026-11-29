# BUG-20261130-rx-tool-block-identity-comparison: Diagnostic block names are compared as firmware facts

Status: fixing
Severity: P2
Found: 2026-11-30, Codex primary runtime (model identifier unavailable), nfc-rx-bytes2, feature/1.3.0/rx-bytes at 30f51c5cb151b6466e6d2d113186be26b67be949.
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.cs:420
Observed: CompareToolCommandFacts reports diff-record-N versus diff-write-N despite equal ordered source/target ranges; it also omits source length.
Expected: Diagnostic block IDs do not change transfers. Compare source space, offset and length plus target space/range in command order. LegacyCombinerDiffDlmPolicy.cs:325 owns record expansion.
Evidence: Owner-provided rx-bytes-host-0143.txt; the 8 affected count declarations now statically match the built-in catalog's ordered transfer facts.
Owner: nfc-rx-bytes2, feature/1.3.0/rx-bytes
Resolution: Local comparison removes block ID equality and adds source length equality. Positive rename coverage and negative source/target offset/length and missing-block controls were added. Host build/test/review remains required.
