// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Keeps the approved override/reload seam unselected until its Application lifecycle is integrated.</summary>
public sealed partial class IcOverrideIsolationTests
{
    // Delete only when the owner-approved Application user-folder lifecycle,
    // provenance-aware output/reporting and base-change confirmation are wired
    // and their integration tests replace this temporary no-production-use gate.
    /// <summary>No production consumer outside the seam may select its new services or snapshots yet.</summary>
    [Fact]
    public void OverrideAndReloadRemainUnselectedByProduction()
    {
        string root = Path.Combine(Root.FullName, "src");
        string[] consumers = [.. Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(static path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Select(path => (Path: Path.GetRelativePath(root, path).Replace('\\', '/'), Source: File.ReadAllText(path)))
            .Where(static item => IsForbiddenConsumer(item.Path, item.Source)).Select(static item => item.Path)];

        Assert.Empty(consumers);
    }

    /// <summary>A synthetic composition-root call is detected, while declarations inside the seam are allowed.</summary>
    [Fact]
    public void IsolationGateDetectsAProductionSelection()
    {
        const string source = "IcTreeReloader.Create(sources, user, bases);";

        Assert.True(IsForbiddenConsumer("NvtFwCombiner.Bootstrap/CompositionRoot.cs", source));
        Assert.False(IsForbiddenConsumer("NvtFwCombiner.Profiles/IcReload/IcTreeReloader.cs", source));
    }

    /// <summary>Only the factory, IC source and typed port consume the captured tree outside its adapter.</summary>
    [Fact]
    public void BuiltInTreeCaptureHasOnlyDeclaredSourceConsumers()
    {
        string root = Path.Combine(Root.FullName, "src");
        string[] consumers = [.. Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(static path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Where(static path => File.ReadAllText(path).Contains("BuiltInIcTree", StringComparison.Ordinal))
            .Select(path => Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/'))
            .Where(static path => !path.StartsWith("NvtFwCombiner.Infrastructure/IcFiles/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)];

        Assert.Equal(
            ["NvtFwCombiner.Bootstrap/CompositionHostServices.FirmwareSource.cs",
                "NvtFwCombiner.Infrastructure/Composition/IBuiltInFirmwareSource.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Disclosure.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Banks.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Compilation.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Logical.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Routes.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Runtime.Compiler.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.SavedRuleParents.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Static.Publication.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.cs"], consumers);
    }

    private static bool IsForbiddenConsumer(string path, string source)
    {
        return !path.StartsWith("NvtFwCombiner.Infrastructure/IcFiles/BuiltInIcTree", StringComparison.Ordinal) &&
            !path.StartsWith("NvtFwCombiner.Profiles/IcOverrides/", StringComparison.Ordinal) &&
            !path.StartsWith("NvtFwCombiner.Profiles/IcReload/", StringComparison.Ordinal) && ForbiddenSymbols().IsMatch(source);
    }

    [GeneratedRegex(@"\b(IcTreeReloader|IcTreeSnapshot|IcOverrideApplier|IcOverrideReader|IcOverrideValidator|IcSnapshotUnit)\b|NvtFwCombiner\.Profiles\.(IcOverrides|IcReload)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ForbiddenSymbols();
}
