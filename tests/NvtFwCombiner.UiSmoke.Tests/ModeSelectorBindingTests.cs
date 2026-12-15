using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises the live TwoWay binding used by the workflow mode selectors.</summary>
public sealed class ModeSelectorBindingTests
{
    /// <summary>The first Replace selection renders the row title and detail before any Report view opens.</summary>
    [AvaloniaFact]
    public async Task FirstReplaceSelectionRendersRowsWithoutOpeningReport()
    {
        using var workspace = TestSupport.TempWorkspace.Create();
        MainWindowViewModel viewModel = await CreateViewModelAsync();
        viewModel.ShowReplaceCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51927";
        viewModel.WorkflowSession.SelectedNumber = "3";
        viewModel.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
        FirmwareSlotViewModel slot = viewModel.Replace.ReplaceSlots.Single(candidate => candidate.Title == "VN CtrlRAM (Shared)");
        await viewModel.WorkflowSession.SetSlotFileAsync(
            slot.SlotId, workspace.Write("vn.bin", [0x00]), TestContext.Current.CancellationToken);
        ReportLineViewModel row = Assert.Single(viewModel.Replace.ReplaceSelectionRows);
        viewModel.Replace.ShowReplaceSelectionCommand.Execute(null);

        var modal = new ReplaceSelectionModal { DataContext = viewModel.Replace };
        var window = new Window
        {
            Width = 900,
            Height = 700,
            Content = modal,
        };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            Assert.True(modal.IsEffectivelyVisible);
            TextBlock[] rendered = [.. modal.GetVisualDescendants().OfType<TextBlock>()
                .Where(block => block.IsEffectivelyVisible)];
            Assert.Contains(rendered, block => block.Text == row.Title);
            Assert.Contains(rendered, block => block.Text == row.Detail);
            Assert.DoesNotContain(rendered, block => block.Text == typeof(ReportLineViewModel).FullName);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>A real user interaction on the production Merge selector publishes AB Code once.</summary>
    [AvaloniaFact]
    public async Task ProductionMergeModeSelectorPointerSelectionPublishesAbCodeOnce()
    {
        MainWindowViewModel viewModel = await CreateViewModelAsync();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        viewModel.MessageCenter.ToggleDebugActivityCommand.Execute(null);
        PresentationHostServices services = PresentationTestHost.CreateServices("ui-smoke");
        using var window = new MainWindow(
            UiLaunchOptions.Empty,
            StartupTraceSession.Disabled,
            services,
            ShellPreferenceSnapshot.Default)
        {
            DataContext = viewModel,
        };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            ComboBox selector = Assert.Single(
                window.GetVisualDescendants().OfType<ComboBox>(),
                candidate => candidate.IsVisible && ReferenceEquals(candidate.DataContext, viewModel.Merge));
            Assert.Equal(ExperienceIds.StandardMerge, selector.SelectedItem);
            Assert.DoesNotContain(ExperienceIds.GeneralMerge, selector.Items.Cast<string>());
            Assert.Contains(ExperienceIds.GeneralMerge, viewModel.Merge.MergeModeChoices);
            object? originalItemsSource = selector.ItemsSource;
            Assert.NotNull(originalItemsSource);
            int modeActivityCount = viewModel.MessageCenter.ActivityItems.Count(static item =>
                item.Title == "Mode selected");

            SelectAbCodeThroughUserInput(window, selector);
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();

            Assert.Same(originalItemsSource, selector.ItemsSource);
            Assert.Equal(ExperienceIds.AbMerge, selector.SelectedItem);
            Assert.Equal(ExperienceIds.AbMerge, viewModel.Merge.SelectedMergeMode);
            Assert.Equal(ShellPage.Merge, viewModel.SelectedPage);
            Assert.True(Assert.IsType<ContentControl>(
                window.FindControl<ContentControl>("MergePageHost"),
                exactMatch: false).IsVisible);
            Assert.True(viewModel.Merge.IsAbCodeMergeModeSelected);
            Assert.Equal(3, viewModel.Merge.MergeSlots.Count);
            Assert.All(viewModel.Merge.MergeSlots, static slot => Assert.NotEmpty(slot.SlotId));
            Assert.Contains(
                window.GetVisualDescendants().OfType<TextBlock>(),
                candidate => candidate.IsVisible && candidate.Text == viewModel.Text.AbCodeMergeTitle);
            Assert.Equal(modeActivityCount + 1, viewModel.MessageCenter.ActivityItems.Count(static item =>
                item.Title == "Mode selected"));

            viewModel.ShowReplaceCommand.Execute(null);
            viewModel.WorkflowSession.SelectedIc = "NT51926";
            Dispatcher.UIThread.RunJobs();
            ComboBox replaceSelector = Assert.Single(
                window.GetVisualDescendants().OfType<ComboBox>(),
                candidate => candidate.IsEffectivelyVisible && ReferenceEquals(candidate.DataContext, viewModel.Replace));
            Assert.Equal(ExperienceIds.CtrlRamReplace, Assert.Single(replaceSelector.Items.Cast<string>()));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>The first Merge selection remains accepted without replacing its choices mid-event.</summary>
    [AvaloniaFact]
    public async Task FirstMergeModeSelectionAfterPageEntryRemainsSelected()
    {
        MainWindowViewModel viewModel = await CreateViewModelAsync();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        ComboBox selector = BindMergeModeSelector(viewModel);
        ComboBox deviceSelector = BindDeviceSelector(viewModel);
        var modeChoiceChanges = new List<string>();
        TrackCollection(
            Assert.IsType<System.Collections.Specialized.INotifyCollectionChanged>(
                viewModel.Merge.MergeModeChoices,
                exactMatch: false),
            modeChoiceChanges);
        Assert.Contains("NT51926", viewModel.WorkflowSession.IcChoices);
        viewModel.MessageCenter.ToggleDebugActivityCommand.Execute(null);
        int modeActivityCount = viewModel.MessageCenter.ActivityItems.Count(static item =>
            item.Title == "Mode selected");
        object? originalItemsSource = selector.ItemsSource;
        Assert.NotNull(originalItemsSource);
        var mergeChanges = new List<string>();
        var replaceChanges = new List<string>();
        var workflowChanges = new List<string>();
        Track(viewModel.Merge, mergeChanges);
        Track(viewModel.Replace, replaceChanges);
        Track(viewModel.WorkflowSession, workflowChanges);

        selector.SelectedItem = ExperienceIds.AbMerge;
        Dispatcher.UIThread.RunJobs();

        Assert.Same(originalItemsSource, selector.ItemsSource);
        Assert.Equal(ExperienceIds.AbMerge, viewModel.Merge.SelectedMergeMode);
        Assert.Equal(ExperienceIds.AbMerge, selector.SelectedItem);
        Assert.Equal("NT51950", deviceSelector.SelectedItem);
        Assert.Contains("NT51950", viewModel.WorkflowSession.IcChoices);
        Assert.DoesNotContain("NT51926", viewModel.WorkflowSession.IcChoices);
        Assert.Equal(modeActivityCount + 1, viewModel.MessageCenter.ActivityItems.Count(static item =>
            item.Title == "Mode selected"));
        Assert.Empty(modeChoiceChanges);
        Assert.DoesNotContain(nameof(MergePresentationViewModel.MergeModeChoices), mergeChanges);
        AssertPublishedExactlyOnce(
            mergeChanges,
            nameof(MergePresentationViewModel.SelectedMergeMode),
            nameof(MergePresentationViewModel.Inspection),
            nameof(MergePresentationViewModel.IsAbCodeMergeModeSelected),
            nameof(MergePresentationViewModel.MergeOutputFileName),
            nameof(MergePresentationViewModel.ModeEvidence),
            nameof(MergePresentationViewModel.StandardMergeSupportSummary));
        AssertHiddenReplaceContextWasNotPublished(replaceChanges);
        Assert.NotNull(viewModel.Replace.OutputLayout.Current.Panel);
        Assert.Equal(
            1,
            workflowChanges.Count(change => change == nameof(WorkflowSessionPresentationViewModel.IcChoices)));
    }

    /// <summary>Merge and Replace retain independent modes during repeated page activation.</summary>
    [AvaloniaFact]
    public async Task RepeatedPageTransitionsPreserveIndependentModeSelections()
    {
        MainWindowViewModel viewModel = await CreateViewModelAsync();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        ComboBox mergeSelector = BindMergeModeSelector(viewModel);
        mergeSelector.SelectedItem = ExperienceIds.AbMerge;
        Dispatcher.UIThread.RunJobs();

        viewModel.ShowReplaceCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51926";
        ComboBox replaceSelector = BindReplaceModeSelector(viewModel);
        replaceSelector.SelectedItem = ExperienceIds.CtrlRamReplace;
        Dispatcher.UIThread.RunJobs();

        for (int transition = 0; transition < 100; transition++)
        {
            viewModel.ShowMergeCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(ShellPage.Merge, viewModel.SelectedPage);
            Assert.Equal(ExperienceIds.AbMerge, mergeSelector.SelectedItem);

            viewModel.ShowReplaceCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(ShellPage.Replace, viewModel.SelectedPage);
            Assert.Equal(ExperienceIds.CtrlRamReplace, replaceSelector.SelectedItem);
        }

        Assert.Equal(ExperienceIds.AbMerge, viewModel.Merge.SelectedMergeMode);
        Assert.Equal(ExperienceIds.CtrlRamReplace, viewModel.Replace.SelectedReplaceMode);
    }

    private static Task<MainWindowViewModel> CreateViewModelAsync()
    {
        return Task.Run(
            () => PresentationTestHost.CreateViewModel(),
            TestContext.Current.CancellationToken);
    }

    private static ComboBox BindMergeModeSelector(MainWindowViewModel viewModel)
    {
        var selector = new ComboBox { DataContext = viewModel.Merge };
        _ = selector.Bind(
            ItemsControl.ItemsSourceProperty,
            new Binding(nameof(MergePresentationViewModel.MergeModeChoices)));
        _ = selector.Bind(
            Avalonia.Controls.Primitives.SelectingItemsControl.SelectedItemProperty,
            new Binding(nameof(MergePresentationViewModel.SelectedMergeMode))
            {
                Mode = BindingMode.TwoWay,
            });
        Dispatcher.UIThread.RunJobs();
        return selector;
    }

    private static ComboBox BindDeviceSelector(MainWindowViewModel viewModel)
    {
        var selector = new ComboBox { DataContext = viewModel };
        _ = selector.Bind(
            ItemsControl.ItemsSourceProperty,
            new Binding("WorkflowSession.IcChoices"));
        _ = selector.Bind(
            Avalonia.Controls.Primitives.SelectingItemsControl.SelectedItemProperty,
            new Binding("WorkflowSession.SelectedIc")
            {
                Mode = BindingMode.TwoWay,
            });
        Dispatcher.UIThread.RunJobs();
        return selector;
    }

    private static ComboBox BindReplaceModeSelector(MainWindowViewModel viewModel)
    {
        var selector = new ComboBox { DataContext = viewModel.Replace };
        _ = selector.Bind(
            ItemsControl.ItemsSourceProperty,
            new Binding(nameof(ReplacePresentationViewModel.ReplaceModeChoices)));
        _ = selector.Bind(
            Avalonia.Controls.Primitives.SelectingItemsControl.SelectedItemProperty,
            new Binding(nameof(ReplacePresentationViewModel.SelectedReplaceMode))
            {
                Mode = BindingMode.TwoWay,
            });
        Dispatcher.UIThread.RunJobs();
        return selector;
    }

    private static void SelectAbCodeThroughUserInput(Window window, ComboBox selector)
    {
        Point selectorPoint = Assert.IsType<Point>(selector.TranslatePoint(
            new Point(selector.Bounds.Width / 2, selector.Bounds.Height / 2),
            window));
        window.MouseMove(selectorPoint, RawInputModifiers.None);
        window.MouseDown(selectorPoint, MouseButton.Left, RawInputModifiers.None);
        window.MouseUp(selectorPoint, MouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();

        ComboBoxItem abItem = Assert.Single(
            selector.GetLogicalDescendants().OfType<ComboBoxItem>(),
            static item => string.Equals(
                item.Content as string,
                ExperienceIds.AbMerge,
                StringComparison.Ordinal));
        TopLevel popupRoot = Assert.IsType<TopLevel>(TopLevel.GetTopLevel(abItem), exactMatch: false);
        Point itemPoint = Assert.IsType<Point>(abItem.TranslatePoint(
            new Point(abItem.Bounds.Width / 2, abItem.Bounds.Height / 2),
            popupRoot));
        popupRoot.MouseMove(itemPoint, RawInputModifiers.None);
        popupRoot.MouseDown(itemPoint, MouseButton.Left, RawInputModifiers.None);
        popupRoot.MouseUp(itemPoint, MouseButton.Left, RawInputModifiers.None);
    }

    private static void Track(INotifyPropertyChanged source, List<string> changes)
    {
        source.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is { } propertyName)
            {
                changes.Add(propertyName);
            }
        };
    }

    private static void TrackCollection(
        System.Collections.Specialized.INotifyCollectionChanged source,
        List<string> changes)
    {
        source.CollectionChanged += (_, args) => changes.Add(args.Action.ToString());
    }

    private static void AssertPublishedExactlyOnce(
        IReadOnlyCollection<string> changes,
        params string[] propertyNames)
    {
        Assert.All(
            propertyNames,
            propertyName => Assert.Equal(1, changes.Count(change => change == propertyName)));
    }

    private static void AssertHiddenReplaceContextWasNotPublished(IReadOnlyCollection<string> changes)
    {
        string[] allowedCommandStateChanges =
        [
            nameof(ReplacePresentationViewModel.CanBuildReplace),
            nameof(ReplacePresentationViewModel.PrimaryBuildBlocker),
            nameof(ReplacePresentationViewModel.BuildAvailability),
            nameof(ReplacePresentationViewModel.ReplaceReadinessStatus),
            nameof(ReplacePresentationViewModel.ReplaceSelectionCountLabel),
            nameof(ReplacePresentationViewModel.ReplaceSelectionSubtitle),
            nameof(ReplacePresentationViewModel.ReplaceSelectionStatusLabel),
            nameof(ReplacePresentationViewModel.ReplaceSelectionRunHint),
            nameof(ReplacePresentationViewModel.ReplaceSelectionRows),
            nameof(ReplacePresentationViewModel.ReplaceSelectionMissingRows),
            nameof(ReplacePresentationViewModel.HasReplaceSelectionMissingRows),
        ];

        Assert.Equal(changes.Count(name => name == nameof(ReplacePresentationViewModel.PrimaryBuildBlocker)),
            changes.Count(name => name == nameof(ReplacePresentationViewModel.BuildAvailability)));
        Assert.Empty(changes.Except(allowedCommandStateChanges, StringComparer.Ordinal));
        Assert.DoesNotContain(nameof(ReplacePresentationViewModel.ReplaceModeChoices), changes);
        Assert.DoesNotContain(nameof(ReplacePresentationViewModel.SelectedReplaceMode), changes);
        Assert.DoesNotContain(nameof(ReplacePresentationViewModel.Inspection), changes);
        Assert.DoesNotContain(nameof(ReplacePresentationViewModel.ReplaceOutputFileName), changes);
    }
}
