// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks newly declared facts against the independently loaded current product owners.</summary>
public sealed partial class IcMetadataOwnerFactTests(IcMetadataComparisonFixture fixture) : IClassFixture<IcMetadataComparisonFixture>
{
    /// <summary>Every policy component and variant equals the current product policy.</summary>
    [Fact]
    public void AllSixFormatVariantsEqualTheirProductOwner()
    {
        FirmwareFamilyResolutionDefinition product = fixture.Families["nt51950-ab-merge/families/nt51950-ab-merge.json"];
        FirmwareAbFormatPolicy expected = Assert.IsType<FirmwareAbFormatPolicy>(product.AbFormatPolicy);
        IcLayout layout = fixture.Catalog.Ics["ic/nt51950.yaml"].Layouts["nt51950-ab-merge-1024k-ab-merge-banks"];

        FirmwareAbFormatPolicy actual = Assert.Single(IcMetadataProjector.Project(layout).FormatPolicies);

        Assert.Equal((expected.ScopeId, expected.CommonFormatId, expected.CommonDisplayName),
            (actual.ScopeId, actual.CommonFormatId, actual.CommonDisplayName));
        Assert.Equal(expected.Formats.Select(FormatValue), actual.Formats.Select(FormatValue));
        Assert.Equal(expected.Variants.Select(static variant => (variant.MemberId, variant.FormatId, variant.MapId)),
            actual.Variants.Select(static variant => (variant.MemberId, variant.FormatId, variant.MapId)));
        Assert.Equal((expected.PrimaryBindings.TpAStructureId, expected.PrimaryBindings.TpBStructureId,
                expected.PrimaryBindings.FieldId, expected.PrimaryBindings.RelationId),
            (actual.PrimaryBindings.TpAStructureId, actual.PrimaryBindings.TpBStructureId,
                actual.PrimaryBindings.FieldId, actual.PrimaryBindings.RelationId));
        actual.ValidateFamily(product);
    }

    /// <summary>Explicit view owners are pinned independently of IC filenames or family inference.</summary>
    public static TheoryData<string, string> ViewOwners()
    {
        TheoryData<string, string> rows = [];
        rows.Add("ic/nt51917.yaml", "nt51917-nt51927-shared-facts/families/nt51927.json");
        rows.Add("ic/nt51927.yaml", "nt51917-nt51927-shared-facts/families/nt51927.json");
        rows.Add("ic/nt51923.yaml", "nt51923-nt51926-shared-facts/families/nt51923-nt51926.json");
        rows.Add("ic/nt51926.yaml", "nt51923-nt51926-shared-facts/families/nt51923-nt51926.json");
        rows.Add("ic/nt51928.yaml", "nt51928-standard-merge/families/nt51927-nt51928-v1.5.json");
        rows.Add("ic/nt51929.yaml", "nt51919-nt51929-nt51932-shared-facts/families/nt51929-nt51932.json");
        rows.Add("ic/nt51950.yaml", "nt51950-nt51951-standard-merge/families/nt51950-nt51951-dp-perspective.json");
        rows.Add("ic/nt51951.yaml", "nt51950-nt51951-standard-merge/families/nt51950-nt51951-dp-perspective.json");
        return rows;
    }

    /// <summary>Views retain members, capacity, complete targets, evidence, and manifest-declared source identity.</summary>
    [Theory]
    [MemberData(nameof(ViewOwners))]
    public void FullImageViewFactsEqualTheirExactProductOwner(string file, string ownerPath)
    {
        FirmwareFamilyResolutionDefinition owner = IcMetadataProjectionComparisonTests.LoadFamily(ownerPath);
        IReadOnlyList<FirmwareFullImageMetadataView> views = Assert.IsType<IReadOnlyList<FirmwareFullImageMetadataView>>(owner.FullImageMetadataViews, exactMatch: false);
        IcFacts ic = fixture.Catalog.Ics[file];
        string[] expectedIds = [.. views.Where(view => view.MemberIds.Any(ic.IcIds.Contains))
            .Select(static view => view.ViewId).Order(StringComparer.Ordinal)];

        Assert.Equal(expectedIds, ic.ReadViews.Values.Select(static view => view.Id).Order(StringComparer.Ordinal));
        Assert.All(ic.ReadViews.Values, declaration => AssertView(owner, views, declaration, ownerPath));
    }

    /// <summary>Thirteen inspection views and two geometry discriminators retain their separate roles.</summary>
    [Fact]
    public void DeliberatelyEmptyMetadataViewsRemainDeclared()
    {
        IcReadView[] views = [.. fixture.Catalog.Ics.Values.SelectMany(static ic => ic.ReadViews.Values)];

        Assert.Equal(12, views.Length);
        Assert.Equal(4, views.Count(static view => view.MetadataBindings.IsEmpty));
        Assert.All(fixture.Catalog.Ics["ic/nt51928.yaml"].ReadViews.Values, static view => Assert.Empty(view.MetadataBindings));
        Assert.Equal(["nt51925-standard-merge-256k", "nt51925-standard-merge-fw2-256k"],
            fixture.Catalog.Ics["ic/nt51925.yaml"].ReadViews.Keys.Order(StringComparer.Ordinal));
    }

    private static void AssertView(FirmwareFamilyResolutionDefinition owner, IReadOnlyList<FirmwareFullImageMetadataView> views,
        IcReadView actual, string ownerPath)
    {
        FirmwareFullImageMetadataView expected = Assert.Single(views, view => view.ViewId == actual.Id);
        Assert.Equal(owner.FamilyId, Assert.IsType<IcMetadataViewSource>(actual.Source).FamilyId);
        Assert.Equal(owner.FamilyVersion, Assert.IsType<IcMetadataViewSource>(actual.Source).FamilyVersion);
        Assert.Equal(SourceHash(ownerPath), Assert.IsType<IcMetadataViewSource>(actual.Source).ContentHash);
        Assert.Equal(expected.ImageMap.MapId, actual.MapId);
        Assert.Equal(expected.ImageMap.CapacityBytes, actual.CapacityBytes);
        Assert.Equal(expected.MemberIds, actual.Members.Order(StringComparer.Ordinal));
        Assert.Equal(expected.EvidenceRefs, actual.EvidenceRefs.Order(StringComparer.Ordinal));
        Assert.Equal(expected.MetadataBindings.Select(static binding => binding.BindingId).Order(StringComparer.Ordinal),
            actual.MetadataBindings.Select(static binding => binding.Id).Order(StringComparer.Ordinal));
        Assert.All(actual.MetadataBindings, binding =>
        {
            FirmwareFullImageMetadataBinding target = Assert.Single(expected.MetadataBindings, candidate => candidate.BindingId == binding.Id);
            Assert.Equal(target.Structure.StructureId, binding.StructureId);
            Assert.Equal(target.EvidenceRefs, binding.EvidenceRefs.Order(StringComparer.Ordinal));
            Assert.Equal(target.TargetReferences.OrderBy(static reference => reference.Kind).ThenBy(static reference => reference.TargetId, StringComparer.Ordinal),
                binding.Targets.OrderBy(static reference => reference.Kind).ThenBy(static reference => reference.TargetId, StringComparer.Ordinal));
        });
    }

    private static string SourceHash(string ownerPath)
    {
        string bundle = ownerPath.Split('/')[0];
        using FileStream stream = File.OpenRead(RepositoryPaths.FromRepositoryRoot("profiles", "built-in", bundle, "profile-bundle.json"));
        using JsonDocument manifest = JsonDocument.Parse(stream);
        JsonElement entry = Assert.Single(manifest.RootElement.GetProperty("entries").EnumerateArray(),
            entry => entry.GetProperty("path").GetString() == ownerPath[(bundle.Length + 1)..]);
        return entry.GetProperty("contentHash").GetString() ?? throw new InvalidDataException("Source hash is required.");
    }

    private static (string UniqueId, string DisplayName, string Values) FormatValue(FirmwareAbFormatDefinition format)
    {
        byte[] values = [.. format.DefaultRecognitionValues];
        return (format.UniqueId, format.DisplayName, Convert.ToHexString(values));
    }
}
