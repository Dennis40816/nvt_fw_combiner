// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

// Owner search: reuse NeutralPlanComparison and IcContractStructuralComparer.
// This is a test evidence envelope, not another firmware projection or compiler.
internal static class IcFrozenV2Oracle
{
    internal const string WriteVariable = "NFC_WRITE_V2_ORACLE";
    internal const string RelativePath = "docs/references/ic-v2-oracle/oracle.json";

    internal static string HashBytes(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    internal static JsonElement Read()
    {
        string path = RepositoryPaths.FromRepositoryRoot(RelativePath.Split('/'));
        if (!File.Exists(path))
        {
            throw new InvalidDataException("Frozen V2 oracle is missing: " + RelativePath +
                ". Before deleting V2, set " + WriteVariable + "=1 and run " +
                "dotnet test tests/NvtFwCombiner.Bootstrap.Tests -c Release --filter FullyQualifiedName~IcFrozenV2OracleTests");
        }
        using FileStream stream = File.OpenRead(path);
        using JsonDocument document = JsonDocument.Parse(stream);
        JsonElement root = document.RootElement.Clone();
        AssertInventory(root);
        return root;
    }

    internal static JsonElement Product(CompiledComposition composition)
    {
        V2CompiledCompositionDetails details = composition.V2Details;
        return IcContractStructuralComparer.Freeze(new
        {
            Plan = new
            {
                composition.Plan.OutputSpaceId,
                composition.Plan.Initializations,
                AddressSpaces = composition.Plan.AddressSpaces.OrderBy(static space => space.AddressSpaceId, StringComparer.Ordinal).ToArray(),
                Operations = NeutralPlanComparison.Project(composition.Plan),
            },
            OperationIdentities = composition.Plan.OrderedOperations.Select(static operation => new { operation.OperationId, operation.Sequence }).ToArray(),
            details.InputContract,
            details.RegionAccessContract,
            details.OutputNamingRequirement,
            details.IcNumberInputMode,
            details.AdditionalDeliveries,
            details.Ab,
            ValidationIdentities = details.Provenance.ValidationRequirements.Select(static validation => new
            {
                validation.RuleId,
                validation.Stage,
                validation.Severity,
                validation.IssueCode,
                Kind = validation.GetType().FullName,
            }).ToArray(),
            ValidationRequirements = NeutralPlanComparison.ProjectValidations([.. details.Provenance.ValidationRequirements.Where(static validation => validation is not CompiledBankScopedValidation)], "validations"),
            BankValidations = (details.Provenance.Context as RuntimeReferenceBankReplaceV2CompilationContext)?.Banks.ToDictionary(static bank => bank.BankId,
                static bank => NeutralPlanComparison.ProjectValidations(bank.LocalComposition.V2Details.Provenance.ValidationRequirements, "bankValidations." + bank.BankId), StringComparer.Ordinal)
                ?? new Dictionary<string, ImmutableArray<NeutralValue>>(StringComparer.Ordinal),
            OutputCapacity = composition.Plan.OutputInitialization.Capacity,
            details.Provenance.Promotion,
            details.Provenance.ProfileEvidenceRefs,
            Context = details.Provenance.Context.ContractFacts,
            MemoryGeometry = (details.Provenance.Context as MapBoundV2CompilationContext)?.ResolvedMap.ImageMap.Geometry,
            ReportIdentity = new
            {
                details.ProfileId,
                details.ProfileVersion,
                details.ExperienceId,
                details.CompositionKind,
                details.Provenance.Bundle,
                details.Provenance.ProfileEntry,
                details.Provenance.RequiredCapabilities,
                details.Provenance.BankReplaceDefinition,
                ResolvedSource = details.Provenance.Context is MapBoundV2CompilationContext context ? new
                {
                    context.ResolvedMap.FamilyId,
                    context.ResolvedMap.FamilyVersion,
                    context.ResolvedMap.FamilyContentHash,
                    context.ResolvedMap.MemberId,
                    context.ResolvedMap.ModeId,
                    context.ResolvedMap.TopologySelection,
                    context.ResolvedMap.ResolutionFingerprint,
                    context.ResolvedMap.ImageMap.MapId,
                } : null,
                composition.Eligibility,
                composition.CompilationFingerprint,
                composition.CapabilityFingerprint,
            },
        });
    }

    internal static void Write(JsonElement value)
    {
        if (!StringComparer.Ordinal.Equals(Environment.GetEnvironmentVariable(WriteVariable), "1"))
        {
            throw new InvalidOperationException("Writing the V2 oracle requires " + WriteVariable + "=1.");
        }
        AssertInventory(value);
        string path = RepositoryPaths.FromRepositoryRoot(RelativePath.Split('/'));
        _ = Directory.CreateDirectory(Path.GetDirectoryName(path) ?? throw new InvalidDataException("Oracle has no parent."));
        using FileStream stream = File.Create(path);
        using Utf8JsonWriter writer = new(stream);
        value.WriteTo(writer);
    }

    internal static void AssertInventory(JsonElement value)
    {
        Assert.Equal(1, value.GetProperty("SchemaVersion").GetInt32());
        JsonElement[] selections = [.. value.GetProperty("Selections").EnumerateArray()];
        Assert.Equal(99, selections.Length);
        Assert.Equal(94, selections.Select(static row => row.GetProperty("RouteId").GetString()).Distinct(StringComparer.Ordinal).Count());
        string[] keys = [.. selections.Select(Key)];
        Assert.Equal(99, keys.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(keys.Order(StringComparer.Ordinal), keys);
        JsonElement[] preparations = [.. value.GetProperty("OutputPreparation").EnumerateArray()];
        Assert.Equal(94, preparations.Length);
        Assert.Equal(94, preparations.Select(static row => row.GetProperty("RouteId").GetString()).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(12, preparations.Count(static row => row.GetProperty("Status").GetString() == "InputsUnavailable"));
        Assert.Equal(IcRuleOutputFixture.NotRunPins.Select(static pin => pin.RouteId).Order(StringComparer.Ordinal),
            preparations.Where(static row => row.GetProperty("Status").GetString() == "InputsUnavailable")
                .Select(static row => row.GetProperty("RouteId").GetString()).Order(StringComparer.Ordinal));
        Assert.Equal(82, preparations.Count(static row => row.GetProperty("Status").GetString() == "Captured"));
        Assert.Equal(selections.Select(static row => row.GetProperty("RouteId").GetString()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal),
            preparations.Select(static row => row.GetProperty("RouteId").GetString()).Order(StringComparer.Ordinal));
    }

    internal static string Key(JsonElement row)
    {
        return string.Join("|", row.GetProperty("RouteId").GetString(), row.GetProperty("Binding").GetString(),
            row.GetProperty("Layout").GetString(), row.GetProperty("Plan").GetString());
    }
}
