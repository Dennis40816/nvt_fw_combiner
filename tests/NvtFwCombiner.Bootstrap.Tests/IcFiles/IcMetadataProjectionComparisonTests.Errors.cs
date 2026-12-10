// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Protects complete outer-layout diagnostics when publication narrows its metadata reads.</summary>
public sealed partial class IcMetadataProjectionComparisonTests
{
    /// <summary>Bank names, layout identity and declaration order do not supply projection semantics.</summary>
    [Fact]
    public void ReferenceBankProjectionUsesDeclaredGeometryInsteadOfNamesOrOrder()
    {
        (string file, string layoutId, string familyPath, string mapId, _) =
            IcMetadataComparisonFixture.ReferenceBaseLayouts().First(static row => row.Pins == 16);
        IcLayout selected = IcMetadataComparisonFixture.ReferenceBaseSelections(fixture.Catalog, file, layoutId)[0].Selection.Layout;
        IcLayout renamed = selected with
        {
            Id = "synthetic-reference-layout",
            Banks = [.. selected.Banks.Reverse().Select((bank, index) => bank with
            {
                Id = $"synthetic-bank-{index}",
                RegionInstance = $"synthetic-instance-{index}",
            })],
        };

        Assert.Empty(Measure(renamed, fixture.Families[familyPath].GetStructuresForMap(mapId)));
    }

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
