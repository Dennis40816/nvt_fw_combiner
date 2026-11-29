// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks source-envelope coverage admission.</summary>
public sealed class IcSourceContractAdmissionTests
{
    /// <summary>The syntax binder reads coverage instead of silently ignoring a future policy value.</summary>
    [Fact]
    public void UnknownCoverageIsRefusedByEnvelopeBinder()
    {
        YamlNode node = IcFileAssertions.Success(RestrictedYamlReader.Read("source-envelope:\n  coverage: \"unknown\"\n"));

        IcBindingException error = Assert.Throws<IcBindingException>(() => IcSourceContracts.Envelope(node));

        Assert.Equal(IcFileErrorCode.InvalidField, error.Error.Code);
        Assert.Equal("source-envelope.coverage", error.Error.Subject);
    }

    /// <summary>Unknown source coverage is refused by the complete loader before any rule can compile.</summary>
    [Fact]
    public void UnknownCoverageReturnsTypedLoaderError()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51950.yaml",
            "coverage: \"declared-ranges\"", "coverage: \"unknown\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("ic/nt51950.yaml", error.SourcePath);
        Assert.Contains("coverage", error.Subject ?? string.Empty, StringComparison.Ordinal);
    }
}
