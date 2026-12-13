// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Capabilities;

/// <summary>Resolves the applicable declarations once for each admitted IC.</summary>
public sealed class FeatureCatalog
{
    private readonly ImmutableDictionary<string, ImmutableArray<FeatureState>> _states;

    /// <summary>Captures the declarations published for each catalog member in table order.</summary>
    public FeatureCatalog(IEnumerable<KeyValuePair<string, ImmutableArray<FeatureDefinition>>> definitionsByIc)
    {
        ArgumentNullException.ThrowIfNull(definitionsByIc);
        _states = definitionsByIc.ToImmutableDictionary(static pair => pair.Key,
            static pair => pair.Value.Select(definition => Resolve(definition, pair.Key)).ToImmutableArray(),
            StringComparer.Ordinal);
    }

    /// <summary>Resolves one applicable declaration. No switch can disable a required feature.</summary>
    internal static FeatureState Resolve(FeatureDefinition definition, string ic)
    {
        bool enabled = definition.DefaultEnabled is not bool fallback
            || definition.ByIc.GetValueOrDefault(ic, fallback);
        return new FeatureState(definition, enabled, DisabledByUser: false);
    }

    /// <summary>Returns the scoped states, including disabled entries, without changing workflow support.</summary>
    public ImmutableArray<FeatureState> For(string ic, FeatureScope scope)
    {
        return _states.TryGetValue(IcIdentifier.Normalize(ic), out ImmutableArray<FeatureState> states)
            ? [.. states.Where(state => (state.Definition.Scopes & scope) != 0)]
            : [];
    }
}
