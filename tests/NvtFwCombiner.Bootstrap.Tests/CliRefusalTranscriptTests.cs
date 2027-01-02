using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Freezes the complete CLI text of a few refusals before validator code moves. Most existing tests check only
/// that the code appears.
/// </summary>
public sealed class CliRefusalTranscriptTests
{
    private const string MergeFailed = "Customized Merge failed; no JSON report was written. Issues:\n";

    /// <summary>Two mappings that write the same byte are refused with this text.</summary>
    [Fact]
    public Task OverlappingMappingsKeepTheirRefusalText()
    {
        return AssertRefusalAsync(
            "customized-merge|build|--profile|NT51950|--size|4|--mapping|0+0+2={source}|--mapping|0+1+2={source}" +
            "|--output|{output}",
            1,
            MergeFailed +
            "  - general.admission.target-intersection [general.admission.target-intersection:customized-merge-map-1:" +
            "customized-merge-map-2:output-image:1-2]: Customized Merge mappings 'customized-merge-map-1' and " +
            "'customized-merge-map-2' intersect in 'output-image' at [0x1, 0x2).\n");
    }

    /// <summary>A mapping that writes past the output is refused with this text.</summary>
    [Fact]
    public Task TargetOutOfBoundsKeepsItsRefusalText()
    {
        return AssertRefusalAsync(
            "customized-merge|build|--profile|NT51950|--size|4|--mapping|0+3+2={source}|--output|{output}",
            1,
            MergeFailed +
            "  - general.admission.target-out-of-bounds [general.admission.target-out-of-bounds:customized-merge-map-1]: " +
            "Customized Merge mapping 'customized-merge-map-1' target [0x3, 0x5) is outside address space " +
            "'output-image'.\n");
    }

    /// <summary>A mapping start that is not a number is a usage refusal with this text.</summary>
    [Fact]
    public Task UnreadableMappingStartKeepsItsRefusalText()
    {
        return AssertRefusalAsync(
            "customized-merge|build|--profile|NT51950|--size|4|--mapping|x+0+2={source}|--output|{output}",
            64,
            "error: ui.customized-merge.range-invalid: Customized Merge mapping 'customized-merge-map-1' is invalid: " +
            "Range start must be a non-negative hexadecimal or decimal byte offset.\n");
    }

    /// <summary>A reserved device name as the bundle folder is a usage refusal with this text.</summary>
    [Fact]
    public Task ReservedBundleNameKeepsItsRefusalText()
    {
        return AssertRefusalAsync(
            "customized-merge|build|--profile|NT51950|--size|2|--mapping|0+0+2={source}" +
            "|--bundle-parent|{workspace}|--bundle-name|CON",
            64,
            "error: bundle-destination.name.reserved: Bundle folder name uses a reserved Windows device name.\n");
    }

    /// <summary>A Saved Rule with a newer schema version is refused with this text.</summary>
    [Fact]
    public Task NewerSavedRuleSchemaKeepsItsRefusalText()
    {
        return AssertRefusalAsync(
            "saved-rule|validate|{rule}",
            1,
            "Saved rule validation failed:\n" +
            "  saved-rule.schema-version.unsupported at $.schemaVersion: This Saved Rule needs a newer NFC.\n");
    }

    private static async Task AssertRefusalAsync(string commandLine, int exitCode, string error)
    {
        using var workspace = TempWorkspace.Create("nfc-cli-refusal-transcript");
        string source = workspace.Write("source.bin", [0x10, 0x11]);
        string rule = workspace.Write("rule.json", "{\"schemaVersion\":\"9.9\"}"u8.ToArray());
        string output = workspace.PathFor("output.bin");
        string[] arguments =
        [
            .. commandLine.Split('|').Select(argument => argument
                .Replace("{source}", source, StringComparison.Ordinal)
                .Replace("{output}", output, StringComparison.Ordinal)
                .Replace("{rule}", rule, StringComparison.Ordinal)
                .Replace("{workspace}", workspace.Root, StringComparison.Ordinal)),
        ];

        CliRunResult result = await CliTestHarness.RunAsync(arguments, TestContext.Current.CancellationToken);

        Assert.Equal(error, result.Error.ReplaceLineEndings("\n"));
        Assert.Equal(exitCode, result.ExitCode);
        Assert.Empty(result.Output);
        // No output file, bundle folder or staging entry appears beside the two inputs.
        string[] inputs = [rule, source];
        Assert.Equal(inputs.Order(StringComparer.Ordinal),
            Directory.GetFileSystemEntries(workspace.Root).Order(StringComparer.Ordinal));
    }
}
