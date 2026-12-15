using System.Reflection;
using NvtFwCombiner.Contracts.Reports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Pins the stable code strings exposed by the production code holders.</summary>
public sealed class IssueCodeSnapshotTests
{
    /// <summary>Every field retains its spelling, including the two existing capacity aliases.</summary>
    [Fact]
    public void DeclaredCodesMatchTheReviewedSnapshot()
    {
        Assembly[] assemblies =
        [
            typeof(CompositionIssueCodes).Assembly,
            typeof(ReportIssueCodes).Assembly,
            typeof(CompositionRunIssueCodes).Assembly,
            typeof(TrustedProfileBundleCatalog).Assembly,
            typeof(SavedRuleIssueCodes).Assembly,
        ];
        const BindingFlags flags = BindingFlags.DeclaredOnly | BindingFlags.Static |
            BindingFlags.Public | BindingFlags.NonPublic;
        List<string> lines = [];
        HashSet<string> values = new(StringComparer.Ordinal);
        foreach (Type holder in assemblies.SelectMany(static assembly => assembly.GetTypes())
            .Where(static type => type.Name.EndsWith("Codes", StringComparison.Ordinal)))
        {
            foreach (FieldInfo field in holder.GetFields(flags)
                .Where(static field => field.IsLiteral && field.FieldType == typeof(string)))
            {
                string member = $"{holder.Name}.{field.Name}";
                string value = (string)field.GetRawConstantValue()!;
                lines.Add($"{member} = {value}");

                // Item 44 shares the planning holder. Pin both forwarding aliases until they can be removed.
                if (member is not ("CompositionPlanningIssueCodes.GeneralMergeCapacityInvalid" or
                    "CompositionPlanningIssueCodes.GeneralMergeCapacityUnsupported"))
                {
                    Assert.True(values.Add(value), $"Duplicate code '{value}' at {member}.");
                }
            }
        }

        string path = RepositoryPaths.FromRepositoryRoot(
            "tests", "NvtFwCombiner.Bootstrap.Tests", "IssueCodes.snapshot.txt");
        Assert.Equal(File.ReadAllLines(path), lines.Order(StringComparer.Ordinal));
    }
}
