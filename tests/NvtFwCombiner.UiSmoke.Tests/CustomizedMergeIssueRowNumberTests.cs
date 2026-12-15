// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>An issue names a Customized Merge source the way its card does, with the current number.</summary>
public sealed class CustomizedMergeIssueRowNumberTests
{
    /// <summary>The issue location and the card title use one wording in both languages.</summary>
    [AvaloniaTheory]
    [InlineData(false, "Source 2")]
    [InlineData(true, "來源 2")]
    public void IssueLocationUsesTheSourceCardName(bool chinese, string expected)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        Assert.Equal(expected, MergeIssueText.Mapping(2, ShellTextResources.For(language)));
        Assert.Equal(expected, new SourceCardTextResources(language).Source(2));
    }

    /// <summary>After the first source is removed, the issue location of the next source carries its new number.</summary>
    [AvaloniaFact]
    public async Task IssueLocationFollowsTheCurrentNumberAfterARemoval()
    {
        using var workspace = TempWorkspace.Create("issue-location-after-remove");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeMappingViewModel first = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        GeneralMergeMappingViewModel second = host.Shell.Merge.GeneralMergeMappings[^1];
        Assert.Equal("customized-merge-map-1", first.MappingId);
        Assert.Equal("customized-merge-map-2", second.MappingId);
        Assert.Equal("Source 2", host.Shell.Merge.Issues.LocationName(second.MappingId));

        Assert.True(host.Shell.Merge.RemoveGeneralMapping(first));

        Assert.Equal("customized-merge-map-2", Assert.Single(host.Shell.Merge.GeneralMergeMappings).MappingId);
        Assert.Equal("Source 1", host.Shell.Merge.Issues.LocationName(second.MappingId));

        host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        Assert.Equal("customized-merge-map-3", host.Shell.Merge.GeneralMergeMappings[^1].MappingId);
    }
}
