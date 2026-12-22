using System.Reflection;
using Microsoft.VisualBasic.FileIO;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the references and input-feature coverage of the hand-kept detection table.</summary>
public sealed class SupportMatrixDetectionTableTests
{
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic |
        BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    /// <summary>Moving or renaming a detection member requires updating its table reference.</summary>
    [Fact]
    public void EveryDetectionPointNamesAnExistingMember()
    {
        Assembly[] assemblies =
        [
            typeof(CompiledInputArtifactInspectionService).Assembly,
            typeof(FirmwareNvtEndFlag).Assembly,
            typeof(BuiltInIcTreeSource).Assembly,
            typeof(IcRuleCatalog).Assembly,
        ];
        Type[] types = [.. assemblies.SelectMany(static assembly => assembly.GetTypes())];
        foreach (DetectionRow row in ReadRows())
        {
            if (row.DetectionPoint == "no detection")
            {
                continue;
            }

            int separator = row.DetectionPoint.LastIndexOf('.');
            Assert.True(separator > 0 && separator < row.DetectionPoint.Length - 1,
                $"{row.Feature} / {row.Input}: use Type.Member or 'no detection' in Detection point.");
            string typeName = row.DetectionPoint[..separator];
            string memberName = row.DetectionPoint[(separator + 1)..];
            Assert.True(types.Any(type => type.Name == typeName && type.GetMember(memberName, Members).Length > 0),
                $"{row.Feature} / {row.Input}: detection point '{row.DetectionPoint}' no longer exists; update table A.");
        }
    }

    /// <summary>Every catalog feature with input scope has an explicit detection disposition.</summary>
    [Fact]
    public void EveryInputFeatureHasADetectionDisposition()
    {
        DetectionRow[] rows = ReadRows();
        FeatureDefinition[] features = [.. IcRuleRouteComparisonFixture.LoadCatalog().Ics.Values
            .SelectMany(static facts => facts.FeaturesByIc.Values)
            .SelectMany(static definitions => definitions)
            .Where(static feature => feature.Scopes.HasFlag(FeatureScope.Input))
            .Distinct()];

        // The INX flashcode-slot parser change must update the NfcInxFooter row with its
        // actual detection member and vendor custom-field list. Until then, its pending
        // row with fields [] and 'no detection' is covered by the same rule as other inputs.
        foreach (FeatureDefinition feature in features)
        {
            Assert.True(rows.Any(row => row.Feature == feature.Id && !string.IsNullOrWhiteSpace(row.DetectionPoint)),
                $"Input feature '{feature.Id}' from profiles/ic-files/catalog/customizations.yaml has no detection disposition. " +
                "Add a row to table-a-detection.csv with a Type.Member detection point or explicit 'no detection'.");
        }
    }

    /// <summary>Nonempty evidence references identify executable tests in this test assembly.</summary>
    [Fact]
    public void EveryTestReferenceNamesAnExistingTestMethod()
    {
        HashSet<string> tests = new(typeof(SupportMatrixDetectionTableTests).Assembly.GetTypes()
            .SelectMany(static type => type.GetMethods(Members))
            .Where(static method => method.IsDefined(typeof(FactAttribute), inherit: true) ||
                method.IsDefined(typeof(TheoryAttribute), inherit: true))
            .Select(static method => method.Name), StringComparer.Ordinal);
        foreach (DetectionRow row in ReadRows())
        {
            foreach (string test in row.Test.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                Assert.True(tests.Contains(test),
                    $"{row.Feature} / {row.Input}: test '{test}' no longer exists in Bootstrap.Tests; update table A.");
            }
        }
    }

    private static DetectionRow[] ReadRows()
    {
        string path = RepositoryPaths.FromRepositoryRoot(
            "docs", "specs", "support-matrix-checks", "table-a-detection.csv");
        using TextFieldParser csv = new(path)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = false,
        };
        csv.SetDelimiters(",");
        Assert.Equal<string>(["Feature", "Input", "Detection point", "Rule", "Action", "Flow", "Test"], csv.ReadFields()!);
        List<DetectionRow> rows = [];
        while (!csv.EndOfData)
        {
            string[] fields = csv.ReadFields()!;
            Assert.True(fields.Length == 7, $"Table A row {rows.Count + 2} must have seven fields.");
            Assert.False(string.IsNullOrWhiteSpace(fields[0]), $"Table A row {rows.Count + 2} needs a Feature.");
            rows.Add(new(fields[0], fields[1], fields[2], fields[6]));
        }
        Assert.NotEmpty(rows);
        return [.. rows];
    }

    private sealed record DetectionRow(string Feature, string Input, string DetectionPoint, string Test);
}
