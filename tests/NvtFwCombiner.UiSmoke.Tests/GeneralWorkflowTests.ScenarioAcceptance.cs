// Copyright (c) 2026. All rights reserved.

using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>General Merge initializer and accepted-source acceptance scenarios.</summary>
public sealed partial class GeneralWorkflowTests
{
    /// <summary>A context round trip preserves explicitly authored capacity and fill.</summary>
    [AvaloniaFact]
    public async Task GeneralMergeContextRefreshPreservesCustomInitializer()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        host.Shell.Merge.GeneralMergeOutputLength = "0x10000";
        host.Shell.Merge.GeneralMergeOutputFillByte = "0xA5";
        await host.SettleAsync();
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);

        host.Shell.WorkflowSession.SelectedIc = "NT51926";
        await host.SettleAsync();
        host.Shell.WorkflowSession.SelectedIc = "NT51929";
        await host.SettleAsync();

        Assert.Equal("0x10000", host.Shell.Merge.GeneralMergeOutputLength);
        Assert.Equal("0xA5", host.Shell.Merge.GeneralMergeOutputFillByte);
        GeneralMergeDraftState draft = Assert.IsType<GeneralMergeDraftState>(
            host.Shell.Merge.CurrentIssueSession!.DraftState);
        Assert.Equal(0x10000, draft.OutputInitializer.Capacity);
        Assert.Equal(0xA5, draft.OutputInitializer.FillByte);
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);
    }

    /// <summary>An address edit after disk mutation retains accepted bytes and emits the current Build warning.</summary>
    [AvaloniaFact]
    public async Task GeneralMergeAddressEditAfterDiskChangeUsesAcceptedBytes()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeMappingViewModel mapping = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        mapping.TargetStartAddress = "0x4";
        host.Shell.Merge.GeneralMergeOutputLength = "0x10";
        await host.SettleAsync();
        FileStamp? accepted = mapping.AcceptedFileStamp;
        string source = workspace.Write("source.bin", [0x20, 0x21, 0x22, 0x23]);
        mapping.TargetStartAddress = "0x8";
        await host.SettleAsync();
        Assert.Equal(accepted, mapping.AcceptedFileStamp);
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);
        string output = workspace.PathFor(Path.Combine("delivery", "output.bin"));
        _ = Directory.CreateDirectory(Path.GetDirectoryName(output)!);

        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        await host.Shell.ConfirmLooseBuildAsync(output);

        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded, host.Shell.RunSession.LastRunResult.Detail);
        Assert.Equal(accepted, mapping.AcceptedFileStamp);
        ReportLineViewModel warning = Assert.Single(host.Shell.Reports.LoadedReport.Issues);
        Assert.Equal(GeneralSelectedFileWarningCodes.Changed, warning.Title);
        Assert.Equal(mapping.MappingId, warning.Meta);
        Assert.True(warning.IsWarning);
        Assert.Contains(FileStamp.FromBytes([0x10, 0x11, 0x12, 0x13]).Sha256[..12], warning.CodeBlock,
            StringComparison.Ordinal);
        Assert.Contains(FileStamp.FromBytes([0x20, 0x21, 0x22, 0x23]).Sha256[..12], warning.CodeBlock,
            StringComparison.Ordinal);
        byte[] expected = [.. Enumerable.Repeat((byte)0xFF, 16)];
        byte[] acceptedBytes = [0x10, 0x11, 0x12, 0x13];
        acceptedBytes.CopyTo(expected, 8);
        using BinaryReader outputReader = new(File.OpenRead(output));
        using BinaryReader sourceReader = new(File.OpenRead(source));
        Assert.Equal(expected, outputReader.ReadBytes(32));
        Assert.Equal([0x20, 0x21, 0x22, 0x23], sourceReader.ReadBytes(16));
        // The test host keeps its own state files in the workspace root, so the delivery folder is checked alone.
        Assert.Equal([output], Directory.GetFileSystemEntries(Path.GetDirectoryName(output)!));
        Assert.True(File.Exists(source));
    }
}
