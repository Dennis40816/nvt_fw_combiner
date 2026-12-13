using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Closed earlier-publication admission and preserved document identities.</summary>
public sealed partial class SavedRuleV121ParentBindingCompatibilityTests
{
    /// <summary>Every undeclared identity change retains the existing exact-parent issue.</summary>
    [Theory]
    [InlineData("bundleId")]
    [InlineData("bundleVersion")]
    [InlineData("bundleContentHash")]
    [InlineData("profileId")]
    [InlineData("profileVersion")]
    [InlineData("profileContentHash")]
    [InlineData("familyId")]
    [InlineData("familyVersion")]
    [InlineData("familyContentHash")]
    [InlineData("mapId")]
    public void UndeclaredEarlierParentChangeIsRefused(string field)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        JsonObject rule = EarlierReplaceRule();
        JsonObject parent = Assert.IsType<JsonObject>(rule["parentBinding"]);
        string value = parent[field]!.GetValue<string>();
        parent[field] = ChangedIdentityValue(field, value);
        using JsonDocument document = JsonDocument.Parse(rule.ToJsonString());

        SavedCompositionRuleV2AdmissionResult admission =
            SavedCompositionRuleV2Admission.ValidateGeneralReplace(
                document.RootElement,
                ReplaceRegistration.SavedRuleAdmissionContext);

        Assert.False(admission.IsValid);
        SavedRuleValidationIssue issue = Assert.Single(admission.Issues);
        Assert.Equal(SavedRuleIssueCodes.V2ParentNarrowingInvalid, issue.Code);
        Assert.Equal(
            "Saved Rule v2 parentBinding does not match the exact trusted General Replace parent.",
            issue.Message);
    }

    /// <summary>The earlier declaration is scoped to one IC and one profile.</summary>
    [Theory]
    [InlineData("NT51923", "nt51926-general-replace-dp-single-candidate")]
    [InlineData("NT51926", "nt51926-ctrlram-replace-fw141-cascade")]
    public void AnotherRegistrationHasNoEarlierParent(string icId, string profileId)
    {
        Assert.Empty(GeneralReplaceV2Registration.GetEarlierPublishedParents(icId, profileId));
    }

    /// <summary>An earlier identity cannot enter a General Merge registration.</summary>
    [Fact]
    public void ReplaceEarlierParentIsRefusedByAnotherProfile()
    {
        JsonObject rule = SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject();
        rule["parentBinding"] = JsonNode.Parse(Nt51926GeneralReplaceParent);
        GeneralMergeV2CandidateRegistration registration =
            BuiltInV2RegistrationRegistry.GeneralMergeByIc["NT51923"];
        using JsonDocument document = JsonDocument.Parse(rule.ToJsonString());

        SavedCompositionRuleV2AdmissionResult admission =
            SavedCompositionRuleV2Admission.ValidateGeneralMerge(
                document.RootElement,
                registration.Bundle.GetGeneralMergeSavedRuleAdmissionContext(registration.ProfileId));

        Assert.Contains(admission.Issues, static issue =>
            issue.Code == SavedRuleIssueCodes.V2ParentNarrowingInvalid &&
            issue.Message == "Saved Rule v2 parentBinding does not match the exact trusted General Merge parent.");
    }

    /// <summary>A registration rejects invalid historical profile or family bytes at its first use.</summary>
    [Theory]
    [InlineData("profileContentHash")]
    [InlineData("familyContentHash")]
    public void RegistrationRejectsEarlierParentWithChangedFirmwareHash(string field)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        JsonObject rule = EarlierReplaceRule();
        JsonObject parent = Assert.IsType<JsonObject>(rule["parentBinding"]);
        parent[field] = ChangedIdentityValue(field, parent[field]!.GetValue<string>());
        SavedRuleExecutionIdentity identity = ReadIdentity(rule);
        SavedRulePublishedParent[] earlier = [new("1.2.1", identity.Parent)];
        GeneralReplaceV2Registration current = ReplaceRegistration;

        GeneralReplaceV2Registration invalid = new(
            current.IcId, current.ProfileId, current.ProfileVersion, current.Bundle, earlier);

        SavedRuleParentRegistrationException failure =
            Assert.Throws<SavedRuleParentRegistrationException>(() => invalid.SavedRuleAdmissionContext);

        Assert.Equal("saved-rule.parent-registration.invalid", failure.Code);
    }

    /// <summary>Every declared earlier parent is valid for its built-in registration.</summary>
    [Fact]
    public void BuiltInRegistrationsAcceptTheirDeclaredEarlierParents()
    {
        foreach (GeneralReplaceV2Registration registration in BuiltInV2RegistrationRegistry.GeneralReplaceByIc.Values)
        {
            Assert.Equal(
                GeneralReplaceV2Registration.GetEarlierPublishedParents(registration.IcId, registration.ProfileId),
                registration.SavedRuleAdmissionContext.ParentTrust.EarlierPublishedParents);
        }
    }

    /// <summary>General Merge keeps exact current identities and has no earlier declarations.</summary>
    [Theory]
    [InlineData("NT51923")]
    [InlineData("NT51926")]
    public void GeneralMergeHasNoEarlierPublishedParent(string icId)
    {
        GeneralMergeV2CandidateRegistration registration =
            BuiltInV2RegistrationRegistry.GeneralMergeByIc[icId];
        SavedRuleV2GeneralMergeAdmissionContext context =
            registration.Bundle.GetGeneralMergeSavedRuleAdmissionContext(registration.ProfileId);

        Assert.Empty(context.ParentTrust.EarlierPublishedParents);
        Assert.True(context.ParentTrust.Matches(context.ParentBinding));
    }

    /// <summary>Inspection resolves the declared publication without rewriting its canonical identity.</summary>
    [Fact]
    public void EarlierParentInspectionPreservesDocumentIdentity()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject rule = EarlierReplaceRule();
        SavedRuleExecutionIdentity declared = ReadIdentity(rule);
        string path = workspace.Write("earlier-rule.json", System.Text.Encoding.UTF8.GetBytes(rule.ToJsonString()));

        SavedRuleV2InspectionResult inspected = SavedRuleV2Inspector.Inspect(path);

        Assert.True(inspected.IsValid, DescribeIssues(inspected.Issues));
        Assert.Equal(declared, inspected.Identity);
    }

    /// <summary>Earlier and current parents load successfully and retain their own document identities.</summary>
    [Fact]
    public void EarlierAndCurrentParentsLoadAndPreserveRecordedIdentity()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string reference = workspace.Write("reference.bin", new byte[0x40000]);
        string source = workspace.Write("source.bin", [0xA5, 0x5A]);
        JsonObject earlierRule = EarlierReplaceRule();
        JsonObject currentRule = ReplaceCliCommandTests.ValidGeneralReplaceV2RuleObject();
        currentRule["parentBinding"] = JsonSerializer.SerializeToNode(
            ReplaceRegistration.SavedRuleAdmissionContext.ParentBinding,
            JsonSerializerOptions.Web);
        string earlierPath = workspace.Write("earlier.json", System.Text.Encoding.UTF8.GetBytes(earlierRule.ToJsonString()));
        string currentPath = workspace.Write("current.json", System.Text.Encoding.UTF8.GetBytes(currentRule.ToJsonString()));

        SavedRuleV2DraftLoadResult<GeneralMappingDraftState> earlier = LoadReplaceRule(earlierPath, reference, source);
        SavedRuleV2DraftLoadResult<GeneralMappingDraftState> current = LoadReplaceRule(currentPath, reference, source);

        Assert.Equal(ReadIdentity(earlierRule), earlier.ExecutionIdentity);
        Assert.Equal(ReadIdentity(currentRule), current.ExecutionIdentity);
        Assert.NotEqual(earlier.ParentBinding, current.ParentBinding);
    }

    private static GeneralReplaceV2Registration ReplaceRegistration =>
        BuiltInV2RegistrationRegistry.GeneralReplaceByIc["NT51926"];

    internal static JsonObject EarlierReplaceRule()
    {
        JsonObject rule = ReplaceCliCommandTests.ValidGeneralReplaceV2RuleObject();
        rule["parentBinding"] = JsonNode.Parse(Nt51926GeneralReplaceParent);
        return rule;
    }

    private static string ChangedIdentityValue(string field, string value)
    {
        return field.EndsWith("ContentHash", StringComparison.Ordinal)
            ? string.Concat(value[0] == '0' ? "1" : "0", value.AsSpan(1))
            : value + "-other";
    }

    private static SavedRuleExecutionIdentity ReadIdentity(JsonObject rule)
    {
        using JsonDocument document = JsonDocument.Parse(rule.ToJsonString());
        JsonElement root = document.RootElement;
        JsonElement parent = root.GetProperty("parentBinding");
        return new SavedRuleExecutionIdentity(
            root.GetProperty("ruleId").GetString()!,
            root.GetProperty("ruleVersion").GetString()!,
            SavedCompositionRuleV2ContentHasher.Calculate(root),
            new SavedRuleParentIdentity(
                parent.GetProperty("bundleId").GetString()!,
                parent.GetProperty("bundleVersion").GetString()!,
                parent.GetProperty("bundleContentHash").GetString()!,
                parent.GetProperty("profileId").GetString()!,
                parent.GetProperty("profileVersion").GetString()!,
                parent.GetProperty("profileContentHash").GetString()!,
                parent.GetProperty("familyId").GetString()!,
                parent.GetProperty("familyVersion").GetString()!,
                parent.GetProperty("familyContentHash").GetString()!,
                parent.GetProperty("mapId").GetString()!));
    }

    private static SavedRuleV2DraftLoadResult<GeneralMappingDraftState> LoadReplaceRule(
        string rulePath, string reference, string source)
    {
        SavedRuleV2DraftLoadResult<GeneralMappingDraftState> loaded =
            SavedRuleV2GeneralMergeDraftLoader.LoadGeneralReplace(
                rulePath,
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [ReplaceRegistration.ReferenceSlotId] = reference,
                    ["source-bin"] = source,
                },
                ReplaceRegistration.SavedRuleAdmissionContext);
        Assert.True(loaded.IsValid, DescribeIssues(loaded.Issues));
        _ = TrustedPublishedPolicy(loaded);
        return loaded;
    }
}
