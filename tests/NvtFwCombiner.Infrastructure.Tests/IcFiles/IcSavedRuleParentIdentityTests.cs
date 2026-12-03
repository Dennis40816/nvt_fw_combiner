// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Checks the admitted tree identity used by IC Saved Rule parents.</summary>
public sealed class IcSavedRuleParentIdentityTests
{
    /// <summary>Catalog content omitted from UnitH3 still invalidates the saved parent.</summary>
    [Theory]
    [InlineData("catalog/routes-nt51950-part1.yaml", "profile-version: \"0.1.0\"", "profile-version: \"0.1.1\"")]
    [InlineData("ic/nt51950.yaml", "\"0x5016\"", "\"0x5017\"")]
    public void CoveredIcContentChangesTheParent(string path, string before, string after)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        IcTreeResourceFixture resources = new();
        IcBuiltInFirmwareSource original = new(resources.Source());
        SavedRuleParentIdentity parent = original.ReadGeneralMergeSavedRuleParents().Require()["NT51950"].ParentBinding;
        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(original.Capture);
        IcFileSource file = capture.Files.First(candidate => candidate.Path == path);
        string changed = file.Text.Replace(before, after, StringComparison.Ordinal);
        // Move the three-byte version range's end and its adjacent flash boundary together.
        changed = path == "ic/nt51950.yaml"
            ? changed.Replace("\"0x5019\"", "\"0x501A\"", StringComparison.Ordinal)
            : changed;
        Assert.NotEqual(file.Text, changed);
        ReplaceCoveredContent(resources, capture, path, changed);
        IcBuiltInFirmwareSource updated = new(resources.Source());

        SavedRuleParentIdentity current = updated.ReadGeneralMergeSavedRuleParents().Require()["NT51950"].ParentBinding;
        BuiltInIcTreeCapture updatedCapture = IcTreeResourceFixture.Success(updated.Capture);

        Assert.Equal(capture.Identity.TreeDigest, parent.BundleContentHash);
        Assert.Equal(updatedCapture.Identity.TreeDigest, current.BundleContentHash);
        Assert.Equal(current.BundleContentHash, current.ProfileContentHash);
        Assert.Equal(current.BundleContentHash, current.FamilyContentHash);
        Assert.NotEqual(parent.BundleContentHash, current.BundleContentHash);
        Assert.False(new SavedRuleParentTrust(current, []).Matches(parent));
    }

    /// <summary>A resealed version move without its adjacent boundary remains an invalid catalog.</summary>
    [Fact]
    public void VersionMoveWithoutAdjacentBoundaryIsRejectedBeforeParentIdentity()
    {
        IcTreeResourceFixture resources = new();
        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(resources.Source().Capture());
        IcFileSource file = Assert.Single(capture.Files, static candidate => candidate.Path == "ic/nt51950.yaml");
        ReplaceCoveredContent(resources, capture, file.Path,
            file.Text.Replace("\"0x5016\"", "\"0x5017\"", StringComparison.Ordinal));
        IcBuiltInFirmwareSource source = new(resources.Source());

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused>(source.Catalog).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.SelectionRejected, refusal.Kind);
        Assert.Equal("EmbeddedIcTree.Catalog", refusal.Fact);
        IcFileError error = Assert.IsType<IcFileError>(refusal.IcError);
        Assert.Equal(IcFileErrorCode.RegionPartitionDiscontinuity, error.Code);
        Assert.Equal("range-from.adjacent", error.Subject);
        Assert.Equal(file.Path, error.SourcePath);
        Assert.Equal(refusal, Assert.IsType<BuiltInFirmwareSourceResult<
            ImmutableDictionary<string, SavedRuleV2GeneralMergeAdmissionContext>>.Refused>(
            source.ReadGeneralMergeSavedRuleParents()).Refusal);
    }

    private static void ReplaceCoveredContent(IcTreeResourceFixture resources,
        BuiltInIcTreeCapture capture, string path, string text)
    {
        if (path == "ic/nt51950.yaml")
        {
            // Included regions share this version position; leave only the caller's local boundary choice.
            IcFileSource part = Assert.Single(capture.Files,
                static candidate => candidate.Path == "parts/nt51950.facts.yaml");
            string changed = part.Text.Replace("\"0x5016\"", "\"0x5017\"", StringComparison.Ordinal)
                .Replace("\"0x5019\"", "\"0x501A\"", StringComparison.Ordinal);
            resources.ReplaceAndResealTree(part.Path, changed);
        }

        resources.ReplaceAndResealTree(path, text);
    }
}
