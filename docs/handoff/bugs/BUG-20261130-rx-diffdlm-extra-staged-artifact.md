# BUG-20261130-rx-diffdlm-extra-staged-artifact: IC rules override firmware-projected DiffDLM with an unnecessary complete artifact

Status: fixing
Severity: P1
Found: 2026-11-30, Codex primary runtime, nfc-rx-bytes3, feature/1.3.0/rx-bytes at dbfb209a4.
Where: profiles/ic-files/tools/legacy-combiner.yaml, cascade invocation pre steps and artifacts.
Observed: Host reports four different bytes at output-image 0x7100 for nt51932-diffdlm-nf-mask-cascade4-20260727. Before-processor image, write ranges and protocol match; the IC plan alone supplies a complete postbuild-diffdlm artifact. The adapter uses that exact file instead of projecting declared blocks from the image.
Expected: Product CtrlRAM runtime profiles declare empty stagedArtifactBindings. StagedFile with an optional artifact ID does not require an artifact; only StagedArtifact requires one. Cascade rules must preserve that product staging behavior.
Evidence: ctrlram-postbuild-v2/catalog.json; the five cascade product profiles; LegacyCombinerPostbuildProcessor.Staging.cs:69; IcRuleCompiler.Processors.cs:38; owner-provided host DBG/DBG2 evidence.
Owner: nfc-rx-bytes3, feature/1.3.0/rx-bytes.
Resolution: Local uncommitted correction removes the extra preparation, workspace and artifact from all 23 cascade invocations and their dependent layouts/rules, including 84 unused slices, three extents and eight fact sets. The other missing NF blocks on NT51919/NT51929/NT51950 are restored from the same product catalog; existing NT51932/NT51951 NF blocks remain unchanged. Formatter/check and check_ic_files.py pass; an offline comparison verifies all ordered transfers and empty staging declarations on 25 count/route combinations. The new compiled-plan regression checks required SourceKind.StagedArtifact IDs rather than optional StagedFile IDs. Host C# build, execution, byte parity and independent review remain pending. Product protocol, Golden expectations and preservation bounds are unchanged.
