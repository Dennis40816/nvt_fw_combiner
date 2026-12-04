// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections;
using System.Collections.Immutable;
using System.Reflection;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal enum IcCatalogComparisonDisposition { Equal, Different, MissingDeclaration, ApprovedDifference }

internal sealed record IcCatalogCompatibilityFact(
    string Path, object? ProductValue, object? IcValue, IcCatalogComparisonDisposition Disposition);

internal sealed record IcCatalogCompatibilityPin(
    string Path, object? ProductValue, object? IcValue, string RequiredDeclaration);

internal sealed record IcCatalogCompatibilityReport(
    ImmutableArray<IcCatalogCompatibilityFact> Facts, ImmutableArray<IcCatalogCompatibilityPin> Pins)
{
    // Accounting for a missing value does not make it equivalent or switch-ready.
    internal bool CanSwitch => Pins.IsEmpty && Facts.All(static fact => fact.Disposition == IcCatalogComparisonDisposition.Equal);
}

internal static class IcCatalogCompatibilityComparison
{
    // Binding-scoped preserve declarations remove the former AB/Replace blockers.
    // The six supported envelope Standard routes still declare unknown integrity.
    internal static ImmutableArray<IcCatalogIssue> BaselineIssues =>
    [
        new IcCatalogIssue(IcCatalogIssueCode.UnknownIntegrity,
            new IcCatalogRouteAxes("NT51950", "standard-merge", "selector-free", "nt51950-standard-merge-1024k")),
        new IcCatalogIssue(IcCatalogIssueCode.UnknownIntegrity,
            new IcCatalogRouteAxes("NT51950", "standard-merge", "selector-free", "nt51950-standard-merge-256k")),
        new IcCatalogIssue(IcCatalogIssueCode.UnknownIntegrity,
            new IcCatalogRouteAxes("NT51950", "standard-merge", "selector-free", "nt51950-standard-merge-512k")),
        new IcCatalogIssue(IcCatalogIssueCode.UnknownIntegrity,
            new IcCatalogRouteAxes("NT51951", "standard-merge", "selector-free", "nt51951-standard-merge-1024k")),
        new IcCatalogIssue(IcCatalogIssueCode.UnknownIntegrity,
            new IcCatalogRouteAxes("NT51951", "standard-merge", "selector-free", "nt51951-standard-merge-256k")),
        new IcCatalogIssue(IcCatalogIssueCode.UnknownIntegrity,
            new IcCatalogRouteAxes("NT51951", "standard-merge", "selector-free", "nt51951-standard-merge-512k")),
    ];

    internal static void AssertIssues(IEnumerable<IcCatalogIssue> expected, IEnumerable<IcCatalogIssue> actual)
    {
        Assert.Equal(OrderIssues(expected), OrderIssues(actual));
    }

    private static IcCatalogIssue[] OrderIssues(IEnumerable<IcCatalogIssue> issues)
    {
        return [.. issues.OrderBy(static issue => issue.Axes.IcId, StringComparer.Ordinal)
            .ThenBy(static issue => issue.Axes.WorkflowId, StringComparer.Ordinal)
            .ThenBy(static issue => issue.Axes.IcCountVariant, StringComparer.Ordinal)
            .ThenBy(static issue => issue.Axes.MapVariant, StringComparer.Ordinal)
            .ThenBy(static issue => issue.Code)];
    }

    internal static IcCatalogCompatibilityReport Compare(
        IcCatalogProductBaseline product, IcCatalogProjection projection, IcCatalogPolicyProjectionResult projected)
    {
        AssertIssues(BaselineIssues, projected.Issues);
        Assert.False(projected.Succeeded);
        Assert.Empty(projected.Routes);
        // Associate declarations only for this value audit. The policy join
        // remains rejected, with every exact blocker retained in the report.
        ImmutableArray<IcPolicyBoundCatalogRoute> comparisonRoutes =
            [.. projection.Routes.Select(routeFacts =>
            {
                IcCatalogRouteAxes axes = routeFacts.Axes;
                CapabilityRouteIdentity identity = new(axes.IcId, axes.WorkflowId, axes.IcCountVariant, axes.MapVariant);
                CanonicalCapabilityPolicyRoute policy = Assert.Single(projected.Policy.Routes,
                    row => row.Identity.RouteId == identity.RouteId);
                return new IcPolicyBoundCatalogRoute(identity, routeFacts, policy);
            }).OrderBy(static route => route.Identity.RouteId, StringComparer.Ordinal)];
        ImmutableArray<IcCatalogCompatibilityFact>.Builder facts = ImmutableArray.CreateBuilder<IcCatalogCompatibilityFact>();
        ImmutableArray<IcCatalogCompatibilityPin>.Builder pins = ImmutableArray.CreateBuilder<IcCatalogCompatibilityPin>();
        foreach (IcCatalogIssue issue in projected.Issues)
        {
            IcCatalogRouteAxes axes = issue.Axes;
            CapabilityRouteIdentity identity = new(axes.IcId, axes.WorkflowId, axes.IcCountVariant, axes.MapVariant);
            Pin(facts, pins, "/routes/" + identity.RouteId + "/integrity-blocker", CapabilityPublicationStatus.Supported,
                "layout.integrity: an explicit known contract is required before support admission", issue);
        }
        CanonicalCapabilityPolicySnapshot v2Policy = CanonicalCapabilityCatalogMigrationTests.LoadV2Policy();
        Assert.Equal(v2Policy.SourceSha256, product.SourceSha256);
        Assert.Equal(BuiltInCanonicalCapabilityPolicy.ExpectedSha256, projected.Policy.SourceSha256);
        Add(facts, "/catalog", (product.CatalogId, product.CatalogVersion),
            (projected.Policy.CatalogId, projected.Policy.CatalogVersion));
        BuiltInFirmwareCatalogBindings icBindings = CompositionHostServices.CreateBuiltInFirmwareSource().CreateCatalogBindings().Require();
        Func<CapabilityRouteIdentity, CanonicalDynamicRoute> icDynamic = icBindings.CreateDynamicRouteResolver();
        string[] expectedRoutes = [.. product.Routes.Select(static route => route.Identity.RouteId)];
        string[] actualRoutes = [.. comparisonRoutes.Select(static route => route.Identity.RouteId)];
        Add(facts, "/routes", expectedRoutes, actualRoutes);
        foreach (IcCatalogProductRoute route in product.Routes)
        {
            IcPolicyBoundCatalogRoute actual = Assert.Single(comparisonRoutes, row => row.Identity == route.Identity);
            string v2Fingerprint = Assert.Single(v2Policy.Routes, row => row.Identity == route.Identity).CapabilityFingerprint;
            string icFingerprint = icBindings.IsDynamicRoute(route.Identity)
                ? icDynamic(route.Identity).CapabilityFingerprint : icBindings.ResolveCompiledRoute(route.Identity).CapabilityFingerprint;
            Assert.Equal(v2Fingerprint, route.Support.Authoring.CapabilityFingerprint);
            Assert.Equal(v2Fingerprint, route.Support.Publication.CapabilityFingerprint);
            Assert.Equal(v2Fingerprint, route.Support.Evidence.CapabilityFingerprint);
            Assert.Equal(icFingerprint, actual.Policy.CapabilityFingerprint);
            Assert.Equal(icFingerprint, actual.Policy.Authoring.CapabilityFingerprint);
            Assert.Equal(icFingerprint, actual.Policy.Publication.CapabilityFingerprint);
            Assert.Equal(icFingerprint, actual.Policy.Evidence.CapabilityFingerprint);
            CompareRoute(product, route, comparisonRoutes, facts, pins);
        }

        foreach (IcCatalogProductIc ic in product.Ics)
        {
            CompareIc(ic, comparisonRoutes, facts, pins);
        }

        foreach (IcCatalogProductFamily family in product.Families)
        {
            CompareFamily(family, facts, pins);
        }

        Pin(facts, pins, "/defaults/preferred-ic", product.Defaults.PreferredIc, "publication.defaults: preferred IC id");
        Pin(facts, pins, "/defaults/fallback-ic", product.Defaults.FallbackIc, "publication.defaults: rank by route count, workflow count, then ordinal IC id");
        Pin(facts, pins, "/defaults/bank-options", product.Defaults.BankOptions, "publication.defaults: bank selection and null-preserving A/B version-edit defaults");
        return new IcCatalogCompatibilityReport(facts.ToImmutable(), pins.ToImmutable());
    }

    private static void CompareRoute(
        IcCatalogProductBaseline product, IcCatalogProductRoute expected, ImmutableArray<IcPolicyBoundCatalogRoute> comparisonRoutes,
        ImmutableArray<IcCatalogCompatibilityFact>.Builder facts, ImmutableArray<IcCatalogCompatibilityPin>.Builder pins)
    {
        IcPolicyBoundCatalogRoute actual = Assert.Single(comparisonRoutes, route => route.Identity.RouteId == expected.Identity.RouteId);
        string path = "/routes/" + expected.Identity.RouteId;
        CompiledProfilePromotion[] promotions = [.. expected.Profiles.Select(static profile => profile.Promotion)];
        ImmutableArray<IcCatalogProductInput>[] inputAcceptance = [.. expected.Profiles.Select(static profile => profile.Inputs)];
        CompiledOutputNamingRequirement[] namingContracts = [.. expected.Profiles.Select(static profile => profile.Naming)];
        Add(facts, path + "/ic", expected.Identity.IcId, Assert.Single(actual.Facts.Selections.Select(static selection => selection.Identity.IcId).Distinct(StringComparer.Ordinal)));
        Add(facts, path + "/workflow", expected.Identity.WorkflowId, Assert.Single(actual.Facts.Selections.Select(static selection => selection.Plan.Kind).Distinct(StringComparer.Ordinal)));
        Add(facts, path + "/authoring", expected.Support.Authoring, CanonicalCapabilityCatalogMigrationTests.Rebind(actual.Policy.Authoring, expected.Support.Authoring.CapabilityFingerprint));
        Add(facts, path + "/publication", expected.Support.Publication, CanonicalCapabilityCatalogMigrationTests.Rebind(actual.Policy.Publication, expected.Support.Publication.CapabilityFingerprint));
        Add(facts, path + "/evidence", expected.Support.Evidence, CanonicalCapabilityCatalogMigrationTests.Rebind(actual.Policy.Evidence, expected.Support.Evidence.CapabilityFingerprint));
        Pin(facts, pins, path + "/execution-state", expected.Support.ExecutionState, "Application admission: fixed versus per-authoring compilation, never inferred from rule existence");
        Pin(facts, pins, path + "/support-blockers", expected.Support.Blockers, "Application support matrix: exact compiler/policy/certification blockers");
        Pin(facts, pins, path + "/number-choice", expected.NumberChoice, "publication.route: exact workflow-scoped count token and label");
        Pin(facts, pins, path + "/ab-topology-choice", expected.AbTopologyChoice, "publication.route: explicit AB selector token and typed count selection");
        Pin(facts, pins, path + "/memory-context", expected.MemoryLayoutContext, "publication.context: same-IC exact Standard map, independently of report purposes");
        Pin(facts, pins, path + "/identity", expected.Identity, "publication.route: exact count/map axes and selected binding/layout/plan ids");
        Pin(facts, pins, path + "/compilation-contract", expected.CompilationContract, "definition: trusted dependency digest and compiler semantic id");
        Pin(facts, pins, path + "/promotion", promotions, "policy: explicit profile promotion/blockers/evidence; keep the policy owner");
        Pin(facts, pins, path + "/input-acceptance", inputAcceptance, "inputs: artifact class, role, extensions, normalization and acceptance issue identity");
        Pin(facts, pins, path + "/naming-contract", namingContracts, "naming: renderer, typed token sources, missing-value and invalid-character policy");
        Pin(facts, pins, path + "/report-identity", expected.ReportIdentities, "definition: source/unit/entry identity replacing bundle/profile provenance");
        Pin(facts, pins, path + "/report-metadata", expected.ReportMetadata, "publication.report: exact counterpart map and purpose bindings");
        CompareSelections(product, expected, actual, facts, pins, path);
    }

    private static void CompareIc(
        IcCatalogProductIc ic, ImmutableArray<IcPolicyBoundCatalogRoute> comparisonRoutes,
        ImmutableArray<IcCatalogCompatibilityFact>.Builder facts, ImmutableArray<IcCatalogCompatibilityPin>.Builder pins)
    {
        string path = "/ics/" + ic.IcId;
        Pin(facts, pins, path + "/family", ic.Family, "disclosure.family: family id, relationship kind and shared scope");
        Pin(facts, pins, path + "/profile-summary", ic.ProfileSummaries, "publication.profile-summary: id, workflow, compile/declaration readiness and issue codes");
        Pin(facts, pins, path + "/number-choices", ic.NumberChoices, "publication.selectors: ordered count tokens and display labels");
        Pin(facts, pins, path + "/ctrlram-number-choices", ic.CtrlRamNumberChoices, "publication.selectors.ctrlram-replace: ordered choices");
        Pin(facts, pins, path + "/general-replace-number-choices", ic.GeneralReplaceNumberChoices, "publication.selectors.general-replace: ordered choices");
        Pin(facts, pins, path + "/ab-topology-choices", ic.AbTopologyChoices, "publication.selectors.ab-merge: token and typed topology selection");
        Pin(facts, pins, path + "/general-initial-value", ic.GeneralInitialValue, "publication.defaults.general-merge: Standard-derived capacity or explicit refusal");
        Pin(facts, pins, path + "/dp-perspective", ic.IsDpPerspectiveIc, "disclosure: complete-source DP perspective");
        string[] actualWorkflows = [.. comparisonRoutes.Where(route => route.Identity.IcId == ic.IcId &&
                route.Policy.Authoring.Value == CapabilityAuthoringAvailability.Available)
            .Select(static route => route.Identity.WorkflowId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        string[] expectedWorkflows = [.. ic.Workflows];
        Add(facts, path + "/workflows", expectedWorkflows, actualWorkflows);
    }

    private static void CompareFamily(
        IcCatalogProductFamily family, ImmutableArray<IcCatalogCompatibilityFact>.Builder facts,
        ImmutableArray<IcCatalogCompatibilityPin>.Builder pins)
    {
        string path = "/families/" + family.FamilyId + "/" + family.Version;
        Pin(facts, pins, path + "/identity", (family.FamilyId, family.Version, family.ContentHash), "disclosure.family: versioned identity and dependency digest");
        Pin(facts, pins, path + "/map-bindings", family.Maps, "publication.maps: explicit canonical map-to-layout correspondence; layout existence is not a binding");
        Pin(facts, pins, path + "/relationships", family.Relationships, "disclosure.relationships: perfect/shared-fact membership, role, maps, facts, reason and evidence");
        Pin(facts, pins, path + "/capability-bindings", family.CapabilityBindings, "disclosure.capabilities: member/map state, direct source, alias chain, applicability and evidence");
        Pin(facts, pins, path + "/ab-format-policy", family.AbFormatPolicy, "definitions.format-policy: typed scope/common/formats/primary bindings/variants");
    }

    internal static bool SameValue(object? expected, object? actual)
    {
        if (ReferenceEquals(expected, actual))
        {
            return true;
        }

        if (expected is null || actual is null || expected.GetType() != actual.GetType())
        {
            return false;
        }

        Type type = expected.GetType();
        if (expected is string expectedText && actual is string actualText)
        {
            return string.Equals(expectedText, actualText, StringComparison.Ordinal);
        }

        if (type.IsPrimitive || type.IsEnum || expected is decimal or DateTime or DateTimeOffset or TimeSpan or Guid or Version)
        {
            return expected.Equals(actual);
        }

        if (expected is ReadOnlyMemory<byte> expectedBytes && actual is ReadOnlyMemory<byte> actualBytes)
        {
            return expectedBytes.Span.SequenceEqual(actualBytes.Span);
        }

        if (expected is IDictionary expectedMap && actual is IDictionary actualMap)
        {
            return SameDictionary(expectedMap, actualMap);
        }

        if (expected is IEnumerable expectedItems && actual is IEnumerable actualItems)
        {
            return SameSequence(expectedItems, actualItems);
        }

        // Only public value members are compared. No private implementation or
        // source text is inspected; sequence order remains a product value.
        PropertyInfo[] properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public);
        FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public);
        bool sameProperties = properties
            .Where(static property => property.GetMethod?.IsPublic == true && property.GetIndexParameters().Length == 0)
            .All(property => SameValue(property.GetValue(expected), property.GetValue(actual)));
        return sameProperties && fields.All(field => SameValue(field.GetValue(expected), field.GetValue(actual)));
    }

    private static bool SameDictionary(IDictionary expected, IDictionary actual)
    {
        if (expected.Count != actual.Count)
        {
            return false;
        }

        foreach (DictionaryEntry entry in expected)
        {
            if (!actual.Contains(entry.Key) || !SameValue(entry.Value, actual[entry.Key]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool SameSequence(IEnumerable expected, IEnumerable actual)
    {
        using IEnumerator<object?> right = actual.Cast<object?>().GetEnumerator();
        foreach (object? left in expected)
        {
            if (!right.MoveNext() || !SameValue(left, right.Current))
            {
                return false;
            }
        }

        return !right.MoveNext();
    }

    private static void CompareSelections(
        IcCatalogProductBaseline product, IcCatalogProductRoute expected, IcPolicyBoundCatalogRoute actual,
        ImmutableArray<IcCatalogCompatibilityFact>.Builder facts, ImmutableArray<IcCatalogCompatibilityPin>.Builder pins, string path)
    {
        foreach (IcCatalogSelectedFacts selection in actual.Facts.Selections)
        {
            string selectedPath = path + "/selections/" + selection.Identity.BindingId + "/" + selection.Identity.LayoutId;
            if (expected.BankDefinition is not null)
            {
                Pin(facts, pins, selectedPath + "/bank-definition", expected.BankDefinition,
                    "publication.bank-definition: exact local/layout parents, bank range and finalization identity");
                ImmutableArray<IcCatalogProductInput>[] parentInputs = [.. expected.Profiles.Select(static profile => profile.Inputs)];
                Pin(facts, pins, selectedPath + "/input-slots", parentInputs,
                    "publication.bank-inputs: composite Reference and shared replacement slots; parent slots are not a composite contract");
                IcCatalogOption? option = selection.Options.FirstOrDefault(static option => option.Id == "banks");
                IcCatalogOption expectedOption = new(IcCatalogOptionScope.Setting, "banks", "choice",
                    IcFactValue.String(product.Defaults.BankOptions.Banks switch
                    {
                        AbCtrlRamBankSelection.A => "a",
                        AbCtrlRamBankSelection.B => "b",
                        AbCtrlRamBankSelection.Both => "both",
                        _ => throw new InvalidOperationException("Unknown bank option."),
                    }), ["a", "b", "both"], null, null);
                Add(facts, selectedPath + "/bank-options", expectedOption, option);
            }
            else
            {
                IcCatalogProductProfile profile = Assert.Single(expected.Profiles);
                string[] inputIds = [.. profile.Inputs.Select(static input => input.SlotId)];
                string[] icInputIds = [.. selection.Inputs.Select(static input => input.Id)];
                if (expected.Identity.WorkflowId == ExperienceIds.GeneralReplace)
                {
                    // This declared representation difference is not silently normalized.
                    Assert.Equal(["reference", "source"], inputIds);
                    Assert.Equal(["reference-base", "source"], icInputIds);
                    Pin(facts, pins, selectedPath + "/input-slots", inputIds, "publication.input-bindings: reference -> reference-base address-space/slot mapping");
                }
                else
                {
                    Add(facts, selectedPath + "/input-slots", inputIds, icInputIds);
                }

                if (expected.Identity.WorkflowId == ExperienceIds.GeneralMerge)
                {
                    Add(facts, selectedPath + "/initial-fill", product.Defaults.GeneralFillByte, selection.Plan.Initial.Fill);
                }

                if (expected.Identity.WorkflowId == ExperienceIds.GeneralMerge)
                {
                    Pin(facts, pins, selectedPath + "/name-template", profile.Naming.FileNameTemplate,
                        "publication.naming: per-IC literal filename versus compiled-ic token renderer", selection.Naming.Template);
                }
                else
                {
                    Add(facts, selectedPath + "/name-template", profile.Naming.FileNameTemplate, selection.Naming.Template);
                }
                Add(facts, selectedPath + "/name-override", profile.Naming.AllowOverride, !selection.Naming.Locked);
            }

            IcCatalogOption[] nonBankOptions = [.. selection.Options.Where(static option => option.Id != "banks")];
            if (nonBankOptions.Length != 0)
            {
                IcCatalogOption[] noOptions = [];
                object productOptions = expected.Identity.WorkflowId == ExperienceIds.GeneralMerge
                    ? product.Ics.First(ic => ic.IcId == expected.Identity.IcId).GeneralInitialValue
                    : noOptions;
                Pin(facts, pins, selectedPath + "/options", productOptions,
                    "publication.options: product has General length/fill; footer and header-CRC toggles are not exposed by the current catalog", nonBankOptions);
            }
        }
    }

    private static void Add(ImmutableArray<IcCatalogCompatibilityFact>.Builder facts, string path, object? product, object? ic)
    {
        bool equal = product is string[] left && ic is string[] right
            ? left.SequenceEqual(right, StringComparer.Ordinal) : SameValue(product, ic);
        bool approved = product is string[] oldSlots && ic is string[] newSlots &&
            IcRuleRouteComparisonTests.MatchesExpectedDifferences(path,
                [new PlanDifference(path, JsonSerializer.Serialize(oldSlots), JsonSerializer.Serialize(newSlots))]);
        IcCatalogComparisonDisposition disposition = equal ? IcCatalogComparisonDisposition.Equal : approved
            ? IcCatalogComparisonDisposition.ApprovedDifference : IcCatalogComparisonDisposition.Different;
        if (!facts.Any(fact => fact.Path == path && fact.Disposition == disposition &&
            SameValue(fact.ProductValue, product) && SameValue(fact.IcValue, ic)))
        {
            facts.Add(new IcCatalogCompatibilityFact(path, product, ic, disposition));
        }
    }

    private static void Pin(
        ImmutableArray<IcCatalogCompatibilityFact>.Builder facts, ImmutableArray<IcCatalogCompatibilityPin>.Builder pins,
        string path, object? value, string declaration, object? icValue = null)
    {
        facts.Add(new IcCatalogCompatibilityFact(path, value, icValue, IcCatalogComparisonDisposition.MissingDeclaration));
        pins.Add(new IcCatalogCompatibilityPin(path, value, icValue, declaration));
    }
}
