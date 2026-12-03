// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares public AB inspection with V2 at every declared Perfect cascade count.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Inspection, bank plans and local associations match V2 while execution retains unknown integrity.</summary>
    [Theory]
    [MemberData(nameof(PerfectBankCounts))]
    public void AbPublicInspectionMatchesV2AtDeclaredNativeCount(string routeId, string binding, int count, string banks)
    {
        (IcRuleInventoryRoute _, IcRuleSelection selection, IcRuleCatalog catalog) = SelectCascade(routeId, binding, count, banks);
        CapabilityRouteIdentity identity = RouteIdentity(routeId);
        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
            PrepareCanonicalBankComparison(catalog, identity, selection, 0, false, out string blocker)
                ?? throw new InvalidDataException(blocker);
        IcBuiltInFirmwareSource source = RuntimePinnedSource(identity,
            products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
        BuiltInAbCtrlRamRoute expected = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, request.Reference).Require();

        BuiltInAbCtrlRamRoute actual = source.ReadAbCtrlRamRoute(identity, request.Reference).Require();

        Assert.Equal(count, actual.NativeCount);
        Assert.Equal(expected.NativeCount, actual.NativeCount);
        Assert.Equal(expected.LocalBankRange, actual.LocalBankRange);
        Assert.Empty(CompositionDifferences(expected.Layout, actual.Layout));
        Assert.Empty(source.ValidateAbReference(actual.Layout, request.Reference.Bytes.ToArray()).Issues);
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(catalog, selection, "a-bank", request.Topology);
        IcPublishedRoute parent = Assert.Single(source.FindDynamicBankLocals(identity, local));
        BankReplaceRouteBinding definition = products.FindBankDefinition(routeId) ?? throw new InvalidDataException("No bank route.");
        Assert.Equal(definition.Local.Route.ProfileId, Assert.Single(parent.Profiles).ProfileId);
        Assert.Equal(definition.Local.Route.ProfileVersion, parent.Profiles[0].ProfileVersion);
        IcRuleRouteComparisonResult comparison = CompareBankReplace(catalog, identity, selection);
        Assert.True(comparison.Compared, comparison.Detail);
        Assert.Equal("PASS", comparison.Status);
        IcFileError error = Assert.Single(IcMetadataProjector.UnknownIntegrityErrors(selection.Layout));
        BuiltInFirmwareSourceRefusal expectedRefusal = new(BuiltInFirmwareSourceRefusalKind.CompilationRejected,
            error.Subject ?? throw new InvalidDataException("Missing integrity subject."), error);
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
            actual.Compile(BankSelectionSourceRequests(prepared, request))).Refusal;
        AssertAbInspectionRefusal(expectedRefusal, refusal);
        BuiltInFirmwareSourceRefusal expectedVersion = source.Missing<CompiledComposition>(
            "Dynamic.ReferenceReplace.FirmwareVersionEditDeclaration").Refusal;
        BuiltInFirmwareSourceRefusal version = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
            actual.Compile([new V2RuntimeReferenceBankReplaceRequest("a-bank",
                new V2RuntimeReferenceReplaceCompileRequest([], [], firmwareVersionEdit: VersionEdit(0)))])).Refusal;
        AssertAbInspectionRefusal(expectedVersion, version);
    }

    /// <summary>Count nine preserves each source's complete typed native-reference refusal.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public void AbPublicInspectionCountNineRetainsCompleteRefusal(string ic)
    {
        (CapabilityRouteIdentity identity, IcRuleSelection seed) = BankProofSelection(ic, "2-8-ic");
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            products.Catalog, ic, seed.Binding.Id, seed.Facts.SetItem("ic-count", IcFactValue.Integer(8)))).Value;
        BankReplaceRouteBinding binding = products.FindBankDefinition(identity.RouteId) ?? throw new InvalidDataException("No bank route.");
        FirmwareFamilyResolutionDefinition family = BuiltInV2BundleRegistry.All[binding.Local.Route.BundleId]
            .GetFirmwareFamily(binding.Local.Route.ProfileId, binding.Local.Route.ProfileVersion);
        Assert.True(TryBuildBankReference(binding, family, selection, 9, out byte[] bytes, out string blocker), blocker);
        FirmwareArtifactPayload reference = new("reference-base", bytes);
        BuiltInFirmwareSourceRefusal expectedIc = new(BuiltInFirmwareSourceRefusalKind.CompilationRejected,
            "Dynamic.ReferenceBanks.NativeReference")
        {
            CompilationIssues = [new CompositionIssue("input.bank-reference.invalid",
                "AB Reference does not satisfy its declared bank geometry and native count.", CompositionSlotIds.ReplaceBase)],
        };
        BuiltInFirmwareSourceRefusal expectedV2 = new(BuiltInFirmwareSourceRefusalKind.CompilationRejected, "CtrlRam.Ab.Reference")
        {
            CompilationIssues = [new CompositionIssue("input.bank-reference.invalid",
                "AB native IC count mismatch: A Read 9, B Read 9; expected equal counts in 1..8.", CompositionSlotIds.ReplaceBase)],
        };

        BuiltInFirmwareSourceRefusal actual = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused>(
            products.DynamicSource.ReadAbCtrlRamRoute(identity, reference)).Refusal;
        BuiltInFirmwareSourceRefusal v2 = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused>(
            new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, reference)).Refusal;

        AssertAbInspectionRefusal(expectedIc, actual);
        AssertAbInspectionRefusal(expectedV2, v2);
    }

    /// <summary>Public inspection cannot hide the complete canonical-association refusal behind count fallback.</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(8)]
    public void AbPublicInspectionRetainsAssociationRefusal(int count)
    {
        (CapabilityRouteIdentity identity, IcRuleSelection seed) = BankProofSelection("NT51919", "2-8-ic");
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            products.Catalog, identity.IcId, seed.Binding.Id, seed.Facts.SetItem("ic-count", IcFactValue.Integer(count)))).Value;
        (V2RuntimeReferenceBankReplacePlan _, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
            PrepareCanonicalBankComparison(products.Catalog, identity, selection, 0, false, out string blocker)
                ?? throw new InvalidDataException(blocker);
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance,
            diagnosticPolicy: products.Policy with { Routes = [.. products.Policy.Routes.Skip(1)] });
        BuiltInFirmwareSourceRefusal expected = new(BuiltInFirmwareSourceRefusalKind.SelectionRejected, "Routes.CanonicalAssociation");

        BuiltInFirmwareSourceRefusal actual = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused>(
            source.ReadAbCtrlRamRoute(identity, request.Reference)).Refusal;

        AssertAbInspectionRefusal(expected, actual);
    }

    private static void AssertAbInspectionRefusal(BuiltInFirmwareSourceRefusal expected, BuiltInFirmwareSourceRefusal actual)
    {
        Assert.Equal(expected with { CompilationIssues = actual.CompilationIssues, MetadataItems = actual.MetadataItems }, actual);
        Assert.Equal<CompositionIssue>(expected.CompilationIssues, actual.CompilationIssues);
        Assert.Equal<BuiltInFirmwareMetadataItemRefusal>(expected.MetadataItems, actual.MetadataItems);
    }
}
