// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.UserScripts;

internal sealed record UserScriptRequestDocument(
    int ProtocolVersion,
    string Ic,
    UserScriptRule Rule,
    UserScriptStepDocument Step,
    UserScriptRegionDocument[] Regions,
    UserScriptField[] Fields,
    UserScriptInputDocument[] Inputs,
    UserScriptRange[] Writable,
    string OutputKeyword,
    long OutputLength);

internal sealed record UserScriptStepDocument(int Number, string Phase, JsonElement Parameters);
internal sealed record UserScriptRegionDocument(string Name, string AddressSpace, long Start, long End, string Access);
internal sealed record UserScriptInputDocument(string Slot, string Path, long Length, string Sha256);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record UserScriptResultDocument
{
    public UserScriptWarningDocument[] Warnings { get; set; } = [];
    public string[] Notes { get; set; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record UserScriptWarningDocument
{
    public required string Message { get; init; }
    public string? Region { get; init; }
    public UserScriptWarningRangeDocument? Range { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record UserScriptWarningRangeDocument
{
    public required string AddressSpace { get; init; }
    public required long Start { get; init; }
    public required long End { get; init; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    AllowDuplicateProperties = false,
    WriteIndented = true)]
[JsonSerializable(typeof(UserScriptRequestDocument))]
[JsonSerializable(typeof(UserScriptResultDocument))]
internal sealed partial class UserScriptProtocolJson : JsonSerializerContext;
