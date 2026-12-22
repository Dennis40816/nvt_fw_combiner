// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.Files;

/// <summary>Bundle path protection preserves trunk behavior outside the mandatory intermediate.</summary>
public sealed partial class AtomicBundleCompositionOutputWriterTests
{
    /// <summary>Report aliases do not prevent other bundle artifacts from being committed.</summary>
    [Theory]
    [InlineData("output.bin", false)]
    [InlineData("delivery.bin", false)]
    [InlineData("source.bin", false)]
    [InlineData("output.bin", true)]
    [InlineData("delivery.bin", true)]
    [InlineData("source.bin", true)]
    public async Task NonIntermediateReportAliasesRemainCommittableAsync(string reportFileName, bool includeIntermediate)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (AtomicBundleCompositionOutputWriter writer, CompositionOutputBundleCommitArtifact[] artifacts) =
            CreatePathProtectionBundle(workspace, includeIntermediate, workspace.PathFor("input.bin"),
                new ProtectedPathGuard.ProtectedPath(Path.Combine(workspace.Root, "bundle", reportFileName), "CLI report"));

        writer.EnsureCanCommit("output.bin", null);
        CompositionOutputCommitReceipt receipt = await writer.CommitBundleAsync("output.bin",
            new ReadOnlyMemory<byte>([1]), artifacts, TestContext.Current.CancellationToken);

        Assert.Equal(Path.Combine(workspace.Root, "bundle", "output.bin"), receipt.OutputId);
        Assert.True(File.Exists(Path.Combine(workspace.Root, "bundle", reportFileName)));
        Assert.Equal(includeIntermediate ? 4 : 3, Directory.EnumerateFiles(workspace.PathFor("bundle")).Count());
        _ = Assert.Single(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    /// <summary>Accepted source identities retain their original exception and fail before staging.</summary>
    [Theory]
    [InlineData("output.bin", "Bundle output path", "outputFileName", false)]
    [InlineData("delivery.bin", "Bundle source path", "sourceNames", false)]
    [InlineData("source.bin", "Bundle source path", "sourceNames", false)]
    [InlineData("output.bin", "Bundle output path", "outputFileName", true)]
    [InlineData("delivery.bin", "Bundle source path", "sourceNames", true)]
    [InlineData("source.bin", "Bundle source path", "sourceNames", true)]
    public async Task AcceptedSourceAliasesKeepOriginalRefusalBeforePublicationAsync(
        string fileName, string description, string parameterName, bool includeIntermediate)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (AtomicBundleCompositionOutputWriter writer, CompositionOutputBundleCommitArtifact[] artifacts) =
            CreatePathProtectionBundle(workspace, includeIntermediate, Path.Combine(workspace.Root, "bundle", fileName));

        ArgumentException preflightFailure = Assert.Throws<ArgumentException>(
            () => writer.EnsureCanCommit("output.bin", null));
        ArgumentException commitFailure = await Assert.ThrowsAsync<ArgumentException>(() => writer.CommitBundleAsync(
            "output.bin", new ReadOnlyMemory<byte>([1]), artifacts, TestContext.Current.CancellationToken).AsTask());

        Assert.Equal(parameterName, preflightFailure.ParamName);
        Assert.Equal(new ArgumentException($"{description} must not overwrite accepted source 'source'.", parameterName).Message,
            preflightFailure.Message);
        Assert.Equal(preflightFailure.Message, commitFailure.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    /// <summary>Extra report, input and reference protection remains mandatory for the intermediate before publication.</summary>
    [Theory]
    [InlineData("CLI report")]
    [InlineData("input artifact 'input'")]
    [InlineData("reference firmware")]
    public async Task IntermediateProtectedAliasesRemainTypedAndPublishNothingAsync(string description)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (AtomicBundleCompositionOutputWriter writer, CompositionOutputBundleCommitArtifact[] artifacts) =
            CreatePathProtectionBundle(workspace, includeIntermediate: true, workspace.PathFor("input.bin"),
                new ProtectedPathGuard.ProtectedPath(Path.Combine(workspace.Root, "bundle", "dummy.bin"), description));

        CompositionPreRunRefusalException preflightFailure = Assert.Throws<CompositionPreRunRefusalException>(
            () => writer.EnsureCanCommit("output.bin", null));
        CompositionPreRunRefusalException commitFailure = await Assert.ThrowsAsync<CompositionPreRunRefusalException>(
            () => writer.CommitBundleAsync("output.bin", new ReadOnlyMemory<byte>([1]), artifacts,
                TestContext.Current.CancellationToken).AsTask());

        Assert.Equal("ab-merge.intermediate.destination-refused", Assert.Single(preflightFailure.Issues).Code);
        Assert.Equal("ab-merge.intermediate.destination-refused", Assert.Single(commitFailure.Issues).Code);
        Assert.Contains($"Bundle source path must not overwrite {description}.", preflightFailure.Message, StringComparison.Ordinal);
        Assert.Equal(preflightFailure.Message, commitFailure.Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(workspace.Root));
    }

    private static (AtomicBundleCompositionOutputWriter Writer, CompositionOutputBundleCommitArtifact[] Artifacts)
        CreatePathProtectionBundle(TempWorkspace workspace, bool includeIntermediate, string acceptedIdentity,
            params ProtectedPathGuard.ProtectedPath[] additionalProtectedPaths)
    {
        AtomicBundlePlannedArtifact delivery = new("additional-delivery", "delivery", "delivery.bin");
        AtomicBundlePlannedArtifact[] plannedArtifacts = includeIntermediate
            ? [delivery, new AtomicBundlePlannedArtifact("intermediate", "ab-dummy-dp", "dummy.bin")]
            : [delivery];
        AtomicBundleCompositionOutputWriter writer = new(workspace.Root, "bundle",
            [new AtomicBundleArtifact("source", "source.bin", acceptedIdentity, [3])],
            additionalArtifacts: plannedArtifacts, additionalProtectedPaths: additionalProtectedPaths);
        CompositionOutputBundleCommitArtifact[] artifacts = [.. plannedArtifacts.Select(static artifact =>
            new CompositionOutputBundleCommitArtifact(artifact.Role, artifact.BindingId, artifact.SuggestedFileName,
                new ReadOnlyMemory<byte>([2])))];
        return (writer, artifacts);
    }
}
