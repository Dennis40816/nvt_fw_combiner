# Support Matrix check tables

These developer references complement the in-app Support Matrix without changing
workflow support or firmware behavior.

- **Table A**, `table-a-detection.csv`, is a hand-kept inventory of firmware input
  detection mechanisms. Its columns are `Feature, Input, Detection point, Rule,
  Action, Flow, Test`. It has no generator or update switch.
- **Table B** describes compiled merge-rule steps and is generated from the
  canonical IC catalog. Its files and generation checks are delivered separately.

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
