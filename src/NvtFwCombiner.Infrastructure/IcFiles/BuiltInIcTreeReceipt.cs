// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.Json.Serialization;

namespace NvtFwCombiner.Infrastructure.IcFiles;

internal sealed record BuiltInIcTreeReceipt(
    string TreeDigest, int SchemaVersion, string LoaderSemanticVersion, BuiltInIcTreeReceiptFile[] Files,
    Dictionary<string, string> UnitHashes);

internal sealed record BuiltInIcTreeReceiptFile(string Path, string Sha256, bool Locked, int Length, string RawSha256);

[JsonSourceGenerationOptions(UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(BuiltInIcTreeReceipt))]
internal sealed partial class BuiltInIcTreeJsonContext : JsonSerializerContext;
