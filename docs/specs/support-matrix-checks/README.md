# Support Matrix check tables

These developer references complement the in-app Support Matrix without changing
workflow support or firmware behavior.

- **Table A**, `table-a-detection.csv`, is a hand-kept inventory of firmware input
  detection mechanisms. Its columns are `Feature, Input, Detection point, Rule,
  Action, Flow, Test`. It has no generator or update switch.
- **Table B**, `table-b-composition-steps.csv` and `.md`, lists the compiled
  operations of every published IC rule route. A test generates it; see
  [Table B](#table-b) below.

## Table A

To add or change a mechanism, edit table A directly: one mechanism per row, every
field quoted, embedded quotes doubled, and LF line endings. Use an existing
`Type.Member` for the detection point, without a file path or line number. Use the
literal `no detection` when a slot, profile or user choice supplies the feature
instead of an input parser. Document the actual rule, action and applicable flow.
Flow abbreviations are SM (Standard Merge), AB (AB Merge), CR (CtrlRAM Replace),
BR (CtrlRAM Replace with Bank Base), and CM (Customized Merge).

A new feature in [customizations.yaml](../../../profiles/ic-files/catalog/customizations.yaml)
needs a table A row. Use the exact catalog feature ID where one exists. The
coverage guard enforces this for every feature whose scopes include `input`.
Other mechanism IDs describe input checks rather than catalog feature switches.

The `Test` field may be empty. Otherwise it contains a Bootstrap.Tests test method
name, or multiple names separated by `;`. Only actual Fact/Theory methods count;
helpers do not. Evidence owned by another test project is left empty rather than
adding cross-project test dependencies. The detection guard reflects over the
Application, Domain, Infrastructure and Profiles assemblies, including private
members. These checks detect stale references and missing input-feature rows;
they do not prove that the prose describes the current implementation correctly.

`NfcInxFooter` has one pending row while the flashcode-slot parser is unavailable.
Only method code `0x0` is supported; other codes must show `not supported`.
The parser must read vendor custom fields, including date fields, but the field
list remains `[]` until the parser change defines it. That change must replace
`no detection` with its real member and fill the field list. No A-code-only output
route is listed.

After obtaining a heavy-work slot and configuring the required test-area
environment, run the new checks and existing catalog-loader tests:

```powershell
dotnet test tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj --filter FullyQualifiedName~SupportMatrixDetectionTableTests
dotnet test tests/NvtFwCombiner.Infrastructure.Tests/NvtFwCombiner.Infrastructure.Tests.csproj --filter FullyQualifiedName~IcFeatureCatalogTests
```

Table A remains read-only during tests, including when table B's
`NFC_UPDATE_CHECK_TABLES=1` environment variable is set.

## Table B

Table B records one row per operation in every published IC rule route selection
visited by `IcRuleRouteComparisonFixture.LoadRoutes()` and compiled by `CaptureTableB`.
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
`Conflict` shows the operation's compiled overlap policy, as the plan validator
applies it. It does not describe how a rule is meant to behave.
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
`SupportMatrixChecksSnapshots.VerifyOrUpdate` owns the update switch and the byte
comparison for table B. Table A does not use it and stays read-only.
