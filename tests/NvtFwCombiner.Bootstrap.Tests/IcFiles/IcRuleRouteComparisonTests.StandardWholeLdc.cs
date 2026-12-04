// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the existing host projections for synthetic Standard whole-file LDC inputs.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Reuses the complete existing comparison to check every published no-LDC executable fingerprint.</summary>
    [Fact]
    public void StandardWholeLdcRetainsEveryPublishedExecutableFingerprint()
    {
        new IcPublishedPlanFingerprintTests(output, products).EveryDeclaredPlanFingerprintEqualsCurrentV2Product();
    }

    /// <summary>All three Standard public routes still refuse a requested LDC selection.</summary>
    [Theory]
    [InlineData(256)]
    [InlineData(512)]
    [InlineData(1024)]
    public void StandardWholeLdcPublicationStaysClosed(int kib)
    {
        string map = $"nt51951-standard-merge-{kib}k";
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.StandardMerge, "selector-free", map);
        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);

        BuiltInFirmwareSourceResult<CanonicalCompiledRoute> result = compiler.CompileMapBoundPublication(identity, kib * 1024,
            [], ["dp-input", "tp-input", "ldc-input"], map, null, declarationOnly: true);

        _ = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(result);
    }

    /// <summary>Static template admission and runtime projection retain the actual selected artifact length.</summary>
    [Theory]
    [InlineData(256, 17)]
    [InlineData(512, 0x60000)]
    [InlineData(1024, 0x100000)]
    public void StandardWholeLdcLengthReachesRuntimeContext(int kib, int length)
    {
        string map = $"nt51951-standard-merge-{kib}k";
        IcPublishedRoute route = products.Catalog.PublishedRoutes.First(row => row.Publication.Axes.MapVariant == map);
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            products.Catalog, "NT51951", declaration.BindingId, declaration.Facts.SetItem("ldc-input", IcFactValue.String("selected")))).Value;
        IcRuleCompileRequest template = IcBuiltInFirmwarePublication.StaticCompileRequest(selection);
        Assert.Equal(1, Assert.Single(template.Inputs, static input => input.SlotId == "ldc-input").Length);
        FirmwareArtifactPayload dp = new("dp-input", new byte[kib * 1024]);
        FirmwareArtifactPayload tp = new("tp-input", new byte[0x37000]);
        FirmwareArtifactPayload ldc = new("ldc-input", new byte[length]);
        IcRuleCompileRequest request = template with
        {
            Inputs = [.. template.Inputs.Select(input => input.SlotId == "ldc-input" ? input with { Length = ldc.LengthBytes } : input)],
        };
        IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(products.Catalog, selection, request)).Value;
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.StandardMerge, "selector-free", map);
        IcCompilationIdentity source = products.DynamicSource.Publication.ProjectDynamicPublicationIdentity(identity, selection).Require();
        IcPublishedProfile synthetic = route.Profiles[0] with { Promotion = new IcPublishedPromotion("executable-candidate", []) };

        CompiledComposition composition = Assert.IsType<IcFileResult<CompiledComposition>.Success>(
            IcContractProjector.ProjectDynamicComposition(products.Catalog, selection, compiled, source,
                synthetic, map, request.Inputs, capturedArtifacts: [dp.Identity, tp.Identity, ldc.Identity])).Value;

        IcPhysicalMapCompilationContext context = Assert.IsType<IcPhysicalMapCompilationContext>(composition.V2Details.Provenance.Context);
        Assert.Equal<FirmwareArtifactIdentity>([dp.Identity, ldc.Identity, tp.Identity], context.CapturedArtifacts);
        Assert.Equal(CompiledProfilePromotionStage.ExecutableCandidate, composition.V2Details.Provenance.Promotion.Stage);
        Assert.Equal(length, Assert.Single(composition.Plan.AddressSpaces, static space => space.AddressSpaceId == "ldc-input").Length);
        Assert.Equal(length, Assert.IsType<CompiledSourceViewCoverageInputLengthRequirement>(Assert.Single(
            composition.V2Details.InputContract.Slots, static slot => slot.SlotId == "ldc-input").LengthRequirement).RequiredEndExclusive);
    }
}
