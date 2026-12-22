using System.Text;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class GeneralWorkflowTests
{
    private static void AssertMappingIdsFollowTheRows(MergePresentationViewModel merge)
    {
        for (int index = 0; index < merge.GeneralMergeMappings.Count; index++)
        {
            Assert.Equal($"customized-merge-map-{index + 1}", merge.GeneralMergeMappings[index].MappingId);
            Assert.Equal(index + 1, merge.GeneralMergeMappings[index].Index);
        }
    }

    /// <summary>A script reads a source by its binding name, so a loaded rule must start at map-1 and stay there on every load.</summary>
    [AvaloniaFact]
    public async Task OpeningARuleNumbersItsSourcesFromOne()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        string path = workspace.Write("layout.json", Encoding.UTF8.GetBytes(RuleJson));

        Assert.True(await merge.OpenRuleAsync(path));
        Assert.Equal(2, merge.GeneralMergeMappings.Count);
        AssertMappingIdsFollowTheRows(merge);

        Assert.True(await merge.OpenRuleAsync(path));
        Assert.Equal(2, merge.GeneralMergeMappings.Count);
        AssertMappingIdsFollowTheRows(merge);
    }

    /// <summary>Removing any source moves the sources after it up, so the names stay 1 to n and a new source takes the next one.</summary>
    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task RemovingASourceRenumbersTheBindingNamesThatFollow(int removed)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        Assert.True(await merge.OpenRuleAsync(workspace.Write("layout.json", Encoding.UTF8.GetBytes(RuleJson))));
        merge.AddGeneralMergeMapping();
        GeneralMergeMappingViewModel[] before = [.. merge.GeneralMergeMappings];
        Assert.Equal(3, before.Length);
        AssertMappingIdsFollowTheRows(merge);

        Assert.True(merge.RemoveGeneralMapping(before[removed]));

        Assert.Equal(before.Where((_, index) => index != removed), merge.GeneralMergeMappings);
        AssertMappingIdsFollowTheRows(merge);

        merge.AddGeneralMergeMapping();
        Assert.Equal(3, merge.GeneralMergeMappings.Count);
        AssertMappingIdsFollowTheRows(merge);
    }

    /// <summary>A source that moved up accepts its file by the new name.</summary>
    [AvaloniaFact]
    public async Task AMovedSourceAcceptsItsFileByTheNewName()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        Assert.True(await merge.OpenRuleAsync(workspace.Write("layout.json", Encoding.UTF8.GetBytes(RuleJson))));
        GeneralMergeMappingViewModel right = merge.GeneralMergeMappings[1];
        Assert.Equal("customized-merge-map-2", right.MappingId);
        string path = workspace.Write("right.bin", [4, 5, 6]);

        Assert.True(merge.RemoveGeneralMapping(merge.GeneralMergeMappings[0]));
        Assert.Equal("customized-merge-map-1", right.MappingId);
        await shell.WorkflowSession.SetSlotFileAsync("customized-merge-map-1", path, TestContext.Current.CancellationToken);

        Assert.Equal(path, right.FilePath);
        Assert.Equal(FileStamp.FromBytes([4, 5, 6]), right.AcceptedFileStamp);
        Assert.True(merge.CanBuildMerge, merge.MergeReadinessStatus);
        await merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>With a file in every source, removing the first one leaves the survivor with its own file, and the build uses only that file.</summary>
    [AvaloniaFact]
    public async Task RemovingABoundSourceKeepsTheSurvivorsOwnFile()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        MainWindowViewModel shell = CreateRulePage();
        MergePresentationViewModel merge = shell.Merge;
        string leftPath = workspace.Write("left.bin", [1, 2, 3]);
        string rightPath = workspace.Write("right.bin", [4, 5, 6]);
        Assert.True(await merge.OpenRuleAsync(workspace.Write("layout.json", Encoding.UTF8.GetBytes(RuleJson))));
        await BindRuleRowAsync(shell, 0, leftPath);
        await BindRuleRowAsync(shell, 1, rightPath);
        GeneralMergeMappingViewModel right = merge.GeneralMergeMappings[1];
        Assert.True(merge.CanBuildMerge, merge.MergeReadinessStatus);

        shell.WorkflowSession.RemoveGeneralMappingRow(merge.GeneralMergeMappings[0]);
        await merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Same(right, Assert.Single(merge.GeneralMergeMappings));
        Assert.Equal("customized-merge-map-1", right.MappingId);
        Assert.Equal(rightPath, right.FilePath);
        Assert.Equal(FileStamp.FromBytes([4, 5, 6]), right.AcceptedFileStamp);
        Assert.False(right.HasIssue);
        // The rule copies right[0..3) to 0xA. Without the left source every other byte is the fill 0xA5.
        byte[] expected = [.. Enumerable.Repeat((byte)0xA5, 0x10)];
        expected[0xA] = 4;
        expected[0xB] = 5;
        expected[0xC] = 6;
        Assert.Equal(expected, await BuildRulePageAsync(shell, workspace.PathFor("survivor.bin")));
    }
}
