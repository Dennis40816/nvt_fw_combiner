# BUG-20261130-swas-runtime-census-stale: Runtime refusal pins predate integrity declarations

Status: suspected
Severity: P2
Found: 2026-11-30, Codex, while implementing nfc-swas on feature/1.3.0/ic-swas@1968602823b14c9a543199b4dfdd7f2470f1e902
Where: tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuntimeSourceTests.cs
Observed: The existing runtime census expects 63 UnknownIntegrity and 31 MissingFact refusals. The merged nfc-swig declarations report 19 supported unknown-integrity routes and 75 routes reaching the incomplete runtime-product boundary. The old per-workflow expected-refusal helper also assumes every Replace route is unknown.
Related inventory pin: BuiltInIcTreeSourceTests.CurrentTreeFitsExplicitRawByteLimits still expects 67 embedded files. The route declarations add 13 catalog files and one schema, yielding an expected inventory of 81. This change-related pin also needs host reconciliation; its expected value was retained.
Related Python pins: test_ic_files_fmt.py expects 60 lock entries; test_ic_tree_receipt.py expects 67 resources; test_ic_files_structure.py expects 60 documents / 5 document types. The new declarations require host reconciliation with 73 entries, 81 resources, and 73 documents / 6 types. These expected values were retained.
Expected: Exact route refusal expectations must reflect admitted declarations without changing firmware or Golden expected bytes.
Evidence: nfc-swig handoff; existing AllPublishedRoutesPinZeroEqualAndNinetyFourRefusedRuntimeProducts and ExpectedRefusal; the added IcRouteDeclarationTests census pins 19/75 but has not been executed. No dotnet or test run was authorized in this lane; the user-level test-area root is missing.
Owner: Host integration
Resolution: Open. Existing expected values were retained under the lane restriction. Host must run the two censuses against the integrated source, reconcile the obsolete test after confirming reasons, and complete the missing runtime products. Neither census is a demonstrated pass.
