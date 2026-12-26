// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises the real Merge page with the shared application startup and screenshot helpers.</summary>
internal sealed class MergeOutputLayoutTestHost(MainWindow window) : IAsyncDisposable
{
    internal MainWindow Window { get; } = window;
    internal MainWindowViewModel Shell => Assert.IsType<MainWindowViewModel>(Window.DataContext);
    internal OutputLayoutPanel Panel => Assert.Single(Window.GetVisualDescendants().OfType<OutputLayoutPanel>(),
        static panel => panel.IsEffectivelyVisible);
    internal OutputLayoutPanelModel Model => Assert.IsType<OutputLayoutPanelModel>(Panel.Model);

    /// <summary>Opens the real window and waits on the shared startup completion signal.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "The returned host owns the window and closes and disposes it in DisposeAsync.")]
    internal static async Task<MergeOutputLayoutTestHost> CreateAsync(TempWorkspace workspace,
        int width = 1280, int height = 1000, bool dark = false, bool chinese = false,
        IFileRevealService? fileReveal = null,
        IVendorOptionsSession? vendorOptionsSession = null,
        Func<IFirmwareInspection, IFirmwareInspection>? firmwareInspectionDecorator = null,
        Func<ICompositionExecution, ICompositionExecution>? executionDecorator = null,
        string? writableFile = null)
    {
        PresentationHostServices services = await ReportControlTestHost.CreateServicesAsync(
            workspace, fileReveal, writableFile: writableFile);
        if (vendorOptionsSession is not null || firmwareInspectionDecorator is not null || executionDecorator is not null)
        {
            PresentationCompositionServices composition = firmwareInspectionDecorator is null ? services.Composition
                : services.Composition.WithFirmwareInspection(firmwareInspectionDecorator(services.Composition.FirmwareInspection));
            composition = new PresentationCompositionServices(composition.Capabilities, composition.StandardMergeAuthoring,
                composition.AbMergeAuthoring, composition.GeneralAuthoring, composition.SavedRuleAuthoring, composition.CtrlRamAuthoring,
                composition.FirmwareInspection, composition.OutputNaming, executionDecorator?.Invoke(composition.Execution) ?? composition.Execution);
            services = new PresentationHostServices(composition, services.FileReveal, services.SupportMatrix,
                services.SystemInformation, services.SystemDiagnosticsExporter, services.RawBinaryEditorFileSessions,
                services.CanonicalCatalogLoader, services.ExternalEnvironmentLoader, services.LocalFiles,
                services.LocalStateDirectory, vendorOptionsSession);
        }
        MainWindow? window = null;
        try
        {
            window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default)
            {
                Width = width,
                Height = height,
                RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
            };
            var host = new MergeOutputLayoutTestHost(window);
            window.Show();
            await ReportControlTestHost.AwaitHistoryReadyAsync(window);
            // Build is paused while the later startup stages refresh diagnostics, so the page is ready only after
            // they finish. History alone leaves a test to race that pause on a loaded machine.
            await window.StartupWork.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
            host.Shell.IsReducedMotionEnabled = true;
            host.Shell.ShowMergeCommand.Execute(null);
            host.Shell.WorkflowSession.SelectedIc = "NT51929";
            host.Shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
            host.Render();
            window = null;
            return host;
        }
        finally
        {
            if (window is not null)
            {
                await ReportControlTestHost.CloseAndFlushAsync(window);
                window.Dispose();
            }
        }
    }

    /// <summary>Loads the canonical Standard inputs through the workflow session.</summary>
    internal async Task LoadStandardAsync(string ic = "NT51929", string caseId = "nt51929-gen-flash")
    {
        Shell.WorkflowSession.SelectedIc = ic;
        Shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        using var golden = StandardMergeGoldenManifest.Load();
        JsonElement inputs = golden.CaseByIc(ic[2..], caseId).GetProperty("inputs");
        FirmwareSlotViewModel[] slots = [.. Shell.Merge.MergeSlots];
        foreach (FirmwareSlotViewModel slot in slots)
        {
            string artifact = slot.AddressSpaceId!;
            if (inputs.TryGetProperty(artifact, out JsonElement input))
            {
                await Shell.WorkflowSession.SetSlotFileAsync(slot.SlotId, golden.ManifestPath(input), TestContext.Current.CancellationToken);
            }
        }
        await SettleAsync();
    }

    /// <summary>Loads a canonical AB example through the existing production launch path.</summary>
    internal async Task LoadAbAsync(string ic = "NT51929", string caseId = "nt51929-ab-t05-d06")
    {
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ab-merge", caseId);
        Shell.ShowHomeCommand.Execute(null);
        Assert.Equal(ShellPage.Home, Shell.SelectedPage);
        Assert.False(Shell.HasSelectedFiles);
        await MainWindow.ApplyAbMergeLaunchAsync(Shell, new AbMergeLaunchRequest(ic, "single",
            Input("dp-ab-input"), Input("tp-a-input"), Input("tp-b-input")), TestContext.Current.CancellationToken);
        await SettleAsync();

        string Input(string id)
        {
            return CanonicalGoldenTestData.ArtifactPath(fixture.GetProperty("artifacts").EnumerateArray()
            .Single(artifact => artifact.GetProperty("artifactId").GetString() == id));
        }
    }

    /// <summary>Loads the default inputs of one Merge mode.</summary>
    internal Task LoadAsync(TempWorkspace workspace, string mode)
    {
        return mode switch
        {
            ExperienceIds.GeneralMerge => LoadGeneralAsync(workspace),
            ExperienceIds.AbMerge => LoadAbAsync(),
            _ => LoadStandardAsync(),
        };
    }

    /// <summary>Authors a synthetic General mapping through the real input and inspection path.</summary>
    internal async Task LoadGeneralAsync(TempWorkspace workspace)
    {
        Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        Shell.Merge.GeneralMergeOutputLength = "0x40000";
        Shell.Merge.GeneralMergeOutputFillByte = "0xFF";
        GeneralMergeMappingViewModel mapping = Assert.Single(Shell.Merge.GeneralMergeMappings);
        mapping.TargetStartAddress = "0x7000";
        mapping.Length = "0x4";
        await Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]), TestContext.Current.CancellationToken);
        await SettleAsync();
    }

    /// <summary>Waits for the production inspection task and pumps deterministic layout.</summary>
    internal async Task SettleAsync()
    {
        // Two-way hex normalization can start a new inspection; drain it before capturing ActiveTask.
        Render();
        await Shell.Merge.Inspection.ActiveTask.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Render();
    }

    internal void AssertDetails(MemoryLayoutSegment segment)
    {
        OutputLayoutNodeViewModel root = Model.Nodes.First(node => node.Node.Coverage.Any(part => part.SourceSlotId == segment.SourceSlotId));
        OutputLayoutRowList tree = Panel.FindControl<OutputLayoutRowList>("LayoutTree")!;
        tree.OpenPath = [root.Id];
        Render();
        Assert.Contains(Panel.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == root.DisplayName);
    }

    /// <summary>Measures a production control in window coordinates.</summary>
    internal Rect Bounds(Control control)
    {
        return new(control.TranslatePoint(default, Window)!.Value, control.Bounds.Size);
    }

    internal void Press(PhysicalKey key)
    {
        Window.KeyPressQwerty(key, RawInputModifiers.None);
        Window.KeyReleaseQwerty(key, RawInputModifiers.None);
        Render();
    }

    /// <summary>Opens the output delivery dialog with the Merge page's Build button.</summary>
    internal async Task OpenBuildDialogAsync()
    {
        Button build = Window.BuildPart<Button>("Merge", "BuildButton");
        Assert.True(build.Focus());
        Press(PhysicalKey.Enter);

        using var wait = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        wait.CancelAfter(TimeSpan.FromSeconds(10));
        while (!Shell.OutputDelivery.IsOpen)
        {
            await Task.Delay(10, wait.Token);
            Dispatcher.UIThread.RunJobs();
        }
    }

    /// <summary>Pumps the shared headless renderer without a timed wait.</summary>
    internal void Render()
    {
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Writes a complete production-window frame using the existing PNG helper.</summary>
    internal void Capture(string name)
    {
        Capture(Window, name, Render);
    }

    /// <summary>Writes a complete window frame after the supplied render pass when visual output is enabled.</summary>
    internal static void Capture(Window window, string name, Action render)
    {
        string? directory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
        if (string.IsNullOrWhiteSpace(directory)) { return; }
        render();
        _ = Directory.CreateDirectory(directory);
        using Avalonia.Media.Imaging.Bitmap? frame = window.GetLastRenderedFrame();
        Assert.NotNull(frame);
        Assert.Equal(new PixelSize((int)window.Width, (int)window.Height), frame.PixelSize);
        frame.SavePng(Path.Combine(directory, name + ".png"));
    }

    /// <summary>Closes the real application through its existing confirmation and flush helper.</summary>
    public async ValueTask DisposeAsync()
    {
        // Dispose also sets the Closed phase without closing the native window, so a window that is still shown needs the normal close.
        if (Window.ClosePhase != WindowClosePhase.Closed || Window.IsVisible)
        {
            await ReportControlTestHost.CloseAndFlushAsync(Window);
        }
        Window.Dispose();
    }
}
