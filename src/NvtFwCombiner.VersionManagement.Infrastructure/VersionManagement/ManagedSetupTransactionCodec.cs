using System.Text.Json;
using Nvt.Core.Persistence;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Single strict bounded codec shared by the Setup writer and recovery reader.</summary>
internal static class ManagedSetupTransactionCodec
{
    internal const int MaximumDocumentBytes = 64 * 1024;

    private static readonly VersionManagementJsonContext JsonContext =
        VersionManagementJsonContext.Create(16, writeIndented: true);

    internal static ManagedSetupTransactionDocument? Parse(ReadOnlyMemory<byte> bytes)
    {
        try
        {
            using JsonDocument document = LocalJsonDocument.DeserializeStrict(
                bytes, MaximumDocumentBytes, 16, useOwnedSnapshot: true);
            return ManagedSetupTransactionSchema.IsValid(document.RootElement)
                ? JsonSerializer.Deserialize(
                    document.RootElement,
                    JsonContext.ManagedSetupTransactionDocument)
                : null;
        }
        catch (Exception exception) when (exception is
            JsonException or InvalidDataException or InvalidOperationException)
        {
            return null;
        }
    }

    internal static byte[] Serialize(ManagedSetupTransactionDocument marker)
    {
        ArgumentNullException.ThrowIfNull(marker);
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(
            marker,
            JsonContext.ManagedSetupTransactionDocument);
        return Parse(bytes) is not null
            ? bytes
            : throw new InvalidDataException("Setup marker violated its canonical schema.");
    }
}
