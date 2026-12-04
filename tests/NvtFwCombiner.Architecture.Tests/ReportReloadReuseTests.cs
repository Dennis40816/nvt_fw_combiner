// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Prevents the shared V2 report comparison owners from being copied back into consumers.</summary>
public sealed class ReportReloadReuseTests
{
    /// <summary>Each moved implementation has one source owner; adding a second occurrence exceeds its cap.</summary>
    [Theory]
    [InlineData("BuiltInFirmwareComparisonTestSupport.Rebinding.cs", "Authoring = Rebind(row.Authoring, fingerprint),")]
    [InlineData("BuiltInFirmwareComparisonTestSupport.cs", "string state = IsolatedLocalState.CreateDirectory(\"ctrlram-host\");")]
    [InlineData("DeliveredReportComparison.cs", "NormalizeRecordedString(report, \"StartedAtUtc\", \"<instant>\");")]
    public void MovedReportComparisonImplementationsKeepOneSourceOwner(string ownerFile, string fragment)
    {
        ArgumentNullException.ThrowIfNull(ownerFile);
        ArgumentNullException.ThrowIfNull(fragment);
        string owner = "tests/NvtFwCombiner.TestSupport/" + ownerFile;
        string[] directories =
        [
            "tests/NvtFwCombiner.TestSupport",
            "tests/NvtFwCombiner.Bootstrap.Tests",
            "tests/NvtFwCombiner.UiSmoke.Tests",
        ];
        string[] sources = [.. directories.SelectMany(directory => Directory.EnumerateFiles(
                Path.Combine(Root.FullName, directory), "*.cs", SearchOption.AllDirectories))
            .Select(path => Path.GetRelativePath(Root.FullName, path).Replace('\\', '/'))
            .Where(static path => !path.Contains("/obj/", StringComparison.Ordinal) && !path.Contains("/bin/", StringComparison.Ordinal))];
        int count = sources.Sum(path => CountOccurrences(ReadText(path), fragment));

        Assert.Equal(1, count);
        Assert.Equal(1, CountOccurrences(ReadText(owner), fragment));
        // Negative case: one pasted implementation must exceed the same fixed cap.
        Assert.Equal(2, CountOccurrences(ReadText(owner) + fragment, fragment));
    }
}
