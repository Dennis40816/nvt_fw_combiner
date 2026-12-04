// Copyright (c) 2026. All rights reserved.

using System.Buffers.Binary;
using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.ProfileContract.Tests.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Separates proven bank byte provenance from metadata that V2 does not request on a reference base.</summary>
public sealed class IcReferenceBaseV2EvidenceTests(ITestOutputHelper output, IcRuleComparisonProducts products)
    : IClassFixture<IcRuleComparisonProducts>
{
    /// <summary>Every differing B structure has its own exact range assertion using the trusted V2 bank base.</summary>
    [Theory]
    [MemberData(nameof(IcMetadataProjectionComparisonTests.ReferenceBaseLayoutCases), MemberType = typeof(IcMetadataProjectionComparisonTests))]
    public void EveryDeclaredBRangeEqualsItsV2InputRangePlusTheV2BankBase(string file, string layoutId, string mapId)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(layoutId);
        ArgumentNullException.ThrowIfNull(mapId);
        (BankReplaceRouteBinding route, V2RuntimeReferenceBankReplacePlan prepared, _) = Prepare(file, layoutId);
        FirmwareImageMap map = prepared.AbLayout.V2Details.Provenance.ResolvedMap.ImageMap;
        FirmwareFamilyResolutionDefinition family = route.Layout.GetFirmwareFamily();
        FirmwareRegionInstance bank = Assert.Single(map.RegionSets.SelectMany(static set => set.RegionInstances),
            static instance => instance.InstanceId is "b-bank" or "b-tp-placement");
        FirmwareRegion region = Assert.Single(map.Regions, static region => region.RegionId == "b-bank");
        IcLayout raw = products.Catalog.Ics[file].Layouts[layoutId];
        IcMetadataProjection projected = IcMetadataProjector.Project(
            IcMetadataComparisonFixture.ReferenceBaseSelections(products.Catalog, file, layoutId)[0].Selection.Layout);
        FirmwareMetadataStructure[] declarations = [.. family.GetStructuresForMap(mapId)
            .Where(static structure => structure.ArtifactBindingId == CompositionAddressSpaceIds.TpBInput)];

        Assert.Equal(mapId, route.Definition.Layout.MapId);
        Assert.Equal(region.Range.Start, bank.BaseOffset);
        Assert.NotEmpty(declarations);
        Assert.All(declarations, declared => AssertRelocatedRange(declared,
            Assert.Single(Assert.IsType<IcFileResult<IcMetadataProjection>.Success>(IcMetadataProjector.ProjectField(raw,
                Assert.Single(raw.Fields, candidate => candidate.Id == declared.StructureId))).Value.Structures), bank.BaseOffset));
        Assert.Empty(projected.Errors);
        FirmwareMetadataStructure[] expected = [.. family.GetStructuresForMap(mapId)];
        Assert.Equal(expected.Select(static structure => structure.StructureId).Order(StringComparer.Ordinal),
            projected.Structures.Select(static structure => structure.StructureId).Order(StringComparer.Ordinal));
        Assert.All(expected, declared => Assert.Empty(IcMetadataStructuralComparer.Differences(declared,
            Assert.Single(projected.Structures, candidate => candidate.StructureId == declared.StructureId))));
        Assert.All(projected.Bindings, binding => Assert.Equal(
            Assert.Single(projected.Structures, structure => structure.StructureId == binding.StructureId).ArtifactBindingId, binding.Input));
        output.WriteLine($"{file}/{layoutId} | V2 map={mapId} | B base={bank.BaseOffset}; raw physical ranges and complete projection proven.");
    }

    /// <summary>Distinct A/B SVN bytes survive a real V2 bank request, but neither bank requests an SVN read.</summary>
    [Theory]
    [MemberData(nameof(IcMetadataProjectionComparisonTests.ReferenceBaseLayoutCases), MemberType = typeof(IcMetadataProjectionComparisonTests))]
    public void V2ReferenceRequestCapturesDistinctBankBytesWithoutConsumingOuterSvn(string file, string layoutId, string mapId)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(layoutId);
        ArgumentNullException.ThrowIfNull(mapId);
        (BankReplaceRouteBinding route, V2RuntimeReferenceBankReplacePlan seed, IcBankReplaceCompileRequest request) = Prepare(file, layoutId);
        FirmwareImageMap map = seed.AbLayout.V2Details.Provenance.ResolvedMap.ImageMap;
        FirmwareFamilyResolutionDefinition family = route.Layout.GetFirmwareFamily();
        FirmwareMetadataStructure svn = Assert.Single(family.GetStructuresForMap(mapId), static structure => structure.StructureId == "tp-b-svn");
        FirmwareAbsoluteRangeLocator locator = Assert.IsType<FirmwareAbsoluteRangeLocator>(svn.Locator);
        long bankBase = Assert.Single(map.Regions, static region => region.RegionId == "b-bank").Range.Start;
        int localOffset = checked((int)locator.Range.Range.Start);
        byte[] bytes = request.Reference.Bytes.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(localOffset), 0x01020304);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(checked((int)bankBase + localOffset)), 0x11121314);
        FirmwareArtifactPayload reference = new(CompositionAddressSpaceIds.ReferenceBase, bytes);
        V2RuntimeReferenceReplaceCompileRequest replace = IcRuleRouteComparisonTests.BankSelectionSourceRequests(seed, request)[0].Replace;
        TrustedProfileBundleCatalog catalog = BuiltInV2BundleRegistry.GetSelectedBundleEvidence(route.Local.Route.BundleId).Catalog;
        CompiledComposition layout = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(route.Identity, reference).Require().Layout;

        V2RuntimeReferenceBankReplacePlan actual = V2CompositionPlanCompiler.PrepareAbRuntimeReferenceReplace(
            layout, reference, seed.Definition, request.Topology.ChipCount, catalog,
            [new V2RuntimeReferenceBankReplaceRequest("a-bank", replace), new V2RuntimeReferenceBankReplaceRequest("b-bank", replace)]);

        Assert.Equal(2, actual.Banks.Count);
        Assert.All(actual.Banks, bank => AssertCapturedSvn(bank, reference, localOffset, bankBase));
        Assert.Empty(IcMetadataComparisonFixture.ReferenceBaseLocal(route.Identity.RouteId).Local.ProfileEntry.Profile.MetadataBindings);
        IcLayout raw = products.Catalog.Ics[file].Layouts[layoutId];
        FirmwareMetadataStructure icSvn = Assert.Single(Assert.IsType<IcFileResult<IcMetadataProjection>.Success>(
            IcMetadataProjector.ProjectField(raw, Assert.Single(raw.Fields, static field => field.Id == "tp-b-svn"))).Value.Structures);
        FirmwareAbsoluteRangeLocator icLocator = Assert.IsType<FirmwareAbsoluteRangeLocator>(icSvn.Locator);
        Assert.Equal(CompositionAddressSpaceIds.ReferenceBase, icSvn.ArtifactBindingId);
        Assert.Equal(0x11121314U, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(checked((int)icLocator.Range.Range.Start))));
        output.WriteLine($"CAPTURED | {file}/{layoutId} | reference-base A[{localOffset},{localOffset + 4})=04 03 02 01; " +
            $"B[{bankBase + localOffset},{bankBase + localOffset + 4})=14 13 12 11 | V2 SVN value=not requested; " +
            "IC declared B bytes=0x11121314. Captured physical bytes remain separate from the canonical TP input metadata view.");
    }

    private (BankReplaceRouteBinding Route, V2RuntimeReferenceBankReplacePlan Prepared, IcBankReplaceCompileRequest Request) Prepare(
        string file, string layoutId)
    {
        (IcPublishedRoute publication, _, IcRuleSelection selection) =
            IcMetadataComparisonFixture.ReferenceBaseSelections(products.Catalog, file, layoutId)[0];
        (BankReplaceRouteBinding route, _) = IcMetadataComparisonFixture.ReferenceBaseLocal(publication.RouteId);
        using IcRuleRouteComparisonTests comparison = new(output, products);
        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> differences) =
            comparison.PrepareCanonicalBankComparison(products.Catalog, route.Identity, selection, 0, false, out string blocker)
                ?? throw new InvalidDataException(blocker);
        Assert.Empty(differences);
        return (route, prepared, request);
    }

    private void AssertRelocatedRange(FirmwareMetadataStructure declared, FirmwareMetadataStructure projected, long bankBase)
    {
        Assert.Equal(CompositionAddressSpaceIds.ReferenceBase, projected.ArtifactBindingId);
        switch (declared.Locator)
        {
            case FirmwareAbsoluteRangeLocator original:
                FirmwareAbsoluteRangeLocator relocated = Assert.IsType<FirmwareAbsoluteRangeLocator>(projected.Locator);
                Assert.Equal(original.Range.AddressSpaceId, relocated.Range.AddressSpaceId);
                Assert.Equal(new ByteRange(checked(original.Range.Range.Start + bankBase), original.Range.Range.Length), relocated.Range.Range);
                output.WriteLine($"RANGE | {declared.StructureId} | {declared.ArtifactBindingId}/{original.Range.AddressSpaceId}:{original.Range.Range} + {bankBase} = " +
                    $"{projected.ArtifactBindingId}/{relocated.Range.AddressSpaceId}:{relocated.Range.Range}");
                break;
            case FirmwareMarkerRelativeLocator marker:
                FirmwareMarkerRelativeLocator relocatedMarker = Assert.IsType<FirmwareMarkerRelativeLocator>(projected.Locator);
                Assert.Equal(marker.SearchRange.AddressSpaceId, relocatedMarker.SearchRange.AddressSpaceId);
                Assert.Equal(new ByteRange(checked(marker.SearchRange.Range.Start + bankBase), marker.SearchRange.Range.Length), relocatedMarker.SearchRange.Range);
                Assert.Equal(marker.ResultOffset, relocatedMarker.ResultOffset);
                Assert.Equal(marker.MarkerBytes.Bytes.ToArray(), relocatedMarker.MarkerBytes.Bytes.ToArray());
                output.WriteLine($"SEARCH | {declared.StructureId} | {declared.ArtifactBindingId}/{marker.SearchRange.AddressSpaceId}:{marker.SearchRange.Range} + {bankBase} = " +
                    $"{projected.ArtifactBindingId}/{relocatedMarker.SearchRange.AddressSpaceId}:{relocatedMarker.SearchRange.Range}; resultOffset={marker.ResultOffset}");
                break;
            default:
                Assert.Fail($"No evidence for {declared.StructureId}/{declared.Locator.GetType().Name}.");
                break;
        }
    }

    private void AssertCapturedSvn(V2RuntimeReferenceBankReplaceBinding bank, FirmwareArtifactPayload reference, int localOffset, long bankBase)
    {
        long expectedBase = bank.BankInstanceId == "a-bank" ? 0 : bankBase;
        Assert.Equal(expectedBase, bank.OutputRange.Start);
        Assert.Equal(reference.Bytes.Slice(checked((int)expectedBase), checked((int)bank.OutputRange.Length)).ToArray(), bank.Reference.Bytes.ToArray());
        Assert.Equal(bank.BankInstanceId == "a-bank" ? 0x01020304U : 0x11121314U,
            BinaryPrimitives.ReadUInt32LittleEndian(bank.Reference.Bytes[localOffset..]));
        IReadOnlyList<FirmwareResolvedMetadataStructure> resolved = bank.LocalComposition.V2Details.Provenance.ResolvedMap.ResolvedMetadataStructures;
        Assert.DoesNotContain(resolved, static structure => structure.StructureDefinition.Definition.DefinitionId == "tp-svn");
        output.WriteLine($"READS | {bank.BankInstanceId} | captured reference-base[{expectedBase},{bank.OutputRange.EndExclusive}) | " +
            string.Join("; ", resolved.Select(static structure => $"{structure.StructureDefinition.StructureId}/{structure.StructureDefinition.ArtifactBindingId}:{structure.LocatorOutcome.ResolvedRange}")));
    }
}
