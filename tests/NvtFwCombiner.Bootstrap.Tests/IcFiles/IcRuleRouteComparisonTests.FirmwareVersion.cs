// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks shared firmware-version lowering and the unchanged publication boundary.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Standard single routes retain complete V2 plans, validations and processor authority with an edit.</summary>
    [Theory]
    [InlineData("NT51926", "nt51926-ctrlram-fw200-full-flash-256k-ctrlram-replace-ic-count1", 0x22000)]
    [InlineData("NT51929", "nt51929-ctrlram-fw200-single-full-flash-ctrlram-replace-for-nt51929", 0x1F200)]
    public void StandardFirmwareVersionPlansMatchV2(string ic, string layout, long sourceStart)
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection(ic, layout);
        IcRuleSelection rule = SelectInventoryRule(products.Catalog, route, seed);

        IcRuleRouteComparisonResult result = CompareCtrlRam(products.Catalog, RouteIdentity(route.RouteId), route, rule,
            fullSources: true, firmwareVersionEdit: VersionEdit(sourceStart));

        Assert.True(result.Compared && result.Status == "PASS", result.Detail);
    }

    /// <summary>The public host reaches the existing fingerprint refusal rather than granting runtime publication.</summary>
    [Theory]
    [InlineData("NT51926", "nt51926-fw200-single-auto-prj-597-20260718")]
    [InlineData("NT51929", "nt51929-fw200-single-auto-prj-594-20260717")]
    public async Task StandardFirmwareVersionHostKeepsUnpublishedPlanRefused(string ic, string caseId)
    {
        using TempWorkspace workspace = TempWorkspace.Create("version-edit-admission");
        Dictionary<string, byte[]> inputs = CtrlRamHostInputs(caseId, 0x40000);
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CompositionHostServices v2 = await CtrlRamHostAsync(false);
        CompositionHostServices current = await CtrlRamHostAsync(true);
        CtrlRamFirmwareVersionDraftState draft = new(0x27, 0x04);
        ActiveSessionSnapshot expected = PrepareCtrlRamHost(v2, ic, "single", paths, inputs, draft);
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(expected.ExactCapability);
        string actualDigest = CompiledComposition.FingerprintRulePlan(capability.CompiledComposition.Plan);

        CtrlRamAuthoringSessionPreparation actual = current.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), ic, "single", paths, inputs, draft);

        Assert.False(actual.Succeeded);
        Assert.Contains(actual.Issues, issue => issue.Code == CapabilityCatalogIssueCodes.RouteUnavailable &&
            issue.Message.Contains("Dynamic.CanonicalPlanBinding", StringComparison.Ordinal) &&
            issue.Message.Contains("actual=" + actualDigest, StringComparison.Ordinal));
        Assert.DoesNotContain(actual.Issues, static issue =>
            issue.Message.Contains("FirmwareVersionEditDeclaration", StringComparison.Ordinal));
    }

    /// <summary>An aggregate AB edit without a bank retains its existing refusal.</summary>
    [Fact]
    public void AbWholeImageFirmwareVersionEditRemainsRefused()
    {
        (CapabilityRouteIdentity identity, IcRuleSelection rule) = BankProofSelection("NT51929", "1-ic");
        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
            PrepareCanonicalBankComparison(products.Catalog, identity, rule, 0, false, out string blocker)
                ?? throw new InvalidDataException(blocker);
        V2RuntimeReferenceReplaceCompileRequest local = BankSelectionSourceRequests(prepared, request)[0].Replace;
        V2RuntimeReferenceReplaceCompileRequest aggregate = new(
            [.. local.Bindings.Select(binding => binding.SlotId == "reference-base"
                ? new V2ExplicitMappingInputBinding(binding.BindingId, binding.SlotId, request.Reference.LengthBytes) : binding)],
            local.Mappings, VersionEdit(0x1F200));

        BuiltInFirmwareSourceResult<CompiledComposition> actual = products.DynamicSource.CompileRuntimeReferenceReplace(
            identity, DynamicDeclaration(identity, rule), [request.Reference], aggregate, request.Topology);

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact,
            Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(actual).Refusal.Kind);
        Assert.Contains(actual.GetIssues(), static issue => issue.Code == CapabilityCatalogIssueCodes.RouteUnavailable &&
            issue.Message.Contains("Dynamic.ReferenceReplace.FirmwareVersionEditDeclaration", StringComparison.Ordinal));
    }

    /// <summary>An unresolved backup cannot authorize version writes in either lowering entry point.</summary>
    [Fact]
    public void FirmwareVersionWithoutResolvedBackupUsesV2Refusal()
    {
        (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection("NT51929",
            "nt51929-ctrlram-fw200-single-full-flash-ctrlram-replace-for-nt51929");
        IcRuleSelection rule = SelectInventoryRule(products.Catalog, route, seed);
        CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(
            products.FindCtrlRamDefinition(RouteIdentity(route.RouteId)));
        FirmwareFamilyResolutionDefinition family = BuiltInV2BundleRegistry.All[definition.Route.BundleId]
            .GetFirmwareFamily(definition.Route.ProfileId, definition.Route.ProfileVersion);
        FirmwareMapResolutionInputs inputs = new("NT51929", ExperienceIds.CtrlRamReplace, definition.Map.CapacityBytes,
            new TopologySelection(1, "single", TopologySelectionSource.Requested, "ic-number"), []);
        // Declaration-only resolution deliberately supplies no decoded backup. It grants no execution authority.
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap map = Assert.IsType<
            FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>(family.ResolveMapWithinForProfile(inputs,
                new HashSet<string>(StringComparer.Ordinal) { definition.Map.MapId }, new HashSet<string>(StringComparer.Ordinal)).ResolvedMap);
        V2RuntimeReferenceReplaceFirmwareVersionEdit edit = VersionEdit(0x1F200);
        List<CompositionIssue> issues = [];

        V2CompositionPlanCompiler.RuntimeFirmwareVersionEditLowering expected = V2CompositionPlanCompiler.LowerRuntimeFirmwareVersionEdit(
            CompositionAddressSpaceIds.OutputImage, "reference-base", map, true, true, edit,
            map.ImageMap.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal), issues);
        IcRegion target = rule.Layout.Regions.Values.First(static region =>
            region.Kind == "ctrlram" && region.Owner == "tp" && region.Access == "explicit");
        IcFileResult<IcCompiledRulePlan> actual = IcRuleCompiler.Compile(products.Catalog, rule,
            new IcRuleCompileRequest([new IcResolvedInput("reference-base", "reference-base", map.CapacityBytes),
                new IcResolvedInput("source", "ctrlram-source", 2)],
                [new ExplicitMapping("version-mapping", 100, ExplicitMappingOperationKind.ReplaceRange, "source", new ByteRange(0, 2),
                    CompositionAddressSpaceIds.OutputImage, new ByteRange(target.Range.Start, 2), OverlapPolicy.Reject, 1, "Version refusal")], [])
            {
                FirmwareVersionEdit = edit,
                FirmwareVersionMap = map,
            });

        Assert.Empty(map.ResolvedMetadataStructures);
        Assert.Empty(expected.Operations);
        Assert.Empty(expected.PostbuildWriteRanges);
        Assert.Equal("profile.v2.runtime-reference-replace.firmware-version-edit-invalid", Assert.Single(issues).Code);
        Assert.Equal(Assert.Single(issues).Code, Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(actual).Error.Subject);
    }

    private static V2RuntimeReferenceReplaceFirmwareVersionEdit VersionEdit(long sourceStart)
    {
        return new(new ByteRange(sourceStart, 2), new ByteRange(checked(sourceStart + 0x11), 1), 0x27, 0x04,
            CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareVersionOutputInvalid,
            CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareVersionOutputMismatch);
    }

    private static void AssertFirmwareVersionEditContract(IcCompiledRulePlan compiled, V2RuntimeReferenceReplaceFirmwareVersionEdit edit)
    {
        Assert.Collection(compiled.Plan.OrderedOperations.Where(static operation => operation.Kind == CompositionOperationKind.PatchScalar),
            operation => AssertVersionPatch(operation, "patch-fw-version-and-bar", 10,
                edit.SourceFirmwareVersionAndBarRange, [0x27, 0xD8]),
            operation => AssertVersionPatch(operation, "patch-fw-sub-version", 20,
                edit.SourceFirmwareSubVersionRange, [0x04]));
        Assert.Equal("patch-fw-version-and-bar", compiled.Plan.OrderedOperations[0].OperationId);
        Assert.Equal("patch-fw-sub-version", compiled.Plan.OrderedOperations[1].OperationId);
        Assert.Equal(CompositionOperationKind.RunExternalProcessor, compiled.Plan.OrderedOperations[^1].Kind);
        CompiledFirmwareConfigBackupVersionValidation validation = Assert.Single(compiled.Validations
            .OfType<CompiledFirmwareConfigBackupVersionValidation>());
        Assert.Equal("verify-nvt-fwconfig-backup-version", validation.RuleId);
        Assert.Equal(edit.FirmwareVersion, validation.FirmwareVersion);
        Assert.Equal(edit.FirmwareSubVersion, validation.FirmwareSubVersion);
    }

    private static void AssertVersionPatch(CompositionOperation operation, string id, int sequence, ByteRange range, byte[] bytes)
    {
        Assert.Equal(id, operation.OperationId);
        Assert.Equal(sequence, operation.Sequence);
        Assert.Equal(CompositionAddressSpaceIds.OutputImage, operation.TargetSpaceId);
        Assert.Equal(range, operation.TargetRange);
        Assert.Equal(OverlapPolicy.Reject, operation.OverlapPolicy);
        Assert.Equal(bytes, operation.PatchBytes.ToArray());
    }
}
