// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Shares immutable source captures across the complete component comparisons.</summary>
public sealed partial class BuiltInFirmwareSourceFixture
{
    internal IBuiltInFirmwareSource Ic { get; } = new IcBuiltInFirmwareSource(BuiltInIcTreeSource.Instance);

    internal static BuiltInGeneralMergeContractRequest Request(string icId)
    {
        return new BuiltInGeneralMergeContractRequest(icId, new GeneralMergeOutputInitializer(0x100),
            [new AddressSpace("source-1", 2, AddressSpaceMutability.Immutable)],
            [new ExplicitMapping("source-contract", 1, ExplicitMappingOperationKind.CopyRange,
                "source-1", new ByteRange(0, 2), CompositionAddressSpaceIds.OutputImage, new ByteRange(0, 2),
                OverlapPolicy.Reject, 1, "Synthetic source contract comparison")]);
    }
}

/// <summary>Compares whole covered products while keeping incomplete IC runtime products refused.</summary>
public sealed partial class BuiltInFirmwareSourceTests(BuiltInFirmwareSourceFixture fixture) : IClassFixture<BuiltInFirmwareSourceFixture>
{
    /// <summary>The eleventh built-in IC has no General Merge publication; the source does not invent one.</summary>
    [Fact]
    public void UnpublishedNt51925GeneralMergeRetainsTheWholeRefusal()
    {
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Refused>(
                fixture.Ic.ReadGeneralMergeContracts(BuiltInFirmwareSourceFixture.Request("NT51925"))).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal("GeneralMerge.RoutePublication", refusal.Fact);
    }

    /// <summary>The IC compiler's complete typed failure survives the source seam.</summary>
    [Fact]
    public void IcGeneralMergeRefusesMappingsOutsideTheOutputSpace()
    {
        BuiltInGeneralMergeContractRequest request = BuiltInFirmwareSourceFixture.Request("NT51926") with
        {
            Initializer = new GeneralMergeOutputInitializer(1),
        };

        BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents> result = fixture.Ic.ReadGeneralMergeContracts(request);
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Refused>(result).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, refusal.Kind);
        Assert.NotNull(refusal.IcError);
        Assert.Null(refusal.CaptureRefusal);
        Assert.NotEmpty(result.GetIssues());
    }

    /// <summary>Coverage includes the complete embedded IC membership, including the explicit refusal.</summary>
    [Fact]
    public void ComparedMembershipEqualsEveryEmbeddedIc()
    {
        BuiltInIcTreeCapture capture = Assert.IsType<BuiltInIcTreeCapture>(BuiltInIcTreeSource.Instance.Capture().Capture);

        Assert.Equal(["NT51917", "NT51919", "NT51923", "NT51925", "NT51926", "NT51927", "NT51928",
            "NT51928BT", "NT51929", "NT51932", "NT51950", "NT51951"], capture.UnitHashes.Keys.Order(StringComparer.Ordinal));
    }

    /// <summary>The source exposes bindings while retaining per-route admission refusals.</summary>
    [Fact]
    public void IcCatalogExposesRuntimeBindings()
    {
        _ = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Available>(fixture.Ic.CreateCatalogBindings());
    }

    /// <summary>The source exposes a dynamic adapter that retains per-route admission refusals.</summary>
    [Fact]
    public void IcDynamicCompilerExposesAnAdapter()
    {
        _ = Assert.IsType<BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter>.Available>(fixture.Ic.CreateDynamicCompiler());
    }

    /// <summary>Embedded capture reports the real source after receipt and catalog admission.</summary>
    [Fact]
    public void IcAboutReportsEmbeddedIc()
    {
        IBuiltInProfileAdmissionStatus status = fixture.Ic.ReadAdmissionStatus().Require();
        Assert.Equal(new BuiltInProfileAdmission(BuiltInProfileAdmissionSource.EmbeddedIc), status.Current);
        Assert.Equal("embedded-ic", status.Current!.SourceToken);
    }

    /// <summary>The factory constructs the IC source with its actual embedded admission and runtime ports.</summary>
    [Fact]
    public void ProductionSourceUsesIc()
    {
        IcBuiltInFirmwareSource source = Assert.IsType<IcBuiltInFirmwareSource>(CompositionHostServices.CreateBuiltInFirmwareSource());
        _ = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Available>(source.CreateCatalogBindings());
        _ = Assert.IsType<BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter>.Available>(source.CreateDynamicCompiler());
        IBuiltInProfileAdmissionStatus status = source.ReadAdmissionStatus().Require();
        Assert.Equal("embedded-ic", status.Current?.SourceToken);
        Assert.Null(status.Current?.RejectionCode);
    }

}
