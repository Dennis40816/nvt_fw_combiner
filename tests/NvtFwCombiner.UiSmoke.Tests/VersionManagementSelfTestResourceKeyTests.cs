using ManagedVersionInstallIssue = Nvt.Core.Launcher.Contracts.ManagedVersionInstallIssue;
using UpdateCatalogLoadIssue = Nvt.Core.Launcher.Integration.UpdateCatalogLoadIssue;
using UpdateSourceRegistryIssue = Nvt.Core.Launcher.Integration.UpdateSourceRegistryIssue;
using UpdateSourceRegistryLoadIssue = Nvt.Core.Launcher.Integration.UpdateSourceRegistryLoadIssue;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Checks the resource key of each version self-test issue.</summary>
public sealed class VersionManagementSelfTestResourceKeyTests
{
    /// <summary>Group, issue and the expected resource key.</summary>
    public static TheoryData<string, Enum, string> Keys => new()
    {
        { "Registry", UpdateSourceRegistryLoadIssue.None, "SelfTestRegistryNone" },
        { "Registry", UpdateSourceRegistryLoadIssue.NotConfigured,
            "SelfTestRegistryNotConfigured" },
        { "Registry", UpdateSourceRegistryLoadIssue.RegistryMissing, "SelfTestRegistryMissing" },
        { "Registry", UpdateSourceRegistryLoadIssue.RegistryUnavailable,
            "SelfTestRegistryUnavailable" },
        { "Registry", UpdateSourceRegistryLoadIssue.PermissionDenied,
            "SelfTestRegistryPermissionDenied" },
        { "Registry", UpdateSourceRegistryLoadIssue.AuthenticationRequired,
            "SelfTestRegistryAuthenticationRequired" },
        { "Registry", UpdateSourceRegistryLoadIssue.RegistryTimedOut, "SelfTestRegistryTimedOut" },
        { "Registry", UpdateSourceRegistryLoadIssue.UnsafeLocator,
            "SelfTestRegistryUnsafeLocator" },
        { "Registry", UpdateSourceRegistryLoadIssue.RegistryTooLarge, "SelfTestRegistryTooLarge" },
        { "Registry", UpdateSourceRegistryLoadIssue.InvalidManifest,
            "SelfTestRegistryInvalidManifest" },
        { "Registry", UpdateSourceRegistryLoadIssue.UnstableRead, "SelfTestRegistryUnstableRead" },
        { "Registry", UpdateSourceRegistryLoadIssue.ReplicaConflict,
            "SelfTestRegistryReplicaConflict" },
        { "Authority", UpdateSourceRegistryIssue.None, "SelfTestAuthorityNone" },
        { "Authority", UpdateSourceRegistryIssue.NotConfigured, "SelfTestAuthorityNotConfigured" },
        { "Authority", UpdateSourceRegistryIssue.Unavailable, "SelfTestAuthorityUnavailable" },
        { "Authority", UpdateSourceRegistryIssue.PermissionDenied,
            "SelfTestAuthorityPermissionDenied" },
        { "Authority", UpdateSourceRegistryIssue.AuthenticationRequired,
            "SelfTestAuthorityAuthenticationRequired" },
        { "Authority", UpdateSourceRegistryIssue.TimedOut, "SelfTestAuthorityTimedOut" },
        { "Authority", UpdateSourceRegistryIssue.Invalid, "SelfTestAuthorityInvalid" },
        { "Authority", UpdateSourceRegistryIssue.RevisionRollback,
            "SelfTestAuthorityRevisionRollback" },
        { "Authority", UpdateSourceRegistryIssue.RevisionConflict,
            "SelfTestAuthorityRevisionConflict" },
        { "Authority", UpdateSourceRegistryIssue.StateUnavailable,
            "SelfTestAuthorityStateUnavailable" },
        { "Authority", UpdateSourceRegistryIssue.CandidatesExhausted,
            "SelfTestAuthorityCandidatesExhausted" },
        { "Authority", UpdateSourceRegistryIssue.RegistryChanged,
            "SelfTestAuthorityRegistryChanged" },
        { "Authority", UpdateSourceRegistryIssue.Superseded, "SelfTestAuthoritySuperseded" },
        { "Authority", UpdateSourceRegistryIssue.CurrentSourceDeprecated,
            "SelfTestAuthorityCurrentSourceDeprecated" },
        { "Catalog", UpdateCatalogLoadIssue.None, "SelfTestCatalogNone" },
        { "Catalog", UpdateCatalogLoadIssue.SourceMissing, "SelfTestCatalogSourceMissing" },
        { "Catalog", UpdateCatalogLoadIssue.SourceUnavailable, "SelfTestCatalogSourceUnavailable" },
        { "Catalog", UpdateCatalogLoadIssue.PermissionDenied, "SelfTestCatalogPermissionDenied" },
        { "Catalog", UpdateCatalogLoadIssue.UnsafeSource, "SelfTestCatalogUnsafeSource" },
        { "Catalog", UpdateCatalogLoadIssue.CatalogTooLarge, "SelfTestCatalogTooLarge" },
        { "Catalog", UpdateCatalogLoadIssue.InvalidManifest, "SelfTestCatalogInvalidManifest" },
        { "Catalog", UpdateCatalogLoadIssue.UnstableRead, "SelfTestCatalogUnstableRead" },
        { "Package", ManagedVersionInstallIssue.None, "SelfTestPackageNone" },
        { "Package", ManagedVersionInstallIssue.PackageUnavailable, "SelfTestPackageUnavailable" },
        { "Package", ManagedVersionInstallIssue.PackageMismatch, "SelfTestPackageMismatch" },
        { "Package", ManagedVersionInstallIssue.UnsafeArchive, "SelfTestPackageUnsafeArchive" },
        { "Package", ManagedVersionInstallIssue.InvalidPayload, "SelfTestPackageInvalidPayload" },
        { "Package", ManagedVersionInstallIssue.IdentityConflict,
            "SelfTestPackageIdentityConflict" },
        { "Package", ManagedVersionInstallIssue.PromotionFailed, "SelfTestPackagePromotionFailed" },
        { "Package", ManagedVersionInstallIssue.CleanupIncomplete,
            "SelfTestPackageCleanupIncomplete" },
        { "Package", ManagedVersionInstallIssue.StateUnavailable,
            "SelfTestPackageStateUnavailable" },
    };

    /// <summary>Each issue keeps its resource key, and both languages supply the text.</summary>
    [Theory]
    [MemberData(nameof(Keys))]
    public void IssueKeepsItsResourceKey(string group, Enum issue, string key)
    {
        Assert.Equal(key, SettingsViewModel.SelfTestIssueKey(group, issue));
        Assert.NotNull(ShellTextResources.For(ShellLanguage.English).Find(key));
        Assert.NotNull(ShellTextResources.For(ShellLanguage.ChineseTraditional).Find(key));
    }

    /// <summary>A new enum member needs a row above and its two resource strings.</summary>
    [Fact]
    public void EveryIssueHasARow()
    {
        int members = Enum.GetValues<UpdateSourceRegistryLoadIssue>().Length
            + Enum.GetValues<UpdateSourceRegistryIssue>().Length
            + Enum.GetValues<UpdateCatalogLoadIssue>().Length
            + Enum.GetValues<ManagedVersionInstallIssue>().Length;
        Assert.Equal(members, Keys.Count);
    }
}
