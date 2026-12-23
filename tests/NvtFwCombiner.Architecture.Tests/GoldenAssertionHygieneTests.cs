// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.RegularExpressions;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>A failing firmware comparison must not print firmware: this repository and its CI logs are public.</summary>
public sealed partial class GoldenAssertionHygieneTests
{
    // Another open change was editing these when GoldenAssert arrived. Remove each entry once its file uses it.
    private static readonly string[] _notYetConverted =
    [
        "tests/NvtFwCombiner.Bootstrap.Tests/AbMergeGoldenRegressionTests.PublicHost.cs",
        "tests/NvtFwCombiner.Bootstrap.Tests/AcceptedExecutionAdmissionTests.cs",
        "tests/NvtFwCombiner.Bootstrap.Tests/AcceptedSessionFileIdentityTests.cs",
        "tests/NvtFwCombiner.Bootstrap.Tests/BundleCliCommandTests.cs",
        "tests/NvtFwCombiner.Bootstrap.Tests/CliFooterOptionTests.cs",
        "tests/NvtFwCombiner.Bootstrap.Tests/CliReportReceiptTests.cs",
        "tests/NvtFwCombiner.Bootstrap.Tests/CtrlRamDirectTpGoldenExecutionTests.cs",
        "tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleGoldenExecutionTests.Overlay.cs",
        "tests/NvtFwCombiner.Bootstrap.Tests/IcFiles/IcRuleRouteComparisonTests.Nt51951InputChecks.cs",
        "tests/NvtFwCombiner.Bootstrap.Tests/VendorFooterSharedHostTests.AcceptedFlows.cs",
        "tests/NvtFwCombiner.GoldenRegression.Tests/CtrlRamVendorFooterBaseGoldenTests.cs",
        "tests/NvtFwCombiner.GoldenRegression.Tests/StandardMergeWorkbenchGoldenTests.cs",
        "tests/NvtFwCombiner.UiSmoke.Tests/ShellViewModelTests.AbCtrlRamAuthoring.cs",
    ];

    /// <summary>No fixture-loading test compares bytes or dumps a report through xUnit.</summary>
    [Fact]
    public void TestsThatLoadFirmwareFixturesDoNotPrintFirmwareOnFailure()
    {
        Assert.Matches(PrintsFirmware(), "Assert.Equal(expected, result.OutputBytes.ToArray());");
        Assert.Matches(PrintsFirmware(), "Assert.Equal(File.ReadAllBytes(path), actual);");
        Assert.Matches(PrintsFirmware(), "Assert.Equal(expected.AsSpan(0, 4).ToArray(),\n actual);");
        Assert.Matches(PrintsFirmware(), "Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));");
        Assert.DoesNotMatch(PrintsFirmware(), "Assert.Equal(4, result.OutputBytes.Length);");
        Assert.DoesNotMatch(PrintsFirmware(), "Assert.Equal(stamp, FileStamp.FromBytes(File.ReadAllBytes(path)));");
        Assert.DoesNotMatch(PrintsFirmware(), "Assert.Equal(9, Count(a.AsSpan(0, 4), b.AsSpan(0, 4)));");
        Assert.Matches(PrintsFirmware(), "Assert.Equal<byte>(expected, actual);");
        Assert.True(ComparesByteArrayVariables("byte[] expected = Read();\nAssert.Equal(expected, actual);"));
        Assert.True(ComparesByteArrayVariables("byte[] actual = Read();\nAssert.Equal(Load(path), actual);"));
        Assert.False(ComparesByteArrayVariables("byte[] data = Read();\nAssert.Equal(data.Length, Count(data));"));

        string root = RepositoryPaths.FindRepositoryRoot();
        string[] violations =
        [
            .. Directory.EnumerateFiles(Path.Combine(root, "tests"), "*.cs", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
                .Where(static path => !path.Split('/').Any(static part => part is "bin" or "obj") &&
                    !path.EndsWith("/GoldenAssertionHygieneTests.cs", StringComparison.Ordinal) &&
                    !_notYetConverted.Contains(path, StringComparer.Ordinal))
                .Where(path =>
                {
                    string source = File.ReadAllText(Path.Combine(root, path));
                    // Fixture-loading tests call the shared helpers, which name no loader themselves.
                    return (path.StartsWith("tests/NvtFwCombiner.TestSupport/", StringComparison.Ordinal) ||
                        LoadsFirmwareFixtures().IsMatch(source)) &&
                        (PrintsFirmware().IsMatch(source) || ComparesByteArrayVariables(source));
                }),
        ];

        Assert.True(
            violations.Length == 0,
            "Use GoldenAssert (bytes) or CompositionExecutionTestSupport.FormatIssues (reports) in:\n" +
            string.Join('\n', violations));
    }

    // Byte arrays held in variables print their content too. The text carries no types, so this takes the byte[]
    // declarations of the same file and looks for one of those names as an argument of Assert.Equal or NotEqual.
    private static bool ComparesByteArrayVariables(string source)
    {
        string[] names =
        [
            .. DeclaredByteArrays().Matches(source)
                .Select(static match => match.Groups["name"].Value)
                .Distinct(StringComparer.Ordinal),
        ];
        if (names.Length == 0)
        {
            return false;
        }

        string name = $@"\s*(?:{string.Join('|', names)})\s*";
        return Regex.IsMatch(source,
            @"Assert\.(?:Equal|NotEqual)\((?:" + name + "," +
            @"|(?:[^();]|\((?<depth>)|\)(?<-depth>))*?(?(depth)(?!))," + name + @"(?:,|\)\s*;))");
    }

    [GeneratedRegex(@"\bbyte\[\]\??\s+(?<name>\w+)\b(?!\s*[(<])")]
    private static partial Regex DeclaredByteArrays();

    [GeneratedRegex("CanonicalGoldenTestData|ConfidentialReferenceTestData|GoldenTestSupport|StandardMergeGoldenManifest")]
    private static partial Regex LoadsFirmwareFixtures();

    // Either a byte expression that is itself an argument of Assert.Equal or NotEqual (the balancing group rejects
    // one nested in another call), or a report, with its byte previews, used as an assertion message.
    [GeneratedRegex(
        """
        Assert\.(?:Equal|NotEqual)\((?:[^();]|\((?<depth>)|\)(?<-depth>))*?(?(depth)(?!))
        (?:ReadAllBytes\((?:[^()]|\([^()]*\))*\)
          |OutputBytes(?:\.Span)?(?:\[[^\]]*\])?(?:\.ToArray\(\))?
          |\.(?:AsSpan|Slice)\((?:[^()]|\([^()]*\))*\)(?:\.ToArray\(\))?)
        \s*(?:,|\)\s*;)
        |Assert\.(?:Equal|NotEqual)<byte>\(
        |Assert\.(?:True|False)\([^;]*?(?:CompositionRunReportJson\.Serialize\(|LoadedReportJson\b)
        """,
        RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex PrintsFirmware();
}
