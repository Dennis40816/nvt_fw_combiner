// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Admits one unambiguous identity-history table per IC from its source document.</summary>
public sealed class IcIdentityAliasTests
{
    /// <summary>Duplicate previous ids, duplicate current ids and dangling targets fail closed.</summary>
    [Theory]
    [InlineData("header-crc-18-output", "normal-ctrlram-output", nameof(IcFileErrorCode.DuplicateId))]
    [InlineData("changed-old", "header-crc-offset18-output", nameof(IcFileErrorCode.DuplicateId))]
    [InlineData("changed-old", "missing-target", nameof(IcFileErrorCode.DanglingReference))]
    [InlineData("normal-ctrlram-output", "header-crc-offset18-output", nameof(IcFileErrorCode.DuplicateId))]
    public void InvalidAliasTableHasALocatedTypedRefusal(string previous, string current, string code)
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51926.yaml", "aliases:",
            "aliases:\n  -\n    previous-id: \"" + previous + "\"\n    current-id: \"" + current + "\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), Enum.Parse<IcFileErrorCode>(code));

        Assert.Equal("ic/nt51926.yaml", error.SourcePath);
        Assert.True(error.Mark.Line > 0);
    }
}
