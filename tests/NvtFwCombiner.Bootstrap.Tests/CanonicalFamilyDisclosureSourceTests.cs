using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Explicit trusted family facts survive retirement of a workflow without granting runtime authority.</summary>
public sealed class CanonicalFamilyDisclosureSourceTests
{
    private static readonly string[] PerfectMembers = ["NT51919", "NT51929", "NT51932"];

    /// <summary>Absent DP definitions preserve the same Perfect summary and every runtime projection.</summary>
    [Fact]
    public void ExplicitDisclosurePreservesPerfectWithoutDpDefinitions()
    {
        BuiltInFirmwareCatalogBindings bindings = CompositionHostServices.CreateBuiltInFirmwareSource()
            .CreateCatalogBindings().Require();
        CanonicalCapabilityDisclosure? baseline = null;
        CanonicalCapabilityCatalogSource source = new(bindings with
        {
            LoadDisclosure = (definitions, dynamicDefinitions) =>
            {
                Assert.DoesNotContain(definitions, definition => definition.Identity.WorkflowId == ExperienceIds.DpReplace);
                baseline = bindings.LoadDisclosure(definitions, dynamicDefinitions);
                CanonicalCapabilityDefinition[] withoutDp = [.. definitions.Where(definition => definition.Identity.WorkflowId != ExperienceIds.DpReplace)];
                CanonicalCapabilityDisclosure actual = bindings.LoadDisclosure(withoutDp, dynamicDefinitions);
                foreach (string ic in PerfectMembers)
                {
                    Assert.Equal(CapabilityFamilyRelationship.PerfectAlias, actual.GetFamilySummary(ic).Relationship);
                    Assert.Equal(baseline.GetFamilySummary(ic), actual.GetFamilySummary(ic));
                }
                foreach (string workflow in new[] { ExperienceIds.StandardMerge, ExperienceIds.AbMerge, ExperienceIds.DpReplace })
                {
                    Assert.Equivalent(baseline.GetProfileSummaries(workflow), actual.GetProfileSummaries(workflow), strict: true);
                }
                Assert.Equal(CapabilityFamilyRelationship.Standalone, actual.GetFamilySummary("NT99999").Relationship);
                return actual;
            },
        });
        CapabilityCatalogLoadResult loaded = source.Load(TestContext.Current.CancellationToken);
        Assert.True(loaded.Succeeded);
        Assert.NotNull(baseline);
        CapabilityCatalogLoadResult original = CompositionHostServices.CreateCanonicalCapabilityCatalogSource().Load(TestContext.Current.CancellationToken);
        Assert.True(original.Succeeded);
        Assert.Equal(original.Candidate!.Definitions.Select(definition => definition.Identity),
            loaded.Candidate!.Definitions.Select(definition => definition.Identity));
        Assert.Equal(original.Candidate.DynamicDefinitions.Select(definition => definition.Identity),
            loaded.Candidate.DynamicDefinitions.Select(definition => definition.Identity));
    }

}
