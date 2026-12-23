using System.Security.Cryptography;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Executes the complete reviewed Standard, AB, and CtrlRAM route denominator.</summary>
public sealed class CanonicalFormalRouteRuntimeClosureTests
{
    /// <summary>The policy denominator and honest witness classes remain exact.</summary>
    [Fact]
    public void FormalRouteFixtureCatalogCoversTheExactReviewedDenominator()
    {
        IReadOnlyList<CanonicalFormalRouteRuntimeFixture> fixtures =
            CanonicalFormalRouteRuntimeFixtureCatalog.Create();

        Assert.Equal(9, Infrastructure.Capabilities.BuiltInCanonicalCapabilityPolicy.Load().Routes
            .Count(static route => route.Identity.IcId == "NT51925" && route.Publication.Value == CapabilityPublicationStatus.Candidate));
        Assert.DoesNotContain(fixtures, static fixture => fixture.Policy.Identity.IcId == "NT51925");
        Assert.Equal(73, fixtures.Count);
        Assert.Equal(73, fixtures.Select(static fixture => fixture.RouteId)
            .Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(13, fixtures.Count(static fixture =>
            fixture.Policy.Identity.WorkflowId == ExperienceIds.StandardMerge));
        Assert.Equal(6, fixtures.Count(static fixture =>
            fixture.Policy.Identity.WorkflowId == ExperienceIds.AbMerge));
        Assert.Equal(54, fixtures.Count(static fixture =>
            fixture.Policy.Identity.WorkflowId == ExperienceIds.CtrlRamReplace));
        // The v1.1.4 optional-DP definitions retain Normal Golden cases. Evidence is one decision
        // per route and has no Dummy DP dimension, so the NT51929, NT51919 and NT51932 AB routes
        // bind their Golden cases again. NT51950 AB and NT51951 AB stay ContractOnly.
        Assert.Equal(27, fixtures.Count(static fixture =>
            fixture.PolicyEvidenceClass == CanonicalFormalRuntimePolicyEvidenceClass.DirectGolden));
        Assert.Equal(9, fixtures.Count(static fixture =>
            fixture.PolicyEvidenceClass == CanonicalFormalRuntimePolicyEvidenceClass.ApprovedAlias));
        Assert.Equal(3, fixtures.Count(static fixture =>
            fixture.PolicyEvidenceClass == CanonicalFormalRuntimePolicyEvidenceClass.SyntheticOracle));
        Assert.Equal(34, fixtures.Count(static fixture =>
            fixture.PolicyEvidenceClass == CanonicalFormalRuntimePolicyEvidenceClass.ContractOnly));
    }

    /// <summary>
    /// Product preparation and the shared executor close over every formal route. Extra cases lock
    /// both NT51928 Standard capacities and bounded/generic CtrlRAM topology boundaries.
    /// </summary>
    [Theory(Timeout = 180_000)]
    [InlineData(ExperienceIds.StandardMerge, 13, 14)]
    [InlineData(ExperienceIds.AbMerge, 6, 7)]
    [InlineData(ExperienceIds.CtrlRamReplace, 54, 72)]
    public async Task FormalRoutesPreparePreviewAndBuildWithExactRuntimeIdentityAsync(
        string workflowId,
        int expectedRouteCount,
        int expectedCaseCount)
    {
        using var hostWorkspace = TempWorkspace.Create($"nfc-formal-route-host-{workflowId}");
        (CompositionHostServices host, CanonicalTestContext canonical) =
            await CreateFormatReadyProductHostAsync(hostWorkspace);
        CanonicalFormalRouteRuntimeFixture[] fixtures =
        [
            .. CanonicalFormalRouteRuntimeFixtureCatalog.Create().Where(fixture =>
                fixture.Policy.Identity.WorkflowId == workflowId),
        ];
        int executedCases = 0;
        foreach (CanonicalFormalRouteRuntimeFixture fixture in fixtures)
        {
            using var workspace = TempWorkspace.Create(
                $"nfc-formal-route-{fixture.Policy.Identity.IcId}-{workflowId}");
            IReadOnlyList<CanonicalFormalRouteRuntimeCase> cases =
                CanonicalFormalRouteRuntimeFixtureCatalog.Materialize(
                    fixture,
                    workspace,
                    host);
            Assert.NotEmpty(cases);
            foreach (CanonicalFormalRouteRuntimeCase runtimeCase in cases)
            {
                try
                {
                    AssertWitnessProvenance(runtimeCase);
                    await ExecuteCaseAsync(host, canonical, runtimeCase, workspace);
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException(
                        $"Formal runtime case '{runtimeCase.CaseId}' failed.",
                        exception);
                }
                executedCases++;
            }
        }

        Assert.Equal(expectedRouteCount, fixtures.Length);
        Assert.Equal(expectedCaseCount, executedCases);
    }

    private static async Task ExecuteCaseAsync(
        CompositionHostServices host,
        CanonicalTestContext canonical,
        CanonicalFormalRouteRuntimeCase runtimeCase,
        TempWorkspace workspace)
    {
        var originalInputHashes = runtimeCase.SlotPaths.Values
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(static path => path, HashFile, StringComparer.Ordinal);
        AssertExpectedFirmwareConfigChipCount(runtimeCase);
        ActiveSessionSnapshot accepted = await PrepareAsync(host, canonical, runtimeCase);
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(
            accepted.GetAcceptedCapability(AuthoringDerivedResultKind.Inspection));
        AssertExactIdentity(runtimeCase, accepted, capability);
        AssertCanonicalMemoryProjection(capability, accepted);
        CapabilityActionReadinessSnapshot? readiness = await ResolveReadinessAsync(
            accepted,
            capability,
            TestContext.Current.CancellationToken);
        var processor = new CanonicalFormalRuntimePassThroughProcessor();
        ICompositionExecution execution = CompositionExecutionTestSupport.Create(
            canonical,
            () => new CompositionExternalProcessorLease(1, processor),
            static generation => generation == 1);

        CompositionRunResult preview = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(
                accepted,
                new RunDestination.Preview(),
                actionReadiness: readiness),
            new CompositionRunProgressFeed(),
            TestContext.Current.CancellationToken));
        string outputPath = workspace.PathFor(
            $"outputs/{Sanitize(runtimeCase.CaseId)}.bin");
        CompositionRunResult build = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(
                accepted,
                new RunDestination.Loose(OutputTarget.FromPath(outputPath)),
                actionReadiness: readiness),
            new CompositionRunProgressFeed(),
            TestContext.Current.CancellationToken));

        Assert.True(preview.Succeeded, Failure(runtimeCase, preview));
        Assert.True(build.Succeeded, Failure(runtimeCase, build));
        Assert.Same(capability, preview.ResolvedCapability);
        Assert.Same(capability, build.ResolvedCapability);
        GoldenAssert.AssertEqualsGolden(preview.OutputBytes.ToArray(), build.OutputBytes.ToArray());
        string computedOutputSha256 = Convert.ToHexStringLower(
            SHA256.HashData(preview.OutputBytes.Span));
        Assert.Equal(computedOutputSha256, preview.OutputSha256);
        Assert.Equal(computedOutputSha256, build.OutputSha256);
        Assert.Equal(preview.OutputBytes.Length, preview.OutputSize);
        Assert.Equal(build.OutputBytes.Length, build.OutputSize);
        Assert.Equal(preview.OutputSha256, build.OutputSha256);
        Assert.Equal(preview.OutputSize, build.OutputSize);
        GoldenAssert.AssertEqualsGolden(preview.OutputBytes.ToArray(), File.ReadAllBytes(outputPath));
        Assert.Equal(capability.CompiledComposition.CompilationFingerprint,
            preview.Report.CompilationFingerprint);
        Assert.Equal(preview.Report.CompilationFingerprint, build.Report.CompilationFingerprint);
        AssertOperationsSucceededAndConstrained(preview);
        AssertOperationsSucceededAndConstrained(build);
        int processorOperationCount = capability.CompiledComposition.Plan.OrderedOperations.Count(
            static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        int intermediateProcessorOperationCount = runtimeCase.Fixture.Policy.Identity.WorkflowId == ExperienceIds.AbMerge
            ? canonical.AbMergeAuthoring.CompileIntermediateCapability(accepted).Capability?.CompiledComposition.Plan.OrderedOperations.Count(
                static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor) ?? 0
            : 0;
        Assert.Equal((processorOperationCount * 2) + intermediateProcessorOperationCount, processor.Requests.Count);
        if (runtimeCase.ExpectedResolvedIcCount is { } expectedIcCount)
        {
            Assert.All(processor.Requests, request =>
                Assert.Equal(expectedIcCount, request.ResolvedIcCount));
        }
        else if (runtimeCase.Fixture.Policy.Identity.WorkflowId == ExperienceIds.CtrlRamReplace &&
            (runtimeCase.Fixture.Policy.Identity.IcId is "NT51919" or "NT51929" or "NT51932") &&
            runtimeCase.Fixture.Policy.Identity.MapVariant.Contains("-ab-merge-", StringComparison.Ordinal))
        {
            Assert.All(processor.Requests, static request => Assert.Null(request.ResolvedIcCount));
        }
        if (runtimeCase.Fixture.Policy.Identity.WorkflowId == ExperienceIds.CtrlRamReplace)
        {
            long baseLength = new FileInfo(
                runtimeCase.SlotPaths[CompositionSlotIds.ReplaceBase]).Length;
            Assert.Equal(baseLength, preview.OutputSize);
            Assert.Equal(baseLength, build.OutputSize);
        }
        Assert.All(originalInputHashes, pair => Assert.Equal(pair.Value, HashFile(pair.Key)));
    }

    private static void AssertCanonicalMemoryProjection(
        ResolvedCapability capability,
        ActiveSessionSnapshot accepted)
    {
        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(
            capability,
            accepted,
            capability.CompiledComposition);
        Assert.NotEmpty(layout.AfterSegments);
        Assert.All(layout.AfterSegments, static segment =>
            Assert.Matches("^(slot|region|segment):.+", segment.LogicalCoverageGroupId));
        Assert.Equal(0, layout.AfterSegments[0].Range.Start);
        Assert.Equal(layout.Capacity, layout.AfterSegments[^1].Range.EndExclusive);
        Assert.All(
            layout.AfterSegments.Zip(layout.AfterSegments.Skip(1)),
            static pair => Assert.Equal(pair.First.Range.EndExclusive, pair.Second.Range.Start));
        foreach (CompositionOperation processor in capability.CompiledComposition.Plan.OrderedOperations.Where(
                     operation => operation.Kind == CompositionOperationKind.RunExternalProcessor &&
                         StringComparer.Ordinal.Equals(
                             operation.TargetSpaceId,
                             capability.CompiledComposition.Plan.OutputSpaceId)))
        {
            Assert.All(
                layout.AfterSegments.Where(segment => segment.ContributingOperations.Contains(processor)),
                segment => Assert.Contains(
                    processor.DeclaredWriteRanges,
                    writeRange => writeRange.Overlaps(segment.Range)));
            Assert.All(
                processor.DeclaredWriteRanges,
                writeRange => Assert.Contains(
                    layout.AfterSegments,
                    segment => segment.ContributingOperations.Contains(processor) &&
                        writeRange.Overlaps(segment.Range)));
        }
    }

    private static void AssertExpectedFirmwareConfigChipCount(
        CanonicalFormalRouteRuntimeCase runtimeCase)
    {
        int? expectedChipCount = runtimeCase.ExpectedFirmwareConfigChipCount;
        if (expectedChipCount is null && runtimeCase.ExpectedFirmwareConfigChipCounts is null)
        {
            return;
        }

        string workflowId = runtimeCase.Fixture.Policy.Identity.WorkflowId;
        if (workflowId == ExperienceIds.CtrlRamReplace &&
            runtimeCase.Fixture.Policy.Identity.MapVariant.Contains("-ab-merge-", StringComparison.Ordinal))
        {
            byte[] abBase = File.ReadAllBytes(runtimeCase.SlotPaths[CompositionSlotIds.ReplaceBase]);
            Assert.True(abBase.Length is 0x80000 or 0x100000);
            int bankLength = abBase.Length / 2;
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(
                abBase.AsSpan(0, bankLength), out FirmwareConfigMetadata a));
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(
                abBase.AsSpan(bankLength, bankLength), out FirmwareConfigMetadata b));
            GoldenAssert.AssertValueEqualsGolden(expectedChipCount!.Value, a.ChipNumber);
            GoldenAssert.AssertValueEqualsGolden(expectedChipCount.Value, b.ChipNumber);
            return;
        }
        string[] metadataSlots = workflowId switch
        {
            ExperienceIds.AbMerge =>
            [
                CompositionAddressSpaceIds.TpAInput,
                CompositionAddressSpaceIds.TpBInput,
            ],
            ExperienceIds.CtrlRamReplace => [CompositionSlotIds.ReplaceBase],
            _ => throw new InvalidOperationException(
                $"Runtime chip-count witness is unsupported for '{workflowId}'."),
        };
        Assert.All(metadataSlots, slotId =>
        {
            byte[] bytes = File.ReadAllBytes(runtimeCase.SlotPaths[slotId]);
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(
                bytes,
                out FirmwareConfigMetadata metadata));
            if (runtimeCase.ExpectedFirmwareConfigChipCounts is { } expectedBySlot)
            {
                GoldenAssert.AssertValueEqualsGolden(expectedBySlot[slotId], metadata.ChipNumber);
                return;
            }

            GoldenAssert.AssertValueEqualsGolden(expectedChipCount!.Value, metadata.ChipNumber);
        });
    }

    private static void AssertWitnessProvenance(CanonicalFormalRouteRuntimeCase runtimeCase)
    {
        Assert.NotEmpty(runtimeCase.WitnessProvenance);
        Assert.Equal(
            runtimeCase.SlotPaths.Keys.Order(StringComparer.Ordinal),
            runtimeCase.WitnessProvenance.Select(static witness => witness.SlotId)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal));
        Assert.DoesNotContain(
            runtimeCase.WitnessProvenance,
            static witness =>
                (witness.Kind is CanonicalFormalRuntimeWitnessKind.CanonicalDerived or
                    CanonicalFormalRuntimeWitnessKind.Synthetic) &&
                witness.ParityClaim == CanonicalFormalRuntimeParityClaim.DirectGoldenParity);
        Assert.All(runtimeCase.WitnessProvenance, witness =>
        {
            Assert.Equal(
                CanonicalFormalRuntimeParityClaim.RuntimeContractOnly,
                witness.ParityClaim);
            if (witness.Kind == CanonicalFormalRuntimeWitnessKind.Synthetic)
            {
                Assert.Null(witness.SourceWorkflowId);
                Assert.Null(witness.SourceIcId);
                Assert.Null(witness.SourceCaseId);
                return;
            }

            Assert.False(string.IsNullOrWhiteSpace(witness.SourceWorkflowId));
            Assert.False(string.IsNullOrWhiteSpace(witness.SourceIcId));
            Assert.False(string.IsNullOrWhiteSpace(witness.SourceCaseId));
        });
    }

    private static async Task<ActiveSessionSnapshot> PrepareAsync(
        CompositionHostServices host,
        CanonicalTestContext canonical,
        CanonicalFormalRouteRuntimeCase runtimeCase)
    {
        CapabilityRouteIdentity identity = runtimeCase.Fixture.Policy.Identity;
        if (identity.WorkflowId == ExperienceIds.StandardMerge)
        {
            CompiledAuthoringSessionPreparation prepared = host.StandardMergeAuthoring.PrepareSession(
                new AuthoringSessionState(ExperienceIds.StandardMerge),
                identity.IcId,
                ReadSelectedInputs(runtimeCase.SlotPaths));
            Assert.True(prepared.Succeeded, FormatPreparationFailure(runtimeCase, prepared.Issues));
            return Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
        }
        if (identity.WorkflowId == ExperienceIds.AbMerge)
        {
            string? topologyToken = ResolveAbTopologyToken(host, identity.IcId, runtimeCase.SelectionToken);
            CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
                new AuthoringSessionState(ExperienceIds.AbMerge),
                identity.IcId,
                topologyToken,
                ReadSelectedInputs(runtimeCase.SlotPaths),
                AbMergeDpMode.Normal,
                TestContext.Current.CancellationToken);
            Assert.True(prepared.Succeeded, FormatPreparationFailure(runtimeCase, prepared.Issues));
            return Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
        }

        var bytes = runtimeCase.SlotPaths.ToDictionary(
            static pair => pair.Key,
            static pair => File.ReadAllBytes(pair.Value),
            StringComparer.Ordinal);
        CtrlRamAuthoringSessionPreparation ctrlRam = canonical.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace),
            identity.IcId,
            runtimeCase.SelectionToken!,
            runtimeCase.SlotPaths,
            bytes);
        Assert.True(ctrlRam.Succeeded, FormatPreparationFailure(runtimeCase, ctrlRam.Issues));
        return Assert.IsType<ActiveSessionSnapshot>(ctrlRam.AcceptedSession);
    }

    private static async Task<(CompositionHostServices Host, CanonicalTestContext Canonical)>
        CreateFormatReadyProductHostAsync(TempWorkspace workspace)
    {
        var environment = new ExternalProcessorEnvironmentLoader(
            RepositoryPaths.FromRepositoryRoot("external-tools"));
        CompositionHostServices host = CompositionHostServices.Create(
            environment,
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(),
            configurationPath: workspace.PathFor("event-buffer-format.v1.json"));
        Assert.True((await host.ExternalEnvironmentLoader.LoadToCompletionAsync(
            null,
            TestContext.Current.CancellationToken)).Succeeded);
        CapabilityCatalogReloadResult reload = host.Catalog.Reload(
            TestContext.Current.CancellationToken);
        Assert.True(reload.Succeeded, string.Join("; ", reload.Issues.Select(static issue => issue.Message)));
        IEventBufferFormatConfigurationSession configuration =
            await host.GetEventBufferFormatConfigurationAsync(TestContext.Current.CancellationToken);
        Assert.True((await configuration.SaveAsync(
            configuration.CreateDefaultsDraft(),
            TestContext.Current.CancellationToken)).Succeeded);
        return (host, new CanonicalTestContext(host));
    }

    private static CompiledAuthoringSelectedInput[] ReadSelectedInputs(
        IReadOnlyDictionary<string, string> slotPaths)
    {
        return
        [
            .. slotPaths.Select(static pair => new CompiledAuthoringSelectedInput(
                pair.Key,
                pair.Value,
                File.ReadAllBytes(pair.Value))),
        ];
    }

    private static string? ResolveAbTopologyToken(
        CompositionHostServices host,
        string icId,
        string? requestedCount)
    {
        if (requestedCount is null)
        {
            return null;
        }
        int count = int.Parse(
            requestedCount,
            System.Globalization.CultureInfo.InvariantCulture);
        return host.AbMergeAuthoring.GetTopologyChoices(icId)
            .Single(choice => choice.Selection.ChipCount == 1 ? count == 1 : count > 1)
            .Token;
    }

    private static void AssertExactIdentity(
        CanonicalFormalRouteRuntimeCase runtimeCase,
        ActiveSessionSnapshot accepted,
        ResolvedCapability capability)
    {
        CanonicalCapabilityPolicyRoute policy = runtimeCase.Fixture.Policy;
        Assert.Equal(policy.Identity.RouteId, accepted.SelectedRouteId);
        Assert.Equal(policy.Identity.RouteId, capability.Identity.RouteId);
        Assert.Equal(policy.CapabilityFingerprint, accepted.CapabilityFingerprint);
        Assert.Equal(policy.CapabilityFingerprint, capability.CapabilityFingerprint);
        Assert.Equal(policy.Evidence.Value, capability.Evidence.Value);
        Assert.Equal(policy.Identity.RouteId, capability.Evidence.RouteId);
        Assert.Equal(policy.CapabilityFingerprint, capability.Evidence.CapabilityFingerprint);
        Assert.Equal(runtimeCase.ExpectedMapId,
            capability.CompiledComposition.V2Details.Provenance.PhysicalContext.MapId);
        Assert.False(string.IsNullOrWhiteSpace(
            capability.CompiledComposition.CompilationFingerprint));
        Assert.Equal(capability.CompiledComposition.CompilationFingerprint,
            accepted.CompilationFingerprint);
        Assert.True(accepted.ExecutionAdmitted);
        Assert.True(accepted.HasCurrentInputInspection);
    }

    private static async ValueTask<CapabilityActionReadinessSnapshot?> ResolveReadinessAsync(
        ActiveSessionSnapshot accepted,
        ResolvedCapability capability,
        CancellationToken cancellationToken)
    {
        var request =
            RuntimeDependencyReadinessRequest.FromResolvedCapability(
                capability,
                accepted.AuthoringRevision);
        if (request.Dependencies.Count == 0)
        {
            return null;
        }
        CapabilityActionReadinessSnapshot readiness =
            await CapabilityActionReadinessResolver.RefreshAndResolveAsync(
                CapabilityAdmissionSnapshot.FromResolvedCapability(
                    capability,
                    accepted.AuthoringRevision),
                accepted.InputSlotStatuses.Select(static status =>
                    new CapabilityChildReadiness(
                        status.SlotId,
                        ResolvedChildReadiness.Ready)),
                request,
                ReadyRuntimeDependencyProvider.Instance,
                runtimeDependencyGeneration: 1,
                static generation => generation == 1,
                cancellationToken);
        return CapabilityActionReadinessResolver.RequireRuntimeDependenciesForPreview(readiness);
    }

    private static void AssertOperationsSucceededAndConstrained(CompositionRunResult result)
    {
        Assert.Equal(result.ResolvedCapability!.CompiledComposition.Plan.OrderedOperations.Count,
            result.Report.Operations.Count);
        Assert.All(result.Report.Operations, operation =>
        {
            Assert.Equal(OperationRunStatus.Succeeded, operation.Status);
            if (operation.Kind != CompositionOperationKind.RunExternalProcessor)
            {
                return;
            }
            Assert.NotNull(operation.ProcessorId);
            Assert.NotNull(operation.ToolBindingId);
            Assert.NotEmpty(operation.ProcessorAllowedReadRanges);
            Assert.NotEmpty(operation.ProcessorAllowedWriteRanges);
            Assert.All(operation.ProcessorAllowedReadRanges, range =>
            {
                Assert.InRange(range.Start, 0, result.OutputSize);
                Assert.InRange(range.EndExclusive, 1, result.OutputSize);
            });
            Assert.All(operation.ProcessorAllowedWriteRanges, range =>
            {
                Assert.InRange(range.Start, 0, result.OutputSize);
                Assert.InRange(range.EndExclusive, 1, result.OutputSize);
            });
        });
    }

    private static string FormatPreparationFailure(
        CanonicalFormalRouteRuntimeCase runtimeCase,
        IEnumerable<CompositionIssue> issues)
    {
        return $"{runtimeCase.CaseId}{Environment.NewLine}" +
            string.Join(Environment.NewLine, issues.Select(static issue =>
                $"{issue.Code}: {issue.Message}"));
    }

    private static string Failure(
        CanonicalFormalRouteRuntimeCase runtimeCase,
        CompositionRunResult result)
    {
        return $"{runtimeCase.CaseId}{Environment.NewLine}" +
            CompositionExecutionTestSupport.FormatIssues(result.Report.Issues);
    }

    private static string HashFile(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    private static string Sanitize(string value)
    {
        return string.Concat(value.Select(static character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_'
                ? character
                : '_'));
    }

    private sealed class ReadyRuntimeDependencyProvider : IRuntimeDependencyReadinessProvider
    {
        internal static ReadyRuntimeDependencyProvider Instance { get; } = new();

        public ValueTask<RuntimeDependencyReadinessSnapshot> RefreshAsync(
            RuntimeDependencyReadinessRequest request,
            long generation,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(new RuntimeDependencyReadinessSnapshot(
                request.RouteId,
                request.CapabilityFingerprint,
                request.CompilationFingerprint,
                request.ResolutionToken,
                request.AuthoringRevision,
                generation,
                DateTimeOffset.UnixEpoch,
                request.Dependencies.Select(static dependency =>
                    RuntimeDependencyEntry.Ready(
                        dependency.ProcessorId,
                        dependency.ToolBindingId))));
        }
    }
}

internal enum CanonicalFormalRuntimePolicyEvidenceClass
{
    DirectGolden,
    ApprovedAlias,
    SyntheticOracle,
    ContractOnly,
}

internal sealed record CanonicalFormalRouteRuntimeFixture(
    CanonicalCapabilityPolicyRoute Policy,
    CanonicalFormalRuntimePolicyEvidenceClass PolicyEvidenceClass)
{
    internal string RouteId => Policy.Identity.RouteId;
}

internal sealed record CanonicalFormalRouteRuntimeCase(
    string CaseId,
    CanonicalFormalRouteRuntimeFixture Fixture,
    string ExpectedMapId,
    string? SelectionToken,
    IReadOnlyDictionary<string, string> SlotPaths,
    IReadOnlyList<CanonicalFormalRuntimeWitnessProvenance> WitnessProvenance,
    int? ExpectedFirmwareConfigChipCount = null,
    int? ExpectedResolvedIcCount = null,
    IReadOnlyDictionary<string, int>? ExpectedFirmwareConfigChipCounts = null);

internal enum CanonicalFormalRuntimeWitnessKind
{
    DirectCanonicalInput,
    ApprovedAlias,
    CanonicalDerived,
    Synthetic,
}

internal enum CanonicalFormalRuntimeParityClaim
{
    RuntimeContractOnly,
    DirectGoldenParity,
}

internal sealed record CanonicalFormalRuntimeWitnessProvenance(
    string SlotId,
    CanonicalFormalRuntimeWitnessKind Kind,
    string? SourceWorkflowId,
    string? SourceIcId,
    string? SourceCaseId,
    CanonicalFormalRuntimeParityClaim ParityClaim);

/// <summary>Deterministic constrained processor used only to close the host execution contract.</summary>
internal sealed class CanonicalFormalRuntimePassThroughProcessor : IExternalProcessor
{
    private readonly List<ExternalProcessorRequest> _requests = [];

    internal IReadOnlyList<ExternalProcessorRequest> Requests => _requests;

    public ValueTask<ExternalProcessorResult> TransformAsync(
        ExternalProcessorRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(request);
        if (request.AllowedWriteRanges.Count == 0 ||
            request.AllowedWriteRanges.Any(range =>
                range.Start < 0 || range.EndExclusive > request.InputBytes.Length))
        {
            throw new InvalidOperationException(
                $"Processor authority for '{request.ProcessorId}' is empty or outside its staging image.");
        }
        _requests.Add(request);
        return ValueTask.FromResult(ExternalProcessorResult.Success(request.InputBytes, [], []));
    }
}
