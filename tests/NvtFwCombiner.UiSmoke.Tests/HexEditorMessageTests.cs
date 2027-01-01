using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.HexEditor;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Localized Hex diagnostics retain caller facts without exposing adapter diagnostics.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed class HexEditorMessageTests
{
    /// <summary>A first BIN that cannot be read says why and does not count as a selected file.</summary>
    [AvaloniaFact]
    public async Task FailedFirstLoadShowsItsReasonAndSelectsNothing()
    {
        using var workspace = TempWorkspace.Create("hex-first-load-failure");
        var editor = new HexEditorWorkspaceViewModel(
            ShellTextResources.For(ShellLanguage.English), PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
        var window = new Window { Content = new HexEditorPanel { DataContext = editor }, Width = 1200, Height = 800 };
        window.Show();

        await editor.LoadAsync(workspace.PathFor("missing.bin"), TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();

        Assert.False(editor.HasDocument);
        Assert.False(editor.HasSelectedFile);
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == editor.EditorStatus);
        window.Close();
    }

    /// <summary>Each typed editing outcome selects its own localized message and retained facts.</summary>
    [Theory]
    [InlineData(RawBinaryEditorIssueCode.InvalidAddress, "HexEditorInvalidAddressDetail")]
    [InlineData(RawBinaryEditorIssueCode.AddressOutOfRange, "HexEditorAddressOutOfRangeDetail")]
    [InlineData(RawBinaryEditorIssueCode.InvalidHexByte, "HexEditorInvalidByteDetail")]
    [InlineData(RawBinaryEditorIssueCode.InvalidHexBytes, "HexEditorInvalidBytesDetail")]
    [InlineData(RawBinaryEditorIssueCode.InvalidRange, "HexEditorInvalidRangeDetail")]
    [InlineData(RawBinaryEditorIssueCode.InputExceedsRange, "HexEditorInputExceedsRangeDetail")]
    [InlineData(RawBinaryEditorIssueCode.InvalidByteCount, "HexEditorInvalidByteCountDetail")]
    [InlineData(RawBinaryEditorIssueCode.NothingToUndo, "HexEditorNothingToUndoDetail")]
    [InlineData(RawBinaryEditorIssueCode.NothingToRedo, "HexEditorNothingToRedoDetail")]
    [InlineData(RawBinaryEditorIssueCode.InvalidAsciiText, "HexEditorInvalidAsciiSearchDetail")]
    [InlineData(RawBinaryEditorIssueCode.AsciiTextNotFound, "HexEditorAsciiSearchNotFoundDetail")]
    public async Task EditingIssuesUseLocalizedFacts(RawBinaryEditorIssueCode code, string key)
    {
        using var workspace = TempWorkspace.Create("hex-message-facts");
        string source = workspace.Write("source.bin", [0x10, 0x20, 0x30]);
        foreach (ShellLanguage language in Enum.GetValues<ShellLanguage>())
        {
            var editor = new HexEditorWorkspaceViewModel(
                ShellTextResources.For(language), PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
            await editor.LoadAsync(source, TestContext.Current.CancellationToken);
            editor.RangeStartAddress = "0x2";
            editor.RangeEndAddress = "0x1";
            editor.RangeValue = "F";
            editor.AsciiSearchText = "missing";
            editor.InsertByteCount = 17;
            string expected =
                code is RawBinaryEditorIssueCode.InvalidAddress or RawBinaryEditorIssueCode.AddressOutOfRange
                    or RawBinaryEditorIssueCode.InvalidRange
                    ? editor.Text.FormatInvariant(key, "0x2", "0x1", 3, "source.bin")
                : code is RawBinaryEditorIssueCode.InvalidHexByte or RawBinaryEditorIssueCode.InvalidHexBytes
                    ? editor.Text.FormatInvariant(key, "F")
                : code == RawBinaryEditorIssueCode.InputExceedsRange
                    ? editor.Text.FormatInvariant(key, "0x2", "0x1", "source.bin")
                : code == RawBinaryEditorIssueCode.InvalidByteCount
                    ? editor.Text.FormatInvariant(key, 17, editor.MaximumInsertByteCount, 3, "source.bin")
                : code is RawBinaryEditorIssueCode.NothingToUndo or RawBinaryEditorIssueCode.NothingToRedo
                    ? editor.Text.FormatInvariant(key, 0)
                : code == RawBinaryEditorIssueCode.AsciiTextNotFound
                    ? editor.Text.FormatInvariant(key, "missing", 3, "source.bin")
                : editor.Text.Get(key);
            Assert.Equal(expected, editor.DescribeIssue(new RawBinaryEditorIssue(code)));
            Assert.Equal(3, expected.Split('\n').Length);
        }
    }

    /// <summary>A one-byte insert from the context menu names one byte, not the count left in the insert prompt.</summary>
    [Fact]
    public async Task OneByteInsertFailureNamesTheRequestedCount()
    {
        using var workspace = TempWorkspace.Create("hex-message-one-byte");
        string source = workspace.Write("source.bin", [0x10, 0x20, 0x30]);
        var editor = new HexEditorWorkspaceViewModel(
            ShellTextResources.For(ShellLanguage.English), PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
        await editor.LoadAsync(source, TestContext.Current.CancellationToken);
        editor.InsertByteCount = 17;
        string message = editor.DescribeIssue(new RawBinaryEditorIssue(RawBinaryEditorIssueCode.InvalidByteCount), null, 1);
        Assert.Equal(editor.Text.FormatInvariant("HexEditorInvalidByteCountDetail", 1, editor.MaximumInsertByteCount, 3, "source.bin"), message);
    }

    /// <summary>Near the document limit the message names the room left, not the per-insert limit.</summary>
    [Theory]
    [InlineData(0, 1, "HexEditorDocumentFullDetail")]
    [InlineData(2, 3, "HexEditorInsertExceedsRoomDetail")]
    public async Task InsertPastTheDocumentLimitNamesTheRoomLeft(int room, int requested, string key)
    {
        using var workspace = TempWorkspace.Create("hex-message-room");
        int length = RawBinaryEditorSession.MaximumDocumentLength - room;
        string source = workspace.Write("source.bin", new byte[length]);
        foreach (ShellLanguage language in Enum.GetValues<ShellLanguage>())
        {
            var editor = new HexEditorWorkspaceViewModel(
                ShellTextResources.For(language), PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
            await editor.LoadAsync(source, TestContext.Current.CancellationToken);
            editor.RequestInsertBytesBeforeCommand.Execute(0L);
            editor.InsertByteCount = requested;
            editor.ConfirmInsertBytesCommand.Execute(null);
            Assert.Equal(editor.Text.FormatInvariant(key, requested, room, length, "source.bin"), editor.InsertBytesFeedback);
            Assert.StartsWith("source.bin", editor.InsertBytesFeedback.Split('\n')[1], StringComparison.Ordinal);
            Assert.Equal(3, editor.InsertBytesFeedback.Split('\n').Length);
        }
    }

    /// <summary>Legacy adapter sentences map as whole messages; their text never becomes visible.</summary>
    [Theory]
    [InlineData("Select a BIN file to open in Hex Editor.", false, "HexEditorNoBinSelectedDetail", 2)]
    [InlineData("The selected BIN path has no usable parent folder.", false, "HexEditorNoParentFolderDetail", 3)]
    [InlineData("The selected BIN exceeds the 8388608 byte Hex Editor limit.", false, "HexEditorDocumentTooLargeDetail", 3)]
    [InlineData("The selected BIN could not be opened.", false, "HexEditorOpenFailedDetail", 3)]
    [InlineData("Open a BIN before exporting an edited copy.", true, "HexEditorNoExportDocumentDetail", 2)]
    [InlineData("Choose a new BIN output path.", true, "HexEditorNoOutputDestinationDetail", 2)]
    [InlineData("Choose a valid new BIN output path.", true, "HexEditorInvalidOutputDestinationDetail", 3)]
    [InlineData("The output BIN was not written. Choose a new writable path that does not already exist.", true, "HexEditorSaveFailedDetail", 3)]
    public void FileFailuresUseLocalizedResources(string diagnostic, bool isSave, string key, int lines)
    {
        foreach (ShellLanguage language in Enum.GetValues<ShellLanguage>())
        {
            var editor = new HexEditorWorkspaceViewModel(
                ShellTextResources.For(language), PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
            string path = Path.Combine("folder", "selected.bin");
            editor.ShowFileFailure(RawBinaryEditorFileResult.Failure(diagnostic), path, isSave);
            Assert.Equal(editor.Text.FormatInvariant(key, "selected.bin", null, RawBinaryEditorSession.MaximumDocumentLength), editor.EditorStatus);
            Assert.Equal(lines, editor.EditorStatus.Split('\n').Length);
        }
    }

    /// <summary>A destination without a file name keeps the folder on hover and omits the empty fact.</summary>
    [Theory]
    [InlineData(false, "The output destination is invalid.\nChoose a BIN filename in a valid folder.")]
    [InlineData(true, "輸出目的地無效。\n請選擇有效資料夾中的 BIN 檔名。")]
    public void FolderOnlyDestinationOmitsTheFileNameLine(bool chinese, string expected)
    {
        HexEditorWorkspaceViewModel editor = new(
            ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English),
            PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
        string folder = "output" + Path.DirectorySeparatorChar;
        editor.ShowFileFailure(RawBinaryEditorFileResult.Failure("Choose a valid new BIN output path."), folder, isSave: true);
        Assert.Equal(expected, editor.EditorStatus);
        Assert.Equal($"{expected}\n{folder}", editor.EditorStatusTooltip);
    }

    /// <summary>Unknown adapter diagnostics are replaced by a contextual retry instruction.</summary>
    [Theory]
    [InlineData(false, "HexEditorRetryOpenAction")]
    [InlineData(true, "HexEditorRetrySaveAction")]
    public void UnknownFileFailureKeepsOnlyCallerContext(bool isSave, string actionKey)
    {
        foreach (ShellLanguage language in Enum.GetValues<ShellLanguage>())
        {
            var editor = new HexEditorWorkspaceViewModel(
                ShellTextResources.For(language), PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
            string selected = Path.Combine("folder", "selected.bin");
            editor.ShowFileFailure(RawBinaryEditorFileResult.Failure("raw diagnostic"), selected, isSave);
            Assert.Equal(editor.Text.FormatInvariant("HexEditorFileOperationFailedContextDetail", "selected.bin", editor.Text.Get(actionKey)),
                editor.EditorStatus);
            Assert.Equal($"{editor.EditorStatus}\n{selected}", editor.EditorStatusTooltip);
            Assert.Equal(2, editor.Text.HexEditorFileOperationFailedDetail.Split('\n').Length);
        }
    }

    /// <summary>Real submissions retain the correct field values and leave the narrow status at its headline.</summary>
    [Fact]
    public async Task CommandsRetainSubmittedValuesAndSeparateHeadlineFromTooltip()
    {
        using var workspace = TempWorkspace.Create("hex-message-commands");
        string source = workspace.Write("source.bin", [0x10, 0x20, 0x30]);
        foreach (ShellLanguage language in Enum.GetValues<ShellLanguage>())
        {
            var editor = new HexEditorWorkspaceViewModel(
                ShellTextResources.For(language), PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
            await editor.LoadAsync(source, TestContext.Current.CancellationToken);
            editor.ViewportAddress = "0x3";
            editor.GoToCommand.Execute(null);
            Assert.Equal(editor.Text.FormatInvariant("HexEditorAddressOutOfRangeValueDetail", "0x3", "0x0", 3, "source.bin"), editor.EditorStatus);
            Assert.Equal(editor.EditorStatus.Split('\n')[0], editor.EditorStatusHeadline);
            editor.ViewportAddress = "bad";
            editor.GoToCommand.Execute(null);
            Assert.Equal(editor.Text.FormatInvariant("HexEditorAddressOutOfRangeValueDetail", "0xBAD", "0x0", 3, "source.bin"), editor.EditorStatus);
            editor.BeginByteEditCommand.Execute(0L);
            editor.CommitByteEditCommand.Execute(new HexEditorByteEditRequest(0, "F"));
            Assert.Equal(editor.Text.FormatInvariant("HexEditorInvalidByteDetail", "F"), editor.EditorStatus);
            editor.CancelByteEditCommand.Execute(0L);
            editor.RangeStartAddress = "0x0";
            editor.RangeEndAddress = "0x2";
            editor.RangeValue = "A5 F";
            editor.ApplyRangeEditCommand.Execute(null);
            Assert.Equal(editor.Text.FormatInvariant("HexEditorInvalidBytesDetail", "A5 F"), editor.EditNotice);
            editor.IsFillModeSelected = true;
            editor.RangeValue = "F";
            editor.ApplyRangeEditCommand.Execute(null);
            Assert.Equal(editor.Text.FormatInvariant("HexEditorInvalidByteDetail", "F"), editor.EditNotice);
            editor.IsFillModeSelected = false;
            editor.RangeValue = "A5 5A";
            editor.ApplyRangeEditCommand.Execute(null);
            Assert.False(editor.HasEditFeedback);
            Assert.Equal((byte)0x5A, editor.ViewportSnapshot.Rows[0].Cells[1].PrimaryValue);
            await editor.SaveAsAsync(source, TestContext.Current.CancellationToken);
            Assert.Equal(editor.Text.FormatInvariant("HexEditorSourceReadOnlyDetail", "source.bin", "source.bin"), editor.EditorStatus);
            Assert.Equal($"{editor.EditorStatus}\n{source}", editor.EditorStatusTooltip);
            string existing = workspace.Write("existing.bin", [0xFF]);
            await editor.SaveAsAsync(existing, TestContext.Current.CancellationToken);
            Assert.Equal(editor.Text.FormatInvariant("HexEditorOutputExistsDetail", "existing.bin"), editor.EditorStatus);
            Assert.Equal($"{editor.EditorStatus}\n{existing}", editor.EditorStatusTooltip);
            editor.AsciiSearchText = "absent";
            await editor.FindAsciiCommand.ExecuteAsync(null);
            Assert.Equal(editor.Text.FormatInvariant("HexEditorAsciiSearchNotFoundDetail", "absent", 3, "source.bin"), editor.EditorStatus);
            Assert.Equal(editor.EditorStatus, editor.EditorStatusTooltip);
            editor.AsciiSearchText = "中文";
            await editor.FindAsciiCommand.ExecuteAsync(null);
            Assert.Equal(editor.Text.HexEditorInvalidAsciiSearchDetail, editor.EditorStatus);
            editor.RequestInsertBytesBeforeCommand.Execute(0L);
            foreach (decimal count in new[] { 0, editor.MaximumInsertByteCount + 1 })
            {
                editor.InsertByteCount = count;
                editor.ConfirmInsertBytesCommand.Execute(null);
                Assert.Equal(editor.Text.FormatInvariant("HexEditorInvalidByteCountDetail", count, editor.MaximumInsertByteCount, 3, "source.bin"), editor.InsertBytesFeedback);
                Assert.Equal(language == ShellLanguage.English
                    ? "Enter a whole number from 1 to 1,048,576."
                    : "請輸入 1 至 1,048,576 的整數。", editor.InsertBytesFeedback.Split('\n')[2]);
            }
        }
    }

    /// <summary>Examples and quantity units stay together; insertion facts use the hint's grouped count.</summary>
    [Fact]
    public void LocalizedMessagesKeepExamplesAndQuantitiesTogether()
    {
        foreach (ShellLanguage language in Enum.GetValues<ShellLanguage>())
        {
            ShellTextResources text = ShellTextResources.For(language);
            string bytes = text.FormatInvariant("HexEditorInvalidBytesDetail", "A5 F");
            Assert.Contains("A5\u00a05A", bytes, StringComparison.Ordinal);
            string count = text.FormatInvariant("HexEditorInvalidByteCountDetail", 0.5m, 1048576, 64, "source.bin");
            Assert.Contains("0.5", count, StringComparison.Ordinal);
            Assert.Contains("1,048,576", count, StringComparison.Ordinal);
            Assert.Contains("64\u00a0", count, StringComparison.Ordinal);
            Assert.DoesNotContain("64 ", count, StringComparison.Ordinal);
            if (language != ShellLanguage.English)
            {
                Assert.Contains("64\u00a0位\u2060元\u2060組", count, StringComparison.Ordinal);
            }
            Assert.Equal(3, count.Split('\n').Length);
            Assert.Contains(count.Split('\n')[0][^1], ".。");
            string invalidAddress = text.Get("HexEditorInvalidAddressValueDetail");
            Assert.Contains("0x10", invalidAddress.Split('\n')[2], StringComparison.Ordinal);
        }
    }

    /// <summary>The status tooltip shows each file name separately. The source tooltip retains the full path.</summary>
    [AvaloniaFact]
    public async Task StatusLabelUsesHeadlineAndExistingTooltip()
    {
        using var workspace = TempWorkspace.Create("hex-message-status");
        string source = workspace.Write("source.bin", [0x10]);
        foreach (ShellLanguage language in Enum.GetValues<ShellLanguage>())
        {
            var editor = new HexEditorWorkspaceViewModel(
                ShellTextResources.For(language), PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
            await editor.LoadAsync(source, TestContext.Current.CancellationToken);
            var panel = new HexEditorPanel { DataContext = editor };
            var window = new Window { Content = panel };
            try
            {
                window.Show();
                TextBox addressBox = panel.FindControl<TextBox>("GoToAddressTextBox")!;
                editor.ViewportAddress = "bad";
                editor.GoToCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(addressBox.Text, editor.ViewportAddress);
                Assert.Equal(editor.Text.FormatInvariant("HexEditorAddressOutOfRangeValueDetail", addressBox.Text, "0x0", 1, "source.bin"), editor.EditorStatus);
                addressBox.Text = "0x";
                Dispatcher.UIThread.RunJobs();
                editor.GoToCommand.Execute(null);
                Assert.Equal(editor.Text.FormatInvariant("HexEditorInvalidAddressValueDetail", addressBox.Text, "0x0", 1, "source.bin"), editor.EditorStatus);
                Assert.StartsWith("source.bin", editor.EditorStatus.Split('\n')[1], StringComparison.Ordinal);
                Dispatcher.UIThread.RunJobs();
                TextBlock label = Assert.Single(panel.GetVisualDescendants().OfType<TextBlock>(),
                    label => label.Text == editor.EditorStatusHeadline);
                Assert.Equal(editor.EditorStatus, ToolTip.GetTip(label));
                Assert.DoesNotContain('\n', label.Text!);

                editor.SetByteToZeroCommand.Execute(0L);
                string destination = workspace.PathFor("source.BIN");
                await editor.SaveAsAsync(destination, TestContext.Current.CancellationToken);
                Dispatcher.UIThread.RunJobs();
                string message = Assert.IsType<string>(ToolTip.GetTip(label));
                Assert.Equal($"{editor.Text.FormatInvariant("HexEditorSourceReadOnlyDetail", "source.BIN", "source.bin")}\n{destination}", message);
                string[] lines = message.Split('\n');
                Assert.Equal(5, lines.Length);
                Assert.Equal(lines[0], label.Text);
                Assert.Equal(language == ShellLanguage.English ? "Source: source.bin" : "來源：source.bin", lines[1]);
                Assert.Equal(language == ShellLanguage.English ? "Output: source.BIN" : "輸出：source.BIN", lines[2]);
                Button file = Assert.Single(panel.GetVisualDescendants().OfType<Button>(),
                    button => Equals(button.CommandParameter, source));
                Assert.Equal(source, ToolTip.GetTip(file));

                string missing = workspace.PathFor("missing.bin");
                await editor.LoadAsync(missing, TestContext.Current.CancellationToken);
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(editor.Text.FormatInvariant("HexEditorOpenFailedDetail", "missing.bin"), editor.EditorStatus);
                Assert.Equal(editor.EditorStatusHeadline, label.Text);
                Assert.Equal($"{editor.EditorStatus}\n{missing}", ToolTip.GetTip(label));
            }
            finally
            {
                window.Close();
            }
        }
    }
}
