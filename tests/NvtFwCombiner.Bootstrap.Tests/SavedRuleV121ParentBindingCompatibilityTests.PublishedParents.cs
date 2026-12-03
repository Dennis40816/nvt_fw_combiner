using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Closed earlier-publication admission and unchanged execution provenance.</summary>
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

    /// <summary>Earlier and current parents produce identical complete outputs and retain their own report identities.</summary>
    [Fact]
    public async Task EarlierParentExecutionMatchesCurrentParentAndPreservesRecordedParent()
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
        string earlierOutput = workspace.PathFor("earlier.bin");
        string currentOutput = workspace.PathFor("current.bin");

        CompositionRunResult earlier = await BuildReplaceRuleAsync(earlierPath, reference, source, earlierOutput);
        CompositionRunResult current = await BuildReplaceRuleAsync(currentPath, reference, source, currentOutput);
        await using FileStream earlierStream = File.OpenRead(earlierOutput);
        await using FileStream currentStream = File.OpenRead(currentOutput);
        using MemoryStream earlierBytes = new();
        using MemoryStream currentBytes = new();
        await earlierStream.CopyToAsync(earlierBytes, TestContext.Current.CancellationToken);
        await currentStream.CopyToAsync(currentBytes, TestContext.Current.CancellationToken);

        Assert.Equal(currentBytes.ToArray(), earlierBytes.ToArray());
        Assert.Equal(ReadIdentity(earlierRule), earlier.Report.GeneralAdmission?.SavedRule);
        Assert.Equal(ReadIdentity(currentRule), current.Report.GeneralAdmission?.SavedRule);
        Assert.Equal(
            ReplaceRegistration.SavedRuleAdmissionContext.ParentBinding,
            earlier.Report.GeneralAdmission?.ExecutingParent);
        Assert.Null(current.Report.GeneralAdmission?.ExecutingParent);
        Assert.NotEqual(
            earlier.Report.GeneralAdmission?.SavedRule?.Parent,
            current.Report.GeneralAdmission?.SavedRule?.Parent);
        using JsonDocument persistedEarlier = JsonDocument.Parse(CompositionRunReportJson.Serialize(earlier));
        using JsonDocument persistedCurrent = JsonDocument.Parse(CompositionRunReportJson.Serialize(current));
        JsonElement admission = persistedEarlier.RootElement.GetProperty("GeneralAdmission");
        Assert.Equal(
            ReadIdentity(earlierRule).Parent.BundleContentHash,
            admission.GetProperty("SavedRule").GetProperty("Parent").GetProperty("BundleContentHash").GetString());
        Assert.Equal(
            ReplaceRegistration.BundleContentHash,
            admission.GetProperty("ExecutingParent").GetProperty("BundleContentHash").GetString());
        Assert.False(persistedCurrent.RootElement.GetProperty("GeneralAdmission").TryGetProperty("ExecutingParent", out _));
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
        return new SavedRuleDocumentIdentityReader().TryReadIdentity(
            System.Text.Encoding.UTF8.GetBytes(rule.ToJsonString())) ??
            throw new InvalidOperationException("The test rule must have a schema-valid execution identity.");
    }

    private static async Task<CompositionRunResult> BuildReplaceRuleAsync(
        string rulePath, string reference, string source, string output)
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
        CompositionRunResult result = await GeneralWorkflowTestSupport.BuildGeneralReplaceAsync(
            BootstrapTestHost.Canonical,
            "NT51926",
            "single",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [CompositionSlotIds.ReplaceBase] = reference,
            },
            loaded.Draft!, output, TrustedPublishedPolicy(loaded), TestContext.Current.CancellationToken);
        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        return result;
    }
}
