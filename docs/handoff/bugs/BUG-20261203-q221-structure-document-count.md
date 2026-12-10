# BUG-20261203-q221-structure-document-count: Structure tests retain a stale source document count

Status: open
Severity: P2
Found: 2026-12-03, Codex, during nfc-q221 on feature/1.3.0/q221-minfw at 77e627766 plus the local Q221 patch
Where: tests/scripts/test_ic_files_structure.py:647
Observed: Both test_repository_ic_files_pass_both_engines_without_writes cases expect 74 documents, while both checker engines succeed and report 75.
Expected: The test harness reflects its actual input inventory without weakening semantic checks.
Evidence: The combined Python run reports these two failures. A read-only git ls-tree count at HEAD finds 75 YAML documents in the six checker source directories. git show HEAD:tests/scripts/test_ic_files_structure.py confirms the 74 assertion already exists. Q221 adds no source document.
Owner: host integration
Resolution: Outside Q221; the lane explicitly forbids changing existing expected test values. No count updated and no passing suite claimed.
