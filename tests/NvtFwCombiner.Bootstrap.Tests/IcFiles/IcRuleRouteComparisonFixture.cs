// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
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
    private static readonly Lazy<IcRuleCatalog> SharedCatalog = new(LoadFreshCatalog);
    private static readonly Lazy<ImmutableArray<IcRuleInventoryRoute>> SharedRoutes = new(BuildRoutes);

    /// <summary>The IC tree catalog that read-only tests share. The catalog is immutable, so one load serves every test.</summary>
    internal static IcRuleCatalog LoadCatalog()
    {
        return SharedCatalog.Value;
    }

    /// <summary>A new load of the IC tree, for a test that needs a catalog from a different capture.</summary>
    internal static IcRuleCatalog LoadFreshCatalog()
    {
        string root = RepositoryPaths.ExpandedIcTree;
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

    /// <summary>The published routes of the shared catalog, built once.</summary>
    internal static ImmutableArray<IcRuleInventoryRoute> LoadRoutes()
    {
        return SharedRoutes.Value;
    }

    private static ImmutableArray<IcRuleInventoryRoute> BuildRoutes()
    {
        // Historical test grouping labels remain in the checked migration copy.
        // Route membership, selection identities and facts come only from IC declarations.
        Dictionary<string, string> labels = LoadIndependentRoutes().ToDictionary(
            static route => route.RouteId, static route => route.Workflow, StringComparer.Ordinal);
        return [.. LoadCatalog().PublishedRoutes
            .Where(static route => !IcsWithoutV2.Ids.Contains(route.Publication.Axes.IcId))
            .Select(route => new IcRuleInventoryRoute(
            route.RouteId, route.Publication.Axes.IcId, labels[route.RouteId],
            [.. route.Publication.Selections.Select(static selection => new IcRuleInventorySelection(
                selection.SourcePath, selection.BindingId, selection.LayoutId, selection.PlanId, selection.Facts))]))];
    }
}
