// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises the fixed-layout IC declarations admitted by ADR 0076 decision 5.</summary>
public sealed partial class FixedLayoutEndFlagMigrationTests(IcRuleComparisonProducts products, ITestOutputHelper output)
{
    /// <summary>Lists both runtime versions and the shared metadata provider, with their declared map counts.</summary>
    public static TheoryData<string, string, long, int> Families()
    {
        TheoryData<string, string, long, int> rows = [];
        rows.Add("nt51917-nt51927-nt51928-canonical-container", "1.4.1", 0x34FFC, 2);
        rows.Add("nt51917-nt51927-nt51928-canonical-container", "1.5.2", 0x34FFC, 3);
        rows.Add("nt51927", "1.4.2", 0x34FFC, 2);
        rows.Add("nt51923-nt51926", "1.2.1", 0x3BFFC, 2);
        rows.Add("nt51923-nt51926", "1.3.2", 0x3BFFC, 2);
        rows.Add("nt51923-ctrlram-replace", "0.4.1", 0x3BFFC, 4);
        rows.Add("nt51926-ctrlram-replace", "0.7.1", 0x3BFFC, 5);
        rows.Add("nt51927-ctrlram-replace", "0.6.1", 0x34FFC, 6);
        rows.Add("nt51928-ctrlram-replace", "0.4.1", 0x34FFC, 6);
        return rows;
    }

    /// <summary>Every selected canonical locator declares the same exact four bytes without compatibility.</summary>
    [Theory]
    [MemberData(nameof(Families))]
    public void EveryFixedLayoutMapDeclaresItsEndFlag(string familyId, string version, long start, int maps)
    {
        ArgumentNullException.ThrowIfNull(familyId);
        ArgumentNullException.ThrowIfNull(version);
        FirmwareFamilyResolutionDefinition family = Family(familyId, version);

        Assert.Equal(maps, family.ImageMaps.Count);
        Assert.All(family.ImageMaps, map =>
        {
            FirmwareNvtEndFlagResolution resolution = family.ResolveNvtEndFlag(map.MapId);
            Assert.True(resolution.Succeeded);
            Assert.False(resolution.UsesLegacyCompatibilityRead);
            Assert.Equal(new FirmwareAddressedRange("flash", new ByteRange(start, 4)),
                Assert.IsType<FirmwareNvtEndFlag>(resolution.EndFlag).Position);
        });
    }

    /// <summary>Additional complete markers inside and outside the old template do not alter the canonical Backup.</summary>
    [Theory]
    [MemberData(nameof(Families))]
    public void MarkersAwayFromTheDeclaredPositionDoNotChangeTheBackup(string familyId, string version, long start, int maps)
    {
        ArgumentNullException.ThrowIfNull(familyId);
        ArgumentNullException.ThrowIfNull(version);
        _ = maps;
        FirmwareNvtEndFlagResolution resolution = Resolution(familyId, version);
        byte[] image = new byte[0x80000];
        FirmwareNvtEndFlag.MarkerBytes.CopyTo(image.AsSpan(checked((int)start)));
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image, resolution, out FirmwareConfigMetadata original, out _));
        FirmwareNvtEndFlag.MarkerBytes.CopyTo(image.AsSpan(0x1FFC));
        FirmwareNvtEndFlag.MarkerBytes.CopyTo(image.AsSpan(0x70000));

        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image, resolution, out FirmwareConfigMetadata actual, out int count));
        Assert.Equal(1, count);
        Assert.Equal(original, actual);
        Assert.False(FirmwareConfigMetadataReader.TryReadBackup(image, out _, out int legacyCount));
        Assert.Equal(3, legacyCount);
    }

    /// <summary>A misplaced complete Backup cannot rescue a missing declared end flag.</summary>
    [Theory]
    [MemberData(nameof(Families))]
    public void MissingDeclaredMarkerIsRejectedEvenWithOneElsewhere(string familyId, string version, long start, int maps)
    {
        ArgumentNullException.ThrowIfNull(familyId);
        ArgumentNullException.ThrowIfNull(version);
        _ = start;
        _ = maps;
        FirmwareNvtEndFlagResolution resolution = Resolution(familyId, version);
        byte[] image = new byte[0x80000];
        FirmwareNvtEndFlag.MarkerBytes.CopyTo(image.AsSpan(0x1FFC));

        Assert.False(FirmwareConfigMetadataReader.TryReadBackup(image, resolution, out _, out int count));
        Assert.Equal(0, count);
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image, out FirmwareConfigMetadata legacy, out int legacyCount));
        Assert.Equal(1, legacyCount);
        Assert.Equal(0x1000, legacy.StructureStart);
    }

    /// <summary>The preparation projection keeps the same declaration as the active metadata envelope.</summary>
    [Theory]
    [InlineData("ic/nt51917.yaml", 0x34FFC)]
    [InlineData("ic/nt51923.yaml", 0x3BFFC)]
    [InlineData("ic/nt51926.yaml", 0x3BFFC)]
    [InlineData("ic/nt51927.yaml", 0x34FFC)]
    [InlineData("ic/nt51928.yaml", 0x34FFC)]
    public void NativeMarkerLocatorsUseTheSameFixedPosition(string file, long start)
    {
        ArgumentNullException.ThrowIfNull(file);
        FirmwareMarkerRelativeLocator[] locators = [.. products.Catalog.Ics[file].Layouts.Values
            .SelectMany(static layout => IcMetadataProjector.Project(layout).Structures)
            .Select(static structure => structure.Locator).OfType<FirmwareMarkerRelativeLocator>()
            .Where(static locator => locator.MarkerBytes.Hex == "004e5654")];

        Assert.NotEmpty(locators);
        Assert.All(locators, locator => Assert.Equal(new FirmwareAddressedRange("flash", new ByteRange(start, 4)), locator.SearchRange));
    }

    /// <summary>General Replace selects the existing declaration without resolving unrequested metadata.</summary>
    [Fact]
    public void GeneralReplaceSelectsTheExistingEndFlagWithoutReadingReferenceBytes()
    {
        IcPublishedRoute route = Assert.Single(products.Catalog.PublishedRoutes,
            static route => route.Publication.Axes.IcId == "NT51926" &&
                route.Publication.Axes.WorkflowId == ExperienceIds.GeneralReplace);
        CapabilityRouteIdentity identity = Assert.Single(products.Policy.Routes,
            row => row.Identity.RouteId == route.RouteId).Identity;
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0];
        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);
        IcRuleSelection selection = compiler.SelectDynamicDeclaration(identity, declaration, declaration.Facts, out _).Require();

        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap map = compiler.ReadDynamicPhysicalFacts(
            identity, selection, [], null, declarationOnly: true).Require();

        Assert.Equal(new FirmwareAddressedRange("flash", new ByteRange(0x3BFFC, 4)),
            Assert.IsType<FirmwareNvtEndFlag>(map.NvtEndFlagResolution.EndFlag).Position);
        Assert.Empty(map.ResolvedMetadataStructures);
    }

    /// <summary>Retained V2 keeps its successful compatibility read while IC uses its explicit declaration.</summary>
    [Theory]
    [InlineData("NT51917")]
    [InlineData("NT51923")]
    [InlineData("NT51926")]
    [InlineData("NT51927")]
    [InlineData("NT51928")]
    public void RetainedV2WithoutADeclarationKeepsCompatibilityWhileIcIsDeclared(string ic)
    {
        ArgumentNullException.ThrowIfNull(ic);
        FirmwareNvtEndFlagResolution retained = new V2BuiltInFirmwareSource().ReadCtrlRamBaseNvtEndFlag(ic).Require();
        FirmwareNvtEndFlagResolution current = products.DynamicSource.ReadCtrlRamBaseNvtEndFlag(ic).Require();

        Assert.True(retained.UsesLegacyCompatibilityRead);
        Assert.True(current.Succeeded);
        Assert.False(current.UsesLegacyCompatibilityRead);
        FirmwareNvtEndFlag flag = Assert.IsType<FirmwareNvtEndFlag>(current.EndFlag);
        byte[] image = new byte[0x80000];
        int position = checked((int)flag.Position.Range.Start);
        FirmwareNvtEndFlag.MarkerBytes.CopyTo(image.AsSpan(position));
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image, out FirmwareConfigMetadata baseline));
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image, retained, out FirmwareConfigMetadata actual, out _));
        Assert.Equal(baseline, actual);

        FirmwareNvtEndFlag.MarkerBytes.CopyTo(image.AsSpan(0x1FFC));
        FirmwareNvtEndFlag.MarkerBytes.CopyTo(image.AsSpan(0x70000));
        Assert.False(FirmwareConfigMetadataReader.TryReadBackup(image, retained, out _, out int count));
        Assert.Equal(3, count);
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(image, current, out _, out _));
    }

    /// <summary>Reports proposed fingerprints through their existing owner without changing any publication pin.</summary>
    [Fact]
    public void ReportCurrentPublicationFingerprintsWithoutChangingPolicy()
    {
        BuiltInFirmwareCatalogBindings bindings = products.DynamicSource.CreateCatalogBindings().Require();
        Assert.All(products.Policy.Routes, row =>
        {
            string current = bindings.IsDynamicRoute(row.Identity)
                ? products.DynamicSource.ReadDynamicRoute(row.Identity).Require().CapabilityFingerprint
                : products.DynamicSource.ReadCompiledRoute(row.Identity).Require().CapabilityFingerprint;
            output.WriteLine(JsonSerializer.Serialize(new
            {
                row.Identity.RouteId,
                PolicyFingerprint = row.CapabilityFingerprint,
                CurrentFingerprint = current,
            }));
        });
    }

    private FirmwareNvtEndFlagResolution Resolution(string familyId, string version)
    {
        FirmwareFamilyResolutionDefinition family = Family(familyId, version);
        return family.ResolveNvtEndFlag(family.ImageMaps[0].MapId);
    }

    private FirmwareFamilyResolutionDefinition Family(string familyId, string version)
    {
        return Assert.Single(products.DynamicSource.ReadMetadataFamilies().Require(),
            item => item.Family.FamilyId == familyId && item.Family.FamilyVersion == version).Family;
    }
}
