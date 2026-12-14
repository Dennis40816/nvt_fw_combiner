using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.Composition;

internal abstract class V2ExplicitMappingCompileRequest
{
    protected V2ExplicitMappingCompileRequest(
        IEnumerable<V2ExplicitMappingInputBinding> bindings,
        IEnumerable<ExplicitMapping> mappings)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(mappings);
        Bindings = Array.AsReadOnly([.. bindings]);
        Mappings = Array.AsReadOnly([.. mappings]);
    }

    internal IReadOnlyList<V2ExplicitMappingInputBinding> Bindings { get; }

    internal IReadOnlyList<ExplicitMapping> Mappings { get; }
}
