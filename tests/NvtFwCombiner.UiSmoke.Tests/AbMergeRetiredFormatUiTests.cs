// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>The real settings view receives no retired event-buffer choices.</summary>
public sealed class AbMergeRetiredFormatUiTests
{
    /// <summary>Opening the configuration page cannot offer Desay for AB Merge.</summary>
    [AvaloniaFact]
    public async Task EventBufferPageOffersNoDesayChoiceAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-ab-retired-format");
        PresentationHostServices services = await ReportControlTestHost.CreateServicesAsync(workspace);
        using MainWindow window = new(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services,
            ShellPreferenceSnapshot.Default);
        try
        {
            window.Show();
            await ReportControlTestHost.AwaitHistoryReadyAsync(window);
            MainWindowViewModel viewModel = Assert.IsType<MainWindowViewModel>(window.DataContext);
            viewModel.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
            await viewModel.Settings.EventBufferFormatLoadTask;
            Assert.Empty(viewModel.Settings.EventBufferFormatRows);
        }
        finally
        {
            await ReportControlTestHost.CloseAndFlushAsync(window);
        }
    }
}
