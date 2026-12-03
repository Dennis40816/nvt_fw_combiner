// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises declared bank/count selections without weakening runtime integrity admission.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Includes A, B and Both at every Perfect-family count, including exact publications.</summary>
    public static TheoryData<string, int, string> BankRuntimeSelections()
    {
        TheoryData<string, int, string> cases = [];
        string[] banks = ["a", "b", "both"];
        foreach (IcPublishedRoute row in IcRuleRouteComparisonFixture.LoadCatalog().PublishedRoutes.Where(static row =>
            (row.Publication.Axes.IcId is "NT51919" or "NT51929" or "NT51932") &&
            row.DynamicPublication?.CompositeProfileId is not null))
        {
            int first = checked((int)IcRuleSelector.ParseInteger(row.Publication.Selections[0].Facts["ic-count"]));
            for (int count = first; count <= (first == 1 ? 1 : 8); count++)
            {
                foreach (string bank in banks)
                {
                    cases.Add(row.RouteId, count, bank);
                }
            }
        }
        Assert.Equal(72, cases.Count);
        return cases;
    }

    /// <summary>Runtime selections inherit unknown integrity and match complete public V2 bank compositions.</summary>
    [Theory]
    [MemberData(nameof(BankRuntimeSelections))]
    public void BankRuntimeSelectionMatchesV2WithPublishedIntegrity(string routeId, int count, string banks)
    {
        ArgumentNullException.ThrowIfNull(routeId);
        CapabilityRouteIdentity identity = RouteIdentity(routeId);
        IcBuiltInFirmwareSource source = RuntimePinnedSource(identity,
            products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
        IcRuleCatalog catalog = source.Catalog.Require();
        IcPublishedRoute row = catalog.PublishedRoutes.First(row => row.RouteId == routeId);
        IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
        ImmutableDictionary<string, IcFactValue> facts = declaration.Facts.SetItem("ic-count", IcFactValue.Integer(count))
            .SetItem("setting.banks", IcFactValue.String(banks));
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.SelectPublished(
            catalog, row, declaration, facts.Except(declaration.Facts).ToImmutableDictionary())).Value;

        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> commandDifferences) =
            PrepareCanonicalBankComparison(catalog, identity, selection, 0, false, out string blocker)
                ?? throw new InvalidDataException(blocker);
        Assert.Empty(commandDifferences);
        AssertPublicBankComparison(identity, source, request.Reference, BankSelectionSourceRequests(prepared, request));
        (IcCompiledRulePlan runtime, IcPublishedPlanBinding _) = Assert.IsType<
            IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Success>(
            IcPublishedPlanBinding.Admit(row, declaration, catalog, source.Capture.Capture!.Identity,
                source.ReadRuntimeAuthority(identity).Require(), request, facts.Except(declaration.Facts).ToImmutableDictionary())).Value;
        V2RuntimeReferenceBankReplaceRequest[] requests = BankSelectionSourceRequests(prepared, request);
        CompiledComposition expected = new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, request.Reference)
            .Require().Compile(requests).Require();
        CompiledComposition actual = new IcBuiltInFirmwareRouteCompilation(source).CompileCtrlRamBanks(identity, row,
            request.Reference, count, requests, source.ReadAbCtrlRamRoute(identity, request.Reference).Require().Layout).Require();

        Assert.Empty(NeutralPlanComparison.Compare(prepared.Plan, runtime.Plan));
        Assert.Empty(CompositionDifferences(expected, actual));
    }

    /// <summary>An uncovered count or bank retains the previous source refusal and public issues.</summary>
    [Theory]
    [InlineData("NT51919", 9, "a-bank")]
    [InlineData("NT51929", 9, "a-bank")]
    [InlineData("NT51932", 9, "a-bank")]
    [InlineData("NT51919", 2, "c-bank")]
    [InlineData("NT51929", 2, "c-bank")]
    [InlineData("NT51932", 2, "c-bank")]
    public void BankRuntimeOutsideDeclarationKeepsExistingSourceRefusal(string ic, int count, string bank)
    {
        (CapabilityRouteIdentity identity, IcRuleSelection _) = BankProofSelection(ic, "2-8-ic");
        IcPublishedRoute row = products.Catalog.PublishedRoutes.First(row => row.RouteId == identity.RouteId);
        BankReplaceRouteBinding binding = products.FindBankDefinition(identity.RouteId) ?? throw new InvalidDataException("No bank route.");
        BuiltInFirmwareSourceResult<CompiledComposition> expected = products.DynamicSource.Missing<CompiledComposition>(
            "Dynamic.ReferenceBanks.ExactCountAndBankSelection");

        BuiltInFirmwareSourceResult<CompiledComposition> actual = new IcBuiltInFirmwareRouteCompilation(products.DynamicSource)
            .CompileCtrlRamBanks(identity, row, new FirmwareArtifactPayload("reference-base", new byte[1]), count,
                [new V2RuntimeReferenceBankReplaceRequest(bank, new V2RuntimeReferenceReplaceCompileRequest([], []))],
                CompileBankComparisonLayout(binding));

        Assert.Equal(Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(expected).Refusal,
            Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual).Refusal);
        Assert.Null(IcContractStructuralComparer.FirstDifference(expected.GetIssues(), actual.GetIssues(), "issues"));
    }

    /// <summary>An undeclared bank fact retains the complete stale-selection refusal.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public void BankRuntimeUndeclaredBankKeepsExistingSelectorRefusal(string ic)
    {
        (CapabilityRouteIdentity identity, IcRuleSelection _) = BankProofSelection(ic, "2-8-ic");
        IcPublishedRoute row = products.Catalog.PublishedRoutes.First(row => row.RouteId == identity.RouteId);
        IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);

        IcFileError actual = Assert.IsType<IcFileResult<IcRuleSelection>.Failure>(IcRuleSelector.SelectPublished(
            products.Catalog, row, declaration,
            ImmutableDictionary<string, IcFactValue>.Empty.Add("setting.banks", IcFactValue.String("c")))).Error;

        Assert.Equal(new IcFileError(IcFileErrorCode.InvalidCompilation,
            new SourceMark(1, 1, declaration.SourcePath), "profile.v2.selection.stale"), actual);
    }

    /// <summary>An unpublished bank/count request cannot hide a failed catalog association.</summary>
    [Fact]
    public void BankRuntimeCandidateKeepsAssociationRefusal()
    {
        (CapabilityRouteIdentity identity, IcRuleSelection _) = BankProofSelection("NT51919", "2-8-ic");
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance,
            diagnosticPolicy: products.Policy with { Routes = [.. products.Policy.Routes.Skip(1)] });
        IcPublishedRoute row = source.Catalog.Require().PublishedRoutes.First(row => row.RouteId == identity.RouteId);
        BankReplaceRouteBinding binding = products.FindBankDefinition(identity.RouteId) ?? throw new InvalidDataException("No bank route.");

        BuiltInFirmwareSourceRefusal actual = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
            new IcBuiltInFirmwareRouteCompilation(source).CompileCtrlRamBanks(identity, row,
                new FirmwareArtifactPayload("reference-base", new byte[1]), 3,
                [new V2RuntimeReferenceBankReplaceRequest("a-bank", new V2RuntimeReferenceReplaceCompileRequest([], []))],
                CompileBankComparisonLayout(binding))).Refusal;

        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.SelectionRejected,
            "Routes.CanonicalAssociation"), actual);
    }

    /// <summary>An exact published request ignores unrelated fallback candidates and keeps its existing entry.</summary>
    [Fact]
    public void BankRuntimeExactPublicationKeepsPriority()
    {
        (CapabilityRouteIdentity identity, IcRuleSelection _) = BankProofSelection("NT51919", "2-8-ic");
        IcBuiltInFirmwareSource source = RuntimePinnedSource(identity,
            products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
        IcPublishedRoute row = source.Catalog.Require().PublishedRoutes.First(row => row.RouteId == identity.RouteId);
        IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            source.Catalog.Require(), identity.IcId, declaration.BindingId, declaration.Facts)).Value;
        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
            PrepareCanonicalBankComparison(source.Catalog.Require(), identity, selection, 0, false, out string blocker)
                ?? throw new InvalidDataException(blocker);
        IcCatalogSelectionDeclaration unrelated = declaration with
        {
            BindingId = "not-declared",
            Facts = declaration.Facts.SetItem("ic-count", IcFactValue.Integer(3)),
        };
        row = row with { Publication = row.Publication with { Selections = [unrelated, declaration] } };
        CompiledComposition layout = source.ReadAbCtrlRamRoute(identity, request.Reference).Require().Layout;
        BuiltInFirmwareSourceResult<CompiledComposition> expected = source.CompileBankReplace(identity, declaration, request, layout);

        BuiltInFirmwareSourceResult<CompiledComposition> actual = new IcBuiltInFirmwareRouteCompilation(source)
            .CompileCtrlRamBanks(identity, row, request.Reference, 2, BankSelectionSourceRequests(prepared, request), layout);

        Assert.Empty(CompositionDifferences(new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, request.Reference)
            .Require().Compile(BankSelectionSourceRequests(prepared, request)).Require(), actual.Require()));
        Assert.Empty(CompositionDifferences(expected.Require(), actual.Require()));
        Assert.Null(IcContractStructuralComparer.FirstDifference(expected.GetIssues(), actual.GetIssues(), "issues"));
    }

    /// <summary>Public AB inspection still refuses disagreeing native bank counts.</summary>
    [Theory]
    [MemberData(nameof(PerfectBankCounts))]
    public void BankRuntimePublicInspectionRetainsNativeCountGuard(string routeId, string binding, int count, string banks)
    {
        (IcRuleInventoryRoute _, IcRuleSelection selection, IcRuleCatalog catalog) = SelectCascade(routeId, binding, count, banks);
        CapabilityRouteIdentity identity = RouteIdentity(routeId);
        (V2RuntimeReferenceBankReplacePlan _, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
            PrepareCanonicalBankComparison(catalog, identity, selection, 0, false, out string blocker)
                ?? throw new InvalidDataException(blocker);

        byte[] bytes = request.Reference.Bytes.ToArray();
        bytes[(bytes.Length / 2) + 0x702B] = 0;
        BuiltInFirmwareSourceRefusal actual = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused>(
            products.DynamicSource.ReadAbCtrlRamRoute(identity, new FirmwareArtifactPayload("reference-base", bytes))).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, actual.Kind);
        Assert.Equal("Dynamic.ReferenceBanks.NativeReference", actual.Fact);
    }

    private static V2RuntimeReferenceBankReplaceRequest[] BankSelectionSourceRequests(
        V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request)
    {
        return [.. request.Banks.Select(bank => new V2RuntimeReferenceBankReplaceRequest(bank.BankInstanceId,
            new V2RuntimeReferenceReplaceCompileRequest(
                [new V2ExplicitMappingInputBinding(request.Reference.ArtifactId, "reference-base", prepared.Banks[0].OutputRange.Length),
                 .. bank.TpSources.Select(static source => new V2ExplicitMappingInputBinding(source.BindingId, source.SlotId, source.Length))],
                bank.Mappings, firmwareVersionEdit: bank.FirmwareVersionEdit,
                postbuildPolicy: bank.Processor.Placement, postbuildWriteRangeSections: bank.Processor.WriteSections,
                processorProtocolPlan: bank.Processor.Protocol)))];
    }
}
