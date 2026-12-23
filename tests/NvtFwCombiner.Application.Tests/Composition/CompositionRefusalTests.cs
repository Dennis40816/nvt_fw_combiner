using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Composition;

/// <summary>Verifies the immutable typed refusal returned before execution.</summary>
public sealed class CompositionRefusalTests
{
    /// <summary>The refusal snapshots its issues, keeps their order and joins them into one display line.</summary>
    [Fact]
    public void ConstructorCopiesIssuesAndPreservesDeterministicMessage()
    {
        var source = new List<CompositionIssue>
        {
            new("FORMAT_A", "First refusal."),
            new("FORMAT_B", "Second refusal."),
        };

        var refusal = new CompositionRefusal(source);
        source.Clear();

        Assert.Equal(2, refusal.Issues.Count);
        Assert.Equal("FORMAT_A: First refusal. | FORMAT_B: Second refusal.", refusal.Message);
        _ = Assert.Throws<NotSupportedException>(() => ((IList<CompositionIssue>)refusal.Issues).Clear());
    }

    /// <summary>A refusal must always contain at least one structured issue.</summary>
    [Fact]
    public void ConstructorRejectsNullOrEmptyIssues()
    {
        _ = Assert.Throws<ArgumentNullException>(() => new CompositionRefusal(null!));
        _ = Assert.Throws<ArgumentException>(() => new CompositionRefusal([]));
    }
}
