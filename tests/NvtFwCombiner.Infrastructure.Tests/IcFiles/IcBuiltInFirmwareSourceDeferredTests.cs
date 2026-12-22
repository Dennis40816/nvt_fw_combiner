// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Infrastructure.Composition;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Defers assembly without duplicating capture, admission or refusal ownership.</summary>
public sealed class IcBuiltInFirmwareSourceDeferredTests
{
    /// <summary>Assembly reads no resources and concurrent preloads share one immutable capture.</summary>
    [Fact]
    public async Task DeferredBindingsShareOneCaptureWithSynchronousFactories()
    {
        IcTreeResourceFixture resources = new();
        IcBuiltInFirmwareSource source = new(resources.Source());

        BuiltInFirmwareCatalogBindings bindings = source.CreateDeferredCatalogBindings();

        Assert.Equal(0, resources.ReadCount);
        Assert.Equal(0, resources.EnumerationCount);
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(
            () => bindings.PreloadDependencies(TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken)));
        _ = source.CreateCatalogBindings().Require();
        _ = source.CreateDynamicCompiler().Require();
        Assert.Equal(resources.Resources.Count, resources.ReadCount);
        Assert.Equal(1, resources.MaximumReadsPerResource);
        Assert.Equal(1, resources.EnumerationCount);
    }

    /// <summary>A cancellation before preload reads nothing and leaves the next admission usable.</summary>
    [Fact]
    public void CanceledPreloadLeavesTheCaptureUnforced()
    {
        IcTreeResourceFixture resources = new();
        IcBuiltInFirmwareSource source = new(resources.Source());
        BuiltInFirmwareCatalogBindings bindings = source.CreateDeferredCatalogBindings();
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        OperationCanceledException error = Assert.Throws<OperationCanceledException>(
            () => bindings.PreloadDependencies(cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, resources.ReadCount);
        bindings.PreloadDependencies(TestContext.Current.CancellationToken);
        Assert.Equal(resources.Resources.Count, resources.ReadCount);
        Assert.Equal(1, resources.MaximumReadsPerResource);
    }

    /// <summary>Cancellation during a synchronous capture prevents its caller from accepting the load.</summary>
    [Fact]
    public void CancellationDuringCaptureRetainsTheCompletedCaptureForRetry()
    {
        IcTreeResourceFixture resources = new();
        using CancellationTokenSource cancellation = new();
        resources.OpenOverride = name =>
        {
            cancellation.Cancel();
            return new MemoryStream(resources.Resources[name], writable: false);
        };
        IcBuiltInFirmwareSource source = new(resources.Source());
        BuiltInFirmwareCatalogBindings bindings = source.CreateDeferredCatalogBindings();

        OperationCanceledException error = Assert.Throws<OperationCanceledException>(
            () => bindings.PreloadDependencies(cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        bindings.PreloadDependencies(TestContext.Current.CancellationToken);
        Assert.Equal(resources.Resources.Count, resources.ReadCount);
        Assert.Equal(1, resources.MaximumReadsPerResource);
    }

    /// <summary>Deferred admission cannot bypass the synchronous source's association refusal.</summary>
    [Fact]
    public void DeferredPreloadPreservesAssociationRefusal()
    {
        IcTreeResourceFixture resources = new();
        IcBuiltInFirmwareSource source = new(resources.Source(),
            diagnosticPolicy: BuiltInCanonicalCapabilityPolicy.Load() with { Routes = [] });
        BuiltInFirmwareCatalogBindings bindings = source.CreateDeferredCatalogBindings();
        Assert.Equal(0, resources.ReadCount);

        InvalidDataException deferred = Assert.Throws<InvalidDataException>(
            () => bindings.PreloadDependencies(TestContext.Current.CancellationToken));
        BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings> synchronous = source.CreateCatalogBindings();
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Refused>(synchronous).Refusal;
        InvalidDataException immediate = Assert.Throws<InvalidDataException>(synchronous.Require);

        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.SelectionRejected,
            "Routes.CanonicalAssociation"), refusal);
        Assert.Equal(immediate.Message, deferred.Message);
        Assert.Same(refusal, Assert.IsType<BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter>.Refused>(
            source.CreateDynamicCompiler()).Refusal);
        Assert.Equal(1, resources.MaximumReadsPerResource);
    }
}
