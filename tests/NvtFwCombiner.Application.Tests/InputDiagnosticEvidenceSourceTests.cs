// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Bank diagnostics retain checked source-file coordinates and unknown facts.</summary>
public sealed class InputDiagnosticEvidenceSourceTests
{
    /// <summary>The Base range and required end are shifted once; actual length describes the complete file.</summary>
    [Fact]
    public void BankEvidenceUsesCompleteSourceCoordinates()
    {
        InputDiagnosticEvidence local = new("local-reference", 0x37000, 0x40000, new ByteRange(0, 0x40000), null);
        InputDiagnosticEvidence projected = local.TranslateSource("reference-base", 0x80000, 0x100000);
        Assert.Equal(new InputDiagnosticEvidence("reference-base", 0x100000, 0xC0000,
            new ByteRange(0x80000, 0x40000), null), projected);
        Assert.Equal(new ByteRange(0, 0x40000), local.SourceRange);
    }

    /// <summary>An exact field shifts without fabricating length facts.</summary>
    [Fact]
    public void MetadataEvidenceDoesNotInventCoverage()
    {
        InputDiagnosticEvidence local = new("local-reference", null, null, new ByteRange(0x36017, 1), null);
        Assert.Equal(new InputDiagnosticEvidence("reference-base", null, null, new ByteRange(0xB6017, 1), null),
            local.TranslateSource("reference-base", 0x80000, 0x100000));
    }

    /// <summary>Empty-input evidence stays without a source range.</summary>
    [Fact]
    public void EmptyEvidenceDoesNotCreateRange()
    {
        InputDiagnosticEvidence local = new("local-reference", 0, null, null, null);
        Assert.Null(local.TranslateSource("reference-base", 0x80000, 0x100000).SourceRange);
    }

    /// <summary>Source-coordinate arithmetic cannot wrap.</summary>
    [Fact]
    public void BankTranslationRejectsOverflow()
    {
        InputDiagnosticEvidence local = new("local-reference", null, null, new ByteRange(1, 1), null);
        _ = Assert.Throws<OverflowException>(() => local.TranslateSource("reference-base", long.MaxValue, 1));
    }
}
