namespace NvtFwCombiner.TestSupport;

/// <summary>Expected sibling paths for managed Setup fixtures and filesystem assertions.</summary>
public static class ManagedSetupPaths
{
    /// <summary>Returns the transaction marker beside the installation root.</summary>
    public static string GetTransactionMarkerPath(string managedRoot)
    {
        return NormalizeRoot(managedRoot) + ".managed-setup-transaction.v1.json";
    }

    /// <summary>Returns the staging container beside the installation root.</summary>
    public static string GetStagingContainerPath(string managedRoot)
    {
        return NormalizeRoot(managedRoot) + ".managed-setup-staging";
    }

    private static string NormalizeRoot(string managedRoot)
    {
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(managedRoot));
    }
}
