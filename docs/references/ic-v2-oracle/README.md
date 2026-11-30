# Frozen V2 oracle

`oracle.json` was captured once from the V2 compiler by the host capture test.
Do not edit it, and do not derive expected products from the IC compiler.

After configuring the repository test area and its `temp` child as `TEMP`, `TMP`
and `TMPDIR`, run from the repository root:

```powershell
dotnet build tests/NvtFwCombiner.Bootstrap.Tests -c Release --no-restore
$env:NFC_WRITE_V2_ORACLE='1'
dotnet test tests/NvtFwCombiner.Bootstrap.Tests -c Release --no-build --filter FullyQualifiedName~IcFrozenV2OracleTests.EveryFrozenSelectionEqualsV2Async
Remove-Item Env:NFC_WRITE_V2_ORACLE
dotnet test tests/NvtFwCombiner.Bootstrap.Tests -c Release --no-build --filter 'FullyQualifiedName~IcFrozenV2OracleTests|FullyQualifiedName~IcRuleRouteComparisonTests|FullyQualifiedName~IcRuleOutputBytesTests|FullyQualifiedName~CanonicalRouteComparisonTests'
```

The generator checks 94 distinct routes, 99 distinct sorted selections, 82 captured
output preparations, and the exact existing 12 `InputsUnavailable` routes before
writing. Without the environment variable, it only compares against the file.
Both capture and comparison must run before removing the V2 capture owner.

The file stores existing neutral operation and validation projections, complete
input/access/naming contracts, promotion/evidence and report identities, and
typed input-preparation facts. Request reconstruction uses the existing IC request
types and their normal compiler admission. Route references are explicitly
synthetic zero-filled data with captured nonzero bytes. Output preparations store
input names, lengths and hashes, never firmware payloads or temporary paths.

This is compiler characterization evidence. It does not promote a route, remove
known projection blockers, replace certified Golden evidence, or certify byte
equality for unavailable inputs. The g.0 baseline and its hashes remain unchanged.

The temporary `IcV2RouteCaptureTests` and `IcFrozenV2OracleTests` still require V2.
The former retains the old mutation coverage; the latter checks the capture
against V2 before deletion. The internal `IcV2OutputCaptureTests` helper captures
recipe and intermediate base-build preparation from actual V2 sessions. These
owners must be migrated or explicitly disposed of by the deletion workstream;
renaming them is not deletion readiness.
The shared `IcResolvedProcessor.Placement` transport also still uses the existing
V2-named policy type and must follow its canonical owner when that owner moves.
