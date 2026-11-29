# BUG-20261130-ici-p2-none-treatment: Standard Merge accepts unsupported none integrity

Status: fixed
Severity: P2
Found: 2026-11-30, primary Codex session, validating independent-review findings at `feature/1.3.0/ici-p1@18d86ab3b`.
Where: `scripts/check_ic_files.py:Tree.check_integrity`.
Observed: `kind: none` satisfies the treatment gate without built-in evidence, even alongside an unknown record.
Expected: Unknown is not none. No current built-in contract authorizes this treatment.
Evidence: The regression initially failed to raise; the corrected checker rejects it with `Standard Merge none lacks built-in evidence`.
Owner: primary Codex session, `feature/1.3.0/ici-p1`.
Resolution: Fixed in the local uncommitted patch; no existing firmware values changed.
