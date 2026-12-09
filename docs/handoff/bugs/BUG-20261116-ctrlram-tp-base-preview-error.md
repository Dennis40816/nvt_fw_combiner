# BUG-20261116-ctrlram-tp-base-preview-error: CtrlRAM Replace preview shows a display error with a TP FW Base and two inputs

Status: open, not reproduced (owner decision 2026-11-28 12:11: record it, keep it open; the owner sends a screenshot the next time it appears)
Severity: P2 (the memory preview only; Build and output bytes are not reported as affected)
Found: 2026-11-16, owner report on the Desktop app.
Where: CtrlRAM Replace screen, memory layout preview (`ReplacePresentationViewModel.HasMemoryLayoutDisplayError` at `c3cc658`. `903ec4eb8`, 2026-11-28 22:02, removed this property when the new output layout panel replaced the preview).
Observed (owner report): with a TP FW Base loaded and two of the three CtrlRAM inputs loaded ("2 / 3 targets selected"), the memory preview showed the orange display error instead of the layout. The report named NT51951 and NT51950 single cases with the Normal and VN inputs.
Expected: the preview shows the accepted memory layout for the TP FW Base and the loaded inputs.
Evidence: the probe results below.
Owner: PC-NFC.
Resolution: none. The probes ran before the new output layout panel. They do not cover that panel.

## What was tried (2026-11-28, on 1.3.0 at `c3cc658`, local probes, not committed)

Bootstrap projection probe: `MemoryLayoutProjector` on the compiled capability, with display regions from `GetDiscoveryDisplayFromAcceptedBase`.

| IC | Topology | Canonical case | Base artifact | CtrlRAM inputs | Result |
| --- | --- | --- | --- | --- | --- |
| NT51923 | single | `nt51923-fw141-single-auto-prj-662-20260717` | `tp-input` | none | stops before projection |
| NT51926 | single | `nt51926-fw200-single-auto-prj-597-20260718` | `tp-input` | none | stops before projection |
| NT51926 | single | `nt51926-fw141-single-auto-prj-747-20260717` | `tp-input` | none | stops before projection |
| NT51927 | single | `nt51927-fw141-single-auto-prj-529-20260717` | `tp-input` | none | stops before projection |
| NT51929 | single | `nt51929-fw200-single-auto-prj-594-20260717` | `tp-input` | none | stops before projection |
| NT51950 | single | `nt51950-fw200-single-auto-prj-676-20260717` | `tp-input` | none | stops before projection |
| NT51951 | single | `nt51951-fw200-single-auto-prj-695-20260718` | `tp-input` | none | stops before projection |
| NT51950 | cascade | `nt51951-fw200-cascade2-auto-prj-599-20260731` | `tp-firmware-input` | none | stops before projection |
| NT51951 | cascade | `nt51951-fw200-cascade2-auto-prj-599-20260731` | `tp-firmware-input` | none | stops before projection |
| NT51951 | single | `nt51951-fw200-single-auto-prj-695-20260718` | `tp-input` | Normal, VN | layout projects, no display error |
| NT51950 | single | `nt51950-fw200-single-auto-prj-676-20260717` | `tp-input` | Normal, VN | layout projects, no display error |
| NT51950 | cascade | `nt51951-fw200-cascade2-auto-prj-599-20260731` | `tp-firmware-input` | Normal, VN | layout projects, no display error |
| NT51951 | cascade | `nt51951-fw200-cascade2-auto-prj-599-20260731` | `tp-firmware-input` | Normal, VN | layout projects, no display error |

- The rows with no input stop at session preparation with "Select at least one CtrlRAM replacement BIN." Without a compiled capability the screen takes the pending path, which cannot show the orange error. So the owner's state is the two-input state.
- The two-input rows match the owner's "2 / 3 targets selected" state. None of them reproduces the error.

A headless UiSmoke probe was also written. It drives `MainWindowViewModel` through CtrlRAM Replace for the two NT51951 and NT51950 single cases: select the IC, single topology, set the TP FW Base, load the Normal and VN inputs, then assert that `HasMemoryLayoutDisplayError` is false.

## Output layout panel evidence (2026-12-10, N-31)

The current production panel was exercised through `ReplaceOutputLayoutTestHost`
and the real slot-selection/inspection path on `fix/1.3.0/ctrlram-tp-layout`,
based on `f12dae6c37c8`. The final regression test's Git blob is
`c88ef80d1b4fb02e70b575c9797b13a6e05ab96d`. No product source changed.

The matrix uses NT51950 and NT51951, each single and cascade, with the same
three canonical cases listed above. Both cascade rows use
`nt51951-fw200-cascade2-auto-prj-599-20260731` / `tp-firmware-input`; single
rows use their IC's `tp-input`. NT51950 cascade retains the existing test's
declared geometry alias and mismatch-dismissal behavior.

`ReplaceSelectionCountLabel` counts non-Base slots with `HasFile`
(`ReplacePresentationViewModel.Selection.cs:89-94,182-185`). There is no
independent target checkbox state. Loading all three or each two-input pair
therefore covers both readings of "2 / 3 targets selected". The following
states each ran for all four IC/topology combinations, Base-first and
inputs-first, in English followed by a change to Traditional Chinese after
loading: 16 observations per row, 112 total.

| Inputs | Selected targets | Notice kind | Observations | Unavailable setter |
| --- | --- | --- | --- | --- |
| none | 0 / 3 | Waiting | 16 | none |
| Normal | 1 / 3 | None | 16 | none |
| Normal, VN | 2 / 3 | None | 16 | none |
| Normal, VN, NF (single) or DiffDLM (cascade) | 3 / 3 | None | 16 | none |
| Normal, NF or DiffDLM | 2 / 3 | None | 16 | none |
| VN, NF or DiffDLM | 2 / 3 | None | 16 | none |
| Normal readable, VN path missing | 2 / 3 | Unavailable | 16 | place 1: InputInspectionOnly |

Readable inputs did not reproduce the reported error: 80 observations had no
notice and 16 had the pending `Waiting` notice. The deliberately nonexistent
VN path reproduced typed `Unavailable` in every IC/topology/load-order/language
combination. `BuiltInCtrlRamAuthoringAdapter.cs:107-110` selects input inspection
when a selected path has no bytes; `ReplacePresentationViewModel.Memory.cs:207-211`
then sets `IsUnavailable` at line 209. The test confirms `SourceUnreadable` and
that Build is blocked. Neither projection catch (places 2 and 3) was reached by
an Unavailable cell, and no rejected region/range or projection exception was
found. Temporary first-chance exception tracing from the partial probe was
removed before the final build and successful run.

The notice model still uses `MemoryLayoutUnavailableDetail` ("Preview display
error. This does not block Build; input validation still applies."). The light
captures show the unavailable title with "This input is blocked; review its
status before Build." and an unreadable-input issue. Distinguishing unreadable
input from unavailable geometry remains an owner wording/design question.
There is no product fix or changelog change; the original readable-input report
remains unconfirmed.

The retained regression comprises eight headless theory cases, each reusing
one existing host for seven states. Each state clears inputs through the
existing Home navigation confirmation and asserts no selected files before
loading. Assertions cover context, Base path, selected slots/count, input
health, bilingual notice kind and readable layout coverage.

Verification used only the heavy-work queue runner `rx-narrow.ps1`, four runs:

- `nfcui-n312-1`: locked restore, whitespace and build passed; test deadline
  at 15 minutes, 138 logged passes and three history-startup timeouts, no final
  totals. This partial probe recorded 82 observations.
- `nfcui-n312-2`: whitespace passed; build rejected a redundant nullable cast
  (`IDE0004`) in the new assertion. The cast was removed; tests did not start.
- `nfcui-n312-3`: whitespace and build passed (zero warnings/errors); all eight
  matrix theories passed and all 112 observations completed. The broader filter
  hit its 15-minute deadline with 95 logged passes and two existing tests timing
  out at `ReportControlTestHost.AwaitHistoryReadyAsync:31`, without final totals.
- `nfcui-n312-4`: unchanged build, `-Build` omitted, generated build-output
  `xunit.runner.json` set temporarily to `{"parallelizeTestCollections":false}`:
  **143 total, 143 passed, zero failed/skipped**, in 13.8304 minutes. The filter
  included `CtrlRamTpBaseLayoutTests`, `CtrlRamIssueTests` and
  `ReplaceOutputLayout`. The temporary runner configuration was removed
  afterward. This pass applies to serialized collections; the underlying
  startup timing issue in default-parallel runs was not diagnosed or fixed.

The runner's actual project key is `UiSmoke`, since it adds the project prefix
and suffix itself; no runner script was changed. Full logs are under
`<test area>/ui-n31/nfcui-n312-*`. The full per-cell matrix and run details are
in `<UI run folder>/n31/matrix.md` (local run notes, not in this repo).
`NFC_VISUAL_OUTPUT_DIR` reached the tests: all 16 Unavailable observations have
light 1280x1000 captures under that directory's `png/` child, named
`n31-<ic>-<topology>-normal-vn-unreadable-normal-vn-<order>-<language>.png`.

## Remaining suspect (not verified)

The screen may build the display regions from a different source than the projection probe. It uses `FirmwareInspectionSnapshot.CtrlRamDisplay` (`BuiltInFirmwareInspection.cs`), which reads the regions from the inspection's FW config. It falls back to `ProjectCtrlRamInspectionDisplay` (`BuiltInFirmwareInspection.cs`, called through `FirmwareInspectionSession.cs`), or to the Base-less `GetDiscoveryDisplay` display (`ReplacePresentationViewModel.Memory.cs`). The compiled capability resolves its postbuild profile and chip count from the FW config backup (`BuiltInCtrlRamAuthoringAdapter.Context.cs`). A mismatch between those two sources is the next thing to check.

## Next step

- When the owner sees it again: a screenshot, the IC, the topology, the Common FW version, and which inputs were loaded, in which order.
- Check first whether the new output layout panel can show the same error. The orange error of the old preview no longer exists.
- Then re-run the projection with the inspection-built display regions for that exact state.
