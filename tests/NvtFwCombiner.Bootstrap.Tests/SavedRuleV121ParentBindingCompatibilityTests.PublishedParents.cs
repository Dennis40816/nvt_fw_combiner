using System.Text.Json;
using System.Text.Json.Nodes;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Exact parent admission and registration checks.</summary>
public sealed partial class SavedRuleV121ParentBindingCompatibilityTests
{
    /// <summary>A Parent for another IC cannot enter a Customized Merge registration.</summary>
    [Fact]
    public void AnotherGeneralMergeParentIsRefusedByAnotherProfile()
    {
        JsonObject rule = SavedRuleCliCommandTests.ValidGeneralMergeV2RuleObject();
        GeneralMergeV2CandidateRegistration registration =
            BuiltInV2RegistrationRegistry.GeneralMergeByIc["NT51923"];
        using var document = JsonDocument.Parse(rule.ToJsonString());

        SavedCompositionRuleV2AdmissionResult admission =
            SavedCompositionRuleV2Admission.ValidateGeneralMerge(
                document.RootElement,
                registration.Bundle.GetGeneralMergeSavedRuleAdmissionContext(registration.ProfileId));

        Assert.Contains(admission.Issues, static issue =>
            issue.Code == SavedRuleIssueCodes.V2ParentNarrowingInvalid &&
            issue.Message == "Saved Rule v2 parentBinding does not match the exact trusted Customized Merge parent.");
    }

    /// <summary>Customized Merge keeps exact current identities and has no earlier declarations.</summary>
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
}
