using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>The Fill byte row of Build settings: Customized Merge only, applied at Continue, kept for the session.</summary>
public sealed class BuildSettingsFillByteTests
{
    /// <summary>The row starts on Default and shows the profile default.</summary>
    [AvaloniaFact]
    public async Task RowStartsOnDefaultForCustomizedMerge()
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-row-default");
        MainWindowViewModel shell = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();

        OutputFillByteOptionsViewModel row = Assert.IsType<OutputFillByteOptionsViewModel>(shell.OutputDelivery.FillByteOptions);
        Assert.True(shell.OutputDelivery.HasFillByteOptions);
        Assert.True(row.IsDefaultSelected);
        Assert.Equal("0xFF", row.DefaultValue);
        Assert.True(shell.OutputDelivery.CanConfirm);
    }

    /// <summary>Custom 00 changes the unmapped bytes and the choice is kept for the session.</summary>
    [AvaloniaFact]
    public async Task CustomValueFillsUnmappedBytesAndIsKept()
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-row-custom");
        MainWindowViewModel shell = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputFillByteOptionsViewModel row = shell.OutputDelivery.FillByteOptions!;
        row.SelectCustomCommand.Execute(null);
        row.CustomText = "00";
        Assert.True(shell.OutputDelivery.CanConfirm);
        Assert.Equal("0xFF", shell.Merge.GeneralMergeOutputFillByte);

        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));

        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.Reports.LoadedReportJson);
        Assert.Equal<byte>([0, 0, 0, 0, 1, 2, 3, 4], File.ReadAllBytes(workspace.PathFor("output.bin")));
        Assert.Equal("0x00", shell.Merge.GeneralMergeOutputFillByte);

        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputFillByteOptionsViewModel reopened = shell.OutputDelivery.FillByteOptions!;
        Assert.True(reopened.IsCustomSelected);
        Assert.Equal("00", reopened.CustomText);
    }

    /// <summary>Choosing Default again is the same as no override.</summary>
    [AvaloniaFact]
    public async Task DefaultAgainKeepsTheProfileValue()
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-row-reset");
        MainWindowViewModel shell = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputFillByteOptionsViewModel row = shell.OutputDelivery.FillByteOptions!;
        row.SelectCustomCommand.Execute(null);
        row.CustomText = "00";
        row.SelectDefaultCommand.Execute(null);

        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));

        Assert.Equal<byte>([0xFF, 0xFF, 0xFF, 0xFF, 1, 2, 3, 4], File.ReadAllBytes(workspace.PathFor("output.bin")));
        Assert.Equal("0xFF", shell.Merge.GeneralMergeOutputFillByte);
    }

    /// <summary>An incomplete value blocks Continue with the status line, and a complete one frees it.</summary>
    [AvaloniaFact]
    public async Task IncompleteValueBlocksContinue()
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-row-invalid");
        MainWindowViewModel shell = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputFillByteOptionsViewModel row = shell.OutputDelivery.FillByteOptions!;
        row.SelectCustomCommand.Execute(null);
        row.CustomText = "F";

        Assert.True(row.HasValidation);
        Assert.False(shell.OutputDelivery.CanConfirm);
        Assert.Equal(shell.OutputDelivery.Text.OutputFillByteFix, shell.OutputDelivery.ValidationMessage);
        await shell.OutputDelivery.ConfirmLooseAsync(workspace.PathFor("output.bin"), null, false, false);
        Assert.False(File.Exists(workspace.PathFor("output.bin")));

        row.CustomText = "0f";
        Assert.False(row.HasValidation);
        Assert.True(shell.OutputDelivery.CanConfirm);
        Assert.Equal("0x0F", row.Value);
    }

    /// <summary>Cancel leaves the authoring value untouched.</summary>
    [AvaloniaFact]
    public async Task CancelDoesNotApplyTheChoice()
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-row-cancel");
        MainWindowViewModel shell = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputFillByteOptionsViewModel row = shell.OutputDelivery.FillByteOptions!;
        row.SelectCustomCommand.Execute(null);
        row.CustomText = "00";

        shell.OutputDelivery.CancelCommand.Execute(null);

        Assert.False(shell.OutputDelivery.IsOpen);
        Assert.Equal("0xFF", shell.Merge.GeneralMergeOutputFillByte);
    }

    /// <summary>A change made behind the dialog is rejected as stale; choosing a fill byte does not fold it into a new session.</summary>
    [AvaloniaFact]
    public async Task ChangeBehindTheDialogStaysStaleWhenTheFillByteChanges()
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-row-stale");
        MainWindowViewModel shell = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        shell.Merge.GeneralMergeOutputLength = "0x10";
        await shell.Merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
        OutputFillByteOptionsViewModel row = shell.OutputDelivery.FillByteOptions!;
        row.SelectCustomCommand.Execute(null);
        row.CustomText = "00";

        await shell.OutputDelivery.ConfirmLooseAsync(workspace.PathFor("output.bin"), null, false, false);

        Assert.False(File.Exists(workspace.PathFor("output.bin")));
        Assert.True(shell.OutputDelivery.IsOpen);
        Assert.Equal(shell.OutputDelivery.Text.OutputDeliveryStaleAcceptedSession, shell.OutputDelivery.ValidationMessage);
        Assert.Equal("0xFF", shell.Merge.GeneralMergeOutputFillByte);
    }

    /// <summary>The row sits below the summary, shares the CtrlRAM segment width, and renders in both themes.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RowLayoutIsStableInBothThemes(bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-row-layout");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, width: 980, height: 720, dark: dark);
        await host.LoadGeneralAsync(workspace);
        MainWindowViewModel shell = host.Shell;
        Window window = host.Window;
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        host.Render();
        OutputDeliveryConfirmationModal modal = Assert.Single(window.GetVisualDescendants().OfType<OutputDeliveryConfirmationModal>());
        Control summary = Assert.IsType<Grid>(modal.FindControl<Control>("OutputConfirmationSummary"));
        Border section = Assert.IsType<Border>(modal.FindControl<Control>("FillByteSettingSection"));
        Grid modeRow = Assert.IsType<Grid>(modal.FindControl<Control>("FillByteModeRow"));
        StackPanel custom = Assert.IsType<StackPanel>(modal.FindControl<Control>("FillByteCustomRow"));
        TextBlock validation = Assert.IsType<TextBlock>(modal.FindControl<Control>("FillByteValidation"));
        Assert.InRange(modeRow.Bounds.Width, 299.5, 300.5);
        Assert.True(section.TranslatePoint(default, window)!.Value.Y >= summary.TranslatePoint(default, window)!.Value.Y + summary.Bounds.Height - 0.5);
        Assert.False(custom.IsVisible);
        Assert.False(validation.IsVisible);
        Capture(window, dark, "default");

        section.IsVisible = false;
        host.Render();
        Capture(window, dark, "without-row");
        section.IsVisible = true;
        host.Render();

        OutputFillByteOptionsViewModel row = shell.OutputDelivery.FillByteOptions!;
        row.SelectCustomCommand.Execute(null);
        row.CustomText = "00";
        host.Render();
        Assert.True(custom.IsVisible);
        Assert.False(validation.IsVisible);
        Capture(window, dark, "custom");

        row.CustomText = "F";
        host.Render();
        Assert.True(validation.IsVisible);
        Assert.False(Assert.IsType<Button>(modal.FindControl<Control>("ConfirmButton")).IsEnabled);
        Capture(window, dark, "invalid");
    }

    /// <summary>The Output layout device line adds the fill only when it is not 0xFF, and the 0x value uses the technical font.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OutputLayoutDeviceLineShowsTheFillOnlyWhenItIsNotFF(bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-layout-chip");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, width: 1280, height: 900, dark: dark);
        await host.LoadGeneralAsync(workspace);
        host.Render();
        TextBlock device = host.Panel.FindControl<TextBlock>("LayoutDevice")!;
        Assert.DoesNotContain("Fill", device.Text!, StringComparison.Ordinal);
        Capture(host.Window, dark, "layout-default");

        host.Shell.Merge.GeneralMergeOutputFillByte = "0x00";
        await host.SettleAsync();
        host.Render();

        Assert.EndsWith(" · Fill 0x00", string.Concat(device.Inlines!.OfType<Avalonia.Controls.Documents.Run>().Select(static run => run.Text)), StringComparison.Ordinal);
        Avalonia.Controls.Documents.Run value = Assert.IsType<Avalonia.Controls.Documents.Run>(device.Inlines![^1]);
        Assert.Equal("0x00", value.Text);
        Assert.Equal(10, value.FontSize);
        Assert.True(string.IsNullOrEmpty(device.Text));
        Capture(host.Window, dark, "layout-fill-00");

        host.Shell.Merge.GeneralMergeOutputFillByte = "0xFF";
        await host.SettleAsync();
        host.Render();

        Assert.DoesNotContain("Fill", device.Text!, StringComparison.Ordinal);
        Assert.Empty(device.Inlines!);
    }

    private static void Capture(Window window, bool dark, string state)
    {
        string? directory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
        if (string.IsNullOrWhiteSpace(directory)) { return; }
        using Avalonia.Media.Imaging.Bitmap frame = window.GetLastRenderedFrame()!;
        _ = Directory.CreateDirectory(directory);
        using FileStream output = File.Create(Path.Combine(directory, $"build-settings-fill-{state}-{(dark ? "dark" : "light")}.png"));
        frame.SavePng(output);
    }

    private static async Task<MainWindowViewModel> CreateAsync(TempWorkspace workspace)
    {
        CompositionHostServices host = CompositionHostServices.Create(workspace.PathFor("state"));
        MainWindowViewModel shell = await PresentationTestHost.CreateViewModelAsync(host, TestContext.Current.CancellationToken);
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51926";
        shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        shell.Merge.GeneralMergeOutputLength = "8";
        GeneralMergeMappingViewModel mapping = Assert.Single(shell.Merge.GeneralMergeMappings);
        mapping.SourceStartAddress = "0";
        mapping.TargetStartAddress = "4";
        mapping.Length = "4";
        await shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write("source.bin", [1, 2, 3, 4]), TestContext.Current.CancellationToken);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        return shell;
    }
}
