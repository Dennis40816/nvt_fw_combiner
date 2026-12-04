// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Metadata products retain the admitted source's exact capture failure without fallback.</summary>
public sealed class IcBuiltInFirmwareMetadataRefusalTests
{
    /// <summary>All metadata entry points preserve the same immutable capture refusal.</summary>
    [Fact]
    public void MissingReceiptIsNotReplacedByMetadataOrPolicyFacts()
    {
        IcTreeResourceFixture resources = new();
        _ = resources.Resources.Remove(BuiltInIcTreeSource.ReceiptName);
        IcBuiltInFirmwareSource source = new(resources.Source());
        BuiltInFirmwareSourceRefusal expected = new(BuiltInFirmwareSourceRefusalKind.CaptureRejected,
            "EmbeddedIcTree.Capture", CaptureRefusal: new BuiltInIcTreeRefusal(
                BuiltInIcTreeRefusalCode.MissingResource, BuiltInIcTreeSource.ReceiptName));

        Assert.Equal(expected, Assert.IsType<BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Refused>(
            source.ResolveMetadataDefinition(new("family", "1", new string('0', 64), "definition"))).Refusal);
        Assert.Equal(expected, Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure>.Refused>(
            source.CreateCapabilityDisclosure([], [])).Refusal);
        Assert.Equal(expected, Assert.IsType<BuiltInFirmwareSourceResult<IReadOnlyList<MetadataPlanDefinition>>.Refused>(
            source.CreateFullImageMetadataPlans()).Refusal);
        Assert.Equal(expected, Assert.IsType<BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Refused>(
            source.LoadConfigurationFamily()).Refusal);
        Assert.Equal(expected, Assert.IsType<BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Refused>(
            source.ReadMetadataDefinition(new("missing", "missing", "missing"))).Refusal);
        Assert.Equal(expected, Assert.IsType<BuiltInFirmwareSourceResult<FirmwareAbFormatPolicy>.Refused>(
            source.ReadFormatPolicy(new("missing", "missing", "missing"))).Refusal);
        Assert.Equal(1, resources.ReadCount);
    }
}
