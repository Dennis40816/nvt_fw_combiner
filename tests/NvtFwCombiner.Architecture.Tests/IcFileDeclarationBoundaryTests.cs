// Copyright (c) 2026. All rights reserved.

using System.Globalization;
using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Keeps IC identities and numeric bank geometry in declarations on the IC-file path.</summary>
public sealed partial class IcFileDeclarationBoundaryTests
{
    /// <summary>IC identities have a zero budget; existing numeric IO limits have a decreasing occurrence budget.</summary>
    [Fact]
    public void IcFileSourcesContainNoIcNamesOrBankGeometry()
    {
        string root = Path.Combine(Root.FullName, "src");
        string[] violations = [.. Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(static path => path.Contains(Path.DirectorySeparatorChar + "IcFiles" + Path.DirectorySeparatorChar,
                StringComparison.Ordinal))
            .Select(path => (Path: Path.GetRelativePath(root, path).Replace('\\', '/'),
                Source: ReadText(Path.GetRelativePath(Root.FullName, path))))
            .Where(static item => ViolatesBoundary(item.Path, item.Source))
            .Select(static item => item.Path).Order(StringComparer.Ordinal)];

        Assert.Empty(violations);
    }

    /// <summary>Identity and geometry additions fail the same predicate, including decimal and separated literals.</summary>
    [Theory]
    [InlineData("const string ic = \"NT51950\";")]
    [InlineData("const string route = \"nt51929-ab-merge\";")]
    [InlineData("bool isNt51950 = true;")]
    [InlineData("long start = 0x40000;")]
    [InlineData("long start = 262144L;")]
    [InlineData("long start = 0x4_0000;")]
    [InlineData("long start = V2BankReferenceAdmission.PartialFirmwareConfigStart;")]
    public void GuardRejectsGeometryCopies(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        Assert.True(ViolatesBoundary("generic/IcFiles/Compiler.cs", source));
    }

    /// <summary>Declared ranges, scalar widths and byte constants remain available to generic compilers.</summary>
    [Fact]
    public void GuardAllowsDeclaredGeometryAndByteConstants()
    {
        Assert.False(ViolatesBoundary("generic/IcFiles/Compiler.cs",
            "new ByteRange(0, region.Range.Length); byte fill = 0xFF;"));
    }

    /// <summary>A new address cannot grow an existing capture-size budget either.</summary>
    [Fact]
    public void GuardRejectsGrowthInsideAnExistingNumericBudget()
    {
        string source = string.Join('\n', Enumerable.Repeat("long start = 0x40000;", 6));

        Assert.True(ViolatesBoundary("NvtFwCombiner.Infrastructure/IcFiles/BuiltInIcTreeSource.cs", source));
    }

    private static bool ViolatesBoundary(string path, string source)
    {
        return HasForbiddenIdentity(source) || GeometryCount(source) > NumericLimitBudget(path);
    }

    private static bool HasForbiddenIdentity(string source)
    {
        return IcIdentity().IsMatch(source) || source.Contains("V2BankReferenceAdmission.PartialFirmwareConfig",
            StringComparison.Ordinal);
    }

    private static int GeometryCount(string source)
    {
        return NumericTokens().Matches(source).Count(static match => IsGeometry(match.Groups["number"].Value));
    }

    private static int NumericLimitBudget(string path)
    {
        // Only capture/envelope size limits and a read buffer remain, never bank geometry.
        // Lower these counts when removing a literal; do not raise or transfer the budgets.
        return path switch
        {
            "NvtFwCombiner.Infrastructure/IcFiles/BuiltInIcTreeSource.cs" => 5,
            "NvtFwCombiner.Profiles/IcFiles/IcMetadataEnvelopeAdmission.cs" => 2,
            _ => 0,
        };
    }

    private static bool IsGeometry(string token)
    {
        string digits = token.Replace("_", string.Empty, StringComparison.Ordinal);
        bool hex = digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
        return digits.Length > 0 && (!ulong.TryParse(hex ? digits[2..] : digits,
            hex ? NumberStyles.AllowHexSpecifier : NumberStyles.None, CultureInfo.InvariantCulture, out ulong value) || value > byte.MaxValue);
    }

    [GeneratedRegex(@"nt[0-9]{5}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IcIdentity();

    // Skip comments and quoted values; only numeric C# tokens count as geometry.
    [GeneratedRegex("//[^\\r\\n]*|/\\*[\\s\\S]*?\\*/|\"(?:\\\\.|[^\"\\\\])*\"|'(?:\\\\.|[^'\\\\])*'|\\b(?<number>0[xX][0-9a-fA-F_]+|[0-9][0-9_]*)(?:[uUlL]*)\\b", RegexOptions.CultureInvariant)]
    private static partial Regex NumericTokens();
}
