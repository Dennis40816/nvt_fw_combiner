// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Conflicting Customized Merge captures are refused before delivery.</summary>
public sealed partial class FirmwareInspectionSnapshotTests
{
    /// <summary>The public execution used by Desktop refuses conflicting captures and preserves identical ones.</summary>
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public async Task GeneralMergeExecutionClassifiesConflictingCaptures(bool build, bool conflict, bool bundle)
    {
        IsolatedBootstrapTestHost host = CreateLoadedHost();
        using var workspace = TempWorkspace.Create("customized-merge-conflict");
        string source = workspace.Write("source.bin", [1, 2]);
        string outputPath = workspace.PathFor("output.bin");
        GeneralAuthoringExperience authoring = CreateConflictingCaptureAuthoring(host, workspace, conflict);
        GeneralAuthoringSessionPreparation prepared = await authoring.PrepareMergeSessionAsync(
            new AuthoringSessionState(ExperienceIds.GeneralMerge), "NT51926",
            GeneralTestDraftFactory.CreateMergeDraft(
                "0x4",
                [
                    GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("first", source, "0", "0", "2"),
                    GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("second", source, "0", "2", "2"),
                ]), TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        AuthoringSlotState first = Assert.Single(accepted.Slots, static slot => slot.DefinitionId == "first");
        AuthoringSlotState second = Assert.Single(accepted.Slots, static slot => slot.DefinitionId == "second");
        Assert.Equal(conflict, first.FileStamp != second.FileStamp);
        byte[] sourceBeforeExecution = await File.ReadAllBytesAsync(source, TestContext.Current.CancellationToken);
        CompositionOutputBundleProposal proposal = (await host.Services.CompositionOutputNaming.PrepareBundleProposalAsync(
            accepted, TestContext.Current.CancellationToken)).Proposal!;
        CompositionOutputConfirmationSummary confirmation = Assert.IsType<CompositionOutputConfirmationSummary>(proposal.Confirmation);
        Assert.Equal(conflict ? [first.FileStamp!.Value.Sha256, second.FileStamp!.Value.Sha256] : [first.FileStamp!.Value.Sha256],
            proposal.Sources.Select(static input => input.Sha256));
        Assert.Equal([first.FileStamp!.Value.Sha256, second.FileStamp!.Value.Sha256],
            confirmation.Inputs.Select(static input => input.Sha256));
        Assert.Equal([2L, 2L], confirmation.Inputs.Select(static input => input.SizeBytes));
        Assert.Equal(confirmation.Inputs.DistinctBy(static input => input.Sha256)
                .Select(static input => (input.BindingId, input.SlotId, input.SourceFileName, input.SizeBytes, input.Sha256)),
            proposal.Sources.Select(static input => (input.BindingId, input.SlotId, input.OriginalFileName, input.Size, input.Sha256)));
        Assert.Equal(accepted.ExactCapability!.CompiledComposition.V2Details.InputContract.SpaceBindings
                .Select(static input => (input.AddressSpaceId, input.SlotId)),
            confirmation.Inputs.Select(static input => (input.BindingId, input.SlotId)));
        CompositionOutputBundleIntent? outputBundle = bundle
            ? proposal.CreateIntent(workspace.Root, "bundle")
            : null;
        byte[] expectedOutput = conflict ? [] : [1, 2, 1, 2];
        string[] expectedIssues = conflict
            ? build
                ? [CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch, GeneralSelectedFileWarningCodes.Changed]
                : [CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch]
            : [];

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await host.Services.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted,
                outputBundle is not null ? new RunDestination.Bundle(outputBundle)
                : build ? new RunDestination.Loose(OutputTarget.FromPath(outputPath)) : new RunDestination.Preview()),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.Equal(!conflict, result.Succeeded);
        Assert.Equal(sourceBeforeExecution, await File.ReadAllBytesAsync(source, TestContext.Current.CancellationToken));
        Assert.Equal(build && !bundle && !conflict, File.Exists(outputPath));
        Assert.Equal(bundle && !conflict, Directory.Exists(workspace.PathFor("bundle")));
        Assert.Equal(conflict ? CompositionExecutionStatus.Failed : CompositionExecutionStatus.Succeeded, result.Status);
        Assert.Equal(expectedIssues, result.Report.Issues.Select(static issue => issue.Code));
        Assert.Equal(expectedOutput, result.OutputBytes.ToArray());
        Assert.Equal(build && !conflict, result.CommittedOutputId is not null);
        // Only a delivered folder has files beside the primary output: its source copies.
        Assert.Equal(bundle && !conflict ? proposal.Sources.Select(static input => ("source", input.Sha256)) : [],
            result.DeliveryArtifacts.Select(static file => (file.Role, file.Sha256)));
    }

    /// <summary>Row order selects the shared capture even when execution visits the second address space first.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SharedSourceKeepsRowOrderForConfirmationAndSpaceOrderForExecution(bool conflict)
    {
        IsolatedBootstrapTestHost host = CreateLoadedHost();
        using var workspace = TempWorkspace.Create("customized-merge-row-order");
        string source = workspace.Write("source.bin", [1, 2]);
        GeneralAuthoringExperience authoring = CreateConflictingCaptureAuthoring(host, workspace, conflict);
        GeneralAuthoringSessionPreparation prepared = await authoring.PrepareMergeSessionAsync(
            new AuthoringSessionState(ExperienceIds.GeneralMerge), "NT51926",
            GeneralTestDraftFactory.CreateMergeDraft("4",
            [
                GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("tail", source, "1", "3", "1"),
                GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("head", source, "0", "0", "1"),
            ]), TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        CompositionOutputBundleProposal proposal = (await host.Services.CompositionOutputNaming.PrepareBundleProposalAsync(
            session, TestContext.Current.CancellationToken)).Proposal!;
        string first = TestSha256.Compute([1, 2]);
        string second = conflict ? TestSha256.Compute([1, 3]) : first;
        Assert.Equal([("tail-input", "source", first), ("head-input", "source", second)],
            proposal.Confirmation!.Inputs.Select(static input => (input.BindingId, input.SlotId, input.Sha256)));
        Assert.Equal(conflict ? [("tail-input", first), ("head-input", second)] : [("tail-input", first)],
            proposal.Sources.Select(static input => (input.BindingId, input.Sha256)));

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await host.Services.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(session, new RunDestination.Bundle(proposal.CreateIntent(workspace.Root, "bundle"))),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.Equal(!conflict, result.Succeeded);
        Assert.Equal(conflict ? ["tail-input"] : ["head-input", "tail-input"],
            result.Report.Inputs.Select(static input => input.AddressSpaceId));
        Assert.All(result.Report.Inputs, input =>
        {
            Assert.Equal(input.AddressSpaceId, input.ArtifactId);
            Assert.Equal(first, input.Sha256);
            Assert.Equal("source.bin", input.OriginalFileName);
        });
        if (conflict)
        {
            Assert.Equal([(CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch, "head-input"),
                (GeneralSelectedFileWarningCodes.Changed, "tail")],
                result.Report.Issues.Select(static issue => (issue.Code, issue.OperationId)));
            Assert.True(result.OutputBytes.IsEmpty);
            Assert.False(Directory.Exists(workspace.PathFor("bundle")));
        }
        else
        {
            Assert.Empty(result.Report.Issues);
            Assert.Equal<byte>([1, 0xFF, 0xFF, 2], result.OutputBytes.ToArray());
            CompositionOutputBundleDeliverySummary bundle = Assert.IsType<CompositionOutputBundleDeliverySummary>(result.Report.BundleDelivery);
            CompositionOutputBundleDeliveredArtifactSummary copy = Assert.Single(bundle.Artifacts, static file => file.Role == "source");
            Assert.Equal("tail-input", copy.BindingId);
            byte[] delivered = await File.ReadAllBytesAsync(Path.Combine(bundle.ResolvedDirectory, copy.DeliveredFileName),
                TestContext.Current.CancellationToken);
            Assert.Equal<byte>([1, 2], delivered);
        }
    }

    /// <summary>The real CLI handler reports the same typed conflict for Preview and Build.</summary>
    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, true, false)]
    [InlineData(false, true, false, true)]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, true)]
    public async Task GeneralMergeCliClassifiesConflictingCaptures(bool build, bool conflict, bool bundle, bool reportRequested)
    {
        IsolatedBootstrapTestHost host = CreateLoadedHost();
        using var workspace = TempWorkspace.Create("customized-merge-cli-conflict");
        string source = workspace.Write("source.bin", [1, 2]);
        string outputPath = workspace.PathFor("output.bin");
        string reportPath = workspace.PathFor("report.json");
        CompositionHostServices services = host.Services;
        CliCompositionServices cli = new(services.CompositionCapabilityExperience, services.SavedRuleAuthoring,
            services.StandardMergeAuthoring, services.AbMergeAuthoring, services.CtrlRamAuthoring,
            CreateConflictingCaptureAuthoring(host, workspace, conflict), services.CompositionOutputNaming,
            services.CompositionExecution, services.ReadVendorOptions);
        string[] deliveryOptions = bundle
            ? ["--bundle-parent", workspace.Root, "--bundle-name", "bundle"]
            : build ? ["--output", outputPath] : [];
        string[] reportOptions = reportRequested ? ["--report", reportPath] : [];
        byte[] expectedSource = conflict ? [1, 3] : [1, 2];
        string[] args =
        [
            build ? "build" : "preview", "--profile", "NT51926", "--size", "0x4",
            "--mapping", $"0+0+2={source}", "--mapping", $"0+2+2={source}",
            .. reportOptions,
            .. deliveryOptions,
        ];
        using StringWriter output = new();
        using StringWriter error = new();

        int exitCode = await MergeCliCommandHandler.RunAsync(cli, services.UserScriptRunPreparation, args, output, error,
            TestContext.Current.CancellationToken);

        Assert.Equal(conflict ? 1 : 0, exitCode);
        Assert.Equal(expectedSource,
            await File.ReadAllBytesAsync(source, TestContext.Current.CancellationToken));
        Assert.Equal(build && !bundle && !conflict, File.Exists(outputPath));
        Assert.Equal(bundle && !conflict, Directory.Exists(workspace.PathFor("bundle")));
        Assert.Equal(conflict, error.GetStringBuilder().Length != 0);
        Assert.Equal(reportRequested, File.Exists(reportPath));
        using JsonDocument? report = reportRequested
            ? JsonDocument.Parse(await File.ReadAllTextAsync(reportPath, TestContext.Current.CancellationToken))
            : null;
        Assert.Contains(conflict ? CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch : "Status: Succeeded",
            conflict ? error.ToString() + report?.RootElement.GetRawText() : output.ToString(), StringComparison.Ordinal);
        Assert.Equal(reportRequested
                ? build
                    ? [CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch, GeneralSelectedFileWarningCodes.Changed]
                    : [CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch]
                : [],
            report?.RootElement.GetProperty("Issues").EnumerateArray().Select(static issue => issue.GetProperty("Code").GetString()) ?? []);
    }

    private static GeneralAuthoringExperience CreateConflictingCaptureAuthoring(
        IsolatedBootstrapTestHost host, TempWorkspace workspace, bool conflict)
    {
        FileContentSnapshotInspector files = new([workspace.Root]);
        int captures = 0;
        DelegatingContentInspector inspector = new(async (path, maximum, token) =>
        {
            SelectedFileContentInspection captured = await files.InspectAsync(path, maximum, token);
            captures++;
            if (conflict && captures == 1)
            {
                _ = workspace.Write("source.bin", [1, 3]);
            }

            return captured;
        });
        return new GeneralAuthoringExperience(
            new BuiltInGeneralAuthoringPlanner(CompositionHostServices.CreateBuiltInFirmwareSource(),
                host.Catalog, host.Canonical.Compiler, host.Canonical.Projection),
            inspector);
    }
}
