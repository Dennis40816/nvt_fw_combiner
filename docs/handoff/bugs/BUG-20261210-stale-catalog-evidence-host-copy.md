# BUG-20261210-stale-catalog-evidence-host-copy: The test copy of the catalog probe keeps deleted files

Status: open
Severity: P3
Found: 2026-12-10, Claude Code (Opus 5.5), while running the full Bootstrap project for the Desay retirement fixes, at feature/1.3.0/desay-off-call-chain@e9bb59c6d44960d3bd98e33e9c6c19916331f150
Where: `tests/NvtFwCombiner.Bootstrap.Tests/NvtFwCombiner.Bootstrap.Tests.csproj`, target `CopyCatalogEvidenceHost`.
Observed: The target copies the CatalogProbe output into `$(OutDir)ceh` with `SkipUnchangedFiles` and never deletes files there. An earlier build had copied `nt51950-ab-merge-desay.json` and `nt51951-ab-merge-desay.json` into the `nt51950-ab-merge` bundle. Later builds no longer produce them, but the `ceh` copy kept them. 45 `PrebuiltProfileCatalogRejectionTests` and `PrebuiltProfileCatalogEquivalenceTests` rows then failed with "AB layout for NT51950 is not one trusted map".
Expected: The `ceh` folder equals the current CatalogProbe output, so the tests check the current build and not leftovers. A clean checkout, as in CI, does not show the failure.
Evidence: In the worktree, the two files in `ceh/profiles/built-in/nt51950-ab-merge/profiles/` were dated 11:10. The CatalogProbe output had no such files. After deleting the two files, a file-list comparison found no other `ceh` file that the CatalogProbe output lacks. The next full Bootstrap run passed 10 of the 45 rows. The other 35 rows then failed for a different reason: the pinned V2 publication digest `da92589a...` no longer matches the retirement branch's publication. The stale files had hidden that failure.
Owner: unassigned. A fix could remove `$(OutDir)ceh` before the copy, or copy with a mirror step.
Resolution: open. The fix lane deleted the two stale files by hand before its final run.
