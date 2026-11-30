// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.IcOverrides;
using NvtFwCombiner.Profiles.IcReload;
using static NvtFwCombiner.ProfileContract.Tests.IcOverrides.IcOverrideTestData;

namespace NvtFwCombiner.ProfileContract.Tests.IcOverrides;

/// <summary>Pins the reloader's logical-path and complete-snapshot admission boundary.</summary>
public sealed partial class IcPartialReloadTests
{
    /// <summary>Initial user input cannot escape the logical tree or publish a partial snapshot.</summary>
    [Theory]
    [InlineData("../ic/a.yaml")]
    [InlineData("ic/../../outside.yaml")]
    [InlineData("/ic/a.yaml")]
    [InlineData("\\\\outside\\ic\\a.yaml")]
    public void EscapingInitialUserPathReturnsTypedFailureWithoutSnapshot(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        IcTreeUpdateResult result = IcTreeReloader.Create(Sources(), [new IcFileSource(path, Ic("A", true))], Bases);

        Assert.False(result.Succeeded);
        Assert.Null(result.Snapshot);
        IcChangeIssue issue = Assert.Single(result.Issues);
        Assert.Equal(IcChangeIssueCode.SourceValidation, issue.Code);
        Assert.Equal(IcFileErrorCode.InvalidDocument, issue.SourceError?.Code);
        Assert.Equal(path.Replace('\\', '/'), issue.Subject);
        Assert.Empty(result.ParsedSourcePaths);
        Assert.Empty(result.RecomputedIcPaths);
    }

    /// <summary>A truncated replacement rejects the whole batch and retains every previous value.</summary>
    [Fact]
    public void TruncatedUserCopyKeepsLastGoodSnapshotAndPublishesNoBatchMembers()
    {
        IcTreeSnapshot previous = Snapshot();
        string validEdit = Ic("A", true).Replace("size: \"0x10\"", "size: \"0x20\"", StringComparison.Ordinal);
        string complete = Ic("B", true);
        string truncated = complete[..complete.IndexOf("layouts:", StringComparison.Ordinal)];

        IcTreeUpdateResult result = IcTreeReloader.Recompute(previous,
            [new IcUserFileChange("ic/a.yaml", validEdit), new IcUserFileChange("ic/b.yaml", truncated)]);

        Assert.False(result.Succeeded);
        Assert.Same(previous, result.Snapshot);
        IcChangeIssue issue = Assert.Single(result.Issues);
        Assert.Equal(IcChangeIssueCode.SourceValidation, issue.Code);
        Assert.Equal("ic/b.yaml", issue.Mark.SourcePath);
        Assert.Equal(IcFileErrorCode.MissingField, issue.SourceError?.Code);
        Assert.Empty(result.ParsedSourcePaths);
        Assert.Empty(result.RecomputedIcPaths);
        Assert.Empty(previous.UserSources);
        Assert.Equal(0x10L, previous.Units["A"].Facts.Layouts["main"].Size.Length);
    }
}
