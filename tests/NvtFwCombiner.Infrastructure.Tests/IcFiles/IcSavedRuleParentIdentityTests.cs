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
        // The layouts take their records from a part file, so the IC value moves in both files.
        string[] paths = path == "ic/nt51950.yaml" ? [path, "parts/nt51950.facts.yaml"] : [path];
        foreach (string target in paths)
        {
            IcFileSource file = capture.Files.First(candidate => candidate.Path == target);
            string changed = file.Text.Replace(before, after, StringComparison.Ordinal);
            // Move the three-byte version range's end and its adjacent flash boundary together.
            changed = path == "ic/nt51950.yaml"
                ? changed.Replace("\"0x5019\"", "\"0x501A\"", StringComparison.Ordinal)
                : changed;
            Assert.NotEqual(file.Text, changed);
            resources.ReplaceAndResealTree(target, changed);
        }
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
        resources.ReplaceAndResealTree(file.Path,
            file.Text.Replace("\"0x5016\"", "\"0x5017\"", StringComparison.Ordinal));
        IcBuiltInFirmwareSource source = new(resources.Source());

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused>(source.Catalog).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.SelectionRejected, refusal.Kind);
        Assert.Equal("EmbeddedIcTree.Catalog", refusal.Fact);
        IcFileError error = Assert.IsType<IcFileError>(refusal.IcError);
        Assert.Equal(IcFileErrorCode.RegionPartitionDiscontinuity, error.Code);
        Assert.Equal("range-from.adjacent", error.Subject);
        // The boundary record that no longer matches is the one the layouts share.
        Assert.Equal("parts/nt51950.facts.yaml", error.SourcePath);
        Assert.Equal(refusal, Assert.IsType<BuiltInFirmwareSourceResult<
            ImmutableDictionary<string, SavedRuleV2GeneralMergeAdmissionContext>>.Refused>(
            source.ReadGeneralMergeSavedRuleParents()).Refusal);
    }
}
