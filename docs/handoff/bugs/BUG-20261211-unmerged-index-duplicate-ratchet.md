# BUG-20261211-unmerged-index-duplicate-ratchet: Unmerged index stages duplicate working sources in the ratchet

Status: open
Severity: P3
Found: 2026-12-11, Codex primary, during local N-100 carry-forward at detached c0c95735f
Where: scripts/dup_ratchet.py, read_sources
Observed: After git apply --3way leaves unmerged index stages, git ls-files --cached prints each conflicted C# path three times. read_sources reads the same working file for each entry, and the ratchet reports the file as its own duplicate. Clearing file conflict markers does not clear index stages. The owner explicitly prohibited index writes in this task.
Expected: A working-tree source census counts each physical source path once during a normal conflict-resolution workflow.
Evidence: Raw Polytail reported 6,798 tokens in 24 groups / 1,475 source entries. The immutable HEAD check passed at 4,474 tokens / 22 groups / 1,469 files. A read-only diagnostic deduplicating only the path list produced 4,474 tokens / 22 groups / 1,471 unique working files; four repeated entries came from the two three-stage C# paths.
Owner: unassigned; coordinator
Resolution: No checker or index fix authorized or applied. Raw Polytail remains failed. Coordinator can rerun the unchanged checker after resolving index stages in its authorized integration session.
