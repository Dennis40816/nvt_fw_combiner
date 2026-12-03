// Copyright (c) 2026. All rights reserved.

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
        IcTreeResourceFixture resources = new();
        IcBuiltInFirmwareSource original = new(resources.Source());
        SavedRuleParentIdentity parent = original.ReadGeneralMergeSavedRuleParents().Require()["NT51950"].ParentBinding;
        BuiltInIcTreeCapture capture = IcTreeResourceFixture.Success(original.Capture);
        IcFileSource file = capture.Files.First(candidate => candidate.Path == path);
        string changed = file.Text.Replace(before, after, StringComparison.Ordinal);
        Assert.NotEqual(file.Text, changed);
        resources.ReplaceAndResealTree(path, changed);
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
}
