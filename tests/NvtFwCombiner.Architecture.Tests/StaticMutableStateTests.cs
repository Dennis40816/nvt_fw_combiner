using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using System.Text.RegularExpressions;
using NvtFwCombiner.Architecture.Tests.Metadata;

namespace NvtFwCombiner.Architecture.Tests;

internal sealed record StaticAllowance(string Type, string Member, string Protector, string Reason);

/// <summary>A8 scans fields and setters without executing static constructors.</summary>
public sealed partial class StaticMutableStateTests
{
    private static readonly JsonSerializerOptions _serializerOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    [GeneratedRegex("generation|revision|requestId|identity|lifecycle", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IdentityLifecycleRegex();

    [GeneratedRegex(@"\[[,]*\]|System\.Collections\.(?:Generic|Concurrent|ObjectModel)\.|System\.Collections\.(?:IList|IDictionary|ICollection|ArrayList|Hashtable|Queue|Stack)\b", RegexOptions.CultureInvariant)]
    private static partial Regex CollectionShapeRegex();

    [GeneratedRegex(@"^[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)+(?:`\d+)?(?:\+[A-Za-z_]\w*(?:`\d+)?)*$", RegexOptions.CultureInvariant)]
    private static partial Regex AllowanceTypeRegex();

    internal static ImmutableArray<ArchitectureFinding> Scan(AssemblyInput input)
    {
        using PEReader pe = new(input.Image);
        MetadataReader reader = pe.GetMetadataReader();
        MetadataReferenceWalker.Names names = new(reader, _ => { }, null);
        string project = reader.GetString(reader.GetAssemblyDefinition().Name);
        Dictionary<string, string[]> collectionBases = reader.TypeDefinitions.ToDictionary(handle => names.Type(handle), handle =>
        {
            TypeDefinition definition = reader.GetTypeDefinition(handle);
            return (string[])[.. definition.GetInterfaceImplementations().Select(item => names.Type(reader.GetInterfaceImplementation(item).Interface))
                .Append(definition.BaseType.IsNil ? "" : names.Type(definition.BaseType))];
        }, StringComparer.Ordinal);
        bool MutableCollection(string signature, HashSet<string> seen)
        {
            if (CollectionShape(signature)) { return true; }
            string definition = MetadataReferenceWalker.Generic(signature);
            return seen.Add(definition) && collectionBases.TryGetValue(definition, out string[]? parents) && parents.Any(parent => MutableCollection(parent, seen));
        }
        Dictionary<string, ArchitectureFinding> result = new(StringComparer.Ordinal);
        ImmutableArray<MetadataReference> generatedReferences = [];
        bool scannedGenerated = false;
        void Add(string type, string member, string reason, bool separateField = false)
        {
            string symbol = type + "::" + member;
            string rule = IdentityLifecycleRegex().IsMatch(member)
                ? "A8.IdentityLifecycleStatic" : "A8.StaticMutableState";
            int count = separateField && result.TryGetValue(symbol, out ArchitectureFinding? old) ? old.Count + 1 : 1;
            result[symbol] = ArchitectureBaseline.Finding(rule, project, symbol, count, reason);
        }
        foreach (TypeDefinitionHandle handle in reader.TypeDefinitions)
        {
            TypeDefinition type = reader.GetTypeDefinition(handle);
            string owner = names.Type(handle);
            foreach (FieldDefinitionHandle fieldHandle in type.GetFields())
            {
                FieldDefinition field = reader.GetFieldDefinition(fieldHandle);
                if ((field.Attributes & FieldAttributes.Static) == 0 || (field.Attributes & FieldAttributes.Literal) != 0) { continue; }
                string member = reader.GetString(field.Name);
                string signature = field.DecodeSignature(names, null);
                if ((field.Attributes & FieldAttributes.InitOnly) != 0 && !MutableCollection(signature, new HashSet<string>(StringComparer.Ordinal)) &&
                    !IdentityLifecycleRegex().IsMatch(member)) { continue; }
                if (member.StartsWith('<') && member.EndsWith(">k__BackingField", StringComparison.Ordinal)) { member = member[1..member.IndexOf('>', StringComparison.Ordinal)]; }
                // Cache signatures are still inspected, but compiler-owned cache identities cannot become allowances.
                if (member.StartsWith('<'))
                {
                    if (!scannedGenerated) { generatedReferences = MetadataReferenceWalker.Read(input.Image, Path.GetDirectoryName(input.Path)); scannedGenerated = true; }
                    MetadataReference[] references = [.. generatedReferences.Where(item => item.Origin == owner + "::" + member)];
                    if (references.Length == 0)
                    {
                        ArchitectureFinding unresolved = ArchitectureBaseline.Finding("A8.UnresolvedGeneratedStatic", project, owner + "::<unresolved generated static>", 1, "No logical member resolved; diagnostic only, not an allowance.");
                        throw new InvalidDataException($"A8.UnresolvedGeneratedStatic: {owner}::{member}\nFinding JSON:\n" + ArchitectureBaseline.Render([unresolved], new string('0', 40)));
                    }
                    foreach ((string logicalOwner, string logicalMember) in references.Select(item => (item.Owner, item.Member)).Distinct())
                    {
                        Add(logicalOwner, logicalMember, "Compiler-generated writable static delegate cache; reviewed retirement required.", true);
                    }
                    continue;
                }
                Add(owner, member, (field.Attributes & FieldAttributes.InitOnly) != 0 ? "Readonly static collection reference does not prove immutable contents." : "Non-literal writable static field, including generated property storage.");
            }
            foreach (PropertyDefinitionHandle propertyHandle in type.GetProperties())
            {
                PropertyDefinition property = reader.GetPropertyDefinition(propertyHandle);
                MethodDefinitionHandle setter = property.GetAccessors().Setter;
                if (!setter.IsNil && (reader.GetMethodDefinition(setter).Attributes & MethodAttributes.Static) != 0)
                {
                    Add(owner, reader.GetString(property.Name), "Writable static property and its generated storage share one identity.");
                }
            }
        }
        return [.. result.Values.OrderBy(ArchitectureBaseline.Key, StringComparer.Ordinal)];
    }
    private static bool CollectionShape(string signature)
    {
        return CollectionShapeRegex().IsMatch(signature);
    }
    internal static ImmutableArray<ArchitectureFinding> Apply(IEnumerable<ArchitectureFinding> findings, IEnumerable<StaticAllowance> allowlist)
    {
        ArchitectureFinding[] all = [.. findings];
        HashSet<string> allowed = new(StringComparer.Ordinal);
        foreach (StaticAllowance entry in allowlist)
        {
            string symbol = entry.Type + "::" + entry.Member;
            if (!AllowanceTypeRegex().IsMatch(entry.Type) ||
                entry.Member.Length == 0 || entry.Member.Contains('*', StringComparison.Ordinal) || entry.Type.EndsWith('.') ||
                string.IsNullOrWhiteSpace(entry.Protector) || string.IsNullOrWhiteSpace(entry.Reason) || !allowed.Add(symbol) ||
                !all.Any(item => item.Symbol == symbol) || all.Any(item => item.Symbol == symbol && item.Rule == "A8.IdentityLifecycleStatic"))
            {
                throw new InvalidDataException($"A8.ExactAdapterAllowlist: {symbol}");
            }
        }
        return [.. all.Where(item => !allowed.Contains(item.Symbol))];
    }
    /// <summary>No startup or preload state is automatically exempted.</summary>
    [Fact]
    public void CurrentStaticStateMatchesReviewedDebtAndExactAdapterAllowlist()
    {
        StaticAllowance[] allowances = JsonSerializer.Deserialize<StaticAllowance[]>(ArchitectureBaseline.ReadData("static-state-allowlist.json"), _serializerOptions)
            ?? throw new InvalidDataException("A8.ExactAdapterAllowlist: null");
        string canonical = allowances.Length == 0 ? "[]\n" : "[\n" + string.Join(",\n", allowances.OrderBy(item => item.Type, StringComparer.Ordinal)
            .ThenBy(item => item.Member, StringComparer.Ordinal).Select(item => "  " + JsonSerializer.Serialize(item, _serializerOptions))) + "\n]\n";
        ArchitectureBaseline.EqualText(canonical, ArchitectureBaseline.ReadData("static-state-allowlist.json"), "static-state-allowlist.json");
        ArchitectureBaseline.RequireCurrent(Apply(AssemblyInventory.Load().SelectMany(input => Scan(input)), allowances), "A8.");
    }
    /// <summary>Fields, backing fields, readonly containers and new identity state all fail without debt.</summary>
    [Theory]
    [InlineData("WritableStatic", "State", "A8.StaticMutableState")]
    [InlineData("ReadonlyList", "State", "A8.StaticMutableState")]
    [InlineData("ReadonlyArray", "State", "A8.StaticMutableState")]
    [InlineData("ReadonlyDerivedList", "State", "A8.StaticMutableState")]
    [InlineData("StaticProperty", "State", "A8.StaticMutableState")]
    [InlineData("IdentityStatic", "s_generation", "A8.IdentityLifecycleStatic")]
    public void StaticMutationNamesRuleAndSymbol(string scenario, string member, string rule)
    {
        ImmutableArray<ArchitectureFinding> findings = Scan(new("Fixture", "", Guid.Empty, MetadataFixtureBuilder.Create(scenario, "Fixture.Adapter")));
        string message = string.Join("\n", ArchitectureBaseline.Differences(findings, []));
        Assert.Contains(rule, message, StringComparison.Ordinal);
        Assert.Contains("Fixture.Adapter::" + member, message, StringComparison.Ordinal);
        _ = Assert.Single(findings);
    }
    /// <summary>Wildcards, namespace exemptions, stale entries and identity exemptions are rejected.</summary>
    [Theory]
    [InlineData("Fixture.*", "State", "WritableStatic")]
    [InlineData("Fixture.Adapter", "*", "WritableStatic")]
    [InlineData("Fixture.Adapter", "Missing", "WritableStatic")]
    [InlineData("Fixture.Adapter", "s_generation", "IdentityStatic")]
    public void BroadOrIdentityAllowanceFails(string type, string member, string scenario)
    {
        ImmutableArray<ArchitectureFinding> findings = Scan(new("Fixture", "", Guid.Empty, MetadataFixtureBuilder.Create(scenario, "Fixture.Adapter")));
        string message = Assert.Throws<InvalidDataException>(() => Apply(findings, [new(type, member, "fixture gate", "fixture reason")])).Message;
        Assert.Contains("A8.ExactAdapterAllowlist", message, StringComparison.Ordinal);
        Assert.Contains(type + "::" + member, message, StringComparison.Ordinal);
    }
    /// <summary>An unresolved generated writable scalar cannot disappear from the scan.</summary>
    [Fact]
    public void UnresolvedGeneratedStateNamesRuleAndSymbol()
    {
        string message = Assert.Throws<InvalidDataException>(() => Scan(new("Fixture", "", Guid.Empty, MetadataFixtureBuilder.Create("UnresolvedGeneratedStatic", "Fixture.Adapter")))).Message;
        Assert.Contains("A8.UnresolvedGeneratedStatic", message, StringComparison.Ordinal);
        Assert.Contains("Fixture.Adapter::<GeneratedScalar>", message, StringComparison.Ordinal);
        Assert.Contains("Finding JSON:", message, StringComparison.Ordinal);
    }
    /// <summary>A literal is immutable; an exact protected adapter exception affects one member.</summary>
    [Fact]
    public void LiteralAndExactProtectedAdapterPass()
    {
        Assert.Empty(Scan(new("Fixture", "", Guid.Empty, MetadataFixtureBuilder.Create("LiteralStatic", "Fixture.Adapter"))));
        ImmutableArray<ArchitectureFinding> findings = Scan(new("Fixture", "", Guid.Empty, MetadataFixtureBuilder.Create("WritableStatic", "Fixture.Adapter")));
        Assert.Empty(Apply(findings, [new("Fixture.Adapter", "State", "fixture lock", "Reviewed adapter cache.")]));
    }
    /// <summary>A generated cache in a named nested adapter retains that adapter's logical owner.</summary>
    [Fact]
    public void NestedDelegateCacheNamesRuleAndLogicalOwner()
    {
        string owner = typeof(Metadata.Fixtures.NestedStaticCacheFixture.Adapter).FullName
            ?? throw new InvalidDataException("Fixture adapter has no full name.");
        ArchitectureFinding[] findings = [.. Scan(new("Fixture", "", Guid.Empty, [.. File.ReadAllBytes(typeof(StaticMutableStateTests).Assembly.Location)]))
            .Where(item => item.Symbol.StartsWith(owner + "::", StringComparison.Ordinal))];
        Assert.NotEmpty(findings);
        string message = string.Join("\n", ArchitectureBaseline.Differences(findings, []));
        Assert.Contains("A8.StaticMutableState", message, StringComparison.Ordinal);
        Assert.Contains(owner + "::Create() [delegate-cache]", message, StringComparison.Ordinal);
    }
}
