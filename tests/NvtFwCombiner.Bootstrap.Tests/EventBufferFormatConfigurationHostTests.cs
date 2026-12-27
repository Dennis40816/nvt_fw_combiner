using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Trusted configuration composition, lazy lifetime and real storage without firmware execution.</summary>
public sealed class EventBufferFormatConfigurationHostTests
{
    /// <summary>Construction does no family IO; concurrent opens share one session, not one global mutable state.</summary>
    [Fact]
    public async Task HostDefersAndSharesConfigurationWithBuiltInDefaultsAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        int loads = 0;
        FirmwareFamilyResolutionDefinition Load()
        {
            _ = Interlocked.Increment(ref loads);
            return CompositionHostServices.CreateBuiltInFirmwareSource().LoadConfigurationFamily().Require();
        }

        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(), null, IsolatedLocalState.CreateDirectory(),
            Load, workspace.PathFor("config.json"));
        Assert.Equal(0, loads);
        IEventBufferFormatConfigurationSession[] sessions = await Task.WhenAll(Enumerable.Range(0, 3)
            .Select(_ => host.GetEventBufferFormatConfigurationAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(1, loads);
        Assert.All(sessions, session => Assert.Same(sessions[0], session));
        IEventBufferFormatConfigurationSession current = sessions[0];
        Assert.Equal(EventBufferFormatConfigurationStatus.Ready, current.Current.Status);
        Assert.NotNull(current.Current.Configuration);
        Assert.True(current.Current.UsesBuiltInDefaults);
        Assert.False(File.Exists(workspace.PathFor("config.json")));
        Assert.Equal("desay", Assert.Single(current.Catalog.Identities).UniqueId);
        Assert.Equal(3, current.Catalog.OutputEffects.Count);
        Assert.All(current.Catalog.OutputEffects, effect =>
        {
            Assert.Equal("desay", effect.UniqueId);
            Assert.Equal("flash", effect.AddressSpaceId);
            Assert.Equal(
                effect.MapId.EndsWith("1024k", StringComparison.Ordinal)
                    ? new ByteRange(0x8A000, 0x2D000)
                    : new ByteRange(0x4A000, 0x2D000),
                effect.TpBRange);
        });
        Assert.True((await current.SaveAsync(current.CreateDefaultsDraft(), TestContext.Current.CancellationToken)).Succeeded);
        CompositionHostServices restarted = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(), null, IsolatedLocalState.CreateDirectory(),
            Load, workspace.PathFor("config.json"));
        IEventBufferFormatConfigurationSession reloaded = await restarted.GetEventBufferFormatConfigurationAsync(
            TestContext.Current.CancellationToken);
        Assert.NotSame(current, reloaded);
        Assert.Equal(EventBufferFormatConfigurationStatus.Ready, reloaded.Current.Status);
        Assert.Equal(current.Current.SourceSha256, reloaded.Current.SourceSha256);
    }

    /// <summary>A transient trusted-family load error is retryable instead of poisoning a cached Task.</summary>
    [Fact]
    public async Task FailedInitializationCanRetryAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        int loads = 0;
        FirmwareFamilyResolutionDefinition Load()
        {
            return Interlocked.Increment(ref loads) == 1
                ? throw new IOException("test unavailable catalog")
                : CompositionHostServices.CreateBuiltInFirmwareSource().LoadConfigurationFamily().Require();
        }

        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(), null, IsolatedLocalState.CreateDirectory(),
            Load, workspace.PathFor("config.json"));
        Assert.NotNull(await Record.ExceptionAsync(() => host.GetEventBufferFormatConfigurationAsync(TestContext.Current.CancellationToken)));
        IEventBufferFormatConfigurationSession session = await host.GetEventBufferFormatConfigurationAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, loads);
        Assert.Equal(EventBufferFormatConfigurationStatus.Ready, session.Current.Status);
    }

    /// <summary>One abandoned waiter cannot cancel another consumer's shared initialization.</summary>
    [Fact]
    public async Task CallerCancellationDoesNotPoisonSharedInitializationAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        using ManualResetEventSlim release = new();
        using CancellationTokenSource callerCancellation = new();
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int loads = 0;
        FirmwareFamilyResolutionDefinition Load()
        {
            _ = Interlocked.Increment(ref loads);
            started.SetResult();
            release.Wait(TestContext.Current.CancellationToken);
            return CompositionHostServices.CreateBuiltInFirmwareSource().LoadConfigurationFamily().Require();
        }

        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(), null, IsolatedLocalState.CreateDirectory(),
            Load, workspace.PathFor("config.json"));
        Task<IEventBufferFormatConfigurationSession> cancelled = host.GetEventBufferFormatConfigurationAsync(callerCancellation.Token);
        try
        {
            await started.Task.WaitAsync(TestContext.Current.CancellationToken);
            await callerCancellation.CancelAsync();
            _ = await Record.ExceptionAsync(() => cancelled);
            Assert.True(cancelled.IsCanceled);
        }
        finally
        {
            release.Set();
        }

        IEventBufferFormatConfigurationSession session = await host.GetEventBufferFormatConfigurationAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, loads);
        Assert.Equal(EventBufferFormatConfigurationStatus.Ready, session.Current.Status);
    }

    /// <summary>Disclosure follows the supplied canonical map references, not a fixed Desay address in the editor.</summary>
    [Fact]
    public void EffectProjectionFollowsCanonicalVariantAndPreservesAllApplicability()
    {
        FirmwareFamilyResolutionDefinition original = CompositionHostServices.CreateBuiltInFirmwareSource().LoadConfigurationFamily().Require();
        FirmwareAbFormatPolicy policy = original.AbFormatPolicy!;
        FirmwareAbFormatPolicy changedPolicy = new(policy.ScopeId, policy.CommonFormatId, policy.CommonDisplayName,
            policy.Formats, policy.PrimaryBindings, policy.Variants.Select(variant =>
                variant.MemberId == "NT51951" && variant.FormatId == "desay"
                    ? new FirmwareAbFormatVariant(variant.MemberId, variant.FormatId, "nt51951-ab-merge-1024k")
                    : variant));
        FirmwareFamilyResolutionDefinition changed = new(original.FamilyId, original.FamilyVersion, original.FamilyContentHash,
            original.ImageMaps, original.MetadataSets, original.CapabilityBindings, original.FamilyRelationships, changedPolicy);
        EventBufferFormatConfigurationCatalog catalog = EventBufferFormatConfigurationCatalog.FromFamily(changed);
        Assert.Equal(3, catalog.OutputEffects.Count);
        Assert.Equal(new ByteRange(0x8A000, 0x2D000), Assert.Single(catalog.OutputEffects, effect => effect.MemberId == "NT51951").TpBRange);
        Assert.All(catalog.OutputEffects, effect =>
        {
            FirmwareImageMap map = changed.ImageMaps.Single(item => item.MapId == effect.MapId);
            Assert.Contains(effect.MemberId, map.Applicability.MemberIds);
            Assert.Equal(map.AddressSpaceId, effect.AddressSpaceId);
            Assert.Equal(map.CapacityBytes, effect.CapacityBytes);
            Assert.Equal(map.Regions.Single(region => region.RegionId == "b-tp-code").Range, effect.TpBRange);
        });
    }
}
