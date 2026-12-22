using UpdateSourceRegistryEntryStatus = Nvt.Core.Launcher.Integration.UpdateSourceRegistryEntryStatus;
using UpdateSourceRegistryLoadIssue = Nvt.Core.Launcher.Integration.UpdateSourceRegistryLoadIssue;
using UpdateSourceRegistryIssue = Nvt.Core.Launcher.Integration.UpdateSourceRegistryIssue;
using VersionEnvironmentSelfTestAttempt = Nvt.Core.Launcher.Integration.VersionEnvironmentSelfTestAttempt;
using VersionEnvironmentSelfTestResult = Nvt.Core.Launcher.Integration.VersionEnvironmentSelfTestResult;
using CommunityToolkit.Mvvm.Input;
using ManagedVersionInstallIssue = Nvt.Core.Launcher.Contracts.ManagedVersionInstallIssue;
using UpdateCatalogLoadIssue = Nvt.Core.Launcher.Integration.UpdateCatalogLoadIssue;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class SettingsViewModel
{
    [RelayCommand]
    private async Task RunVersionSelfTestAsync(CancellationToken cancellationToken)
    {
        if (_versionManagement is null)
        {
            return;
        }

        using WindowOperationRegistration windowOperation = BeginWindowOperation();
        IsVersionBusy = true;
        IsVersionSelfTestRunning = true;
        IsSourceChecking = true;
        VersionOperationStatus = _textProvider().Get("SelfTestRunning");
        try
        {
            VersionEnvironmentSelfTestResult result = await Task.Run(
                () => _versionManagement.RunEnvironmentSelfTestAsync(cancellationToken).AsTask(), cancellationToken);
            if (!await WaitForWindowPublicationAsync(cancellationToken))
            {
                return;
            }
            VersionOperationStatus = FormatEnvironmentSelfTestResult(result);
        }
        finally
        {
            if (MayPublishWindow)
            {
                IsSourceChecking = false;
                IsVersionSelfTestRunning = false;
                IsVersionBusy = false;
            }
        }
    }

    private string FormatEnvironmentSelfTestResult(VersionEnvironmentSelfTestResult result)
    {
        ShellTextResources text = _textProvider();
        string replicas = FormatRegistryReplicaHealth(result);
        string? failure = result.RegistryIssue != UpdateSourceRegistryLoadIssue.None
            ? FormatRegistrySelfTestIssue(result.RegistryIssue)
            : result.AuthorityIssue != UpdateSourceRegistryIssue.None
                ? FormatRegistryAuthorityIssue(result.AuthorityIssue)
                : null;
        if (failure is not null)
        {
            return text.Format("SelfTestFailure", string.Join(" · ", new[] { failure, replicas }
                .Where(static value => value.Length > 0)));
        }

        int verified = result.Attempts.Count(static attempt => attempt.IsVerified);
        string status = !result.IsSuccess ? text.Get("SelfTestFailed")
            : verified != result.Attempts.Count ? text.Get("SelfTestNeedsAttention")
            : text.Get("SelfTestPassed");
        string count = $"{verified}/{result.Attempts.Count}";
        string summary = text.Format("SelfTestVerifiedSources", status, count);
        string attempts = string.Join(" · ", result.Attempts.Select(FormatEnvironmentSelfTestAttempt));
        string suffix = string.Join(" · ", new[] { replicas, attempts }.Where(static value => value.Length > 0));
        return !result.IsSuccess || verified != result.Attempts.Count
            ? text.Format("SelfTestResultNeedsAttention", status, count, suffix)
            : suffix.Length == 0 ? summary : $"{summary} {suffix}";
    }

    private string FormatRegistryReplicaHealth(VersionEnvironmentSelfTestResult result)
    {
        ShellTextResources text = _textProvider();
        long? selectedRevision = result.Replicas.SingleOrDefault(static replica => replica.IsSelected)
            ?.RegistryRevision;
        return string.Join(
            " · ",
            result.Replicas.Select(replica =>
            {
                string role = replica.Position != 1
                    ? text.Format("SelfTestBackup", replica.Position - 1)
                    : text.Get("SelfTestPrimary");
                return replica.Issue != UpdateSourceRegistryLoadIssue.None
                    ? $"{role}: {FormatRegistrySelfTestIssue(replica.Issue)}"
                    : result.AcceptedRegistryRevision is { } accepted &&
                      replica.RegistryRevision < accepted
                    ? text.Format("SelfTestOutdatedRevision", role, replica.RegistryRevision, accepted)
                    : replica.IsSelected
                    ? text.Format("SelfTestSelectedRevision", role, replica.RegistryRevision)
                    : replica.RegistryRevision == selectedRevision
                    ? text.Format("SelfTestSynchronizedRevision", role, replica.RegistryRevision)
                    : text.Format("SelfTestStaleRevision", role, replica.RegistryRevision);
            }));
    }

    private string FormatEnvironmentSelfTestAttempt(VersionEnvironmentSelfTestAttempt attempt)
    {
        ShellTextResources text = _textProvider();
        string role = attempt.Status == UpdateSourceRegistryEntryStatus.Latest
            ? text.Get("SelfTestLatest")
            : text.Get("AvailableLabel");
        string detail = attempt.IsVerified
            ? text.Format("SelfTestVerifiedVersion", attempt.NewestVersion)
            : attempt.CatalogIssue != UpdateCatalogLoadIssue.None
                ? FormatCatalogSelfTestIssue(attempt.CatalogIssue)
                : FormatPackageSelfTestIssue(attempt.PackageIssue!.Value);
        return text.Format("SelfTestAttempt", role, detail);
    }

    private string FormatRegistrySelfTestIssue(UpdateSourceRegistryLoadIssue issue)
    {
        ShellTextResources text = _textProvider();
        return issue switch
        {
            UpdateSourceRegistryLoadIssue.None => text.Get("SelfTestRegistryNone"),
            UpdateSourceRegistryLoadIssue.NotConfigured => text.Get("SelfTestRegistryNotConfigured"),
            UpdateSourceRegistryLoadIssue.RegistryMissing => text.Get("SelfTestRegistryMissing"),
            UpdateSourceRegistryLoadIssue.RegistryUnavailable => text.Get("SelfTestRegistryUnavailable"),
            UpdateSourceRegistryLoadIssue.PermissionDenied => text.Get("SelfTestRegistryPermissionDenied"),
            UpdateSourceRegistryLoadIssue.AuthenticationRequired => text.Get("SelfTestRegistryAuthenticationRequired"),
            UpdateSourceRegistryLoadIssue.RegistryTimedOut => text.Get("SelfTestRegistryTimedOut"),
            UpdateSourceRegistryLoadIssue.UnsafeLocator => text.Get("SelfTestRegistryUnsafeLocator"),
            UpdateSourceRegistryLoadIssue.RegistryTooLarge => text.Get("SelfTestRegistryTooLarge"),
            UpdateSourceRegistryLoadIssue.InvalidManifest => text.Get("SelfTestRegistryInvalidManifest"),
            UpdateSourceRegistryLoadIssue.UnstableRead => text.Get("SelfTestRegistryUnstableRead"),
            UpdateSourceRegistryLoadIssue.ReplicaConflict => text.Get("SelfTestRegistryReplicaConflict"),
            _ => throw new ArgumentOutOfRangeException(nameof(issue)),
        };
    }

    private string FormatRegistryAuthorityIssue(UpdateSourceRegistryIssue issue)
    {
        ShellTextResources text = _textProvider();
        return issue switch
        {
            UpdateSourceRegistryIssue.None => text.Get("SelfTestAuthorityNone"),
            UpdateSourceRegistryIssue.NotConfigured => text.Get("SelfTestAuthorityNotConfigured"),
            UpdateSourceRegistryIssue.Unavailable => text.Get("SelfTestAuthorityUnavailable"),
            UpdateSourceRegistryIssue.PermissionDenied => text.Get("SelfTestAuthorityPermissionDenied"),
            UpdateSourceRegistryIssue.AuthenticationRequired => text.Get("SelfTestAuthorityAuthenticationRequired"),
            UpdateSourceRegistryIssue.TimedOut => text.Get("SelfTestAuthorityTimedOut"),
            UpdateSourceRegistryIssue.Invalid => text.Get("SelfTestAuthorityInvalid"),
            UpdateSourceRegistryIssue.RevisionRollback => text.Get("SelfTestAuthorityRevisionRollback"),
            UpdateSourceRegistryIssue.RevisionConflict => text.Get("SelfTestAuthorityRevisionConflict"),
            UpdateSourceRegistryIssue.StateUnavailable => text.Get("SelfTestAuthorityStateUnavailable"),
            UpdateSourceRegistryIssue.CandidatesExhausted => text.Get("SelfTestAuthorityCandidatesExhausted"),
            UpdateSourceRegistryIssue.RegistryChanged => text.Get("SelfTestAuthorityRegistryChanged"),
            UpdateSourceRegistryIssue.Superseded => text.Get("SelfTestAuthoritySuperseded"),
            UpdateSourceRegistryIssue.CurrentSourceDeprecated => text.Get("SelfTestAuthorityCurrentSourceDeprecated"),
            _ => throw new ArgumentOutOfRangeException(nameof(issue), issue, null),
        };
    }

    private string FormatCatalogSelfTestIssue(UpdateCatalogLoadIssue issue)
    {
        ShellTextResources text = _textProvider();
        return issue switch
        {
            UpdateCatalogLoadIssue.None => text.Get("SelfTestCatalogNone"),
            UpdateCatalogLoadIssue.SourceMissing => text.Get("SelfTestCatalogSourceMissing"),
            UpdateCatalogLoadIssue.SourceUnavailable => text.Get("SelfTestCatalogSourceUnavailable"),
            UpdateCatalogLoadIssue.PermissionDenied => text.Get("SelfTestCatalogPermissionDenied"),
            UpdateCatalogLoadIssue.UnsafeSource => text.Get("SelfTestCatalogUnsafeSource"),
            UpdateCatalogLoadIssue.CatalogTooLarge => text.Get("SelfTestCatalogTooLarge"),
            UpdateCatalogLoadIssue.InvalidManifest => text.Get("SelfTestCatalogInvalidManifest"),
            UpdateCatalogLoadIssue.UnstableRead => text.Get("SelfTestCatalogUnstableRead"),
            _ => throw new ArgumentOutOfRangeException(nameof(issue)),
        };
    }

    private string FormatPackageSelfTestIssue(ManagedVersionInstallIssue issue)
    {
        ShellTextResources text = _textProvider();
        return issue switch
        {
            ManagedVersionInstallIssue.None => text.Get("SelfTestPackageNone"),
            ManagedVersionInstallIssue.PackageUnavailable => text.Get("SelfTestPackageUnavailable"),
            ManagedVersionInstallIssue.PackageMismatch => text.Get("SelfTestPackageMismatch"),
            ManagedVersionInstallIssue.UnsafeArchive => text.Get("SelfTestPackageUnsafeArchive"),
            ManagedVersionInstallIssue.InvalidPayload => text.Get("SelfTestPackageInvalidPayload"),
            ManagedVersionInstallIssue.IdentityConflict => text.Get("SelfTestPackageIdentityConflict"),
            ManagedVersionInstallIssue.PromotionFailed => text.Get("SelfTestPackagePromotionFailed"),
            ManagedVersionInstallIssue.CleanupIncomplete => text.Get("SelfTestPackageCleanupIncomplete"),
            ManagedVersionInstallIssue.StateUnavailable => text.Get("SelfTestPackageStateUnavailable"),
            _ => throw new ArgumentOutOfRangeException(nameof(issue)),
        };
    }
}
