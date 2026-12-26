// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Requires released Customized Merge authoring and runtime results to match V2.</summary>
public sealed class IcGeneralMergeAuthoringTests(BuiltInFirmwareSourceFixture fixture)
    : IClassFixture<BuiltInFirmwareSourceFixture>
{
    private static readonly string[] GeneralMergeMembers =
        ["NT51917", "NT51919", "NT51923", "NT51926", "NT51927", "NT51928", "NT51929", "NT51932", "NT51950", "NT51951"];

    /// <summary>Every V2-admitted member is exercised with its recorded zero fill and a custom mapping draft.</summary>
    public static TheoryData<string, bool> DraftCases()
    {
        TheoryData<string, bool> cases = [];
        foreach (string icId in GeneralMergeMembers)
        {
            cases.Add(icId, false);
            cases.Add(icId, true);
        }
        return cases;
    }

    /// <summary>IC authoring cannot acquire members absent from the V2 admission contract.</summary>
    [Fact]
    public void SelectedSourceAdmitsExactlyTheV2Members()
    {
        IcBuiltInFirmwareSource source = Assert.IsType<IcBuiltInFirmwareSource>(fixture.Ic);
        Assert.Equal(GeneralMergeMembers,
            source.ReadGeneralMergeSavedRuleParents().Require().Keys.Order(StringComparer.Ordinal));
    }

    /// <summary>A new draft starts with the fill byte its selected rule resolves when the request omits one.</summary>
    [Fact]
    public void DefaultFillMatchesTheSelectedRule()
    {
        const string fillFact = "setting.requested-fill-byte";
        IcRuleCatalog catalog = Assert.IsType<IcBuiltInFirmwareSource>(fixture.Ic).Catalog.Require();
        foreach (string icId in GeneralMergeMembers)
        {
            IcPublishedRoute route = Assert.Single(catalog.PublishedRoutes, row =>
                row.Publication.Axes.IcId == icId && row.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge);
            IcCatalogSelectionDeclaration declaration = Assert.Single(route.Publication.Selections);
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                catalog, icId, declaration.BindingId, declaration.Facts.Remove(fillFact)
                    .SetItem("setting.requested-output-length", IcFactValue.String("0x4")))).Value;

            Assert.Equal(selection.Plan.Initial.Fill,
                fixture.IcGeneral.GetGeneralMergeDefaultOutputInitializer(icId).FillByte);
        }
    }

    /// <summary>The same draft retains the complete plan and output, with each fingerprint bound to its own source.</summary>
    [Theory]
    [MemberData(nameof(DraftCases))]
    public async Task DraftRetainsCompleteV2PlanAndOutput(string icId, bool custom)
    {
        ArgumentNullException.ThrowIfNull(icId);
        JsonObject expected = StoredGeneralMergeExpectations.Get(
            nameof(DraftRetainsCompleteV2PlanAndOutput), $"ic={icId};custom={custom.ToString().ToLowerInvariant()}");
        GeneralMergeOutputInitializer initializer = fixture.IcGeneral.GetGeneralMergeDefaultOutputInitializer(icId);
        GeneralMergeDraftState draft = Draft(new GeneralMergeOutputInitializer(custom ? 32 : initializer.Capacity, 0x00), custom);
        Dictionary<string, long> lengths = draft.Mappings.Rows.ToDictionary(static row => row.MappingId, static _ => 8L);
        GeneralMergeAuthoringPlanResult actual = fixture.IcGeneral.PlanGeneralMerge(icId, draft, lengths, null);
        GeneralMergeAuthoringPlan plan = Assert.IsType<GeneralMergeAuthoringPlan>(actual.Plan);
        CompiledComposition compiled = plan.Capability.CompiledComposition;
        StoredGeneralMergeExpectations.Equal(expected, "issueCodes", actual.Issues.Select(static issue => issue.Code).ToArray());
        StoredGeneralMergeExpectations.Equal(expected, "admissionJsonSha256", HashV2Admission(Assert.IsType<GeneralAuthoringAdmissionResult>(actual.Admission)));
        StoredGeneralMergeExpectations.Equal(expected, "mappingDraftJsonSha256", StoredGeneralMergeExpectations.HashJson(V2Draft(plan.MappingDraft)));
        StoredGeneralMergeExpectations.Equal(expected, "inputResourcesJsonSha256", StoredGeneralMergeExpectations.HashJson(plan.InputResources));
        StoredGeneralMergeExpectations.Equal(expected, "rulePlanFingerprint", CompiledComposition.FingerprintRulePlan(compiled.Plan));
        StoredGeneralMergeExpectations.Equal(expected, "eligibility", compiled.Eligibility.ToString());
        StoredGeneralMergeExpectations.Equal(expected, "operationCount", compiled.Plan.OrderedOperations.Count);
        StoredGeneralMergeExpectations.Equal(expected, "validationRequirementCount", compiled.V2Details.Provenance.ValidationRequirements.Count);
        StoredGeneralMergeExpectations.Equal(expected, "validationRequirementsJsonSha256",
            StoredGeneralMergeExpectations.HashJson(compiled.V2Details.Provenance.ValidationRequirements));
        StoredGeneralMergeExpectations.Equal(expected, "namingRequirementJsonSha256",
            StoredGeneralMergeExpectations.HashJson(compiled.V2Details.OutputNamingRequirement));
        IcBuiltInFirmwareSource source = Assert.IsType<IcBuiltInFirmwareSource>(fixture.Ic);
        CapabilityRouteIdentity identity = new(icId, ExperienceIds.GeneralMerge, "not-applicable", "generic");
        Assert.Equal(source.ReadDynamicRoute(identity).Require().CapabilityFingerprint, compiled.CapabilityFingerprint);
        Assert.NotEqual(expected["capabilityFingerprint"]!.GetValue<string>(), compiled.CapabilityFingerprint);
        IEnumerable<AddressSpace> spaces = compiled.Plan.AddressSpaces.Where(
            static space => space.Mutability == AddressSpaceMutability.Immutable);
        CompositionExecutionResult execution = await IcRuleGoldenExecutionTests.ExecutePlanAsync(
            compiled.Plan, GeneralMergeExecutionInput(spaces), null, "stored-general-merge-draft");
        StoredGeneralMergeExpectations.Equal(expected, "executionStatus", execution.Status.ToString());
        StoredGeneralMergeExpectations.Equal(expected, "output", new
        {
            length = execution.OutputBytes.Length,
            sha256 = NvtFwCombiner.Domain.CanonicalSha256.Compute(execution.OutputBytes.Span),
        });
        StoredGeneralMergeExpectations.Equal(expected, "mutations", execution.Mutations);
    }

    /// <summary>Unsupported membership remains a typed source fact and the existing planner issue code.</summary>
    [Fact]
    public void UnpublishedMemberCannotUseAnotherSource()
    {
        GeneralMergeDraftState draft = Draft(new GeneralMergeOutputInitializer(32), false);
        GeneralMergeAuthoringPlanResult result = fixture.IcGeneral.PlanGeneralMerge("NT51925", draft,
            new Dictionary<string, long>(StringComparer.Ordinal) { ["first"] = 8 }, null);
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
            fixture.Ic.CompileLogicalOutput("NT51925", BuiltInFirmwareSourceFixture.Request())).Refusal;

        Assert.Null(result.Plan);
        Assert.Equal(CompositionPlanningIssueCodes.GeneralMergeMemberNotAdmitted, Assert.Single(result.Issues).Code);
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal("GeneralMerge.RoutePublication", refusal.Fact);
    }

    /// <summary>Mapping and resource refusals retain the full V2 admission and issue codes before runtime compilation.</summary>
    [Theory]
    [InlineData(1, 8, GeneralAuthoringIssueCodes.TargetOutOfBounds)]
    [InlineData(32, 1, GeneralAuthoringIssueCodes.SourceOutOfBounds)]
    [InlineData(32, 2147483648L, GeneralAuthoringIssueCodes.FileSizeExceeded)]
    public void InvalidMappingOrResourceRetainsV2Refusal(long capacity, long fileLength, string code)
    {
        GeneralMergeDraftState draft = Draft(new GeneralMergeOutputInitializer(capacity, 0x00), false);
        Dictionary<string, long> lengths = new(StringComparer.Ordinal) { ["first"] = fileLength };
        JsonObject expected = StoredGeneralMergeExpectations.Get(
            nameof(InvalidMappingOrResourceRetainsV2Refusal), $"capacity={capacity};fileLength={fileLength};code={code}");
        GeneralMergeAuthoringPlanResult actual = fixture.IcGeneral.PlanGeneralMerge("NT51950", draft, lengths, null);
        StoredGeneralMergeExpectations.Equal(expected, "planIsNull", actual.Plan is null);
        StoredGeneralMergeExpectations.Equal(expected, "issueCodesInOrder", actual.Issues.Select(static issue => issue.Code).ToArray());
        StoredGeneralMergeExpectations.Equal(expected, "issuesJsonSha256", StoredGeneralMergeExpectations.HashJson(actual.Issues));
        StoredGeneralMergeExpectations.Equal(expected, "admissionJsonSha256", HashV2Admission(Assert.IsType<GeneralAuthoringAdmissionResult>(actual.Admission)));
    }

    // Stored V2 hashes include the original JSON property order and the file-only source tag.
    private static string HashV2Admission(GeneralAuthoringAdmissionResult admission)
    {
        return StoredGeneralMergeExpectations.HashJson(new
        {
            admission.EffectiveLimits,
            Draft = V2Draft(admission.Draft),
            admission.TrustedParentId,
            admission.SavedRuleId,
            admission.SavedRule,
            admission.OccupancySegments,
            admission.InputResources,
            admission.Issues,
            admission.IsAdmitted,
        });
    }

    private static object V2Draft(GeneralMappingDraftState draft)
    {
        return new
        {
            Rows = draft.Rows.Select(static (row, index) =>
            {
                ExplicitMapping copy = row.ToGeneralMergeMapping(index, row.MappingId + "-input");
                return new
                {
                    row.MappingId,
                    copy.OperationKind,
                    Source = new { Kind = 0, Reference = row.SourceReference, row.AcceptedFileStamp },
                    row.SourceRange,
                    TargetAddressSpaceId = copy.TargetSpaceId,
                    TargetRegionId = GeneralMergeIds.OutputRegionId,
                    row.TargetRange,
                    copy.OverlapPolicy,
                    row.Alignment,
                    row.Reason,
                    row.Provenance,
                    row.FileRangePreset,
                };
            }),
            draft.DraftKind,
        };
    }

    private static CompositionExecutionInput GeneralMergeExecutionInput(IEnumerable<AddressSpace> spaces)
    {
        return new CompositionExecutionInput(spaces.ToDictionary(static space => space.AddressSpaceId,
            static space => new byte[checked((int)space.Length)], StringComparer.Ordinal));
    }

    private static GeneralMergeDraftState Draft(GeneralMergeOutputInitializer initializer, bool custom)
    {
        GeneralMappingDraftRow first = Row("first", custom ? 1 : 0, custom ? 8 : 0, 4);
        return new GeneralMergeDraftState(initializer, new GeneralMappingDraftState(
            custom ? [first, Row("second", 2, 16, 3)] : [first]));
    }

    private static GeneralMappingDraftRow Row(string id, long sourceStart, long targetStart, long length)
    {
        return new GeneralMappingDraftRow(id, "source.bin", new ByteRange(sourceStart, length),
            new ByteRange(targetStart, length),
            1, "Synthetic Customized Merge source parity");
    }
}
