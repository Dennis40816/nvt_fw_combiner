using System.Text.Json;
using Nvt.Core.Launcher.Integration;
using Nvt.Core.Persistence;
using NvtFwCombiner.Application.VersionManagement;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Selects and validates strict update catalogs v1 and v2.</summary>
public sealed class FileSystemUpdateCatalogSource : IUpdateCatalogSource
{
    /// <summary>The exact configured-root catalog name.</summary>
    public const string CatalogFileName = "update-catalog.v1.json";

    /// <summary>The preferred strict Catalog v2 name for a configured root.</summary>
    public const string CatalogV2FileName = "update-catalog.v2.json";

    /// <summary>The maximum raw catalog length.</summary>
    public const int MaximumCatalogBytes = 1024 * 1024;

    private static readonly IUpdateCatalogSource V2 = UpdateSources.Catalog(
        CatalogV2FileName, MaximumCatalogBytes,
        static (bytes, digest) => Decode(bytes, digest, UpdateCatalogValidator.V2SchemaVersion));
    private static readonly IUpdateCatalogSource V1 = UpdateSources.Catalog(
        CatalogFileName, MaximumCatalogBytes,
        static (bytes, digest) => Decode(bytes, digest, UpdateCatalogValidator.CurrentSchemaVersion));
    private static readonly IUpdateCatalogSource Exact = UpdateSources.Catalog(
        CatalogFileName, MaximumCatalogBytes,
        static (bytes, digest) => Decode(bytes, digest, expectedSchemaVersion: null));

    /// <inheritdoc />
    public async ValueTask<UpdateCatalogLoadResult> LoadAsync(
        string sourceRoot,
        CancellationToken cancellationToken)
    {
        UpdateCatalogLoadResult v2 = await V2.LoadAsync(sourceRoot, cancellationToken).ConfigureAwait(false);
        return v2.Issue == UpdateCatalogLoadIssue.SourceMissing
            ? await V1.LoadAsync(sourceRoot, cancellationToken).ConfigureAwait(false)
            : v2;
    }

    /// <inheritdoc />
    public ValueTask<UpdateCatalogLoadResult> LoadCatalogAsync(
        string catalogPath,
        CancellationToken cancellationToken)
    {
        return Exact.LoadCatalogAsync(catalogPath, cancellationToken);
    }

    private static UpdateCatalogLoadResult Decode(
        ReadOnlyMemory<byte> bytes,
        string digest,
        int? expectedSchemaVersion)
    {
        using JsonDocument json = LocalJsonDocument.DeserializeStrict(
            bytes, MaximumCatalogBytes, 16, useOwnedSnapshot: true);
        JsonElement root = json.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("schemaVersion", out JsonElement schemaVersion) ||
            schemaVersion.ValueKind != JsonValueKind.Number ||
            !schemaVersion.TryGetInt32(out int version) ||
            (expectedSchemaVersion is not null && version != expectedSchemaVersion))
        {
            return new(null, UpdateCatalogLoadIssue.InvalidManifest);
        }

        UpdateCatalogValidationResult? validation = version switch
        {
            UpdateCatalogValidator.CurrentSchemaVersion when UpdateCatalogSchema.IsValid(root) =>
                UpdateCatalogValidator.Validate(JsonSerializer.Deserialize(
                    bytes.Span, VersionManagementJsonContext.Read.UpdateCatalogDocument)!),
            UpdateCatalogValidator.V2SchemaVersion when UpdateCatalogV2Schema.IsValid(root) =>
                UpdateCatalogValidator.Validate(JsonSerializer.Deserialize(
                    bytes.Span, VersionManagementJsonContext.Read.UpdateCatalogV2Document)!),
            _ => null,
        };
        return validation is { IsValid: true }
            ? new(validation.Snapshot, UpdateCatalogLoadIssue.None, new(version, digest))
            : new(null, UpdateCatalogLoadIssue.InvalidManifest);
    }
}
