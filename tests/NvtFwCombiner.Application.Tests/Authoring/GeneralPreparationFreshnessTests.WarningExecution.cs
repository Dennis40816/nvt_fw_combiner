// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Accepted General Merge execution and all warning projections share one identity check.</summary>
public sealed partial class GeneralPreparationFreshnessTests
{
    /// <summary>Accept, change and Build preserves the entire baseline output and reports the warning everywhere.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GeneralBuildWarnsAndKeepsCompleteAcceptedOutput(bool unreadable)
    {
        Inspector inspector = new();
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringSessionPreparation prepared = await Experience(new Planner(), inspector)
            .PrepareMergeSessionAsync(session, IcId, Draft(0x4), TestContext.Current.CancellationToken);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        WarningDestinations destinations = new();
        CompositionExecutionExperience execution = WarningExecution(accepted, inspector, destinations);
        CompositionRunResult baseline = await ExecuteWarningBuildAsync(execution, accepted);
        Assert.True(baseline.Succeeded, CompositionRunReportJson.Serialize(baseline));
        Assert.Empty(baseline.Report.Issues);
        AssertCompleteWarningOutput(baseline, SourceBytes);
        inspector.CurrentIdentity = FileStamp.FromBytes([0x99, 0x98, 0x97]);
        inspector.IdentityFailure = unreadable ? new IOException("Synthetic unavailable file.") : null;

        CompositionRunResult changed = await ExecuteWarningBuildAsync(execution, accepted);

        Assert.True(changed.Succeeded, CompositionRunReportJson.Serialize(changed));
        Assert.Equal(baseline.OutputBytes.ToArray(), changed.OutputBytes.ToArray());
        Assert.Equal(baseline.OutputSha256, changed.OutputSha256);
        Assert.Equal(FileStamp.FromBytes(SourceBytes).Sha256, Assert.Single(changed.Report.Inputs).Sha256);
        CompositionIssue warning = Assert.Single(changed.Report.Issues);
        string code = unreadable ? GeneralSelectedFileWarningCodes.Unavailable : GeneralSelectedFileWarningCodes.Changed;
        Assert.Equal(code, warning.Code);
        Assert.Equal(CompositionIssueSeverity.Warning, warning.Severity);
        CompositionIssueSnapshot snapshot = Assert.IsType<CompositionIssueSnapshot>(changed.IssueSnapshot);
        Assert.Equal(new CompositionIssueSnapshotIdentity(accepted.WorkflowId, accepted.SelectedRouteId,
            accepted.AuthoringRevision, accepted.ResolutionToken, CompositionIssueStage.Build, changed.Report.RunId), snapshot.Identity);
        CompositionIssueOccurrence occurrence = Assert.Single(snapshot.Occurrences);
        Assert.Equal(1, snapshot.WarningOccurrenceCount);
        Assert.Equal(MappingId, occurrence.OccurrenceId.Cause.SubjectId);
        Assert.Equal(new CompositionIssueMappingTarget(MappingId), occurrence.NavigationTarget);
        Assert.Same(warning, Assert.IsType<CompositionIssueSelectedFileDetail>(Assert.Single(occurrence.Details)).Issue);
        using JsonDocument json = JsonDocument.Parse(CompositionRunReportJson.Serialize(changed));
        JsonElement serialized = Assert.Single(json.RootElement.GetProperty("Issues").EnumerateArray());
        Assert.Equal(code, serialized.GetProperty("Code").GetString());
        Assert.Equal(warning.Arguments, serialized.GetProperty("Arguments").EnumerateArray().Select(static item => item.GetString()));
        Assert.Equal(2, inspector.IdentityReads);
        Assert.Equal(2, destinations.Builds);
        Assert.Same(accepted, session.CurrentSnapshot);
    }

    /// <summary>Neither preparation nor Preview performs the extra Build-start path check.</summary>
    [Fact]
    public async Task GeneralPreparationAndPreviewDoNotCheckCurrentPathIdentity()
    {
        Inspector inspector = new() { IdentityFailure = new IOException("Must not check in Preview.") };
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringSessionPreparation prepared = await Experience(new Planner(), inspector)
            .PrepareMergeSessionAsync(session, IcId, Draft(0x4), TestContext.Current.CancellationToken);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        CompositionExecutionExperience execution = WarningExecution(accepted, inspector, new WarningDestinations());

        CompositionRunResult preview = await execution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted, new Dictionary<string, string>(), build: false),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);

        Assert.True(preview.Succeeded, CompositionRunReportJson.Serialize(preview));
        AssertCompleteWarningOutput(preview, SourceBytes);
        Assert.Equal(1, inspector.ReadCount);
        Assert.Equal(0, inspector.IdentityReads);
        Assert.Empty(preview.Report.Issues);
        Assert.Empty(Assert.IsType<CompositionIssueSnapshot>(preview.IssueSnapshot).Occurrences);
    }

    /// <summary>A subsequent Build replaces the warning snapshot after the file returns to accepted bytes.</summary>
    [Fact]
    public async Task GeneralBuildAfterRestoreHasNoOldWarning()
    {
        Inspector inspector = new();
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringSessionPreparation prepared = await Experience(new Planner(), inspector)
            .PrepareMergeSessionAsync(session, IcId, Draft(0x4), TestContext.Current.CancellationToken);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        CompositionExecutionExperience execution = WarningExecution(accepted, inspector, new WarningDestinations());
        inspector.CurrentIdentity = FileStamp.FromBytes([0x99]);
        CompositionRunResult changed = await ExecuteWarningBuildAsync(execution, accepted);
        Assert.True(changed.Succeeded, CompositionRunReportJson.Serialize(changed));
        AssertCompleteWarningOutput(changed, SourceBytes);
        CompositionIssue warning = Assert.Single(changed.Report.Issues);
        Assert.Equal(GeneralSelectedFileWarningCodes.Changed, warning.Code);
        Assert.Equal(CompositionIssueSeverity.Warning, warning.Severity);
        inspector.CurrentIdentity = FileStamp.FromBytes(SourceBytes);

        CompositionRunResult restored = await ExecuteWarningBuildAsync(execution, accepted);

        Assert.True(restored.Succeeded);
        Assert.Empty(restored.Report.Issues);
        Assert.Empty(Assert.IsType<CompositionIssueSnapshot>(restored.IssueSnapshot).Occurrences);
        Assert.Equal(changed.OutputBytes.ToArray(), restored.OutputBytes.ToArray());
        Assert.Equal(changed.OutputSha256, restored.OutputSha256);
    }

    /// <summary>A cancelled identity check never prepares a destination or attaches run progress.</summary>
    [Fact]
    public async Task GeneralBuildCancellationDuringCheckCreatesNoDestination()
    {
        Inspector inspector = new();
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringSessionPreparation prepared = await Experience(new Planner(), inspector)
            .PrepareMergeSessionAsync(session, IcId, Draft(0x4), TestContext.Current.CancellationToken);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        WarningDestinations destinations = new();
        CompositionExecutionExperience execution = WarningExecution(accepted, inspector, destinations);
        using CancellationTokenSource cancellation = new();
        inspector.DuringIdentityRead = cancellation.Cancel;
        CompositionRunProgressFeed progress = new();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await execution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted, new Dictionary<string, string>(), build: true,
                automaticOutputDirectory: Path.GetFullPath("output")), progress, cancellation.Token));

        Assert.Equal(0, destinations.Builds);
        Assert.False(progress.IsAttached);
    }

    /// <summary>Explicitly selecting the same path captures new bytes and removes the old warning.</summary>
    [Fact]
    public async Task SelectingSamePathAgainClearsGeneralBuildWarning()
    {
        Inspector inspector = new();
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringExperience authoring = Experience(new Planner(), inspector);
        GeneralAuthoringSessionPreparation prepared = await authoring.PrepareMergeSessionAsync(
            session, IcId, Draft(0x4), TestContext.Current.CancellationToken);
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        inspector.CurrentIdentity = FileStamp.FromBytes([0x99, 0x98, 0x97]);
        CompositionRunResult changed = await ExecuteWarningBuildAsync(
            WarningExecution(accepted, inspector, new WarningDestinations()), accepted);
        Assert.True(changed.Succeeded, CompositionRunReportJson.Serialize(changed));
        AssertCompleteWarningOutput(changed, SourceBytes);
        CompositionIssue warning = Assert.Single(changed.Report.Issues);
        Assert.Equal(GeneralSelectedFileWarningCodes.Changed, warning.Code);
        Assert.Equal(CompositionIssueSeverity.Warning, warning.Severity);
        inspector.CaptureBytes = [0x99, 0x98, 0x97];

        GeneralAuthoringSessionPreparation rebound = await authoring.PrepareMergeSessionAsync(
            session, IcId, Draft(0x4), TestContext.Current.CancellationToken);
        ActiveSessionSnapshot reselected = Assert.IsType<ActiveSessionSnapshot>(rebound.AcceptedSession);
        CompositionRunResult rebuilt = await ExecuteWarningBuildAsync(
            WarningExecution(reselected, inspector, new WarningDestinations()), reselected);

        Assert.True(rebuilt.Succeeded, CompositionRunReportJson.Serialize(rebuilt));
        AssertCompleteWarningOutput(rebuilt, inspector.CaptureBytes);
        Assert.Empty(rebuilt.Report.Issues);
        Assert.Empty(Assert.IsType<CompositionIssueSnapshot>(rebuilt.IssueSnapshot).Occurrences);
        Assert.Equal([0x99, 0x98, 0x97], rebuilt.OutputBytes.Span.Slice(4, 3).ToArray());
        Assert.Equal(inspector.CurrentIdentity, Assert.Single(reselected.Slots).FileStamp);
    }

    /// <summary>Screen issue projection refuses warnings captured under another session revision.</summary>
    [Fact]
    public async Task SelectedFileProjectionRejectsForeignRevision()
    {
        Inspector inspector = new() { CurrentIdentity = FileStamp.FromBytes([0x99]) };
        IReadOnlyList<CompositionIssue> warnings = await CheckWarningsAsync(inspector,
            Binding("row-1", FileStamp.FromBytes(SourceBytes)));
        CompositionIssueSnapshotIdentity current = new(ExperienceIds.GeneralMerge, "synthetic-route",
            new AuthoringRevision(2), new ResolutionToken("synthetic-publication"), CompositionIssueStage.Authoring);
        CompositionIssueSnapshotIdentity previous = current with { Revision = new AuthoringRevision(1) };
        CompositionIssueScopedInput<IReadOnlyList<CompositionIssue>> foreign = new(previous, warnings);

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.Project(current,
            new(current, new CapabilityActionAvailability([])), [], selectedFileIssues: foreign));
    }

    private static void AssertCompleteWarningOutput(CompositionRunResult result, byte[] acceptedBytes)
    {
        byte[] expected =
        [
            0xA5, 0xA5, 0xA5, 0xA5, .. acceptedBytes,
            0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5, 0xA5,
        ];
        Assert.Equal(expected, result.OutputBytes.ToArray());
        Assert.Equal(FileStamp.FromBytes(expected).Sha256, result.OutputSha256);
    }

    private static CompositionExecutionExperience WarningExecution(
        ActiveSessionSnapshot session, Inspector inspector, WarningDestinations destinations)
    {
        AcceptedWarningCatalog catalog = new(session.ExactCapability!);
        AbMergeAuthoringExperience ab = new(new CanonicalCapabilityCompilerAdapter(catalog, catalog),
            catalog, new UnusedRuntimeLeases());
        return new CompositionExecutionExperience(catalog, destinations,
            static () => throw new InvalidOperationException("General Merge must not acquire a processor."),
            static _ => throw new InvalidOperationException("General Merge must not check a processor."),
            new FakeClock(Enumerable.Repeat(DateTimeOffset.UnixEpoch, 32)), ab, inspector);
    }

    private static ValueTask<CompositionRunResult> ExecuteWarningBuildAsync(
        CompositionExecutionExperience execution, ActiveSessionSnapshot accepted)
    {
        return execution.ExecuteAsync(new AcceptedCompositionExecutionRequest(accepted,
            new Dictionary<string, string>(), build: true, automaticOutputDirectory: Path.GetFullPath("output")),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
    }

    private sealed class WarningDestinations : ICompositionExecutionDestinationProvider, ICompositionOutputWriter
    {
        // Test-thread owned; no filesystem output is created by this fake.
        internal int Builds { get; private set; }

        public CompositionExecutionDestination Prepare(CompositionExecutionDestinationRequest request)
        {
            Builds += request.Build ? 1 : 0;
            return new(request.Build ? this : null, null);
        }

        public ValueTask<CompositionOutputCommitReceipt> CommitAsync(
            string fileName, ReadOnlyMemory<byte> outputBytes, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(CompositionOutputCommitReceipt.CreateLoose("accepted-output", fileName, outputBytes.Span));
        }
    }

    private sealed class AcceptedWarningCatalog(ResolvedCapability accepted)
        : ICanonicalCapabilityQuery, ICanonicalDynamicCompilationAdapter
    {
        public ResolvedCapability? ResolveCurrentCompilation(CompiledComposition composition, ResolvedCapability? acceptedCapability = null)
        {
            return ReferenceEquals(composition, accepted.CompiledComposition) && ReferenceEquals(acceptedCapability, accepted)
                ? accepted : null;
        }

        public CanonicalCapabilityCatalogSnapshot GetCurrentSnapshot()
        {
            throw new NotSupportedException();
        }

        public CanonicalCapabilityCatalogSnapshot? TryGetCurrentSnapshot()
        {
            throw new NotSupportedException();
        }

        public CapabilityResolutionResult Resolve(string routeId)
        {
            throw new NotSupportedException();
        }

        public CapabilityRouteResolutionResult ResolveDynamicRoute(string routeId)
        {
            throw new NotSupportedException();
        }

        public CapabilityResolutionResult ResolveUniqueRoute(string icId, string workflowId, string icCountVariant, long? outputCapacity = null)
        {
            throw new NotSupportedException();
        }

        public MetadataPlanResolutionResult ResolveUniqueMetadataPlan(string icId, string workflowId, string icCountVariant, long? outputCapacity = null)
        {
            throw new NotSupportedException();
        }

        public MetadataPlanResolutionResult ResolveFullImageMetadataPlan(string icId, long inputLength)
        {
            throw new NotSupportedException();
        }

        public CapabilityResolutionResult ResolveUniqueTopologyRoute(string icId, string workflowId, TopologySelection? topology)
        {
            throw new NotSupportedException();
        }

        public bool HasAuthorableCapability(string icId, string workflowId)
        {
            throw new NotSupportedException();
        }

        public bool TryGetAbAuthoringDefinition(CapabilityRouteIdentity identity, out CanonicalAbAuthoringDefinition? definition,
            out IReadOnlyList<CompositionIssue> issues)
        {
            throw new NotSupportedException();
        }

        public IReadOnlyList<long> GetMapCapacities(string icId, string workflowId, out IReadOnlyList<CompositionIssue> issues)
        {
            throw new NotSupportedException();
        }

        public void Compile(CapabilityRouteIdentity identity, long? requestedMapCapacity, IReadOnlyCollection<string>? selectedInputSlotIds,
            out CompiledComposition? composition, out MetadataPlanDefinition? metadataPlan, out IReadOnlyList<CompositionIssue> issues,
            TopologySelection? requestedTopology = null)
        {
            throw new NotSupportedException();
        }
    }
}
