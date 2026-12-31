// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.IcFiles;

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
        LegacyCombinerPostbuildProfile profile = Assert.Single(BuiltInPostbuildProfileCatalog.GetProfiles("NT51925"),
            static candidate => candidate.ProcessorId == "nfc.nt51925.ctrlram-postbuild-v1");
        LegacyCombinerPostbuildPlanSelector selector = Assert.Single(profile.PlanSelectors,
            static candidate => candidate.Branch == LegacyCombinerPostbuildBranch.SingleChip);
        Assert.Equal(expected, Refusal(source.ReadCtrlRamRoute(profile.ResolvePlan(selector, 1), 262144)));
        Assert.Equal(1, resources.ReadCount);
    }

    private static BuiltInFirmwareSourceRefusal Refusal<T>(BuiltInFirmwareSourceResult<T> result)
    {
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<T>.Refused>(result).Refusal;
        _ = Assert.Throws<InvalidDataException>(() => result.Require());
        return refusal;
    }
}
