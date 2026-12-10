# BUG-20261203-d3fix-exact-map-declaration-inputs: Exact Standard declaration queries use default optional inputs

Status: fixing (local patch; host verification pending)
Severity: P2
Found: 2026-12-03, primary Codex, during d3fix at feature/1.3.0/ic-d3fix@17535b098
Where: IcBuiltInFirmwareSource.Runtime.MapCompilation.cs:114; ReadDynamicCounterpart
Observed: An explicit declaration-only NT51928 512-KiB map query passes null selected slots to MatchesMapInputSelection. The default selects no LDC, whereas the remaining exact 512-KiB declaration requires LDC, so the query refuses its declared counterpart.
Expected: A read-only exact Standard map query retains that declaration's active slots. Runtime input selection and the AB Normal DP default remain unchanged.
Evidence: NT51928 publication facts and optional group minimum; SelectMapBoundCandidates and MatchesMapInputSelection. The old census failures omit their actual refusal fact, so this identified subcause is not proof of their first failing route.
Owner: d3fix; host owns remaining typed-refusal diagnosis
Resolution: Reuse ProjectActiveInputSlotIds only for exact declaration-only Standard queries with unspecified slots. Add 256/512-KiB plan comparisons and six explicit-map AB default controls. Preserve the sealed exact Available assertion condition while adding route/result diagnostics to the census. No CtrlRAM file changed; host execution remains required.
