// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Requires both declared TP code placements before any AB layout is admitted.</summary>
public sealed class IcAbLayoutAdmissionTests
{
    /// <summary>Each bank in every declaring IC file requires an explicit TP code reference.</summary>
    [Theory]
    [InlineData("ic/nt51929.yaml", "tpa-code")]
    [InlineData("ic/nt51929.yaml", "tpb-code")]
    [InlineData("ic/nt51950.yaml", "a-tp-code")]
    [InlineData("ic/nt51950.yaml", "b-tp-code")]
    [InlineData("ic/nt51951.yaml", "a-tp-code")]
    [InlineData("ic/nt51951.yaml", "b-tp-code")]
    public void MissingTpDeclarationHasTypedSourceError(string path, string region)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(region);

        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce(path,
            "        tp-code-region: \"" + region + "\"\n", string.Empty);

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.MissingField);

        Assert.Equal(path, error.SourcePath);
        Assert.Contains("tp-code-region", error.Subject ?? string.Empty, StringComparison.Ordinal);
        Assert.True(error.Mark.Line > 1);
        Assert.True(error.Mark.Column > 0);
    }

    /// <summary>A TP reference must resolve to physical TP code inside its own bank.</summary>
    [Theory]
    [InlineData("missing-tp", "DanglingReference")]
    [InlineData("tpb-code", "InvalidField")]
    [InlineData("a-bank", "InvalidField")]
    [InlineData("slice-steps-copy-tpa-from-tp-a-input", "InvalidField")]
    public void InvalidTpReferenceHasExactSourcePosition(string target, string code)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(code);

        const string path = "ic/nt51929.yaml";
        string replacement = "tp-code-region: \"" + target + "\"";
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce(path,
            "tp-code-region: \"tpa-code\"", replacement);
        IcFileSource changed = Assert.Single(sources, static item => item.Path == path);
        int expectedLine = changed.Text[..changed.Text.IndexOf(replacement, StringComparison.Ordinal)]
            .Count(static character => character == '\n') + 1;

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), Enum.Parse<IcFileErrorCode>(code));

        Assert.Equal(path, error.SourcePath);
        Assert.Equal(target, error.Subject);
        Assert.Equal(expectedLine, error.Mark.Line);
    }

    /// <summary>Only changing the address space of otherwise valid TP code reaches the space-specific rule.</summary>
    [Fact]
    public void TpCodeAddressSpaceMustMatchItsBank()
    {
        const string path = "ic/nt51929.yaml";
        IcFileSource[] sources = TpCodeWithSpace("reference-base");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal(path, error.SourcePath);
        Assert.Equal("banks.tp-code-region.space", error.Subject);
        Assert.True(error.Mark.Line > 1);
    }

    /// <summary>The same physical TP declaration in flash passes with its original bounds and ownership.</summary>
    [Fact]
    public void TpCodeInItsBankSpaceRetainsAllOtherFacts()
    {
        _ = IcFileAssertions.Success(IcFileTreeLoader.Load(TpCodeWithSpace("flash")));
    }

    /// <summary>Bank start spelling does not alter its numeric origin.</summary>
    [Fact]
    public void PaddedBankStartRetainsItsNumericOrigin()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51929.yaml",
            "start: \"0x40000\"", "start: \"0x040000\"");

        _ = IcFileAssertions.Success(IcFileTreeLoader.Load(sources));
    }

    /// <summary>An AB plan cannot evade TP admission by deleting the entire bank array.</summary>
    [Fact]
    public void AbPlanWithoutBanksFailsClosed()
    {
        const string banks = "banks:\n      -\n        id: \"a-bank\"\n        start: \"0x0\"\n" +
            "        tp-code-region: \"tpa-code\"\n      -\n        id: \"b-bank\"\n" +
            "        start: \"0x40000\"\n        tp-code-region: \"tpb-code\"";
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51929.yaml", banks, "banks: []");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.MissingField);

        Assert.Equal("ic/nt51929.yaml", error.SourcePath);
        Assert.Equal("banks.tp-code-region", error.Subject);
        Assert.True(error.Mark.Line > 1);
    }

    /// <summary>One remaining bank cannot satisfy the shared schema's A/B pair requirement.</summary>
    [Fact]
    public void OneBankFailsSchemaAdmission()
    {
        const string bank = "      -\n        id: \"b-bank\"\n        start: \"0x40000\"\n" +
            "        tp-code-region: \"tpb-code\"\n";
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51929.yaml", bank, string.Empty);

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("ic/nt51929.yaml", error.SourcePath);
        Assert.True(error.Mark.Line > 1);
    }

    /// <summary>Includes preserve both declared bank ranges without deriving addresses from an IC name.</summary>
    [Fact]
    public void IncludedTpDeclarationsRetainTheirAddressSpacesAndRanges()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(IcFileTreeLoaderTests.Snapshot()));
        IcLayout layout = catalog.Ics["ic/nt51929.yaml"].Layouts["nt51929-ab-merge-512k-ab-merge-ic-count1"];
        IcRegion[] code = [.. layout.Banks.Select(bank => layout.Regions[bank.TpCodeRegion!])];

        Assert.Equal<string>(["tpa-code", "tpb-code"], code.Select(static region => region.Id));
        Assert.Equal<string>(["flash", "flash"], code.Select(static region => region.Space));
        Assert.Equal<long>([0x7000, 0x47000], code.Select(static region => region.Range.Start));
        Assert.Equal<long>([0x40000, 0x80000], code.Select(static region => region.Range.EndExclusive));
    }

    private static IcFileSource[] TpCodeWithSpace(string space)
    {
        return IcFileTreeLoaderTests.ReplaceOnce("parts/nt51929.facts.yaml",
            "id: \"tpa-code\"\n        space: \"flash\"",
            "id: \"tpa-code\"\n        space: \"" + space + "\"");
    }
}
