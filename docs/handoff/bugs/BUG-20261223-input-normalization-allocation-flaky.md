# BUG-20261223-input-normalization-allocation-flaky: the input ownership allocation test failed once in CI

Status: open
Severity: P3
Found: 2026-12-23, CI run 51333365378 on nfc#1355 head `c18b3acaae4fa039b0cfb2da45bdeb81a2782af3`,
job `dotnet / test (core)`.
Where: `tests/NvtFwCombiner.Domain.Tests/Composition/CompositionInputNormalizationOwnershipTests.cs`,
`NvtFwCombiner.Domain.Tests.Composition.CompositionInputNormalizationOwnershipTests.ExactInputNormalizationUsesOneImmutableSnapshot`.
Observed: the first attempt failed and the bounded retry passed. `dotnet / build-test` then rejected the run
because the test had no bug record.
Expected: the test passes on the first attempt. It allows 32,768 bytes, measured with
`GC.GetAllocatedBytesForCurrentThread`, around one `CompositionEngine.Execute` call on a 4 MiB input.

Known:

- nfc#1355 changes no file under `src/NvtFwCombiner.Domain` or `tests/NvtFwCombiner.Domain.Tests`.
- `Execute` reuses an input of exact length without a copy. A copy would add 4 MiB and would fail every run.
- The test warms up once with a 1-byte input, then allocates the 4 MiB input just before it measures.
- The test project targets `net10.0` and keeps the default concurrent GC.
- The .NET runtime bug [dotnet/runtime#134724](https://github.com/dotnet/runtime/issues/134724) makes this
  counter read high without any allocation: a background GC retires allocation contexts and keeps their
  unused part in the count. [dotnet/runtime#134855](https://github.com/dotnet/runtime/pull/134855) fixes it
  in the 12.0 milestone, not in .NET 10. Reports on the issue measure about 7 to 8 KB for each event.
- Local probe, 2026-12-24, Windows, Release, `net10.0`, the same call and measurement, 400 calls per setting:
  - Quiet process: 2,264 bytes every time. This is the normal allocation.
  - While another thread forced background collections: 2,264 to 2,296 bytes. No call passed 32,768.
  - In the same run, a window that only spins and allocates nothing read up to 7,056 bytes, and was not
    zero 21 times in 800. The runtime effect is present here.
  - `GC.Collect()` before each measurement did not remove the effect under that collector.

Unknown:

- The number of bytes the failed attempt read. The value was not published: on a run's first attempt,
  `scrub_ci_test_output` in `scripts/verify.py` removes the test output before the evidence is uploaded,
  and job logs and check annotations do not carry the failure message.
- The cause. The normal allocation is 2,264 bytes, so one runtime event of about 7 to 8 KB stays far under
  the limit. The local probe did not reproduce the failure.

Owner: PC-Worker1 session.
Resolution: open. The limit and the test are unchanged. Next: read the value from a failure in a re-run of a
workflow run, which keeps the failure message, or from a failure on a local machine.
