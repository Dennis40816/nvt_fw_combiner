// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Protects complete outer-layout diagnostics when publication narrows its metadata reads.</summary>
public sealed partial class IcMetadataProjectionComparisonTests
{

    /// <summary>Incomplete bank geometry fails with a typed fact refusal rather than physical metadata.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReferenceBankProjectionRefusesIncompleteGeometry(bool missingRegion)
    {
        (string file, string layoutId, _, _, _) =
            IcMetadataComparisonFixture.ReferenceBaseLayouts().First(static row => row.Pins == 16);
        IcLayout original = fixture.Catalog.Ics[file].Layouts[layoutId];
        IcLayout changed = original with
        {
            Banks = missingRegion ? [.. original.Banks.Select(static bank => bank with { TpCodeRegion = null })]
                : [original.Banks[0]],
        };

        IcMetadataProjection projection = IcMetadataProjector.Project(changed);

        Assert.Empty(projection.Structures);
        Assert.Contains(projection.Errors, static error =>
            error.Code == IcFileErrorCode.MissingFact && error.Subject == "metadata.bank-geometry");
    }

}
