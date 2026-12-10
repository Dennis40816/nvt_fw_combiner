// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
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
    /// <summary>Inspection, local associations, complete output and write ranges match V2 at valid native counts.</summary>
    [Theory]
    [MemberData(nameof(PerfectBankCounts))]
    public async Task AbPublicInspectionMatchesV2AtDeclaredNativeCount(string routeId, string binding, int count, string banks)
    {
        ArgumentNullException.ThrowIfNull(routeId);
        (IcRuleInventoryRoute _, IcRuleSelection selection, IcRuleCatalog catalog) = SelectCascade(routeId, binding, count, banks);
        CapabilityRouteIdentity identity = RouteIdentity(routeId);
        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> commandDifferences) =
            PrepareCanonicalBankComparison(catalog, identity, selection, 0, false, out string blocker)
                ?? throw new InvalidDataException(blocker);
        IcBuiltInFirmwareSource source = RuntimePinnedSource(identity,
            products.DynamicSource.ReadDynamicRoute(identity).Require().CapabilityFingerprint);
        Assert.Empty(commandDifferences);
        AssertPublicBankComparison(identity, source, request.Reference, BankSelectionSourceRequests(prepared, request));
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
        CompiledComposition compiled = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Available>(
            actual.Compile(BankSelectionSourceRequests(prepared, request))).Value;
        await AssertReleasedBankCompilationAsync(identity, prepared, request, compiled);
        V2RuntimeReferenceBankReplaceRequest[] unbound = [new V2RuntimeReferenceBankReplaceRequest("a-bank",
            new V2RuntimeReferenceReplaceCompileRequest([], [], firmwareVersionEdit: VersionEdit(0)))];
        // A bank without a Reference binding is refused for that binding. V2 throws and IC returns the same message.
        ArgumentException v2Binding = Assert.Throws<ArgumentException>(() => expected.Compile(unbound));
        BuiltInFirmwareSourceRefusal incomplete = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
            actual.Compile(unbound)).Refusal;
        CompositionIssue bindingIssue = Assert.Single(incomplete.CompilationIssues);
        Assert.Equal("input.bank-reference.invalid", bindingIssue.Code);
        Assert.Equal(v2Binding.Message, bindingIssue.Message);
        V2RuntimeReferenceBankReplaceRequest[] edited = [.. BankSelectionSourceRequests(prepared, request)
            .Select(static bank => bank with
            {
                Replace = new V2RuntimeReferenceReplaceCompileRequest(bank.Replace.Bindings, bank.Replace.Mappings,
                    VersionEdit(0), bank.Replace.PostbuildPolicy, bank.Replace.PostbuildWriteRangeSections,
                    bank.Replace.ProcessorProtocolPlan, bank.Replace.SourceEnvelope),
            })];
        // The synthetic edit names no firmware-config field. V2 rejects it by throwing and IC returns a typed refusal.
        ArgumentException v2Version = Assert.Throws<ArgumentException>(() => expected.Compile(edited));
        Assert.Contains("one canonical firmware-config region", v2Version.Message, StringComparison.Ordinal);
        BuiltInFirmwareSourceRefusal version = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
            actual.Compile(edited)).Refusal;
        output.WriteLine($"AB version request: route={routeId}; binding={binding}; count={count}; banks={banks}");
        output.WriteLine($"Bank edits: {JsonSerializer.Serialize(edited.Select(static bank => new
        {
            bank.BankInstanceId,
            bank.Replace.FirmwareVersionEdit,
        }))}");
        output.WriteLine($"V2 refusal: {v2Version}");
        output.WriteLine($"IC refusal: {version}");
        output.WriteLine($"IC issues: {JsonSerializer.Serialize(version.CompilationIssues)}");
        output.WriteLine($"IC error issues: {JsonSerializer.Serialize(version.IcError?.CompilationIssues)}");
        output.WriteLine($"IC other refusals: capture={version.CaptureRefusal}; catalog={version.CatalogIssue}; " +
            $"metadata={JsonSerializer.Serialize(version.MetadataItems)}; plan={version.PlanBindingRefusal}");
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, version.Kind);
        CompositionIssue[] versionIssues = [new CompositionIssue("input.bank-reference.invalid", v2Version.Message,
            CompositionSlotIds.ReplaceBase)];
        BuiltInFirmwareSourceRefusal expectedVersion = new(BuiltInFirmwareSourceRefusalKind.CompilationRejected,
            "input.bank-reference.invalid", new IcFileError(IcFileErrorCode.InvalidCompilation,
                new SourceMark(1, 1), "input.bank-reference.invalid")
            {
                CompilationIssues = [.. versionIssues],
            })
        {
            CompilationIssues = [.. versionIssues],
        };
        AssertAbInspectionRefusal(expectedVersion, version);
    }

    /// <summary>Count nine preserves the complete V2 native-reference issues in the IC source.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public void AbPublicInspectionCountNineRetainsCompleteRefusal(string ic)
    {
        ArgumentNullException.ThrowIfNull(ic);
        (CapabilityRouteIdentity identity, IcRuleSelection seed) = BankProofSelection(ic, "2-8-ic");
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            products.Catalog, ic, seed.Binding.Id, seed.Facts.SetItem("ic-count", IcFactValue.Integer(8)))).Value;
        BankReplaceRouteBinding binding = products.FindBankDefinition(identity.RouteId) ?? throw new InvalidDataException("No bank route.");
        FirmwareFamilyResolutionDefinition family = BuiltInV2BundleRegistry.All[binding.Local.Route.BundleId]
            .GetFirmwareFamily(binding.Local.Route.ProfileId, binding.Local.Route.ProfileVersion);
        Assert.True(TryBuildBankReference(binding, family, selection, 9, out byte[] bytes, out string blocker), blocker);
        FirmwareArtifactPayload reference = new("reference-base", bytes);

        BuiltInFirmwareSourceRefusal actual = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused>(
            products.DynamicSource.ReadAbCtrlRamRoute(identity, reference)).Refusal;
        BuiltInFirmwareSourceRefusal v2 = Assert.IsType<BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused>(
            new V2BuiltInFirmwareSource().ReadAbCtrlRamRoute(identity, reference)).Refusal;

        Assert.Equal(v2.Kind, actual.Kind);
        Assert.NotEmpty(v2.CompilationIssues);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(v2.CompilationIssues, actual.CompilationIssues, "CompilationIssues"));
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
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.IcError, actual.IcError, "IcError"));
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.IcError?.CompilationIssues,
            actual.IcError?.CompilationIssues, "IcError.CompilationIssues"));
        Assert.Equal(expected with { IcError = actual.IcError, CompilationIssues = actual.CompilationIssues, MetadataItems = actual.MetadataItems }, actual);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected.CompilationIssues, actual.CompilationIssues, "CompilationIssues"));
        Assert.Equal<BuiltInFirmwareMetadataItemRefusal>(expected.MetadataItems, actual.MetadataItems);
    }
}
