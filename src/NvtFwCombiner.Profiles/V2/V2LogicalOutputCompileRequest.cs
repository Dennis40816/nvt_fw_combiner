using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Profiles.V2;

/// <summary>One concrete immutable input binding supplied for explicit mapping compilation.</summary>
internal sealed record V2ExplicitMappingInputBinding(
    string BindingId,
    string SlotId,
    long ExactLengthBytes);

/// <summary>Typed General Merge overlay containing one exact initializer and explicit mappings.</summary>
internal sealed class V2LogicalOutputCompileRequest : V2ExplicitMappingCompileRequest
{
    internal V2LogicalOutputCompileRequest(
        GeneralMergeOutputInitializer outputInitializer,
        IEnumerable<V2ExplicitMappingInputBinding> bindings,
        IEnumerable<ExplicitMapping> mappings)
        : base(bindings, mappings)
    {
        ArgumentNullException.ThrowIfNull(outputInitializer);
        OutputInitializer = outputInitializer;
    }

    /// <summary>Requested exact final logical output initialization.</summary>
    internal GeneralMergeOutputInitializer OutputInitializer { get; }

}
