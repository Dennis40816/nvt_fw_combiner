# BUG-20260926-release-rerun-history-conflict: a failed release cannot be re-proposed from its release branch

Status: fixed (the history audit is retired and release recovery is documented)
Severity: P2
Found: 2026-09-26, Claude Code (commander), on release pull requests #449 and #455
Where: CI job `policy / polytail` ("Require PR head to contain the exact reviewed base"),
`scripts/validate_repository.py` finalized-record history audit
(`_record_changed_in_commits_after` with `diff-tree -m` and
`_is_tree_transparent_containment_merge`), and the release branch model.
Observed: the first 1.1.12 release run stopped after its release pull request #449 had
merged into `main` as `405603dbe`. Fixes were then finalized on `1.1.12` (#454). The next
release pull request from `1.1.12` (#455) failed polytail because its head did not contain
`405603dbe`; merging `main` back into `1.1.12` then failed the history audit, because that
merge touches finalized records against a parent (`405603dbe`) that is not an ancestor of
the tree-equivalent side.
Expected: a release that stops before publication can be corrected and re-proposed from its
release branch without restructuring history.
Workaround (1.1.12): `feature/1.1.12/release-candidate` merges the reviewed pre-finalization
head `ee634de0c` onto `main` (tree-identical), re-finalizes the three review-fix records
there with a new owner attestation, and opens release pull request #456; `1.1.12` is
unchanged.
Owner: 1.1.13 WS-GOV (development and release flow reset). Options to assess: sync `main`
into the release branch before finalizing fixes after a stopped release, or let the audit
accept a merge whose other parent is a tree-equivalent release merge of an ancestor.
Earlier resolution (2026-09-29): partly fixed: G1-B (#469, `8f5223860`) removed the finalized-record history audit, so merging `main` back into a stopped release branch no longer fails. The documented recovery procedure and pre-merge gate remain release workflow cleanup R-4 (proposed for 1.1.14).

Retargeted (2026-09-29): R-4 (with R-6) did not land in 1.1.14 and is deferred to `1.2.6` (board decision 181). The documented recovery procedure and pre-merge gate remain open until that version.

Resolution: closed on 2026-11-29 after source inspection at `a08ba948d`.
Commit `5263fea6d` removes the legacy record validator and its history helpers.
The current entry point is `scripts/validate_repository.py:1928`; it does not run that audit.
`docs/governance/branch-version-and-release-governance.md:123` defines release recovery.
Commit `4b6a72793` added that procedure. Commit `a7f398c0a` updated the no-tag route at line 127.
All three commits are ancestors of this checkout.
Recovery keeps history intact and distinguishes untagged, recoverable tagged and immutable releases.
This closes the deferred procedure in this record. It does not certify all R-4 work.
No release recovery or test was run during this closure.
