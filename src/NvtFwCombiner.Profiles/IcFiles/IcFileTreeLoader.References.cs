// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcFileTreeLoader
{
    private static void CheckLinks(
        IcFacts ic, YamlMapping document, ImmutableDictionary<string, YamlMapping> documents,
        ImmutableDictionary<string, IcRule> rules, ImmutableDictionary<string, IcInvocation> invocations)
    {
        ImmutableDictionary<string, YamlNode> layouts = Index(Items(document, "layouts"));
        foreach (IcLayout layout in ic.Layouts.Values)
        {
            IcSourceContracts.Validate(layout);
            Require(layout.Integrity.All(static item => item.Kind != "preserve"), document, "integrity.preserve.binding-required");
        }

        foreach (IcRuleBinding binding in ic.Bindings.Values)
        {
            YamlNode bindingNode = Find(Index(Items(document, "rules")), binding.Id, document);
            Require(binding.IcRefs.All(ic.IcIds.Contains), bindingNode, binding.Id);
            IcRule rule = Find(rules, binding.RuleId, bindingNode);
            ValidateBindingDefaults(binding, rule, bindingNode);
            Require(binding.Variants.Length == 1, bindingNode, "variants");
            IcConditionAdmission.ValidateVariants(binding);
            string[] uses = [.. binding.Variants.SelectMany(static variant => variant.Cases).Select(static item => item.LayoutId).Distinct(StringComparer.Ordinal)];
            Require(uses.ToHashSet(StringComparer.Ordinal).SetEquals(binding.Plans.Select(static link => link.LayoutId)) &&
                binding.Plans.Select(static link => link.LayoutId).Distinct(StringComparer.Ordinal).Count() == binding.Plans.Length, bindingNode, "plan-bindings");
            foreach (IcPlanBinding link in binding.Plans)
            {
                IcLayout layout = Find(ic.Layouts, link.LayoutId, bindingNode);
                _ = IcRuleBinder.IntegrityLayout(layout, link, binding.IcRefs.All(rule.IcRefs.Contains) ? rule : null, ic, invocations);
                IcRulePlan plan = Find(rule.Plans, link.PlanId, bindingNode);
                IcNaming naming = Find(rule.Naming, link.NamingId, bindingNode);
                YamlNode rawLayout = ExpandLayout(Find(layouts, link.LayoutId, bindingNode), documents, document);
                CheckPlanLinks(ic, layout, plan, bindingNode, rules, invocations);
                IcSourceContracts.ValidatePlan(layout, plan);
                ImmutableDictionary<string, YamlNode> fields = layout.Fields.ToImmutableDictionary(
                    static field => field.Id, static field => (YamlNode)field.Resolved.Declaration, StringComparer.Ordinal);
                IcNamingAdmission.CheckMetadata(naming, layout);
                // Structure C's script currently checks metadata references only.
                // Rule-model admission also closes overlay field references;
                // overlay byte lowering remains explicitly unsupported.
                foreach (IcStep overlay in plan.Pre.Concat(plan.Steps).Concat(plan.Post)
                    .Where(static step => step.Kind == IcStepKind.Overlay))
                {
                    foreach (string reference in overlay.FromFields)
                    {
                        Require(HasField(fields, reference), rawLayout, reference);
                    }
                }

                foreach (YamlNode field in fields.Values)
                {
                    CheckMetadata(field, layout, plan);
                    foreach (YamlMapping node in Walk(field).OfType<YamlMapping>())
                    {
                        if (Optional(node, "from-fields") is { } from && Optional(node, "input") is null)
                        {
                            ImmutableArray<YamlNode> refs = from is YamlSequence sequence ? sequence.Items : [from];
                            Require(refs.All(reference => HasField(fields, Text(reference))), node, "from-fields");
                        }
                    }
                }

                foreach (IcNamingToken token in naming.Tokens.Where(static token => token.FromFields is not null))
                {
                    string reference = token.FromFields!;
                    string root = reference.StartsWith("fields.", StringComparison.Ordinal) ? reference[7..].Split('.')[0] : reference.Split('.')[0];
                    bool optionalProjection = fields.TryGetValue(root, out YamlNode? field) && Text(field, "kind") == "group" && token.MissingText is not null &&
                        ((token.Formatter == "dpcmi-version" && reference == "fields.version-info.dp") ||
                         (token.Formatter == "firmware-config-tp-version" && reference == "fields.version-info.tp"));
                    Require(HasField(fields, reference) || optionalProjection, bindingNode, reference);
                }

                List<YamlNode> surfaces = [rawLayout, .. fields.Values];
                YamlNode rawRule = documents.Values.First(node => OptionalText(node, "rule") == rule.Id);
                surfaces.Add(Find(Index(Items(rawRule, "plans")), plan.Id, rawRule));
                HashSet<string> runs = [.. layout.Integrity.Where(static item => item.Run is not null).Select(static item => item.Run!),
                    .. plan.Pre.Concat(plan.Steps).Concat(plan.Post).Where(static step => step.Run is not null).Select(static step => step.Run!),
                    .. layout.BankProcessing.Where(static bank => bank.Finalize is not null).Select(static bank => bank.Finalize!)];
                foreach (string run in runs)
                {
                    IcInvocation contract = Find(invocations, run, bindingNode);
                    if (contract is IcExternalInvocation { Placement: { } placement })
                    {
                        Require(fields.TryGetValue(placement.Marker, out YamlNode? marker), bindingNode, placement.Marker);
                        YamlNode? at = Optional(marker!, "at");
                        if (at is not YamlMapping || OptionalText(at, "kind") != "marker" || OptionalText(at, "match") != "unique")
                        {
                            throw Error(marker!, IcFileErrorCode.InvalidField, "placed-write.marker");
                        }
                    }
                    YamlNode invocation = documents.Where(static pair => pair.Key.StartsWith("tools/", StringComparison.Ordinal))
                        .SelectMany(static pair => Items(pair.Value, "invocations")).First(node => Text(node, "id") == run);
                    surfaces.Add(invocation);
                }

                CheckSurfaces(layout, surfaces);
                foreach (IcBank bank in layout.Banks)
                {
                    Require(layout.Regions.TryGetValue(bank.Id, out IcRegion? region) && region.Range.Start == bank.Start, rawLayout, bank.Id);
                    Require(layout.Banks.Count(other => other.InstanceId == bank.InstanceId) == 1 &&
                        (bank.RegionInstance is null || !layout.Regions.ContainsKey(bank.RegionInstance)), rawLayout, bank.InstanceId);
                }
            }
        }
    }

    private static void CheckPlanLinks(IcFacts ic, IcLayout layout, IcRulePlan plan, YamlNode node,
        ImmutableDictionary<string, IcRule> rules, ImmutableDictionary<string, IcInvocation> invocations)
    {
        CheckAbPlan(layout, plan);
        Require(plan.UsesInputs.All(layout.Inputs.ContainsKey), node, "uses-inputs");
        CheckPlanSpaces(layout, plan, invocations, node);
        if (plan.Initial.Input is { } input)
        {
            Require(layout.Inputs.ContainsKey(input), node, input);
        }

        foreach (IcMappingPolicy mapping in plan.UserMappings)
        {
            Require(layout.Inputs.ContainsKey(mapping.Input) &&
                (mapping.Root == CompositionAddressSpaceIds.OutputImage || layout.Regions.ContainsKey(mapping.Root)) &&
                mapping.AllowedRegions.All(layout.Regions.ContainsKey), node, mapping.Input);
        }

        if (layout.Recompute is { } recompute)
        {
            IcRuleBinding target = Find(ic.Bindings, recompute.RuleId, node);
            IcRule targetRule = Find(rules, target.RuleId, node);
            Require(targetRule.Plans.Values.All(static targetPlan => targetPlan.Kind == ExperienceIds.CtrlRamReplace) &&
                target.Plans.Any(link => Find(ic.Layouts, link.LayoutId, node).Integrity.Any(item => item.Run == recompute.Run)), node, recompute.RuleId);
            Require(invocations.ContainsKey(recompute.Run), node, recompute.Run);
        }

        foreach (IcBankProcessing bank in layout.BankProcessing)
        {
            Require(ic.Bindings.ContainsKey(bank.RuleId) && layout.Banks.Any(declaration => declaration.Id == bank.Bank) &&
                layout.Regions.ContainsKey(bank.Bank), node, bank.RuleId);
            Require(bank.Finalize is null || invocations.ContainsKey(bank.Finalize), node, bank.Finalize ?? bank.Bank);
        }

        foreach (IcRegion region in layout.Regions.Values.Where(static region => region.Parent is not null))
        {
            Require(layout.Regions.TryGetValue(region.Parent!, out IcRegion? parent) &&
                parent.Space == region.Space && parent.Range.Contains(region.Range), node, region.Parent!);
        }
    }

    private static void CheckPlanSpaces(IcLayout layout, IcRulePlan plan,
        ImmutableDictionary<string, IcInvocation> invocations, YamlNode node)
    {
        IcStep[] direct = [.. plan.Pre, .. plan.Steps, .. plan.Post];
        IcExternalInvocation[] processors = [.. direct.Where(static step => step.Run is not null)
            .Select(step => Find(invocations, step.Run!, node)).OfType<IcExternalInvocation>()];
        IcStep[] steps = [.. direct, .. processors.SelectMany(static processor => processor.Pre)];
        HashSet<string> spaces = [CompositionAddressSpaceIds.OutputImage, .. layout.Inputs.Keys,
            .. steps.Where(static step => step.InitializeTargetSpace is not null).Select(static step => step.InitializeTargetSpace!)];
        foreach (IcStep step in steps)
        {
            List<IcEndpoint> endpoints = [.. step.OverlaySources, .. step.OverlayPlacements.OfType<IcEndpoint>()];
            if (step.From is { } from)
            {
                endpoints.Add(from);
            }

            if (step.To is { } to)
            {
                endpoints.Add(to);
            }

            Require(endpoints.All(endpoint => spaces.Contains(endpoint.Space)), node,
                endpoints.FirstOrDefault(endpoint => !spaces.Contains(endpoint.Space))?.Space ?? "space");
        }

        foreach (IcExternalInvocation processor in processors)
        {
            IcEndpoint[] endpoints = [processor.Stage, .. processor.MayRead, .. processor.MayWrite,
                .. processor.Artifacts.Select(static artifact => artifact.From)];
            Require(endpoints.All(endpoint => spaces.Contains(endpoint.Space)), node,
                endpoints.FirstOrDefault(endpoint => !spaces.Contains(endpoint.Space))?.Space ?? "space");
        }
    }

    private static void CheckSurfaces(IcLayout layout, List<YamlNode> surfaces)
    {
        foreach (YamlMapping node in surfaces.SelectMany(Walk).OfType<YamlMapping>())
        {
            if (Optional(node, "region") is not null)
            {
                _ = IcRuleRanges.Resolve(layout, IcRuleBinder.Endpoint(node));
            }

            if (Optional(node, "within") is YamlScalar { Kind: YamlScalarKind.String, Text: { } within })
            {
                Require(layout.Regions.ContainsKey(within), node, within);
            }

            if (OptionalText(node, "extent") is { } extent)
            {
                Require(extent == "output" || layout.Extents.ContainsKey(extent), node, extent);
            }

            if (OptionalText(node, "kind") is "marker" or "selected")
            {
                Require(Optional(node, "within") is YamlScalar { Kind: YamlScalarKind.String }, node, "within");
            }

            if ((OptionalText(node, "algorithm") == "unknown" || Optional(node, "covers") is YamlScalar { Text: "unknown" }) &&
                string.IsNullOrWhiteSpace(OptionalText(node, "reason")))
            {
                throw Error(node, IcFileErrorCode.InvalidField, "reason");
            }
        }
    }

    private static bool HasField(IReadOnlyDictionary<string, YamlNode> fields, string reference)
    {
        string path = reference.StartsWith("fields.", StringComparison.Ordinal) ? reference[7..] : reference;
        IReadOnlyDictionary<string, YamlNode> scope = fields;
        foreach (string part in path.Split('.'))
        {
            if (!scope.TryGetValue(part, out YamlNode? field))
            {
                return false;
            }

            scope = Index(Items(field, "fields"));
        }

        return true;
    }

    private static void CheckMetadata(YamlNode field, IcLayout layout, IcRulePlan plan)
    {
        foreach (YamlMapping scope in Walk(field).OfType<YamlMapping>().Where(static item => OptionalText(item, "kind") is "group" or "structure" or "scalar" or "projection"))
        {
            ImmutableDictionary<string, YamlNode> fields = Index(Items(scope, "fields"));
            ImmutableDictionary<string, YamlNode> spans = Index(Items(scope, "spans"));
            ImmutableDictionary<string, YamlNode> series = Index(Items(scope, "series"));
            ImmutableDictionary<string, YamlNode> groups = Index(Items(scope, "groups"));
            foreach (YamlNode relation in Items(scope, "relations"))
            {
                Require(fields.ContainsKey(Text(relation, "field")) && fields.ContainsKey(Text(relation, "other")), relation, "relations");
            }

            foreach (YamlNode semantic in Items(scope, "semantics"))
            {
                Require((OptionalText(semantic, "id") is not { } id || fields.ContainsKey(id)) &&
                    (OptionalText(semantic, "span") is not { } span || spans.ContainsKey(span)), semantic, "semantics");
            }

            foreach (YamlNode item in series.Values)
            {
                Require(Items(item, "entries").All(entry => fields.ContainsKey(Text(entry, "field"))), item, "series");
                long[] indices = [.. Items(item, "entries").Select(entry => Integer(Required(entry, "index")))];
                Require(indices.Distinct().Count() == indices.Length && Items(item, "cases").All(caseNode =>
                    Items(caseNode, "indices").All(index => indices.Contains(Integer(index)))), item, "series.indices");
            }

            foreach (YamlNode group in groups.Values)
            {
                foreach (YamlEntry member in Items(group, "members").SelectMany(static item => Map(item).Entries))
                {
                    Require((member.Key.Text == "series-ref" ? series : fields).ContainsKey(Text(member.Value)), group, Text(member.Value));
                }
            }

            foreach (YamlNode binding in Items(scope, "bindings"))
            {
                Require(layout.Inputs.ContainsKey(Text(binding, "input")), binding, "input");
                if (Optional(binding, "relocation") is { } relocation)
                {
                    Require(groups.ContainsKey(Text(relocation, "group")) && Strings(relocation, "transforms").All(id =>
                        plan.Pre.Concat(plan.Steps).Concat(plan.Post).Any(step => step.Id == id && step.Kind == IcStepKind.Transform && step.Encoding == "u32le")), relocation, "relocation");
                }
                else
                {
                    foreach (YamlEntry target in Items(binding, "targets").SelectMany(static item => Map(item).Entries))
                    {
                        ImmutableDictionary<string, YamlNode> candidates = target.Key.Text switch
                        {
                            "field" => fields,
                            "span" => spans,
                            "series-ref" => series,
                            "group" => groups,
                            _ => throw Error(binding, IcFileErrorCode.InvalidField, "targets"),
                        };
                        Require(candidates.ContainsKey(Text(target.Value)), binding, Text(target.Value));
                    }
                }
            }

            foreach (YamlNode selection in Items(scope, "map-selection"))
            {
                Require(layout.Inputs.ContainsKey(Text(selection, "input")) && Strings(selection, "from-fields").All(fields.ContainsKey), selection, "map-selection");
            }
        }
    }

    private static void Require(bool condition, YamlNode node, string subject)
    {
        if (!condition)
        {
            throw Error(node, IcFileErrorCode.DanglingReference, subject);
        }
    }
}
