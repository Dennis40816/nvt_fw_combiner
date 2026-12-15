using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Verifies bounded root observation and one atomic fresh-root transaction.</summary>
public sealed partial class ManagedDistributionLauncherRuntimeTests
{
    private const string HashA =
        "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string HashB =
        "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    /// <summary>Destination admission proves write access without leaving a probe artifact.</summary>
    [Fact]
    public async Task DestinationAdmissionLeavesNoProbeResidue()
    {
        await using TemporaryRoot temporary = new();
        var materializer = new FileSystemManagedFirstInstallationRootMaterializer();

        ManagedFirstInstallationMaterializationIssue issue = await materializer
            .AdmitDestinationAsync(
                Path.Combine(temporary.Path, "NvtFwCombiner"),
                TestContext.Current.CancellationToken);

        Assert.Equal(ManagedFirstInstallationMaterializationIssue.None, issue);
        Assert.Empty(Directory.EnumerateFiles(temporary.Path, ".nfc-setup-probe-*.tmp"));
    }

    /// <summary>Admission rejects a destination whose exact parent does not exist.</summary>
    [Fact]
    public async Task DestinationAdmissionRequiresExactExistingParent()
    {
        await using TemporaryRoot temporary = new();
        var materializer = new FileSystemManagedFirstInstallationRootMaterializer();

        ManagedFirstInstallationMaterializationIssue issue = await materializer
            .AdmitDestinationAsync(
                Path.Combine(temporary.Path, "missing", "NvtFwCombiner"),
                TestContext.Current.CancellationToken);

        Assert.Equal(ManagedFirstInstallationMaterializationIssue.InvalidDestination, issue);
        Assert.False(Directory.Exists(Path.Combine(temporary.Path, "missing")));
    }

    /// <summary>The probe distinguishes absent, present, and exact Setup residue without recursion.</summary>
    [Fact]
    public async Task RootProbeClassifiesAbsentPresentAndExactResidue()
    {
        await using TemporaryRoot temporary = new();
        string root = Path.Combine(temporary.Path, "NvtFwCombiner");
        await File.WriteAllTextAsync(
            Path.Combine(
                temporary.Path,
                FileSystemManagedFirstInstallationRootMaterializer.DistributionLauncherFileName),
            "distribution-media",
            TestContext.Current.CancellationToken);
        var probe = new FileSystemManagedInstallationRootProbe();

        ManagedInstallationRootObservation absent = await probe.ObserveAsync(
            root,
            TestContext.Current.CancellationToken);
        _ = Directory.CreateDirectory(root);
        ManagedInstallationRootObservation present = await probe.ObserveAsync(
            root,
            TestContext.Current.CancellationToken);
        Directory.Delete(root);
        await File.WriteAllTextAsync(
            FileSystemManagedInstallationRootProbe.GetTransactionMarkerPath(root),
            "residue",
            TestContext.Current.CancellationToken);
        ManagedInstallationRootObservation residue = await probe.ObserveAsync(
            root,
            TestContext.Current.CancellationToken);

        Assert.Equal(ManagedInstallationRootStatus.Absent, absent.Status);
        Assert.Equal(ManagedInstallationRootStatus.Present, present.Status);
        Assert.Equal(ManagedInstallationRootStatus.Residue, residue.Status);
    }

    /// <summary>Either deterministic Setup residue path blocks fresh Setup without inspecting children.</summary>
    [Fact]
    public async Task RootProbeTreatsStagingContainerAndFileDestinationAsNonAbsent()
    {
        await using TemporaryRoot temporary = new();
        string root = Path.Combine(temporary.Path, "NvtFwCombiner");
        var probe = new FileSystemManagedInstallationRootProbe();
        _ = Directory.CreateDirectory(
            FileSystemManagedInstallationRootProbe.GetStagingContainerPath(root));

        ManagedInstallationRootObservation stagingResidue = await probe.ObserveAsync(
            root,
            TestContext.Current.CancellationToken);
        Directory.Delete(FileSystemManagedInstallationRootProbe.GetStagingContainerPath(root));
        await File.WriteAllTextAsync(root, "foreign", TestContext.Current.CancellationToken);
        ManagedInstallationRootObservation fileDestination = await probe.ObserveAsync(
            root,
            TestContext.Current.CancellationToken);

        Assert.Equal(ManagedInstallationRootStatus.Residue, stagingResidue.Status);
        Assert.Equal(ManagedInstallationRootStatus.InvalidDestination, fileDestination.Status);
    }

    /// <summary>A blocked read-only filesystem observation cannot extend the caller's hard deadline.</summary>
    [Fact]
    public async Task RootProbeCallerCanAbandonBlockedReadOnlyObservation()
    {
        using var release = new ManualResetEventSlim(initialState: false);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var probe = new FileSystemManagedInstallationRootProbe(_ =>
        {
            entered.SetResult();
            release.Wait();
            return new(ManagedInstallationRootStatus.Present);
        });
        using var deadline = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        try
        {
            Task observation = probe.ObserveAsync(
                Path.Combine(Path.GetTempPath(), "blocked-probe"),
                deadline.Token).AsTask();
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);

            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await observation);
        }
        finally
        {
            release.Set();
        }
    }

    /// <summary>The healthy entry projects Bootstrap identity without touching either payload binary.</summary>
    [Fact]
    public async Task BootstrapIdentityProjectionUsesDescriptorOnly()
    {
        byte[] declaredBootstrap = "descriptor-only-bootstrap"u8.ToArray();
        var descriptor = new TrackingResource(PayloadDescriptor(declaredBootstrap));
        var bootstrap = new TrackingResource(declaredBootstrap);
        var source = new EmbeddedManagedDistributionPayloadSource(
            Path.Combine(Path.GetTempPath(), "missing-distribution-launcher.exe"),
            descriptor.Open,
            bootstrap.Open);

        ManagedDistributionPayloadEntryAdmissionResult projected = await source.AdmitEntryAsync(
            TestContext.Current.CancellationToken);

        Assert.True(projected.IsSuccess);
        ManagedImmutableBootstrapIdentity exact = Assert.IsType<ManagedImmutableBootstrapIdentity>(
            projected.Bootstrap);
        Assert.Equal("NvtFwCombiner.Bootstrap.exe", exact.FileName);
        Assert.Equal(declaredBootstrap.LongLength, exact.Length);
        Assert.Equal(Hash(declaredBootstrap), exact.Sha256);
        Assert.Equal(1, descriptor.OpenCount);
        Assert.Equal(1, bootstrap.OpenCount);
        Assert.Equal(1, bootstrap.LengthReadCount);
        Assert.Equal(0, bootstrap.BytesRead);
    }

    /// <summary>Launcher mutation after review is a typed source change, never a mixed capture.</summary>
    [Fact]
    public async Task EmbeddedPayloadSourceRejectsLauncherChangedAfterInspection()
    {
        await using TemporaryRoot temporary = new();
        string probe = Path.Combine(
            AppContext.BaseDirectory,
            "ready-probe",
            "NvtFwCombiner.ReadyProbe.exe");
        string launcher = Path.Combine(temporary.Path, "distribution.exe");
        File.Copy(probe, launcher);
        byte[] bootstrap = await File.ReadAllBytesAsync(
            probe,
            TestContext.Current.CancellationToken);
        var source = new EmbeddedManagedDistributionPayloadSource(
            launcher,
            PayloadDescriptor(bootstrap),
            bootstrap);
        ManagedDistributionPayloadInspectionResult inspected = await source.InspectAsync(
            TestContext.Current.CancellationToken);
        await using (var changed = new FileStream(launcher, FileMode.Append, FileAccess.Write, FileShare.Read))
        {
            changed.WriteByte(0xA5);
            await changed.FlushAsync(TestContext.Current.CancellationToken);
        }

        ManagedDistributionPayloadCaptureResult captured = await source.CaptureExactAsync(
            Assert.IsType<ManagedDistributionPayloadIdentity>(inspected.Identity),
            TestContext.Current.CancellationToken);

        Assert.True(inspected.IsSuccess);
        Assert.Null(captured.Capture);
        Assert.Equal(ManagedDistributionPayloadIssue.Changed, captured.Issue);
    }

}
