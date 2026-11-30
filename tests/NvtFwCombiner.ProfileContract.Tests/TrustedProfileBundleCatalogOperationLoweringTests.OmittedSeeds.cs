using System.Text.Json.Nodes;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.ProfileContract.Tests;

/// <summary>Checks the product admission required by omitted-seed lowering.</summary>
public sealed partial class TrustedProfileBundleCatalogOperationLoweringTests
{
    /// <summary>An optional singleton outside every selection group cannot reach product lowering.</summary>
    [Fact]
    public void OptionalSingletonWithoutSelectionGroupIsRefusedByProductCompiler()
    {
        V2CompositionPlanCompileResult result = Compile(PrepareSupportedBlankCopy(familyHash =>
        {
            JsonObject profile = Assert.IsType<JsonObject>(JsonNode.Parse(
                ProfileWithInactiveOptionalBranch(SupportedProfileJson(familyHash))));
            profile["inputSelectionGroups"] = new JsonArray();
            return profile.ToJsonString();
        }), selectedInputSlotIds: []);

        Assert.Null(result.CompiledComposition);
        Assert.Contains(result.Issues, static issue =>
            issue.Code == "profile.v2.plan.unsupported-declaration" &&
            issue.Message.Contains("grouped optional zero-or-one singleton", StringComparison.Ordinal));
    }
}
