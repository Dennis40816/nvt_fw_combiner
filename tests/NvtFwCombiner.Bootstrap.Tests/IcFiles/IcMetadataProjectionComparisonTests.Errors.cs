// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Protects complete outer-layout diagnostics when publication narrows its metadata reads.</summary>
public sealed partial class IcMetadataProjectionComparisonTests
{
    /// <summary>A narrowed comparison rejects either a lost error or an added error.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReferenceBaseComparisonRejectsLostOrAddedError(bool addError)
    {
        (string file, string layoutId, _, _, _) = IcMetadataComparisonFixture.ReferenceBaseLayouts()
            .First(static row => row.Pins == 16);
        (IcLayout layout, FirmwareMetadataStructure[] expected, IcMetadataProjection projection) =
            ReferenceBaseMetadata(file, fixture.Catalog.Ics[file].Layouts[layoutId]);
        IcFileError error = Assert.Single(projection.Errors);
        IcMetadataProjection changed = projection with
        {
            Errors = addError ? [.. projection.Errors, error with { Code = IcFileErrorCode.InvalidField }] : [],
        };

        _ = Assert.Throws<Xunit.Sdk.EqualException>(() => Measure(layout, expected, changed));
    }

    /// <summary>Errors on the consumed outer A Header survive alongside its compared structure.</summary>
    [Fact]
    public void ReferenceBaseComparisonRetainsOuterAddressHeaderErrors()
    {
        (string file, string layoutId, _, _, _) = IcMetadataComparisonFixture.ReferenceBaseLayouts()
            .First(static row => row.Pins == 16);
        IcLayout original = fixture.Catalog.Ics[file].Layouts[layoutId];
        const string headerId = "type-ab-tpa-tp-flash-header";
        IcLocatedField header = Assert.Single(original.Fields, static field => field.Id == headerId);
        IcLayout layout = original with { Fields = [.. original.Fields, header] };
        (_, FirmwareMetadataStructure[] expected, IcMetadataProjection projection) = ReferenceBaseMetadata(file, layout);
        IcFileError headerError = Assert.Single(IcMetadataProjector.Project(layout).Errors,
            static error => error.Code == IcFileErrorCode.DuplicateId && error.Subject == headerId);

        string[] differences = Measure(layout, expected, projection);

        Assert.Contains(headerError, projection.Errors);
        Assert.Contains(projection.Structures, static structure => structure.StructureId == headerId);
        Assert.Contains($"Error[{headerId}]: DuplicateId:{headerId}", differences);
    }
}
