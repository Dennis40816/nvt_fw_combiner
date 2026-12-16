using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.ExternalTools;

/// <summary>Tests external processor request invariants.</summary>
public sealed class ExternalProcessorRequestTests
{
    /// <summary>Rejects run ids outside the plain ASCII identifier syntax.</summary>
    [Theory]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("../escape")]
    [InlineData("run id")]
    [InlineData("run/id")]
    [InlineData("run:id")]
    public void ConstructorRejectsInvalidRunIds(string runId)
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() =>
        {
            _ = new ExternalProcessorRequest(
                runId,
                "processor",
                "tool",
                new byte[] { 0x01 },
                [new ByteRange(0, 1)]);
        });

        Assert.Equal(new ArgumentException("Run id must be a plain identifier.", nameof(runId)).Message, error.Message);
    }

    /// <summary>Processor run ids keep punctuation and lengths beyond user-script run restrictions.</summary>
    [Theory]
    [InlineData("run-1_A.b", 9)]
    [InlineData("..run", 5)]
    [InlineData("r", 121)]
    public void ConstructorRetainsPlainRunIdsAndInputBytes(string prefix, int length)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        string runId = prefix.PadRight(length, 'a');
        byte[] input = [0x01];
        ExternalProcessorRequest request = new(runId, "processor", "tool", input, [new ByteRange(0, 1)]);

        Assert.Equal(runId, request.RunId);
        Assert.Equal(input, request.InputBytes.ToArray());
    }

    /// <summary>Retains the compiler-resolved IC Count separately from the selector token.</summary>
    [Fact]
    public void ConstructorRetainsResolvedIcCount()
    {
        var request = new ExternalProcessorRequest(
            "run",
            "processor",
            "tool",
            new byte[] { 0x01 },
            [new ByteRange(0, 1)],
            resolvedIcCount: 4);

        Assert.Equal(4, request.ResolvedIcCount);
    }

    /// <summary>Rejects non-positive resolved IC Count values before an adapter can re-plan them.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ConstructorRejectsNonPositiveResolvedIcCount(int resolvedIcCount)
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new ExternalProcessorRequest(
            "run",
            "processor",
            "tool",
            new byte[] { 0x01 },
            [new ByteRange(0, 1)],
            resolvedIcCount: resolvedIcCount));
    }
}
