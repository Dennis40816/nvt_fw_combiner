using NvtFwCombiner.Application.VersionManagement;
using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;

namespace NvtFwCombiner.Application.Tests.VersionManagement;

/// <summary>Tests owner-approved installed-version, prompt, and retention policy.</summary>
public sealed class VersionManagementPolicyTests
{
    /// <summary>The active version cannot be deleted; last-known-good requires an explicit warning.</summary>
    [Fact]
    public void DeleteDecisionProtectsActiveAndWarnsForLastKnownGood()
    {
        ManagedVersionInventory inventory = Inventory(
            Row("0.10.6", ManagedVersionIntegrity.Healthy, isActive: true),
            Row("0.10.5", ManagedVersionIntegrity.Healthy, isLastKnownGood: true),
            Row("0.10.4", ManagedVersionIntegrity.Damaged));

        ManagedVersionDeleteDecision active = VersionManagementPolicy.DecideDelete(
            inventory,
            ManagedAppVersion.Parse("0.10.6"));
        ManagedVersionDeleteDecision lastKnownGood = VersionManagementPolicy.DecideDelete(
            inventory,
            ManagedAppVersion.Parse("0.10.5"));
        ManagedVersionDeleteDecision damaged = VersionManagementPolicy.DecideDelete(
            inventory,
            ManagedAppVersion.Parse("0.10.4"));

        Assert.Equal(ManagedVersionDeleteBlock.ActiveVersion, active.Block);
        Assert.False(active.IsAllowed);
        Assert.True(lastKnownGood.IsAllowed);
        Assert.True(lastKnownGood.RequiresRollbackLossWarning);
        Assert.True(damaged.IsAllowed);
    }

    /// <summary>Only healthy installed versions count toward the soft threshold of three.</summary>
    [Fact]
    public void RetentionReviewCountsOnlyHealthyVersionsAndNeverSelectsDeletion()
    {
        ManagedVersionInventory atThreshold = Inventory(
            Row("1.0.0", ManagedVersionIntegrity.Healthy, isActive: true),
            Row("0.10.6", ManagedVersionIntegrity.Healthy),
            Row("0.10.5", ManagedVersionIntegrity.Healthy),
            Row("0.10.4", ManagedVersionIntegrity.Damaged));
        ManagedVersionInventory aboveThreshold = Inventory(
            Row("1.0.0", ManagedVersionIntegrity.Healthy, isActive: true),
            Row("0.10.6", ManagedVersionIntegrity.Healthy),
            Row("0.10.5", ManagedVersionIntegrity.Healthy),
            Row("0.10.4", ManagedVersionIntegrity.Healthy),
            Row("0.10.3", ManagedVersionIntegrity.Damaged));

        Assert.False(VersionRetentionPolicy.ShouldOfferRetentionReview(atThreshold, updateSucceeded: true));
        Assert.False(VersionRetentionPolicy.ShouldOfferRetentionReview(aboveThreshold, updateSucceeded: false));
        Assert.True(VersionRetentionPolicy.ShouldOfferRetentionReview(aboveThreshold, updateSucceeded: true));
        Assert.Empty(VersionRetentionPolicy.SuggestAutomaticDeletions(aboveThreshold));
    }

    /// <summary>Launcher fences and exact owner admissions retain their deletion protection and rollback warning.</summary>
    [Theory]
    [InlineData(LauncherMutationFenceIssue.Invalid, false, false, false, ManagedVersionDeleteBlock.LauncherActivationPending, false)]
    [InlineData(LauncherMutationFenceIssue.Unavailable, false, false, false, ManagedVersionDeleteBlock.LauncherActivationPending, false)]
    [InlineData(LauncherMutationFenceIssue.None, true, false, false, ManagedVersionDeleteBlock.LauncherActivationPending, false)]
    [InlineData(LauncherMutationFenceIssue.None, false, true, false, ManagedVersionDeleteBlock.LauncherOwner, false)]
    [InlineData(LauncherMutationFenceIssue.None, false, false, true, ManagedVersionDeleteBlock.LauncherOwner, false)]
    [InlineData(LauncherMutationFenceIssue.None, false, false, false, ManagedVersionDeleteBlock.None, true)]
    public void DeleteDecisionPreservesLauncherProtection(
        LauncherMutationFenceIssue issue,
        bool hasPendingActivation,
        bool isActiveOwner,
        bool isPendingOwner,
        ManagedVersionDeleteBlock expectedBlock,
        bool expectedWarning)
    {
        ManagedVersionAdmission admission = new(ManagedAppVersion.Parse("0.10.5"), "identity-0.10.5", new string('a', 64));
        ManagedVersionInventory inventory = Inventory(Row("0.10.5", ManagedVersionIntegrity.Healthy));
        LauncherMutationProtection protection = new(
            issue, hasPendingActivation, isActiveOwner ? admission : null, admission,
            isPendingOwner ? [admission] : []);

        ManagedVersionDeleteDecision decision = VersionManagementPolicy.DecideDelete(
            inventory, admission.Version, protection, admission);

        Assert.Equal(expectedBlock, decision.Block);
        Assert.Equal(expectedWarning, decision.RequiresRollbackLossWarning);
    }

    private static ManagedVersionInventory Inventory(params InstalledVersionSnapshot[] versions)
    {
        return ManagedVersionInventory.Create(versions);
    }

    private static InstalledVersionSnapshot Row(
        string version,
        ManagedVersionIntegrity integrity,
        bool isActive = false,
        bool isLastKnownGood = false)
    {
        return new(
            ManagedAppVersion.Parse(version),
            $"identity-{version}",
            integrity,
            integrity == ManagedVersionIntegrity.Healthy ? null : ManagedVersionDamageReason.ManifestMismatch,
            isActive,
            isLastKnownGood);
    }
}
