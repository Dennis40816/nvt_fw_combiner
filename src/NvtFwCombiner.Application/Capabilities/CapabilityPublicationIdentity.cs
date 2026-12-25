using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Application.Capabilities;

/// <summary>
/// The one comparison for "do these belong to the same published compilation". A null compilation
/// fingerprint means that a prerequisite still prevents compilation, and equals only another null.
/// </summary>
internal readonly record struct CapabilityPublicationIdentity(
    string RouteId,
    string CapabilityFingerprint,
    string? CompilationFingerprint,
    ResolutionToken ResolutionToken,
    AuthoringRevision AuthoringRevision)
{
    internal static CapabilityPublicationIdentity From(ResolvedCapability capability, AuthoringRevision revision)
    {
        return new(capability.Identity.RouteId, capability.CapabilityFingerprint,
            capability.CompiledComposition.CompilationFingerprint, capability.ResolutionToken, revision);
    }

    internal static CapabilityPublicationIdentity From(
        AuthoringCapabilityRoute route, ResolutionToken token, AuthoringRevision revision)
    {
        return new(route.Identity.RouteId, route.CapabilityFingerprint, route.CompilationFingerprint, token, revision);
    }
}
