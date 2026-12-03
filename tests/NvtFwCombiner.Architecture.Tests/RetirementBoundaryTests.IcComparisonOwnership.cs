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
    [InlineData("string.Join(\"|\", route.RouteId, selection.Binding, selection.Layout, selection.Plan) string.Join(\"|\", route.RouteId, selection.Binding, selection.Layout, selection.Plan)")]
    [InlineData("internal string Key => string.Join(")]
    [InlineData("declaration.Facts.All( declaration.Facts.All(")]
    public void IcComparisonOwnershipCountRejectsDuplicate(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        Assert.False(HasSingleIcComparisonOwner(source));
    }

    private static bool HasSingleIcComparisonOwner(string source)
    {
        // One declaration plus one caller, one canonical mapping and one legacy-key serializer.
        return source.Split("AddPhysicalCompositionDifferences(", StringSplitOptions.None).Length - 1 <= 2 &&
            source.Split("\"bank-compare\"", StringSplitOptions.None).Length - 1 <= 1 &&
            source.Split("string.Join(\"|\", route.RouteId, selection.Binding, selection.Layout, selection.Plan)", StringSplitOptions.None).Length - 1 <= 1 &&
            source.Split("declaration.Facts.All(", StringSplitOptions.None).Length - 1 <= 1 &&
            !source.Contains("internal string Key => string.Join(", StringComparison.Ordinal);
    }
}
