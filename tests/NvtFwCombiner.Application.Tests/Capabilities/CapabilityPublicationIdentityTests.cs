using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Application.Tests.Capabilities;

/// <summary>Tests the shared comparison for one published compilation.</summary>
public sealed class CapabilityPublicationIdentityTests
{
    /// <summary>Every coordinate takes part, text is ordinal, and an uncompiled identity equals only another one.</summary>
    [Theory]
    [InlineData("route", "capability", "compilation", "token", 7, true)]
    [InlineData("Route", "capability", "compilation", "token", 7, false)]
    [InlineData("route", "other", "compilation", "token", 7, false)]
    [InlineData("route", "capability", "other", "token", 7, false)]
    [InlineData("route", "capability", null, "token", 7, false)]
    [InlineData("route", "capability", "compilation", "other", 7, false)]
    [InlineData("route", "capability", "compilation", "token", 8, false)]
    public void EveryCoordinateDecidesEquality(
        string routeId, string capability, string? compilation, string token, long revision, bool expected)
    {
        CapabilityPublicationIdentity accepted = new(
            "route", "capability", "compilation", new ResolutionToken("token"), new AuthoringRevision(7));
        CapabilityPublicationIdentity candidate = new(
            routeId, capability, compilation, new ResolutionToken(token), new AuthoringRevision(revision));

        Assert.Equal(expected, candidate == accepted);
        Assert.True(candidate == candidate with { });
    }
}
