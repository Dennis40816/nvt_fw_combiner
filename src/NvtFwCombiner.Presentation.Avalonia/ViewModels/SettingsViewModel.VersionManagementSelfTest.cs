using UpdateSourceRegistryEntryStatus = Nvt.Core.Launcher.Integration.UpdateSourceRegistryEntryStatus;
using UpdateSourceRegistryLoadIssue = Nvt.Core.Launcher.Integration.UpdateSourceRegistryLoadIssue;
using UpdateSourceRegistryIssue = Nvt.Core.Launcher.Integration.UpdateSourceRegistryIssue;
using VersionEnvironmentSelfTestAttempt = Nvt.Core.Launcher.Integration.VersionEnvironmentSelfTestAttempt;
using VersionEnvironmentSelfTestResult = Nvt.Core.Launcher.Integration.VersionEnvironmentSelfTestResult;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.VersionManagement;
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

        EnvironmentSelfTestSummary verification = new(result);
        string status = !result.IsSuccess ? text.Get("SelfTestFailed")
            : verification.NeedsAttention ? text.Get("SelfTestNeedsAttention")
            : text.Get("SelfTestPassed");
        string count = verification.VerifiedSources;
        string summary = text.Format("SelfTestVerifiedSources", status, count);
        string attempts = string.Join(" · ", result.Attempts.Select(FormatEnvironmentSelfTestAttempt));
        string suffix = string.Join(" · ", new[] { replicas, attempts }.Where(static value => value.Length > 0));
        return verification.NeedsAttention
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

    // The resource key is "SelfTest", the group and the member; a member that already starts
    // with the group does not repeat it.
    internal static string SelfTestIssueKey(string group, Enum issue)
    {
        string name = issue.ToString();
        return "SelfTest" + (name.StartsWith(group, StringComparison.Ordinal) ? name : group + name);
    }

    private string FindSelfTestIssue(string group, Enum issue)
    {
        return _textProvider().Find(SelfTestIssueKey(group, issue))
            ?? throw new ArgumentOutOfRangeException(nameof(issue), issue, null);
    }

    private string FormatRegistrySelfTestIssue(UpdateSourceRegistryLoadIssue issue)
    {
        return FindSelfTestIssue("Registry", issue);
    }

    private string FormatRegistryAuthorityIssue(UpdateSourceRegistryIssue issue)
    {
        return FindSelfTestIssue("Authority", issue);
    }

    private string FormatCatalogSelfTestIssue(UpdateCatalogLoadIssue issue)
    {
        return FindSelfTestIssue("Catalog", issue);
    }

    private string FormatPackageSelfTestIssue(ManagedVersionInstallIssue issue)
    {
        return FindSelfTestIssue("Package", issue);
    }
}
