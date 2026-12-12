namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Freezes existing Storage references until their semantic owners absorb them.</summary>
public sealed partial class PresentationBoundaryTests
{
    /// <summary>New references and stale allowances both fail; existing logic is not moved by this guard.</summary>
    [Fact]
    public void UiLogicStorageReferencesRemainWithinDeletionOnlyBaseline()
    {
        (string Path, string Symbol, int Count)[] allowed = UiStorageLogicAllowances;

        Assert.InRange(allowed.Length, 0, 24);
        Assert.InRange(allowed.Sum(reference => reference.Count), 0, 30);
        Assert.Empty(UiLogicMismatchMessages(allowed, ReadUiLogicReferences(UiStorageLogicRule())));
    }

    /// <summary>The Storage detector rejects unlisted semantic operations, including formatting variants.</summary>
    [Theory]
    [InlineData("System.IO.File . WriteAllText\n(path, payload);", "File.WriteAllText")]
    [InlineData("File.AppendAllTextAsync(path, payload);", "File.AppendAllTextAsync")]
    [InlineData("new System.IO.FileStream(path, mode);", "FileStream")]
    [InlineData("JsonSerializer.Deserialize<Payload>(json);", "JsonSerializer.Deserialize")]
    [InlineData("await otherStore.WriteAsync(path, bytes);", "otherStore.WriteAsync")]
    public void UiLogicStorageDetectorFindsNewViolations(string source, string symbol)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(symbol);
        (string Path, string Symbol, int Count)[] actual =
            FindUiLogicReferences(UiStorageLogicRule(), [("Unlisted.cs", source)]);

        Assert.Equal(symbol, Assert.Single(actual).Symbol);
        Assert.NotEmpty(UiLogicMismatchMessages([], actual));
    }

    // Owner-approved existing references only. Delete migrated pairs and lower counts/ceilings together.
    // Never add, transfer, rename, or increase an allowance to make new Presentation policy pass.
    private static (string Path, string Symbol, int Count)[] UiStorageLogicAllowances =>
    [
        (UiLogicSourceDirectory + "/DesktopScreenshotCapture.cs",
            "files.WriteAsync", 1),
        (UiLogicSourceDirectory + "/LocalJsonDocument.cs",
            "JsonSerializer.DeserializeAsync", 2),
        (UiLogicSourceDirectory + "/ReportHistoryFileStore.cs",
            "files.ReadAsync", 1),
        (UiLogicSourceDirectory + "/ReportHistoryFileStore.cs",
            "ReportPresentationViewModel.TryRetainHistoryBytes", 1),
        (UiLogicSourceDirectory + "/ReportHistoryFileStore.cs",
            "files.WriteAsync", 1),
        (UiLogicSourceDirectory + "/ReportHistoryFileStore.cs",
            "JsonSerializer.SerializeToUtf8Bytes", 1),
        (UiLogicSourceDirectory + "/ReportHistoryFileStore.cs",
            "LocalJsonDocument.GetPath", 1),
        (UiLogicSourceDirectory + "/ReportHistoryFileStore.cs",
            "RetainPayloadBudget", 2),
        (UiLogicSourceDirectory + "/ShellPreferenceFileStore.cs",
            "files.ReadAsync", 1),
        (UiLogicSourceDirectory + "/ShellPreferenceFileStore.cs",
            "files.WriteAsync", 1),
        (UiLogicSourceDirectory + "/ShellPreferenceFileStore.cs",
            "JsonSerializer.SerializeToUtf8Bytes", 1),
        (UiLogicSourceDirectory + "/ShellPreferenceFileStore.cs",
            "LocalJsonDocument.GetPath", 1),
        (UiLogicSourceDirectory + "/StartupTraceFileSink.cs",
            "FileStream", 1),
        (UiLogicSourceDirectory + "/StartupTraceFileSink.cs",
            "Utf8JsonWriter", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportHistoryEntryViewModel.cs",
            "Encoding.UTF8.GetByteCount", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReportPresentationViewModel.cs",
            "JsonSerializer.Serialize", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportPresentationViewModel.History.cs",
            "TryRetainHistoryBytes", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferenceJson.cs",
            "Encoding.UTF8.GetCharCount", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferenceJson.cs",
            "Utf8JsonReader", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReportReviewViewModel.OutputDifferenceReplay.cs",
            "Convert.FromBase64String", 2),
        (UiLogicSourceDirectory + "/Views/ReportModal.axaml.cs",
            "Encoding.UTF8.GetBytes", 1),
        (UiLogicSourceDirectory + "/Views/ReportModal.axaml.cs",
            "StreamWriter", 1),
        (UiLogicSourceDirectory + "/Views/ReportModal.axaml.cs",
            "WriteAsync", 1),
        (UiLogicSourceDirectory + "/Views/ReportModal.axaml.cs",
            "writer.WriteAsync", 1),
    ];
}

