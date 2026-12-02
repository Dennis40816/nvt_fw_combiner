// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Keeps canonical bank preparation and physical composition comparison under one test owner.</summary>
public sealed partial class RetirementBoundaryTests
{
    /// <summary>The retired inline preparation and composition traversal cannot grow a second copy.</summary>
    [Fact]
    public void IcBankComparisonHasOnePreparationAndPhysicalTraversal()
    {
        string directory = Path.Combine(Root.FullName, "tests", "NvtFwCombiner.Bootstrap.Tests", "IcFiles");
        string source = string.Join('\n', Directory.EnumerateFiles(directory, "*.cs").Select(File.ReadAllText));

        Assert.True(HasSingleIcComparisonOwner(source));
    }

    /// <summary>A second traversal or canonical mapping fixture fails the ownership count.</summary>
    [Theory]
    [InlineData("AddPhysicalCompositionDifferences( AddPhysicalCompositionDifferences( AddPhysicalCompositionDifferences(")]
    [InlineData("\"bank-compare\" \"bank-compare\"")]
    public void IcComparisonOwnershipCountRejectsDuplicate(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        Assert.False(HasSingleIcComparisonOwner(source));
    }

    private static bool HasSingleIcComparisonOwner(string source)
    {
        // One declaration plus one caller, and one canonical synthetic mapping.
        return source.Split("AddPhysicalCompositionDifferences(", StringSplitOptions.None).Length - 1 <= 2 &&
            source.Split("\"bank-compare\"", StringSplitOptions.None).Length - 1 <= 1;
    }
}
