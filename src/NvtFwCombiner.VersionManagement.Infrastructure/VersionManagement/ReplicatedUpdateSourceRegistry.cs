using NvtFwCombiner.Application.VersionManagement;
using CoreRegistry = Nvt.Core.Launcher.Integration.ReplicatedUpdateSourceRegistry;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Preserves the NFC registry port while Core owns replica selection and bounded reads.</summary>
public sealed class ReplicatedUpdateSourceRegistry : IUpdateSourceRegistry
{
    private readonly CoreExperienceTranslation _translation = new();

    /// <summary>Creates an ordered set of one to eight replicas; index zero is the primary.</summary>
    public ReplicatedUpdateSourceRegistry(IReadOnlyList<IUpdateSourceRegistry> replicas)
    {
        ArgumentNullException.ThrowIfNull(replicas);
        CoreRegistry = new CoreRegistry(
            [.. replicas.Select(replica => replica is null
                ? null!
                : new CoreExperienceDependencies.Registry(replica, _translation))]);
    }

    internal CoreRegistry CoreRegistry { get; }

    /// <inheritdoc />
    public async ValueTask<UpdateSourceRegistryLoadResult> LoadAsync(CancellationToken cancellationToken)
    {
        return _translation.ToNfc(await CoreRegistry.LoadAsync(cancellationToken).ConfigureAwait(false));
    }
}
