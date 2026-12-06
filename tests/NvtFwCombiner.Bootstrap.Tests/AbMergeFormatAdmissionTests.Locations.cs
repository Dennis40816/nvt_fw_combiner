// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class AbMergeFormatAdmissionTests
{
    /// <summary>Format disagreement points to each primary field, never the Backup or selector.</summary>
    [Fact]
    public void FormatMismatchPublishesBothExactPrimaryBytes()
    {
        FirmwareFamilyResolutionDefinition family = BuiltInV2RegistrationRegistry.FindAbMergeRegistration(
            "NT51951", "nt51951-ab-merge-1024k")!.GetFirmwareFamily();
        AbMergeFormatAdmissionResult result = AssessFormat(family, "NT51951", Configuration(family), null,
            Artifacts(Tp(0x97), Tp(0x84)));
        CompositionIssue issue = Assert.Single(result.Issues);
        Assert.Equal("AB_FORMAT_MISMATCH", issue.Code);
        Assert.Null(result.Selection);
        Assert.Collection(result.Findings,
            finding =>
            {
                Assert.Same(issue, finding.Issue);
                Assert.Equal(new CompositionIssueLocation(CompositionAddressSpaceIds.TpAInput, CompositionAddressSpaceIds.TpAInput,
                    sourceRange: new ByteRange(0x2220C, 1)), finding.ToLocation());
            },
            finding =>
            {
                Assert.Same(issue, finding.Issue);
                Assert.Equal(new CompositionIssueLocation(CompositionAddressSpaceIds.TpBInput, CompositionAddressSpaceIds.TpBInput,
                    sourceRange: new ByteRange(0x2220C, 1)), finding.ToLocation());
            });
    }

    /// <summary>A failed primary cannot manufacture an exact format-field location.</summary>
    [Fact]
    public void InvalidPrimaryPublishesNoGuessedFormatLocation()
    {
        FirmwareFamilyResolutionDefinition family = BuiltInV2RegistrationRegistry.FindAbMergeRegistration(
            "NT51951", "nt51951-ab-merge-1024k")!.GetFirmwareFamily();
        byte[] a = Tp(0x97);
        a[0x22201] = 0;
        AbMergeFormatAdmissionResult result = AssessFormat(family, "NT51951", Configuration(family), null,
            Artifacts(a, Tp(0x84)));
        Assert.Equal("AB_FORMAT_PRIMARY_INVALID", Assert.Single(result.Issues).Code);
        Assert.Empty(result.Findings);
    }
}
