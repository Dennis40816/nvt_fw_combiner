using NvtFwCombiner.Application.VersionManagement;
using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;

namespace NvtFwCombiner.Application.Tests.VersionManagement;

/// <summary>Tests owner-approved installed-version, prompt, and retention policy.</summary>
public sealed class VersionManagementPolicyTests
{
    private static readonly ManagedVersionInventory BelowThreshold = ManagedVersionInventory.Create([
        Row("1.0.0", ManagedVersionIntegrity.Healthy, isActive: true),
        Row("0.10.6", ManagedVersionIntegrity.Healthy)]);

    private static readonly ManagedVersionInventory AtThreshold = ManagedVersionInventory.Create([
        .. BelowThreshold.Versions,
        Row("0.10.5", ManagedVersionIntegrity.Healthy),
        Row("0.10.4", ManagedVersionIntegrity.Damaged)]);

    private static readonly ManagedVersionInventory AboveThreshold = ManagedVersionInventory.Create([
        .. BelowThreshold.Versions,
        Row("0.10.5", ManagedVersionIntegrity.Healthy),
        Row("0.10.4", ManagedVersionIntegrity.Healthy),
        Row("0.10.3", ManagedVersionIntegrity.Damaged)]);

    /// <summary>The active version cannot be deleted; last-known-good requires an explicit warning.</summary>
    [Fact]
    public void DeleteDecisionProtectsActiveAndWarnsForLastKnownGood()
    {
        ManagedVersionInventory inventory = ManagedVersionInventory.Create([
            Row("0.10.6", ManagedVersionIntegrity.Healthy, isActive: true),
            Row("0.10.5", ManagedVersionIntegrity.Healthy, isLastKnownGood: true),
            Row("0.10.4", ManagedVersionIntegrity.Damaged)]);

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
        Assert.False(VersionRetentionPolicy.ShouldOfferRetentionReview(AtThreshold, updateSucceeded: true));
        Assert.False(VersionRetentionPolicy.ShouldOfferRetentionReview(AboveThreshold, updateSucceeded: false));
        Assert.True(VersionRetentionPolicy.ShouldOfferRetentionReview(AboveThreshold, updateSucceeded: true));
        Assert.Empty(VersionRetentionPolicy.SuggestAutomaticDeletions(AboveThreshold));
    }

    /// <summary>A failed update cannot offer a review or clear one still due above the healthy threshold.</summary>
    [Fact]
    public void RetentionAdapterSeparatesUpdateSuccessFromClearingAnExistingReminder()
    {
        var retention = new NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceDependencies.Retention();

        Assert.True(retention.ShouldClearRetentionReview(BelowThreshold));
        Assert.False(retention.ShouldOfferRetentionReview(AtThreshold, updateSucceeded: true));
        Assert.True(retention.ShouldClearRetentionReview(AtThreshold));
        Assert.False(retention.ShouldOfferRetentionReview(AboveThreshold, updateSucceeded: false));
        Assert.False(retention.ShouldClearRetentionReview(AboveThreshold));
        Assert.True(retention.ShouldOfferRetentionReview(AboveThreshold, updateSucceeded: true));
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
        ManagedVersionInventory inventory = ManagedVersionInventory.Create([Row("0.10.5", ManagedVersionIntegrity.Healthy)]);
        LauncherMutationProtection protection = new(
            issue, hasPendingActivation, isActiveOwner ? admission : null, admission,
            isPendingOwner ? [admission] : []);

        ManagedVersionDeleteDecision decision = VersionManagementPolicy.DecideDelete(
            inventory, admission.Version, protection, admission);

        Assert.Equal(expectedBlock, decision.Block);
        Assert.Equal(expectedWarning, decision.RequiresRollbackLossWarning);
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
