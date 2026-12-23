// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Reuses the host's production naming and execution implementations with one deterministic clock.</summary>
public sealed partial class IcRuleRouteComparisonTests
{

    internal static async Task<(CompositionOutputBundleProposal Proposal, CompositionRunResult Build,
        CompositionOutputBundleDestinationValidation[] Validations)> PrepareAndExecuteNamingProposalHostAsync(
        CompositionHostServices host, ActiveSessionSnapshot session, CapabilityActionReadinessSnapshot? readiness, FakeClock clock, TempWorkspace workspace, string side)
    {
        AbMergeAuthoringExperience ab = Assert.IsType<AbMergeAuthoringExperience>(host.AbMergeAuthoring);
        // Host factory fixes SystemClock. Bind the same production classes to this host's real publication,
        // persisted-format assessor and processor leases; no reflection or alternative semantic path.
        CompositionOutputNamingExperience naming = new(host.Catalog, clock,
            new FileSystemCompositionArtifactIdentityPolicy(), new FileSystemCompositionOutputBundleDestinationValidator(),
            ab.ResolveTpFirmwareFileName,
            ab.AssessAcceptedFormatAsync);
        CompositionOutputPreparation resolved = naming.ResolveAcceptedOutput(session);
        CompositionOutputBundleProposal synchronous = naming.ResolveAcceptedBundleProposal(session).Proposal!;
        CompositionOutputBundleProposal prepared = (await naming.PrepareBundleProposalAsync(session, TestContext.Current.CancellationToken)).Proposal!;
        DeliveredReportComparison.AssertEqual(JsonSerializer.SerializeToNode(resolved),
            JsonSerializer.SerializeToNode(synchronous.OutputPreparation), "ResolveAcceptedOutput");
        DeliveredReportComparison.AssertEqual(JsonSerializer.SerializeToNode(resolved),
            JsonSerializer.SerializeToNode(prepared.OutputPreparation), "PrepareBundleProposal.Output");
        Assert.Equal(synchronous.FolderName, prepared.FolderName);
        Assert.Equal(synchronous.ResolvedAtUtc, prepared.ResolvedAtUtc);
        DeliveredReportComparison.AssertEqual(JsonSerializer.SerializeToNode(synchronous.Sources),
            JsonSerializer.SerializeToNode(prepared.Sources), "Proposal.Sources");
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

        CompositionRunResult build = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(new AcceptedCompositionExecutionRequest(session, new RunDestination.Bundle(prepared.CreateIntent(directory, prepared.FolderName, additional)), actionReadiness: readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        return (prepared, build, [validation, invalid]);
    }
}
