using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class ReplaceCliCommandTests
{
    /// <summary>The public manual runner cannot accept caller-forged Saved Rule authority.</summary>
    [Fact]
    public void PublicGeneralReplaceRunnerDoesNotExposeSavedRulePolicy()
    {
        Assert.DoesNotContain(
            typeof(CompositionExecutionExperience).GetMethods(
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.Static),
            method =>
                method.Name.EndsWith(
                    "GeneralReplaceEphemeralDraftAsync",
                    StringComparison.Ordinal) &&
                method.GetParameters().Any(parameter =>
                    parameter.ParameterType ==
                        typeof(GeneralSavedRuleResourcePolicy)));
    }

    private static SavedRuleV2DraftLoadResult<GeneralMappingDraftState> LoadGeneralReplaceRule(
        string rulePath,
        string referencePath,
        string? sourcePath)
    {
        var bindings = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [BuiltInV2RegistrationRegistry.GeneralReplaceByIc["NT51926"].ReferenceSlotId] =
                referencePath,
        };
        if (sourcePath is not null)
        {
            bindings["source-bin"] = sourcePath;
        }

        return SavedRuleV2GeneralMergeDraftLoader.LoadGeneralReplace(
            rulePath,
            bindings,
            BuiltInV2RegistrationRegistry.GeneralReplaceByIc["NT51926"]
                .SavedRuleAdmissionContext);
    }
}
