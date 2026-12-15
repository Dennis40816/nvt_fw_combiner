using System.Reflection;
using System.Text.Json;
using Json.Schema;

namespace NvtFwCombiner.Infrastructure.Bundles;

/// <summary>Validates retained configuration contracts against closed Draft 2020-12 schemas.</summary>
internal static class ProfileBundleSchemaValidator
{
    private const string Draft202012SchemaId = "https://json-schema.org/draft/2020-12/schema";
    private static readonly Lock SchemaBuildLock = new();

    private static readonly EvaluationOptions EvaluationOptions = new()
    {
        OutputFormat = OutputFormat.Flag,
        RequireFormatValidation = true,
    };

    internal static JsonSchema LoadEmbeddedSchema(
        Type assemblyMarker,
        string resourceName,
        string schemaId,
        string missingResourceMessage)
    {
        Assembly assembly = assemblyMarker.Assembly;
        using Stream stream = assembly.GetManifestResourceStream(resourceName) ??
            throw new InvalidOperationException(missingResourceMessage);
        using var document = JsonDocument.Parse(stream);
        return ParseSchema(resourceName, schemaId, document.RootElement);
    }

    internal static JsonSchema ParseSchema(string schemaPath, string schemaId, JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw Error(schemaPath, "Bundle schema root must be an object.");
        }

        ValidateRequiredRootString(root, "$schema", Draft202012SchemaId, schemaPath);
        ValidateRequiredRootString(root, "$id", schemaId, schemaPath);
        ValidateSchemaReferences(root, isRoot: true, schemaPath);

        // Local-only references make every built schema fully resolved, so evaluating it later writes no
        // shared state. Meta-validation and build run one at a time (ADR 0075): they read library-global
        // registries. Configuration owners retain the resulting validated schema instances.
        lock (SchemaBuildLock)
        {
            EvaluationResults metaValidation = MetaSchemas.Draft202012.Evaluate(root, EvaluationOptions);
            if (!metaValidation.IsValid)
            {
                throw Error(schemaPath, "Bundle schema does not satisfy Draft 2020-12.");
            }

            try
            {
                return JsonSchema.FromText(root.GetRawText(), new BuildOptions
                {
                    SchemaRegistry = new SchemaRegistry(),
                });
            }
            catch (JsonSchemaException exception)
            {
                throw Error(schemaPath, "Bundle schema could not be parsed.", exception);
            }
            catch (JsonException exception)
            {
                throw Error(schemaPath, "Bundle schema could not be parsed.", exception);
            }
        }
    }

    internal static bool IsInstanceValid(
        JsonSchema schema,
        JsonElement document)
    {
        ArgumentNullException.ThrowIfNull(schema);
        return schema.Evaluate(document, EvaluationOptions).IsValid;
    }

    private static void ValidateRequiredRootString(
        JsonElement root,
        string propertyName,
        string expectedValue,
        string entryPath)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement property) ||
            property.ValueKind != JsonValueKind.String ||
            !StringComparer.Ordinal.Equals(property.GetString(), expectedValue))
        {
            throw Error(entryPath, $"Bundle schema requires {propertyName} '{expectedValue}'.");
        }
    }

    private static void ValidateSchemaReferences(JsonElement element, bool isRoot, string entryPath)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                ValidateSchemaReferences(item, isRoot: false, entryPath);
            }

            return;
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (property.Name is "$ref" or "$dynamicRef" or "$recursiveRef")
                {
                    if (property.Value.ValueKind != JsonValueKind.String ||
                        !property.Value.GetString()!.StartsWith('#'))
                    {
                        throw Error(entryPath, $"Bundle schema {property.Name} must be a local fragment reference.");
                    }
                }
                else if (!isRoot && property.Name is "$id" or "$schema")
                {
                    throw Error(entryPath, $"Bundle schema cannot declare nested {property.Name}.");
                }

                ValidateSchemaReferences(property.Value, isRoot: false, entryPath);
            }
        }
    }

    private static InvalidDataException Error(string entryPath, string message, Exception? innerException = null)
    {
        return new InvalidDataException($"Bundle schema validation failed for '{entryPath}': {message}", innerException);
    }

}
