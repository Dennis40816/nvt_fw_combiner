using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.ProfileContract.Tests;

/// <summary>Contract tests for IC identifier syntax normalization.</summary>
public sealed class IcIdentifierTests
{
    /// <summary>Canonicalizes prefix casing, whitespace, and missing NT prefixes.</summary>
    [Theory]
    [InlineData("51950", "NT51950")]
    [InlineData("NT51950", "NT51950")]
    [InlineData("nt51950", "NT51950")]
    [InlineData(" 51950 ", "NT51950")]
    [InlineData("nt51928bt", "NT51928BT")]
    public void NormalizeReturnsCanonicalNtPrefixedIdentifier(
        string value,
        string expected)
    {
        Assert.Equal(expected, IcIdentifier.Normalize(value));
    }

    /// <summary>Compiled output naming admits five digits with an optional two-letter variant.</summary>
    [Theory]
    [InlineData("NT51928", true)]
    [InlineData("NT51928BT", true)]
    [InlineData("NT51928B", false)]
    [InlineData("NT51928BTX", false)]
    [InlineData("NT51928bt", false)]
    [InlineData("NT51928B1", false)]
    [InlineData("NT5192", false)]
    public void OutputNamingIdentityAdmitsOnlyCanonicalForms(string icId, bool admitted)
    {
        Exception? refusal = Record.Exception(() =>
            CompiledOutputNamingRequirement.ValidateCanonicalIcIdentity(icId, nameof(icId)));

        Assert.Equal(admitted, refusal is null);
    }

    /// <summary>Rejects identifiers that do not contain a value.</summary>
    [Fact]
    public void NormalizeRejectsMissingIdentifier()
    {
        _ = Assert.Throws<ArgumentNullException>(() =>
            IcIdentifier.Normalize(null!));
        _ = Assert.Throws<ArgumentException>(() =>
            IcIdentifier.Normalize(" "));
    }
}
