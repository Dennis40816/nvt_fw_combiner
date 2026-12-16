// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using NvtFwCombiner.Contracts.Profiles;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static class IcRuleBinder
{
    internal static IcRule Rule(YamlNode node)
    {
        return new IcRule(Text(node, "rule"), Strings(node, "ic-refs"),
            Items(node, "plans").Select(Plan).ToImmutableDictionary(static plan => plan.Id, StringComparer.Ordinal),
            Items(node, "naming").Select(IcNamingAdmission.Bind).ToImmutableDictionary(static naming => naming.Id, StringComparer.Ordinal))
        {
            Integrity = [.. Items(node, "integrity").Select(Integrity)],
            Contracts = ViewContracts(node),
            DefaultContractId = OptionalText(node, "default-contract"),
        };
    }

    private static IcRuleBinding Binding(YamlNode node)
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

    private static IcRulePlan Plan(YamlNode node)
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
                    YamlNode expected = Optional(item, "equals") ?? throw Error(item, IcFileErrorCode.InvalidCondition, fact);
                    conditions.Add(new WhenCondition<IcFactValue>.EqualTo(fact, Fact(expected), item.Mark));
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
        if (OptionalText(node, "region") is { } region)
        {
            return new IcEndpoint.Region(Text(node, "space"), region,
                Optional(node, "offset") is { } offset ? Hex(offset) : 0,
                Optional(node, "length") is { } length ? Hex(length) : null, node.Mark);
        }
        IcAddressedRange addressed = AddressedRange(node);
        return new IcEndpoint.Absolute(addressed.Space, addressed.Range, node.Mark);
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

    private static byte Fill(YamlNode node)
    {
        long value = Hex(node);
        return value <= byte.MaxValue ? (byte)value : throw Error(node, IcFileErrorCode.InvalidField, "fill");
    }

    private static OverlapPolicy Overlap(YamlNode node)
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

    internal static ImmutableDictionary<string, IcRuleBinding> Bindings(YamlMapping document)
    {
        ImmutableDictionary<string, IcRuleBinding> bindings = Items(document, "rules").Select(Binding)
            .ToImmutableDictionary(static binding => binding.Id, StringComparer.Ordinal);
        if (Optional(document, "binding-integrity") is not { } shared)
        {
            return bindings;
        }

        IcIntegrity preservation = Integrity(Required(shared, "integrity"));
        foreach (YamlNode target in Items(shared, "bindings"))
        {
            string id = Text(target, "id");
            IcRuleBinding binding = bindings.TryGetValue(id, out IcRuleBinding? found)
                ? found : throw Error(target, IcFileErrorCode.DanglingReference, id);
            IcIntegrity scoped = preservation with { ProcessorStages = Strings(target, "processor-stages") };
            bindings = bindings.SetItem(id, binding with
            {
                Plans = [.. binding.Plans.Select(link => link with { Integrity = [.. link.Integrity, scoped] })],
            });
        }

        return bindings;
    }

    // A preservation declaration belongs to one rule/layout/plan binding. The
    // raw layout remains unknown.
    internal static IcLayout IntegrityLayout(IcLayout layout, IcPlanBinding link, IcRule? rule = null, IcFacts? ic = null,
        IReadOnlyDictionary<string, IcInvocation>? invocations = null, IReadOnlyDictionary<string, IcFactValue>? facts = null)
    {
        if (link.Integrity.IsEmpty && (rule is null || rule.Integrity.IsEmpty))
        {
            return layout;
        }

        IcRulePlan? plan = rule?.Plans.GetValueOrDefault(link.PlanId);
        IcIntegrity[] integrity = [.. layout.Integrity];
        ImmutableArray<string>? bankStages = null;
        ImmutableArray<IcIntegrity> declarations = link.Integrity;
        HashSet<string> stages = [.. integrity.Where(static item => item.Run is not null).Select(static item => item.Id)];
        foreach (IcIntegrity declaration in rule?.Integrity ?? [])
        {
            IcIntegrity original = integrity.FirstOrDefault(item => item.Id == declaration.Id)
                ?? throw ErrorAt(layout, declaration.Id);
            ImmutableArray<string> processors = layout.BankProcessing.IsEmpty ? declaration.ProcessorStages
                : bankStages ??= BankIntegrityStages(layout, ic, plan);
            stages.UnionWith(processors);
            declarations = declarations.Add(declaration with
            {
                ReadLocations = original.ReadLocations,
                WriteLocations = original.WriteLocations,
                ProcessorStages = processors,
            });
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (IcIntegrity declaration in declarations)
        {
            int index = Array.FindIndex(integrity, item => item.Id == declaration.Id);
            if (!seen.Add(declaration.Id) || index < 0 || integrity[index].Kind != "unknown" ||
                declaration.Kind != "preserve" || declaration.Run is not null ||
                string.IsNullOrWhiteSpace(declaration.Reason) || declaration.Sources.IsEmpty ||
                !declaration.WriteLocations.SequenceEqual(integrity[index].WriteLocations) ||
                !declaration.ReadLocations.SequenceEqual(integrity[index].ReadLocations) ||
                declaration.Sources.Any(source => !layout.Inputs.ContainsKey(source)) ||
                declaration.ProcessorStages.Any(stage => !stages.Contains(stage)))
            {
                throw ErrorAt(layout, declaration.Id);
            }

            bool standard = plan?.Traits.IsStandard == true && declaration.WriteLocations.IsEmpty;
            if (standard || (declaration.WriteLocations.IsEmpty && link.Integrity.Contains(declaration)))
            {
                ProveEmptyPreservation(layout, plan, declaration, invocations);
            }
            integrity[index] = standard
                ? declaration with
                {
                    Sources = [.. declaration.Sources.Where(source => layout.Inputs[source].Required || facts?.ContainsKey(source) == true)],
                }
                : declaration;
        }

        return layout with { Integrity = [.. integrity] };
    }

    private static IcBindingException ErrorAt(IcLayout layout, string id)
    {
        return new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, layout.Mark, $"integrity.{id}"));
    }

    // Project the existing local preservation and finalizer facts. Compilation
    // still owns bank selection, rebasing, processor execution and write ranges.
    private static ImmutableArray<string> BankIntegrityStages(IcLayout layout, IcFacts? ic, IcRulePlan? plan)
    {
        if (ic is null || plan is null)
        {
            throw ErrorAt(layout, "bank-processing");
        }

        HashSet<string> stages = new(StringComparer.Ordinal);
        foreach (IcBankProcessing bank in layout.BankProcessing)
        {
            if (!ic.Bindings.TryGetValue(bank.RuleId, out IcRuleBinding? binding))
            {
                throw DanglingAt(layout, bank.RuleId);
            }

            if (binding.Plans.IsEmpty)
            {
                throw ErrorAt(layout, bank.RuleId);
            }

            foreach (IcPlanBinding local in binding.Plans)
            {
                if (!ic.Layouts.TryGetValue(local.LayoutId, out IcLayout? raw) || !raw.BankProcessing.IsEmpty)
                {
                    throw ErrorAt(layout, local.LayoutId);
                }

                IcLayout effective = IntegrityLayout(raw, local);
                if (IcMetadataProjector.UnknownIntegrityErrors(effective).FirstOrDefault() is { } unknown)
                {
                    throw new IcBindingException(unknown);
                }

                ImmutableArray<string> localStages = [.. effective.Integrity.SelectMany(static item => item.ProcessorStages)];
                if (localStages.IsEmpty)
                {
                    throw ErrorAt(layout, "bank-processing.stages");
                }

                stages.UnionWith(localStages);
            }

            if (bank.Finalize is { } finalize && !plan.Post.IsEmpty)
            {
                IcIntegrity stage = layout.Integrity.FirstOrDefault(item => item.Run == finalize)
                    ?? throw DanglingAt(layout, finalize);
                _ = stages.Add(stage.Id);
            }
        }

        return [.. stages.Order(StringComparer.Ordinal)];
    }

    // This projection runs before the reference pass, so it reports an unknown authored name the same way.
    private static IcBindingException DanglingAt(IcLayout layout, string id)
    {
        return new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference, layout.Mark, id));
    }

    // Empty locations retain immutable input provenance through the DP base and replace copies or exclusive step.
    // This does not claim CRC correctness or assign header locations.
    private static void ProveEmptyPreservation(IcLayout layout, IcRulePlan? plan, IcIntegrity preservation,
        IReadOnlyDictionary<string, IcInvocation>? invocations)
    {
        if (layout.Size.Length is not { } length || plan is not { Traits.IsStandard: true } ||
            layout.SourceEnvelope is { Reference: true } ||
            !layout.Banks.IsEmpty || !layout.BankProcessing.IsEmpty ||
            !layout.Checks.IsEmpty || !preservation.ProcessorStages.IsEmpty ||
            !plan.UserMappings.IsEmpty || !plan.OptionDefaults.IsEmpty ||
            plan.Initial is not
            {
                Kind: IcInitialKind.Blank, Fill: 0xFF, Length.LongestInputLength: true,
                Input: { } seed, Root: { } root
            } ||
            !layout.Inputs.TryGetValue(seed, out IcInput? seedInput) || !seedInput.Required ||
            plan.Pre.Any(static step => step.Kind != IcStepKind.CheckNonUniform) ||
            plan.Steps is not [IcStep overlay, ..] ||
            (overlay.Kind != IcStepKind.Overlay && overlay.Kind != IcStepKind.Copy) ||
            !layout.Regions.TryGetValue(root, out IcRegion? rootRegion) || rootRegion.Range != new ByteRange(0, length))
        {
            throw ErrorAt(layout, preservation.Id);
        }

        int seedCopyCount = overlay.Kind == IcStepKind.Overlay ? 1
            : plan.Steps.TakeWhile(static step => step.Overlap == OverlapPolicy.Reject).Count();
        long coveredUntil = 0;
        foreach (IcStep step in plan.Steps.Take(seedCopyCount))
        {
            if (!step.When.Conditions.IsEmpty || !step.FromFields.IsEmpty || step.Overlap != OverlapPolicy.Reject ||
                step.To is not IcEndpoint.Region { Space: CompositionAddressSpaceIds.OutputImage, Offset: 0, Length: null } target ||
                (step.Kind == IcStepKind.Overlay
                    ? target.RegionId != root || step.OverlaySources.Count(endpoint => endpoint is IcEndpoint.WholeInput && endpoint.Space == seed) != 1
                    : step.Kind != IcStepKind.Copy || step.From is not IcEndpoint.Region { Offset: 0, Length: null } source ||
                        source.Space != seed || source.RegionId != target.RegionId))
            {
                throw ErrorAt(layout, preservation.Id);
            }
            ByteRange range = IcRuleRanges.Resolve(layout, target).Range;
            if (range.Start != coveredUntil || range.EndExclusive > length)
            {
                throw ErrorAt(layout, preservation.Id);
            }
            coveredUntil = range.EndExclusive;
        }
        if (coveredUntil != length ||
            !preservation.Sources.Order(StringComparer.Ordinal).SequenceEqual(
                (overlay.Kind == IcStepKind.Overlay ? overlay.OverlaySources.Select(static source => source.Space) : [seed])
                    .Concat(plan.Steps.Skip(seedCopyCount).Select(static step => step.From?.Space ?? string.Empty))
                    .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)))
        {
            throw ErrorAt(layout, preservation.Id);
        }

        foreach (IcEndpoint source in overlay.Kind == IcStepKind.Overlay
            ? overlay.OverlaySources : [new IcEndpoint.WholeInput(seed, overlay.Mark)])
        {
            if (!layout.Inputs.TryGetValue(source.Space, out IcInput? input) ||
                input.Padding is not null || !plan.UsesInputs.Contains(source.Space, StringComparer.Ordinal))
            {
                throw ErrorAt(layout, preservation.Id);
            }
            AddressSpace declared = IcRuleInputGeometry.CreateDeclaredRuleInputAddressSpace(input, source.Mark);
            ByteRange range = source is IcEndpoint.WholeInput ? new ByteRange(0, declared.Length)
                : IcRuleRanges.Resolve(layout, source).Range;
            if (!declared.Contains(range) ||
                (source is not IcEndpoint.WholeInput && !new ByteRange(0, length).Contains(range)))
            {
                throw ErrorAt(layout, preservation.Id);
            }
        }

        foreach (IcStep copy in plan.Steps.Skip(seedCopyCount))
        {
            if (copy.Kind != IcStepKind.Copy || copy.Overlap != OverlapPolicy.ReplaceExisting ||
                copy.From is not { } source || copy.To is not { Space: CompositionAddressSpaceIds.OutputImage } destination ||
                !layout.Inputs.TryGetValue(source.Space, out IcInput? input) ||
                input.Padding is not null || !plan.UsesInputs.Contains(source.Space, StringComparer.Ordinal) ||
                (input.Required ? !copy.When.Conditions.IsEmpty : input.MinimumCount != 0 ||
                    !copy.When.Conditions.Any(condition => condition is WhenCondition<IcFactValue>.Present present && present.FactId == source.Space)) ||
                copy.When.Conditions.Any(condition => condition switch
                {
                    WhenCondition<IcFactValue>.Present present => present.FactId != source.Space,
                    WhenCondition<IcFactValue>.EqualTo equal => equal.FactId == source.Space,
                    _ => true,
                }))
            {
                throw ErrorAt(layout, preservation.Id);
            }
            ByteRange from = IcRuleRanges.Resolve(layout, source).Range;
            ByteRange to = IcRuleRanges.Resolve(layout, destination).Range;
            AddressSpace declared = IcRuleInputGeometry.CreateDeclaredRuleInputAddressSpace(input, source.Mark);
            if (!declared.Contains(from) || from.Length != to.Length || !new ByteRange(0, length).Contains(to) ||
                preservation.ReadLocations.Concat(preservation.WriteLocations).Any(location =>
                    location.Space == CompositionAddressSpaceIds.OutputImage && location.Range.Overlaps(to)))
            {
                throw ErrorAt(layout, preservation.Id);
            }
        }

        ProveOptionalFooter(layout, plan, preservation.Id, invocations);
    }

    private static void ProveOptionalFooter(IcLayout layout, IcRulePlan plan, string id,
        IReadOnlyDictionary<string, IcInvocation>? invocations)
    {
        if (plan.Post is not [IcStep { Kind: IcStepKind.Integrity, Run: { } run } footer] ||
            footer.When.Conditions is not [WhenCondition<IcFactValue>.EqualTo condition] ||
            condition.Expected != IcFactValue.Boolean(true) ||
            plan.Settings is not [IcSetting { Type: "boolean", Default: { } value } setting] ||
            value != IcFactValue.Boolean(false) || condition.FactId != "setting." + setting.Id ||
            invocations is null || !invocations.TryGetValue(run, out IcInvocation? invocation) ||
            invocation is not IcFooterInvocation || !layout.Integrity.Any(item => item.Run == run) ||
            layout.Integrity.Any(item => item.Run is not null && item.Run != run))
        {
            throw ErrorAt(layout, id);
        }
    }

    private static ImmutableDictionary<string, IcViewContract> ViewContracts(YamlNode node)
    {
        ImmutableDictionary<string, IcViewContract>.Builder contracts = ImmutableDictionary.CreateBuilder<string, IcViewContract>(StringComparer.Ordinal);
        ImmutableArray<YamlNode> declarations = Items(node, "contracts");
        string[] required = ["inputs", "bindings", "groups", "access", "views"];
        foreach (YamlNode declaration in declarations)
        {
            YamlNode expanded = declaration;
            if (OptionalText(declaration, "extends") is { } parent)
            {
                YamlNode? original = declarations.FirstOrDefault(item => Text(item, "id") == parent);
                if (!contracts.ContainsKey(parent) || original is null || Optional(original, "extends") is not null)
                {
                    throw Error(declaration, IcFileErrorCode.DanglingReference, parent);
                }
                HashSet<string> present = [.. Map(declaration).Entries.Select(static entry => entry.Key.Text)];
                expanded = new YamlMapping([.. Map(original).Entries.Where(entry => !present.Contains(entry.Key.Text)),
                    .. Map(declaration).Entries], declaration.Mark);
            }
            foreach (string field in required)
            {
                _ = Required(expanded, field);
            }
            IcViewContract contract = ViewContract(expanded);
            contracts.Add(contract.Id, contract);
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
        string input = Text(node, "input");
        return new IcInputBinding(OptionalText(node, "source-input") ?? input,
            new CompiledInputSpaceBinding(Text(node, "space"), input, policy));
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
