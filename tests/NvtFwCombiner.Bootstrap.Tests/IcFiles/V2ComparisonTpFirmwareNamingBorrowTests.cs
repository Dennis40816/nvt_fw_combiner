// Copyright (c) 2026. All rights reserved.

using System.Reflection;
using System.Text.Json;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Keeps the V2 comparison host's borrowed TPFW naming visible (docs/contracts/predecessor-comparison-v1.md).</summary>
public sealed class V2ComparisonTpFirmwareNamingBorrowTests
{
    /// <summary>
    /// No V2 AB profile declares TPFW naming, so the comparison host must borrow the IC rule's declaration.
    /// If this fails, V2 gained its own declaration and the borrow in V2ComparisonFirmwareSource must be removed.
    /// </summary>
    [Fact]
    public void V2AbProfilesDeclareNoTpFirmwareNaming()
    {
        string root = RepositoryPaths.FromRepositoryRoot("profiles", "built-in");
        string[] bundles = [.. Directory.EnumerateDirectories(root, "*-ab-merge")
            .Select(static path => Path.GetFileName(path)).Order(StringComparer.Ordinal)];
        string[] profiles = [.. bundles
            .SelectMany(bundle => Directory.EnumerateFiles(Path.Combine(root, bundle, "profiles"), "*.json"))
            .Order(StringComparer.Ordinal)];

        // V2's AB source is its registry: the scan covers exactly the registry's bundles and every registered profile.
        string[] registeredBundles = [.. BuiltInV2RegistrationRegistry.AbMerge
            .Select(static registration => BuiltInV2BundleRegistry.All
                .Single(bundle => bundle.Value.ContentHash == registration.BundleContentHash).Key)
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        Assert.Equal(registeredBundles, bundles);
        (string ProfileId, string ProfileVersion)[] scanned = [.. profiles.Select(ReadProfileIdentity)];
        Assert.All(BuiltInV2RegistrationRegistry.AbMerge, registration =>
            Assert.Contains((registration.ProfileId, registration.ProfileVersion), scanned));
        Assert.All(profiles, static path =>
        {
            using JsonDocument profile = JsonDocument.Parse(File.ReadAllText(path));
            JsonElement output = profile.RootElement.GetProperty("output");
            Assert.NotEqual(CompiledOutputNamingRequirement.AbTpFirmwareV1Template,
                output.GetProperty("fileNameTemplate").GetString());
            Assert.DoesNotContain(Strings(profile.RootElement), static value =>
                value.Contains("TPFW", StringComparison.Ordinal) ||
                value == CompiledOutputNamingRequirement.TpFirmwareV1RuleId ||
                value == CompiledOutputNamingRequirement.AbTpFirmwareV1Template);
            Assert.DoesNotContain(Properties(profile.RootElement), static property =>
                property.Name == "artifactType" && property.Value.ValueKind == JsonValueKind.String &&
                property.Value.GetString() == "tp-firmware");
        });
    }

    /// <summary>
    /// The borrow replaces only TPFW naming: every other public authoring fact equals V2's own declaration.
    /// Reflection covers a property added later, so a defaulted constructor argument cannot pass silently.
    /// </summary>
    [Fact]
    public void BorrowKeepsEveryOtherV2AuthoringFact()
    {
        ICanonicalDynamicCompilationAdapter v2 = new V2BuiltInFirmwareSource().CreateDynamicCompiler().Require();
        ICanonicalDynamicCompilationAdapter borrowed =
            new V2ComparisonFirmwareSource(new V2BuiltInFirmwareSource()).CreateDynamicCompiler().Require();
        PropertyInfo[] facts = [.. typeof(CanonicalAbAuthoringDefinition)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(static property => property.Name != nameof(CanonicalAbAuthoringDefinition.TpFirmwareNaming))];
        CapabilityRouteIdentity[] routes = [.. BootstrapTestHost.Canonical.Catalog.GetCurrentSnapshot().DynamicRoutes
            .Select(static route => route.Identity)
            .Where(static identity => identity.WorkflowId == ExperienceIds.AbMerge &&
                BuiltInV2RegistrationRegistry.FindAbMergeRegistration(identity.IcId, identity.MapVariant) is not null)];

        // Every V2 AB registration is reached through at least one published route.
        Assert.Equal(
            BuiltInV2RegistrationRegistry.AbMerge.Select(static registration =>
                registration.IcId + "@" + registration.MapVariantSetId).Order(StringComparer.Ordinal),
            routes.Select(static identity => identity.IcId + "@" + identity.MapVariant)
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        Assert.NotEmpty(facts);
        Assert.All(routes, identity =>
        {
            Assert.True(v2.TryGetAbAuthoringDefinition(identity, out CanonicalAbAuthoringDefinition? declared, out _));
            Assert.True(borrowed.TryGetAbAuthoringDefinition(identity, out CanonicalAbAuthoringDefinition? wrapped, out _));
            Assert.Null(declared!.TpFirmwareNaming);
            Assert.NotNull(wrapped!.TpFirmwareNaming);
            Assert.All(facts, property => Assert.Equal(property.GetValue(declared), property.GetValue(wrapped)));
        });
    }

    /// <summary>When the IC rule supplies no TPFW naming, the failure carries the IC side's own issues.</summary>
    [Fact]
    public void MissingIcTpFirmwareNamingReportsTheIcIssues()
    {
        ICanonicalDynamicCompilationAdapter borrowed =
            new V2ComparisonFirmwareSource(new V2BuiltInFirmwareSource()).CreateDynamicCompiler().Require();
        // V2 finds its registration by IC and map only. The IC rule publishes no route for this IC Count variant.
        BuiltInV2Registration registration = BuiltInV2RegistrationRegistry.AbMerge[0];
        CapabilityRouteIdentity unpublished = new(registration.IcId, ExperienceIds.AbMerge, "unpublished",
            registration.MapVariantSetId!);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            borrowed.TryGetAbAuthoringDefinition(unpublished, out _, out _));

        Assert.Contains(CapabilityCatalogIssueCodes.RouteUnavailable, error.Message, StringComparison.Ordinal);
    }

    private static (string ProfileId, string ProfileVersion) ReadProfileIdentity(string path)
    {
        using JsonDocument profile = JsonDocument.Parse(File.ReadAllText(path));
        return (profile.RootElement.GetProperty("profileId").GetString()!,
            profile.RootElement.GetProperty("profileVersion").GetString()!);
    }

    private static IEnumerable<string> Strings(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => [element.GetString()!],
            JsonValueKind.Object => element.EnumerateObject().SelectMany(static property => Strings(property.Value)),
            JsonValueKind.Array => element.EnumerateArray().SelectMany(Strings),
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False or
                JsonValueKind.Null or JsonValueKind.Undefined => [],
            _ => throw new InvalidOperationException("Unknown JSON value kind."),
        };
    }

    private static IEnumerable<JsonProperty> Properties(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject().SelectMany(static property =>
                Properties(property.Value).Prepend(property)),
            JsonValueKind.Array => element.EnumerateArray().SelectMany(Properties),
            JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False or
                JsonValueKind.Null or JsonValueKind.Undefined => [],
            _ => throw new InvalidOperationException("Unknown JSON value kind."),
        };
    }
}
