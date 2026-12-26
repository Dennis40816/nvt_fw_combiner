// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Whole-page AB clear keeps the real cards and output preview at their fresh-page state.</summary>
public sealed class AbMergePageClearTests
{
    /// <summary>Completed and late inspection results cannot restore any of the three cleared inputs.</summary>
    [AvaloniaTheory(Timeout = 90000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClearKeepsAllThreeInputsAndOutputAtFreshPageState(bool clearDuringLastInspection)
    {
        using var workspace = TempWorkspace.Create("ab-page-clear");
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ab-merge", "nt51929-ab-t05-d06");
        string[] slotIds = [CompositionAddressSpaceIds.DpAbInput, CompositionAddressSpaceIds.TpAInput, CompositionAddressSpaceIds.TpBInput];
        string[] paths = [.. slotIds.Select(id => CanonicalGoldenTestData.ArtifactPath(
            fixture.GetProperty("artifacts").EnumerateArray().Single(artifact => artifact.GetProperty("artifactId").GetString() == id)))];
        // This golden uses one TP file for both banks; give B its own path so only the last selection is held.
        string bPath = workspace.PathFor("ab-clear-tp-b.bin");
        File.Copy(paths[2], bPath);
        paths[2] = bPath;
        string[] names = [.. paths.Select(static path => Path.GetFileName(path))];
        CtrlRamWorkflowTests.DelayedPathFirmwareInspection? inspection = null;
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            firmwareInspectionDecorator: inner => inspection = new(inner, paths[2]));
        Assert.NotNull(inspection);
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        await host.SettleAsync();
        OutputLayoutPanelModel freshLayout = host.Model;
        string[][] freshCards = [.. Cards().Select(CardText)];
        Assert.Equal(3, freshCards.Length);

        await host.Shell.WorkflowSession.SetSlotFileAsync(slotIds[0], paths[0], TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync(slotIds[1], paths[1], TestContext.Current.CancellationToken);
        Task lastSelection = host.Shell.WorkflowSession.SetSlotFileAsync(slotIds[2], paths[2], TestContext.Current.CancellationToken);
        try
        {
            await inspection.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.False(lastSelection.IsCompleted);
            Assert.True(host.Shell.Merge.Inspection.IsRunning);
            Assert.All(host.Shell.Merge.AbMergeSlots, static slot => Assert.True(slot.HasFile));
            if (!clearDuringLastInspection)
            {
                inspection.Release();
                await lastSelection.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                await host.SettleAsync();
                Assert.Equal(WorkflowInspectionAttemptState.Succeeded, host.Shell.Merge.Inspection.State);
                Assert.All(host.Shell.Merge.AbMergeSlots, static slot => Assert.NotNull(slot.CurrentInspectionProjection));
                Assert.NotEmpty(host.Model.Layout!.AfterSegments);
                Assert.NotEmpty(host.Model.Nodes);
            }
            host.Render();
            Assert.All(names, name => Assert.Contains(host.Window.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text?.Contains(name, StringComparison.Ordinal) == true));

            // The whole-page Clear is the navigation confirmation, rather than an individual card's trash button.
            host.Shell.ShowHomeCommand.Execute(null);
            host.Render();
            Assert.True(host.Shell.Navigation.IsNavigationClearConfirmationOpen);
            Button clear = Assert.Single(host.Window.GetVisualDescendants().OfType<Button>(),
                button => button.IsEffectivelyVisible && ReferenceEquals(button.Command, host.Shell.Navigation.ConfirmNavigationAndClearCommand));
            Assert.Equal(host.Shell.Text.NavigationClearConfirmLabel, clear.Content);
            Assert.True(clear.Focus());
            host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Assert.Equal(ShellPage.Home, host.Shell.SelectedPage);
            host.Shell.ShowMergeCommand.Execute(null);
            host.Render();
            AssertBlank();
        }
        finally
        {
            inspection.Release();
            await lastSelection.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }

        await host.SettleAsync();
        AssertBlank();
        // Let queued bindings, progress and delayed window callbacks run after the inspection has settled.
        await Task.Delay(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        AssertBlank();

        FirmwareSlotCard[] Cards()
        {
            return [.. host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>()
                .Where(static card => card.IsEffectivelyVisible)];
        }

        static string[] CardText(FirmwareSlotCard card)
        {
            return [.. card.GetVisualDescendants().OfType<TextBlock>()
                .Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text ?? string.Empty)];
        }

        void AssertBlank()
        {
            Assert.Equal(ShellPage.Merge, host.Shell.SelectedPage);
            Assert.Equal(ExperienceIds.AbMerge, host.Shell.Merge.SelectedMergeMode);
            Assert.All(host.Shell.Merge.AbMergeSlots, static slot =>
            {
                Assert.False(slot.HasFile);
                Assert.Null(slot.FilePath);
                Assert.Null(slot.CurrentInspectionProjection);
                Assert.Empty(slot.FirmwareFacts);
            });
            FirmwareSlotCard[] cards = Cards();
            Assert.Equal(3, cards.Length);
            for (int index = 0; index < cards.Length; index++)
            {
                Assert.False(cards[index].Display.HasFile);
                Assert.False(cards[index].Display.HasFirmwareFacts);
                Assert.Equal(freshCards[index], CardText(cards[index]));
            }
            Assert.Equivalent(freshLayout, host.Model, strict: true);
            Assert.False(host.Shell.Merge.CanBuildMerge);
            string[] windowText = [.. host.Window.GetVisualDescendants().OfType<TextBlock>().Select(static text => text.Text ?? string.Empty),
                .. host.Window.GetVisualDescendants().OfType<TextBox>().Select(static text => text.Text ?? string.Empty)];
            Assert.All(names, name => Assert.DoesNotContain(windowText, text => text.Contains(name, StringComparison.Ordinal)));
        }

    }
}
