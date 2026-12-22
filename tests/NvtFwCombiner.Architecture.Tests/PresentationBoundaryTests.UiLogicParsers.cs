namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Firmware version byte parsing belongs to the Application draft.</summary>
public sealed partial class PresentationBoundaryTests
{
    /// <summary>Presentation and CLI must use the shared parser.</summary>
    [Fact]
    public void UiFirmwareVersionByteParserCopiesOnlyGoDown()
    {
        (string Path, string Symbol, int Count)[] actual =
        [
            .. ReadUiLogicReferences(UiFirmwareVersionParserLogicRule(), "src/NvtFwCombiner.Cli"),
            .. ReadUiLogicReferences(UiFirmwareVersionParserLogicRule()),
        ];

        Assert.Empty(UiLogicMismatchMessages([], actual));
    }

    /// <summary>A local parser is reported whichever byte conversion call it uses.</summary>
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
}
