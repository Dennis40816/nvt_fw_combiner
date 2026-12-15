using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Owner-approved DP-free AB compilation; not certified Dummy Golden evidence.</summary>
public sealed class AbDummyDpCompilationTests
{
    /// <summary>Only explicit Dummy mode removes DP from the public authoring contract.</summary>
    [Theory]
    [InlineData("NT51919", null)]
    [InlineData("NT51929", null)]
    [InlineData("NT51932", null)]
    [InlineData("NT51950", "single")]
    [InlineData("NT51950", "cascade")]
    [InlineData("NT51951", null)]
    public void ExplicitDummyModeExposesOnlyTpBindings(string icId, string? topology)
    {
        CompiledAuthoringSelectionSnapshot result = BootstrapTestHost.Services.AbMergeAuthoring
            .GetAuthoringSnapshot(icId, topology, [], new Dictionary<string, FileStamp>(),
                new AuthoringRevision(1), dpMode: AbMergeDpMode.Dummy);
        string[] expected = icId == "NT51951" ? ["tp-a-input", "tp-b-input", "ldc-input"] : ["tp-a-input", "tp-b-input"];
        Assert.Equal(expected, result.InputBindings.Select(static binding => binding.SlotId));
    }

    /// <summary>The runtime never invents NT51950's operator topology selection.</summary>
    [Fact]
    public void PublishedAbRuntimeRejectsMissingTopologyForNt51950()
    {
        Assert.False(BootstrapTestHost.Canonical.Compiler.TryCompileAbMergeCapability("NT51950", requestedTopology: null, selectedInputSlotIds: null,
            out CompiledComposition? composition, out _, out _));
        Assert.Null(composition);
    }

}
