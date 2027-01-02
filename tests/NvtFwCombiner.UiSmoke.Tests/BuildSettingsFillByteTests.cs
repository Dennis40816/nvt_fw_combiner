using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Tests.IcFiles;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>The Fill byte row of Build settings: a text value with a pen, Customized Merge only, applied at Continue, kept for the session.</summary>
public sealed class BuildSettingsFillByteTests
{
    /// <summary>The row starts on the profile default, shown as text with the default mark.</summary>
    [AvaloniaFact]
    public async Task RowStartsOnDefaultForCustomizedMerge()
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-row-default");
        MainWindowViewModel shell = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();

        OutputFillByteOptionsViewModel row = Assert.IsType<OutputFillByteOptionsViewModel>(shell.OutputDelivery.FillByteOptions);
        Assert.True(shell.OutputDelivery.HasFillByteOptions);
        Assert.True(row.UsesDefault);
        Assert.False(row.IsEditing);
        Assert.Equal("0xFF", row.AcceptedValue);
        Assert.Equal("0xFF", row.DefaultValue);
        Assert.True(shell.OutputDelivery.CanConfirm);
    }

    /// <summary>An edited 00 changes the unmapped bytes and the value is kept for the session.</summary>
    [AvaloniaFact]
    public async Task CustomValueFillsUnmappedBytesAndIsKept()
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-row-custom");
        MainWindowViewModel shell = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputFillByteOptionsViewModel row = shell.OutputDelivery.FillByteOptions!;
        row.BeginEdit();
        row.CustomText = "00";
        Assert.True(shell.OutputDelivery.CanConfirm);
        row.CompleteEdit();
        Assert.False(row.IsEditing);
        Assert.False(row.UsesDefault);
        Assert.Equal("0x00", row.AcceptedValue);
        Assert.Equal("0xFF", shell.Merge.GeneralMergeOutputFillByte);

        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));

        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.Reports.LoadedReportJson);
        Assert.Equal<byte>([0, 0, 0, 0, 1, 2, 3, 4], File.ReadAllBytes(workspace.PathFor("output.bin")));
        Assert.Equal("0x00", shell.Merge.GeneralMergeOutputFillByte);

        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputFillByteOptionsViewModel reopened = shell.OutputDelivery.FillByteOptions!;
        Assert.False(reopened.UsesDefault);
        Assert.Equal("0x00", reopened.AcceptedValue);
    }

    /// <summary>Typing the default value again is the same as no override and shows the default mark.</summary>
    [AvaloniaFact]
    public async Task DefaultAgainKeepsTheProfileValue()
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-row-reset");
        MainWindowViewModel shell = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputFillByteOptionsViewModel row = shell.OutputDelivery.FillByteOptions!;
        row.BeginEdit();
        row.CustomText = "00";
        row.CompleteEdit();
        row.BeginEdit();
        row.CustomText = "ff";
        row.CompleteEdit();
        Assert.True(row.UsesDefault);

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
        row.BeginEdit();
        row.CustomText = "F";

        Assert.True(row.HasValidation);
        Assert.False(shell.OutputDelivery.CanConfirm);
        row.CompleteEdit();
        Assert.True(row.IsEditing);
        Assert.Equal(shell.OutputDelivery.Text.Format("OutputFillByteFix", row.CustomText), shell.OutputDelivery.ValidationMessage);
        await shell.OutputDelivery.ConfirmLooseAsync(new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("output.bin"))));
        Assert.False(File.Exists(workspace.PathFor("output.bin")));

        row.CustomText = "0f";
        Assert.False(row.HasValidation);
        Assert.True(shell.OutputDelivery.CanConfirm);
        Assert.Equal("0x0F", row.Value);
    }

    /// <summary>Cancelling the edit drops the digits and keeps the last accepted value.</summary>
    [AvaloniaFact]
    public async Task CancelEditKeepsTheAcceptedValue()
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-row-cancel-edit");
        MainWindowViewModel shell = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputFillByteOptionsViewModel row = shell.OutputDelivery.FillByteOptions!;
        row.BeginEdit();
        row.CustomText = "F";
        Assert.False(shell.OutputDelivery.CanConfirm);

        row.CancelEdit();

        Assert.False(row.IsEditing);
        Assert.Equal("0xFF", row.AcceptedValue);
        Assert.Equal("0xFF", row.Value);
        Assert.True(shell.OutputDelivery.CanConfirm);
    }

    /// <summary>Cancel leaves the authoring value untouched.</summary>
    [AvaloniaFact]
    public async Task CancelDoesNotApplyTheChoice()
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-row-cancel");
        MainWindowViewModel shell = await CreateAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputFillByteOptionsViewModel row = shell.OutputDelivery.FillByteOptions!;
        row.BeginEdit();
        row.CustomText = "00";
        row.CompleteEdit();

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
        row.BeginEdit();
        row.CustomText = "00";
        row.CompleteEdit();

        await shell.OutputDelivery.ConfirmLooseAsync(new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("output.bin"))));

        Assert.False(File.Exists(workspace.PathFor("output.bin")));
        Assert.True(shell.OutputDelivery.IsOpen);
        Assert.Equal(shell.OutputDelivery.Text.OutputDeliveryStaleAcceptedSession, shell.OutputDelivery.ValidationMessage);
        Assert.Equal("0xFF", shell.Merge.GeneralMergeOutputFillByte);
    }

    /// <summary>With merge fill off, a custom byte is refused with its reason, the value returns and nothing is written.</summary>
    [AvaloniaFact]
    public async Task MergeFillOffRefusesTheCustomByteAndKeepsBuildUsable()
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-row-feature-off");
        IcBuiltInFirmwareSource source = IcTreeResourceFixture.TurnedOff("NfcMergeFill", "[\"plan\", \"settings\"]", "[\"*\"]");
        CompositionHostServices host = CompositionHostServices.Create(
            new ExternalProcessorEnvironmentLoader(RepositoryPaths.FromRepositoryRoot("external-tools")),
            loadPolicy: () => IcTreeResourceFixture.RepinnedPolicy(source),
            localStateDirectory: workspace.PathFor("state"), builtInFirmwareSource: source);
        Assert.True((await host.ExternalEnvironmentLoader.LoadToCompletionAsync(null,
            TestContext.Current.CancellationToken)).Succeeded);
        MainWindowViewModel shell = await CreateAsync(workspace, host);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        OutputFillByteOptionsViewModel row = shell.OutputDelivery.FillByteOptions!;
        row.BeginEdit();
        row.CustomText = "00";
        row.CompleteEdit();

        await shell.OutputDelivery.ConfirmLooseAsync(new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("output.bin"))));
        await shell.Merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);

        string reason = shell.Merge.Text.FormatInvariant("MergeFillByteDisabled", "0xFF");
        Assert.False(File.Exists(workspace.PathFor("output.bin")));
        Assert.False(shell.OutputDelivery.IsOpen);
        Assert.Equal("0xFF", shell.Merge.GeneralMergeOutputFillByte);
        Assert.False(shell.RunSession.LastRunResult.Succeeded);
        Assert.Equal(reason, shell.RunSession.LastRunResult.Detail);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);

        // A value set without the dialog, as an opened rule sets it, is refused on the page with the reason in Issues.
        shell.Merge.GeneralMergeOutputFillByte = "0x00";
        await shell.Merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);

        Assert.False(shell.Merge.CanBuildMerge);
        IssueListItem item = Assert.Single(shell.Merge.Issues.Projection.Model!.Issues);
        Assert.Equal(CompositionPlanningIssueCodes.MergeFillDisabled, item.Message!.Code);
        Assert.Equal(reason, item.Sentence);
        Assert.Equal(WorkflowInspectionAttemptState.Succeeded, shell.Merge.Inspection.State);
        Assert.False(shell.Merge.Inspection.Loading.CanRetry);

        shell.Merge.GeneralMergeOutputFillByte = "0xFF";
        await shell.Merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        await shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));
        Assert.Equal<byte>([0xFF, 0xFF, 0xFF, 0xFF, 1, 2, 3, 4], File.ReadAllBytes(workspace.PathFor("output.bin")));
    }

    /// <summary>The row sits below the summary, uses the output name pen, and renders in both themes.</summary>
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
        StackPanel valueRow = Assert.IsType<StackPanel>(modal.FindControl<Control>("FillByteValueRow"));
        StackPanel editRow = Assert.IsType<StackPanel>(modal.FindControl<Control>("FillByteEditRow"));
        Button pen = Assert.IsType<Button>(modal.FindControl<Control>("EditFillByteButton"));
        Button tick = Assert.IsType<Button>(modal.FindControl<Control>("CompleteFillByteEditButton"));
        tick.Classes.Add("reducedMotion");
        TextBlock value = Assert.IsType<TextBlock>(modal.FindControl<Control>("FillByteValue"));
        TextBlock validation = Assert.IsType<TextBlock>(modal.FindControl<Control>("FillByteValidation"));
        Button outputNamePen = Assert.IsType<Button>(modal.FindControl<Control>("EditOutputFileNameButton"));
        Assert.True(section.TranslatePoint(default, window)!.Value.Y >= summary.TranslatePoint(default, window)!.Value.Y + summary.Bounds.Height - 0.5);
        Assert.True(valueRow.IsVisible);
        Assert.EndsWith(shell.OutputDelivery.Text.OutputFillByteDefaultLabel, value.Text ?? string.Concat(value.Inlines!.OfType<Avalonia.Controls.Documents.Run>().Select(static r => r.Text)), StringComparison.Ordinal);
        AssertValueAndNoteShareABaseline(window, valueRow, value);
        Assert.False(editRow.IsVisible);
        Assert.False(validation.IsVisible);
        Assert.True(pen.IsVisible);
        Assert.False(tick.IsVisible);
        Assert.Equal(outputNamePen.Bounds.Width, pen.Bounds.Width);
        Assert.Equal(outputNamePen.Classes.OrderBy(static c => c), pen.Classes.OrderBy(static c => c));
        // The value sits against its pen the way the file name sits against its pen (the owner reads both rows as one pattern).
        Control nameDisplay = Assert.IsType<Control>(modal.FindControl<Control>("OutputFileNameDisplay"), exactMatch: false);
        double nameOffset = nameDisplay.TranslatePoint(default, window)!.Value.Y - outputNamePen.TranslatePoint(default, window)!.Value.Y;
        double valueOffset = value.TranslatePoint(default, window)!.Value.Y - pen.TranslatePoint(default, window)!.Value.Y;
        Assert.Equal(nameOffset, valueOffset, 0.5);
        Capture(window, dark, "default");

        section.IsVisible = false;
        host.Render();
        Capture(window, dark, "without-row");
        section.IsVisible = true;
        host.Render();

        OutputFillByteOptionsViewModel row = shell.OutputDelivery.FillByteOptions!;
        row.BeginEdit();
        row.CustomText = "00";
        host.Render();
        Assert.True(editRow.IsVisible);
        // The box is as tall as the file name box (34), so the two rows feel the same.
        Assert.Equal(34, Assert.IsType<TextBox>(modal.FindControl<Control>("FillByteInput")).Bounds.Height);
        Assert.Equal(34, editRow.Bounds.Height);
        Assert.Equal(32, pen.Bounds.Height);
        // The 0x prefix outside the box uses the digit font size, so the two share one baseline (measured: both bottoms on one pixel row).
        Assert.Equal(modal.FindControl<TextBox>("FillByteInput")!.FontSize, Assert.IsType<TextBlock>(editRow.Children[0]).FontSize);
        Assert.False(valueRow.IsVisible);
        Assert.True(tick.IsVisible);
        Assert.True(tick.IsEnabled);
        Assert.False(pen.IsVisible);
        Assert.False(validation.IsVisible);
        IBrush? enabledStroke = tick.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single().Stroke;
        Button confirm = Assert.IsType<Button>(modal.FindControl<Control>("ConfirmButton"));
        double tickY = tick.TranslatePoint(default, window)!.Value.Y;
        double confirmY = confirm.TranslatePoint(default, window)!.Value.Y;
        Capture(window, dark, "editing");

        row.CompleteEdit();
        host.Render();
        Assert.True(valueRow.IsVisible);
        Assert.Equal("0x00", string.Concat(value.Inlines!.OfType<Avalonia.Controls.Documents.Run>().Select(static r => r.Text)));
        Assert.False(editRow.IsVisible);
        Capture(window, dark, "custom");

        row.BeginEdit();
        row.CustomText = "F";
        host.Render();
        Assert.True(validation.IsVisible);
        Assert.Equal(host.Shell.Text.Format("OutputFillByteValidation", row.CustomText), validation.Text);
        Assert.Equal(3, validation.Text!.Split('\n').Length);
        Assert.False(tick.IsEnabled);
        Assert.False(confirm.IsEnabled);
        // The error line takes reserved room: nothing moves while the user types a wrong value.
        Assert.Equal(tickY, tick.TranslatePoint(default, window)!.Value.Y, 0.5);
        Assert.Equal(confirmY, confirm.TranslatePoint(default, window)!.Value.Y, 0.5);
        // A disabled tick must look disabled: its stroke differs from the enabled one.
        IBrush? disabledStroke = tick.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single().Stroke;
        Assert.NotEqual(Assert.IsType<ISolidColorBrush>(enabledStroke, exactMatch: false).Color, Assert.IsType<ISolidColorBrush>(disabledStroke, exactMatch: false).Color);
        Capture(window, dark, "invalid");
    }

    /// <summary>Esc in the box closes only the box. The build dialog stays open and the value stays as it was.</summary>
    [AvaloniaFact]
    public async Task EscapeInTheBoxClosesOnlyTheBox()
    {
        using TempWorkspace workspace = TempWorkspace.Create("fill-row-escape");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, width: 980, height: 720, dark: false);
        await host.LoadGeneralAsync(workspace);
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        host.Render();
        OutputDeliveryConfirmationModal modal = Assert.Single(host.Window.GetVisualDescendants().OfType<OutputDeliveryConfirmationModal>());
        OutputFillByteOptionsViewModel row = host.Shell.OutputDelivery.FillByteOptions!;
        row.BeginEdit();
        row.CustomText = "00";
        host.Render();
        TextBox input = Assert.IsType<TextBox>(modal.FindControl<Control>("FillByteInput"));

        input.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Escape });

        Assert.True(host.Shell.OutputDelivery.IsOpen);
        Assert.False(row.IsEditing);
        Assert.Equal("0xFF", row.AcceptedValue);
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

    private static async Task<MainWindowViewModel> CreateAsync(TempWorkspace workspace, CompositionHostServices? host = null)
    {
        host ??= CompositionHostServices.Create(workspace.PathFor("state"));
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

    /// <summary>The largest pixel gap between the two words that still counts as one baseline (font rounding).</summary>
    private const int MaxBaselineGapPixels = 1;

    /// <summary>
    /// The value and the Default mark are two runs of one TextBlock, so the layout gives them one text baseline.
    /// The rendered pixels are a second look only: the two words may differ by font rounding, not by a visible step.
    /// </summary>
    private static void AssertValueAndNoteShareABaseline(Window window, StackPanel row, TextBlock value)
    {
        Assert.Same(value, Assert.Single(row.Children));
        Assert.Equal(2, value.Inlines!.Count);
        Avalonia.Controls.Documents.Run[] runs = [.. value.Inlines.OfType<Avalonia.Controls.Documents.Run>()];
        Assert.Equal(2, runs.Length);
        Assert.All(runs, static run => Assert.False(string.IsNullOrEmpty(run.Text)));

        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        double scale = window.RenderScaling;
        Point origin = row.TranslatePoint(default, window)!.Value;
        int left = (int)Math.Floor(origin.X * scale);
        int top = (int)Math.Floor(origin.Y * scale);
        int width = (int)Math.Ceiling(row.Bounds.Width * scale);
        int height = (int)Math.Ceiling(row.Bounds.Height * scale);
        byte[] pixels = new byte[width * height * 4];
        GCHandle handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(new PixelRect(left, top, width, height), handle.AddrOfPinnedObject(), pixels.Length, width * 4);
        }
        finally
        {
            handle.Free();
        }

        (int valueBottom, int noteBottom) = MeasureWordBaselines(pixels, width, height);
        Assert.True(BaselinesAgree(valueBottom, noteBottom), $"Value baseline {valueBottom}, Default baseline {noteBottom}: they differ by {Math.Abs(valueBottom - noteBottom)} px.");
    }

    private static bool BaselinesAgree(int first, int second)
    {
        return Math.Abs(first - second) <= MaxBaselineGapPixels;
    }

    /// <summary>The pixel check must fail when the Default mark sits 2 px higher, and pass when the words line up.</summary>
    [Fact]
    public void BaselinePixelCheckCatchesAMisalignedWord()
    {
        (int lined, int linedNote) = MeasureWordBaselines(DrawTwoWords(valueBottom: 12, noteBottom: 12), 80, 24);
        (int raised, int raisedNote) = MeasureWordBaselines(DrawTwoWords(valueBottom: 12, noteBottom: 10), 80, 24);

        Assert.Equal((12, 12), (lined, linedNote));
        Assert.Equal((12, 10), (raised, raisedNote));
        Assert.True(BaselinesAgree(lined, linedNote));
        Assert.False(BaselinesAgree(raised, raisedNote));
    }

    /// <summary>A white 80x24 buffer with two dark blocks, a gap of 10 px apart, whose bottom rows are the given values.</summary>
    private static byte[] DrawTwoWords(int valueBottom, int noteBottom)
    {
        const int width = 80;
        const int height = 24;
        byte[] pixels = new byte[width * height * 4];
        Array.Fill(pixels, (byte)255);
        void Block(int x0, int x1, int top, int bottom)
        {
            for (int y = top; y <= bottom; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int i = ((y * width) + x) * 4;
                    pixels[i] = 0;
                    pixels[i + 1] = 0;
                    pixels[i + 2] = 0;
                }
            }
        }

        Block(2, 30, valueBottom - 8, valueBottom);
        Block(40, 70, noteBottom - 6, noteBottom);
        return pixels;
    }

    /// <summary>Splits the ink columns into the value word and the Default word and returns the bottom row of each.</summary>
    private static (int Value, int Note) MeasureWordBaselines(byte[] pixels, int width, int height)
    {
        bool IsInk(int x, int y)
        {
            int i = ((y * width) + x) * 4;
            return Math.Abs(pixels[i] - pixels[0]) + Math.Abs(pixels[i + 1] - pixels[1]) + Math.Abs(pixels[i + 2] - pixels[2]) > 90;
        }

        // A gap of 5 px or more between ink columns starts a new word.
        var words = new List<(int First, int Last)>();
        int gap = int.MaxValue;
        for (int x = 0; x < width; x++)
        {
            bool inked = Enumerable.Range(0, height).Any(y => IsInk(x, y));
            if (!inked)
            {
                gap++;
                continue;
            }
            if (words.Count == 0 || gap >= 5)
            {
                words.Add((x, x));
            }
            else
            {
                words[^1] = (words[^1].First, x);
            }
            gap = 0;
        }

        Assert.Equal(2, words.Count);
        // The baseline is the bottom row that most columns of a word share. Round glyphs overshoot by a pixel, flat glyphs do not.
        int Baseline((int First, int Last) word)
        {
            var bottoms = new List<int>();
            for (int x = word.First; x <= word.Last; x++)
            {
                int bottom = Enumerable.Range(0, height).LastOrDefault(y => IsInk(x, y), -1);
                if (bottom >= 0)
                {
                    bottoms.Add(bottom);
                }
            }

            return bottoms.GroupBy(static b => b).OrderByDescending(static g => g.Count()).ThenByDescending(static g => g.Key).First().Key;
        }

        return (Baseline(words[0]), Baseline(words[1]));
    }
}
