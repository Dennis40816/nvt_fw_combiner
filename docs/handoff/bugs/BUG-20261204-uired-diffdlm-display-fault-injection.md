# BUG-20261204-uired-diffdlm-display-fault-injection: The display failure test injected an admitted DiffDLM extent

Status: fixed
Severity: P2
Found: 2026-12-04, Codex (runtime model identifier unavailable), during uired UI smoke reproduction, at feature/1.3.0/ic-uired@ad6e72ff51c9778503b16754a146170042a731da
Where: tests/NvtFwCombiner.UiSmoke.Tests/CtrlRamMemoryDisplayFailureTests.cs
Observed: Decreasing DiffDLM length by one did not produce Unavailable. MemoryLayoutProjector.SelectPrimaryRegions explicitly admits a positive shorter DiffDLM range sharing its canonical start.
Expected: The fault-injection test must actually break the one-to-one display binding while retaining all original assertions about input health, warning display, and Build readiness.
Evidence: Both original cases failed in uired-pin1. Changing the injected start by one made both cases pass in uired-pin2, including recovery, localization, invalid Base, and mode switching assertions.
Owner: Codex, feature/1.3.0/ic-uired
Resolution: Local uncommitted test correction. Product semantics and all original assertions remain unchanged. No product CtrlRAM regression was demonstrated by these two failures.
