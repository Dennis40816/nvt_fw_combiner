# BUG-20261130-ici-chk-comparison-skips: missing facts bypass built-in comparisons

Status: fixed
Severity: P2
Found: 2026-11-30, primary Codex session, implementing the owner's checker review
at `feature/1.3.0/ici-chk@24133f708391f38a9176cb9abca4da2021e87046`.
Where: `scripts/check_ic_files.py`, profile stage/access/bank comparisons.
Observed: Empty staged sources and General Replace mappings pass; staged source
ranges and complete bank instance membership are not compared. Naming root/lock
are omitted and broad test regexes accept unrelated rejection paths.
Expected: Compare complete declared facts with their built-in semantic owners and
assert deterministic fault-specific rejection, per the owner's five P2 notes.
Evidence: Original `in ([], targets)`, empty mapping iteration and
`if "region-instance" in bank` branches; owner-requested mutation tests are added.
Owner: primary Codex session, `feature/1.3.0/ici-chk`; host reviews.
Resolution: The checker gains the missing comparisons through a pure
neighboring module, with a negative test for each. A required staged source is
always refused instead of compared, because no bound profile declares one.
Plan kind is compared for every binding, and aliased region sets keep their
source bank instances. The host ran check_ic_files.py and 233 tests on the
merge with 1.3.0. No data and no expected firmware bytes changed. Source-
envelope, unmatched-binding and metadata completeness gaps stay listed in WS-
IC-FILES-IN.md.
