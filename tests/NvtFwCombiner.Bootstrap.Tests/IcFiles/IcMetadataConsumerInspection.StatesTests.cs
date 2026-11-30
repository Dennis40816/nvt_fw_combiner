// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises all reachable inspection states and explicitly pins states without an inspection entrance.</summary>
public sealed partial class IcMetadataConsumerInspectionTests
{
    /// <summary>Missing, truncated, invalid and valid artifacts reach the same typed state for both sources.</summary>
    [Theory]
    [InlineData(MetadataInspectionState.WaitingForArtifact, FirmwareMetadataStructureResolutionFailure.MissingArtifact)]
    [InlineData(MetadataInspectionState.BlockedByArtifact, FirmwareMetadataStructureResolutionFailure.ArtifactRangeOutOfBounds)]
    [InlineData(MetadataInspectionState.Invalid, FirmwareMetadataStructureResolutionFailure.StructureDecodeFailed)]
    [InlineData(MetadataInspectionState.Value, null)]
    public void SyntheticArtifactsRetainTheFullTypedStateAndFailure(
        MetadataInspectionState state, FirmwareMetadataStructureResolutionFailure? failure)
    {
        FirmwareFamilyResolutionDefinition product = fixture.Families["nt51950-ab-merge/families/nt51950-ab-merge.json"];
        FirmwareImageMap map = Assert.Single(product.ImageMaps, static candidate => candidate.MapId == "nt51950-ab-merge-512k");
        IcMetadataProjection projection = fixture.Project("ic/nt51950.yaml", "nt51950-ab-merge-512k-ab-merge-banks");
        FirmwareMetadataStructure expectedStructure = Assert.Single(product.GetStructuresForMap(map.MapId),
            static structure => structure.StructureId == "tp-a-primary-firmware-config");
        FirmwareMetadataStructure actualStructure = Assert.Single(projection.Structures,
            static structure => structure.StructureId == "tp-a-primary-firmware-config");
        // Primary FWConfig's integer fields decode zero; a failed relation is still a decoded value.
        // Only the Invalid row uses an independent synthetic assertion declaration on both paths.
        (expectedStructure, actualStructure) = state == MetadataInspectionState.Invalid
            ? AssertedStateStructures(fixture.Catalog.Ics["ic/nt51950.yaml"].Layouts["nt51950-ab-merge-512k-ab-merge-banks"])
            : (expectedStructure, actualStructure);
        TopologySelection topology = IcMetadataComparisonFixture.Topology(1);
        ResolvedMetadataPlan baseline = IcMetadataComparisonFixture.ConsumerPlan(map, "NT51950", [expectedStructure], topology);
        ResolvedMetadataPlan candidate = IcMetadataComparisonFixture.ConsumerPlan(map, "NT51950", [actualStructure], topology);
        FirmwareArtifactPayload[] artifacts = StateArtifacts(state);

        MetadataInspectionSnapshot expected = FirmwareMetadataInspector.Inspect(baseline, artifacts);
        MetadataInspectionSnapshot actual = FirmwareMetadataInspector.Inspect(candidate, artifacts);

        EqualSnapshots(expected, actual);
        MetadataInspectionResult result = Assert.Single(actual.Results);
        Assert.Equal(state, result.State);
        Assert.Equal(failure, result.Resolution?.Failure);
    }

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

    private static FirmwareArtifactPayload[] StateArtifacts(MetadataInspectionState state)
    {
        byte[] bytes = new byte[0x22300];
        bytes[0x22200] = 0x31;
        bytes[0x22201] = 0xCE;
        bytes[0x2220C] = 0x84;
        return state switch
        {
            MetadataInspectionState.WaitingForArtifact => [],
            MetadataInspectionState.BlockedByArtifact => [new("tp-a-input", new byte[1])],
            MetadataInspectionState.Invalid => [new("tp-a-input", new byte[0x22300])],
            MetadataInspectionState.Value => [new("tp-a-input", bytes)],
            MetadataInspectionState.NotDeclared or MetadataInspectionState.Loading or MetadataInspectionState.Unknown =>
                throw new ArgumentOutOfRangeException(nameof(state), "State has no artifact-driven inspector entrance."),
            _ => throw new ArgumentOutOfRangeException(nameof(state)),
        };
    }

    private static (FirmwareMetadataStructure Expected, FirmwareMetadataStructure Actual) AssertedStateStructures(IcLayout layout)
    {
        const string declaration = """
            id: "synthetic-asserted-byte"
            kind: "structure"
            required: false
            at:
              space: "tp-a-input"
              start: "0x22200"
              end: "0x22201"
              within: "a-tp-code"
            fields:
              -
                id: "value"
                kind: "scalar"
                required: false
                at:
                  space: "synthetic-asserted-byte"
                  start: "0x0"
                  end: "0x1"
                decoder: "u8le"
            asserts:
              -
                at:
                  space: "synthetic-asserted-byte"
                  start: "0x0"
                  end: "0x1"
                equals: "31"
            """;
        YamlMapping node = Assert.IsType<YamlMapping>(Assert.IsType<IcFileResult<YamlNode>.Success>(
            RestrictedYamlReader.Read(declaration)).Value);
        IcLocatedField field = new("synthetic-asserted-byte", "synthetic-asserted-byte", false,
            new IcMetadataField("synthetic-asserted-byte", "structure", false, null, [], node));
        IcMetadataProjection projection = Assert.IsType<IcFileResult<IcMetadataProjection>.Success>(
            IcMetadataProjector.ProjectField(layout, field)).Value;
        FirmwareMetadataStructure expected = new("synthetic-asserted-byte", "tp-a-input", 1,
            new FirmwareAbsoluteRangeLocator(new FirmwareAddressedRange("flash", new ByteRange(0x22200, 1)), "a-tp-code"),
            [new FirmwareMetadataField("value", 0, 1, FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.LittleEndian)],
            [FirmwareMetadataByteAssertion.Exact(0, [0x31])]);
        return (expected, Assert.Single(projection.Structures));
    }
}
