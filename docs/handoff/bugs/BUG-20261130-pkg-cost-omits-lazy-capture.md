# BUG-20261130-pkg-cost-omits-lazy-capture: cost samples omit first lazy resource capture

Status: fixing
Severity: P2
Found: 2026-11-30, primary Codex runtime (model identity not exposed), during PR1 tests at `feature/1.3.0/ic-src@eed0a945d0fd49243c68f1ff416e1d845ad8dfd2`.
Where: `tests/NvtFwCombiner.Infrastructure.Tests/IcFiles/BuiltInIcTreeCostTests.cs`, baseline lines 26-28 and 46-48.
Observed: The baseline completes embedded capture before measurement begins and reuses it for every sample. Samples report parse/load allocations and clock ticks, but no capture cost, inventory enumeration or resource read counts.
Expected: Task `nfc-pkg-tests` item 6 requires complete lazy capture exactly once per independent sample, without test-order dependence. Core testing conventions also require machine-independent counts or relative timing.
Evidence: Static baseline inspection; no C# execution was authorized. The existing test already creates a fresh source, so no baseline order dependency was demonstrated.
Owner: primary Codex, `feature/1.3.0/ic-src` test-only patch.
Resolution: Local correction opens real assembly streams through a fresh lazy source for the warm-up and each of seven samples, includes complete capture allocations, asserts one enumeration and one read per resource, and checks that cached access does not read again. Clock measurement was removed. Host build, analyzer checks and filtered tests remain required; this entry is not execution evidence.
