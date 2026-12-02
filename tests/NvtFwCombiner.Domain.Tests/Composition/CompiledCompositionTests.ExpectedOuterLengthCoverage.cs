using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

/// <summary>Characterizes expected outer-length coverage through both constructor routes.</summary>
public sealed partial class CompiledCompositionTests
{
    private const string ExpectedOuterLengthCoverageMessage =
        "Expected outer lengths must cover the explicit required end and fit the in-memory limit.";

    /// <summary>Empty, insufficient, and oversized expected-length sets rejected by both routes.</summary>
    public static TheoryData<long[]?, string?, string> RejectedExpectedOuterLengthCoverageCases =>
    [
        new TheoryDataRow<long[]?, string?, string>(null, null, ExpectedOuterLengthCoverageMessage),
        new TheoryDataRow<long[]?, string?, string>(
            [], "INPUT_OUTER_LENGTH", "Expected outer lengths must contain between 1 and 8 values."),
        new TheoryDataRow<long[]?, string?, string>([7], "INPUT_OUTER_LENGTH", ExpectedOuterLengthCoverageMessage),
        new TheoryDataRow<long[]?, string?, string>([7, 8], "INPUT_OUTER_LENGTH", ExpectedOuterLengthCoverageMessage),
        new TheoryDataRow<long[]?, string?, string>(
            [int.MaxValue + 1L], "INPUT_OUTER_LENGTH", ExpectedOuterLengthCoverageMessage),
        new TheoryDataRow<long[]?, string?, string>(
            [8, int.MaxValue + 1L], "INPUT_OUTER_LENGTH", ExpectedOuterLengthCoverageMessage),
    ];

    /// <summary>Both constructors retain the exact exception type, message, and parameter for every rejection.</summary>
    [Theory]
    [MemberData(nameof(RejectedExpectedOuterLengthCoverageCases))]
    public void SourceViewCoverageConstructorsRejectInvalidExpectedOuterLengthsIdentically(
        long[]? expectedOuterLengths,
        string? unexpectedOuterLengthIssueCode,
        string expectedMessage)
    {
        ArgumentException expected = new(expectedMessage, nameof(expectedOuterLengths));

        ArgumentException compiled = Assert.Throws<ArgumentException>(() =>
            new CompiledSourceViewCoverageInputLengthRequirement(
                expectedOuterLengths,
                unexpectedOuterLengthIssueCode,
                requiredEndExclusive: 8,
                shortInputIssueCode: "INPUT_SHORT"));
        ArgumentException definition = Assert.Throws<ArgumentException>(() =>
            new SourceViewCoverageInputLengthDefinition(
                expectedOuterLengths,
                unexpectedOuterLengthIssueCode,
                requiredEndExclusive: 8,
                shortInputIssueCode: "INPUT_SHORT"));

        Assert.Equal(expected.ParamName, compiled.ParamName);
        Assert.Equal(expected.ParamName, definition.ParamName);
        Assert.Equal(expected.Message, compiled.Message);
        Assert.Equal(compiled.Message, definition.Message);
    }

    /// <summary>Exact coverage and the in-memory boundary stay inclusive, with optional diagnostics unconstrained.</summary>
    [Theory]
    [InlineData(8L, 8L)]
    [InlineData(int.MaxValue + 0L, int.MaxValue + 0L)]
    [InlineData(int.MaxValue + 1L, null)]
    public void SourceViewCoverageConstructorsPreserveExpectedOuterLengthBoundaries(
        long expectedOuterLength,
        long? requiredEndExclusive)
    {
        long[] expectedOuterLengths = [expectedOuterLength];
        string? shortInputIssueCode = requiredEndExclusive is null ? null : "INPUT_SHORT";

        CompiledSourceViewCoverageInputLengthRequirement compiled = new(
            expectedOuterLengths,
            "INPUT_OUTER_LENGTH",
            requiredEndExclusive,
            shortInputIssueCode);
        SourceViewCoverageInputLengthDefinition definition = new(
            expectedOuterLengths,
            "INPUT_OUTER_LENGTH",
            requiredEndExclusive,
            shortInputIssueCode);

        Assert.Equal(expectedOuterLengths, compiled.ExpectedOuterLengths);
        Assert.Equal(expectedOuterLengths, definition.ExpectedOuterLengths);
        Assert.Equal(requiredEndExclusive, compiled.RequiredEndExclusive);
        Assert.Equal(requiredEndExclusive, definition.RequiredEndExclusive);
    }
}
