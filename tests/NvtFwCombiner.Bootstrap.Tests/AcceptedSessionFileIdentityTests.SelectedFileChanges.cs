using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.Infrastructure.Time;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Build-start selected-file identity checks for fixed workflows.</summary>
public sealed partial class AcceptedSessionFileIdentityTests
{
    /// <summary>Each changed selection refuses Build in binding order before any destination or report exists.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge, "same-length", "input.artifact.content-snapshot-mismatch")]
    [InlineData(ExperienceIds.StandardMerge, "grow", "input.artifact.content-snapshot-mismatch")]
    [InlineData(ExperienceIds.StandardMerge, "shrink", "input.artifact.content-snapshot-mismatch")]
    [InlineData(ExperienceIds.StandardMerge, "delete", "input.artifact.read-failed")]
    [InlineData(ExperienceIds.StandardMerge, "rename", "input.artifact.read-failed")]
    [InlineData(ExperienceIds.AbMerge, "same-length", "input.artifact.content-snapshot-mismatch")]
    [InlineData(ExperienceIds.AbMerge, "grow", "input.artifact.content-snapshot-mismatch")]
    [InlineData(ExperienceIds.AbMerge, "shrink", "input.artifact.content-snapshot-mismatch")]
    [InlineData(ExperienceIds.AbMerge, "delete", "input.artifact.read-failed")]
    [InlineData(ExperienceIds.AbMerge, "rename", "input.artifact.read-failed")]
    [InlineData(ExperienceIds.CtrlRamReplace, "same-length", "input.artifact.content-snapshot-mismatch")]
    [InlineData(ExperienceIds.CtrlRamReplace, "grow", "input.artifact.content-snapshot-mismatch")]
    [InlineData(ExperienceIds.CtrlRamReplace, "shrink", "input.artifact.content-snapshot-mismatch")]
    [InlineData(ExperienceIds.CtrlRamReplace, "delete", "input.artifact.read-failed")]
    [InlineData(ExperienceIds.CtrlRamReplace, "rename", "input.artifact.read-failed")]
    public async Task BuildRejectsEveryChangedSelectedInputBeforeDestinationPreparation(
        string workflowId,
        string change,
        string expectedCode)
    {
        using var workspace = TempWorkspace.Create("nfc-selected-file-refusal");
        BuildFileCase fixture = await PrepareBuildFileCaseAsync(workflowId, workspace);
        CountingIdentityInspector inspector = new(workspace.Root);
        RecordingFileDestinations destinations = new();
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, destinations);
        CompositionRunProgressFeed progress = new();
        ChangeSelectedFiles(fixture.ExpectedPaths, workspace, change);

        CompositionRefusal refusal = Assert.IsType<CompositionRefusal>(await execution.ExecuteAsync(CreateFileCheckRequest(fixture, workspace), progress,
                TestContext.Current.CancellationToken));

        Assert.Equal(fixture.ExpectedBindingIds, refusal.Issues.Select(static issue => issue.OperationId));
        Assert.All(refusal.Issues, issue => Assert.Equal(expectedCode, issue.Code));
        Assert.All(refusal.Issues, static issue => Assert.Equal("error", issue.Severity));
        Assert.Equal(fixture.ExpectedPaths, inspector.Paths);
        Assert.Equal(0, destinations.Calls);
        Assert.False(progress.IsAttached);
        Assert.False(File.Exists(workspace.PathFor("not-created/output.bin")));
        Assert.False(File.Exists(workspace.PathFor("not-created/report.json")));
        Assert.False(Directory.Exists(workspace.PathFor("not-created")));
    }

    /// <summary>Unchanged selections pass exactly one identity-only check per path and keep the expected output.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task BuildChecksEachUnchangedInputOnce(string workflowId)
    {
        using var workspace = TempWorkspace.Create("nfc-selected-file-unchanged");
        BuildFileCase fixture = await PrepareBuildFileCaseAsync(workflowId, workspace);
        CountingIdentityInspector inspector = new(workspace.Root);
        RecordingFileDestinations destinations = new();
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, destinations);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(CreateFileCheckRequest(fixture, workspace),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal(fixture.ExpectedPaths, inspector.Paths);
        Assert.Equal(1, destinations.Calls);
        Assert.Equal(fixture.ExpectedOutput, result.OutputBytes.ToArray());
        Assert.Equal(fixture.ExpectedOutput, ReadSelectedFile(workspace.PathFor("not-created/output.bin")));
    }

    /// <summary>Content restored before Build matches the accepted identity without requiring a new selection.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task BuildAcceptsSelectedFilesRestoredBeforeTheCheck(string workflowId)
    {
        using var workspace = TempWorkspace.Create("nfc-selected-file-restored");
        BuildFileCase fixture = await PrepareBuildFileCaseAsync(workflowId, workspace);
        CountingIdentityInspector inspector = new(workspace.Root);
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, new RecordingFileDestinations());
        ChangeAndRestoreSelectedFiles(fixture.ExpectedPaths, workspace);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(CreateFileCheckRequest(fixture, workspace),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal(fixture.ExpectedPaths, inspector.Paths);
        Assert.Equal(fixture.ExpectedOutput, result.OutputBytes.ToArray());
    }

    /// <summary>Changes after every identity check cannot replace the immutable accepted execution bytes.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task BuildUsesAcceptedBytesWhenPathsChangeAfterTheCheck(string workflowId)
    {
        using var workspace = TempWorkspace.Create("nfc-selected-file-after-check");
        BuildFileCase fixture = await PrepareBuildFileCaseAsync(workflowId, workspace);
        CountingIdentityInspector inspector = new(workspace.Root);
        RecordingFileDestinations destinations = new(() =>
            ChangeSelectedFiles(fixture.ExpectedPaths, workspace, "rename"));
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, destinations);

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(CreateFileCheckRequest(fixture, workspace),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal(fixture.ExpectedPaths, inspector.Paths);
        Assert.Equal(1, destinations.Calls);
        Assert.Equal(fixture.ExpectedOutput, result.OutputBytes.ToArray());
        Assert.Equal(fixture.ExpectedOutput, ReadSelectedFile(workspace.PathFor("not-created/output.bin")));
        Assert.All(fixture.ExpectedPaths, static path => Assert.False(File.Exists(path)));
    }

    /// <summary>Decisions 203 and 311 do not add file checks to fixed-workflow Preview.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task PreviewKeepsAcceptedBytesWithoutCheckingSelectedPaths(string workflowId)
    {
        using var workspace = TempWorkspace.Create("nfc-selected-file-preview");
        BuildFileCase fixture = await PrepareBuildFileCaseAsync(workflowId, workspace);
        CountingIdentityInspector inspector = new(workspace.Root);
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, new RecordingFileDestinations());
        ChangeSelectedFiles(fixture.ExpectedPaths, workspace, "delete");

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(fixture.Session, new RunDestination.Preview(),
                actionReadiness: fixture.Readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Empty(inspector.Paths);
        Assert.Equal(fixture.ExpectedOutput, result.OutputBytes.ToArray());
        Assert.False(Directory.Exists(workspace.PathFor("not-created")));
    }

    /// <summary>A read failure returns one typed issue for each binding without preparing delivery.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task BuildRefusesUnreadableSelectedInputs(string workflowId)
    {
        using var workspace = TempWorkspace.Create("nfc-selected-file-unreadable");
        BuildFileCase fixture = await PrepareBuildFileCaseAsync(workflowId, workspace);
        CountingIdentityInspector inspector = new(workspace.Root, new UnauthorizedAccessException("Injected read denial."));
        RecordingFileDestinations destinations = new();
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, destinations);
        CompositionRunProgressFeed progress = new();

        CompositionRefusal refusal = Assert.IsType<CompositionRefusal>(await execution.ExecuteAsync(CreateFileCheckRequest(fixture, workspace), progress,
                TestContext.Current.CancellationToken));

        Assert.Equal(fixture.ExpectedBindingIds, refusal.Issues.Select(static issue => issue.OperationId));
        Assert.All(refusal.Issues, static issue => Assert.Equal("input.artifact.read-failed", issue.Code));
        Assert.Equal(fixture.ExpectedPaths, inspector.Paths);
        Assert.Equal(0, destinations.Calls);
        Assert.False(progress.IsAttached);
        Assert.False(File.Exists(workspace.PathFor("not-created/output.bin")));
        Assert.False(File.Exists(workspace.PathFor("not-created/report.json")));
        Assert.False(Directory.Exists(workspace.PathFor("not-created")));
    }

    /// <summary>A single changed selection identifies exactly its binding while checking the other selections too.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge, 0)]
    [InlineData(ExperienceIds.StandardMerge, 1)]
    [InlineData(ExperienceIds.AbMerge, 0)]
    [InlineData(ExperienceIds.AbMerge, 1)]
    [InlineData(ExperienceIds.AbMerge, 2)]
    [InlineData(ExperienceIds.CtrlRamReplace, 0)]
    [InlineData(ExperienceIds.CtrlRamReplace, 1)]
    public async Task BuildRefusalIdentifiesOnlyTheChangedBinding(string workflowId, int changedIndex)
    {
        using var workspace = TempWorkspace.Create("nfc-selected-file-one-change");
        BuildFileCase fixture = await PrepareBuildFileCaseAsync(workflowId, workspace);
        CountingIdentityInspector inspector = new(workspace.Root);
        RecordingFileDestinations destinations = new();
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, destinations);
        ChangeSelectedFiles([fixture.ExpectedPaths[changedIndex]], workspace, "same-length");

        CompositionRefusal refusal = Assert.IsType<CompositionRefusal>(await execution.ExecuteAsync(CreateFileCheckRequest(fixture, workspace), new CompositionRunProgressFeed(),
                TestContext.Current.CancellationToken));

        CompositionIssue issue = Assert.Single(refusal.Issues);
        Assert.Equal(fixture.ExpectedBindingIds[changedIndex], issue.OperationId);
        Assert.Equal("input.artifact.content-snapshot-mismatch", issue.Code);
        Assert.Equal(fixture.ExpectedPaths, inspector.Paths);
        Assert.Equal(0, destinations.Calls);
        Assert.False(Directory.Exists(workspace.PathFor("not-created")));
    }

    /// <summary>Cancellation inside identity inspection propagates without a refusal issue list or destination.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task BuildCancellationDuringFileCheckDoesNotPrepareDestination(string workflowId)
    {
        using var workspace = TempWorkspace.Create("nfc-selected-file-cancellation");
        BuildFileCase fixture = await PrepareBuildFileCaseAsync(workflowId, workspace);
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        CountingIdentityInspector inspector = new(workspace.Root, onInspect: cancellation.Cancel);
        RecordingFileDestinations destinations = new();
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, destinations);
        CompositionRunProgressFeed progress = new();

        OperationCanceledException canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            execution.ExecuteAsync(CreateFileCheckRequest(fixture, workspace), progress,
                cancellation.Token).AsTask());

        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.Equal([fixture.ExpectedPaths[0]], inspector.Paths);
        Assert.Equal(0, destinations.Calls);
        Assert.False(progress.IsAttached);
        Assert.False(Directory.Exists(workspace.PathFor("not-created")));
    }

    /// <summary>Unstable inspection is a content mismatch for every affected binding, never a read-failed issue.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task BuildReportsInspectionInstabilityAsContentMismatch(string workflowId)
    {
        using var workspace = TempWorkspace.Create("nfc-selected-file-instability");
        BuildFileCase fixture = await PrepareBuildFileCaseAsync(workflowId, workspace);
        CountingIdentityInspector inspector = new(workspace.Root, new SelectedFileChangedDuringInspectionException());
        RecordingFileDestinations destinations = new();
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, destinations);
        CompositionRunProgressFeed progress = new();

        CompositionRefusal refusal = Assert.IsType<CompositionRefusal>(await execution.ExecuteAsync(CreateFileCheckRequest(fixture, workspace), progress,
                TestContext.Current.CancellationToken));

        Assert.Equal(fixture.ExpectedBindingIds, refusal.Issues.Select(static issue => issue.OperationId));
        Assert.All(refusal.Issues, static issue => Assert.Equal("input.artifact.content-snapshot-mismatch", issue.Code));
        Assert.Equal(fixture.ExpectedPaths, inspector.Paths);
        Assert.Equal(0, destinations.Calls);
        Assert.False(progress.IsAttached);
        Assert.False(Directory.Exists(workspace.PathFor("not-created")));
    }

    /// <summary>Each Build checks the shared TP path once and reports changes for both AB bindings in order.</summary>
    [Theory]
    [InlineData("same-length", "input.artifact.content-snapshot-mismatch")]
    [InlineData("grow", "input.artifact.content-snapshot-mismatch")]
    [InlineData("delete", "input.artifact.read-failed")]
    public async Task AbBuildReportsBothBindingsOfChangedSharedTpPath(string change, string expectedCode)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(expectedCode);
        ReloadCatalog();
        using var workspace = TempWorkspace.Create("nfc-selected-file-shared-tp");
        Dictionary<string, string> paths = CreateAbInputs(workspace);
        paths[CompositionAddressSpaceIds.TpBInput] = paths[CompositionAddressSpaceIds.TpAInput];
        ActiveSessionSnapshot accepted = await AcceptAbSessionAsync(paths);
        CountingIdentityInspector inspector = new(workspace.Root);
        CompositionExecutionExperience baseline = CreateFileCheckedExecution(inspector, new RecordingFileDestinations());
        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await baseline.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted, new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("baseline.bin")))),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal([paths["dp-ab-input"], paths["tp-a-input"], paths["tp-a-input"]],
            accepted.AcceptedInputs.Select(static binding => binding.ArtifactId));
        Assert.Equal([paths["dp-ab-input"], paths["tp-a-input"]], inspector.Paths);
        inspector.Paths.Clear();

        RecordingFileDestinations destinations = new();
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, destinations);
        CompositionRunProgressFeed progress = new();
        ChangeSelectedFiles([paths[CompositionAddressSpaceIds.TpAInput]], workspace, change);

        CompositionRefusal refusal = Assert.IsType<CompositionRefusal>(await execution.ExecuteAsync(new AcceptedCompositionExecutionRequest(accepted, new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("not-created/output.bin")))), progress,
                TestContext.Current.CancellationToken));

        Assert.Equal(["tp-a-input", "tp-b-input"], refusal.Issues.Select(static issue => issue.OperationId));
        Assert.All(refusal.Issues, issue =>
        {
            Assert.Equal(expectedCode, issue.Code);
            Assert.Contains($"'{issue.OperationId}'", issue.Message, StringComparison.Ordinal);
        });
        Assert.Equal([paths["dp-ab-input"], paths["tp-a-input"]], inspector.Paths);
        Assert.Equal(0, destinations.Calls);
        Assert.False(progress.IsAttached);
        Assert.False(Directory.Exists(workspace.PathFor("not-created")));
    }

    /// <summary>Dummy DP has no selected path to check; AB Build checks only real TP bindings.</summary>
    [Fact]
    public async Task AbDummyDpBuildChecksOnlySelectedTpPaths()
    {
        ReloadCatalog();
        using var workspace = TempWorkspace.Create("nfc-selected-file-dummy-dp");
        Dictionary<string, string> paths = CreateAbInputs(workspace);
        File.Delete(paths[CompositionAddressSpaceIds.DpAbInput]);
        _ = paths.Remove(CompositionAddressSpaceIds.DpAbInput);
        CompiledAuthoringSessionPreparation prepared = _host.Canonical.AbMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51929", null,
            [.. paths.Select(static pair => new CompiledAuthoringSelectedInput(
                pair.Key, pair.Value, ReadSelectedFile(pair.Value)))], dpMode: AbMergeDpMode.Dummy);
        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues.Select(static issue => issue.Message)));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.Snapshot);
        CountingIdentityInspector inspector = new(workspace.Root);
        RecordingFileDestinations destinations = new();
        CompositionExecutionExperience execution = CreateFileCheckedExecution(inspector, destinations);
        string outputPath = workspace.PathFor("not-created/output.bin");

        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await execution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted, new RunDestination.Loose(OutputTarget.FromPath(outputPath))),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal([paths["tp-a-input"], paths["tp-b-input"]], inspector.Paths);
        Assert.Equal(["tp-a-input", "tp-b-input"], result.Report.Inputs.Select(static input => input.AddressSpaceId));
        Assert.Equal(1, destinations.Calls);
        Assert.Equal(result.OutputBytes.ToArray(), ReadSelectedFile(outputPath));
        Assert.False(File.Exists(workspace.PathFor("dp-ab.bin")));
    }

    private async Task<BuildFileCase> PrepareBuildFileCaseAsync(string workflowId, TempWorkspace workspace)
    {
        ReloadCatalog();
        switch (workflowId)
        {
            case ExperienceIds.StandardMerge:
                {
                    Dictionary<string, string> paths = CreateStandardInputs(workspace);
                    byte[] expected = new byte[0x40000];
                    Array.Fill(expected, (byte)0xFF);
                    CreateStandardImage(0x31).AsSpan(0, 0x3C000).CopyTo(expected);
                    expected.AsSpan(0x3E000, 0x2000).Fill(0x21);
                    return new BuildFileCase(await AcceptStandardSessionAsync(paths), null, expected,
                        ["dp-input", "tp-input"], [paths["dp-input"], paths["tp-input"]]);
                }
            case ExperienceIds.AbMerge:
                {
                    Dictionary<string, string> paths = CreateAbInputs(workspace);
                    byte[] expected = CreatePattern(0x80000, 0x41);
                    expected.AsSpan(0x7000, 0x39000).Fill(0x51);
                    expected.AsSpan(0x47000, 0x39000).Fill(0x61);
                    ReadOnlySpan<byte> relocated = [0x61, 0x61, 0x65, 0x61];
                    relocated.CopyTo(expected.AsSpan(0x47164));
                    relocated.CopyTo(expected.AsSpan(0x47168));
                    relocated.CopyTo(expected.AsSpan(0x4716C));
                    return new BuildFileCase(await AcceptAbSessionAsync(paths), null, expected,
                        ["dp-ab-input", "tp-a-input", "tp-b-input"],
                        [paths["dp-ab-input"], paths["tp-a-input"], paths["tp-b-input"]]);
                }
            case ExperienceIds.CtrlRamReplace:
                {
                    byte[] reference = new byte[0x3C000];
                    reference[0x3B000] = 0x81;
                    reference[0x3B001] = 0x7E;
                    reference[0x3B017] = 1;
                    reference[0x3B01A] = 1;
                    reference[0x3B01B] = 4;
                    reference[0x3B01C] = 1;
                    ReadOnlySpan<byte> marker = [0, 0x4E, 0x56, 0x54];
                    marker.CopyTo(reference.AsSpan(0x3BFFC));
                    string referencePath = workspace.Write("reference.bin", reference);
                    string replacementPath = workspace.Write("normal.bin", [0xA1, 0xA2]);
                    Dictionary<string, string> paths = new(StringComparer.Ordinal)
                    {
                        [CompositionSlotIds.ReplaceBase] = referencePath,
                        ["replace-ctrlram-normal"] = replacementPath,
                    };
                    (ActiveSessionSnapshot? session, IReadOnlyList<CompositionIssue> issues) =
                        CtrlRamReplaceTestSupport.Prepare(_host.Canonical, "NT51926", "single", paths, null);
                    Assert.Empty(issues);
                    ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(session);
                    CapabilityActionReadinessSnapshot readiness = Assert.IsType<CapabilityActionReadinessSnapshot>(
                        await _host.Services.CtrlRamAuthoring.GetActionReadinessAsync(
                            "NT51926", "single", paths, accepted, TestContext.Current.CancellationToken));
                    Assert.True(readiness.Build.IsAvailable, readiness.Build.PrimaryBlocker?.Message);
                    byte[] expected = [.. reference];
                    expected[0x22800] = 0xA1;
                    expected[0x22801] = 0xA2;
                    return new BuildFileCase(accepted, readiness, expected,
                        ["reference-base", "replace-ctrlram-normal"], [referencePath, replacementPath]);
                }
            default:
                throw new ArgumentOutOfRangeException(nameof(workflowId), workflowId, null);
        }
    }

    private CompositionExecutionExperience CreateFileCheckedExecution(
        ISelectedFileContentInspector inspector,
        ICompositionExecutionDestinationProvider destinations)
    {
        return new CompositionExecutionExperience(_host.Catalog, destinations,
            () => new CompositionExternalProcessorLease(
                _host.Services.ExternalEnvironment.AcquireCurrent().Generation, new PassThroughProcessor()),
            _host.Services.ExternalEnvironment.IsCurrent, new SystemClock(),
            _host.Canonical.AbMergeAuthoring, inspector);
    }

    private static AcceptedCompositionExecutionRequest CreateFileCheckRequest(BuildFileCase fixture, TempWorkspace workspace)
    {
        return new AcceptedCompositionExecutionRequest(fixture.Session, new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("not-created/output.bin"))), actionReadiness: fixture.Readiness,
            reportPath: workspace.PathFor("not-created/report.json"));
    }

    /// <summary>Reads the complete selected file through a read-only stream.</summary>
    internal static byte[] ReadSelectedFile(string path)
    {
        using FileStream stream = File.OpenRead(path);
        byte[] bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static void ChangeSelectedFiles(string[] paths, TempWorkspace workspace, string change)
    {
        foreach (string path in paths)
        {
            byte[] original = ReadSelectedFile(path);
            string fileName = Path.GetFileName(path);
            switch (change)
            {
                case "same-length":
                    original[0] ^= 0xFF;
                    _ = workspace.Write(fileName, original);
                    break;
                case "grow":
                    _ = workspace.Write(fileName, [.. original, 0xFF]);
                    break;
                case "shrink":
                    _ = workspace.Write(fileName, original[..^1]);
                    break;
                case "delete":
                    File.Delete(path);
                    break;
                case "rename":
                    File.Move(path, path + ".renamed");
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(change), change, null);
            }
        }
    }

    private static void ChangeAndRestoreSelectedFiles(string[] paths, TempWorkspace workspace)
    {
        foreach (string path in paths)
        {
            byte[] original = ReadSelectedFile(path);
            byte[] changed = [.. original];
            changed[0] ^= 0xFF;
            _ = workspace.Write(Path.GetFileName(path), changed);
            _ = workspace.Write(Path.GetFileName(path), original);
        }
    }

    private sealed record BuildFileCase(
        ActiveSessionSnapshot Session,
        CapabilityActionReadinessSnapshot? Readiness,
        byte[] ExpectedOutput,
        string[] ExpectedBindingIds,
        string[] ExpectedPaths);

    private sealed class CountingIdentityInspector(
        string root, Exception? failure = null, Action? onInspect = null) : ISelectedFileContentInspector
    {
        private readonly FileContentSnapshotInspector _inner = new([root]);

        internal List<string> Paths { get; } = [];

        public async ValueTask<SelectedFileContentInspection> InspectAsync(
            string selectedPath, long maximumBytes, CancellationToken cancellationToken,
            SelectedFileContentInspectionMode mode = SelectedFileContentInspectionMode.CaptureBytes)
        {
            Paths.Add(selectedPath);
            Assert.Equal(SelectedFileContentInspectionMode.IdentityOnly, mode);
            onInspect?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            if (failure is not null)
            {
                throw failure;
            }
            SelectedFileContentInspection result = await _inner.InspectAsync(
                selectedPath, maximumBytes, cancellationToken, mode);
            Assert.Null(result.AcceptedBytes);
            return result;
        }
    }

    private sealed class RecordingFileDestinations(Action? beforePrepare = null) : ICompositionExecutionDestinationProvider
    {
        private readonly ProtectedCompositionDestinationProvider _inner = new();

        internal int Calls { get; private set; }

        public CompositionExecutionDestination Prepare(CompositionExecutionDestinationRequest request)
        {
            Calls++;
            beforePrepare?.Invoke();
            return _inner.Prepare(request);
        }
    }
}
