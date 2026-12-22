using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Prevents expected outer-length coverage from acquiring a second semantic owner.</summary>
public sealed partial class CanonicalCatalogBoundaryTests
{
    /// <summary>The coverage predicate and rejection message live once in limits, and both constructors reuse them.</summary>
    [Fact]
    public void ExpectedOuterLengthCoverageHasOneDomainOwner()
    {
        const string message =
            "Expected outer lengths must cover the explicit required end and fit the in-memory limit.";
        const string call = "InputLengthPolicyLimits.ValidateExpectedOuterLengthCoverage(";
        string domain = ReadDomainSources();
        string limits = ReadText("src/NvtFwCombiner.Domain/Composition/InputLengthPolicyLimits.cs");
        string compiled = ReadText("src/NvtFwCombiner.Domain/Composition/CompiledInputSlotRequirement.cs");
        string definition = ReadText("src/NvtFwCombiner.Domain/Composition/CompositionInputDefinitions.cs");

        string domainDirectory = Path.Combine(Root.FullName, "src", "NvtFwCombiner.Domain");
        string binSegment = $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}";
        string objSegment = $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}";
        int domainPredicates = Directory.GetFiles(domainDirectory, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains(binSegment, StringComparison.OrdinalIgnoreCase))
            .Where(path => !path.Contains(objSegment, StringComparison.OrdinalIgnoreCase))
            .Sum(path => ExpectedOuterLengthCoveragePredicateRegex().Count(
                StripCommentsAndLiterals(File.ReadAllText(path))));
        Assert.Equal(1, domainPredicates);
        Assert.Equal(1, ExpectedOuterLengthCoveragePredicateRegex().Count(StripCommentsAndLiterals(limits)));
        Assert.Equal(1, CountOccurrences(domain, message));
        Assert.Equal(1, CountOccurrences(limits, message));
        Assert.Equal(1, CountOccurrences(compiled, call));
        Assert.Equal(1, CountOccurrences(definition, call));
        Assert.DoesNotContain("_expectedOuterLengths.Any", compiled, StringComparison.Ordinal);
        Assert.DoesNotContain("_expectedOuterLengths.Any", definition, StringComparison.Ordinal);
    }

    /// <summary>The owner matcher detects duplicate predicates and ignores comments and string literals.</summary>
    [Theory]
    [InlineData("lengths.Any(length => length < requiredEnd || length > int.MaxValue)", 1)]
    [InlineData("values . Any ( value => value < end || value > int . MaxValue )", 1)]
    [InlineData("a.Any(x => x < end || x > int.MaxValue); b.Any(y => y < end || y > int.MaxValue)", 2)]
    [InlineData("// lengths.Any(length => length < requiredEnd || length > int.MaxValue)", 0)]
    [InlineData("\"lengths.Any(length => length < requiredEnd || length > int.MaxValue)\"", 0)]
    public void ExpectedOuterLengthCoverageOwnerMatcherDetectsRegrowth(string source, int expectedCount)
    {
        ArgumentNullException.ThrowIfNull(source);
        Assert.Equal(
            expectedCount,
            ExpectedOuterLengthCoveragePredicateRegex().Count(StripCommentsAndLiterals(source)));
    }

    [GeneratedRegex(
        @"\.\s*Any\s*\(\s*(?:static\s+)?(?<length>\w+)\s*=>\s*\k<length>\s*<\s*\w+\s*\|\|\s*\k<length>\s*>\s*int\s*\.\s*MaxValue",
        RegexOptions.CultureInvariant)]
    private static partial Regex ExpectedOuterLengthCoveragePredicateRegex();
}
