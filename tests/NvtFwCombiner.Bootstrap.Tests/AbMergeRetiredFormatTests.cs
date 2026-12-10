// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Retirement reaches the actual host configuration and authoring entry points.</summary>
public sealed class AbMergeRetiredFormatTests
{
    /// <summary>Retained source profiles do not enter the manifest-closed runtime bundle.</summary>
    [Theory]
    [InlineData("nt51950-ab-merge-desay.json")]
    [InlineData("nt51951-ab-merge-desay.json")]
    public void RetainedProfilesAreNotMaterialized(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        Assert.True(File.Exists(RepositoryPaths.FromRepositoryRoot("profiles", "built-in", "nt51950-ab-merge", "profiles", fileName)));
        Assert.False(File.Exists(Path.Combine(AppContext.BaseDirectory, "profiles", "built-in", "nt51950-ab-merge", "profiles", fileName)));
    }

    /// <summary>The shared event-buffer catalog offers no Desay choice for either family member.</summary>
    [Theory]
    [InlineData("NT51950", "nt51950-ab-merge-maps")]
    [InlineData("NT51951", "nt51951-ab-merge-1024k")]
    public void EventBufferChoicesExcludeDesay(string ic, string maps)
    {
        EventBufferFormatConfigurationCatalog catalog = EventBufferFormatConfigurationCatalog.FromFamily(
            BuiltInV2RegistrationRegistry.FindAbMergeRegistration(ic, maps)!.GetFirmwareFamily());
        Assert.Empty(catalog.Identities);
        Assert.Empty(catalog.OutputEffects);
    }

    /// <summary>Retired bytes fail before executable admission and never become Common.</summary>
    [Theory]
    [InlineData("NT51950", "single", 1, 0x97)]
    [InlineData("NT51950", "cascade", 2, 0xA6)]
    [InlineData("NT51951", null, 2, 0x97)]
    public async Task RetiredFormatCannotPrepareOutputAsync(string ic, string? topology, byte count, byte format)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-retired-format");
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(),
            configurationPath: workspace.PathFor("format.json"));
        IEventBufferFormatConfigurationSession configuration = await host.GetEventBufferFormatConfigurationAsync(TestContext.Current.CancellationToken);
        Assert.True((await configuration.SaveAsync(configuration.CreateDefaultsDraft(), TestContext.Current.CancellationToken)).Succeeded);
        CompiledAuthoringSessionPreparation result = await host.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), ic, topology,
            [new("tp-a-input", "a.bin", AbMergeFormatRuntimeTests.CreateTp(format, count)),
             new("tp-b-input", "b.bin", AbMergeFormatRuntimeTests.CreateTp(format, count))],
            AbMergeDpMode.Dummy, TestContext.Current.CancellationToken);
        Assert.False(result.Succeeded);
        Assert.Equal("AB_FORMAT_ROUTE_UNAVAILABLE", Assert.Single(result.Issues).Code);
        Assert.Null(result.Snapshot?.ExactCapability);
    }

    /// <summary>A persisted configuration cannot restore the retired identity.</summary>
    [Fact]
    public async Task SavedDesayIdentityIsRejectedAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-retired-config");
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(),
            configurationPath: workspace.PathFor("format.json"));
        IEventBufferFormatConfigurationSession configuration = await host.GetEventBufferFormatConfigurationAsync(TestContext.Current.CancellationToken);
        EventBufferFormatConfigurationOperationResult result = await configuration.SaveAsync(
            [new EventBufferFormatDraftEntry("desay", null, [0x97, 0xA6])], TestContext.Current.CancellationToken);
        Assert.False(result.Succeeded);
        Assert.Equal(EventBufferFormatConfigurationIssueCode.UnknownIdentity, Assert.Single(result.Issues).Code);
    }
}
