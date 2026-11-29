// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal sealed record IcRuleInventorySelection(
    string File, string Binding, string Layout, string Plan,
    ImmutableDictionary<string, IcFactValue> Facts);

internal sealed record IcRuleInventoryRoute(
    string RouteId, string IcId, string Workflow,
    ImmutableArray<IcRuleInventorySelection> Selections);

internal static partial class IcRuleRouteComparisonFixture
{
    internal static IcRuleCatalog LoadCatalog()
    {
        string root = RepositoryPaths.FromRepositoryRoot("profiles", "ic-files");
        string[] folders = ["ic", "parts", "definitions", "rules", "tools"];
        IcFileSource[] sources = [.. Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(path =>
            {
                string relative = Path.GetRelativePath(root, path);
                string folder = relative.Split(Path.DirectorySeparatorChar)[0];
                string extension = Path.GetExtension(path);
                return (folder == "schema" && extension.Equals(".json", StringComparison.OrdinalIgnoreCase)) ||
                    (folders.Contains(folder, StringComparer.Ordinal) &&
                     (extension.Equals(".yaml", StringComparison.OrdinalIgnoreCase) ||
                      extension.Equals(".yml", StringComparison.OrdinalIgnoreCase)));
            })
            .Order(StringComparer.Ordinal)
            .Select(path =>
            {
                using StreamReader reader = File.OpenText(path);
                return new IcFileSource(Path.GetRelativePath(root, path).Replace('\\', '/'), reader.ReadToEnd());
            })];
        return IcFileTreeLoader.Load(sources) switch
        {
            IcFileResult<IcRuleCatalog>.Success success => success.Value,
            IcFileResult<IcRuleCatalog>.Failure failure => throw new InvalidDataException(
                $"IC file snapshot: {failure.Error.Code} {failure.Error.SourcePath}:{failure.Error.Mark.Line} {failure.Error.Subject}"),
            _ => throw new InvalidOperationException("Unknown IC file result."),
        };
    }

    internal static ImmutableArray<IcRuleInventoryRoute> LoadRoutes()
    {
        string path = RepositoryPaths.FromRepositoryRoot("scripts", "ic_files_routes.json");
        using Stream stream = File.OpenRead(path);
        using JsonDocument document = JsonDocument.Parse(stream);
        ImmutableArray<IcRuleInventoryRoute>.Builder routes = ImmutableArray.CreateBuilder<IcRuleInventoryRoute>();
        foreach (JsonElement route in document.RootElement.GetProperty("routes").EnumerateArray())
        {
            if (!route.TryGetProperty("routeId", out JsonElement routeId))
            {
                continue;
            }

            ImmutableArray<IcRuleInventorySelection>.Builder selections =
                ImmutableArray.CreateBuilder<IcRuleInventorySelection>();
            foreach (JsonElement selection in route.GetProperty("selections").EnumerateArray())
            {
                ImmutableDictionary<string, IcFactValue>.Builder facts =
                    ImmutableDictionary.CreateBuilder<string, IcFactValue>(StringComparer.Ordinal);
                foreach (JsonProperty fact in selection.GetProperty("facts").EnumerateObject())
                {
                    facts.Add(fact.Name, fact.Value.ValueKind switch
                    {
                        JsonValueKind.Undefined => throw new InvalidDataException("Unsupported route inventory fact kind."),
                        JsonValueKind.Object => throw new InvalidDataException("Unsupported route inventory fact kind."),
                        JsonValueKind.Array => throw new InvalidDataException("Unsupported route inventory fact kind."),
                        JsonValueKind.Number => IcFactValue.Integer(fact.Value.GetInt64()),
                        JsonValueKind.True => IcFactValue.Boolean(true),
                        JsonValueKind.False => IcFactValue.Boolean(false),
                        JsonValueKind.String => IcFactValue.String(fact.Value.GetString()!),
                        JsonValueKind.Null => throw new InvalidDataException("Unsupported route inventory fact kind."),
                        _ => throw new InvalidDataException("Unsupported route inventory fact kind."),
                    });
                }

                selections.Add(new IcRuleInventorySelection(
                    selection.GetProperty("file").GetString()!,
                    selection.GetProperty("binding").GetString()!,
                    selection.GetProperty("layout").GetString()!,
                    selection.GetProperty("plan").GetString()!, facts.ToImmutable()));
            }

            routes.Add(new IcRuleInventoryRoute(routeId.GetString()!,
                route.GetProperty("ic").GetString()!, route.GetProperty("workflow").GetString()!,
                selections.ToImmutable()));
        }

        return routes.ToImmutable();
    }
}
