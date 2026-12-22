# BUG-20261201-ic-int-builtin-documents-cache-loss: Built-in JSON inventory lost its memoization

Status: fixed
Severity: P2
Found: 2026-12-01, primary Codex runtime (exact model identifier not exposed), while running the P1 merge checks on feature/1.3.0/ic-switch-int at a450b0195 with MERGE_HEAD 8e1e6c884.
Where: scripts/check_ic_files.py, builtin_documents and dynamic_registrations; tests/scripts/test_ic_files_structure.py:508.
Observed: Both merge parents leave builtin_documents undecorated. In the common base, its decorator was functools.lru_cache(maxsize=1); inserting dynamic_registrations placed that decorator on the new function instead. Two consecutive inventory reads now each read all 110 JSON documents despite returning equal values. The stage range-drift matrix repeatedly consumes this inventory while checking 51 invocations for four parameter combinations.
Expected: Retain the common base's single-process memoization of the canonical built-in inventory, independently of memoization for dynamic registrations.
Evidence: AST inspection at 5204e29bc reports the lru_cache decorator on builtin_documents. HEAD and MERGE_HEAD report it only on dynamic_registrations. A read-count probe wrapping the real checker.read reports first-call JSON reads=110 and second-call JSON reads=110; complete returned values compare equal, but the zero-repeat-read assertion fails. The running pytest case was identified as test_every_reused_builtin_stage_rejects_range_drift[missing-may-write]. This establishes repeated inventory IO as an amplification factor; it does not establish that caching is the sole cause of the end-to-end duration.
Owner: host / IC checker inventory owner.
Resolution: Fixed in the same merge by the host (claude-sonnet-5-5): the lru_cache decorator is back on builtin_documents, and the dynamic registration cache stays.
