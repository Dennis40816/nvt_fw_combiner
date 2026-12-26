# BUG-20261210-ab-tpfw-gate-preload-cancellation: release capture cancels while waiting for preload

Status: suspected
Severity: P3
Found: 2026-12-10, Codex (GPT-6), during abtpfw10-1 at feature/1.3.0/ab-tpfw-intermediate@00a0984aff70ae5e575208d517f1f9e1e58f09f5.
Where: tests/NvtFwCombiner.UiSmoke.Tests/ReleaseExampleScreenshots.cs:83.
Observed: LoadedInputsHaveClosedAndOpenDetailsEvidence for nt51927-3chip-self-20260705 throws TaskCanceledException in the preload wait. UiSmoke completed 58/59; the existing wait uses a 45-second cancellation budget. The failed case took 57 seconds including setup and disposal. Other capture and confirmation cases completed.
Expected: The canonical example should finish preload and render both Details states. A suspected timing failure must remain visible; do not increase a timeout or mark the gate passed without a successful required run.
Evidence: The named theory and CaptureExample wait loop define the case and cancellation site. The abtpfw10-1 test failure identifies that same site; its full runner log is retained in the test area. git diff 658859318 -- src/NvtFwCombiner.Presentation.Avalonia tests/NvtFwCombiner.UiSmoke.Tests/ReleaseExampleScreenshots.cs is empty. That does not prove the failure is pre-existing or environmental.
Owner: PC-NFC, feature/1.3.0/ab-tpfw-intermediate.
Resolution: Suspected; no timeout, UI or test scheduling changes. The final gate reruns after correcting a separately identified new test expectation, retaining this failure record. If cancellation remains, baseline reproduction and preload diagnosis are required before integration.

## 2026-12-26: Preload observation

Cause: `CaptureExample` polled for terminal history and a clear optional status. A failed optional stage remains
retryable in `ShellPreloadSession`, so `HasOptionalStatus` can stay true. A required catalog failure can leave
history pending. Either state can outlast startup and hide the failed assertion behind cancellation.

Correction: Await `MainWindow.StartupWork` directly within the existing 45 seconds, then require successful history
and no optional status before examining the inputs. This applies to all three capture theories. The corrected tests passed locally on 2026-12-26. The original cancellation does not identify a failed stage or establish that startup had finished.
