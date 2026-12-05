// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Common FW minimum regression coverage through existing owners.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    /// <summary>The removed Common FW fixture writers cannot return beside their shared test owner.</summary>
    [Theory]
    [InlineData("IntegrityRecomputeFactsQueryTests.cs")]
    [InlineData("Nt51932CtrlRamFw200EvidenceTests.cs")]
    [InlineData("Nt51950CtrlRamFw200EvidenceTests.cs")]
    [InlineData("Nt51951CtrlRamFw200EvidenceTests.cs")]
    public void CommonFwFixtureOffsetWritesStayInTheirSharedOwner(string fileName)
    {
        string source = ReadText("tests/NvtFwCombiner.Bootstrap.Tests/" + fileName);

        Assert.False(ContainsInlineCommonFwFixtureWriter(source));
    }

    /// <summary>The guard detects every removed offset write and accepts unrelated test code.</summary>
    [Theory]
    [InlineData("image[start + FirmwareConfigLayout.CommonFwMajorVersionOffset] = major;", true)]
    [InlineData("image[start + FirmwareConfigLayout.CommonFwMinorVersionOffset] = minor;", true)]
    [InlineData("image[start + FirmwareConfigLayout.CommonFwAdditionalVersionOffset] = additional;", true)]
    [InlineData("FirmwareInspectionTestSupport.SetCommonFwVersion(image, start, 2, 0, 0);", false)]
    public void CommonFwFixtureWriterGuardRejectsInlineCopies(string source, bool expected)
    {
        ArgumentNullException.ThrowIfNull(source);
        Assert.Equal(expected, ContainsInlineCommonFwFixtureWriter(source));
    }

    private static bool ContainsInlineCommonFwFixtureWriter(string source)
    {
        return source.Contains("FirmwareConfigLayout.CommonFwMajorVersionOffset", StringComparison.Ordinal) ||
            source.Contains("FirmwareConfigLayout.CommonFwMinorVersionOffset", StringComparison.Ordinal) ||
            source.Contains("FirmwareConfigLayout.CommonFwAdditionalVersionOffset", StringComparison.Ordinal);
    }
}
