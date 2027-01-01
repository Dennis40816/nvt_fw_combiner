# BUG-20270101-empty-bin-inspection: An empty BIN interrupts Merge inspection

Status: fixed locally, execution pending
Severity: P2
Found: 2027-01-01, Codex/GPT-6, tracing audit finding 7 on fix/1.3.x/empty-bin-inspection at 82a3915d90ea
Where: AbMergeAuthoringExperience.ResolveCapturedFormat, StandardMergeAuthoringExperience.RetainStandardTpSvn and ResolveExact, DpcmiMetadataProjector.TryReadCanonicalDpcmi
Observed: A zero-byte TP selected with a valid DP can reach the nonempty FirmwareArtifactPayload constructor before the host returns the slot statuses.
Expected: CompiledInputArtifactInspectionService.InspectLength reports the error on the empty slot and the DP retains its own status.
Evidence: Static trace through InspectFirmwareBatchAsync. The Standard DP request also carries the selected TP path.
Owner: Codex, fix/1.3.x/empty-bin-inspection
Resolution: The accompanying change omits empty metadata captures and preserves the selected bytes for inspection. EmptyTpReportsLengthErrorWithoutBlockingDpAsync and EmptyDpReportsLengthErrorAfterTpVersionSelection await the host run.
