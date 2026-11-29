// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.ProfileContract.Tests.IcOverrides;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Pins index scope through the loader that supplies document kinds and source marks.</summary>
public sealed partial class IcFileIdIndexTests
{
    /// <summary>Two files cannot declare the same root definition identity.</summary>
    [Fact]
    public void DuplicateDefinitionIdsAcrossTwoFilesAreRefusedByTheLoader()
    {
        IcFileSource[] sources = [.. IcOverrideTestData.Sources(),
            new IcFileSource("definitions/duplicate.yaml", IcOverrideTestData.Definition)];

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.DuplicateId);

        Assert.Equal("word", error.Subject);
        Assert.Equal("definition", error.RelatedSubject);
        Assert.True(error.SourcePath is "definitions/word.yaml" or "definitions/duplicate.yaml");
    }

    /// <summary>An IC identity cannot be repeated by a second IC file.</summary>
    [Fact]
    public void DuplicateIcIdentityAcrossTwoIcFilesIsRefusedByTheLoader()
    {
        IcFileSource[] sources = [.. IcOverrideTestData.Sources(),
            new IcFileSource("ic/alias.yaml", IcOverrideTestData.Ic("A", true))];

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.DuplicateId);

        Assert.Equal("A", error.Subject);
        Assert.Equal("ic", error.RelatedSubject);
        Assert.True(error.SourcePath is "ic/a.yaml" or "ic/alias.yaml");
    }

    /// <summary>Root identifiers belong to their kind, so a part and definition may share one.</summary>
    [Fact]
    public void SameRootIdInPartAndDefinitionKindsIsAllowedByTheLoader()
    {
        IcFileSource[] sources = [.. IcOverrideTestData.Sources().Select(static source => source.Path == "parts/common.yaml"
            ? source with { Text = source.Text.Replace("part: \"common\"", "part: \"word\"", StringComparison.Ordinal) }
            : source)];

        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(sources));

        Assert.Equal(3, catalog.Ics.Count);
        Assert.Equal("u8", IcDocument.Text(Assert.Single(catalog.Ics["ic/a.yaml"].Layouts["main"].Fields).Resolved.Declaration, "decoder"));
    }

    /// <summary>Local layout and binding identifiers may repeat in different IC documents.</summary>
    [Fact]
    public void SameLocalIdsAcrossTwoIcsAreAllowedByTheLoader()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcOverrideTestData.Sources()));

        Assert.Equal(catalog.Ics["ic/a.yaml"].Layouts["main"].Id, catalog.Ics["ic/b.yaml"].Layouts["main"].Id);
        Assert.Equal(catalog.Ics["ic/a.yaml"].Bindings["merge"].Id, catalog.Ics["ic/b.yaml"].Bindings["merge"].Id);
    }
}
