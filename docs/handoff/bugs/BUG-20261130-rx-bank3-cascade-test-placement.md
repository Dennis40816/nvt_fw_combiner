# BUG-20261130-rx-bank3-cascade-test-placement: Partial bank test omits required cascade placement resolution

Status: fixing
Severity: P2
Found: 2026-11-30, Codex (runtime model not exposed), on `feature/1.3.0/rx-bank2` at base `30f51c5cb151b6466e6d2d113186be26b67be949` with the bank2 local patch.
Where: `tests/NvtFwCombiner.ProfileContract.Tests/IcFiles/IcRuleBankReplaceCompilerTests.cs`, `PartialRequest`.
Observed: Both two-chip partial positive rows supply a synthetic local processor with `Placement=null`, although their selected cascade invocation declares `placed-write`.
Expected: Positive requests supply the selected count-resolved placement policy. Missing policy must still fail closed, as required by `IcRulePlacedWriteTests.DeclaredPlacementWithoutHostResolutionFailsClosed` and `IcRuleCompiler.PlacedWrites.cs`.
Evidence: The AB links select the cascade local rules in `profiles/ic-files/ic/nt51950.yaml:955` and `profiles/ic-files/ic/nt51951.yaml:904`. Their invocation placement declarations are in `profiles/ic-files/tools/legacy-combiner.yaml:9039` and `:9385`. The original `PartialRequest` calls `IcRuleBankTestSupport.Processor()` with no policy. One-chip local invocations do not require that policy.
Owner: Codex, lane `nfc-rx-bank3`, local patch in `feature/1.3.0/rx-bank2`.
Resolution: The positive request now resolves its synthetic policy from the selected invocation's declared placement authority, expected count-specific start and length. Added both two-chip missing-policy negative rows. No production placement admission, firmware bytes, or existing expected value changed. Host build, tests and review remain required.
