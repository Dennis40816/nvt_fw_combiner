# BUG-20261130-rx-diffdlm-extra-staged-artifact: IC rules override firmware-projected DiffDLM with an unnecessary complete artifact

Status: fixed
Severity: P1
Found: 2026-11-30, Codex primary runtime, nfc-rx-bytes3, feature/1.3.0/rx-bytes at dbfb209a4.
Where: profiles/ic-files/tools/legacy-combiner.yaml, cascade invocation pre steps and artifacts.
Observed: Host reports four different bytes at output-image 0x7100 for nt51932-diffdlm-nf-mask-cascade4-20260727. Before-processor image, write ranges and protocol match; the IC plan alone supplies a complete postbuild-diffdlm artifact. The adapter uses that exact file instead of projecting declared blocks from the image.
Expected: Product CtrlRAM runtime profiles declare empty stagedArtifactBindings. StagedFile with an optional artifact ID does not require an artifact; only StagedArtifact requires one. Cascade rules must preserve that product staging behavior.
Evidence: ctrlram-postbuild-v2/catalog.json; the five cascade product profiles; LegacyCombinerPostbuildProcessor.Staging.cs:69; IcRuleCompiler.Processors.cs:38; owner-provided host DBG/DBG2 evidence.
Owner: nfc-rx-bytes3, feature/1.3.0/rx-bytes.
Resolution: Fixed on the integration branch. The host build and the affected tests pass there.
