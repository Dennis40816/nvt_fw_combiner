// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

internal static partial class RepositoryBoundaryTestSupport
{

    internal static bool IsAllowedRuleCompilerCaller(string relativePath)
    {
        string path = relativePath.Replace('\\', '/');
        return path.StartsWith("src/NvtFwCombiner.Profiles/IcFiles/", StringComparison.Ordinal);
    }

    /// <summary>
    /// The wider loader and selector seam: the Saved Rule binder and the
    /// unselected IC firmware source.
    /// </summary>
    internal static bool IsAllowedRuleSeamCaller(string relativePath)
    {
        return IsAllowedRuleCompilerCaller(relativePath) || relativePath.Replace('\\', '/') is
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwarePublication.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwarePublication.Bank.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwarePublication.Dynamic.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.CtrlRam.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.CtrlRam.Ab.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.CtrlRam.Ab.Counts.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareRouteCompilation.CtrlRam.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareRouteCompilation.CtrlRam.Ab.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareRouteCompilation.BankFirmwareVersion.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareRouteCompilation.PublishedPlan.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Disclosure.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Banks.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Tools.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Runtime.Compiler.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Runtime.MapCompilation.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Static.cs" or
            "src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Static.Publication.cs" or
            "src/NvtFwCombiner.Profiles/SavedRules/SavedRuleBinder.cs";
    }

    internal static bool IsSavedRuleAdapter(string relativePath)
    {
        return relativePath.Replace('\\', '/') is
            "src/NvtFwCombiner.Infrastructure/RuleRun/SavedRuleScriptProjection.cs";
    }
}
