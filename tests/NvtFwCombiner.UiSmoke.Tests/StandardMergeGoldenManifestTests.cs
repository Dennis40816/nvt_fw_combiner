// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Locks the fingerprint-only UI manifest scope and explicit case selection.</summary>
public sealed class StandardMergeGoldenManifestTests
{
    /// <summary>Only the V2 Standard Merge Golden path executes the footer, outside the UI fingerprint runner.</summary>
    [Fact]
    public void UiFingerprintCasesExcludeFooterExecutedOnlyByV2StandardMergeGoldenPath()
    {
        using StandardMergeGoldenManifest manifest = StandardMergeGoldenManifest.Load();

        Assert.Equal(CanonicalGoldenTestData.StandardMergeFingerprintCaseIds, manifest.CaseIds());
        Assert.Equal(8, manifest.CaseIds().Length);
        InvalidDataException error = Assert.Throws<InvalidDataException>(() =>
            manifest.CaseByIc("51929", "nt51929-standard-merge-footer-20261001"));
        Assert.Contains("found 0", error.Message, StringComparison.Ordinal);
        Assert.Equal("nt51929-gen-flash",
            manifest.CaseByIc("51929", "nt51929-gen-flash").GetProperty("caseId").GetString());
    }

    /// <summary>UI callers cannot fall back to the first NT51929 case when they omit its id.</summary>
    [Fact]
    public void UiReaderRequiresExplicitCaseIdForNt51929()
    {
        using StandardMergeGoldenManifest manifest = StandardMergeGoldenManifest.Load();

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => manifest.CaseByIc("51929"));

        Assert.Equal("Canonical IC '51929' requires a case id.", error.Message);
    }
}
