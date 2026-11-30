using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Checks ordered writes, access intersections, references and output-size policy.</summary>
public sealed partial class UserRuleCheckClassifierTests
{
    /// <summary>Adjacent half-open writes share no byte and produce no overlap warning.</summary>
    [Fact]
    public void AdjacentWritesDoNotOverlap()
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(Request([Write("a", 0, 4), Write("b", 4, 4)]));

        Assert.True(actual.CanProduceOutput);
        Assert.Empty(actual.Issues);
    }

    /// <summary>Overlap warnings name both ordered steps and the exact half-open intersection.</summary>
    [Fact]
    public void LaterWriteWinsAndRetainsBothStepLocations()
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(Request([Write("z-first", 2, 6), Write("a-last", 6, 4)]));

        Assert.True(actual.CanProduceOutput);
        Assert.Empty(actual.Failures);
        AssertIssue(Assert.Single(actual.Warnings), UserRuleCheckKind.OverlappingWrites,
            "user-rule.write.overlap", CompositionIssueSeverity.Warning, "a-last",
            new UserRuleCheckEvidence.Overlap("z-first", "a-last", Range("flash", 6, 2)),
            [new CompositionIssueLocation("flash", operationId: "z-first", outputRange: new ByteRange(6, 2)),
             new CompositionIssueLocation("flash", operationId: "a-last", outputRange: new ByteRange(6, 2))], "z-first", "a-last");
    }

    /// <summary>Three writes to one byte retain every pair in later-step then earlier-step order.</summary>
    [Fact]
    public void ThreeWritesRetainEveryOverlapPair()
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(Request(
            [Write("a", 0, 1), Write("b", 0, 1), Write("c", 0, 1)]));

        Assert.True(actual.CanProduceOutput);
        Assert.Empty(actual.Failures);
        Assert.Equal([("a", "b"), ("a", "c"), ("b", "c")], actual.Warnings.Select(static issue =>
        {
            UserRuleCheckEvidence.Overlap overlap = Assert.IsType<UserRuleCheckEvidence.Overlap>(Detail(issue).Evidence);
            Assert.Equal(Range("flash", 0, 1), overlap.Intersection);
            return (overlap.EarlierStepId, overlap.LaterStepId);
        }));
    }

    /// <summary>Only a distinct later step creates a two-step overlap diagnostic.</summary>
    [Fact]
    public void MultipleTargetsOfOneStepAreNotTwoSteps()
    {
        UserRuleStepFacts step = Write("one", 0, 4) with { Writes = [Range("flash", 0, 4), Range("flash", 2, 4)] };

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(Request([step]));

        Assert.Empty(actual.Issues);
    }

    /// <summary>Even a partial intersection with a hidden region is reported in output coordinates.</summary>
    [Fact]
    public void PartialHiddenRegionWriteReportsOnlyTheIntersection()
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(WithAccess(RegionAccessKind.Hidden));

        Assert.True(actual.CanProduceOutput);
        AssertIssue(Assert.Single(actual.Issues), UserRuleCheckKind.RestrictedRegionWrite,
            "user-rule.region.restricted-write", CompositionIssueSeverity.Warning, "write",
            new UserRuleCheckEvidence.Access("reserved", RegionAccessKind.Hidden, Range("flash", 6, 2)),
            [new CompositionIssueLocation("flash", operationId: "write", outputRange: new ByteRange(6, 2), regionId: "reserved")],
            "reserved");
    }

    /// <summary>A read-only region uses the same warning policy and preserves its declared access.</summary>
    [Fact]
    public void ReadOnlyRegionWriteIsAWarning()
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(WithAccess(RegionAccessKind.ReadOnly));

        Assert.True(actual.CanProduceOutput);
        Assert.Empty(actual.Failures);
        Assert.Equivalent(new UserRuleCheckEvidence.Access("reserved", RegionAccessKind.ReadOnly, Range("flash", 6, 2)),
            Detail(Assert.Single(actual.Warnings)).Evidence, strict: true);
    }

    /// <summary>An identically numbered region in another space is not an output write intersection.</summary>
    [Fact]
    public void RegionAccessNeverMixesAddressSpaces()
    {
        UserRuleCheckRequest request = Request([Write("write", 4, 4)]) with
        {
            Layout = Layout() with
            {
                Regions = [new UserRuleRegion("input-only", Range("dp-input", 4, 4), RegionAccessKind.Hidden)],
            },
        };

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.Empty(actual.Issues);
    }

    /// <summary>Every writable Domain access kind remains free from the hidden/read-only warning.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void WritableRegionAccessHasNoWarning(int access)
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(WithAccess((RegionAccessKind)access));

        Assert.Empty(actual.Issues);
    }

    /// <summary>A missing reference blocks output before any operation needs to write bytes.</summary>
    [Fact]
    public void MissingRegionReferenceBlocksOutput()
    {
        UserRuleRegionReference reference = new("flash", "missing");
        UserRuleCheckRequest request = Request([new UserRuleStepFacts("lookup") { RegionReferences = [reference] }]);

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.False(actual.CanProduceOutput);
        AssertIssue(Assert.Single(actual.Issues), UserRuleCheckKind.MissingRegion,
            "user-rule.region.missing", CompositionIssueSeverity.Error, "lookup",
            new UserRuleCheckEvidence.RegionReference(reference),
            [new CompositionIssueLocation("flash", operationId: "lookup", regionId: "missing")]);
    }

    /// <summary>Region identity and address space must both resolve.</summary>
    [Theory]
    [InlineData("flash", true)]
    [InlineData("dp-input", false)]
    public void RegionReferencesResolveWithinTheirNamedSpace(string space, bool canProduceOutput)
    {
        UserRuleCheckRequest request = WithAccess(RegionAccessKind.Whole) with
        {
            Steps = [new UserRuleStepFacts("lookup") { RegionReferences = [new UserRuleRegionReference(space, "reserved")] }],
        };

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.Equal(canProduceOutput, actual.CanProduceOutput);
        string[] expectedCodes = canProduceOutput ? [] : ["user-rule.region.missing"];
        Assert.Equal(expectedCodes, actual.Issues.Select(static issue => issue.Cause.Code));
    }

    /// <summary>A requested noncanonical size is a warning containing the requested and declared sizes.</summary>
    [Fact]
    public void NoncanonicalOutputSizeStillAllowsOutput()
    {
        UserRuleCheckRequest request = Request([]) with { RequestedOutputLength = 24 };

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.True(actual.CanProduceOutput);
        AssertIssue(Assert.Single(actual.Issues), UserRuleCheckKind.OutputLengthNotDeclared,
            "user-rule.output.length-not-declared", CompositionIssueSeverity.Warning, "output",
            new UserRuleCheckEvidence.Size(24, [16, 32]), []);
    }

    /// <summary>An absent request uses IC capacity even when it is not a member of sizes.</summary>
    [Fact]
    public void DefaultCapacityDoesNotProduceASizeWarning()
    {
        UserRuleCheckRequest request = Request([Write("write", 23, 1)]) with { Layout = Layout() with { Capacity = 24 } };

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.True(actual.CanProduceOutput);
        Assert.Empty(actual.Issues);
    }

    /// <summary>Any explicitly declared size may be requested without warning.</summary>
    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    public void DeclaredOutputSizeHasNoWarning(long size)
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(Request([]) with { RequestedOutputLength = size });

        Assert.Empty(actual.Issues);
    }
}
