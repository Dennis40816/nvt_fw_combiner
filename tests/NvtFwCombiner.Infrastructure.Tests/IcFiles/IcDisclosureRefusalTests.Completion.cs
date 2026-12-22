// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Infrastructure.Tests.IcFiles.IcTreeResourceFixture;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Completing disclosure does not weaken declaration or catalog admission.</summary>
public sealed partial class IcDisclosureRefusalTests
{
    /// <summary>Every declared slot needs a space binding before the loader or disclosure can publish readiness.</summary>
    [Theory]
    [InlineData("tp-a-input")]
    [InlineData("dp-ab-input")]
    public void InputWithoutBindingIsRefusedBeforeDisclosure(string slotId)
    {
        string binding = "      -\n" +
            $"        space: \"{slotId}\"\n" +
            $"        input: \"{slotId}\"\n" +
            "        policy: \"singleton\"\n";
        IcBuiltInFirmwareSource source = Changed(binding, string.Empty, "rules/ab-merge.nt51950.yaml");

        BuiltInFirmwareSourceRefusal loader = Assert.IsType<BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused>(
            source.Catalog).Refusal;
        BuiltInFirmwareSourceRefusal disclosure = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure>.Refused>(
            source.CreateCapabilityDisclosure([], [])).Refusal;

        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.SelectionRejected,
            "EmbeddedIcTree.Catalog", new IcFileError(IcFileErrorCode.DanglingReference, new SourceMark(1, 1), slotId)), loader);
        Assert.Same(loader, disclosure);
    }

    /// <summary>Missing summary declarations cannot be replaced by an empty or inferred inventory.</summary>
    [Fact]
    public void MissingSummaryDeclarationsAreRefused()
    {
        const string declaration = "    profile-summaries:\n" +
            "      -\n" +
            "        workflow: \"standard-merge\"\n" +
            "        profile-id: \"nt51923-standard-merge-gen-flash\"\n" +
            "        route-id: \"route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k\"\n" +
            "        selection-id: \"nt51923-standard-merge-gen-flash@nt51923-standard-merge-256k\"\n" +
            "        summary-kind: \"compiled\"";
        IcBuiltInFirmwareSource source = Changed(declaration, string.Empty);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure>.Refused>(
            source.CreateCapabilityDisclosure([], [])).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal("Disclosure.CompleteInventory", refusal.Fact);
        BuiltInFirmwareMetadataItemRefusal item = Assert.Single(refusal.MetadataItems, static item => item.Item == "NT51923");
        Assert.Equal(["Disclosure.ProfileSummaryDeclarations"], item.MissingFacts);
    }

    /// <summary>Omitting one AB member is refused even while the IC retains other summaries and Standard Merge.</summary>
    [Fact]
    public void MissingSingleProfileSummaryIsRefused()
    {
        const string declaration = "      -\n" +
            "        workflow: \"ab-merge\"\n" +
            "        profile-id: \"nt51950-ab-merge-cascade\"\n" +
            "        route-id: \"route-7-nt51950-8-ab-merge-9-2-plus-ic-23-nt51950-ab-cascade-maps\"\n" +
            "        selection-id: \"nt51950-ab-merge-cascade@nt51950-ab-merge-1024k\"\n" +
            "        summary-kind: \"compiled\"\n";
        IcBuiltInFirmwareSource source = Changed(declaration, string.Empty, "ic/nt51950.yaml");

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure>.Refused>(
            source.CreateCapabilityDisclosure([], [])).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal("Disclosure.CompleteInventory", refusal.Fact);
        BuiltInFirmwareMetadataItemRefusal item = Assert.Single(refusal.MetadataItems, static item => item.Item == "NT51950");
        Assert.Equal(["Disclosure.ProfileSummaryDeclarations"], item.MissingFacts);
    }

    /// <summary>Valid but changed summary kinds cannot turn declarations into compiled readiness or vice versa.</summary>
    [Theory]
    [InlineData("ic/nt51923.yaml", "compiled", "declaration", "NT51923",
        "Disclosure.ProfileSummaryDeclarations.Kind")]
    [InlineData("ic/nt51950.yaml", "declaration", "compiled", "NT51950",
        "Disclosure.SummaryCompilation", "Disclosure.ProfileSummaryDeclarations.Kind")]
    [InlineData("ic/nt51950.yaml", "compiled", "declaration", "NT51950",
        "Disclosure.ProfileSummaryDeclarations.Kind", "Disclosure.SummaryCompilation")]
    [InlineData("ic/nt51951.yaml", "compiled", "declaration", "NT51951",
        "Disclosure.ProfileSummaryDeclarations.Kind", "Disclosure.SummaryCompilation")]
    public void ChangedSummaryKindIsRefused(string path, string before, string after, string icId,
        params string[] missingFacts)
    {
        IcBuiltInFirmwareSource source = Changed($"summary-kind: \"{before}\"", $"summary-kind: \"{after}\"", path);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure>.Refused>(
            source.CreateCapabilityDisclosure([], [])).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal("Disclosure.CompleteInventory", refusal.Fact);
        BuiltInFirmwareMetadataItemRefusal item = Assert.Single(refusal.MetadataItems, item => item.Item == icId);
        // Unchanged summaries of the same IC still refuse because this call supplies no catalog product.
        Assert.Equal(missingFacts, item.MissingFacts);
    }

    /// <summary>Neither compiled nor declaration summaries may invent the missing dynamic catalog product.</summary>
    [Theory]
    [InlineData("NT51928")]
    [InlineData("NT51950")]
    public void MissingDynamicSummaryProductIsRefused(string icId)
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);
        IcDisclosureSummaryReference reference = Assert.Single(source.Catalog.Require().Ics.Values
            .SelectMany(static ic => ic.Disclosure).Where(declaration => declaration.IcId == icId)
            .SelectMany(static declaration => declaration.Summaries ?? []),
            static summary => summary.WorkflowId == ExperienceIds.StandardMerge);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CapabilityProfileSummary>.Refused>(
            source.ReadDeclaredSummary(icId, reference, [], [])).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal("Disclosure.SummaryCompilation", refusal.Fact);
    }
}
