using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using NvtFwCombiner.Architecture.Tests.Metadata;

namespace NvtFwCombiner.Architecture.Tests;

internal sealed record DeclaredType(string Project, string Name, string BaseType, bool Generated);
internal sealed record CoreFamily(bool Adopted, string CoreVersion, string ProductPort, string RetirementPr,
    ImmutableArray<string> Selectors, ImmutableArray<string> Types, string Owner, string RemovalDate);

/// <summary>A1 inventories declarations and uses explicit families rather than similar names.</summary>
public sealed class CompiledTypeInventoryTests
{
    internal static ImmutableArray<DeclaredType> Inventory(IEnumerable<AssemblyInput> inputs)
    {
        ImmutableArray<DeclaredType>.Builder result = ImmutableArray.CreateBuilder<DeclaredType>();
        foreach (AssemblyInput input in inputs)
        {
            using PEReader pe = new(input.Image);
            MetadataReader reader = pe.GetMetadataReader();
            MetadataReferenceWalker.Names names = new(reader, _ => { }, null);
            foreach (TypeDefinitionHandle handle in reader.TypeDefinitions)
            {
                string name = ArchitectureBaseline.LogicalSymbol(names.Type(handle));
                if (name == "<Module>") { continue; }
                TypeDefinition type = reader.GetTypeDefinition(handle);
                bool generated = name.Split('.', '+').Any(part => part.StartsWith('!') || part.StartsWith("<>", StringComparison.Ordinal)) || type.GetCustomAttributes().Any(attributeHandle =>
                {
                    EntityHandle constructor = reader.GetCustomAttribute(attributeHandle).Constructor;
                    EntityHandle declaring = constructor.Kind == HandleKind.MethodDefinition ? reader.GetMethodDefinition((MethodDefinitionHandle)constructor).GetDeclaringType()
                        : reader.GetMemberReference((MemberReferenceHandle)constructor).Parent;
                    return names.Type(declaring) == "System.Runtime.CompilerServices.CompilerGeneratedAttribute";
                });
                result.Add(new(reader.GetString(reader.GetAssemblyDefinition().Name), name, type.BaseType.IsNil ? "" : ArchitectureBaseline.LogicalSymbol(names.Type(type.BaseType)),
                    generated));
            }
        }
        return [.. result.OrderBy(item => item.Project, StringComparer.Ordinal).ThenBy(item => item.Name, StringComparer.Ordinal)];
    }
    internal static bool Matches(string type, CoreFamily family)
    {
        return family.Selectors.Any(selector => selector.EndsWith('.')
            ? type.StartsWith(selector, StringComparison.Ordinal) : type == selector || type.StartsWith(selector + "+", StringComparison.Ordinal));
    }
    internal static string RenderMap(IReadOnlyDictionary<string, CoreFamily> map)
    {
        JsonSerializerOptions options = new(JsonSerializerDefaults.Web) { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        return "{\n" + string.Join(",\n", map.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => "  " + JsonSerializer.Serialize(entry.Key, options) + ": " +
            JsonSerializer.Serialize(entry.Value with { Selectors = [.. entry.Value.Selectors.Order(StringComparer.Ordinal)], Types = [.. entry.Value.Types.Order(StringComparer.Ordinal)] }, options))) + "\n}\n";
    }
    internal static IEnumerable<ArchitectureFinding> Census(IEnumerable<DeclaredType> inventory, IReadOnlyDictionary<string, CoreFamily> map)
    {
        foreach (DeclaredType type in inventory.Where(item => !item.Generated))
        {
            foreach (KeyValuePair<string, CoreFamily> entry in map.Where(entry => Matches(type.Name, entry.Value)))
            {
                yield return ArchitectureBaseline.Finding("A1.CoreForkFamily", type.Project, type.Name + " -> " + entry.Key, 1,
                    "Local mechanism copy; retain the product port and retire only after Core parity.") with
                {
                    Owner = entry.Value.Owner,
                    RemovalDate = entry.Value.RemovalDate,
                };
            }
        }
    }
    internal static void RequireMap(IEnumerable<DeclaredType> inventory, IReadOnlyDictionary<string, CoreFamily> map)
    {
        DeclaredType[] declared = [.. inventory.Where(item => !item.Generated)];
        foreach (IGrouping<string, DeclaredType> duplicate in declared.GroupBy(item => item.Name, StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            throw new InvalidDataException($"A1.DuplicateDeclaredIdentity: {duplicate.Key} in {string.Join(", ", duplicate.Select(item => item.Project))}");
        }
        foreach (DeclaredType type in declared)
        {
            string[] families = [.. map.Where(entry => Matches(type.Name, entry.Value)).Select(entry => entry.Key)];
            if (families.Length > 1) { throw new InvalidDataException($"A1.AmbiguousFamily: {type.Name}"); }
        }
        foreach (KeyValuePair<string, CoreFamily> entry in map)
        {
            CoreFamily family = entry.Value;
            if (family.Selectors.IsDefaultOrEmpty || family.Selectors.Any(item => item.Length == 0 || item.Contains('*', StringComparison.Ordinal)) ||
                string.IsNullOrWhiteSpace(family.CoreVersion) || string.IsNullOrWhiteSpace(family.ProductPort) || string.IsNullOrWhiteSpace(family.RetirementPr) ||
                string.IsNullOrWhiteSpace(family.Owner) || !DateOnly.TryParseExact(family.RemovalDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out _) || family.Types.Distinct(StringComparer.Ordinal).Count() != family.Types.Length)
            {
                throw new InvalidDataException($"A1.InvalidFamily: {entry.Key}");
            }
            string[] actual = [.. declared.Where(item => Matches(item.Name, family)).Select(item => item.Name).Order(StringComparer.Ordinal)];
            if (family.Adopted && actual.Length != 0) { throw new InvalidDataException($"A1.AdoptedMechanismDuplicate: {actual[0]} -> {entry.Key}"); }
            string? added = actual.Except(family.Types, StringComparer.Ordinal).FirstOrDefault();
            if (added is not null) { throw new InvalidDataException($"A1.UnreviewedFamilyType: {added} -> {entry.Key}"); }
            string? stale = family.Types.Except(actual, StringComparer.Ordinal).FirstOrDefault();
            if (stale is not null) { throw new InvalidDataException($"A1.StaleFamilyType: {stale} -> {entry.Key}"); }
        }
    }
    /// <summary>The full inventory is a generated artifact; only debt and the adoption map are committed.</summary>
    [Fact]
    public void CurrentCompiledTypesMatchCoreAdoptionMapAndReviewedDebt()
    {
        ImmutableArray<DeclaredType> inventory = Inventory(AssemblyInventory.Load());
        JsonSerializerOptions options = new(JsonSerializerDefaults.Web) { WriteIndented = true };
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "compiled-type-inventory.json"), JsonSerializer.Serialize(inventory, options) + "\n");
        Dictionary<string, CoreFamily> map = JsonSerializer.Deserialize<Dictionary<string, CoreFamily>>(ArchitectureBaseline.ReadData("core-adoption-map.json"), options)
            ?? throw new InvalidDataException("A1.InvalidFamily: null");
        ArchitectureBaseline.EqualText(RenderMap(map), ArchitectureBaseline.ReadData("core-adoption-map.json"), "core-adoption-map.json");
        Dictionary<string, CoreFamily> proposed = map.OrderBy(entry => entry.Key, StringComparer.Ordinal).ToDictionary(entry => entry.Key,
            entry => entry.Value with { Types = [.. inventory.Where(type => !type.Generated && Matches(type.Name, entry.Value)).Select(type => type.Name).Order(StringComparer.Ordinal)] }, StringComparer.Ordinal);
        string enrollment = ArchitectureBaseline.Render(Census(inventory, map), new string('0', 40));
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "core-adoption-map.proposed.json"), RenderMap(proposed));
        try { RequireMap(inventory, map); }
        catch (InvalidDataException error) { Assert.Fail(error.Message + "\nReady-to-paste finding JSON:\n" + enrollment + "\nProposed adoption map:\n" + JsonSerializer.Serialize(proposed, options)); }
        ArchitectureBaseline.RequireCurrent(Census(inventory, map), "A1.");
    }
    private static CoreFamily Family(bool adopted = false)
    {
        return new(adopted, "0.5.0", "Fixture.ProductPort", "N10a", ["Fixture.Mechanism."], ["Fixture.Mechanism.Runner"], "NFC/Core-adoption session", "2026-12-08");
    }
    /// <summary>Duplicate identity, adoption growth and stale classification each identify the offender.</summary>
    [Theory]
    [InlineData("duplicate", "A1.DuplicateDeclaredIdentity", "Fixture.Mechanism.Runner")]
    [InlineData("adopted", "A1.AdoptedMechanismDuplicate", "Fixture.Mechanism.NewRunner")]
    [InlineData("new", "A1.UnreviewedFamilyType", "Fixture.Mechanism.NewRunner")]
    [InlineData("stale", "A1.StaleFamilyType", "Fixture.Mechanism.Runner")]
    [InlineData("ambiguous", "A1.AmbiguousFamily", "Fixture.Mechanism.Runner")]
    [InlineData("invalid", "A1.InvalidFamily", "mechanism")]
    public void FamilyRejectionsNameRuleAndDeclaredIdentity(string scenario, string rule, string offender)
    {
        string type = scenario is "new" or "adopted" ? "Fixture.Mechanism.NewRunner" : "Fixture.Mechanism.Runner";
        AssemblyInput first = new("First", "", Guid.Empty, MetadataFixtureBuilder.Create(owner: type, assembly: "First"));
        AssemblyInput second = new("Second", "", Guid.Empty, MetadataFixtureBuilder.Create(owner: type, assembly: "Second"));
        Dictionary<string, CoreFamily> map = new(StringComparer.Ordinal) { ["mechanism"] = Family(scenario == "adopted") };
        if (scenario == "ambiguous") { map["other"] = Family(); }
        if (scenario == "invalid") { map["mechanism"] = Family() with { CoreVersion = "" }; }
        ImmutableArray<DeclaredType> inventory = scenario == "stale" ? [] : Inventory(scenario == "duplicate" ? [first, second] : [first]);
        string message = Assert.Throws<InvalidDataException>(() => RequireMap(inventory, map)).Message;
        Assert.Contains(rule, message, StringComparison.Ordinal);
        Assert.Contains(offender, message, StringComparison.Ordinal);
    }
    /// <summary>Similarly named policy and mechanism types in different roles are not duplicates.</summary>
    [Fact]
    public void SimilarNamesWithDistinctRolesPass()
    {
        AssemblyInput[] inputs = [new("First", "", Guid.Empty, MetadataFixtureBuilder.Create(owner: "Fixture.Mechanism.Runner")),
            new("Second", "", Guid.Empty, MetadataFixtureBuilder.Create(owner: "Fixture.Product.Runner"))];
        RequireMap(Inventory(inputs), new Dictionary<string, CoreFamily>(StringComparer.Ordinal) { ["mechanism"] = Family() });
    }
    /// <summary>File-local declarations are authored types and cannot bypass an adopted family.</summary>
    [Fact]
    public void FileLocalTypeNamesAdoptedRuleAndLogicalIdentity()
    {
        ImmutableArray<DeclaredType> inventory = Inventory([new("Fixture", "", Guid.Empty, MetadataFixtureBuilder.Create(owner: "Fixture.Mechanism.<Source_cs>F123abc__Runner"))]);
        Assert.False(Assert.Single(inventory).Generated);
        string message = Assert.Throws<InvalidDataException>(() => RequireMap(inventory, new Dictionary<string, CoreFamily>(StringComparer.Ordinal) { ["mechanism"] = Family(true) })).Message;
        Assert.Contains("A1.AdoptedMechanismDuplicate", message, StringComparison.Ordinal);
        Assert.Contains("Fixture.Mechanism.Runner", message, StringComparison.Ordinal);
        ImmutableArray<DeclaredType> generated = Inventory([new("Fixture", "", Guid.Empty, [.. File.ReadAllBytes(typeof(CompiledTypeInventoryTests).Assembly.Location)])]);
        Assert.Contains(generated, item => item.Generated && item.Name.StartsWith(typeof(Metadata.Fixtures.NestedStaticCacheFixture.Adapter).FullName + "+", StringComparison.Ordinal));
    }
}
