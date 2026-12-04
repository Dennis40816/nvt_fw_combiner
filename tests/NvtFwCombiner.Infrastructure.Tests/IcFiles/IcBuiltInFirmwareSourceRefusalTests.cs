// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Exercises source refusal propagation through the real embedded capture and loader boundaries.</summary>
public sealed class IcBuiltInFirmwareSourceRefusalTests
{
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
            BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>.Refused>(source.ReadCtrlRamBaseNvtEndFlag("NT51926")).Refusal;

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
