using NvtFwCombiner.Application.VersionManagement;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;
using ManagedVersionInstallIssue = Nvt.Core.Launcher.Contracts.ManagedVersionInstallIssue;
using UpdateCatalogLoadIssue = Nvt.Core.Launcher.Integration.UpdateCatalogLoadIssue;

namespace NvtFwCombiner.TestSupport;

/// <summary>Identical Application results for the CLI and Settings adapter contracts.</summary>
public static class VersionSelfTestCases
{
    private static readonly UpdateSourceRegistryReplicaObservation MissingPrimary =
        new(1, UpdateSourceRegistryLoadIssue.RegistryMissing, null, IsSelected: false);
    private static readonly UpdateSourceRegistryReplicaObservation SelectedBackup =
        new(2, UpdateSourceRegistryLoadIssue.None, 8, IsSelected: true);
    private static readonly VersionEnvironmentSelfTestAttempt UnavailableLatest =
        new("private-latest", UpdateSourceRegistryEntryStatus.Latest, UpdateCatalogLoadIssue.SourceUnavailable, null, null, false);

    /// <summary>The primary and backup both failed before authority could be checked.</summary>
    public static VersionEnvironmentSelfTestResult MissingRegistry => new(UpdateSourceRegistryLoadIssue.RegistryMissing, [],
        [MissingPrimary, new(2, UpdateSourceRegistryLoadIssue.RegistryTimedOut, null, IsSelected: false)]);

    /// <summary>Reading the backup succeeded but the durable authority could not be read.</summary>
    public static VersionEnvironmentSelfTestResult StateUnavailable => new(UpdateSourceRegistryLoadIssue.None, [],
        [MissingPrimary, SelectedBackup], UpdateSourceRegistryIssue.StateUnavailable);

    /// <summary>The backup is older than the last accepted publication.</summary>
    public static VersionEnvironmentSelfTestResult Rollback => new(UpdateSourceRegistryLoadIssue.None, [],
        [MissingPrimary, SelectedBackup with { RegistryRevision = 7 }], UpdateSourceRegistryIssue.RevisionRollback,
        acceptedRegistryRevision: 8);

    /// <summary>No automatic source passed admission.</summary>
    public static VersionEnvironmentSelfTestResult Unverified => new(UpdateSourceRegistryLoadIssue.None,
        [UnavailableLatest], [MissingPrimary, SelectedBackup], acceptedRegistryRevision: 8);

    /// <summary>Only the available source on the selected backup passed admission.</summary>
    public static VersionEnvironmentSelfTestResult Partial => new(UpdateSourceRegistryLoadIssue.None,
        [UnavailableLatest, new("private-fallback", UpdateSourceRegistryEntryStatus.Available,
            UpdateCatalogLoadIssue.None, ManagedVersionInstallIssue.None, ManagedAppVersion.Parse("0.10.6"), true)],
        [MissingPrimary, SelectedBackup], acceptedRegistryRevision: 8);
}
