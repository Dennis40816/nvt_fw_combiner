# BUG-20261226-processor-result-allocation-flaky: the processor result allocation test failed once in CI

Status: fixing
Severity: P3
Found: 2026-12-26, CI run 51895415948 on nfc#1412 head `a743a76d6c9ec5925cd512a4c6904b45039837d9`,
job `dotnet / test (core)`.
Where: `tests/NvtFwCombiner.Application.Tests/ExternalProcessorResultTests.cs`,
`NvtFwCombiner.Application.Tests.ExternalProcessorResultTests.SuccessCopiesCallerBytesExactlyOnce`.
Observed: the first attempt failed and the bounded retry passed. `dotnet / build-test` then rejected the run
because the test had no bug record.
Expected: the test passes on the first attempt. It measures one `ExternalProcessorResult.Success` call on a
1 MiB input with `GC.GetAllocatedBytesForCurrentThread` and allows 32,768 bytes above the one copy.

Known:

- nfc#1412 changes neither `ExternalProcessorResult` nor this test.
- The test uses the same counter and the same 32,768-byte margin as the test in
  `BUG-20261223-input-normalization-allocation-flaky`, whose cause is still unknown.
- A second full copy would add 1 MiB and would fail every run.

Unknown: which assertion failed, the number of bytes read, and the cause. CI removes the test output of a
first attempt before it uploads the evidence.

Seen again: 2026-12-27, one local full Application test run on the PC. The allocation assertion failed with
1097936 bytes read, 16592 above the limit of 1081344. The test alone then passed 15 of 15 runs and the full
project 5 of 5.

Owner: PC-NFC session.
Resolution: fixing. The test now judges the smallest of four measurements. The limit is unchanged, and a second
full copy still fails every measurement. The root cause of the extra bytes was not found.
