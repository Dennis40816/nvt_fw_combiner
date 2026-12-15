# Support Matrix check tables

Table B records one row per operation in every published IC rule route selection
visited by `IcRuleRouteComparisonFixture.LoadRoutes()` and `CompareSelection`.
The generator is `SupportMatrixChecksReportTests` in the Bootstrap test project;
it reuses the existing comparison request builders and the compiled `Plan` hook.
The assembly fixture caches one report capture for the report tests.

The full table is [table-b-composition-steps.csv](table-b-composition-steps.csv).
The [Markdown reading view](table-b-composition-steps.md) contains the same rows,
grouped by IC and then route, with one table per route. Both files are generated
as UTF-8 without a byte order mark, with LF line endings. Do not edit them by hand.

The columns are `IC, Mode, Route, Map, When, Order, Step, Input, From, Target, To,
Rule, Conflict, Source, Test`. Every CSV field, including the header and empty
fields, is quoted. Embedded quotes are doubled.

`When` retains the selection index, IC file, binding, plan, sorted typed facts,
and the declared condition of a matching rule step. This preserves selections
that share a route and map. Conditions are displayed without expanding branches.
`Order`, input and target spaces, byte ranges, and overlap policies come from the
compiled operations. Ranges use half-open byte intervals. Runtime mapping rows
describe the comparison's inputs, so they do not enumerate every possible user
mapping. `Step` shows the operation kind and the source-label suffix.

`Rule` uses `absolute` for `CopyRange`, `replace` for `ReplaceRange`, and
`exclusive` for `ExclusiveMerge`; other kinds keep their operation kind names.
`Conflict` shows the operation's overlap policy. For `replace` and `exclusive`,
it also says `no conflict check`, as required for this report version.
`Source` is the rule YAML path. `Test` is empty until the evidence index is added.
An unavailable plan produces a `BLOCKED` row with its reason, preserving the
selection identity. A plan without operations also produces a `BLOCKED` row.

The snapshot test compares both files byte for byte. Separate completeness tests
compare visited and reported selection identities and check the expected number
of rows for each selection, including blocked selections. The test output prints
selection, route, row, blocked, and per-kind counts; counts are measured during
generation rather than maintained here.

To regenerate, first obtain a heavy-work queue slot. In the current PowerShell
console at the worktree root, load the existing test-area declaration as required
by [CONTRIBUTING.md](../../../CONTRIBUTING.md#fixed-test-area),
then run only the report tests and the canonical route coverage test:

```powershell
$env:NFC_TEST_AREA_ROOT = [Environment]::GetEnvironmentVariable('NFC_TEST_AREA_ROOT', 'User')
$env:TEMP = Join-Path $env:NFC_TEST_AREA_ROOT 'temp'
$env:TMP = $env:TEMP
$env:TMPDIR = $env:TEMP
$filter = 'FullyQualifiedName~SupportMatrixChecksReportTests|FullyQualifiedName~EveryCanonicalRouteHasAnExplicitComparisonOrBlocker'
$env:NFC_UPDATE_CHECK_TABLES = '1'
try {
    dotnet test tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj --filter $filter --logger 'console;verbosity=detailed'
}
finally {
    Remove-Item Env:NFC_UPDATE_CHECK_TABLES
}
dotnet test tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj --filter $filter --logger 'console;verbosity=detailed'
```

Review and commit both generated files with the rule or generator change.
`SupportMatrixChecksSnapshots.VerifyOrUpdate` owns the shared update switch and
byte comparison so a later table A can use the same function.
