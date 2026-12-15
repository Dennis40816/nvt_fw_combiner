using System.IO.Compression;
using System.Security.Cryptography;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Verifies post-promotion custody and recovery behavior.</summary>
public sealed partial class ManagedDistributionLauncherRuntimeTests
{

    /// <summary>Exclusive marker custody blocks replacement while the transaction advances.</summary>
    [Fact]
    public async Task PromotedTransactionBlocksMarkerReplacement()
    {
        await using TemporaryRoot temporary = new();
        string root = Path.Combine(temporary.Path, "NvtFwCombiner");
        FreshInstallationCandidate candidate = RealPackageCandidate(temporary.Path);
        ManagedVersionAdmission admission = Admission(candidate);
        var materializer = new FileSystemManagedFirstInstallationRootMaterializer();
        using IManagedDistributionPayloadCapture payload = await CapturePayloadAsync(temporary.Path);
        ManagedFirstInstallationMaterializationResult result = await materializer.MaterializeAsync(
            root,
            Path.Combine(temporary.Path, "state", "version-manager.v1.json"),
            payload,
            candidate,
            ManagedVersionSeedPolicy.CreateCanonicalFirstRunSeed(admission),
            TestContext.Current.CancellationToken);
        using IManagedPromotedFirstInstallation installation = result.Installation!;
        string marker = FileSystemManagedInstallationRootProbe.GetTransactionMarkerPath(root);
        bool replacementBlocked = false;
        try
        {
            await File.WriteAllTextAsync(marker, "{}", TestContext.Current.CancellationToken);
        }
        catch (IOException)
        {
            replacementBlocked = true;
        }

        ManagedFirstInstallationTransactionIssue recorded = await installation
            .RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken);

        Assert.True(replacementBlocked);
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None, recorded);
        Assert.True(Directory.Exists(root));
    }

    /// <summary>Promoted child custody blocks mutation through the launch-record phase.</summary>
    [Fact]
    public async Task PromotedTransactionBlocksRootFactChangesBeforeLaunchRecord()
    {
        await using TemporaryRoot temporary = new();
        string root = Path.Combine(temporary.Path, "NvtFwCombiner");
        FreshInstallationCandidate candidate = RealPackageCandidate(temporary.Path);
        ManagedVersionAdmission admission = Admission(candidate);
        var materializer = new FileSystemManagedFirstInstallationRootMaterializer();
        using IManagedDistributionPayloadCapture payload = await CapturePayloadAsync(temporary.Path);
        ManagedFirstInstallationMaterializationResult result = await materializer.MaterializeAsync(
            root,
            Path.Combine(temporary.Path, "state", "version-manager.v1.json"),
            payload,
            candidate,
            ManagedVersionSeedPolicy.CreateCanonicalFirstRunSeed(admission),
            TestContext.Current.CancellationToken);
        using IManagedPromotedFirstInstallation installation = result.Installation!;
        bool mutationBlocked = false;
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(root, FileSystemManagedFirstInstallationRootMaterializer.SeedFileName),
                "{}",
                TestContext.Current.CancellationToken);
        }
        catch (IOException)
        {
            mutationBlocked = true;
        }

        ManagedFirstInstallationTransactionIssue recorded = await installation
            .RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken);

        Assert.True(mutationBlocked);
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None, recorded);
    }

    /// <summary>Completion blocks replacement and deletes only its exact held marker.</summary>
    [Fact]
    public async Task CompletionBlocksReplacementAndDeletesOwnedMarker()
    {
        await using TemporaryRoot temporary = new();
        (ManagedFirstInstallationMaterializationResult result, string marker) =
            await MaterializePromotedInstallationAsync(temporary.Path);
        using IManagedPromotedFirstInstallation installation = result.Installation!;
        Assert.Equal(
            ManagedFirstInstallationTransactionIssue.None,
            await installation.RecordBootstrapLaunchAsync(
                TestContext.Current.CancellationToken));
        bool replacementBlocked = false;
        try
        {
            await File.WriteAllTextAsync(
                marker,
                "{}",
                TestContext.Current.CancellationToken);
        }
        catch (IOException)
        {
            replacementBlocked = true;
        }

        ManagedFirstInstallationTransactionIssue completed = await installation
            .CompleteAsync(TestContext.Current.CancellationToken);

        Assert.True(replacementBlocked);
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None, completed);
        installation.Dispose();
        Assert.False(File.Exists(marker));
    }

    /// <summary>
    /// Promoted custody blocks replacement while its clone-derived executable lease starts Bootstrap.
    /// </summary>
    [Fact]
    public async Task PromotedCustodyCloneStartsWhileRootReplacementBlocked()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        await using TemporaryRoot temporary = new();
        string bootstrapSource = Path.Combine(
            AppContext.BaseDirectory,
            "ready-probe-single-file",
            "NvtFwCombiner.ReadyProbe.exe");
        FreshInstallationCandidate candidate = RealPackageCandidate(temporary.Path);
        ManagedVersionAdmission admission = Admission(candidate);
        var materializer = new FileSystemManagedFirstInstallationRootMaterializer();
        using IManagedDistributionPayloadCapture payload = await CapturePayloadAsync(temporary.Path, bootstrapSource);
        ManagedDistributionPayloadIdentity payloadIdentity = payload.Identity;
        string statePath = Path.Combine(temporary.Path, "state", "version-manager.v1.json");
        ManagedFirstInstallationMaterializationResult result = await materializer.MaterializeAsync(
            Path.Combine(temporary.Path, "NvtFwCombiner"),
            statePath,
            payload,
            candidate,
            ManagedVersionSeedPolicy.CreateCanonicalFirstRunSeed(admission),
            TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess, result.Issue.ToString());
        IManagedPromotedFirstInstallation installation = Assert.IsType<
            IManagedPromotedFirstInstallation>(result.Installation, exactMatch: false);
        Assert.Equal(
            ManagedFirstInstallationTransactionIssue.None,
            await installation.RecordBootstrapLaunchAsync(
                TestContext.Current.CancellationToken));

        string bootstrap = Path.Combine(
            installation.ManagedRoot,
            payloadIdentity.Bootstrap.FileName);
        _ = Assert.Throws<IOException>(() => Directory.Move(
            installation.ManagedRoot,
            installation.ManagedRoot + ".replacement"));

        ManagedExecutableLaunchLeaseResult acquired = await installation
            .AcquireBootstrapLaunchLeaseAsync(
                payloadIdentity.Bootstrap,
                TestContext.Current.CancellationToken);
        Assert.True(acquired.IsAcquired);
        Assert.Equal(ManagedExecutableLaunchIssue.None, acquired.Issue);
        IManagedExecutableLaunchLease? ownedLease = acquired.Lease;
        try
        {
            ManagedExecutableLaunchLeaseResult duplicate = await installation
                .AcquireBootstrapLaunchLeaseAsync(
                    payloadIdentity.Bootstrap,
                    TestContext.Current.CancellationToken);
            Assert.False(duplicate.IsAcquired);
            Assert.Null(duplicate.Lease);
            Assert.Equal(ManagedExecutableLaunchIssue.Unavailable, duplicate.Issue);

            var handoff = new StableLauncherHandoff(installation.ManagedRoot, statePath);
            ImmutableBootstrapStartResult started = await handoff.StartAsync(
                    installation.ManagedRoot,
                    payloadIdentity.Bootstrap,
                    ownedLease!,
                    TestContext.Current.CancellationToken);
            ownedLease = null;
            using IImmutableBootstrapLaunch launch = Assert.IsType<IImmutableBootstrapLaunch>(
                started.Launch,
                exactMatch: false);
            Assert.True(started.IsStarted);
            var budget = new ImmutableBootstrapWaitBudget(
                TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(10));
            ImmutableBootstrapAdmissionResult observed = await launch.WaitForAdmissionAsync(
                budget,
                TestContext.Current.CancellationToken);
            Assert.Equal(
                ImmutableBootstrapAdmissionOutcome.HealthUnavailable,
                observed.Outcome);
            Assert.Equal(ImmutableBootstrapExitIssue.StateUnavailable, observed.ExitIssue);
            Assert.Equal(
                ImmutableBootstrapExitCodeCodec.EncodeFailure(ImmutableBootstrapExitIssue.StateUnavailable),
                observed.ExitCode);

            _ = Assert.Throws<IOException>(() => Directory.Move(
                installation.ManagedRoot,
                installation.ManagedRoot + ".replacement"));
        }
        finally
        {
            ownedLease?.Dispose();
            installation.Dispose();
        }
    }

    /// <summary>A cancelled first clone duplicate is closed before control returns.</summary>
    [Fact]
    public async Task CloneCancellationClosesFirstPartialDuplicate()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        await using TemporaryRoot temporary = new();
        string root = Path.Combine(temporary.Path, "held-root");
        _ = Directory.CreateDirectory(root);
        await File.WriteAllTextAsync(
            Path.Combine(root, "payload.bin"),
            "verified-payload",
            TestContext.Current.CancellationToken);
        WindowsStableCustodyResult acquired = WindowsStablePathCustody.TryAcquirePromotableTree(
            root,
            cancellationToken: TestContext.Current.CancellationToken);
        using WindowsStablePathCustody original = Assert.IsType<WindowsStablePathCustody>(
            acquired.Custody,
            exactMatch: true);
        Assert.True(acquired.IsAcquired);

        using var cancellation = new CancellationTokenSource();
        _ = Assert.Throws<OperationCanceledException>(() => original.TryClone(
            _ => cancellation.Cancel(),
            cancellation.Token));

        original.Dispose();
        WindowsStableCustodyResult reacquired = WindowsStablePathCustody.TryAcquireWritableParent(
            root,
            cancellationToken: TestContext.Current.CancellationToken);
        using WindowsStablePathCustody replacement = Assert.IsType<WindowsStablePathCustody>(
            reacquired.Custody,
            exactMatch: true);
        Assert.True(reacquired.IsAcquired);
    }

    /// <summary>Exclusive transaction custody blocks a competing marker handle before completion.</summary>
    [Fact]
    public async Task CompletionBlocksCompetingMarkerOpen()
    {
        await using TemporaryRoot temporary = new();
        (ManagedFirstInstallationMaterializationResult result, string marker) =
            await MaterializePromotedInstallationAsync(temporary.Path);
        using IManagedPromotedFirstInstallation installation = result.Installation!;
        Assert.Equal(
            ManagedFirstInstallationTransactionIssue.None,
            await installation.RecordBootstrapLaunchAsync(
                TestContext.Current.CancellationToken));

        bool competingBlocked = false;
        try
        {
            await using var competing = new FileStream(
                marker,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);
        }
        catch (IOException)
        {
            competingBlocked = true;
        }
        ManagedFirstInstallationTransactionIssue completed = await installation.CompleteAsync(
            TestContext.Current.CancellationToken);

        Assert.True(competingBlocked);
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None, completed);
        installation.Dispose();
        Assert.False(File.Exists(marker));
    }

    /// <summary>Promoted child custody blocks mutation through terminal marker deletion.</summary>
    [Fact]
    public async Task CompletionBlocksRootFactChangesBeforeDeletingMarker()
    {
        await using TemporaryRoot temporary = new();
        (ManagedFirstInstallationMaterializationResult result, string marker) =
            await MaterializePromotedInstallationAsync(temporary.Path);
        using IManagedPromotedFirstInstallation installation = result.Installation!;
        Assert.Equal(
            ManagedFirstInstallationTransactionIssue.None,
            await installation.RecordBootstrapLaunchAsync(
                TestContext.Current.CancellationToken));
        bool mutationBlocked = false;
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(
                    installation.ManagedRoot,
                    FileSystemManagedFirstInstallationRootMaterializer.DistributionLauncherFileName),
                "changed-after-ready",
                TestContext.Current.CancellationToken);
        }
        catch (IOException)
        {
            mutationBlocked = true;
        }

        ManagedFirstInstallationTransactionIssue completed = await installation.CompleteAsync(
            TestContext.Current.CancellationToken);

        Assert.True(mutationBlocked);
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None, completed);
        installation.Dispose();
        Assert.False(File.Exists(marker));
    }

    private static async Task<Dictionary<string, (long Length, string Sha256)>>
        ReadPackageMembersAsync(string packagePath, string version)
    {
        string prefix = $"NvtFwCombiner-v{version}-win-x64/";
        var members = new Dictionary<string, (long Length, string Sha256)>(StringComparer.Ordinal);
        await using FileStream stream = File.OpenRead(packagePath);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        foreach (ZipArchiveEntry entry in archive.Entries.Where(
                     entry => entry.Length > 0 && entry.FullName.StartsWith(prefix, StringComparison.Ordinal)))
        {
            string relative = entry.FullName[prefix.Length..];
            await using Stream content = entry.Open();
            byte[] digest = await SHA256.HashDataAsync(content, TestContext.Current.CancellationToken);
            members.Add(relative, (entry.Length, Convert.ToHexStringLower(digest)));
        }
        return members;
    }

    private static async Task<Dictionary<string, (long Length, string Sha256)>>
        ReadInstalledMembersAsync(string installedVersion)
    {
        var members = new Dictionary<string, (long Length, string Sha256)>(StringComparer.Ordinal);
        foreach (string file in Directory.EnumerateFiles(installedVersion, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(installedVersion, file).Replace('\\', '/');
            await using FileStream content = File.OpenRead(file);
            byte[] digest = await SHA256.HashDataAsync(content, TestContext.Current.CancellationToken);
            members.Add(relative, (content.Length, Convert.ToHexStringLower(digest)));
        }
        return members;
    }

}
