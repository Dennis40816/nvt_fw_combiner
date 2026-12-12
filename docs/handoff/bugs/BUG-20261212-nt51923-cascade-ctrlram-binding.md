# BUG-20261212-nt51923-cascade-ctrlram-binding: One NT51923 cascade annotation spans two allocations

Status: open (data mismatch confirmed by inspection, UI effect traced by review)
Severity: P2
Found: 2026-12-12, Codex (GPT-6), work item 10b at feature/1.3.0/10b-ic-runtime-evidence@a401ed70e
Where: `src/NvtFwCombiner.Application/MemoryLayout/MemoryLayoutProjector.cs:256-272`
Observed: The NT51923 cascade display has one DiffDLM annotation for flash [0x28800, 0x2a000). Both the TP-work and full-flash maps split that span at 0x29400. Neither region matches the annotation.
Expected: Each annotation binds to one distinct CtrlRam allocation. An active DiffDLM prefix may be shorter than that allocation.
Evidence: `profiles/built-in/ctrlram-postbuild-v2/flash-map.json:333-340` declares one region. The blocks in `catalog.json:1627-1642` share a source and the flash-map range override takes their combined extent. `profiles/built-in/nt51923-ctrlram-replace-candidate/families/nt51923-ctrlram-replace.json:511-533` declares two 0xc00 regions. See `CtrlRamV2RouteRegistryTests.EveryCtrlRamTopologyBindsDisplayRegionsOneToOne`.
User effect: after the base is accepted for an NT51923 cascade CtrlRAM replace,
`ReplacePresentationViewModel.Memory.cs:232` asks for the memory display, the projector throws, and
`Memory.cs:243` catches it and marks the CtrlRAM memory preview unavailable. Build admission is unaffected.
Owner: unassigned
Resolution: pending. Work item 10b covers evidence only. `EveryCtrlRamTopologyBindsDisplayRegionsOneToOne`
pins both NT51923 cascade maps in `KnownUnboundMaps` and fails once they bind, so the fix must remove them.
The runtime check in `MemoryLayoutProjector` stays until then.
