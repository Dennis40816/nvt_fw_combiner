// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Infrastructure.Tests.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Pins host assembly, early use and required preload to the same admitted IC source.</summary>
public sealed class DeferredFirmwareSourceTests
{
    /// <summary>Capture and loader failures move to one preload terminal without changing their refusal.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoadFailurePreservesSynchronousRefusalAndRetry(bool invalidSchema)
    {
        IcTreeResourceFixture resources = new();
        if (invalidSchema)
        {
            resources.ReplaceAndReseal("schema/ic.schema.json", "{");
        }
        else
        {
            _ = resources.Resources.Remove(BuiltInIcTreeSource.ReceiptName);
        }
        IcBuiltInFirmwareSource source = new(resources.Source());

        CompositionHostServices host = CreateHost(source);
        ISystemInformationService information = host.CreateSystemInformationService("test");

        Assert.Equal(0, resources.ReadCount);
        Assert.Equal(0, resources.EnumerationCount);
        Assert.Null(information.BuiltInProfileAdmission);
        Assert.Equal(0, resources.ReadCount);
        List<CanonicalCapabilityCatalogLoadUpdate> updates = await CanonicalCapabilityCatalogMigrationTests.ReadUpdatesAsync(
            host.CanonicalCatalogLoader.LoadAsync(TestContext.Current.CancellationToken));
        CapabilityCatalogReloadResult failed = CanonicalCapabilityCatalogMigrationTests.TerminalResult(updates);
        BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings> synchronous = source.CreateCatalogBindings();
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Refused>(synchronous).Refusal;
        InvalidDataException immediate = Assert.Throws<InvalidDataException>(synchronous.Require);
        Assert.Null(information.BuiltInProfileAdmission);
        CapabilityCatalogIssue expected = new(CapabilityCatalogIssueCodes.SourceInvalid, immediate.Message);
        List<CanonicalCapabilityCatalogLoadUpdate> retry = await CanonicalCapabilityCatalogMigrationTests.ReadUpdatesAsync(
            host.CanonicalCatalogLoader.LoadAsync(TestContext.Current.CancellationToken));

        Assert.False(failed.Succeeded);
        Assert.False(failed.RetainedLastKnownGood);
        Assert.Null(failed.Snapshot);
        Assert.Equal(expected, Assert.Single(failed.Issues));
        Assert.Null(information.BuiltInProfileAdmission);
        Assert.Equal([0d], updates.Where(static update => update.Progress.HasValue)
            .Select(static update => update.Progress!.Value));
        Assert.Equal(expected, Assert.Single(CanonicalCapabilityCatalogMigrationTests.TerminalResult(retry).Issues));
        Assert.Same(refusal, Assert.IsType<BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter>.Refused>(
            source.CreateDynamicCompiler()).Refusal);
        Assert.Equal(1, resources.MaximumReadsPerResource);
    }

    /// <summary>An early query and compiler call force the same refusal later reported by preload.</summary>
    [Fact]
    public async Task EarlyQueryAndCompilerShareThePreloadRefusal()
    {
        IcTreeResourceFixture resources = new();
        _ = resources.Resources.Remove(BuiltInIcTreeSource.ReceiptName);
        IcBuiltInFirmwareSource source = new(resources.Source());
        CompositionHostServices host = CreateHost(source);
        Assert.Equal(0, resources.ReadCount);

        _ = host.Catalog.TryGetCurrentSnapshot();
        CanonicalSupportMatrixQueryResult query = host.Catalog.Query();
        InvalidDataException compilerError = Assert.Throws<InvalidDataException>(() =>
            host.Compiler.GetDynamicMapCapacities("NT51926", ExperienceIds.GeneralMerge, out _));
        List<CanonicalCapabilityCatalogLoadUpdate> updates = await CanonicalCapabilityCatalogMigrationTests.ReadUpdatesAsync(
            host.CanonicalCatalogLoader.LoadAsync(TestContext.Current.CancellationToken));

        Assert.Equal(CanonicalSupportMatrixCatalogState.ColdStartBlocked, query.State);
        CapabilityCatalogIssue issue = Assert.Single(query.ReloadIssues);
        Assert.Equal(new CapabilityCatalogIssue(CapabilityCatalogIssueCodes.SourceInvalid,
            "Built-in firmware source refused EmbeddedIcTree.Capture: CaptureRejected."), issue);
        Assert.Equal(issue.Message, compilerError.Message);
        Assert.Equal(issue, Assert.Single(CanonicalCapabilityCatalogMigrationTests.TerminalResult(updates).Issues));
        Assert.Null(host.Catalog.TryGetCurrentSnapshot());
        Assert.Equal(1, resources.ReadCount);
    }

    /// <summary>A canceled required load leaves the source untouched for an explicit retry.</summary>
    [Fact]
    public async Task CanceledLoadReadsNothingBeforeRetry()
    {
        IcTreeResourceFixture resources = new();
        _ = resources.Resources.Remove(BuiltInIcTreeSource.ReceiptName);
        CompositionHostServices host = CreateHost(new IcBuiltInFirmwareSource(resources.Source()));
        ISystemInformationService information = host.CreateSystemInformationService("test");
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CanonicalCapabilityCatalogMigrationTests.ReadUpdatesAsync(host.CanonicalCatalogLoader.LoadAsync(cancellation.Token)));

        Assert.Null(information.BuiltInProfileAdmission);
        Assert.Null(information.CreateBundle().Current.BuiltInProfileAdmission);
        Assert.Equal(0, resources.ReadCount);
        List<CanonicalCapabilityCatalogLoadUpdate> retry = await CanonicalCapabilityCatalogMigrationTests.ReadUpdatesAsync(
            host.CanonicalCatalogLoader.LoadAsync(TestContext.Current.CancellationToken));
        Assert.Equal(CapabilityCatalogIssueCodes.SourceInvalid,
            Assert.Single(CanonicalCapabilityCatalogMigrationTests.TerminalResult(retry).Issues).Code);
        Assert.Equal(1, resources.ReadCount);
    }

    /// <summary>Preload and an early query share one capture and preserve complete ordered publication.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreloadAndEarlyQueriesShareOneCapture(bool queryFirst)
    {
        IcTreeResourceFixture resources = new();
        IcBuiltInFirmwareSource source = new(resources.Source());
        CompositionHostServices host = CreateHost(source);
        Assert.Equal(0, resources.ReadCount);
        Assert.Equal(0, resources.EnumerationCount);

        CanonicalCapabilityCatalogSnapshot? early = queryFirst ? host.Catalog.GetCurrentSnapshot() : null;
        List<CanonicalCapabilityCatalogLoadUpdate> updates = await CanonicalCapabilityCatalogMigrationTests.ReadUpdatesAsync(
            host.CanonicalCatalogLoader.LoadAsync(TestContext.Current.CancellationToken));
        CapabilityCatalogReloadResult loaded = CanonicalCapabilityCatalogMigrationTests.TerminalResult(updates);
        Assert.True(loaded.Succeeded, string.Join("\n", loaded.Issues));
        CanonicalCapabilityCatalogSnapshot snapshot = Assert.IsType<CanonicalCapabilityCatalogSnapshot>(loaded.Snapshot);
        CanonicalCatalogSnapshotDigest actual = CanonicalCatalogSnapshotDigest.Create(snapshot);
        // Force the original synchronous assembly before a second load of the same immutable source.
        _ = source.CreateCatalogBindings().Require();
        CanonicalCapabilityCatalog reference = new(CompositionHostServices.CreateCanonicalCapabilityCatalogSource(source, loadPolicy: null));
        CanonicalCapabilityCatalogSnapshot expected = Assert.IsType<CanonicalCapabilityCatalogSnapshot>(
            reference.Reload(TestContext.Current.CancellationToken).Snapshot);

        Assert.Equal(CanonicalCatalogSnapshotDigest.Create(expected).Text, actual.Text);
        Assert.Equal(actual.Text, CanonicalCatalogSnapshotDigest.Create(early ?? host.Catalog.GetCurrentSnapshot()).Text);
        Assert.Equal(resources.Resources.Count, resources.ReadCount);
        Assert.Equal(1, resources.MaximumReadsPerResource);
        Assert.Equal(1, resources.EnumerationCount);
    }

    /// <summary>Desktop observations read nothing and expose the same completed preload admission without refresh.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SystemInformationAndPreloadShareOneDeferredCapture(bool admissionFirst)
    {
        IcTreeResourceFixture resources = new();
        CompositionHostServices host = CreateHost(new IcBuiltInFirmwareSource(resources.Source()));
        ISystemInformationService information = host.CreateSystemInformationService("test");

        Assert.Equal(0, resources.ReadCount);
        Assert.Equal(0, resources.EnumerationCount);
        Assert.Null(information.Current.BuiltInProfileAdmission);
        Assert.Null(information.CreateBundle().Current.BuiltInProfileAdmission);
        BuiltInProfileAdmission? early = admissionFirst ? information.BuiltInProfileAdmission : null;
        Assert.Null(early);
        Assert.Equal(0, resources.ReadCount);
        Assert.Equal(0, resources.EnumerationCount);
        List<CanonicalCapabilityCatalogLoadUpdate> updates = await CanonicalCapabilityCatalogMigrationTests.ReadUpdatesAsync(
            host.CanonicalCatalogLoader.LoadAsync(TestContext.Current.CancellationToken));

        Assert.True(CanonicalCapabilityCatalogMigrationTests.TerminalResult(updates).Succeeded);
        BuiltInProfileAdmission expected = new(BuiltInProfileAdmissionSource.EmbeddedIc);
        Assert.Null(information.Current.BuiltInProfileAdmission);
        Assert.Equal(expected, information.CreateBundle().Current.BuiltInProfileAdmission);
        Assert.Equal(expected, information.BuiltInProfileAdmission);
        Assert.Equal(expected, information.Refresh(false, TestContext.Current.CancellationToken).BuiltInProfileAdmission);
        Assert.Equal(resources.Resources.Count, resources.ReadCount);
        Assert.Equal(1, resources.MaximumReadsPerResource);
        Assert.Equal(1, resources.EnumerationCount);
    }

    /// <summary>A refused preload produces the closed probe failure protocol even when observation throws.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RefusedProbeReportsFailureEvenWhenAdmissionObservationThrows(bool throwingObservation)
    {
        IcTreeResourceFixture resources = new();
        _ = resources.Resources.Remove(BuiltInIcTreeSource.ReceiptName);
        CompositionHostServices host = CreateHost(new IcBuiltInFirmwareSource(resources.Source()));
        IBuiltInProfileAdmissionStatus status = throwingObservation ? new ThrowingAdmissionStatus() : host.FirmwareAdmissionStatus;
        using StringWriter output = new();

        bool handled = CompositionHostServices.TryHandleProfileCatalogProbe(["--profile-catalog-probe-v1"], output,
            () => (host.CanonicalCatalogLoader, host.CanonicalSupportMatrixQuery), status, out int exitCode);

        Assert.True(handled);
        Assert.Equal(1, exitCode);
        Assert.Equal("{\"schemaVersion\":\"nfc-profile-catalog-probe-v1\",\"admissionSource\":null," +
            "\"rejectionCode\":null,\"catalogLoaded\":false}" + Environment.NewLine, output.ToString());
        Assert.Equal(1, resources.ReadCount);
    }

    private sealed class ThrowingAdmissionStatus : IBuiltInProfileAdmissionStatus
    {
        public BuiltInProfileAdmission? Current => throw new InvalidDataException("private-observation-failure");
    }

    private static CompositionHostServices CreateHost(IBuiltInFirmwareSource source)
    {
        return CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(
            RepositoryPaths.FromRepositoryRoot("external-tools")), loadPolicy: null,
            IsolatedLocalState.CreateDirectory("deferred-source"), builtInFirmwareSource: source);
    }
}
