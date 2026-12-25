using System.Collections.Immutable;
using System.Reflection.PortableExecutable;

namespace NvtFwCombiner.Infrastructure.ExternalTools;

internal sealed record RuntimeCandidateImageFacts(Machine Machine, bool IsDll, bool HasClrHeader, PEMagic Magic);

/// <summary>Observes immutable PE headers without loading code or granting runtime trust.</summary>
internal static class RuntimeCandidateImageInspector
{
    internal static RuntimeCandidateImageFacts? Inspect(ImmutableArray<byte> snapshot)
    {
        if (snapshot.IsDefaultOrEmpty) { return null; }
        try
        {
            using PEReader reader = new(snapshot);
            return Inspect(reader);
        }
        catch (BadImageFormatException)
        {
            return null;
        }
    }

    internal static RuntimeCandidateImageFacts? Inspect(PEReader reader)
    {
        PEHeaders headers = reader.PEHeaders;
        return headers.PEHeader is not { } optional ? null : new(
            headers.CoffHeader.Machine,
            (headers.CoffHeader.Characteristics & Characteristics.Dll) != 0,
            headers.CorHeader is not null,
            optional.Magic);
    }
}
