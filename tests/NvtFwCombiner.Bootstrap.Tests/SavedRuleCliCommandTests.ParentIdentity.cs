// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Pins the IC parent profile that Customized Merge admission uses.</summary>
public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>A silent change to the parent profile id fails independently of round trips.</summary>
    [Theory]
    [InlineData("NT51950", "nt51950-customized-merge-logical-candidate")]
    [InlineData("NT51951", "nt51951-customized-merge-logical-candidate")]
    public void GeneralMergeParentProfileMatchesIndependentDeclarationPins(string icId, string profileId)
    {
        ArgumentNullException.ThrowIfNull(icId);
        IcBuiltInFirmwareSource source = Assert.IsType<IcBuiltInFirmwareSource>(
            CompositionHostServices.CreateBuiltInFirmwareSource());

        Assert.Equal(profileId, source.ReadGeneralMergeSavedRuleParents().Require()[icId].ProfileId);
    }
}
