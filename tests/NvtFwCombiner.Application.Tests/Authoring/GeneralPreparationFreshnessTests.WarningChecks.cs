// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>General Merge Build checks identities without replacing accepted bytes.</summary>
public sealed partial class GeneralPreparationFreshnessTests
{
    /// <summary>Both same-size changes and length changes publish the complete identity prefixes.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task ChangedGeneralSelectionProducesWarningWithRowAndHashArguments(int currentLength)
    {
        FileStamp accepted = FileStamp.FromBytes(SourceBytes);
        FileStamp current = FileStamp.FromBytes(new byte[currentLength]);
        Inspector inspector = new() { CurrentIdentity = current };

        ImmutableArray<CompositionIssue> issues = await CheckWarningsAsync(inspector, Binding("row-1", accepted));

        CompositionIssue issue = Assert.Single(issues);
        Assert.Equal(GeneralSelectedFileWarningCodes.Changed, issue.Code);
        Assert.Equal(CompositionIssueSeverity.Warning, issue.Severity);
        Assert.Equal("row-1", issue.OperationId);
        Assert.Equal(["row-1", "source.bin", accepted.Sha256[..12], current.Sha256[..12]], issue.Arguments);
        Assert.Contains("accepted bytes", issue.Message, StringComparison.Ordinal);
        Assert.Equal(1, inspector.IdentityReads);
    }

    /// <summary>Different rows retain separate warnings while one distinct path is read only once.</summary>
    [Fact]
    public async Task SamePathInTwoRowsProducesTwoWarningsFromOneRead()
    {
        FileStamp accepted = FileStamp.FromBytes(SourceBytes);
        Inspector inspector = new() { CurrentIdentity = FileStamp.FromBytes([0x99]) };

        ImmutableArray<CompositionIssue> issues = await CheckWarningsAsync(inspector,
            Binding("row-1", accepted), Binding("row-2", accepted));

        Assert.Equal(["row-1", "row-2"], issues.Select(static issue => issue.OperationId));
        Assert.All(issues, static issue => Assert.Equal(CompositionIssueSeverity.Warning, issue.Severity));
        Assert.Equal(1, inspector.IdentityReads);
    }

    /// <summary>Every changed row is retained together, including rows using different paths.</summary>
    [Fact]
    public async Task TwoChangedPathsReturnBothWarnings()
    {
        FileStamp accepted = FileStamp.FromBytes(SourceBytes);
        Inspector inspector = new() { CurrentIdentity = FileStamp.FromBytes([0x99]) };

        ImmutableArray<CompositionIssue> issues = await CheckWarningsAsync(inspector,
            Binding("row-1", accepted), Binding("row-2", accepted, "other.bin"));

        Assert.Equal(["row-1", "row-2"], issues.Select(static issue => issue.OperationId));
        Assert.Equal(["source.bin", "other.bin"], issues.Select(static issue => issue.Arguments[1]));
        Assert.Equal(2, inspector.IdentityReads);
    }

    /// <summary>Missing, unreadable and unstable files are warnings with no invented current SHA.</summary>
    [Theory]
    [InlineData("missing")]
    [InlineData("denied")]
    [InlineData("security")]
    [InlineData("io")]
    [InlineData("invalid")]
    [InlineData("unsupported")]
    [InlineData("unstable")]
    [InlineData("size")]
    public async Task UnverifiableGeneralSelectionIsNonblockingAndReadsSharedPathOnce(string failure)
    {
        Inspector inspector = new() { IdentityFailure = IdentityFailure(failure) };
        FileStamp accepted = FileStamp.FromBytes(SourceBytes);

        ImmutableArray<CompositionIssue> issues = await CheckWarningsAsync(inspector,
            Binding("row-1", accepted), Binding("row-2", accepted));

        Assert.Equal(["row-1", "row-2"], issues.Select(static issue => issue.OperationId));
        Assert.All(issues, static issue =>
        {
            Assert.Equal(GeneralSelectedFileWarningCodes.Unavailable, issue.Code);
            Assert.Equal(CompositionIssueSeverity.Warning, issue.Severity);
            Assert.Equal(string.Empty, issue.Arguments[3]);
            Assert.DoesNotContain("run was not started", issue.Message, StringComparison.Ordinal);
        });
        Assert.Equal(1, inspector.IdentityReads);
    }

    /// <summary>Warnings have check-local lifetime and disappear when the content returns to its accepted identity.</summary>
    [Fact]
    public async Task RestoringAcceptedContentRemovesWarningOnNextCheck()
    {
        Inspector inspector = new() { CurrentIdentity = FileStamp.FromBytes([0x99]) };
        InputArtifactBinding binding = Binding("row-1", FileStamp.FromBytes(SourceBytes));
        _ = Assert.Single(await CheckWarningsAsync(inspector, binding));
        inspector.CurrentIdentity = FileStamp.FromBytes(SourceBytes);

        ImmutableArray<CompositionIssue> restored = await CheckWarningsAsync(inspector, binding);

        Assert.Empty(restored);
        Assert.Equal(2, inspector.IdentityReads);
    }

    /// <summary>A fresh accepted stamp for the same path removes the prior warning.</summary>
    [Fact]
    public async Task AcceptingCurrentIdentityRemovesWarningWithoutChangingPath()
    {
        FileStamp current = FileStamp.FromBytes([0x99]);
        Inspector inspector = new() { CurrentIdentity = current };
        _ = Assert.Single(await CheckWarningsAsync(inspector, Binding("row-1", FileStamp.FromBytes(SourceBytes))));

        ImmutableArray<CompositionIssue> rebound = await CheckWarningsAsync(inspector, Binding("row-1", current));

        Assert.Empty(rebound);
        Assert.Equal(2, inspector.IdentityReads);
    }

    /// <summary>Cancellation at entry performs no read and cannot become an unavailable-file warning.</summary>
    [Fact]
    public async Task CancelledGeneralFileCheckDoesNotReadOrWarn()
    {
        Inspector inspector = new();
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await AcceptedSessionCompositionExecution.WarnChangedGeneralSelectionsAsync(
                [Binding("row-1", FileStamp.FromBytes(SourceBytes))], inspector, cancellation.Token));

        Assert.Equal(0, inspector.IdentityReads);
    }

    /// <summary>Cancellation after a read takes precedence over both a completed stamp and an IO failure.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationDuringLastGeneralReadPropagates(bool failRead)
    {
        using CancellationTokenSource cancellation = new();
        Inspector inspector = new()
        {
            CurrentIdentity = FileStamp.FromBytes([0x99]),
            IdentityFailure = failRead ? new IOException("Synthetic read failure.") : null,
            DuringIdentityRead = cancellation.Cancel,
        };

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await AcceptedSessionCompositionExecution.WarnChangedGeneralSelectionsAsync(
                [Binding("row-1", FileStamp.FromBytes(SourceBytes))], inspector, cancellation.Token));

        Assert.Equal(1, inspector.IdentityReads);
    }

    /// <summary>The existing refusal contract remains an error for fixed workflows.</summary>
    [Fact]
    public async Task FixedSelectionCheckStillRefusesChangedContent()
    {
        Inspector inspector = new() { CurrentIdentity = FileStamp.FromBytes([0x99]) };

        ImmutableArray<CompositionIssue> issues = await AcceptedSessionCompositionExecution.CheckSelectedFilesAsync(
            [Binding("row-1", FileStamp.FromBytes(SourceBytes))], inspector, TestContext.Current.CancellationToken);

        CompositionIssue issue = Assert.Single(issues);
        Assert.Equal(CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch, issue.Code);
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
    }

    /// <summary>Screen projection preserves two row occurrences and their shared warning group.</summary>
    [Fact]
    public async Task SelectedFileSnapshotPreservesEveryChangedRow()
    {
        Inspector inspector = new() { CurrentIdentity = FileStamp.FromBytes([0x99]) };
        FileStamp accepted = FileStamp.FromBytes(SourceBytes);
        IReadOnlyList<CompositionIssue> warnings = await CheckWarningsAsync(inspector,
            Binding("row-1", accepted), Binding("row-2", accepted));
        CompositionIssueSnapshotIdentity identity = new(ExperienceIds.GeneralMerge, "synthetic-route",
            new AuthoringRevision(1), null, CompositionIssueStage.Authoring);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, new NvtFwCombiner.Application.Capabilities.CapabilityActionAvailability([])), [],
            selectedFileIssues: new(identity, warnings));

        Assert.Equal(["row-1", "row-2"], snapshot.Occurrences.Select(static item => item.OccurrenceId.Cause.SubjectId));
        Assert.Equal(2, snapshot.WarningOccurrenceCount);
        Assert.Equal(snapshot.Occurrences.Select(static item => item.OccurrenceId), Assert.Single(snapshot.Groups).Members);
        Assert.All(snapshot.Occurrences, static item => Assert.Equal(CompositionIssueSeverity.Warning, item.Severity));
    }

    /// <summary>Caller mutation cannot rewrite warning formatting facts already accepted by the issue.</summary>
    [Fact]
    public void SelectedFileWarningArgumentsAreImmutableCopies()
    {
        string[] arguments = ["row-1", "source.bin", "aaaaaaaaaaaa", "bbbbbbbbbbbb"];
        CompositionIssue warning = new(GeneralSelectedFileWarningCodes.Changed, "Accepted bytes retained.",
            "row-1", CompositionIssueSeverity.Warning, arguments);

        arguments[1] = "other.bin";

        Assert.Equal(["row-1", "source.bin", "aaaaaaaaaaaa", "bbbbbbbbbbbb"], warning.Arguments);
        IList<string> exposed = Assert.IsType<IList<string>>(warning.Arguments, exactMatch: false);
        _ = Assert.Throws<NotSupportedException>(() => exposed[1] = "mutated.bin");
    }

    private static InputArtifactBinding Binding(string rowId, FileStamp stamp, string path = SourcePath)
    {
        return new InputArtifactBinding(rowId, rowId, path, acceptedContentStamp: stamp);
    }

    private static ValueTask<ImmutableArray<CompositionIssue>> CheckWarningsAsync(
        Inspector inspector, params InputArtifactBinding[] bindings)
    {
        return AcceptedSessionCompositionExecution.WarnChangedGeneralSelectionsAsync(
            bindings, inspector, TestContext.Current.CancellationToken);
    }

    private static Exception IdentityFailure(string kind)
    {
        return kind switch
        {
            "missing" => new FileNotFoundException("Synthetic missing file."),
            "denied" => new UnauthorizedAccessException("Synthetic denied file."),
            "security" => new System.Security.SecurityException("Synthetic security refusal."),
            "io" => new IOException("Synthetic read failure."),
            "invalid" => new ArgumentException("Synthetic invalid path."),
            "unsupported" => new NotSupportedException("Synthetic unsupported path."),
            "unstable" => new SelectedFileChangedDuringInspectionException(),
            "size" => new SelectedFileSizeLimitExceededException(4, 3),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }
}
