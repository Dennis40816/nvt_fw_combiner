# BUG-20261215-retirement-host-lifetime: Retirement removed shared configuration host coverage

Status: fixed locally and verified
Severity: P2
Found: 2026-12-15, independent Codex reviewer, Task 53c uncommitted retirement patch
Where: tests/NvtFwCombiner.Bootstrap.Tests/EventBufferFormatConfigurationHostTests.cs
Observed: Four shared host lifetime and canonical effect projection tests were removed with the retired V2 bundle cache test because their fixture loaded its family through the old registry.
Expected: Preserve lazy shared initialization, retry, waiter cancellation isolation, storage reload and canonical range projection assertions using the current IC configuration-family provider.
Evidence: CompositionHostServices retains the injected configuration family provider and shared GetEventBufferFormatConfigurationAsync lifetime. No equivalent retained host retry/cancellation tests were found.
Owner: Codex primary integration.
Resolution: Migrate the four fixture loads to the current IC provider, retain existing behavior assertions, and execute the four methods. Remove only the V2 bundle-cache test.

Verification: $NFC_TEST_AREA_ROOT/53c/acceptance-restored.trx:699 passed; four configuration lifetime methods retained.
