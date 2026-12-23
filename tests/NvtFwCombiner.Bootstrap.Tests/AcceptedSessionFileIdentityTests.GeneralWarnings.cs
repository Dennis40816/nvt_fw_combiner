// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Customized Merge warns without changing accepted execution bytes.</summary>
public sealed partial class AcceptedSessionFileIdentityTests
{
    /// <summary>Every affected row warns once, a shared path is read once, and accepted output remains identical.</summary>
    [Theory]
    [InlineData("same-length", GeneralSelectedFileWarningCodes.Changed)]
    [InlineData("grow", GeneralSelectedFileWarningCodes.Changed)]
    [InlineData("shrink", GeneralSelectedFileWarningCodes.Changed)]
    [InlineData("delete", GeneralSelectedFileWarningCodes.Unavailable)]
    public async Task GeneralMergeBuildWarnsPerRowUsingAcceptedBytes(string change, string expectedCode)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(expectedCode);
        using var workspace = TempWorkspace.Create();
        BuildFileCase fixture = await PrepareGeneralWarningCaseAsync(workspace);
        CountingIdentityInspector inspector = new(workspace.Root);
        RecordingFileDestinations destinations = new();
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, destinations);
        CompositionRunResult baseline = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(CreateFileCheckRequest(fixture, workspace),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        inspector.Paths.Clear();
        ChangeSelectedFiles(fixture.ExpectedPaths, workspace, change);

        CompositionRunResult warned = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(CreateFileCheckRequest(fixture, workspace),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.True(baseline.Succeeded, CompositionRunReportJson.Serialize(baseline));
        Assert.True(warned.Succeeded, CompositionRunReportJson.Serialize(warned));
        Assert.Equal(fixture.ExpectedOutput, warned.OutputBytes.ToArray());
        Assert.Equal(baseline.OutputBytes.ToArray(), warned.OutputBytes.ToArray());
        Assert.Equal(baseline.OutputSha256, warned.OutputSha256);
        Assert.Equal(baseline.OutputFileName, warned.OutputFileName);
        Assert.Equivalent(baseline.Report.Mutations, warned.Report.Mutations, strict: true);
        Assert.Equivalent(baseline.Report.Inputs, warned.Report.Inputs, strict: true);
        Assert.Equal(fixture.ExpectedOutput, ReadSelectedFile(workspace.PathFor("not-created/output.bin")));
        Assert.Equal(fixture.ExpectedPaths, inspector.Paths);
        Assert.Equal(fixture.ExpectedBindingIds, warned.Report.Issues.Select(static issue => issue.OperationId));
        string currentPrefix = change == "delete" ? string.Empty : FileStamp.FromBytes(ReadSelectedFile(fixture.ExpectedPaths[0])).Sha256[..12];
        Assert.All(warned.Report.Issues, issue =>
        {
            Assert.Equal(expectedCode, issue.Code);
            Assert.Equal(CompositionIssueSeverity.Warning, issue.Severity);
            string rowId = Assert.IsType<string>(issue.OperationId);
            Assert.Equal([rowId, "source.bin", FileStamp.FromBytes([1, 2, 3, 4]).Sha256[..12], currentPrefix], issue.Arguments);
            Assert.DoesNotContain(workspace.Root, issue.Message, StringComparison.Ordinal);
        });
        CompositionIssueSnapshot snapshot = Assert.IsType<CompositionIssueSnapshot>(warned.IssueSnapshot);
        Assert.Equal(fixture.Session.AuthoringRevision, snapshot.Identity.Revision);
        Assert.Equal(fixture.Session.ResolutionToken, snapshot.Identity.Publication);
        Assert.Equal(fixture.Session.SelectedRouteId, snapshot.Identity.RouteId);
        Assert.Equal(CompositionIssueStage.Build, snapshot.Identity.Stage);
        Assert.Equal(warned.Report.RunId, snapshot.Identity.RunId);
        Assert.Equal(fixture.ExpectedBindingIds, snapshot.Occurrences.Select(static occurrence => occurrence.OccurrenceId.Cause.SubjectId));
        Assert.All(snapshot.Occurrences, occurrence =>
        {
            CompositionIssueSelectedFileDetail detail = Assert.IsType<CompositionIssueSelectedFileDetail>(Assert.Single(occurrence.References).Detail);
            Assert.Contains(detail.Issue, warned.Report.Issues);
            Assert.Equal(detail.Issue.OperationId, Assert.IsType<CompositionIssueMappingTarget>(occurrence.NavigationTarget).MappingId);
        });
        using JsonDocument json = JsonDocument.Parse(CompositionRunReportJson.Serialize(warned));
        Assert.Equal(fixture.ExpectedBindingIds, json.RootElement.GetProperty("Issues").EnumerateArray()
            .Select(static issue => issue.GetProperty("OperationId").GetString()));
        Assert.All(json.RootElement.GetProperty("Issues").EnumerateArray(), issue =>
        {
            Assert.Equal(expectedCode, issue.GetProperty("Code").GetString());
            Assert.Equal("warning", issue.GetProperty("Severity").GetString());
            Assert.Equal(currentPrefix, issue.GetProperty("Arguments")[3].GetString());
        });
    }

    /// <summary>Unavailable and unstable paths never fabricate a current hash or block accepted output.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GeneralMergeBuildWarnsWhenIdentityIsUnavailable(bool unstable)
    {
        using var workspace = TempWorkspace.Create();
        BuildFileCase fixture = await PrepareGeneralWarningCaseAsync(workspace);
        Exception failure = unstable ? new SelectedFileChangedDuringInspectionException() : new UnauthorizedAccessException("Synthetic denial.");
        CountingIdentityInspector inspector = new(workspace.Root, failure);
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, new RecordingFileDestinations());

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(CreateFileCheckRequest(fixture, workspace),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal(fixture.ExpectedOutput, result.OutputBytes.ToArray());
        Assert.Equal(fixture.ExpectedPaths, inspector.Paths);
        Assert.Equal(fixture.ExpectedBindingIds, result.Report.Issues.Select(static issue => issue.OperationId));
        Assert.All(result.Report.Issues, static issue =>
        {
            Assert.Equal(GeneralSelectedFileWarningCodes.Unavailable, issue.Code);
            Assert.Equal(CompositionIssueSeverity.Warning, issue.Severity);
            Assert.Equal(string.Empty, issue.Arguments[3]);
        });
    }

    /// <summary>A fresh Build clears a previous warning once accepted content is restored.</summary>
    [Fact]
    public async Task GeneralMergeBuildClearsWarningsAfterContentIsRestored()
    {
        using var workspace = TempWorkspace.Create();
        BuildFileCase fixture = await PrepareGeneralWarningCaseAsync(workspace);
        CountingIdentityInspector inspector = new(workspace.Root);
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, new RecordingFileDestinations());
        ChangeSelectedFiles(fixture.ExpectedPaths, workspace, "same-length");
        CompositionRunResult warned = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(CreateFileCheckRequest(fixture, workspace),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        _ = workspace.Write("source.bin", [1, 2, 3, 4]);
        inspector.Paths.Clear();

        CompositionRunResult restored = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(CreateFileCheckRequest(fixture, workspace),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.Equal(2, warned.Report.Issues.Count);
        Assert.True(restored.Succeeded);
        Assert.Empty(restored.Report.Issues);
        Assert.Empty(restored.IssueSnapshot!.Occurrences);
        Assert.Equal(fixture.ExpectedPaths, inspector.Paths);
        Assert.Equal(warned.OutputBytes.ToArray(), restored.OutputBytes.ToArray());
    }

    /// <summary>Cancellation during the check remains cancellation before any destination is prepared.</summary>
    [Fact]
    public async Task GeneralMergeBuildCancellationDuringCheckDoesNotPublishWarnings()
    {
        using var workspace = TempWorkspace.Create();
        BuildFileCase fixture = await PrepareGeneralWarningCaseAsync(workspace);
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        CountingIdentityInspector inspector = new(workspace.Root, onInspect: cancellation.Cancel);
        RecordingFileDestinations destinations = new();
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, destinations);
        CompositionRunProgressFeed progress = new();

        OperationCanceledException canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => execution.ExecuteAsync(
            CreateFileCheckRequest(fixture, workspace), progress, cancellation.Token).AsTask());

        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.Equal(0, destinations.Calls);
        Assert.False(progress.IsAttached);
        Assert.False(Directory.Exists(workspace.PathFor("not-created")));
    }

    /// <summary>Preview never checks a changed selection or publishes Build-time warnings.</summary>
    [Fact]
    public async Task GeneralMergePreviewDoesNotCheckSelectedPaths()
    {
        using var workspace = TempWorkspace.Create();
        BuildFileCase fixture = await PrepareGeneralWarningCaseAsync(workspace);
        CountingIdentityInspector inspector = new(workspace.Root);
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, new RecordingFileDestinations());
        ChangeSelectedFiles(fixture.ExpectedPaths, workspace, "delete");

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(new AcceptedCompositionExecutionRequest(
            fixture.Session, new RunDestination.Preview()), new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded);
        Assert.Empty(inspector.Paths);
        Assert.Empty(result.Report.Issues);
        Assert.Equal(fixture.ExpectedOutput, result.OutputBytes.ToArray());
    }

    /// <summary>CLI prints successful warnings with or without a JSON report, which retains the same typed fields.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GeneralMergeCliPrintsSuccessfulSelectedFileWarnings(bool writeReport)
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [1, 2, 3, 4]);
        string output = workspace.PathFor("output.bin");
        string report = workspace.PathFor("report.json");
        CliChoiceRecordingExecution execution = new(_host.Services.CompositionExecution,
            () => { _ = workspace.Write("source.bin", [5, 6, 7, 8, 9]); });
        string[] reportArguments = writeReport ? ["--report", report] : [];
        string[] arguments = ["build", "--profile", "NT51950", "--size", "4", "--mapping", $"0+0+4={source}", "--output", output,
            .. reportArguments];

        CliRunResult result = await CliTestHarness.RunAsync(_host.Services, ExperienceIds.GeneralMerge, arguments,
            TestContext.Current.CancellationToken, execution);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains(GeneralSelectedFileWarningCodes.Changed, result.Error, StringComparison.Ordinal);
        Assert.Contains("Build uses the accepted bytes", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("failed", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal([1, 2, 3, 4], ReadSelectedFile(output));
        Assert.Equal(writeReport, File.Exists(report));
    }

    /// <summary>Equivalent path strings share one identity check and still warn once for each mapping row.</summary>
    [Fact]
    public async Task GeneralMergeBuildWarnsPerRowForEquivalentPathStrings()
    {
        using var workspace = TempWorkspace.Create();
        BuildFileCase fixture = await PrepareGeneralWarningCaseAsync(workspace, alternatePath: true);
        CountingIdentityInspector inspector = new(workspace.Root);
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, new RecordingFileDestinations());
        ChangeSelectedFiles(fixture.ExpectedPaths, workspace, "same-length");

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(CreateFileCheckRequest(fixture, workspace),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal(fixture.ExpectedOutput, result.OutputBytes.ToArray());
        Assert.Equal(fixture.ExpectedPaths, inspector.Paths);
        Assert.Equal(fixture.ExpectedBindingIds, result.Report.Issues.Select(static issue => issue.OperationId));
        Assert.All(result.Report.Issues, static issue => Assert.Equal(GeneralSelectedFileWarningCodes.Changed, issue.Code));
    }

    private async Task<BuildFileCase> PrepareGeneralWarningCaseAsync(TempWorkspace workspace, bool alternatePath = false)
    {
        string path = workspace.Write("source.bin", [1, 2, 3, 4]);
        GeneralMergeDraftState draft = GeneralTestDraftFactory.CreateMergeDraft("8",
        [
            GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("first-row", path, "0", "0", "4"),
            GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("second-row",
                alternatePath ? Path.Combine(workspace.Root, ".", "source.bin") : path, "0", "4", "4"),
        ]);
        GeneralAuthoringSessionPreparation prepared = await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
            _host.Canonical, "NT51950", draft, TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        return new BuildFileCase(prepared.AcceptedSession!,
            prepared.Readiness, [1, 2, 3, 4, 1, 2, 3, 4], ["first-row", "second-row"], [path]);
    }
}
