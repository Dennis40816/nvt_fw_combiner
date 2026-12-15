using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.FirmwareFamilies;

internal static partial class FirmwareFamilyResolutionNormalizer
{
    private sealed record MapInput(int Index, FirmwareImageMapDocument Document)
    {
        internal string Path => $"imageMaps[{Index}]";
    }

    private sealed record AliasDeclaration(
        string Path,
        FirmwareFactAliasDocument Document,
        FirmwareMapFactKey TargetKey,
        FirmwareMapFactKey SourceKey);

    private sealed record ResolvedFact<TFact>(
        FirmwareMapFactKey EffectiveKey,
        TFact Value,
        IReadOnlyList<AliasDeclaration> AliasChain)
        where TFact : class, IFirmwareMapFact;

    private static Dictionary<FirmwareMapFactKey, ResolvedFact<TFact>> ResolveFacts<TFact>(
        Dictionary<FirmwareMapFactKey, TFact> direct,
        Dictionary<FirmwareMapFactKey, AliasDeclaration> aliases,
        IEnumerable<FirmwareMapFactKey> expected)
        where TFact : class, IFirmwareMapFact
    {
        foreach (AliasDeclaration alias in aliases.Values)
        {
            if (direct.ContainsKey(alias.TargetKey))
            {
                throw Error(alias.Path, $"Alias target '{DescribeKey(alias.TargetKey)}' also has a direct provider.");
            }
        }

        foreach (AliasDeclaration alias in aliases.Values)
        {
            if (!direct.ContainsKey(alias.SourceKey) && !aliases.ContainsKey(alias.SourceKey))
            {
                throw Error($"{alias.Path}.source", $"Fact '{DescribeKey(alias.SourceKey)}' has no direct provider or alias.");
            }
        }

        FirmwareMapFactKey[] ordered = AcyclicDependencyGraph.Sort(
            expected,
            key => aliases.TryGetValue(key, out AliasDeclaration? alias) ? [alias.SourceKey] : [],
            (sourceKey, cycleKey) => Error(
                $"{aliases[sourceKey].Path}.source",
                $"Fact alias cycle includes '{DescribeKey(cycleKey)}'."));
        Dictionary<FirmwareMapFactKey, ResolvedFact<TFact>> resolved = [];
        foreach (FirmwareMapFactKey key in ordered)
        {
            if (direct.TryGetValue(key, out TFact? value))
            {
                resolved.Add(key, new ResolvedFact<TFact>(key, value, []));
                continue;
            }

            AliasDeclaration alias = aliases[key];
            ResolvedFact<TFact> source = resolved[alias.SourceKey];
            resolved.Add(key, new ResolvedFact<TFact>(key, source.Value, [alias, .. source.AliasChain]));
        }

        return resolved;
    }
}
