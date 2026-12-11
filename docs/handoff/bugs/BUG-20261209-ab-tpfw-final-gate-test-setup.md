# BUG-20261209-ab-tpfw-final-gate-test-setup: final gate retains incompatible test setup

Status: fixed
Severity: P2
Found: 2026-12-09, Codex (original model not recorded in repository evidence; record findings by Claude Opus in PR-B2), during abtpfw4-2 on feature/1.3.0/ab-tpfw-intermediate at 42207bb8b with the Phase 2/4 patch.
Where: AbMergeGoldenRegressionTests.PublicHost, AbMergeCliCommandTests.SelectedFileChanges, AbMergeRuntimeAdmissionTests.TpFirmwareNaming, MergeWorkflowTests.Merge.Ab.
Observed: ten Bootstrap failures and one UI failure: explicit output calls lacked loose-files, the unknown naming request had no compiled bindings, and the loose picker test retained the new bundle default.
Expected: each test reaches its original assertion through the accepted delivery and input contracts.
Evidence: git show 3566f623c053832b5e5280b2e38fda2e1810fce9 -- tests/NvtFwCombiner.Bootstrap.Tests/AbMergeGoldenRegressionTests.PublicHost.cs tests/NvtFwCombiner.Bootstrap.Tests/AbMergeCliCommandTests.SelectedFileChanges.cs tests/NvtFwCombiner.UiSmoke.Tests/MergeWorkflowTests.Merge.Ab.cs adds the explicit loose selectors. Commit 097dbfb1bb constructs unknownRequest with AcceptedSessionExecutionInputs.CreateCompiledBinding in AbMergeRuntimeAdmissionTests.TpFirmwareNaming.cs.
Owner: abtpfw4, feature/1.3.0/ab-tpfw-intermediate.
Resolution: Fixed in 3566f623c053832b5e5280b2e38fda2e1810fce9 and 097dbfb1bb. The existing selected-file refusal, complete byte/hash, unknown-version and picker-cancellation assertions are retained. The named regression tests provide executable verification of the corrected setup.
