// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Exercises source refusal propagation through the real embedded capture and loader boundaries.</summary>
public sealed class IcBuiltInFirmwareSourceRefusalTests
{
    /// <summary>A TP input that rejects longer files needs an exact length for static compilation.</summary>
    [Fact]
    public void StaticMergeWithoutExactTpLengthNamesTheMissingSlotFact()
    {
        IcBuiltInFirmwareSource source = IcTreeResourceFixture.Changed(
            "min-length: \"0x3C000\"\n        too-short: \"reject\"\n        too-long: \"coverage-warning\"",
            "min-length: \"0x3C000\"\n        too-short: \"reject\"\n        too-long: \"reject\"",
            "parts/nt51923.facts.yaml");
        CapabilityRouteIdentity identity = new("NT51923", ExperienceIds.StandardMerge,
            "selector-free", "nt51923-standard-merge-256k");

        BuiltInFirmwareSourceResult<CanonicalCompiledRoute> result = source.ReadCompiledRoute(identity);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(result).Refusal;
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        IcFileError error = Assert.IsType<IcFileError>(refusal.IcError);
        Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
        Assert.Equal("rules/standard-merge.yaml", error.SourcePath);
        Assert.Equal("InputContract.Slots[tp-input].StaticLength", error.Subject);
        CompositionIssue issue = Assert.Single(result.GetIssues());
        Assert.Equal("capability.route.unavailable", issue.Code);
        Assert.Equal("MissingFact: Routes[route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k]." +
            "InputContract.Slots[tp-input].StaticLength", issue.Message);
    }

    /// <summary>Bank publication preserves the physical context error when the IC omits its topology.</summary>
    [Fact]
    public void BankPublicationWithoutTopologyPreservesThePhysicalContextRefusal()
    {
        IcBuiltInFirmwareSource source = IcTreeResourceFixture.Changed(
            "topology:\n  kind: \"numeric\"\n  min-count: 1\n", string.Empty, "ic/nt51929.yaml");
        CapabilityRouteIdentity identity = new("NT51929", ExperienceIds.CtrlRamReplace,
            "1-ic", "nt51929-ab-merge-512k");

        BuiltInFirmwareSourceResult<CanonicalDynamicRoute> result = source.ReadDynamicRoute(identity);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused>(result).Refusal;
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, refusal.Kind);
        IcFileError error = Assert.IsType<IcFileError>(refusal.IcError);
        Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
        Assert.Equal("rules/ab-merge.nt51929.yaml", error.SourcePath);
        Assert.Equal("Context.TopologyRequirement", error.Subject);
        Assert.Equal("a declared numeric topology and explicit ic-count fact are required", error.RelatedSubject);
        CompositionIssue issue = Assert.Single(result.GetIssues());
        Assert.Equal("capability.route.unavailable", issue.Code);
        Assert.Equal("CompilationRejected: Context.TopologyRequirement", issue.Message);
    }

    /// <summary>AB compilation distinguishes an incorrect tool reference from an unknown host command.</summary>
    [Theory]
    [InlineData("rules/ab-merge.nt51950.yaml",
        "run: \"nt51950-ab-combiner-for-nt51950-ab-merge-512k-ab-merge-banks\"",
        "run: \"vendor-footer-for-nt51951-ab-desay-1024k\"",
        "vendor-footer-for-nt51951-ab-desay-1024k", null)]
    [InlineData("tools/legacy-combiner.yaml",
        "invocation: \"nfc-nt51950-ab-merge-combiner-v1\"",
        "invocation: \"nfc-nt51950-ab-merge-combiner-v2\"",
        "manifest.invocation", "nfc-nt51950-ab-merge-combiner-v2")]
    public void AbMapCompilationIdentifiesTheUnresolvedProcessor(
        string path, string before, string after, string subject, string? related)
    {
        IcBuiltInFirmwareSource source = IcTreeResourceFixture.Changed(before, after, path);
        CapabilityRouteIdentity identity = new("NT51950", ExperienceIds.AbMerge, "1-ic", "nt51950-ab-merge-maps");
        IcBuiltInFirmwareRouteCompilation compiler = new(source);

        BuiltInFirmwareSourceResult<CanonicalCompiledRoute> result = compiler.CompileMapBoundPublication(
            identity, 0x80000, [], ["dp-ab-input"], "nt51950-ab-merge-512k", null, declarationOnly: true);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(result).Refusal;
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, refusal.Kind);
        IcFileError error = Assert.IsType<IcFileError>(refusal.IcError);
        Assert.Equal(IcFileErrorCode.DanglingReference, error.Code);
        Assert.Equal(path, error.SourcePath);
        Assert.Equal(subject, error.Subject);
        Assert.Equal(related, error.RelatedSubject);
        CompositionIssue issue = Assert.Single(result.GetIssues());
        Assert.Equal("capability.route.unavailable", issue.Code);
        Assert.Equal("CompilationRejected: " + subject, issue.Message);
    }

    /// <summary>A missing receipt remains the exact typed capture refusal; neither retry nor fallback supplies bindings.</summary>
    [Fact]
    public void MissingReceiptPreservesCaptureRefusal()
    {
        IcTreeResourceFixture resources = new();
        _ = resources.Resources.Remove(BuiltInIcTreeSource.ReceiptName);
        IcBuiltInFirmwareSource source = new(resources.Source());

        BuiltInFirmwareSourceRefusal first = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Refused>(source.CreateCatalogBindings()).Refusal;
        BuiltInFirmwareSourceRefusal second = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Refused>(source.CreateCatalogBindings()).Refusal;
        BuiltInFirmwareSourceRefusal inspection = Assert.IsType<
            BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>.Refused>(source.ReadCtrlRamBaseNvtEndFlag("NT51926", [])).Refusal;

        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.CaptureRejected,
            "EmbeddedIcTree.Capture", CaptureRefusal: new BuiltInIcTreeRefusal(
                BuiltInIcTreeRefusalCode.MissingResource, BuiltInIcTreeSource.ReceiptName)), first);
        Assert.Same(first, second);
        Assert.Same(first, inspection);
        Assert.Equal(1, resources.ReadCount);
    }

    /// <summary>A receipt-consistent but malformed schema is rejected by the existing IC loader.</summary>
    [Fact]
    public void InvalidSchemaPreservesLoaderRefusal()
    {
        IcTreeResourceFixture resources = new();
        resources.ReplaceAndReseal("schema/ic.schema.json", "{");
        BuiltInIcTreeSource tree = resources.Source();
        _ = IcTreeResourceFixture.Success(tree.Capture());
        IcBuiltInFirmwareSource source = new(tree);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Refused>(source.CreateCatalogBindings()).Refusal;

        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.SelectionRejected,
            "EmbeddedIcTree.Catalog", new IcFileError(IcFileErrorCode.InvalidDocument, new SourceMark(1, 1), "schema")), refusal);
    }

    /// <summary>A failed component projection cannot become a usable empty component collection.</summary>
    [Fact]
    public void MissingInputProjectionPreservesTheWholeTypedError()
    {
        IcFileError error = new(IcFileErrorCode.MissingFact, new SourceMark(2, 3, "ic/synthetic.yaml"),
            "InputContract.Slots[source].AcceptedExtensions", "accepted extensions and canonical role are not declared");
        IcContractProjection projection = new(
            new IcFileResult<CompiledInputContract>.Failure(error),
            new IcFileResult<CompiledRegionAccessContract>.Failure(error),
            new IcFileResult<CompiledOutputNamingRequirement>.Failure(error),
            new IcFileResult<FirmwareMapGeometry?>.Failure(error),
            new IcFileResult<CompositionContextFacts>.Failure(error), [error]);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Refused>(
                IcBuiltInFirmwareSource.ProjectComponents(projection)).Refusal;

        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.ProjectionRejected,
            error.Subject!, error), refusal);
    }
}
