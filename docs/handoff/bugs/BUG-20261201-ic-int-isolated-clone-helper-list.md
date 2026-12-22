# BUG-20261201-ic-int-isolated-clone-helper-list: Isolated checker fixture omits local helper modules

Status: fixing (local fixture correction; host execution pending)
Severity: P2
Found: 2026-12-01, primary Codex runtime (exact model identifier not exposed), while resolving the P1 merge on feature/1.3.0/ic-switch-int at a450b0195 with MERGE_HEAD 8e1e6c884.
Where: tests/scripts/test_ic_files_structure.py:697; scripts/check_ic_files.py:20.
Observed: The isolated clone fixture copies the checker, formatter and profile-check helper, but omits the integrity, route-declaration, metadata-envelope and disclosure modules that the checker imports directly, together with their local dependencies. The no-site-packages subprocess therefore lacks a self-contained import closure. An inherited external Python path could conceal the missing fixture files instead of proving isolation.
Expected: The isolated clone must contain the checker dependency closure and run successfully without relying on the original checkout, as required by test_checker_and_formatter_work_in_an_isolated_clone_without_site_packages.
Evidence: Static comparison of the fixture copy tuple with the checker's top-level imports. The copy tuple does not contain ic_files_integrity.py, ic_files_route_declarations.py, ic_files_metadata_envelopes.py or ic_files_disclosure.py. Both merge parents contain this fixture omission. The full batch reached this case but failed during canonical scratch creation with PermissionError / WinError 5, as recorded in BUG-20261130-stfacts-test-area-write-denied. Its import-path behavior was therefore not executed; the batch finished with 643 passed and 104 setup errors.
Owner: host / IC checker test fixture.
Resolution: Pending reproduction in the writable canonical test area and a separately scoped fixture correction. The merge resolution does not change the fixture, expected values, firmware facts or production code to conceal this gap.

## nfc-intfix local correction (2026-12-01)

At 253264bfd, the local copy list now includes the seven checker helper modules
and ic_override_fmt.py, imported by the formatter. AST import-closure inspection
finds exactly the same eleven Python modules in the closure and copy list.
No expected values or inventory data changed. Python tests were not started:
the user-level NFC_TEST_AREA_ROOT declaration is missing in this environment.
The host must execute the isolated no-site-packages case in its canonical test area.
