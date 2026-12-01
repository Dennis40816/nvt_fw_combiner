namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Counts the duplicated firmware version byte parser until one owner replaces both copies.</summary>
public sealed partial class PresentationBoundaryTests
{
    /// <summary>The parser exists once in Presentation and once in Cli. The count can only go down.</summary>
    [Fact]
    public void UiFirmwareVersionByteParserCopiesOnlyGoDown()
    {
        (string Path, string Symbol, int Count)[] allowed = UiFirmwareVersionParserAllowances;
        (string Path, string Symbol, int Count)[] actual =
        [
            .. ReadUiLogicReferences(UiFirmwareVersionParserLogicRule(), "src/NvtFwCombiner.Cli"),
            .. ReadUiLogicReferences(UiFirmwareVersionParserLogicRule()),
        ];

        Assert.InRange(allowed.Length, 0, 2);
        Assert.InRange(allowed.Sum(reference => reference.Count), 0, 2);
        Assert.Empty(UiLogicMismatchMessages(allowed, actual));
    }

    /// <summary>A third parser is reported, whichever of the byte conversion calls it uses.</summary>
    [Theory]
    [InlineData("byte.TryParse(text, NumberStyles.AllowHexSpecifier, culture, out value);", "byte.TryParse")]
    [InlineData("System.Byte . Parse\n(text);", "Byte.Parse")]
    [InlineData("Convert.ToByte(text, 16);", "Convert.ToByte")]
    public void UiFirmwareVersionByteParserDetectorFindsNewCopies(string source, string symbol)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(symbol);
        (string Path, string Symbol, int Count)[] actual =
            FindUiLogicReferences(UiFirmwareVersionParserLogicRule(), [("Unlisted.cs", source)]);

        Assert.Equal(symbol, Assert.Single(actual).Symbol);
        Assert.NotEmpty(UiLogicMismatchMessages([], actual));
    }

    // Delete an entry when its copy moves to the shared owner. Never add one.
    private static (string Path, string Symbol, int Count)[] UiFirmwareVersionParserAllowances =>
    [
        ("src/NvtFwCombiner.Cli/ReplaceCliCommandHandler.CtrlRam.Choices.cs", "byte.TryParse", 1),
        (UiLogicSourceDirectory + "/ViewModels/CtrlRamFirmwareVersionEditorViewModel.cs", "byte.TryParse", 1),
    ];
}
