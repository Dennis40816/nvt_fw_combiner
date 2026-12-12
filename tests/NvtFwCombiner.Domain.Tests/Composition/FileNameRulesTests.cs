using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

/// <summary>Distinguishes delivery templates, plain staging names and runtime output names.</summary>
public sealed class FileNameRulesTests
{
    /// <summary>Dot names and embedded controls enter the checks at different levels.</summary>
    [Theory]
    [InlineData("output.bin", false, false, false)]
    [InlineData("sub/output.bin", true, true, true)]
    [InlineData(@"sub\output.bin", true, true, true)]
    [InlineData("C:output.bin", true, true, true)]
    [InlineData(".", false, true, true)]
    [InlineData("..", false, true, true)]
    [InlineData("output\t1.bin", false, false, true)]
    public void EachPolicyRetainsItsAcceptedNames(string name, bool pathCharacter, bool path, bool pathOrControl)
    {
        Assert.Equal(pathCharacter, FileNameRules.ContainsPathCharacter(name));
        Assert.Equal(path, FileNameRules.HasPathSyntax(name));
        Assert.Equal(pathOrControl, FileNameRules.HasPathOrControlSyntax(name));
    }

    /// <summary>Protocol blocks identify the source argument in staging failures.</summary>
    [Fact]
    public void BlockSourceRejectsDirectories()
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() => new ExternalProcessorProtocolBlock(
            "input", ExternalProcessorProtocolBlockSourceKind.StagedFile, "inputs/source.bin", 0, new ByteRange(0, 1)));

        Assert.Equal(new ArgumentException("External processor staging file names must be plain file names.",
            "sourceFileName").Message, error.Message);
    }

    /// <summary>Template admission rejects a path before checking the required tokens.</summary>
    [Fact]
    public void AdditionalDeliveryRejectsPathsBeforeTokens()
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() => new CompiledAdditionalDelivery(
            CompiledAdditionalDelivery.AbAFlashCodeKind, new ByteRange(0, 1), "sub/{ic}.bin", []));

        Assert.Equal(new ArgumentException("Additional delivery templates must be plain file names.",
            "fileNameTemplate").Message, error.Message);
    }

    /// <summary>Runtime syntax failures take precedence over the Windows filename policy.</summary>
    [Theory]
    [InlineData("sub/out?.bin", "Runtime output file names must not contain path or control syntax.")]
    [InlineData("out\t1.bin", "Runtime output file names must not contain path or control syntax.")]
    [InlineData("out?.bin", "Reject output policy cannot declare invalid filename characters.")]
    [InlineData("CON.bin", "Output templates must be safe Windows file names after token rendering.")]
    public void RuntimeNameRetainsCallerParameterAndFailureOrder(string name, string message)
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() =>
            CompiledOutputNamingRequirement.ValidateRuntimeLiteralFileName(name, "outputFileName"));

        Assert.Equal("outputFileName", error.ParamName);
        Assert.Equal(message + " (Parameter 'outputFileName')", error.Message);
    }
}
