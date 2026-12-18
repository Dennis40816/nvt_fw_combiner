using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Ratchets existing Presentation policy references while migration remains tracked work.</summary>
public sealed partial class PresentationBoundaryTests
{
    private const string UiLogicSourceDirectory = "src/NvtFwCombiner.Presentation.Avalonia";

    private static (string Path, string Symbol, int Count)[] ReadUiLogicReferences(
        Regex rule,
        string relativeDirectory = UiLogicSourceDirectory)
    {
        string directory = Path.Combine(Root.FullName, relativeDirectory);
        return FindUiLogicReferences(
            rule,
            Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
                .Where(path => !HasPathSegment(path, "bin") && !HasPathSegment(path, "obj"))
                .Select(path => Path.GetRelativePath(Root.FullName, path).Replace('\\', '/'))
                .Select(path => (path, ReadText(path))));
    }

    private static (string Path, string Symbol, int Count)[] FindUiLogicReferences(
        Regex rule,
        IEnumerable<(string Path, string Source)> sources)
    {
        List<(string Path, string Symbol, int Count)> references = [];
        foreach ((string path, string source) in sources)
        {
            foreach (IGrouping<string, Match> group in rule.Matches(source)
                         .Cast<Match>()
                         .GroupBy(match => NormalizeUiLogicSymbol(match.Groups["symbol"].Value),
                             StringComparer.Ordinal))
            {
                references.Add((path, group.Key, group.Count()));
            }
        }

        return [.. references.OrderBy(reference => reference.Path, StringComparer.Ordinal)
            .ThenBy(reference => reference.Symbol, StringComparer.Ordinal)];
    }

    private static string NormalizeUiLogicSymbol(string symbol)
    {
        return string.Concat(symbol.Where(character => !char.IsWhiteSpace(character)));
    }

    private static string[] UiLogicMismatchMessages(
        (string Path, string Symbol, int Count)[] allowed,
        (string Path, string Symbol, int Count)[] actual)
    {
        Dictionary<(string Path, string Symbol), int> remaining = actual.ToDictionary(
            reference => (reference.Path, reference.Symbol), reference => reference.Count);
        List<string> messages = [];
        foreach ((string path, string symbol, int count) in allowed)
        {
            if (!remaining.Remove((path, symbol), out int observed))
            {
                messages.Add($"Stale UI logic allowance: {path} / {symbol}. Remove it; do not replace it.");
            }
            else if (count != observed)
            {
                messages.Add($"UI logic occurrence change: {path} / {symbol}: allowed {count}, found {observed}. " +
                    "Remove migrated occurrences from the baseline; never increase it.");
            }
        }

        foreach (((string path, string symbol), int count) in remaining)
        {
            messages.Add($"New UI logic: {path} / {symbol} ({count}). Use the Application owner.");
        }

        return [.. messages.Order(StringComparer.Ordinal)];
    }

    /// <summary>New, stale, duplicated, and partially removed references all trip the production ratchet gate.</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    public void UiLogicRatchetRejectsInventoryDrift(int allowedCount, int actualCount)
    {
        const string path = UiLogicSourceDirectory + "/Synthetic.cs";
        (string Path, string Symbol, int Count)[] allowed = allowedCount == 0
            ? []
            : [(path, "File.WriteAllText", allowedCount)];
        string source = string.Concat(Enumerable.Repeat("File.WriteAllText(destination, payload);", actualCount));
        (string Path, string Symbol, int Count)[] actual =
            FindUiLogicReferences(UiStorageLogicRule(), [(path, source)]);

        Assert.NotEmpty(UiLogicMismatchMessages(allowed, actual));
    }

    /// <summary>A removed allowance cannot be transferred to another file even when the total stays unchanged.</summary>
    [Fact]
    public void UiLogicRatchetRejectsRelocatedReferences()
    {
        (string Path, string Symbol, int Count)[] allowed = [("Existing.cs", "File.WriteAllText", 1)];
        (string Path, string Symbol, int Count)[] actual =
            FindUiLogicReferences(UiStorageLogicRule(), [("New.cs", "File.WriteAllText(path, text);")]);

        Assert.Equal(2, UiLogicMismatchMessages(allowed, actual).Length);
    }

    /// <summary>Removing both migrated code and its allowance leaves the ratchet satisfied.</summary>
    [Fact]
    public void UiLogicRatchetAcceptsMigrationWithAllowanceRemoval()
    {
        Assert.Empty(UiLogicMismatchMessages([], []));
    }

    /// <summary>
    /// Address-to-bar placement and build-blocker notifications each retain one implementation.
    /// The removed segment-union scale has no allowance, so its return fails this test.
    /// </summary>
    [Fact]
    public void SharedUiProjectionsRetainOneImplementation()
    {
        (string Path, string Symbol, int Count)[] expected =
        [
            (UiLogicSourceDirectory + "/ViewModels/MainWindowViewModel.MessageCenter.cs",
                "OnPropertyChanged(nameof(HasMergeBuildBlocker))", 1),
            (UiLogicSourceDirectory + "/Views/OutputLayoutBar.cs",
                "Math.Clamp(address-part.Start,0,part.Length)", 1),
        ];

        Assert.Equal(expected, ReadUiLogicReferences(UiSharedProjectionRule()));
    }

    /// <summary>The shared-projection guard detects a second copy of either implementation.</summary>
    [Fact]
    public void SharedUiProjectionGuardDetectsReintroducedCopies()
    {
        const string source = """
            model.Segments.Concat(model.RowSegments);
            Math.Clamp(address - part.Start, 0, part.Length);
            OnPropertyChanged(nameof(HasMergeBuildBlocker));
            """;
        (string Path, string Symbol, int Count)[] expected =
        [
            ("Duplicate.cs", "Math.Clamp(address-part.Start,0,part.Length)", 2),
            ("Duplicate.cs", "OnPropertyChanged(nameof(HasMergeBuildBlocker))", 2),
            ("Duplicate.cs", "model.Segments.Concat(model.RowSegments)", 2),
        ];
        (string Path, string Symbol, int Count)[] actual = FindUiLogicReferences(
            UiSharedProjectionRule(), [("Duplicate.cs", string.Join(Environment.NewLine, source, source))]);

        Assert.Equal(expected, actual);
    }

    // These are conservative source-symbol guards, not a C# parser: comments and literals also count.
    // Keep each (repository-relative path, symbol) allowance and its occurrence count deletion-only.

    [GeneratedRegex(
        @"\b(?<symbol>model\s*\.\s*Segments\s*\.\s*Concat\s*\(\s*model\s*\.\s*RowSegments\s*\)|Math\s*\.\s*Clamp\s*\(\s*address\s*-\s*part\s*\.\s*Start\s*,\s*0\s*,\s*part\s*\.\s*Length\s*\)|OnPropertyChanged\s*\(\s*nameof\s*\(\s*HasMergeBuildBlocker\s*\)\s*\))",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex UiSharedProjectionRule();

    [GeneratedRegex(
        @"\b(?<symbol>(?:General\w*UseCase|WorkflowNavigationTransaction|WorkflowModeNavigationStage)\s*\.\s*\w+|(?:\w+\s*\.\s*)?(?:InspectFirmwareBatchAsync|Prepare\w*SessionAsync|SetSlotFileAsync|SelectSlotFile|SetAbSameTpFileAsync|SetAbDummyDpModeAsync|ApplyAbDummyDpMode|RefreshContextState\w*|Stage\w*Navigation\w*|Commit\w*Navigation\w*|Restore\w*Navigation\w*|RunCatalog\w*Async|Apply(?:AbMerge|CtrlRam|StandardMerge)LaunchAsync|ApplyStartupContext|BeginRun|CompleteRun|CancelRun)|WorkflowInspectionRequest|WorkflowInspectionOperationResult|CtrlRamFirmwareVersionDraftState|FirmwareInspectionBatchRequest)\s*\(",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex UiWorkflowLogicRule();

    [GeneratedRegex(
        @"\b(?<symbol>(?:\w+\s*\.\s*)?(?:Get\w*Admission|Get\w*Readiness|TryCreateDraft|TryResolve\w*Initializer|CanPublish|CanBuild\w*|CanPreview\w*|CanRun\w*|CanCancel\w*|CanReplay\w*|CanRetryPendingActivation|Validate\w*ContextRefresh|ValidateProgress|TryGetCommittedBuildOutput|AwaitCaptureSurfaceAsync)|DesktopCaptureFailureException)\s*(?:\(|=>)|\b(?<symbol>PendingActivationRecoveryStatus\s*\.\s*\w+|ShellPreloadStageState\s*\.\s*\w+)",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex UiAdmissionLogicRule();

    [GeneratedRegex(
        @"\b(?<symbol>JsonDocument\s*\.\s*Parse(?:Async)?|CompositionRunReportJson\s*\.\s*\w+|(?:\w+\s*\.\s*)?(?:TryGetProperty|GetProperty|ParseHexDiffReplay|MatchesPersistableAlignedContext|MatchesDifferenceEvidence)|OutputDifferenceReplaySegment(?:\s*\.\s*\w+)?)\s*\(",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex UiReportProtocolLogicRule();

    [GeneratedRegex(
        @"\b(?<symbol>(?:File|Directory|JsonSerializer|LocalJsonDocument|Encoding\s*\.\s*UTF8|Convert)\s*\.\s*\w+|FileStream|FileInfo|DirectoryInfo|StreamWriter|StreamReader|Utf8JsonReader|Utf8JsonWriter|(?:\w+\s*\.\s*)?(?:ReadAsync|WriteAsync|RetainPayloadBudget|TryRetainHistoryBytes))\s*(?:<[^;(){}]+>)?\s*\(",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex UiStorageLogicRule();

    [GeneratedRegex(
        @"\b(?<symbol>(?:byte|Byte)\s*\.\s*(?:TryParse|Parse)|Convert\s*\.\s*ToByte)\s*\(",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex UiFirmwareVersionParserLogicRule();

}
