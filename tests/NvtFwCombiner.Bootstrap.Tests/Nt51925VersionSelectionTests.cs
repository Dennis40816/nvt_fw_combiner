// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Capabilities;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Synthetic TP FWConfig selection through the actual NT51925 candidate bundle.</summary>
public sealed class Nt51925VersionSelectionTests
{
    /// <summary>The canonical TP reader and CtrlRAM Backup reader agree on the same FWConfig bytes.</summary>
    [Theory]
    [InlineData(1, 4, 1, "nt51925-standard-merge-256k")]
    [InlineData(2, 0, 0, "nt51925-standard-merge-fw2-256k")]
    [InlineData(2, 7, 9, "nt51925-standard-merge-fw2-256k")]
    public void TpAndBackupReadersAgreeAndSelectDeclaredMap(byte major, byte minor, byte patch, string expectedMap)
    {
        byte[] tp = CreateTp(major, minor, patch);
        FirmwareFamilyResolutionDefinition family = BootstrapTestHost.ReadMetadataFamily("nt51925-standard-merge");
        var inputs = new FirmwareMapResolutionInputs("NT51925", ExperienceIds.StandardMerge, 0x40000, null,
            [new FirmwareArtifactPayload("tp-input", tp)]);
        FirmwareMetadataStructureResolution read = family.ResolveMetadataStructure(
            "nt51925-standard-merge-256k", CommonFirmwareVersionMetadata.StructureId, inputs);
        Assert.True(CommonFirmwareVersionMetadata.TryRead(read.Resolved!.DecodedStructure, out CommonFirmwareVersion version));
        CanonicalCapabilityCatalog catalog = ProductionCatalog(authorable: true);
        Assert.True(BuiltInFirmwareInspection.TryReadFirmwareConfigBackupMetadata(
            CompositionHostServices.CreateBuiltInFirmwareSource(),
            new CanonicalCapabilityExperience(catalog, catalog), "NT51925", tp, out FirmwareConfigMetadata backup));
        Assert.Equal(backup.CommonFwVersion, version.ToString());
        Assert.Equal(expectedMap, CompileStandard(tp).V2Details.Provenance.PhysicalContext.MapId);
    }

    /// <summary>Version-only selection retains the typed value without the TP SHA.</summary>
    [Fact]
    public void UnrelatedTpChangesDoNotChangeResolvedMapFingerprint()
    {
        byte[] tp = CreateTp(2, 0, 0);
        CompiledComposition first = CompileStandard(tp);
        tp[0x1000] = 0x77;
        CompiledComposition changed = CompileStandard(tp);
        Assert.Empty(first.V2Details.Provenance.ResolvedMap.ArtifactIdentities);
        Assert.Equal(first.V2Details.Provenance.ResolvedMap.ResolutionFingerprint,
            changed.V2Details.Provenance.ResolvedMap.ResolutionFingerprint);
    }

    /// <summary>Swapping an equal-length TP reselects the exact capability before retained input inspection.</summary>
    [Fact]
    public void RetainedAuthoringCapabilityReselectsAfterTpSwap()
    {
        (StandardMergeAuthoringExperience authoring, CanonicalCapabilityCompilerAdapter compiler) = AuthorableTestRoute();
        Assert.True(compiler.TryCompileStandardMerge("NT51925", CreateTp(1, 4, 1), ["tp-input", "dp-input"],
            out _, out ResolvedCapability? retained, out IReadOnlyList<CompositionIssue> issues));
        Assert.Empty(issues);
        Assert.NotNull(Assert.IsType<ResolvedCapability>(retained).CompiledComposition.V2Details.Provenance.IcIdentity);
        FirmwareInspectionSnapshotInput[] inputs = [
            new("tp", "synthetic-tp.bin", StandardMergeAddressSpaceId: "tp-input", AuthoringRevision: 1, ExactCapability: retained),
            new("dp", "synthetic-dp.bin", StandardMergeAddressSpaceId: "dp-input", AuthoringRevision: 1, ExactCapability: retained)];
        FirmwareInspectionStatusBatch result = authoring.InspectInputSlots("NT51925", inputs,
            path => path == "synthetic-tp.bin" ? CreateTp(2, 0, 0) : new byte[0x40000]);

        Assert.Empty(result.Issues);
        ResolvedCapability exact = Assert.Single(result.Catalog!.Routes).ExactCapability!;
        Assert.NotNull(exact.CompiledComposition.V2Details.Provenance.IcIdentity);
        Assert.Equal("nt51925-standard-merge-fw2-256k", exact.CompiledComposition.V2Details.Provenance.PhysicalContext.MapId);
        Assert.NotSame(retained, exact);
    }

    /// <summary>A swapped unreadable TP cannot retain the previous exact map.</summary>
    [Fact]
    public void RetainedAuthoringCapabilityRejectsUnreadableReplacement()
    {
        (StandardMergeAuthoringExperience authoring, CanonicalCapabilityCompilerAdapter compiler) = AuthorableTestRoute();
        Assert.True(compiler.TryCompileStandardMerge("NT51925", CreateTp(1, 4, 1), ["tp-input", "dp-input"],
            out _, out ResolvedCapability? retained, out _));
        Assert.NotNull(Assert.IsType<ResolvedCapability>(retained).CompiledComposition.V2Details.Provenance.IcIdentity);
        FirmwareInspectionStatusBatch result = authoring.InspectInputSlots("NT51925",
            [new("tp", "synthetic-tp.bin", StandardMergeAddressSpaceId: "tp-input", AuthoringRevision: 1, ExactCapability: retained),
             new("dp", "synthetic-dp.bin", StandardMergeAddressSpaceId: "dp-input", AuthoringRevision: 1, ExactCapability: retained)],
            path => path == "synthetic-tp.bin" ? new byte[0x30000] : new byte[0x40000]);

        Assert.Contains(result.Issues, static issue => issue.Code == "profile.v2.compile.common-fw-version-required");
        Assert.Null(Assert.Single(result.Catalog!.Routes).ExactCapability);
    }

    /// <summary>The profile compiler preserves version failures as typed issues without a fallback map.</summary>
    [Theory]
    [InlineData(false, "profile.v2.compile.common-fw-version-required")]
    [InlineData(true, "profile.v2.compile.common-fw-version-below-minimum")]
    public void CompilerRejectsUnreadableAndBelowMinimumVersion(bool readable, string expectedCode)
    {
        byte[] tp = readable ? CreateTp(0, 9, 9) : new byte[0x30000];
        _ = AuthorableTestRoute().Compiler.TryCompileStandardMerge("NT51925", tp, ["tp-input", "dp-input"],
            out CompiledComposition? composition, out _, out IReadOnlyList<CompositionIssue> issues);

        Assert.Null(composition);
        Assert.Equal(expectedCode, Assert.Single(issues).Code);
    }

    internal static byte[] CreateTp(byte major, byte minor, byte patch)
    {
        byte[] tp = new byte[0x30000];
        tp[0x2F000 + FirmwareConfigLayout.CommonFwMajorVersionOffset] = major;
        tp[0x2F000 + FirmwareConfigLayout.CommonFwMinorVersionOffset] = minor;
        tp[0x2F000 + FirmwareConfigLayout.CommonFwAdditionalVersionOffset] = patch;
        new byte[] { 0, 0x4E, 0x56, 0x54 }.CopyTo(tp, 0x2FFFC);
        return tp;
    }

    internal static CompiledComposition CompileStandard(byte[] tp)
    {
        _ = AuthorableTestRoute().Compiler.TryCompileStandardMerge("NT51925", tp, ["tp-input", "dp-input"],
            out CompiledComposition? composition, out _, out IReadOnlyList<CompositionIssue> issues);
        Assert.Empty(issues);
        return Assert.IsType<CompiledComposition>(composition);
    }

    private static CanonicalCapabilityCatalog ProductionCatalog(bool authorable = false)
    {
        CanonicalCapabilityPolicySnapshot original = BuiltInCanonicalCapabilityPolicy.Load();
        CanonicalCapabilityPolicySnapshot policy = !authorable ? original : original with
        {
            Routes = [.. original.Routes.Select(route =>
            route.Identity.IcId == "NT51925" && route.Identity.WorkflowId == ExperienceIds.StandardMerge
                ? route with { Authoring = new(route.Authoring.DecisionId, route.Identity.RouteId, route.CapabilityFingerprint,
                    CapabilityAuthoringAvailability.Available, "synthetic-test-only") } : route)]
        };
        var catalog = new CanonicalCapabilityCatalog(CompositionHostServices.CreateCanonicalCapabilityCatalogSource(() => policy));
        Assert.True(catalog.Reload(TestContext.Current.CancellationToken).Succeeded);
        return catalog;
    }

    private static (StandardMergeAuthoringExperience Authoring, CanonicalCapabilityCompilerAdapter Compiler) AuthorableTestRoute()
    {
        CanonicalCapabilityCatalog catalog = ProductionCatalog(authorable: true);
        CanonicalCapabilityCompilerAdapter compiler = new(catalog,
            CompositionHostServices.CreateBuiltInFirmwareSource().CreateDynamicCompiler().Require());
        return (new StandardMergeAuthoringExperience(compiler, catalog, new CanonicalCapabilityExperience(catalog, catalog)), compiler);
    }
}
