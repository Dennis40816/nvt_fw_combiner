// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>All tools/admission entry points retain the capture refusal before consulting product facts.</summary>
public sealed class IcBuiltInFirmwareToolsRefusalTests
{
    /// <summary>No status or product can be synthesized from an unadmitted embedded tree.</summary>
    [Fact]
    public void MissingReceiptRefusesEveryToolProductAndAdmission()
    {
        IcTreeResourceFixture resources = new();
        _ = resources.Resources.Remove(BuiltInIcTreeSource.ReceiptName);
        IcBuiltInFirmwareSource source = new(resources.Source());
        BuiltInFirmwareSourceRefusal expected = new(BuiltInFirmwareSourceRefusalKind.CaptureRejected,
            "EmbeddedIcTree.Capture", CaptureRefusal: new BuiltInIcTreeRefusal(
                BuiltInIcTreeRefusalCode.MissingResource, BuiltInIcTreeSource.ReceiptName));

        Assert.Equal(expected, Refusal(source.ReadAdmissionStatus()));
        Assert.Equal(expected, Refusal(source.ReadExternalInvocation("nfc-nt51950-ab-merge-combiner-v1")));
        Assert.Equal(expected, Refusal(source.ReadPostbuildProfile("nfc.nt51925.ctrlram-postbuild-v1")));
        Assert.Equal(expected, Refusal(source.ReadTpFlashMap("NT51925", "2.0.0")));
        Assert.Equal(expected, Refusal(source.ReadCtrlRamRoute(new CtrlRamV2RouteKey(
            "NT51925", "nfc.nt51925.ctrlram-postbuild-v1", LegacyCombinerPostbuildBranch.SingleChip))));
        Assert.Equal(expected, Refusal(source.ReadToolFacts(new BuiltInFirmwareToolRequest(
            "NT51925", "unknown", ImmutableDictionary<string, IcFactValue>.Empty))));
        Assert.Equal(1, resources.ReadCount);
    }

    private static BuiltInFirmwareSourceRefusal Refusal<T>(BuiltInFirmwareSourceResult<T> result)
    {
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<T>.Refused>(result).Refusal;
        _ = Assert.Throws<InvalidDataException>(() => result.Require());
        return refusal;
    }
}
