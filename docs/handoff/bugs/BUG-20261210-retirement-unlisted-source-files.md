# BUG-20261210-retirement-unlisted-source-files: Builds no longer reject an unlisted file in a source bundle

Status: open
Severity: P2
Found: 2026-12-10, Claude Code (Opus 5.5), while running the Python lanes and the full Bootstrap project for the Desay retirement fixes, at feature/1.3.0/desay-off-call-chain@e9bb59c6d44960d3bd98e33e9c6c19916331f150
Where: `eng/profile-bundle-materializer/NvtFwCombiner.ProfileBundleMaterializer.targets` and `NvtFwCombiner.ProfileBundleTrustIndex.tasks` (`SourceFiles` output), changed in `d62489f217c121c19952c5f115e29f87a9a945a5`.
Observed: The materializer now copies only the files that a bundle manifest lists. Before, it copied every file in the bundle directory, and runtime admission rejected any unlisted file. This change lets the build keep the retained Desay profile files in the `nt51950-ab-merge` source bundle. It also hides every other unlisted file: a stray file in a source bundle no longer fails the build. Two tests fail:
1. `tests/scripts/test_runtime_prebuilt_profile_catalog_build.py::CatalogOutputLifecycleTests::test_clean_incremental_and_failed_generation_never_copy_a_stale_pack` writes `extra.json` into a source bundle and expects the build to fail. The build exits 0.
2. `BuiltInV2StandardMergeRoutingTests.EveryProductionDeploymentMaterializesManifestPinnedEntries` expects the source bundle to be refused for its missing `schemas/` folder. It is refused earlier, with `InvalidDataException: Bundle inventory contains unlisted file 'profiles/nt51950-ab-merge-desay.json'`.
Expected: An unlisted input in a source bundle fails the build, per the comment and assertion at `tests/scripts/test_runtime_prebuilt_profile_catalog_build.py:360-364`. The source bundle is refused only because it is not a runtime root, per `V2StandardMergeGoldenTestSupport.AssertSourceCatalogIsRejected`.
Evidence: `rx-pylanes -Name desay-off -Tag desayfix7py` at e9bb59c6d: pytest 1 failed, 4313 passed, 4 skipped; the failure is assertion `0 == 0` on the `extra.json` build. `rx-narrow -Tag desayfix7base` (build 16:41): the Bootstrap deployment test fails with the exception above.
Owner: unassigned; needs the release owner. Options: move the retained Desay files out of the bundle directory, or keep the full-directory copy and declare an explicit retained-file allowlist that the build checks. The retirement fix lane did not change profiles, the build policy or either test.
Resolution: open.
