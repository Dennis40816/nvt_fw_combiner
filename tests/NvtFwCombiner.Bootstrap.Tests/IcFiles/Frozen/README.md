# Frozen V2 route oracle

Status: schema and deliberately empty group files. The host supplies all measured values.
An empty group is valid authoring JSON but fails the executable 94-route admission check.
This is a V2 migration reference, not independent firmware Golden certification or route promotion.

## Ownership and risk

Reuse `IcRuleRouteComparisonFixture`, `IcRuleComparisonProducts`, `NeutralPlanComparison`,
`IcContractStructuralComparer`, `IcNamingContractComparison`, `MetadataPlanDefinition.ReportProjections`,
and the existing output recipe/preparation/execution helpers. Extend only test capture, persistence and comparison.
Reject a second compiler, byte executor, naming renderer, input recipe interpreter or runtime authority.

The chosen location is this test project directory. The authority policy gives `tests/**` a default R1 floor;
the oracle migration is declared R2 and the host owns independent review. `testdata/**` would have an R3 floor
and is unnecessary for these hash-only reference records. No canonical Golden files or expected bytes change.

## Format

There is one JSON group per IC, schema version 1. Each route occupies one canonical JSON line.
The envelope has a fixed field order; route object keys sort ordinally. Groups, routes and selections sort ordinally.
Operations, command arguments, validation values and all semantically ordered sequences retain their order.
Files use UTF-8 without BOM, LF and a final LF, with at most 400 lines per group.

| Field | Meaning |
| --- | --- |
| `routeId` / `selectionId` | Exact inventory identities; selection includes source, binding, layout and plan. |
| `planFingerprint` | SHA-256 of the neutral operations, memory, naming, report bindings and validations; not a production capability fingerprint. |
| `operationListDigest` | Existing neutral operations, including every processor contract value and write range. |
| `memoryLayoutDigest` | Output address space, all initializers/address spaces and complete public geometry values. |
| `naming` | Existing complete naming-fact projection, including token source, binding, formatting and missing policy. |
| `reportBindings` | Complete typed input/access/context contracts and declared metadata report space/slot projections. |
| `postbuildCommandDigest` | Ordered external operations with complete existing protocol/command and range projections. |
| `validationDigest` | Existing complete, ordered neutral validation projection. |
| `refusals` | One measured engine preflight refusal per missing required immutable input, with all actual issue codes. |
| `output` | Explicit `inputsUnavailable`, or measured full output length/SHA-256 plus an input binding/content digest. |

The structural comparer projects every public derived contract property and a concrete type discriminator.
It never reads source text or private members. Only digests, public contract values and binding IDs persist.
No firmware payload, input/output path, original input filename, machine identity or timestamp is stored.

## Capture and comparison

`IcRuleOutputBytesTests.FrozenOracleGenerator.cs` is excluded from normal compilation.
The host must set `NfcGenerateFrozenOracle=true` and filter `GenerateFrozenOracleAsync`.
Existing files also require `NfcFrozenOracleOverwrite=true`. Without that switch capture fails before compilation.
Both MSBuild and the tool reject CI. Captures finish all compilations/executions before opening baseline files.
See the root `report-nfc-frozen.md` for exact host commands and test-area setup.

Normal tests independently compare frozen data with V2, IC-file plans and IC-file outputs; catalog report bindings
also have a frozen check. No live-product-equality fallback can satisfy an output comparison.
Reader admission rejects missing/extra/duplicate groups, routes, selections, malformed digests and incomplete evidence.
Pure negative tests prove inventory, JSON shape, sequence order, derived fields and every stored component can fail.

## Scope and remaining gates

The inventory is 94 routes / 99 selections: Standard Merge 15, AB Merge 6, CtrlRAM Replace 62,
General Merge 10 and General Replace 1. Existing unavailable-input pins cover twelve routes.
Every other route must compile, execute with the real required processor and match its complete frozen output.
Only already pinned unavailable inputs may produce `inputsUnavailable`; other failures abort capture.

The IC measurement fixture still uses V2 to prepare requests/products. V2 is no longer its expected-value oracle,
but the V2 deletion PR must replace those producers while retaining these frozen values.
Existing compiler boundary, bank-option and mutation tests remain unchanged; this version freezes required-input
preflight negatives, not every authoring permutation exercised by those tests.
Existing General Merge naming differences remain strict failures. Missing IC report bindings fail closed.
Host capture, analyzers, C# tests and independent review remain required; no dotnet command ran in this lane.
See [V2 oracle inventory](V2OracleInventory.md) for source locations and route scope.
