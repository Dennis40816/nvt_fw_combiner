// Copyright (c) 2026. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Prevents another implementation of runtime firmware-version lowering.</summary>
public sealed partial class RetirementBoundaryTests
{
    /// <summary>Each moved lowering algorithm has at most one definition across the profile compilers.</summary>
    [Theory]
    [InlineData("LowerRuntimeFirmwareVersionEdit")]
    [InlineData("TryResolveFirmwareVersionBackupWrites")]
    public void FirmwareVersionLoweringDefinitionsCannotGrow(string method)
    {
        string directory = Path.Combine(Root.FullName, "src", "NvtFwCombiner.Profiles");
        string source = string.Join('\n', Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText));

        Assert.InRange(CountFirmwareVersionDefinitions(source, method), 0, 1);
    }

    /// <summary>A second method definition exceeds the shared-owner limit.</summary>
    [Fact]
    public void FirmwareVersionOwnershipCountDetectsDuplicate()
    {
        const string source = "static bool TryResolveFirmwareVersionBackupWrites( static bool TryResolveFirmwareVersionBackupWrites(";

        Assert.Equal(2, CountFirmwareVersionDefinitions(source, "TryResolveFirmwareVersionBackupWrites"));
    }

    private static int CountFirmwareVersionDefinitions(string source, string method)
    {
        return Regex.Count(source, @"\bstatic\s+\w+\s+" + Regex.Escape(method) + @"\s*\(", RegexOptions.CultureInvariant);
    }
}
