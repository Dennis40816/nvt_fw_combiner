// Copyright (c) 2026. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Prevents another implementation of runtime firmware-version lowering.</summary>
public sealed partial class RetirementBoundaryTests
{
    /// <summary>Each shared lowering or bank request owner has exactly one definition across the profile compilers.</summary>
    [Theory]
    [InlineData("LowerRuntimeFirmwareVersionEdit")]
    [InlineData("TryResolveFirmwareVersionBackupWrites")]
    [InlineData("CreateBankLocalRequest")]
    public void FirmwareVersionLoweringDefinitionsCannotGrow(string method)
    {
        string directory = Path.Combine(Root.FullName, "src", "NvtFwCombiner.Profiles");
        string source = string.Join('\n', Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText));

        Assert.Equal(1, CountFirmwareVersionDefinitions(source, method));
    }

    /// <summary>Bank materialization consumes the compiled local plan instead of reconstructing a second local request.</summary>
    [Fact]
    public void BankMaterializationCannotReintroduceLocalRequestConstruction()
    {
        string source = ReadText("src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Banks.cs");

        Assert.DoesNotContain("IcRuleCompiler.CompileBankLocal(", source, StringComparison.Ordinal);
        Assert.DoesNotContain("IcRuleCompiler.Compile(", source, StringComparison.Ordinal);
        Assert.DoesNotContain("IcRuleCompiler.CreateBankLocalRequest(", source, StringComparison.Ordinal);
        Assert.DoesNotContain("new IcRuleCompileRequest(", source, StringComparison.Ordinal);
    }

    /// <summary>A second method definition exceeds the shared-owner limit.</summary>
    [Theory]
    [InlineData("bool")]
    [InlineData("List<ByteRange>")]
    [InlineData("(bool Found, ByteRange Range)")]
    [InlineData("ByteRange[]")]
    [InlineData("ByteRange?")]
    public void FirmwareVersionOwnershipCountDetectsDuplicate(string returnType)
    {
        string source = "static bool TryResolveFirmwareVersionBackupWrites() { } static " + returnType +
            " TryResolveFirmwareVersionBackupWrites() { }";

        Assert.Equal(2, CountFirmwareVersionDefinitions(source, "TryResolveFirmwareVersionBackupWrites"));
    }

    /// <summary>Calls and unrelated method definitions cannot satisfy the shared-owner requirement.</summary>
    [Fact]
    public void FirmwareVersionOwnershipCountRejectsMissingDefinition()
    {
        Assert.Equal(0, CountFirmwareVersionDefinitions(
            "static bool Other() { return TryResolveFirmwareVersionBackupWrites(); }", "TryResolveFirmwareVersionBackupWrites"));
    }

    private static int CountFirmwareVersionDefinitions(string source, string method)
    {
        return Regex.Count(source, @"\bstatic\s+[\w.<>,?\[\]()\s]+?\s+" + Regex.Escape(method) + @"\s*\(", RegexOptions.CultureInvariant);
    }
}
