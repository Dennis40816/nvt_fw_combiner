// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.RegularExpressions;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Protects the boundary between user scripts and built-in profile, IC preset and rule data.</summary>
public sealed partial class UserScriptBoundaryTests
{
    // ic-targets holds the IC families that exist only in the built tree.
    private static readonly string[] IcSourceFolders = ["ic-files", "ic-targets"];

    /// <summary>All shipped built-in and IC definitions remain free of user-script references.</summary>
    [Fact]
    public void BuiltInDefinitionsCannotReferenceUserScripts()
    {
        string root = RepositoryPaths.FindRepositoryRoot();
        string[] definitions = [.. IcSourceFolders
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, "profiles", folder), "*", SearchOption.AllDirectories))
            .Where(path => Path.GetExtension(path) is ".json" or ".yaml" or ".yml")];

        Assert.NotEmpty(definitions);
        Assert.All(definitions, path => Assert.False(ContainsScriptReference(File.ReadAllText(path), Path.GetExtension(path)),
            $"Built-in definition references a user script: {Path.GetRelativePath(root, path)}"));
    }

    /// <summary>Negative controls prove the JSON guard catches nested preset, processor and script references.</summary>
    [Theory]
    [InlineData("{\"presets\":[{\"post\":[{\"kind\":\"user-script\"}]}]}")]
    [InlineData("{\"steps\":[{\"type\":\"script\"}]}")]
    [InlineData("{\"script\":{\"name\":\"custom\",\"sha256\":\"hash\"}}")]
    [InlineData("{\"processors\":[{\"scriptName\":\"custom.py\"}]}")]
    [InlineData("{\"argv\":[\"custom.ps1\"]}")]
    public void JsonGuardDetectsForbiddenReference(string json)
    {
        Assert.True(ContainsScriptReference(json, ".json"));
    }

    /// <summary>The guard also detects user-script declarations in future YAML IC definitions.</summary>
    [Theory]
    [InlineData("presets:\n  post:\n    - kind: user-script\n")]
    [InlineData("steps:\n  - type: script\n")]
    [InlineData("script:\n  name: custom\n")]
    [InlineData("scriptName: 'custom.py'\n")]
    public void YamlGuardDetectsForbiddenReference(string yaml)
    {
        Assert.True(ContainsScriptReference(yaml, ".yaml"));
    }

    private static bool ContainsScriptReference(string text, string extension)
    {
        if (extension != ".json")
        {
            return YamlScriptReference().IsMatch(text);
        }

        using JsonDocument document = JsonDocument.Parse(text);
        return ContainsScriptReference(document.RootElement);
    }

    private static bool ContainsScriptReference(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject().Any(property => IsScriptProperty(property.Name) || ContainsScriptReference(property.Value)),
            JsonValueKind.Array => element.EnumerateArray().Any(ContainsScriptReference),
            JsonValueKind.String => IsScriptValue(element.GetString() ?? string.Empty),
            JsonValueKind.Undefined or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null => false,
            _ => throw new InvalidOperationException("Unsupported JSON token."),
        };
    }

    private static bool IsScriptProperty(string name)
    {
        return name.Equals("script", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("scripts", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("userScript", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("scriptName", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("scriptHash", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("scriptSha256", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsScriptValue(string value)
    {
        return value.Equals("user-script", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("script", StringComparison.OrdinalIgnoreCase) ||
            value.EndsWith(".py", StringComparison.OrdinalIgnoreCase) ||
            value.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex("(?mi)^\\s*(?:-\\s*)?[\"']?(?:(?:kind|type|processorKind)[\"']?\\s*:\\s*[\"']?(?:user-script|script)\\b|(?:script|scripts|userScript|scriptName|scriptHash|scriptSha256)[\"']?\\s*:)")]
    private static partial Regex YamlScriptReference();
}
