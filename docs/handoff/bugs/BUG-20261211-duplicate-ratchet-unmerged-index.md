# BUG-20261211-duplicate-ratchet-unmerged-index: An unresolved index counts a source path three times

Status: open
Severity: P2
Found: 2026-12-11, Codex primary (configured model identifier not exposed), while verifying the local NT51951 AB LDC carry-forward at detached c0c95735f5582be7c2a35e3b5aa7477939a20e04.
Where: scripts/dup_ratchet.py, read_sources.
Observed: git ls-files --cached returns all three index stages for each unresolved source path. read_sources reads the same current physical file for every occurrence. With three unresolved C# paths, Polytail reports 1475 files and 6007 duplicated tokens, above the unchanged 5190 baseline.
Expected: The source duplication check measures each current physical source file once. Ordinary patch conflicts should not multiply identical reads, per the duplicate-code ratchet's current-worktree contract.
Evidence: out/dup-base.log reports the PR 907 head at 1469 files and 4474 tokens. git ls-files --unmerged shows three stages for each of the two CLI Usage files and BuiltInCanonicalCapabilityPolicy.cs. out/check-dup-unique-paths.py changes only the source inventory to one equal-content entry per path; the existing algorithm then reports 1469 files, 4474 tokens, 22 groups, baseline 5190: ok. Original failure is retained in out/check-polytail_check.log and out/dup-current.log.
Owner: unassigned, repository verifier owner.
Resolution: Not fixed in product tooling. The task forbids Git writes, so the integrating session must mark the conflicts resolved and rerun the canonical check. The unique-path diagnostic is scoped evidence and is not a canonical Polytail pass or a baseline exemption.
