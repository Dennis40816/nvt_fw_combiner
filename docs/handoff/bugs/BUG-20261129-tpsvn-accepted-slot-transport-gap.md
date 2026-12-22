# BUG-20261129-tpsvn-accepted-slot-transport-gap: Accepted slots omit decoded TP SVN facts

Status: fixed on `feature/1.3.0/ui-tpsvn`; merge pending
Severity: P2
Found: 2026-11-29, Codex (runtime model not exposed), during nfc-tpsvn implementation, at feature/1.3.0/ui-tpsvn@e02f01df4fd85cffe904693b2aebd01d7b8064bc
Where: src/NvtFwCombiner.Application/Authoring/AuthoringInputSlotInspection.cs; Standard/AB batch display and CtrlRAM preparation
Observed: Display snapshots retain decoded TP SVN observations, but accepted input-slot statuses omit them. A session consumer cannot use the canonical inspection publication to obtain those observations.
Expected: Store read-only typed observations with the accepted inspection; display and consumers forward the same instances, per SPEC.md inspection ownership and the 2026-11-29 transport decision in ADR 0015 agreed with the UI session.
Evidence: Static owner/caller inspection at the base; not executed. The new matrix covers complete decoder values, display identity, CLI preparation, adoption, immutable containers and stale scope rejection.
Owner: nfc-tpsvn, feature/1.3.0/ui-tpsvn
Resolution: Fixed on `feature/1.3.0/ui-tpsvn`, merge pending, through the existing Standard/AB workflow owners after workflow-neutral Application slot inspection, and the CtrlRAM classification owner. Removed displaced batch TP SVN reads. The host test run is recorded in the pull request.
