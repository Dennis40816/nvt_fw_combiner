# BUG-20261201-p1-route-test-admission-fixture: Route tests retain pre-dynamic admission inputs

Status: fixed
Severity: P2
Found: 2026-12-01, primary Codex runtime (model identifier not exposed), P1 extraction from committed 2227d252a onto 257b70d8f.
Where: tests/scripts/test_ic_files_route_declarations.py, sources fixture and provenance negative control.
Observed: The fixture passes four arguments to admit, which now requires registrations. Supplying registrations exposes a second stale assumption: changing the first dynamic route's profile version fails the exact registration gate before the provenance gate that the test asserts.
Expected: The matching source tests must exercise the unchanged precise gates with complete inputs, per the P1 brief and scripts/ic_files_route_declarations.py.
Evidence: The initial focused run fails with TypeError for missing registrations. After supplying the existing dynamic_registrations inventory, 75 cases pass and the profile-version witness fails with No exact V2 dynamic registration instead of Profile provenance differs from V2.
Owner: P1 primary agent, feature/1.3.0/ic-p1-data.
Resolution: Local test-only correction supplies registrations and uses a Standard Merge provenance witness. Checker behavior, assertions, route counts and allowlists are unchanged. The four declaration test files, including all 76 route declaration cases, pass together: 268 passed. This is an uncommitted local patch on the declared base; host retains review authority.
