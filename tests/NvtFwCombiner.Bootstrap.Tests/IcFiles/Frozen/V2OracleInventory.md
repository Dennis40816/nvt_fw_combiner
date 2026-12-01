# V2 oracle inventory for P4

Scope: the IC migration comparison tests and their shared producers, plus the explicitly requested catalog/baseline entry points.
Paths in the table are under `tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/`.
Route scope refers to the explicit selections in `scripts/ic_files_routes.json`, InlineData or the named test's MemberData;
it does not infer support, IC count or evidence from filenames. Source preparation is distinguished from an expected-value oracle.

| File | Compared value / role | Routes |
| --- | --- | --- |
| [IcRuleRouteComparisonTests.cs](../IcRuleRouteComparisonTests.cs) | Complete neutral plan, validation and naming comparison | All 94 routes / 99 selections. |
| [IcRuleRouteComparisonTests.Products.cs](../IcRuleRouteComparisonTests.Products.cs) | V2 registered/General compile results; shared provider | All callers of the comparison class. |
| [IcRuleRouteComparisonTests.General.cs](../IcRuleRouteComparisonTests.General.cs) | Selected Standard plans and General mappings | Standard 15; General Merge 10; General Replace 1. |
| [IcRuleRouteComparisonTests.CtrlRam.cs](../IcRuleRouteComparisonTests.CtrlRam.cs) | Runtime-reference plans, mappings and processors | All 62 CtrlRAM routes, including declared bank routes. |
| [IcRuleRouteComparisonTests.Banks.cs](../IcRuleRouteComparisonTests.Banks.cs) | AB plans and complete contract projection | All six AB Merge routes; declared perfect-family examples. |
| [IcRuleRouteComparisonTests.BankReplace.cs](../IcRuleRouteComparisonTests.BankReplace.cs) | Bank composition, source identity, validations and tools | Ten AB Replace routes; explicit A/B/Both selections. |
| [IcRuleRouteComparisonTests.CascadeCoverage.cs](../IcRuleRouteComparisonTests.CascadeCoverage.cs) | Source length, IC count, bank and DiffDLM variants | MemberData-selected cascade, bank and DiffDLM routes. |
| [IcRuleRouteComparisonTests.CorrectedFour.cs](../IcRuleRouteComparisonTests.CorrectedFour.cs) | Corrected plans and refused mappings/metadata authority | Explicit corrected-layout rows, AB addends and General Replace. |
| [IcRuleRouteComparisonTests.DpCapacity.cs](../IcRuleRouteComparisonTests.DpCapacity.cs) | DP source capacity plans | MemberData-selected Standard Merge capacity routes. |
| [IcRuleRouteComparisonTests.AbSourceEnvelope.cs](../IcRuleRouteComparisonTests.AbSourceEnvelope.cs) | AB source/reference lengths and refusal behavior | Explicit NT51950/NT51951 AB Merge and bank Replace rows. |
| [IcRuleRouteComparisonTests.SourceEnvelope.cs](../IcRuleRouteComparisonTests.SourceEnvelope.cs) | Standard envelope plans, warnings and refusal codes | Explicit Standard source-envelope rows. |
| [IcRuleRouteComparisonTests.SourceBoundaries.cs](../IcRuleRouteComparisonTests.SourceBoundaries.cs) | Short-reference refusal and absent-DP plans | Explicit partial-family CtrlRAM boundaries; six optional-DP AB selections. |
| [IcRuleRouteComparisonTests.ReferenceEnvelope.cs](../IcRuleRouteComparisonTests.ReferenceEnvelope.cs) | CtrlRAM reference envelopes and gap refusal | Explicit reference-envelope layout rows. |
| [IcRuleRouteComparisonTests.BankReferenceBoundaries.cs](../IcRuleRouteComparisonTests.BankReferenceBoundaries.cs) | Below-capacity bank-reference refusals | MemberData-selected AB Replace layouts and A/B/Both. |
| [IcRuleRouteComparisonTests.EnvelopeCoverage.cs](../IcRuleRouteComparisonTests.EnvelopeCoverage.cs) | Every declared source envelope beyond capacity | Selections with source-envelope declarations across Standard, AB and Replace. |
| [IcRuleRouteComparisonTests.EnvelopeTail.cs](../IcRuleRouteComparisonTests.EnvelopeTail.cs) | Bank envelope-tail preservation against V2 bank plan | Bank Replace envelope callers. |
| [IcRuleRouteComparisonTests.ManifestInvocations.cs](../IcRuleRouteComparisonTests.ManifestInvocations.cs) | Full plan plus independently resolved tool commands | Six partial-family AB Merge selections; four Replace routes x A/B/Both. |
| [IcRuleRouteComparisonTests.OmittedSeedAliases.cs](../IcRuleRouteComparisonTests.OmittedSeedAliases.cs) | Aliased source seeds with and without DP | Explicit NT51929 / NT51951 aliased selections. |
| [IcRuleRouteComparisonTests.Placement.cs](../IcRuleRouteComparisonTests.Placement.cs) | Missing placed-write refusal with retained product policy | Explicit placed-write regression selection. |
| [IcRuleRouteComparisonTests.ProcessorMutations.cs](../IcRuleRouteComparisonTests.ProcessorMutations.cs) | Processor facts and narrowed write-range mutations | Explicit CtrlRAM / AB processor selections. |
| [IcRuleRouteComparisonTests.RuntimeCascade.cs](../IcRuleRouteComparisonTests.RuntimeCascade.cs) | Stage overlap versus retained runtime product policy | Explicit runtime cascade layouts; fixed-replacement negatives. |
| [IcRuleRouteComparisonTests.ValidationContracts.cs](../IcRuleRouteComparisonTests.ValidationContracts.cs) | Full validation projection against assembled V2 plans | AB/bank validation callers and uniform-range mutation rows. |
| [IcRuleRouteComparisonTests.Regression.cs](../IcRuleRouteComparisonTests.Regression.cs) | Non-pass accounting, grouped Standard and General refusals | All-route accounting; explicit LDC, General Merge and General Replace cases. |
| [IcRuleRouteComparisonTests.RegionInstances.cs](../IcRuleRouteComparisonTests.RegionInstances.cs) | Source declaration negative tests; no independent V2 output oracle | Partial-family AB region-instance rows. |
| [IcRuleRouteComparisonTests.BankExecution.cs](../IcRuleRouteComparisonTests.BankExecution.cs) | Shared processor-free execution comparison; own tests use synthetic plans | Bank callers; excludes processor-bearing plans from neutral execution. |
| [IcContractProjection.Comparison.cs](../IcContractProjection.Comparison.cs) | V2 input/access/context/memory and naming expected values | All 99 selection projections. |
| [IcContractProjection.Routes.cs](../IcContractProjection.Routes.cs) | Full projection values and explicit missing-fact/difference pins | All 94 routes / 99 selections; ten General Merge naming cases. |
| [IcContractProjection.ComparerTests.cs](../IcContractProjection.ComparerTests.cs) | Structural comparison and projected contract consumers | Synthetic mutations and retained product cases. |
| [IcContractProjection.NamingTests.cs](../IcContractProjection.NamingTests.cs) | Product naming requirement versus IC naming facts | Fixture-selected naming cases. |
| [IcContractProjection.ViewMutationTests.cs](../IcContractProjection.ViewMutationTests.cs) | Product contract versus read-view mutations | Explicit projected view cases. |
| [IcRuleComparisonProducts.cs](../IcRuleComparisonProducts.cs) | Cached V2 compilations; never an independent oracle | Registered, canonical, General and bank consumers. |
| [IcRuleRouteComparisonFixture.Banks.cs](../IcRuleRouteComparisonFixture.Banks.cs) | V2 bank processor/runtime preparation | Bank comparison callers. |
| [IcRuleRouteComparisonFixture.FullSources.cs](../IcRuleRouteComparisonFixture.FullSources.cs) | V2 full-source preparation | Full-source comparison callers. |
| [IcRuleRouteComparisonFixture.ProcessorContracts.cs](../IcRuleRouteComparisonFixture.ProcessorContracts.cs) | Host/V2 processor policy projection | Routes using the declared processor families. |
| [IcRuleOutputBytesTests.cs](../IcRuleOutputBytesTests.cs) | Frozen g.0 output first; live V2 output fallback/diagnostic | All 94 routes; twelve explicit unavailable-input pins. |
| [IcRuleOutputBytesTests.Preparation.cs](../IcRuleOutputBytesTests.Preparation.cs) | V2 accepted product/authoring preparation; not stored expected data | All recipes with admitted inputs. |
| [IcRuleOutputBytesTests.Compilation.cs](../IcRuleOutputBytesTests.Compilation.cs) | V2 inputs/mappings/processors supply IC compile requests | Applicable recipe selections. |
| [IcRuleOutputBytesTests.Execution.cs](../IcRuleOutputBytesTests.Execution.cs) | Shared Application RuleRun engine / real staged host | V2 and IC plans; complete byte execution. |
| [IcRuleOutputBytesTests.Inputs.cs](../IcRuleOutputBytesTests.Inputs.cs) | Frozen recipe/input hash preparation; V2 intermediate base build | Native, derived and synthetic recipe routes. |
| [IcRuleOutputBytesTests.FixtureBindings.cs](../IcRuleOutputBytesTests.FixtureBindings.cs) | Binding projection tests; no V2 output oracle | NT51950/NT51951 native references and intermediate bases. |
| [IcRuleOutputBytesTests.Diagnostics.cs](../IcRuleOutputBytesTests.Diagnostics.cs) | Synthetic diagnostics and frozen capture hash/length negatives | Synthetic byte values; no V2 expected output. |
| [IcCatalogProductBaseline.cs](../IcCatalogProductBaseline.cs) | Captures live V2 catalog/profile/family/report/default values | All 94 routes, 11 ICs and their declared families. |
| [IcCatalogCompatibilityTests.cs](../IcCatalogCompatibilityTests.cs) | Live product baseline versus IC catalog full values and pins | All 94 routes / 99 selections / 11 ICs. |
| [IcCatalogCompatibilityTests.FrozenSources.cs](../IcCatalogCompatibilityTests.FrozenSources.cs) | Explicit frozen bundle hashes; V2 is actual, not expected | All registered V2 bundle roots. |
| [IcCatalogCompatibilityTests.NegativeComparison.cs](../IcCatalogCompatibilityTests.NegativeComparison.cs) | Mutations of live baseline/projection full values | 22 product property classes; declared IC property mutations. |
| [IcCatalogCompatibilityTests.Admission.cs](../IcCatalogCompatibilityTests.Admission.cs) | Publication/selection/policy negative admission | All-route publication accounting plus explicit invalid declarations. |
| [IcCatalogCompatibilityTests.SelectionPins.cs](../IcCatalogCompatibilityTests.SelectionPins.cs) | Policy route identity and retained unknown-integrity pins | Explicit removed cascade selections. |
| [IcNamingConsumerFixtureTests.cs](../IcNamingConsumerFixtureTests.cs) | V2 and IC compiler results shared by naming consumers | All 99 inventory selections. |
| [IcNamingConsumerTests.cs](../IcNamingConsumerTests.cs) | Product naming consumer expectations | Fixture-selected routes. |
| [IcNamingConsumerTemplateTests.cs](../IcNamingConsumerTemplateTests.cs) | Product template/token consumer comparison | Fixture-selected template cases. |
| [IcNamingConsumerDateTests.cs](../IcNamingConsumerDateTests.cs) | Product date/token consumer comparison | Fixture-selected date cases; no performance threshold. |
| [IcNamingConsumerExecutionTests.cs](../IcNamingConsumerExecutionTests.cs) | Product naming execution as expected consumer | Fixture-selected execution cases. |
| [IcMetadataProjectionComparisonTests.cs](../IcMetadataProjectionComparisonTests.cs) | Normalized V2 family metadata versus IC projections | 158 physical layouts, including layouts outside the 94-route scope. |
| [IcMetadataConsumerFormatTests.cs](../IcMetadataConsumerFormatTests.cs) | Product metadata formatting expected values | Declared metadata consumer cases. |
| [RuleRunServiceParityTests.cs](../RuleRunServiceParityTests.cs) | Existing product RuleRun parity cases | Declared service cases; retain their full reports and byte checks. |
| [IcRuleToolCommandComparisonTests.SourceChecks.cs](../IcRuleToolCommandComparisonTests.SourceChecks.cs) | Host command/source declarations versus IC tool facts | Declared tool invocation source cases. |
| [IcRuleToolCommandComparisonTests.Staging.cs](../IcRuleToolCommandComparisonTests.Staging.cs) | Existing staged command contracts | Declared staging cases. |
| [IcRuleGoldenExecutionTests.Compilation.cs](../IcRuleGoldenExecutionTests.Compilation.cs) | V2 compilation/preparation for certified input execution | Canonical cases selected by the Golden execution suite. |
| [IcRuleGoldenExecutionTests.Execution.cs](../IcRuleGoldenExecutionTests.Execution.cs) | Shared executor for Golden cases | Canonical cases; independent expected artifacts must remain unchanged. |
| [IcRuleGoldenExecutionTests.Inputs.cs](../IcRuleGoldenExecutionTests.Inputs.cs) | V2-backed canonical input preparation | Canonical cases selected by the Golden execution suite. |
| [NeutralPlanComparison.cs](../NeutralPlanComparison.cs) | Canonical inventory currently supplies the same V2 plan to both sides | Static routes; dynamic routes retain explicit runtime-input reasons. |
| [CanonicalRouteComparisonTests.cs](../CanonicalRouteComparisonTests.cs) | Exercises that neutral canonical accounting helper | All canonical routes; not independent byte evidence. |

`tests/NvtFwCombiner.Bootstrap.Tests/CanonicalCatalogSnapshotDigestTests.cs` already has independent literal whole-snapshot
and section hashes/lengths. Its production source is V2-backed, but its expected digest is not computed from that source.
Those existing pins, reload/concurrency checks and expected values remain unchanged.

`scripts/output_baseline.py` captures the actual CLI into a deterministic hash reference and compares captures.
Its recipes declare input provenance/availability; they do not establish independent Golden output certification.
The old output test may use current V2 output when a g.0 output is absent or differs; the new frozen tests never do.

P4 adds frozen checks; it does not delete any of these checks. The later V2 deletion must explicitly migrate all remaining
producers, variant/boundary negatives and out-of-scope metadata consumers. Required-input refusal snapshots do not certify
all possible authoring permutations. Complete approved Golden output checks keep their existing independent artifacts.
