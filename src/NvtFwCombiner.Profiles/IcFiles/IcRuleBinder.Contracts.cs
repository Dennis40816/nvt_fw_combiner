// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using NvtFwCombiner.Contracts.Profiles;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleBinder
{
    private static ImmutableDictionary<string, IcViewContract> ViewContracts(YamlNode node)
    {
        ImmutableDictionary<string, IcViewContract>.Builder contracts = ImmutableDictionary.CreateBuilder<string, IcViewContract>(StringComparer.Ordinal);
        foreach (YamlNode declaration in Items(node, "contracts"))
        {
            YamlNode expanded = declaration;
            if (OptionalText(declaration, "extends") is { } parent)
            {
                YamlNode? original = Items(node, "contracts").FirstOrDefault(item => Text(item, "id") == parent);
                if (!contracts.ContainsKey(parent) || original is null || Optional(original, "extends") is not null)
                {
                    throw Error(declaration, IcFileErrorCode.DanglingReference, parent);
                }
                HashSet<string> present = [.. Map(declaration).Entries.Select(static entry => entry.Key.Text)];
                expanded = new YamlMapping([.. Map(original).Entries.Where(entry => !present.Contains(entry.Key.Text)),
                    .. Map(declaration).Entries], declaration.Mark);
            }
            string[] required = ["inputs", "bindings", "groups", "access", "views"];
            foreach (string field in required)
            {
                _ = Required(expanded, field);
            }
            IcViewContract contract = ViewContract(expanded);
            if (!contracts.TryAdd(contract.Id, contract))
            {
                throw Error(declaration, IcFileErrorCode.DuplicateId, contract.Id);
            }
        }
        return contracts.ToImmutable();
    }

    private static IcViewContract ViewContract(YamlNode node)
    {
        try
        {
            ImmutableArray<CompositionInputSlotDefinition> inputs = [.. Items(node, "inputs").Select(InputDefinition)];
            ImmutableArray<IcInputBinding> bindings = [.. Items(node, "bindings").Select(InputBinding)];
            return new IcViewContract(Text(node, "id"), inputs, bindings,
                [.. Items(node, "groups").Select(group => new IcInputGroup(new InputSelectionGroupDefinition(Text(group, "id"),
                    Strings(group, "inputs"), checked((int)Integer(Required(group, "min"))), checked((int)Integer(Required(group, "max")))), Strings(group, "applicable")))],
                [.. Items(node, "access").Select(access => new IcAccessRequirement(Text(access, "region"),
                    AccessKind(Text(access, "access"), access), Text(access, "reason"), Strings(access, "allowed-regions")))],
                [.. Items(node, "views").Select(view => new IcPhysicalView(Text(view, "id"), Text(view, "space"), Endpoint(view)))]);
        }
        catch (CompositionProfileNormalizationException error)
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, node.Mark, "inputs", error.Message));
        }
        catch (ArgumentException error)
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, node.Mark, "contracts", error.Message));
        }
        catch (OverflowException)
        {
            throw Error(node, IcFileErrorCode.RangeOverflow, "contracts");
        }
    }

    private static CompositionInputSlotDefinition InputDefinition(YamlNode node)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            WriteJson(writer, node);
        }
        CompositionProfileInputSlotDocument document = JsonSerializer.Deserialize(stream.ToArray(),
            ProfileBundleSemanticJsonContext.Default.CompositionProfileInputSlotDocument)
            ?? throw Error(node, IcFileErrorCode.InvalidField, "inputs");
        return CompositionProfileNormalizer.NormalizeInputSlot(document);
    }

    private static IcInputBinding InputBinding(YamlNode node)
    {
        CompiledInputInstancePolicy policy = Text(node, "policy") switch
        {
            "singleton" => CompiledInputInstancePolicy.Singleton,
            "per-binding" => CompiledInputInstancePolicy.PerBinding,
            _ => throw Error(node, IcFileErrorCode.InvalidField, "policy"),
        };
        return new IcInputBinding(OptionalText(node, "source-input") ?? Text(node, "input"),
            new CompiledInputSpaceBinding(Text(node, "space"), Text(node, "input"), policy));
    }

    private static void WriteJson(Utf8JsonWriter writer, YamlNode node, string? member = null)
    {
        switch (node)
        {
            case YamlMapping mapping:
                writer.WriteStartObject();
                foreach (YamlEntry entry in mapping.Entries)
                {
                    writer.WritePropertyName(InputJsonName(entry.Key.Text));
                    WriteJson(writer, entry.Value, entry.Key.Text);
                }
                writer.WriteEndObject();
                break;
            case YamlSequence sequence:
                writer.WriteStartArray();
                foreach (YamlNode item in sequence.Items)
                {
                    WriteJson(writer, item, member);
                }
                writer.WriteEndArray();
                break;
            case YamlScalar scalar:
                switch (scalar.Kind)
                {
                    case YamlScalarKind.String:
                        if (member is "bytes" or "minimum-bytes" or "maximum-bytes" or "expected-outer-lengths")
                        {
                            writer.WriteNumberValue(Hex(scalar));
                        }
                        else
                        {
                            writer.WriteStringValue(scalar.Text);
                        }
                        break;
                    case YamlScalarKind.Integer: writer.WriteNumberValue(long.Parse(scalar.Text, CultureInfo.InvariantCulture)); break;
                    case YamlScalarKind.Boolean: writer.WriteBooleanValue(bool.Parse(scalar.Text)); break;
                    case YamlScalarKind.Null: writer.WriteNullValue(); break;
                    default: throw Error(node, IcFileErrorCode.InvalidScalar);
                }
                break;
            default:
                throw Error(node, IcFileErrorCode.InvalidDocument);
        }
    }

    private static string InputJsonName(string name)
    {
        return name switch
        {
            "slot-id" => "slotId",
            "artifact-class" => "artifactClass",
            "accepted-extensions" => "acceptedExtensions",
            "not-applicable-reason" => "notApplicableReason",
            "length-rule" => "lengthRule",
            "minimum-bytes" => "minimumBytes",
            "maximum-bytes" => "maximumBytes",
            "expected-outer-lengths" => "expectedOuterLengths",
            "unexpected-outer-length-issue-code" => "unexpectedOuterLengthIssueCode",
            "warning-issue-code" => "warningIssueCode",
            "evidence-ref" => "evidenceRef",
            _ => name,
        };
    }

    private static RegionAccessKind AccessKind(string value, YamlNode node)
    {
        return value switch
        {
            "hidden" => RegionAccessKind.Hidden,
            "read-only" => RegionAccessKind.ReadOnly,
            "whole" => RegionAccessKind.Whole,
            "parts" => RegionAccessKind.Parts,
            "explicit-range" => RegionAccessKind.ExplicitRange,
            _ => throw Error(node, IcFileErrorCode.InvalidField, "access"),
        };
    }
}
