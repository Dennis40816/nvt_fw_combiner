# BUG-20261205-metadata-fallback-notice-publication: Complete metadata fallback notices stop before consumers

Status: fixed
Severity: P2
Found: 2026-12-05, primary Codex (runtime model not exposed), while addressing the fbk1 review at `80b7a15d1`.
Where: `FirmwareMetadataInspectionFormatter.cs`; `CompiledInputArtifactInspectionService.cs`.
Observed: Complete metadata snapshots contain fallback notices, but formatting drops them and no authoring issue list publishes them. TP inspection separately locates again to construct its notice.
Expected: ADR 0076's proposed amendment requires one nonblocking bank/position notice from the existing location result.
Evidence: fbk1 review P2; `fbk2-pin3-Application.txt` passes all 2497 cases, including formatter/BIN notice propagation and three Build-path publication refusals. `fbk2-pin3-Bootstrap.txt` passes both complete Standard authoring notice integrations; each publishes one warning and remains successful.
Owner: fbk2, `feature/1.3.0/ic-cln1`.
Resolution: Local patch at `80b7a15d1` plus the uncommitted fbk2 change carries immutable notices through formatting, BIN inspection and authoring, keeps warning-only admission nonblocking, and reuses the positive-count assessment's decoded metadata. Build passed; host review remains required. Presentation was not modified or visually verified.
