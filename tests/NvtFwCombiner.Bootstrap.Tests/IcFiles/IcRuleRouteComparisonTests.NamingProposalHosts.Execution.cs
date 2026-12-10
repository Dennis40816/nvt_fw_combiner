// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Reuses the host's production naming and execution implementations with one deterministic clock.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    private static async Task<(CompositionOutputBundleProposal Proposal, CompositionRunResult Build,
        CompositionOutputBundleDestinationValidation[] Validations)> ExecuteNamingProposalHostAsync(
        CompositionHostServices host, ActiveSessionSnapshot session, Dictionary<string, string> paths,
        CapabilityActionReadinessSnapshot? readiness, FakeClock clock, TempWorkspace workspace, string side)
    {
        (CompositionOutputBundleProposal prepared, CompositionRunResult build,
            CompositionOutputBundleDestinationValidation[] validations) = await PrepareAndExecuteNamingProposalHostAsync(
                host, session, paths, readiness, clock, workspace, side);
        CompositionOutputPreparation resolved = prepared.OutputPreparation;
        Assert.True(build.Succeeded, CompositionRunReportJson.Serialize(build));
        Assert.Same(session.ExactCapability, build.ResolvedCapability);
        Assert.Equal(resolved.OutputName.FileName, build.OutputFileName);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(resolved.OutputName.OutputNaming, build.Report.OutputNaming, "PreparedNaming.BuildNaming"));
        CompositionOutputBundleDeliverySummary delivered = Assert.IsType<CompositionOutputBundleDeliverySummary>(build.Report.BundleDelivery);
        Assert.Equal(prepared.FolderName, Path.GetFileName(delivered.ResolvedDirectory));
        Assert.Equal(build.OutputBytes.ToArray(), IcRuleGoldenExecutionTests.ReadPath(Path.Combine(delivered.ResolvedDirectory, build.OutputFileName)));
        return (prepared, build, validations);
    }

    internal static async Task<(CompositionOutputBundleProposal Proposal, CompositionRunResult Build,
        CompositionOutputBundleDestinationValidation[] Validations)> PrepareAndExecuteNamingProposalHostAsync(
        CompositionHostServices host, ActiveSessionSnapshot session, Dictionary<string, string> paths,
        CapabilityActionReadinessSnapshot? readiness, FakeClock clock, TempWorkspace workspace, string side)
    {
        AbMergeAuthoringExperience ab = Assert.IsType<AbMergeAuthoringExperience>(host.AbMergeAuthoring);
        // Host factory fixes SystemClock. Bind the same production classes to this host's real publication,
        // persisted-format assessor and processor leases; no reflection or alternative semantic path.
        CompositionOutputNamingExperience naming = new(host.Catalog, clock,
            new FileSystemCompositionArtifactIdentityPolicy(), new FileSystemCompositionOutputBundleDestinationValidator(),
            ab.ResolveTpFirmwareFileName,
            ab.AssessAcceptedFormatAsync);
        CompositionOutputPreparation resolved = naming.ResolveAcceptedOutput(session);
        CompositionOutputBundleProposal synchronous = naming.ResolveAcceptedBundleProposal(session);
        CompositionOutputBundleProposal prepared = await naming.PrepareBundleProposalAsync(session, TestContext.Current.CancellationToken);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(resolved, synchronous.OutputPreparation, "ResolveAcceptedOutput"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(resolved, prepared.OutputPreparation, "PrepareBundleProposal.Output"));
        Assert.Equal(synchronous.FolderName, prepared.FolderName);
        Assert.Equal(synchronous.ResolvedAtUtc, prepared.ResolvedAtUtc);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(synchronous.Sources, prepared.Sources, "Proposal.Sources"));
        Assert.NotNull(prepared.Confirmation);
        Assert.True(await naming.IsProposalCurrentAsync(prepared, TestContext.Current.CancellationToken));
        string? additional = resolved.AdditionalDeliveries is [{ } first, ..] ? first.DeliveryKind : null;
        CompositionOutputBundleDestinationValidation validation = naming.ValidateBundleDestination(
            prepared.CreateIntent(workspace.Root, prepared.FolderName, additional));
        Assert.True(validation.IsValid, string.Join("; ", validation.Issues.Select(static issue => issue.Code)));
        Assert.True(validation.ProtectedInputAliasesChecked);
        CompositionOutputBundleDestinationValidation invalid = naming.ValidateBundleDestination(
            prepared.CreateIntent(workspace.Root, "CON", additional));
        Assert.False(invalid.IsValid);
        CompositionExecutionExperience execution = new(host.Catalog,
            new ProtectedCompositionDestinationProvider(), () =>
            {
                ExternalProcessorEnvironmentLease lease = host.ExternalEnvironment.AcquireCurrent();
                return new CompositionExternalProcessorLease(lease.Generation, lease.Processor);
            }, host.ExternalEnvironment.IsCurrent, clock, ab, new FileContentSnapshotInspector());
        string directory = workspace.PathFor(side);
        _ = Directory.CreateDirectory(directory);

        CompositionRunResult build = await execution.ExecuteAsync(new AcceptedCompositionExecutionRequest(session, paths,
            build: true, actionReadiness: readiness, outputBundle: prepared.CreateIntent(directory, prepared.FolderName, additional)),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);

        return (prepared, build, [validation, invalid]);
    }
}
