using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;

namespace NvtFwCombiner.Application.VersionManagement;

/// <summary>Owner-approved non-destructive retention policy for managed application versions.</summary>
public static class VersionRetentionPolicy
{
    /// <summary>The default healthy-version soft retention threshold.</summary>
    public const int DefaultHealthyVersionReminderThreshold = 3;

    /// <summary>Determines whether a successful update should offer retention review.</summary>
    /// <param name="inventory">Post-update inventory.</param>
    /// <param name="updateSucceeded">Whether the triggering update committed successfully.</param>
    /// <returns><see langword="true"/> when review should be offered.</returns>
    public static bool ShouldOfferRetentionReview(ManagedVersionInventory inventory, bool updateSucceeded)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        return updateSucceeded && !ShouldClearRetentionReview(inventory);
    }

    internal static bool ShouldClearRetentionReview(ManagedVersionInventory inventory)
    {
        return inventory.HealthyCount <= DefaultHealthyVersionReminderThreshold;
    }

    /// <summary>Returns no automatic deletions because retention is always user-selected.</summary>
    /// <param name="inventory">Current inventory.</param>
    /// <returns>An empty list.</returns>
    public static IReadOnlyList<ManagedAppVersion> SuggestAutomaticDeletions(ManagedVersionInventory inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        return [];
    }
}
