# BUG-20261130-g2-int2-authority-boundaries: Diagnostic splits become product authority boundaries

Status: fixing
Severity: P2
Found: 2026-11-30, primary Codex session, lane nfc-g2-int2, feature/1.3.0/g2-src@ed9e3b57b.
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonFixture.ProcessorContracts.cs:87 at the base.
Observed: NT51917/NT51927/NT51928 count 2/3 report indexed hostAuthority differences at NF prefix/body boundaries.
Expected: Full source coverage retains canonical product region boundaries; diagnostic sections do not define new authority regions.
Evidence: Read-only declaration analysis of all twelve full-flash/tp-work selections finds empty product-only and IC-only byte sets. The split points are 129040 and, for count 3, 92176. The final backup exists on both sides.
Owner: nfc-g2-int2 primary writer; host owns build, tests and review.
Resolution: Reuse ByteRange.Subtract to project exact staged coverage onto product canonical CtrlRAM regions. Strict neutral comparison and mutation expectations are unchanged. C# verification is pending.
