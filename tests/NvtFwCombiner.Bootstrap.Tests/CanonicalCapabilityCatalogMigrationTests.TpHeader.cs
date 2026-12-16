using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Pins the published IC-file TP Header provider and its source-bound read models.</summary>
public sealed partial class CanonicalCapabilityCatalogMigrationTests
{
    /// <summary>Only the approved Standard Merge members share the Type-AB Header definition.</summary>
    [Fact]
    public void StandardProfilesShareHeaderDefinitionOnlyForApprovedMembers()
    {
        CanonicalCapabilityCatalogCandidate published = LoadPublishedCapabilities();
        CanonicalCapabilityDefinition nt51919 = Assert.Single(published.Definitions,
            static candidate => candidate.Identity.IcId == "NT51919" &&
                candidate.Identity.WorkflowId == ExperienceIds.StandardMerge);
        Assert.DoesNotContain(nt51919.MetadataPlan.Entries,
            static entry => entry.StructureDefinition.Definition.DefinitionId == "type-ab-tp-flash-header");

        FirmwareMetadataStructureDefinition? provider = null;
        foreach (string ic in new[] { "NT51929", "NT51932" })
        {
            CanonicalCapabilityDefinition standard = Assert.Single(published.Definitions,
                candidate => candidate.Identity.IcId == ic &&
                    candidate.Identity.WorkflowId == ExperienceIds.StandardMerge);
            MetadataPlanEntry header = Assert.Single(standard.MetadataPlan.Entries,
                static entry => entry.BindingId == "type-ab-tp-flash-header-read-model");
            Assert.Equal("tp-input", header.SpaceId);
            Assert.Equal("tp-input", header.SlotId);
            Assert.Equal("type-ab-tp-flash-header", header.StructureDefinition.Definition.DefinitionId);
            provider ??= header.StructureDefinition.Definition;
            Assert.Same(provider, header.StructureDefinition.Definition);
        }
    }

    /// <summary>AB input instances share the Standard provider and resolve before any bank relocation.</summary>
    [Fact]
    public void AbProfilesReferenceOneProviderAtUnshiftedSourceOffset()
    {
        // Same host as CompileAbDeclaration: definition identity is only shared within one catalog load.
        ResolvedCapability standard = Assert.Single(BootstrapTestHost.Canonical.Catalog.GetCurrentSnapshot().Capabilities,
            static candidate => candidate.Identity.IcId == "NT51929" &&
                candidate.Identity.WorkflowId == ExperienceIds.StandardMerge);
        MetadataPlanEntry standardHeader = Assert.Single(standard.MetadataPlan.Definition.Entries,
            static entry => entry.BindingId == "type-ab-tp-flash-header-read-model");
        Assert.Equal("type-ab-tp-flash-header", standardHeader.StructureDefinition.Definition.DefinitionId);

        foreach (string ic in new[] { "NT51929", "NT51932" })
        {
            // AB Merge is a dynamic route: compile its declaration to obtain the metadata plan.
            CanonicalCompiledRoute ab = BootstrapTestHost.CompileAbDeclaration(ic, count: 0, capacity: 0x80000, dummy: false);
            MetadataPlanEntry a = Assert.Single(ab.MetadataPlan.Entries,
                static entry => entry.BindingId == "type-ab-tpa-tp-flash-header-read-model");
            MetadataPlanEntry b = Assert.Single(ab.MetadataPlan.Entries,
                static entry => entry.BindingId == "type-ab-tpb-tp-flash-header-read-model");
            Assert.NotSame(a.StructureDefinition, b.StructureDefinition);
            Assert.NotEqual(a.StructureDefinition.StructureId, b.StructureDefinition.StructureId);
            foreach ((MetadataPlanEntry header, string slot) in new[] { (a, "tp-a-input"), (b, "tp-b-input") })
            {
                Assert.Equal(slot, header.SpaceId);
                Assert.Equal(slot, header.SlotId);
                Assert.Equal(slot, header.StructureDefinition.ArtifactBindingId);
                Assert.Same(standardHeader.StructureDefinition.Definition, header.StructureDefinition.Definition);
                byte[] source = new byte[0x40000];
                FirmwareMetadataStructureResolution resolution = header.ResolveStructure(header.CreateSourceInputs(source));
                Assert.True(resolution.Resolved is not null, $"{ic}/{slot}: {resolution.Failure}");
                Assert.Equal(0x7100, resolution.Resolved.LocatorOutcome.ResolvedRange.Range.Start);
            }
        }
    }

    private static CanonicalCapabilityCatalogCandidate LoadPublishedCapabilities()
    {
        ICanonicalCapabilityCatalogSource source = CompositionHostServices.CreateCanonicalCapabilityCatalogSource();
        CapabilityCatalogLoadResult loaded = source.Load(TestContext.Current.CancellationToken);
        Assert.True(loaded.Succeeded, string.Join(Environment.NewLine,
            loaded.Issues.Select(static issue => $"{issue.Code}: {issue.Message}")));
        return Assert.IsType<CanonicalCapabilityCatalogCandidate>(loaded.Candidate);
    }
}
