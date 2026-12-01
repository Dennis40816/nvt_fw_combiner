// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.UiPorts;

/// <summary>Reads the sole profile method table once per contract class, using the existing reader and schema owner.</summary>
public sealed class VendorFooterMethodsFixture
{
    /// <summary>Projects declared method values without a copied code table, algorithm list or YAML parser.</summary>
    public VendorFooterMethodsFixture()
    {
        using StreamReader reader = File.OpenText(RepositoryPaths.FromRepositoryRoot(
            "profiles", "ic-files", "tools", "integrity-methods.yaml"));
        YamlNode document = Assert.IsType<IcFileResult<YamlNode>.Success>(
            RestrictedYamlReader.Read(reader.ReadToEnd())).Value;
        using FileStream schemaStream = File.OpenRead(RepositoryPaths.FromRepositoryRoot(
            "profiles", "ic-files", "schema", "tool.schema.json"));
        using JsonDocument schema = JsonDocument.Parse(schemaStream);
        IcSchemaValidator.Validate(document, schema.RootElement);
        Methods = [.. IcDocument.Items(document, "methods").Select(static method =>
            new VendorFooterMethodChoice(checked((byte)IcDocument.Hex(IcDocument.Required(method, "method"))),
                IcDocument.Text(method, "algorithm")))];
    }

    /// <summary>The complete ordered projection; tests never maintain a second set of expected codes.</summary>
    public ImmutableArray<VendorFooterMethodChoice> Methods { get; }
}
