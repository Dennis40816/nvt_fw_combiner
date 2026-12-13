// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks profile-selected LDC version bytes without changing firmware output.</summary>
public sealed partial class Nt51951LdcVersionTests(IcRuleComparisonProducts products)
{
    /// <summary>The TP count selects exactly one BKL MCU byte in both Standard capacities.</summary>
    [Theory]
    [InlineData(0x80000, 1, 0x4320A, 0x80)]
    [InlineData(0x80000, 2, 0x4420A, 0x9F)]
    [InlineData(0x100000, 1, 0x4320A, 0x80)]
    [InlineData(0x100000, 2, 0x4420A, 0x9F)]
    public void StandardLdcVersionUsesCurrentTpCount(int capacity, byte count, int address, byte version)
    {
        byte[] tp = new byte[0x37000];
        NvtEndFlagTestData.WriteBackup(tp, 0x36FFC);
        tp[0x36017] = count;
        byte[] ldc = new byte[0x100000];
        ldc[0x4320A] = 0x80;
        ldc[0x4420A] = 0x9F;
        byte[] original = [.. ldc];
        FirmwareArtifactPayload[] captures =
        [
            new("dp-input", new byte[capacity]), new("tp-input", tp), new("ldc-input", ldc),
        ];
        ResolvedMetadataPlan plan = CreatePlan(capacity, captures);

        MetadataInspectionSnapshot inspection = FirmwareMetadataInspector.Inspect(plan, captures);

        Assert.Equal(version, LdcVersionMetadataProjector.Read(inspection));
        MetadataInspectionResult result = Assert.Single(inspection.Results,
            static result => result.PlanEntry.Definition.StructureDefinition.StructureId == "ldc-version");
        Assert.Equal(new ByteRange(address, 1), result.Resolution!.Resolved!.LocatorOutcome.ResolvedRange.Range);
        Assert.Equal(original, ldc);
    }

    /// <summary>An absent LDC input never borrows a version byte from DP.</summary>
    [Fact]
    public void MissingLdcHasNoVersion()
    {
        byte[] dp = new byte[0x80000];
        dp[0x4320A] = 0x80;
        byte[] tp = new byte[0x37000];
        NvtEndFlagTestData.WriteBackup(tp, 0x36FFC);
        tp[0x36017] = 1;
        FirmwareArtifactPayload[] captures = [new("dp-input", dp), new("tp-input", tp)];
        ResolvedMetadataPlan plan = CreatePlan(0x80000, captures);

        Assert.Null(LdcVersionMetadataProjector.Read(FirmwareMetadataInspector.Inspect(plan, captures)));
    }

    /// <summary>The AB profile reads the primary LDC version using TP-A's declared backup count.</summary>
    [Theory]
    [InlineData(1, 0x4320A, 0x80)]
    [InlineData(2, 0x4420A, 0x9F)]
    public void AbLdcVersionUsesDeclaredTpBackup(byte count, int address, byte version)
    {
        ResolvedMetadataPlan plan = CreateAbPlan();
        byte[] tp = new byte[0x37000];
        NvtEndFlagTestData.WriteBackup(tp, 0x36FFC);
        tp[0x36017] = count;
        byte[] ldc = new byte[0x100000];
        ldc[0x4320A] = 0x80;
        ldc[0x4420A] = 0x9F;

        MetadataInspectionSnapshot inspection = FirmwareMetadataInspector.Inspect(plan,
            [new FirmwareArtifactPayload("tp-a-input", tp), new FirmwareArtifactPayload("ldc-input", ldc)]);

        Assert.Equal(version, LdcVersionMetadataProjector.Read(inspection));
        Assert.Equal(new ByteRange(address, 1), Assert.Single(inspection.Results).Resolution!.Resolved!.LocatorOutcome.ResolvedRange.Range);
    }

    private ResolvedMetadataPlan CreateAbPlan()
    {
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k");
        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);
        CanonicalCompiledRoute route = compiler.CompileMapBoundPublication(identity, 0x100000, [],
            ["dp-ab-input", "tp-a-input", "tp-b-input"], identity.MapVariant, null, declarationOnly: true).Require();
        IcPhysicalMapCompilationContext context = Assert.IsType<IcPhysicalMapCompilationContext>(route.Composition.V2Details.Provenance.Context);
        FirmwareImageMap map = Assert.IsType<FirmwareImageMap>(context.MetadataMap);
        FirmwareMapFactBinding<FirmwareMetadataSet> binding = Assert.Single(map.MetadataSetBindings,
            static binding => binding.Value.Structures.Any(static structure => structure.StructureId == "ldc-version"));
        FirmwareMetadataStructure structure = Assert.Single(binding.Value.Structures);
        MetadataPlanSourceIdentity source = Assert.IsType<MetadataPlanSourceIdentity>(route.MetadataPlan.SourceIdentity);
        MetadataPlanEntry entry = MetadataPlanEntry.ForIcContext("ldc-version-display", "ldc-input", "ldc-input",
            context, map, binding, structure,
            [new FirmwareMetadataReferenceTarget(FirmwareMetadataReferenceTargetKind.Field, "ldc-version")],
            [MetadataReferencePurpose.Version, MetadataReferencePurpose.Display, MetadataReferencePurpose.OutputNaming], [], source);
        return new MetadataPlanDefinition([entry], source).Resolve(new ResolutionToken("ab-ldc-version-test"));
    }

    private ResolvedMetadataPlan CreatePlan(int capacity, FirmwareArtifactPayload[] captures)
    {
        return CompileRoute(capacity, captures).MetadataPlan.Resolve(new ResolutionToken("ldc-version-test"));
    }

    private CanonicalCompiledRoute CompileRoute(int capacity, FirmwareArtifactPayload[] captures)
    {
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.StandardMerge, "selector-free",
            capacity == 0x80000 ? "nt51951-standard-merge-512k" : "nt51951-standard-merge-1024k");
        IcBuiltInFirmwareRouteCompilation compiler = new(products.DynamicSource);
        return compiler.CompileMapBoundPublication(identity, capacity, captures,
            [.. captures.Select(static capture => capture.ArtifactId)], null, null).Require();
    }
}
