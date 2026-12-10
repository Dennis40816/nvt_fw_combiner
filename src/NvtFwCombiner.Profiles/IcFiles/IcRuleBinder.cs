// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleBinder
{
    internal static IcRule Rule(YamlNode node)
    {
        return new IcRule(Text(node, "rule"), Strings(node, "ic-refs"),
            Items(node, "plans").Select(Plan).ToImmutableDictionary(static plan => plan.Id, StringComparer.Ordinal),
            Items(node, "naming").Select(Naming).ToImmutableDictionary(static naming => naming.Id, StringComparer.Ordinal))
        {
            Integrity = [.. Items(node, "integrity").Select(Integrity)],
            Contracts = ViewContracts(node),
            DefaultContractId = OptionalText(node, "default-contract"),
        };
    }

    internal static IcRuleBinding Binding(YamlNode node)
    {
        return new IcRuleBinding(Text(node, "id"), Strings(node, "ic-refs"), Text(node, "rule"),
            [.. Items(node, "variants").Select(variant => new IcVariant(Text(variant, "id"),
                [.. Items(variant, "cases").Select(item => new IcVariantCase(When(Required(item, "when")), Text(item, "use")))]))],
            [.. Items(node, "plan-bindings").Select(link => new IcPlanBinding(
                Text(link, "layout"), Text(link, "plan"), Text(link, "naming-ref"))
                {
                    Integrity = [.. Items(link, "integrity").Select(Integrity)],
                })], node.Mark)
        {
            ContractId = OptionalText(node, "contract"),
        };
    }

    internal static IcRulePlan Plan(YamlNode node)
    {
        return new IcRulePlan(Text(node, "id"), Text(node, "kind"), Strings(node, "uses-inputs"),
            Initial(Required(node, "initial")), [.. Items(node, "settings").Select(Setting)],
            [.. Items(node, "user-mappings").Select(mapping => new IcMappingPolicy(Text(mapping, "input"),
                Text(mapping, "root"), Strings(mapping, "allowed-regions"), Overlap(mapping),
                Text(mapping, "length-policy"), Text(mapping, "on-protected")))],
            [.. Items(node, "option-defaults").Select(Setting)],
            Steps(node, "pre"), Steps(node, "steps"), Steps(node, "post"), node.Mark)
        {
            RequireAddendSource = Optional(node, "require-addend-source") is { } required && Boolean(required),
        };
    }

    internal static IcInitial Initial(YamlNode node)
    {
        return new IcInitial(Text(node, "kind") switch
        {
            "blank" => IcInitialKind.Blank,
            "clone" => IcInitialKind.Clone,
            _ => throw Error(node, IcFileErrorCode.InvalidField, "initial.kind"),
        }, Optional(node, "fill") is { } fill ? Fill(fill) : null, OptionalText(node, "input"),
            Optional(node, "length") is { } length ? Extent(length) : null,
            OptionalText(node, "root"),
            Optional(node, "size-without-source") is { } size ? Extent(size) : null);
    }

    internal static IcExtent Extent(YamlNode node)
    {
        return node is YamlScalar
            ? new IcExtent(Hex(node), null, null)
            : new IcExtent(null, OptionalText(node, "extent"), OptionalText(node, "setting"))
            {
                LongestInputLength = OptionalText(node, "inputs") switch
                {
                    null => false,
                    "longest" => true,
                    _ => throw Error(node, IcFileErrorCode.InvalidField, "length.inputs"),
                },
                FurthestPlacementEnd = OptionalText(node, "placements") switch
                {
                    null => false,
                    "furthest-end" => true,
                    _ => throw Error(node, IcFileErrorCode.InvalidField, "length.placements"),
                },
            };
    }

    internal static IcWhen When(YamlNode? node)
    {
        ImmutableArray<WhenCondition<IcFactValue>>.Builder conditions = ImmutableArray.CreateBuilder<WhenCondition<IcFactValue>>();
        ImmutableArray<YamlNode> items = node is null ? [] : node is YamlSequence sequence ? sequence.Items : [node];
        foreach (YamlNode item in items)
        {
            string fact = Text(item, "fact");
            switch (Text(item, "kind"))
            {
                case "present":
                    conditions.Add(new WhenCondition<IcFactValue>.Present(fact, item.Mark));
                    break;
                case "absent":
                    conditions.Add(new WhenCondition<IcFactValue>.Absent(fact, item.Mark));
                    break;
                case "equals":
                    if (Optional(item, "equals") is null)
                    {
                        throw Error(item, IcFileErrorCode.InvalidCondition, fact);
                    }

                    conditions.Add(new WhenCondition<IcFactValue>.EqualTo(fact, Fact(Required(item, "equals")), item.Mark));
                    break;
                case "interval":
                    int before = conditions.Count;
                    if (Optional(item, "at-least") is { } minimum)
                    {
                        conditions.Add(new WhenCondition<IcFactValue>.AtLeast(fact, Fact(minimum), item.Mark));
                    }

                    if (Optional(item, "at-most") is { } maximum)
                    {
                        conditions.Add(new WhenCondition<IcFactValue>.AtMost(fact, Fact(maximum), item.Mark));
                    }

                    if (Optional(item, "below") is { } below)
                    {
                        conditions.Add(new WhenCondition<IcFactValue>.Below(fact, Fact(below), item.Mark));
                    }

                    if (before == conditions.Count)
                    {
                        throw Error(item, IcFileErrorCode.InvalidCondition, fact);
                    }

                    break;
                default:
                    throw Error(item, IcFileErrorCode.InvalidCondition, fact);
            }
        }

        return new IcWhen(conditions.ToImmutable());
    }

    internal static IcFactValue Fact(YamlNode node)
    {
        return node is YamlScalar scalar
            ? scalar.Kind == YamlScalarKind.Integer ? IcFactValue.Integer(Integer(node)) : new IcFactValue(scalar.Kind, scalar.Text)
            : throw Error(node, IcFileErrorCode.InvalidField);
    }

    internal static ImmutableArray<IcStep> Steps(YamlNode node, string key)
    {
        return [.. Items(node, key).Select(Step)];
    }

    internal static IcStep Step(YamlNode node)
    {
        IcStepKind kind = Text(node, "kind") switch
        {
            "copy" => IcStepKind.Copy,
            "replace" => IcStepKind.Replace,
            "fill" => IcStepKind.Fill,
            "patch" => IcStepKind.Patch,
            "transform" => IcStepKind.Transform,
            "integrity" => IcStepKind.Integrity,
            "initialize" => IcStepKind.Initialize,
            "overlay" => IcStepKind.Overlay,
            "check-non-uniform" => IcStepKind.CheckNonUniform,
            _ => throw Error(node, IcFileErrorCode.UnsupportedStepKind),
        };
        return new IcStep(kind, OptionalText(node, "id"), When(Optional(node, "when")),
            Optional(node, "overlap") is not null ? Overlap(node) : null, node.Mark)
        {
            From = Optional(node, "from") is YamlMapping from ? Endpoint(from) : null,
            To = Optional(node, "to") is YamlMapping to ? Endpoint(to) : null,
            InitializeTargetSpace = kind == IcStepKind.Initialize ? Text(node, "to") : null,
            OverlaySources = kind == IcStepKind.Overlay ? [.. Items(node, "from").Select(source =>
                Optional(source, "region") is null && Optional(source, "start") is null
                    ? new IcEndpoint.WholeInput(Text(source, "space"), source.Mark) : Endpoint(source))] : [],
            OverlayPlacements = kind == IcStepKind.Overlay ? [.. Items(node, "from").Select(source =>
                Optional(source, "placement") is { } placement ? Endpoint(placement) : null)] : [],
            Fill = Optional(node, "fill") is { } fill ? Fill(fill) : null,
            Scalar = Optional(node, "scalar") is YamlScalar scalar ? scalar.Text : null,
            Encoding = OptionalText(node, "encoding"),
            Addend = Optional(node, "addend") is { } addend ? Integer(addend) : null,
            AddendSource = Optional(node, "addend-source") is { } source ? BindAddendSource(source) : null,
            Run = OptionalText(node, "run"),
            Initial = Optional(node, "initial") is { } initial ? Initial(initial) : null,
            FromFields = Strings(node, "from-fields"),
            Diagnostic = OptionalText(node, "diagnostic"),
        };
    }

    private static ScalarTransformAddendSource BindAddendSource(YamlNode node)
    {
        string source = Text(node, "source-region-instance");
        string target = Text(node, "target-region-instance");
        return string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(target)
            ? throw Error(node, IcFileErrorCode.InvalidField, "addend-source")
            : ScalarTransformAddendSource.RegionInstanceDelta(source, target);
    }

    internal static IcEndpoint Endpoint(YamlNode node)
    {
        return OptionalText(node, "region") is { } region
            ? new IcEndpoint.Region(Text(node, "space"), region,
                Optional(node, "offset") is { } offset ? Hex(offset) : 0,
                Optional(node, "length") is { } length ? Hex(length) : null, node.Mark)
            : new IcEndpoint.Absolute(Text(node, "space"), AddressedRange(node).Range, node.Mark);
    }

    internal static IcAddressedRange AddressedRange(YamlNode node)
    {
        string space = Text(node, "space");
        return new IcAddressedRange(space, Value(HexRangeParser.FromStartEnd(
            space, Text(node, "start"), Text(node, "end"), node.Mark)));
    }

    internal static IcRegion Region(YamlNode node)
    {
        IcAddressedRange addressed = AddressedRange(node);
        return new IcRegion(Text(node, "id"), addressed.Space, addressed.Range,
            OptionalText(node, "kind"), OptionalText(node, "owner"), OptionalText(node, "parent"),
            OptionalText(node, "access"), Optional(node, "align") is { } align ? Integer(align) : null,
            OptionalText(node, "origin") ?? "map", node.Mark)
        {
            WriteConstraint = OptionalText(node, "write-constraint"),
        };
    }

    internal static IcInput Input(YamlNode node)
    {
        YamlNode tooShort = Required(node, "too-short");
        YamlNode count = Required(node, "count");
        return new IcInput(Text(node, "id"), Text(node, "kind"), Boolean(Required(node, "required")),
            [.. Items(node, "sizes").Select(Hex)],
            Optional(node, "min-length") is { } minimum ? Hex(minimum) : null,
            Optional(node, "max-length") is { } maximum ? Hex(maximum) : null,
            tooShort is YamlScalar ? Text(tooShort) : Text(tooShort, "kind"),
            tooShort is YamlMapping ? Fill(Required(tooShort, "fill")) : null,
            Text(node, "too-long"), Integer(Required(count, "min")),
            Optional(count, "max") is { } maxCount ? Integer(maxCount) : null,
            [.. Items(node, "container-sizes").Select(Hex)]);
    }

    internal static IcIntegrity Integrity(YamlNode node)
    {
        return new IcIntegrity(Text(node, "id"), OptionalText(node, "run"), OptionalText(node, "kind"),
            OptionalText(node, "reason"), [.. Items(node, "read-locations").Select(AddressedRange)],
            [.. Items(node, "write-locations").Select(AddressedRange)])
        {
            Sources = Strings(node, "sources"),
            ProcessorStages = Strings(node, "processor-stages"),
        };
    }

    internal static byte Fill(YamlNode node)
    {
        long value = Hex(node);
        return value <= byte.MaxValue ? (byte)value : throw Error(node, IcFileErrorCode.InvalidField, "fill");
    }

    internal static OverlapPolicy Overlap(YamlNode node)
    {
        return OptionalText(node, "overlap") switch
        {
            null or "reject" => OverlapPolicy.Reject,
            "replace-existing" => OverlapPolicy.ReplaceExisting,
            _ => throw Error(node, IcFileErrorCode.InvalidField, "overlap"),
        };
    }

    private static IcSetting Setting(YamlNode node)
    {
        return new IcSetting(Text(node, "id"), Text(node, "type"),
            Optional(node, "default") is { } value ? Fact(value) : null,
            Strings(node, "values"), Optional(node, "min-length") is { } minimum ? Hex(minimum) : null,
            Optional(node, "max-length") is { } maximum ? Hex(maximum) : null);
    }

    private static IcNaming Naming(YamlNode node)
    {
        return IcNamingAdmission.Bind(node);
    }
}
