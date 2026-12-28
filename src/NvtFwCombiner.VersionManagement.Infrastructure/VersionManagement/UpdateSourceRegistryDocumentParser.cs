using System.Text.Json;
using Nvt.Core.Launcher.Integration;
using Nvt.Core.Persistence;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Contracts.VersionManagement;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Single strict parser shared by every admitted Registry transport.</summary>
internal static class UpdateSourceRegistryDocumentParser
{
    internal const string RegistryFileName = "update-source-registry.json";
    internal const int MaximumRegistryBytes = 64 * 1024;

    internal static UpdateSourceRegistrySnapshot Decode(ReadOnlyMemory<byte> bytes, string digest)
    {
        using JsonDocument json = LocalJsonDocument.DeserializeStrict(
            bytes, MaximumRegistryBytes, 16, useOwnedSnapshot: true);
        if (!UpdateSourceRegistrySchema.IsValid(json.RootElement))
        {
            throw new JsonException("Invalid update-source registry document.");
        }

        UpdateSourceRegistryDocument document = JsonSerializer.Deserialize(
            bytes.Span, VersionManagementJsonContext.Read.UpdateSourceRegistryDocument)!;
        UpdateCatalogPublicationDocument publication = document.CatalogPublication!;
        var entries = new List<UpdateSourceRegistryEntry>(document.Entries!.Count);
        foreach (UpdateSourceRegistryEntryDocument? entry in document.Entries)
        {
            UpdateSourceRegistryEntryStatus status = entry!.Status switch
            {
                "latest" => UpdateSourceRegistryEntryStatus.Latest,
                "available" => UpdateSourceRegistryEntryStatus.Available,
                "deprecated" => UpdateSourceRegistryEntryStatus.Deprecated,
                _ => throw new JsonException("Invalid registry entry status."),
            };
            entries.Add(UpdateSourceRegistryEntry.Create(entry.CatalogPath!, status));
        }

        return UpdateSourceRegistrySnapshot.Create(
            VersionManagementCoreLimits.Value,
            CoreExperienceTranslation.Product,
            document.RegistryId!,
            document.RegistryRevision,
            document.PublishedAtUtc,
            UpdateCatalogPublicationAssertion.Create(
                publication.LatestVersion!, publication.CatalogSchemaVersion, publication.CatalogSha256!),
            digest,
            entries);
    }
}
