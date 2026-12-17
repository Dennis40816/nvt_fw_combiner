// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Infrastructure.Tests.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.FlashMaps;

/// <summary>Checks that the TP Overview is projected from the embedded IC declarations.</summary>
public sealed class IcFlashMapProjectionTests
{
    /// <summary>Every declared slot is projected with its rows. Row values are covered by the catalog tests.</summary>
    [Fact]
    public void EmbeddedMapsProjectEveryDeclaredSlot()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);
        BuiltInTpFlashMapCatalog.Catalog projected =
            Assert.IsType<IcFileResult<BuiltInTpFlashMapCatalog.Catalog>.Success>(BuiltInTpFlashMapCatalog.Project(source)).Value;
        (string Ic, string Version)[] slots =
        [
            ("NT51917", "1.0.0"), ("NT51919", "1.0.0"), ("NT51923", "1.0.0"),
            ("NT51925", "1.0.0"), ("NT51925", "2.0.0"),
            ("NT51926", "1.0.0"), ("NT51927", "1.0.0"), ("NT51928", "1.0.0"),
            ("NT51929", "1.0.0"), ("NT51932", "1.0.0"), ("NT51950", "1.0.0"), ("NT51951", "1.0.0"),
        ];
        Assert.Equal(slots.Length, source.Catalog.Require().Ics.Values.Sum(static ic => ic.FlashMaps.Length));
        int rowCount = 0;
        foreach ((string ic, string version) in slots)
        {
            Assert.True(projected.TrySelect(ic, version, out TpFlashMapProfile? profile, out string? issue), issue);
            Assert.NotNull(profile);
            Assert.Equal(ic, profile.IcId);
            rowCount += profile.Regions.Count;
        }
        Assert.Equal(131, rowCount);
    }

    /// <summary>Broken references fail during tree admission, before a map can be projected.</summary>
    [Theory]
    [InlineData("ic/nt51923.yaml", "region: \"diff-ctrlram-0\"", "region: \"missing-region\"")]
    [InlineData("ic/nt51923.yaml", "ic: \"NT51923\"\n        layout:", "ic: \"missing-ic\"\n        layout:")]
    [InlineData("ic/nt51950.yaml", "capacity-layouts: [\"nt51950-standard-merge-256k\"", "capacity-layouts: [\"missing-layout\"")]
    public void MissingMapReferenceRejectsTree(string path, string before, string after)
    {
        IcBuiltInFirmwareSource source = IcTreeResourceFixture.Changed(before, after, path);
        BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refusal =
            Assert.IsType<BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused>(source.Catalog);
        Assert.Equal(IcFileErrorCode.DanglingReference, refusal.Refusal.IcError?.Code);
    }

    /// <summary>A staged artifact must resolve in the member's selected postbuild profile.</summary>
    [Fact]
    public void MissingArtifactRejectsProjection()
    {
        IcBuiltInFirmwareSource source = IcTreeResourceFixture.Changed(
            "artifact: \"postbuild-diffdlm\"", "artifact: \"missing-artifact\"");
        IcFileResult<BuiltInTpFlashMapCatalog.Catalog>.Failure failure =
            Assert.IsType<IcFileResult<BuiltInTpFlashMapCatalog.Catalog>.Failure>(BuiltInTpFlashMapCatalog.Project(source));
        Assert.Equal(IcFileErrorCode.DanglingReference, failure.Error.Code);
    }
}
