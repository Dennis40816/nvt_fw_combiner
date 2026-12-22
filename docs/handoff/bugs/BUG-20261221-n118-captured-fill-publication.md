# BUG-20261221-n118-captured-fill-publication: Fill override skips captured post-check

Status: fixed
Severity: P2
Found: 2026-12-21, Codex, following the owner's review finding on
feature/1.3.0/n118-fill-default@b0509f8f64baa94063954ee1dea2fe592246a0e0
Where: CanonicalCapabilityCompilerAdapter.CompileAndBindDynamicRoute
Observed: A nondefault fill took a separate adapter branch without the captured
post-compilation IsCurrentPublishedRoute check. If compilation returned no plan
during catalog reload, the final publication check was never reached.
Expected: Captured requests retain the same stale-publication result regardless
of the requested fill, before adopting or returning the adapter result.
Evidence: Scoped source review. The existing reload regression now covers null,
0xFF and 0x00, with the same no-plan adapter result. Execution is blocked by the
frozen IC lock hashes; no red/green runtime result is claimed.
Owner: Codex, feature/1.3.0/n118-fill-default
Resolution: Removed the separate override branch and passed fill through the
existing captured path in the uncommitted patch. The supplied helper reports no
IDE0078 error; its remaining two build errors are receipt/pin failures.
