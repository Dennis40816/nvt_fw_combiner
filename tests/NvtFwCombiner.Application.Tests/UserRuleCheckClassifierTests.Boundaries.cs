using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Composition.UserRules;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Locks user-rule output boundaries and input read admission without file or process access.</summary>
public sealed partial class UserRuleCheckClassifierTests
{
    /// <summary>A write ending exactly at the output length passes; one byte above fails.</summary>
    [Theory]
    [InlineData(15, true)]
    [InlineData(16, true)]
    [InlineData(17, false)]
    public void OutputBoundaryIsExact(long endExclusive, bool canProduceOutput)
    {
        UserRuleCheckRequest request = Request([Write("write", 8, endExclusive - 8)]);

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        string[] expectedCodes = canProduceOutput ? [] : ["user-rule.write.past-output-length"];
        Assert.Equal(canProduceOutput, actual.CanProduceOutput);
        Assert.Equal(expectedCodes, actual.Failures.Select(static issue => issue.Cause.Code));
        Assert.Empty(actual.Warnings);
    }

    /// <summary>A rejected write retains its complete addressed range and effective output limit.</summary>
    [Fact]
    public void OutputBoundaryFailureRetainsTypedEvidence()
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(Request([Write("write", 8, 9)]));

        AssertIssue(Assert.Single(actual.Issues), UserRuleCheckKind.WritePastOutputLength,
            "user-rule.write.past-output-length", CompositionIssueSeverity.Error, "write",
            new UserRuleCheckEvidence.Write(Range("flash", 8, 9), 16),
            [new CompositionIssueLocation("flash", operationId: "write", outputRange: new ByteRange(8, 9))]);
        Assert.False(actual.CanProduceOutput);
    }

    /// <summary>An explicit size controls bounds even when the IC capacity is larger.</summary>
    [Fact]
    public void RequestedLengthControlsTheWriteBoundary()
    {
        UserRuleCheckRequest request = Request([Write("write", 13, 2)]) with { RequestedOutputLength = 14 };

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.False(actual.CanProduceOutput);
        Assert.Equal("user-rule.output.length-not-declared", Assert.Single(actual.Warnings).Cause.Code);
        Assert.Equivalent(new UserRuleCheckEvidence.Write(Range("flash", 13, 2), 14),
            Detail(Assert.Single(actual.Failures)).Evidence, strict: true);
    }

    /// <summary>Read admission uses the source range end, including its nonzero offset.</summary>
    [Theory]
    [InlineData(15, false)]
    [InlineData(16, true)]
    [InlineData(17, true)]
    public void InputBoundaryIsExact(long inputLength, bool canProduceOutput)
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(Request([Read(inputLength)]));

        string[] expectedCodes = canProduceOutput ? [] : ["user-rule.input.too-short"];
        Assert.Equal(canProduceOutput, actual.CanProduceOutput);
        Assert.Equal(expectedCodes, actual.Failures.Select(static issue => issue.Cause.Code));
        Assert.Empty(actual.Warnings);
    }

    /// <summary>A short read without padding reports the input, range, length and unavailable byte count.</summary>
    [Fact]
    public void ShortInputCarriesItsSourceCoordinates()
    {
        UserRuleStepFacts read = Read(15);

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(Request([read]));

        AssertIssue(Assert.Single(actual.Issues), UserRuleCheckKind.InputTooShort,
            "user-rule.input.too-short", CompositionIssueSeverity.Error, "read",
            new UserRuleCheckEvidence.Read(read.Reads[0], 1),
            [new CompositionIssueLocation("dp-input", "dp", operationId: "read", sourceRange: new ByteRange(8, 8))]);
        Assert.Equal(0, Assert.IsType<UserRuleCheckEvidence.Read>(Detail(actual.Issues[0]).Evidence).FilledLength);
    }

    /// <summary>Declared padding covers only the requested missing bytes and remains a warning.</summary>
    [Theory]
    [InlineData(8, 8, 10, 6)]
    [InlineData(20, 4, 10, 4)]
    [InlineData(8, 8, 0, 8)]
    public void PaddingReportsTheActualFilledLength(long start, long length, long inputLength, long filledLength)
    {
        UserRuleStepFacts read = Read(inputLength, 0xFF, start, length);

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(Request([read]));

        Assert.True(actual.CanProduceOutput);
        Assert.Empty(actual.Failures);
        AssertIssue(Assert.Single(actual.Warnings), UserRuleCheckKind.PaddingApplied,
            "user-rule.input.padding-applied", CompositionIssueSeverity.Warning, "read",
            new UserRuleCheckEvidence.Read(read.Reads[0], filledLength),
            [new CompositionIssueLocation("dp-input", "dp", operationId: "read", sourceRange: new ByteRange(start, length))]);
        Assert.Equal(filledLength, Assert.IsType<UserRuleCheckEvidence.Read>(Detail(actual.Warnings[0]).Evidence).FilledLength);
    }

    /// <summary>Declaring padding produces no warning when the complete read is available.</summary>
    [Fact]
    public void UnusedPaddingHasNoDiagnostic()
    {
        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(Request([Read(16, 0xFF)]));

        Assert.True(actual.CanProduceOutput);
        Assert.Empty(actual.Issues);
    }

    /// <summary>An unreadable input cannot become an all-padding success.</summary>
    [Fact]
    public void PaddingCannotHideAnUnreadableInput()
    {
        UserRuleStepFacts read = Read(null, 0xFF);

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(Request([read]));

        Assert.False(actual.CanProduceOutput);
        AssertIssue(Assert.Single(actual.Issues), UserRuleCheckKind.InputUnreadable,
            "user-rule.input.unreadable", CompositionIssueSeverity.Error, "read",
            new UserRuleCheckEvidence.Read(read.Reads[0], 0),
            [new CompositionIssueLocation("dp-input", "dp", operationId: "read", sourceRange: new ByteRange(8, 8))]);
    }

    /// <summary>Byte ranges remain checked at the maximum supported signed offset.</summary>
    [Fact]
    public void LargestRepresentableReadDoesNotOverflow()
    {
        UserRuleStepFacts read = Read(long.MaxValue - 1, 0, long.MaxValue - 2, 2);

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(Request([read]));

        Assert.True(actual.CanProduceOutput);
        Assert.Equivalent(new UserRuleCheckEvidence.Read(read.Reads[0], 1),
            Detail(Assert.Single(actual.Warnings)).Evidence, strict: true);
    }

    /// <summary>The largest representable output end passes without allocating an image.</summary>
    [Fact]
    public void LargestRepresentableOutputEndPasses()
    {
        UserRuleCheckRequest request = Request([Write("write", long.MaxValue - 1, 1)]) with
        {
            Layout = Layout() with { Capacity = long.MaxValue },
        };

        UserRuleCheckResult actual = UserRuleCheckClassifier.Classify(request);

        Assert.True(actual.CanProduceOutput);
        Assert.Empty(actual.Issues);
    }
}
