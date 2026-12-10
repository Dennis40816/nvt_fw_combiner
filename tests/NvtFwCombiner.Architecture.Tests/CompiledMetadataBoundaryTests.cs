using System.Collections.Immutable;
using NvtFwCombiner.Architecture.Tests.Metadata;

namespace NvtFwCombiner.Architecture.Tests;

internal sealed record BoundaryFinding(string Rule, string Type, string Member, string ReferencedType, string Origin = "", string Project = "")
{
    public override string ToString()
    {
        return $"{Rule}: {Type} | {Member} -> {ReferencedType}";
    }
}

/// <summary>A2 rules operate on compiled references, including generated method bodies.</summary>
public sealed class CompiledMetadataBoundaryTests
{
    private const string Presentation = MetadataFixtureBuilder.Presentation;
    // UiCompositionRunner is a ViewModel projection helper (accepted layering audit, memory-layout row).
    // Namespace roles are explicit; these reusable primitives historically reside under Views.
    private static readonly ImmutableDictionary<string, string> ExactRoles = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Views.HexViewportControl"] = "Control",
        ["Views.MemoryCoverageBar"] = "Control",
        ["Views.ProportionalStackPanel"] = "Control",
        ["Views.ReportTableText"] = "Control",
        ["Views.SpaciousPanel"] = "Control",
        ["Views.VersionCheckingIndicator"] = "Control",
        ["PresentationCompositionServices"] = "Service",
        ["PresentationHostServices"] = "Service",
        ["LocalJsonDocument"] = "Service",
        ["ReportHistoryFileStore"] = "Service",
        ["ShellPreferenceFileStore"] = "Service",
        ["UiCompositionRunner"] = "ViewModel",
        ["LatestSnapshotPersistenceCoordinator`1"] = "Service",
        ["StartupTraceFileSink"] = "Service",
        ["StartupTraceSession"] = "Service",
        ["App"] = "View",
        ["MainWindow"] = "View",
        ["ShellViewModelLocator"] = "View",
        ["DesktopLaunchCoordinator"] = "Lifecycle",
        ["DesktopLaunchContext"] = "Lifecycle",
        ["DesktopCaptureSession"] = "Lifecycle",
        ["ShellPreloadSession"] = "Lifecycle",
    }.ToImmutableDictionary(StringComparer.Ordinal);
    internal static string Role(string type)
    {
        string root = type.Split('+')[0];
        if (!root.StartsWith(Presentation + ".", StringComparison.Ordinal)) { return "Other"; }
        string relative = root[(Presentation.Length + 1)..];
        return ExactRoles.TryGetValue(relative, out string? role)
            ? role
            : relative switch
            {
                var name when name.StartsWith("ViewModels.", StringComparison.Ordinal) => "ViewModel",
                var name when name.StartsWith("Controls.", StringComparison.Ordinal) => "Control",
                var name when name.StartsWith("Services.", StringComparison.Ordinal) => "Service",
                var name when name.StartsWith("Views.", StringComparison.Ordinal) => "View",
                _ => "Other",
            };
    }
    internal static ImmutableArray<BoundaryFinding> Find(IEnumerable<MetadataReference> references)
    {
        return [.. references.Select(reference =>
        {
            string role = Role(reference.Owner);
            string rule = role == "ViewModel" && reference.Target.StartsWith("Avalonia.Controls.", StringComparison.Ordinal) ? "A2.ViewModelControls"
                : role is "Control" or "Service" && Role(reference.Target) == "ViewModel" ? $"A2.{role}ViewModels"
                : reference.Owner.StartsWith(Presentation + ".", StringComparison.Ordinal)
                    && ((reference.Target == "System.Text.Json.JsonDocument" && reference.TargetMember == "Parse")
                    || (reference.Target == "System.Text.Json.JsonSerializer" && reference.TargetMember.StartsWith("Deserialize", StringComparison.Ordinal))) ? "A2.PresentationRawJson" : "";
            return new BoundaryFinding(rule, reference.Owner, reference.Member, reference.Target + (rule == "A2.PresentationRawJson" ? "." + reference.TargetMember : ""), reference.Origin, reference.Project);
        }).Where(item => item.Rule.Length != 0).Distinct().OrderBy(item => item.ToString(), StringComparer.Ordinal)];
    }
    internal static void RequireClean(IEnumerable<MetadataReference> references)
    {
        ImmutableArray<BoundaryFinding> findings = Find(references);
        Assert.True(findings.IsEmpty, string.Join(Environment.NewLine, findings));
    }
    internal static IEnumerable<ArchitectureFinding> Census(IEnumerable<MetadataReference> references)
    {
        return Find(references).GroupBy(item => (item.Rule, item.Project, item.Type, item.Member, item.ReferencedType)).Select(group =>
            ArchitectureBaseline.Finding(group.Key.Rule, group.Key.Project,
                group.Key.Type + "::" + group.Key.Member + " -> " + group.Key.ReferencedType, group.Count(),
                group.Key.Rule switch
                {
                    "A2.ControlViewModels" => "Legacy shared coverage primitive consumes ViewModels display models; N0b owns its exact debt.",
                    "A2.PresentationRawJson" => "Legacy report/local-state JSON decoding call; N0b owns its exact debt.",
                    _ => "Legacy bounded UI-history adapter consumes ViewModels snapshots; N0b owns its exact debt.",
                }));
    }
    /// <summary>Every acquired assembly is scanned and new or stale A2 allowances fail.</summary>
    [Fact]
    public void BoundariesCurrentAssembliesMatchReviewedKnownViolations()
    {
        ArchitectureBaseline.RequireCurrent(Census(AssemblyInventory.Load().SelectMany(input =>
            MetadataReferenceWalker.Read(input.Image, Path.GetDirectoryName(input.Path)))), "A2.");
    }
    /// <summary>Every metadata traversal surface can expose a forbidden Control.</summary>
    [Theory]
    [InlineData("Base")]
    [InlineData("Interface")]
    [InlineData("TypeConstraint")]
    [InlineData("MethodConstraint")]
    [InlineData("Parameter")]
    [InlineData("Return")]
    [InlineData("NestedGeneric")]
    [InlineData("TypeSpecification")]
    [InlineData("Field")]
    [InlineData("Property")]
    [InlineData("Event")]
    [InlineData("Attribute")]
    [InlineData("NamedAttribute")]
    [InlineData("AttributeArray")]
    [InlineData("AttributeEnum")]
    [InlineData("Local")]
    [InlineData("Catch")]
    [InlineData("TypeToken")]
    [InlineData("FieldToken")]
    [InlineData("MemberReference")]
    [InlineData("MethodSpecification")]
    [InlineData("Calli")]
    public void BoundariesForbiddenControlNamesRuleAndLogicalOwner(string scenario)
    {
        ImmutableArray<MetadataReference> references = MetadataReferenceWalker.Read(MetadataFixtureBuilder.Create(scenario));
        Assert.Contains($"A2.ViewModelControls: {MetadataFixtureBuilder.ViewModel}", Assert.ThrowsAny<Exception>(() => RequireClean(references)).Message, StringComparison.Ordinal);
    }
    /// <summary>Other A2 rules have independent forbidden examples.</summary>
    [Theory]
    [InlineData("Control", ".Controls.ForbiddenControl", "A2.ControlViewModels")]
    [InlineData("Service", ".Services.ForbiddenService", "A2.ServiceViewModels")]
    [InlineData("JsonDeserialize", ".Services.JsonCodec", "A2.PresentationRawJson")]
    [InlineData("JsonDeserializeAsync", ".Services.JsonCodec", "A2.PresentationRawJson")]
    [InlineData("JsonParse", ".Services.JsonCodec", "A2.PresentationRawJson")]
    public void BoundariesForbiddenReferenceNamesRuleAndOffender(string scenario, string owner, string rule)
    {
        ImmutableArray<MetadataReference> references = MetadataReferenceWalker.Read(MetadataFixtureBuilder.Create(scenario, Presentation + owner));
        Assert.Contains($"{rule}: {Presentation + owner}", Assert.ThrowsAny<Exception>(() => RequireClean(references)).Message, StringComparison.Ordinal);
    }
    /// <summary>Unused reference rows and legitimate View consumption do not fail A2.</summary>
    [Theory]
    [InlineData("Positive", ".ViewModels.CleanViewModel")]
    [InlineData("Positive", ".Controls.CleanControl")]
    [InlineData("Positive", ".Services.CleanService")]
    [InlineData("View", ".Views.LegitimateView")]
    public void BoundariesAllowedReferencePasses(string scenario, string owner)
    {
        RequireClean(MetadataReferenceWalker.Read(MetadataFixtureBuilder.Create(scenario, Presentation + owner)));
    }
    /// <summary>Real MoveNext, closure and async-closure bodies retain their logical owner.</summary>
    [Theory]
    [InlineData("AfterAwaitAsync(System.Threading.Tasks.Task)")]
    [InlineData("WithClosure(System.Object) [closure]")]
    [InlineData("AsyncClosure(System.Threading.Tasks.Task) [closure]")]
    [InlineData("Pick(System.String) [closure]")]
    [InlineData("Pick(System.Int32) [closure]")]
    [InlineData("Generic`1(!!0) [closure]")]
    [InlineData("Generic`2(!!0) [closure]")]
    public void BoundariesCompiledGeneratedBodyNamesLogicalOwner(string member)
    {
        ImmutableArray<MetadataReference> references = MetadataReferenceWalker.Read([.. File.ReadAllBytes(typeof(CompiledMetadataBoundaryTests).Assembly.Location)]);
        Assert.Contains("A2.ViewModelControls: " + Presentation + ".ViewModels.AsyncBoundaryFixture | " + member,
            Assert.ThrowsAny<Exception>(() => RequireClean(references)).Message, StringComparison.Ordinal);
    }
    /// <summary>View inheritance and Coordinator suffixes do not invent reusable-control/service roles.</summary>
    [Theory]
    [InlineData(".MainWindow", "View")]
    [InlineData(".Views.SettingsModal", "View")]
    [InlineData(".Views.MemoryCoverageBar", "Control")]
    [InlineData(".DesktopLaunchCoordinator", "Lifecycle")]
    [InlineData(".UnlistedCoordinator", "Other")]
    public void RoleExplicitCategoryMatchesPolicy(string suffix, string expected) { Assert.Equal(expected, Role(Presentation + suffix)); }
}
