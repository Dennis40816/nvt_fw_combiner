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
        string[] folders = ["ic", "parts", "definitions", "rules", "tools", "catalog"];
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
        // Historical test grouping labels remain in the checked migration copy.
        // Route membership, selection identities and facts come only from IC declarations.
        using Stream stream = File.OpenRead(RepositoryPaths.FromRepositoryRoot("scripts", "ic_files_routes.json"));
        using JsonDocument inventory = JsonDocument.Parse(stream);
        Dictionary<string, string> labels = inventory.RootElement.GetProperty("routes").EnumerateArray()
            .Where(static row => row.TryGetProperty("routeId", out _)).ToDictionary(
                static row => row.GetProperty("routeId").GetString()!,
                static row => row.GetProperty("workflow").GetString()!, StringComparer.Ordinal);
        return [.. LoadCatalog().PublishedRoutes.Select(route => new IcRuleInventoryRoute(
            route.RouteId, route.Publication.Axes.IcId, labels[route.RouteId],
            [.. route.Publication.Selections.Select(static selection => new IcRuleInventorySelection(
                selection.SourcePath, selection.BindingId, selection.LayoutId, selection.PlanId, selection.Facts))]))];
    }
}
