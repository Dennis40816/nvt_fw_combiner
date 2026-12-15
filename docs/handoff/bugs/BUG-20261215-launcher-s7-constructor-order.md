# BUG-20261215-launcher-s7-constructor-order: Core repository constructor arguments reversed

Status: fixed
Severity: P1
Found: 2026-12-15, Codex reviewer subagent (inherited parent model), first static review of the uncommitted slice 7 patch on `feature/1.3.0/launcher-s7-repositories@f019dbf73465480750f1ce4f4033a531532b0464`.
Where: `src/NvtFwCombiner.VersionManagement.Infrastructure/VersionManagement/FileSystemInstalledLauncherRepository.cs:15`.
Observed: The draft adapter supplied `PackageLimits` before `PackagePolicy`, incompatible with Core's public constructor. Static review predicts `CS1503`; no compiler was run.
Expected: Core's constructor accepts descriptor, product policy, limits, admission codec, in that order.
Evidence: Core export `src/Nvt.Core/Launcher/Repository/FileSystemInstalledLauncherRepository.cs:25`; first-round adapter SHA-256 `E9CAD13E17532B3E396C5074E351FD93EE46BABE35DECD5C29E7F60D449DAC19`.
Owner: Codex / GPT-6, slice 7 primary writer.
Resolution: Fixed in the local uncommitted patch by putting `PackagePolicy` second and `PackageLimits` third. Second-round static review and caller build/test gates are recorded in `docs/handoff/1.3.0/WS-LAUNCHER-S7.md`; no compile or test pass is claimed.
