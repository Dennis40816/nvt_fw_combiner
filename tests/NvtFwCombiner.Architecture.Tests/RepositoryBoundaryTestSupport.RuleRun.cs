// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

internal static partial class RepositoryBoundaryTestSupport
{
    internal const string RuleCompilerAdapterPath = "src/NvtFwCombiner.Infrastructure/RuleRun/IcRuleRunAdapter.Execution.cs";
    internal const string SavedRuleAdapterPath = "src/NvtFwCombiner.Infrastructure/RuleRun/IcRuleRunAdapter.cs";
    internal const string SavedRuleScriptAdapterPath = "src/NvtFwCombiner.Infrastructure/RuleRun/IcRuleRunAdapter.Scripts.cs";
    internal const string SavedRuleCodecPath = "src/NvtFwCombiner.Infrastructure/Files/SavedRuleFileCodec.cs";

    internal static bool IsAllowedRuleCompilerCaller(string relativePath)
    {
        string path = relativePath.Replace('\\', '/');
        return path.StartsWith("src/NvtFwCombiner.Profiles/IcFiles/", StringComparison.Ordinal) ||
            string.Equals(path, RuleCompilerAdapterPath, StringComparison.Ordinal);
    }

    /// <summary>
    /// The wider loader and selector seam: the run adapter, the embedded tree reader, the Saved Rule binder and the
    /// unselected IC firmware source.
    /// </summary>
    internal static bool IsAllowedRuleSeamCaller(string relativePath)
    {
        return IsAllowedRuleCompilerCaller(relativePath) || relativePath.Replace('\\', '/') is
            SavedRuleAdapterPath or
            "src/NvtFwCombiner.Infrastructure/RuleRun/IcRuleRunAdapter.Selection.cs" or
            "src/NvtFwCombiner.Infrastructure/IcFiles/BuiltInIcTreeCapture.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.CtrlRam.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.CtrlRam.Ab.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.CtrlRam.Ab.Counts.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareRouteCompilation.CtrlRam.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareRouteCompilation.CtrlRam.Ab.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareRouteCompilation.BankFirmwareVersion.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareRouteCompilation.PublishedPlan.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Disclosure.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.BankPublication.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Banks.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Compilation.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Publication.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Routes.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Tools.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Runtime.Compiler.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Runtime.MapCompilation.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Static.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Static.Publication.cs" or
            "src/NvtFwCombiner.Profiles/SavedRules/SavedRuleBinder.cs";
    }

    internal static bool IsSavedRuleAdapter(string relativePath)
    {
        return relativePath.Replace('\\', '/') is SavedRuleAdapterPath or SavedRuleScriptAdapterPath or SavedRuleCodecPath or
            "src/NvtFwCombiner.Infrastructure/Files/SavedRuleStepCodec.cs" or
            "src/NvtFwCombiner.Infrastructure/Files/SavedRuleStepCodec.Edit.cs" or
            "src/NvtFwCombiner.Infrastructure/Files/SavedRuleStepCodec.Scripts.cs" or
            "src/NvtFwCombiner.Infrastructure/Files/SavedRuleStepCodec.Validation.cs" or
            "src/NvtFwCombiner.Infrastructure/RuleRun/SavedRuleScriptProjection.cs";
    }

    internal static void AssertRuleAdapterExistsAndStaysUnregistered(string relativePath)
    {
        Assert.True(File.Exists(Path.Combine(Root.FullName, relativePath)));
        string sourceRoot = Path.Combine(Root.FullName, "src");
        string adapterRoot = Path.Combine(sourceRoot, "NvtFwCombiner.Infrastructure", "RuleRun") + Path.DirectorySeparatorChar;
        string[] outsideAdapter = [.. Directory.EnumerateFiles(sourceRoot, "*.cs", SearchOption.AllDirectories)
            .Where(static path => !HasPathSegment(path, "bin") && !HasPathSegment(path, "obj"))
            .Where(path => !path.StartsWith(adapterRoot, StringComparison.OrdinalIgnoreCase))];
        Assert.NotEmpty(outsideAdapter);
        Assert.DoesNotContain(outsideAdapter, static path =>
            File.ReadAllText(path).Contains("IcRuleRunAdapter", StringComparison.Ordinal));
    }
}
