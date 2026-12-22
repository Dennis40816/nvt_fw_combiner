// Copyright (c) 2026. All rights reserved.

using System.Globalization;
using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Checks IC declaration ownership and the consumers of the embedded tree.</summary>
public sealed partial class IcFileDeclarationBoundaryTests
{
    /// <summary>Every feature declared in the customization table is findable in production source.</summary>
    [Fact]
    public void DeclaredFeatureIdsOccurInProductionSource()
    {
        string[] ids = [.. DeclaredFeatureIds()
            .Matches(ReadText("profiles/ic-files/catalog/customizations.yaml"))
            .Select(static match => match.Groups[1].Value)];
        string source = ReadProductionSources();

        Assert.NotEmpty(ids);
        Assert.All(ids, id => Assert.Contains(id, source, StringComparison.Ordinal));
    }

    [GeneratedRegex("^    id: \"([^\"]+)\"", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex DeclaredFeatureIds();

    /// <summary>IC identities have a zero budget; numeric IO occurrence counts must equal their declared numbers. Raising a declared number is caught only by diff review.</summary>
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
    [InlineData("const string ic = \"NT51928BT\";")]
    [InlineData("bool isNt51928Bt = true;")]
    [InlineData("bool isNt51950 = true;")]
    [InlineData("long start = 0x40000;")]
    [InlineData("long start = 262144L;")]
    [InlineData("long start = 0x4_0000;")]
    [InlineData("long start = V2BankReferenceAdmission.PartialFirmwareConfigStart;")]
    [InlineData("long length = PartialFirmwareConfigLength;")]
    public void GuardRejectsGeometryCopies(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        Assert.True(ViolatesBoundary("generic/IcFiles/Compiler.cs", source));
    }

    /// <summary>The postbuild catalog reader keeps a two-letter IC suffix instead of skipping the IC.</summary>
    [Fact]
    public void PostbuildCatalogIcReaderCoversSuffixedIdentity()
    {
        Assert.Equal("51928BT", RepositoryBoundaryTestSupport.CtrlRamPostbuildProfileRegex()
            .Match("\"icId\": \"NT51928BT\"").Groups["ic"].Value);
    }

    /// <summary>Declared ranges, scalar widths and byte constants remain available to generic compilers.</summary>
    [Fact]
    public void GuardAllowsDeclaredGeometryAndByteConstants()
    {
        Assert.False(ViolatesBoundary("generic/IcFiles/Compiler.cs",
            "new ByteRange(0, region.Range.Length); byte fill = 0xFF;"));
    }

    /// <summary>IC callers reuse native compatibility admission instead of rebuilding its geometry.</summary>
    [Theory]
    [InlineData("src/NvtFwCombiner.Profiles/IcFiles/IcRuleCompiler.BankReplace.cs")]
    [InlineData("src/NvtFwCombiner.Profiles/IcFiles/IcRuleCompiler.BankReplace.Reference.cs")]
    public void NativeFirmwareConfigGeometryStaysInItsAdmissionOwner(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        Assert.False(HasNativeGeometryReference(ReadText(path)));
    }

    /// <summary>Every budgeted file refuses an additional large numeric literal.</summary>
    [Theory]
    [InlineData("NvtFwCombiner.Infrastructure/IcFiles/BuiltInIcTreeSource.cs")]
    [InlineData("NvtFwCombiner.Profiles/IcFiles/IcMetadataEnvelopeAdmission.cs")]
    public void GuardRejectsGrowthInsideAnExistingNumericBudget(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        string source = ReadText("src/" + path);

        Assert.False(ViolatesBoundary(path, source));
        Assert.True(ViolatesBoundary(path, source + "\nlong start = 0x40000;"));
    }

    /// <summary>An override above the declared numeric budget is refused.</summary>
    [Theory]
    [InlineData("NvtFwCombiner.Infrastructure/IcFiles/BuiltInIcTreeSource.cs")]
    [InlineData("NvtFwCombiner.Profiles/IcFiles/IcMetadataEnvelopeAdmission.cs")]
    public void GuardRejectsOverrideAboveDeclaredNumericBudget(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        string source = ReadText("src/" + path) + "\nlong start = 0x40000;";

        Assert.True(ViolatesBoundary(path, source, NumericLimitBudget(path) + 1));
    }

    /// <summary>Removing a literal must lower that file's budget immediately, leaving no refill allowance.</summary>
    [Theory]
    [InlineData("NvtFwCombiner.Infrastructure/IcFiles/BuiltInIcTreeSource.cs")]
    [InlineData("NvtFwCombiner.Profiles/IcFiles/IcMetadataEnvelopeAdmission.cs")]
    public void GuardRejectsUnusedNumericBudget(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        string source = ReadText("src/" + path);
        Match literal = NumericTokens().Matches(source)
            .First(static match => IsGeometry(match.Groups["number"].Value));
        string reduced = source[..literal.Index] + "1" + source[(literal.Index + literal.Length)..];

        Assert.True(ViolatesBoundary(path, reduced));
        Assert.False(ViolatesBoundary(path, reduced, NumericLimitBudget(path) - 1));
    }

    /// <summary>Only the IC source, publication and typed port consume the captured tree outside its adapter.</summary>
    [Fact]
    public void BuiltInTreeCaptureHasOnlyDeclaredSourceConsumers()
    {
        string root = Path.Combine(Root.FullName, "src");
        string[] consumers = [.. Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(static path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Where(static path => File.ReadAllText(path).Contains("BuiltInIcTree", StringComparison.Ordinal))
            .Select(path => Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/'))
            .Where(static path => !path.StartsWith("NvtFwCombiner.Infrastructure/IcFiles/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)];

        Assert.Equal(
            ["NvtFwCombiner.Infrastructure/Composition/IBuiltInFirmwareSource.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwarePublication.Dynamic.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwarePublication.Static.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwarePublication.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Disclosure.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Dynamic.Banks.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.Runtime.Compiler.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.SavedRuleParents.cs",
                "NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareSource.cs"], consumers);
    }

    private static bool ViolatesBoundary(string path, string source, int? declaredBudget = null)
    {
        int baseline = NumericLimitBudget(path);
        int budget = declaredBudget ?? baseline;
        return HasForbiddenIdentity(source) || budget < 0 || budget > baseline ||
            GeometryCount(source) != budget;
    }

    private static bool HasForbiddenIdentity(string source)
    {
        return IcIdentity().IsMatch(source) || HasNativeGeometryReference(source);
    }

    private static bool HasNativeGeometryReference(string source)
    {
        return source.Contains("PartialFirmwareConfigStart", StringComparison.Ordinal) ||
            source.Contains("PartialFirmwareConfigLength", StringComparison.Ordinal);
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
