using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Saved Rule v2 inspection requires the current NT51926 parent.</summary>
public sealed partial class SavedRuleV121ParentBindingCompatibilityTests
{
    /// <summary>Neither inspection command accepts the literal 1.2.1 NT51926 General Replace parent.</summary>
    [Theory]
    [InlineData("validate")]
    [InlineData("mappings")]
    public async Task V121Nt51926GeneralReplaceParentIsRefused(string action)
    {
        using var workspace = TempWorkspace.Create();
        string path = await SavedRuleCliCommandTests.WriteRuleAsync(workspace, EarlierReplaceRule());

        CliRunResult result = await CliTestHarness.RunAsync(
            ["saved-rule", action, path], TestContext.Current.CancellationToken);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(
            $"Saved rule validation failed:{Environment.NewLine}" +
            $"  {SavedRuleIssueCodes.V2ParentNarrowingInvalid} at $.parentBinding: " +
            $"Saved Rule v2 parentBinding does not match the exact trusted General Replace parent.{Environment.NewLine}",
            result.Error);
        Assert.Empty(result.Output);
    }

    /// <summary>
    /// 0cb57b907:profiles/built-in/package-trust-index.json has only CtrlRAM Replace
    /// registrations for NT51923; GeneralReplaceByIc has no NT51923 parent.
    /// </summary>
    [Fact]
    public void V121Nt51923GeneralReplaceHasNoRegisteredParentOrCatalogRoute()
    {
        Assert.False(BuiltInV2RegistrationRegistry.GeneralReplaceByIc.ContainsKey("NT51923"));
        Assert.False(BootstrapTestHost.Canonical.Projection.IsReplaceWorkflowAvailable(
            "NT51923",
            ExperienceIds.GeneralReplace));
    }

    // From 0cb57b907:profiles/built-in/nt51926-ctrlram-replace-candidate/
    // profile-bundle.json and profiles/nt51926-general-replace-dp-single-candidate.json.
    private const string Nt51926GeneralReplaceParent = /*lang=json,strict*/ """
        {
          "bundleId": "nt51926-ctrlram-replace-candidate",
          "bundleVersion": "1.1.13-tp-svn.1",
          "bundleContentHash": "241d2059770c4a88c2ec20e582652832e3ea3d0e51a07711a6827707e53b8cfa",
          "profileId": "nt51926-general-replace-dp-single-candidate",
          "profileVersion": "0.1.0",
          "profileContentHash": "61a14ef72e7e9ea6877ae96610fce1eba1f3f8a16f6657549ce50fc44900a500",
          "familyId": "nt51926-ctrlram-replace",
          "familyVersion": "0.7.1",
          "familyContentHash": "ee315aa3f713ea0a7ea748bae6f3c8ee9aa60cda7cdf38adeef05cf9943ced0f",
          "mapId": "nt51926-general-replace-full-flash-256k"
        }
        """;
}
