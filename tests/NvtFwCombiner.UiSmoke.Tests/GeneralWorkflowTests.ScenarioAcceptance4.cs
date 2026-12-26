// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Visible Customized Merge authoring refusals and pending recapture acceptance.</summary>
public sealed partial class GeneralWorkflowTests
{
    /// <summary>Invalid row lengths keep the canonical reason visible and block execution.</summary>
    [AvaloniaTheory]
    [InlineData("0")]
    [InlineData("0x")]
    [InlineData("0x8000000000000000")]
    public async Task GeneralMergeInvalidLengthShowsVisibleDiagnosis(string length)
    {
        ArgumentNullException.ThrowIfNull(length);
        using var workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeMappingViewModel mapping = Assert.Single(host.Shell.Merge.GeneralMergeMappings);

        mapping.Length = length;
        await host.SettleAsync();

        Assert.True(mapping.HasAuthoringIssue);
        Assert.True(mapping.HasIssue);
        Assert.False(string.IsNullOrWhiteSpace(mapping.IssueMessage));
        Assert.Equal($"The mapping range is invalid.\n{mapping.DisplayName} · Source start: {mapping.SourceStartAddress} · " +
            $"Output start: {mapping.TargetStartAddress} · Length: {mapping.Length}\nCheck both start addresses and enter a positive length.", mapping.IssueMessage);
        Assert.DoesNotContain(mapping.MappingId, mapping.IssueMessage, StringComparison.Ordinal);
        Assert.Contains(host.Window.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == mapping.IssueMessage);
        Assert.False(host.Shell.Merge.CanBuildMerge);
        Assert.False(host.Shell.Merge.PreviewMergeCommand.CanExecute(null));

        mapping.Length = "0x4";
        await host.SettleAsync();
        Assert.False(mapping.HasAuthoringIssue);
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);
    }

    /// <summary>Initializer failures display a localized sentence in the real window.</summary>
    [AvaloniaTheory]
    [InlineData("0", "0xFF", "InitializerCapacityInvalid")]
    [InlineData("2147483648", "0xFF", "InitializerCapacityUnsupported")]
    [InlineData("0x40000", "0x100", "InitializerFillByteInvalid")]
    public async Task GeneralMergeInvalidInitializerShowsVisibleDiagnosis(string capacity, string fill, string messageKey)
    {
        ArgumentNullException.ThrowIfNull(capacity);
        ArgumentNullException.ThrowIfNull(fill);
        ArgumentNullException.ThrowIfNull(messageKey);
        using var workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);

        host.Shell.Merge.GeneralMergeOutputLength = capacity;
        host.Shell.Merge.GeneralMergeOutputFillByte = fill;
        await host.SettleAsync();

        string message = host.Shell.Merge.Text.Format(messageKey,
            messageKey == "InitializerFillByteInvalid" ? host.Shell.Merge.GeneralMergeOutputFillByte : host.Shell.Merge.GeneralMergeOutputLength,
            GeneralMergeOutputInitializer.MaximumCapacity);
        Assert.Equal(message, host.Shell.Merge.Issues.GeneralMergeInitializerIssueMessage);
        Assert.Equal(3, message.Split('\n').Length);
        Assert.Contains(host.Window.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == message);
        Assert.False(host.Shell.Merge.CanBuildMerge);
        Assert.False(host.Shell.Merge.PreviewMergeCommand.CanExecute(null));

        host.Shell.Merge.GeneralMergeOutputLength = "0x40000";
        host.Shell.Merge.GeneralMergeOutputFillByte = "0xFF";
        await host.SettleAsync();
        Assert.DoesNotContain(host.Window.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == message);
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);
    }

    /// <summary>A selected source on a new row requires a visibly explained positive length.</summary>
    [AvaloniaFact]
    public async Task GeneralMergeNewZeroLengthRowShowsVisibleBlockingExplanation()
    {
        using var workspace = TempWorkspace.Create();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        GeneralMergeMappingViewModel mapping = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        Assert.Equal("0x00000", mapping.Length);

        await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write("new.bin", [1, 2]), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        Assert.True(mapping.HasFile);
        Assert.True(mapping.HasAuthoringIssue);
        Assert.Contains("positive", mapping.IssueMessage, StringComparison.Ordinal);
        Assert.Contains(host.Window.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == mapping.IssueMessage);
        Assert.False(host.Shell.Merge.CanBuildMerge);
        Assert.False(host.Shell.Merge.PreviewMergeCommand.CanExecute(null));

        host.Shell.SelectedLanguage = "Traditional Chinese";
        Assert.Equal($"映射範圍無效。\n{mapping.DisplayName} · 來源起始位址：{mapping.SourceStartAddress} · " +
            $"輸出起始位址：{mapping.TargetStartAddress} · 長度：{mapping.Length}\n請檢查兩個起始位址，並輸入大於零的長度。", mapping.IssueMessage);
    }

    /// <summary>Refreshing an accepted file stamp does not publish a false missing-input admission.</summary>
    [AvaloniaFact]
    public async Task GeneralMergePendingRecaptureDoesNotPublishMissingInputIssue()
    {
        using var workspace = TempWorkspace.Create();
        var host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        DelayedGeneralAuthoring delayed = new(host.GeneralAuthoring) { DelayMergePreparation = false };
        PresentationHostServices services = PresentationTestHost.CreateServices(
            ApplicationVersionProvider.InformationalVersion, host, _ => delayed);
        MainWindowViewModel shell = PresentationTestHost.PublishCanonicalCatalog(
            services, ShellViewModelFactory.Create(services, ShellLanguage.English));
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51926";
        shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        shell.Merge.GeneralMergeOutputLength = "0x10";
        GeneralMergeMappingViewModel mapping = Assert.Single(shell.Merge.GeneralMergeMappings);
        mapping.Length = "2";
        string path = workspace.Write("source.bin", [1, 2]);
        await shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId, path, TestContext.Current.CancellationToken);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        delayed.DelayMergePreparation = true;
        Task selection = shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId, path, TestContext.Current.CancellationToken);
        try
        {
            await delayed.FirstPreparationStarted.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(shell.Merge.Inspection.ActiveTask.IsCompleted);
            Assert.Null(mapping.AcceptedFileStamp);
            Assert.False(shell.Merge.CanBuildMerge);
            Assert.False(shell.Merge.PreviewMergeCommand.CanExecute(null));
            Assert.DoesNotContain(shell.Merge.GeneralMergeAdmission?.Issues ?? [],
                static issue => issue.Code == GeneralAuthoringIssueCodes.InputResourceMissing);
        }
        finally
        {
            delayed.ReleaseFirstPreparation();
            await selection.WaitAsync(TestContext.Current.CancellationToken);
            await shell.Merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
        }

        _ = Assert.NotNull(mapping.AcceptedFileStamp);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        Assert.True(shell.Merge.GeneralMergeAdmission!.IsAdmitted);
    }
}
