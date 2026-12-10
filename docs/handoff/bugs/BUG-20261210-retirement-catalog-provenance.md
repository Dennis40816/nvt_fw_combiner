# BUG-20261210-retirement-catalog-provenance: Retirement omitted shared AB provenance in a second catalog file

Status: fixed
Severity: P2
Found: 2026-12-10, primary Codex runtime (model not exposed), while validating the retirement patch based on `db1a4792e`.
Where: `scripts/retire_ab_format_routes.py`; `profiles/ic-files/catalog/routes-nt51950-part2.yaml`.
Observed: The generator updated two catalog files but left eight family hash references in the second NT51950 catalog file stale. IC validation failed before individual behavioral tests could run.
Expected: Every reference to the same family/version must retain its canonical content hash, as checked by `scripts/ic_files_route_declarations.py`.
Evidence: The first targeted Python run failed with `Profile provenance differs from V2`. After correction, `check_ic_files.py` exited 0 and the fresh AB layout regression run passed all 12 tests.
Owner: primary Codex runtime; host reviews the local patch.
Resolution: Extend the existing generator's catalog traversal and update only matching family/version hash references. No comparison, layout, selection, plan or expected firmware bytes changed. The broader run started before this correction and is reported separately.

Fixed in: `d62489f21`. Formal publication pin verification in `desay4-diag2` accepted all 94 routes; `desay4-fix1` passed all 858 filtered Bootstrap tests.
