using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.ReportControlTestHost;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Locks the visible Home entries and their commands.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed class HomeMergeWorkflowOrderTests
{
    /// <summary>AB Code is immediately after Standard Merge and before Customized Merge.</summary>
    [AvaloniaFact]
    public async Task HomeShowsAbCodeBeforeCustomizedMerge()
    {
        using var workspace = TempWorkspace.Create("home-merge-entries");
        PresentationHostServices services = await CreateServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            services, ShellPreferenceSnapshot.Default);
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
            window.UpdateLayout();
            Button[] entries = [.. window.GetVisualDescendants().OfType<Button>()
                .Where(button => button.IsEffectivelyVisible && button.Content is
                    "Standard Merge" or "AB Code" or "Customized Merge" or "Customized Replace")];

            Assert.Equal(["Standard Merge", "AB Code", "Customized Merge"], entries.Select(button => button.Content as string));
            Assert.Same(shell.BeginGeneralMergeFromHomeCommand, entries[2].Command);
            Assert.True(entries[2].IsEffectivelyEnabled);
        }
        finally
        {
            window.Close();
        }
    }
}
