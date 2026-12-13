# BUG-20261212-nt51923-cascade-ctrlram-binding: One NT51923 cascade annotation spans two allocations

Status: fixed in the flash map (2026-12-12). The two family regions are correct.
Severity: P2
Found: 2026-12-12, Codex (GPT-6), work item 10b at feature/1.3.0/10b-ic-runtime-evidence@a401ed70e
Where: `src/NvtFwCombiner.Application/MemoryLayout/MemoryLayoutProjector.cs:256-272`
Observed: The NT51923 cascade display has one DiffDLM annotation for flash [0x28800, 0x2a000). Both the TP-work and full-flash maps split that span at 0x29400. Neither region matches the annotation.
Expected: Each annotation binds to one distinct CtrlRam allocation. An active DiffDLM prefix may be shorter than that allocation.
Evidence: `profiles/built-in/ctrlram-postbuild-v2/flash-map.json:333-340` declares one region. The blocks in `catalog.json:1627-1642` share a source and the flash-map range override takes their combined extent. `profiles/built-in/nt51923-ctrlram-replace-candidate/families/nt51923-ctrlram-replace.json:511-533` declares two 0xc00 regions. See `CtrlRamV2RouteRegistryTests.EveryCtrlRamTopologyBindsDisplayRegionsOneToOne`.
User effect: after the base is accepted for an NT51923 cascade CtrlRAM replace,
`ReplacePresentationViewModel.Memory.cs:232` asks for the memory display, the projector throws, and
`Memory.cs:243` catches it and marks the CtrlRAM memory preview unavailable. Build admission is unaffected.
Owner: PC-Board (PC-Worker1), on PC-Commander's assignment after the owner asked on 2026-12-12 18:40 for a postbuild check
Resolution: the flash map was wrong. The family's two 0xC00 regions are right.
The postbuild check used the cascade-3 golden `nt51923-fw141-cascade3-auto-prj-734-20260717` (AUTO_PRJ-734):
- `inputs/postbuild/nt51923-postbuild-diffdlm.bin` is 10240 bytes: two 0x1400 slots.
  Each slot holds 0xC00 data bytes, then 0x800 bytes of 0xFF.
- Slot 0 starts `38ec0900 0388de00` and slot 1 starts `38ec0900 00000000`.
- The expected output at [0x28800, 0x29400) equals DiffDLM [0x0, 0xC00).
  The expected output at [0x29400, 0x2A000) equals DiffDLM [0x1400, 0x2000).
- One contiguous 0x1800 copy from DiffDLM offset 0 does not match: it would write the slot 0 padding.
- The postbuild catalog already cuts the source this way (`diff-0` at source offset 0, `diff-1` at 5120).

The fix splits the NT51923 `diff` row of `profiles/built-in/ctrlram-postbuild-v2/flash-map.json` into
`diff-0` [0x28800, 0x29400) and `diff-1` [0x29400, 0x2A000). Both rows keep `DiffDLM.bin`, the `diff` tag and
`multi-chip-only`, because the NT51923 generic cascade command writes both blocks for every IC count.
Output bytes do not change: the postbuild blocks, not the display rows, write the image.
`KnownUnboundMaps` is removed, so `EveryCtrlRamTopologyBindsDisplayRegionsOneToOne` now requires every map to bind.
The pinned SHA-256 of `flash-map.json` changes with the file.
The runtime check in `MemoryLayoutProjector` stays. With one annotation per allocation it no longer throws
for NT51923 cascade, so the CtrlRAM memory preview is expected to show again. CI checks the binding.
