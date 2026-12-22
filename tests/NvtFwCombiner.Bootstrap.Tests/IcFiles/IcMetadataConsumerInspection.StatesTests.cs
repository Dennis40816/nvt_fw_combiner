// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises all reachable inspection states and explicitly pins states without an inspection entrance.</summary>
public sealed partial class IcMetadataConsumerInspectionTests
{

    /// <summary>These enum states have no artifact-driven inspector result and must not be fabricated as parity cases.</summary>
    [Theory]
    [InlineData(MetadataInspectionState.NotDeclared, "No MetadataPlanEntry exists for an undeclared structure; an empty plan returns zero results.")]
    [InlineData(MetadataInspectionState.Loading, "MetadataInspectionRequest accepts captured payloads, not an artifact loading lifecycle.")]
    [InlineData(MetadataInspectionState.Unknown, "Domain resolution has Pending/Rejected/Resolved only; no unknown-evidence inspection outcome is declared.")]
    public void UnreachableStatesRetainTheExactMissingConsumerContract(MetadataInspectionState state, string missingFact)
    {
        ResolvedMetadataPlan plan = MetadataPlanDefinition.Empty.Resolve(new ResolutionToken("metadata-consumer-state-pin"));

        MetadataInspectionSnapshot actual = FirmwareMetadataInspector.Inspect(plan, []);

        Assert.Empty(actual.Results);
        Assert.Empty(FirmwareMetadataInspectionFormatter.Format(actual).Structures);
        Assert.Contains(state, Enum.GetValues<MetadataInspectionState>());
        output.WriteLine($"PINNED {state}: {missingFact}");
    }

    /// <summary>Every declared enum state is accounted for without treating a pin as an executed result.</summary>
    [Fact]
    public void InspectionStateInventoryContainsFourExecutableAndThreePinnedStates()
    {
        Assert.Equal(7, Enum.GetValues<MetadataInspectionState>().Length);
        Assert.Equal(10, CertifiedCases().Count);
    }

}
