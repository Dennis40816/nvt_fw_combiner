// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.Capabilities;

public sealed partial class CanonicalCapabilityCatalogTests
{
    /// <summary>Family-only AB authoring refuses retained IC authority before querying V2 declarations.</summary>
    [Fact]
    public void AbAuthoringRefusesRetainedIcContextWithTypedFamilyReason()
    {
        (CanonicalCapabilityCatalog catalog, _) = AbDeclarationCatalog();
        DeclarationOnlyAdapter adapter = new(AbDeclaration("none"));
        AbMergeAuthoringExperience owner = new(new CanonicalCapabilityCompilerAdapter(catalog, adapter), catalog, adapter);
        (CompiledComposition composition, FirmwareImageMap map) = IcCompilationContractTestFixture.Static(ExperienceIds.AbMerge);
        MetadataPlanDefinition metadata = IcCompilationContractTestFixture.Metadata(composition, map);
        ResolvedCapabilityRoute route = IcCompilationContractTestFixture.Route(composition);
        ResolvedCapability exact = route.BindCompilation(composition, metadata);
        ActiveSessionSnapshot retained = new(ExperienceIds.AbMerge, exact.ResolutionToken, new AuthoringRevision(0),
            exact.Identity.RouteId, exact.CapabilityFingerprint, false, exact.Identity.IcId, exact.Identity.IcCountVariant,
            exact.Identity.MapVariant, [exact.Identity.IcId], [exact.Identity.IcCountVariant], [], null, null, [],
            exact.CompiledComposition.CompilationFingerprint, exact);

        CompilationContextRefusalException refusal = Assert.Throws<CompilationContextRefusalException>(() =>
            owner.GetAuthoringSnapshot(exact.Identity.IcId, null, [],
                new Dictionary<string, FileStamp>(StringComparer.Ordinal), new AuthoringRevision(1), retained));

        Assert.Equal("compilation.context.family-required", refusal.Code);
        Assert.Equal(0, adapter.Calls);
    }
}
