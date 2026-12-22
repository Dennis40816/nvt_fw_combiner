using UpdateSourceRegistryLoadResult = Nvt.Core.Launcher.Integration.UpdateSourceRegistryLoadResult;
using IUpdateSourceRegistry = Nvt.Core.Launcher.Integration.IUpdateSourceRegistry;
using CoreRegistry = Nvt.Core.Launcher.Integration.ReplicatedUpdateSourceRegistry;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Forwards the configured registry ports to Core's replica reader.</summary>
public sealed class ReplicatedUpdateSourceRegistry : IUpdateSourceRegistry
{
    private readonly CoreRegistry _registry;

    /// <summary>Creates an ordered set of one to eight replicas; index zero is the primary.</summary>
    public ReplicatedUpdateSourceRegistry(IReadOnlyList<IUpdateSourceRegistry> replicas)
    {
        _registry = new(replicas);
    }

    /// <inheritdoc />
    public ValueTask<UpdateSourceRegistryLoadResult> LoadAsync(CancellationToken cancellationToken)
    {
        return _registry.LoadAsync(cancellationToken);
    }
}
