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
    internal IBuiltInFirmwareSource V2 { get; } = new V2BuiltInFirmwareSource();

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
    /// <summary>Every IC with a published General Merge route retains all covered contract values.</summary>
    [Theory]
    [InlineData("NT51917")]
    [InlineData("NT51919")]
    [InlineData("NT51923")]
    [InlineData("NT51926")]
    [InlineData("NT51927")]
    [InlineData("NT51928")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void EveryPublishedGeneralMergeIcRetainsCompleteComponents(string icId)
    {
        BuiltInGeneralMergeContractRequest request = BuiltInFirmwareSourceFixture.Request(icId);

        BuiltInGeneralMergeContractComponents expected = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Available>(
                fixture.V2.ReadGeneralMergeContracts(request)).Value;
        BuiltInGeneralMergeContractComponents actual = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Available>(
                fixture.Ic.ReadGeneralMergeContracts(request)).Value;

        Assert.Null(IcContractStructuralComparer.FirstDifference(expected, actual, icId));
    }

    /// <summary>The eleventh built-in IC has no General Merge publication; neither source invents one.</summary>
    [Fact]
    public void UnpublishedNt51925GeneralMergeRetainsTheWholeRefusal()
    {
        BuiltInGeneralMergeContractRequest request = BuiltInFirmwareSourceFixture.Request("NT51925");

        BuiltInFirmwareSourceRefusal expected = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Refused>(
                fixture.V2.ReadGeneralMergeContracts(request)).Refusal;
        BuiltInFirmwareSourceRefusal actual = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Refused>(
                fixture.Ic.ReadGeneralMergeContracts(request)).Refusal;

        AssertMissing(new BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Refused(actual),
            "GeneralMerge.RoutePublication");
        Assert.Null(IcContractStructuralComparer.FirstDifference(expected, actual, "NT51925"));
    }

    /// <summary>Coverage includes the complete embedded IC membership, including the explicit refusal.</summary>
    [Fact]
    public void ComparedMembershipEqualsEveryEmbeddedIc()
    {
        BuiltInIcTreeCapture capture = Assert.IsType<BuiltInIcTreeCapture>(BuiltInIcTreeSource.Instance.Capture().Capture);

        Assert.Equal(["NT51917", "NT51919", "NT51923", "NT51925", "NT51926", "NT51927", "NT51928",
            "NT51929", "NT51932", "NT51950", "NT51951"], capture.UnitHashes.Keys.Order(StringComparer.Ordinal));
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

    /// <summary>The IC source exposes the complete declared configuration family.</summary>
    [Fact]
    public void IcConfigurationExposesTheCompleteFamilyEnvelope()
    {
        Assert.Null(IcContractStructuralComparer.FirstDifference(
            IcMetadataEnvelopeProductTests.FamilySnapshot(IcMetadataEnvelopeProductTests.ReceiptFamily(
                fixture.V2.LoadConfigurationFamily().Require())),
            IcMetadataEnvelopeProductTests.FamilySnapshot(fixture.Ic.LoadConfigurationFamily().Require()),
            "ConfigurationFamily"));
    }

    /// <summary>Embedded capture reports the real source after receipt and catalog admission.</summary>
    [Fact]
    public void IcAboutReportsEmbeddedIc()
    {
        IBuiltInProfileAdmissionStatus status = fixture.Ic.ReadAdmissionStatus().Require();
        Assert.Equal(new BuiltInProfileAdmission(BuiltInProfileAdmissionSource.EmbeddedIc), status.Current);
        Assert.Equal("embedded-ic", status.Current!.SourceToken);
    }

    /// <summary>A requested nonzero fill reaches the contracts exactly as V2 reports them.</summary>
    [Fact]
    public void IcGeneralMergeContractsRetainRequestedFill()
    {
        BuiltInGeneralMergeContractRequest request = BuiltInFirmwareSourceFixture.Request("NT51926") with
        {
            Initializer = new GeneralMergeOutputInitializer(0x100, 0xFF),
        };

        Assert.Null(IcContractStructuralComparer.FirstDifference(
            fixture.V2.ReadGeneralMergeContracts(request).Require(),
            fixture.Ic.ReadGeneralMergeContracts(request).Require(), "contracts"));
    }

    /// <summary>The IC compiler's complete typed failure survives the source seam.</summary>
    [Fact]
    public void IcGeneralMergeRefusesMappingsOutsideTheOutputSpace()
    {
        BuiltInGeneralMergeContractRequest request = BuiltInFirmwareSourceFixture.Request("NT51926") with
        {
            Initializer = new GeneralMergeOutputInitializer(1),
        };

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Refused>(
                fixture.Ic.ReadGeneralMergeContracts(request)).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, refusal.Kind);
        Assert.NotNull(refusal.IcError);
        Assert.Null(refusal.CaptureRefusal);
        BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents> expected = fixture.V2.ReadGeneralMergeContracts(request);
        Assert.NotEmpty(expected.GetIssues());
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.GetIssues(),
            fixture.Ic.ReadGeneralMergeContracts(request).GetIssues(), "contracts.issues"));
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

    /// <summary>The V2 adapter retains rejected compilation issues rather than presenting empty contracts.</summary>
    [Fact]
    public void V2GeneralMergeRetainsCompilationRefusal()
    {
        BuiltInGeneralMergeContractRequest request = BuiltInFirmwareSourceFixture.Request("NT51926") with
        {
            Initializer = new GeneralMergeOutputInitializer(1),
        };

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInGeneralMergeContractComponents>.Refused>(
                fixture.V2.ReadGeneralMergeContracts(request)).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, refusal.Kind);
        Assert.Equal("GeneralMerge.Compilation", refusal.Fact);
        Assert.NotEmpty(refusal.CompilationIssues);
        Assert.Null(refusal.IcError);
        Assert.Null(refusal.CaptureRefusal);
        BuiltInFirmwareSourceResult<CompiledComposition> expected = fixture.V2.CompileLogicalOutput(request);
        BuiltInFirmwareSourceResult<CompiledComposition> actual = fixture.Ic.CompileLogicalOutput(request);
        _ = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual);
        Assert.NotEmpty(expected.GetIssues());
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.GetIssues(), actual.GetIssues(), "compilation.issues"));
    }

    private static void AssertMissing<T>(BuiltInFirmwareSourceResult<T> result, string fact)
    {
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<T>.Refused>(result).Refusal;
        BuiltInFirmwareSourceRefusal expected = new(BuiltInFirmwareSourceRefusalKind.MissingFact, fact);
        Assert.Null(IcContractStructuralComparer.FirstDifference(expected, refusal, "Refusal"));
        Assert.Empty(refusal.CompilationIssues);
        _ = Assert.Throws<InvalidDataException>(() =>
        {
            _ = result.Require();
        });
    }
}
