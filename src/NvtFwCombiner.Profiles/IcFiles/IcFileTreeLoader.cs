// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcFileTreeLoader
{
    // The host supplies a single read-only snapshot. No path in a source
    // document is ever opened; includes resolve only against this snapshot.
    // Only a caller whose documents were validated before they were embedded passes validate: false.
    internal static IcFileResult<IcRuleCatalog> Load(
        IEnumerable<IcFileSource> sources, Action<string>? schemaBuilt = null, bool validate = true)
    {
        try
        {
            ImmutableDictionary<string, YamlMapping> documents = ReadDocuments(SnapshotSources(sources), schemaBuilt, validate);
            return new IcFileResult<IcRuleCatalog>.Success(BindDocuments(documents));
        }
        catch (IcBindingException error)
        {
            return new IcFileResult<IcRuleCatalog>.Failure(error.Error);
        }
        catch (JsonException)
        {
            return new IcFileResult<IcRuleCatalog>.Failure(new IcFileError(IcFileErrorCode.InvalidDocument, new SourceMark(1, 1), "schema"));
        }
    }

    internal static Dictionary<string, string> SnapshotSources(IEnumerable<IcFileSource> sources)
    {
        Dictionary<string, string> text = new(StringComparer.Ordinal);
        foreach (IcFileSource source in sources)
        {
            string path = source.Path.Replace('\\', '/');
            if (path.StartsWith('/') || path.Contains(':') ||
                path.Split('/').Any(static part => part is ".." or "." or "") || !text.TryAdd(path, source.Text))
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidDocument, new SourceMark(1, 1), path));
            }
        }

        return text;
    }

    private static ImmutableDictionary<string, YamlMapping> ReadDocuments(
        Dictionary<string, string> text, Action<string>? schemaBuilt, bool validate)
    {
        ImmutableDictionary<string, YamlMapping>.Builder documents = ImmutableDictionary.CreateBuilder<string, YamlMapping>(StringComparer.Ordinal);
        Dictionary<string, string> kinds = new(StringComparer.Ordinal)
        {
            ["ic"] = "ic",
            ["rules"] = "rule",
            ["parts"] = "part",
            ["definitions"] = "definition",
            ["tools"] = "tool",
            ["catalog"] = "routes",
        };
        Dictionary<string, JsonDocument> schemas = new(StringComparer.Ordinal);
        try
        {
            foreach ((string path, string content) in text.OrderBy(static pair => pair.Key, StringComparer.Ordinal))
            {
                if (path.StartsWith("schema/", StringComparison.Ordinal))
                {
                    continue;
                }

                string folder = path.Split('/')[0];
                if (!kinds.TryGetValue(folder, out string? kind) ||
                    (!path.EndsWith(".yaml", StringComparison.Ordinal) && !path.EndsWith(".yml", StringComparison.Ordinal)) ||
                    !text.TryGetValue($"schema/{kind}.schema.json", out string? schemaText))
                {
                    throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidDocument, new SourceMark(1, 1), path));
                }

                YamlMapping document = Map(Value(RestrictedYamlReader.Read(content, path)));
                if (validate)
                {
                    if (!schemas.TryGetValue(schemaText, out JsonDocument? schema))
                    {
                        schema = ReadSourceSchema(schemaText, text);
                        schemas.Add(schemaText, schema);
                        schemaBuilt?.Invoke(schemaText);
                    }
                    IcSchemaValidator.Validate(document, schema.RootElement);
                }
                documents.Add(path, document);
            }
        }
        finally
        {
            foreach (JsonDocument schema in schemas.Values)
            {
                schema.Dispose();
            }
        }

        return documents.ToImmutable();
    }

    internal static IcRuleCatalog BindDocuments(ImmutableDictionary<string, YamlMapping> documents)
    {
        if (!documents.Keys.Any(static path => path.StartsWith("ic/", StringComparison.Ordinal)))
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.EmptyDocument, new SourceMark(1, 1), "ic"));
        }
        CheckLocalDeclarations(documents);
        ImmutableDictionary<string, IcRule> rules = documents.Where(static pair => pair.Key.StartsWith("rules/", StringComparison.Ordinal))
            .Select(static pair => IcRuleBinder.Rule(pair.Value)).ToImmutableDictionary(static rule => rule.Id, StringComparer.Ordinal);
        ImmutableDictionary<string, IcInvocation> invocations = BindInvocations(documents);
        foreach (IcRule rule in rules.Values)
        {
            CheckRuleContracts(rule);
        }
        ImmutableDictionary<string, IcFacts>.Builder ics = ImmutableDictionary.CreateBuilder<string, IcFacts>(StringComparer.Ordinal);
        ImmutableDictionary<string, YamlMapping> definitions = ReadDefinitions(documents);
        (string Kind, string Id)[]? aliasDeclarations = null;
        foreach ((string path, YamlMapping document) in documents.Where(static pair => pair.Key.StartsWith("ic/", StringComparison.Ordinal)))
        {
            (IcFacts facts, ImmutableDictionary<string, YamlNode> layouts) =
                BindIc(path, document, documents, definitions, ref aliasDeclarations);
            CheckLinks(facts, document, documents, layouts, rules, invocations);
            CheckViewContracts(facts, rules);
            ics.Add(path, facts);
        }

        BindFlashMaps(ics, documents, rules);
        return IcPublishedRouteAdmission.Bind(new IcRuleCatalog(ics.ToImmutable(), rules, invocations), documents);
    }

    private static void CheckLocalDeclarations(ImmutableDictionary<string, YamlMapping> documents)
    {
        List<IdDeclaration> declarations = [];
        foreach ((string path, YamlMapping document) in documents)
        {
            declarations.AddRange(RootDeclarations(path, document));

            foreach (YamlNode node in Walk(document))
            {
                if (node is YamlSequence sequence && sequence.Items.Length > 0 &&
                    sequence.Items.All(static item => item is YamlMapping && Optional(item, "id") is not null))
                {
                    _ = Index(sequence.Items);
                }

                if (node is YamlMapping mapping && Optional(mapping, "space") is not null &&
                    Optional(mapping, "start") is not null && Optional(mapping, "end") is not null)
                {
                    _ = IcRuleBinder.AddressedRange(mapping);
                }

                if (node is YamlMapping record)
                {
                    if (Optional(record, "when") is { } when)
                    {
                        IcConditionAdmission.Validate(IcRuleBinder.When(when), record.Mark);
                    }

                    if (Optional(record, "count") is YamlMapping count && Optional(count, "max") is { } maximum &&
                        Integer(Required(count, "min")) > Integer(maximum))
                    {
                        throw Error(count, IcFileErrorCode.InvalidField, "count");
                    }

                    if (OptionalText(record, "type") == "choice" && !Strings(record, "values").Contains(Text(record, "default"), StringComparer.Ordinal))
                    {
                        throw Error(record, IcFileErrorCode.InvalidField, "default");
                    }
                }
            }
        }

        _ = Value(IcFileIdIndex.RequireUnique(declarations));
    }

    private static ImmutableArray<IdDeclaration> RootDeclarations(string path, YamlMapping document)
    {
        if (path.StartsWith("catalog/", StringComparison.Ordinal))
        {
            return [];
        }
        string kind = path.Split('/')[0] switch
        {
            "rules" => "rule",
            "parts" => "part",
            "definitions" => "definition",
            "tools" => "tool",
            "ic" => "ic",
            _ => throw Error(document, IcFileErrorCode.InvalidDocument),
        };
        return kind == "ic"
            ? [.. Strings(document, "ic").Select(id => new IdDeclaration(kind, id, document.Mark))]
            : [new IdDeclaration(kind, Text(document, kind), document.Mark)];
    }

    private static (IcFacts Facts, ImmutableDictionary<string, YamlNode> Layouts) BindIc(
        string path, YamlMapping document, ImmutableDictionary<string, YamlMapping> documents,
        ImmutableDictionary<string, YamlMapping> definitions, ref (string Kind, string Id)[]? aliasDeclarations)
    {
        CheckVersionDeclarations(document, definitions);
        IcTopology? topology = Optional(document, "topology") is { } node
            ? new IcTopology(Text(node, "kind"), Integer(Required(node, "min-count")),
                Optional(node, "max-count") is { } max ? Integer(max) : null) : null;
        if (topology is { MaximumCount: { } maximum } && topology.MinimumCount > maximum)
        {
            throw Error(Required(document, "topology"), IcFileErrorCode.InvalidField, "topology");
        }

        ImmutableArray<string> ids = Strings(document, "ic");
        List<YamlNode> expandedLayouts = [];
        ImmutableDictionary<string, IcLayout>.Builder layouts = ImmutableDictionary.CreateBuilder<string, IcLayout>(StringComparer.Ordinal);
        foreach (YamlNode layout in Items(document, "layouts"))
        {
            YamlMapping expanded = ExpandLayout(layout, documents, document, definitions);
            expandedLayouts.Add(expanded);
            IcLayout bound = BindViewLayout(expanded, definitions, document);
            layouts.Add(bound.Id, bound);
        }

        IcFacts facts = new(path, ids, topology, layouts.ToImmutable(), IcRuleBinder.Bindings(document))
        {
            Sizes = [.. Items(document, "sizes").Select(Hex)],
            ReadViews = ReadViews(document),
            MetadataFamilies = IcMetadataEnvelopeAdmission.Read(document),
            Disclosure = IcDisclosureAdmission.Read(document),
            DisclosurePostbuild = IcDisclosureAdmission.ReadPostbuild(document),
            IdentityAliases = ReadIdentityAliases(document, aliasDeclarations ??=
                [.. documents.Values.SelectMany(static source => AliasDeclarations(source, "document"))]),
        };
        return (facts, Index(expandedLayouts));
    }

    private static YamlMapping ExpandLayout(YamlNode node, ImmutableDictionary<string, YamlMapping> documents, YamlNode document,
        ImmutableDictionary<string, YamlMapping> definitions)
    {
        Dictionary<string, ImmutableArray<YamlNode>.Builder> groups = new(StringComparer.Ordinal);
        string[] names = ["regions", "fields", "inputs", "integrity", "checks", "extents"];
        foreach (string group in names)
        {
            groups.Add(group, Items(node, group).ToBuilder());
        }

        foreach (YamlNode include in Items(node, "include"))
        {
            string path = Text(include, "file");
            if (!path.StartsWith("parts/", StringComparison.Ordinal) || !documents.TryGetValue(path, out YamlMapping? part))
            {
                throw Error(include, IcFileErrorCode.DanglingReference, path);
            }

            YamlNode source = OptionalText(include, "fact-set") is { } setId
                ? Find(Index(Items(part, "fact-sets")), setId, include) : part;
            foreach (string group in names)
            {
                string refs = group switch
                {
                    "regions" => "region-refs",
                    "fields" => "field-refs",
                    "inputs" => "input-refs",
                    "integrity" => "integrity-refs",
                    "checks" => "check-refs",
                    "extents" => "extent-refs",
                    _ => throw new InvalidOperationException("Unknown include group."),
                };
                ImmutableDictionary<string, YamlNode> available = Index(Items(source, group));
                foreach (string id in Strings(include, refs))
                {
                    groups[group].Add(Find(available, id, include));
                }
            }
        }

        ImmutableArray<YamlEntry>.Builder entries = Map(node).Entries.Where(entry => !groups.ContainsKey(entry.Key.Text)).ToImmutableArray().ToBuilder();
        foreach ((string group, ImmutableArray<YamlNode>.Builder values) in groups)
        {
            _ = Index(values);
            entries.Add(new YamlEntry(new YamlScalar(YamlScalarKind.String, group, node.Mark), new YamlSequence(values.ToImmutable(), node.Mark)));
        }

        return ExpandVersionInfo(new YamlMapping(entries.ToImmutable(), node.Mark), document, definitions);
    }

    private static IcLayout BindLayout(YamlNode node, ImmutableDictionary<string, YamlMapping> definitions)
    {
        ImmutableDictionary<string, IcRegion> regions = Items(node, "regions").Select(IcRuleBinder.Region)
            .ToImmutableDictionary(static region => region.Id, StringComparer.Ordinal);
        IcExtent size = IcRuleBinder.Extent(Required(node, "size"));
        ImmutableArray<IcFileError> regionIssues = [];
        if (size.Length is { } length)
        {
            regionIssues = RegionChecks.Check(Text(node, "id"), length,
                [.. regions.Values.Where(static region => region.Origin == "map").Select(static region =>
                    new ResolvedRegion(region.Id, region.Range, region.Parent, region.Mark))]);
            // Structure C permits named overlapping facets. Preserve graph
            // diagnostics for comparison; no such layout may become executable.
            IcFileError? fatal = regionIssues.FirstOrDefault(static error => error.Code is not
                (IcFileErrorCode.RegionPartitionDiscontinuity or IcFileErrorCode.RegionPartitionIncomplete));
            if (fatal is not null)
            {
                throw new IcBindingException(fatal);
            }
        }

        ImmutableDictionary<string, YamlNode> checks = Index(Items(node, "checks"));
        ImmutableArray<string> order = Strings(node, "check-order");
        bool hasOrder = Optional(node, "check-order") is not null;
        IcLayout layout = hasOrder && (order.Length != checks.Count || order.Distinct(StringComparer.Ordinal).Count() != order.Length || order.Any(id => !checks.ContainsKey(id)))
            ? throw Error(node, IcFileErrorCode.DanglingReference, "check-order")
            : new IcLayout(Text(node, "id"), size, regions,
                Items(node, "inputs").Select(IcRuleBinder.Input).ToImmutableDictionary(static input => input.Id, StringComparer.Ordinal),
                Items(node, "extents").ToImmutableDictionary(item => Text(item, "id"), item => Hex(Required(item, "length")), StringComparer.Ordinal),
                [.. Items(node, "integrity").Select(IcRuleBinder.Integrity)],
                [.. Items(node, "fields").Select(field => IcMetadataBinding.Locate(field, definitions))],
                [.. (hasOrder ? [.. order.Select(id => checks[id])] : Items(node, "checks")).Select(Check)],
                [.. Items(node, "banks").Select(bank => new IcBank(Text(bank, "id"), Hex(Required(bank, "start")))
                {
                    RegionInstance = OptionalText(bank, "region-instance"),
                    TpCodeRegion = Text(bank, "tp-code-region"),
                })],
                [.. Items(node, "bank-processing").Select(bank => new IcBankProcessing(Text(bank, "bank"), Text(bank, "rule"),
                    [.. Items(bank, "address-rebases").Select(rebase => new IcAddressRebase(
                        IcRuleBinder.Endpoint(Required(rebase, "stored-at")), Hex(Required(rebase, "image-base")),
                        Hex(Required(rebase, "local-base")), Boolean(Required(rebase, "restore"))))], OptionalText(bank, "finalize")))],
                regionIssues, node.Mark)
            {
                MetadataMembership = ReadMetadataMembership(node),
                ReadViewId = OptionalText(node, "read-view"),
                AdditionalDeliveryKinds = IcContractProjector.ReadAdditionalDeliveryKinds(node),
                AdditionalDeliveryFill = Optional(node, "additional-delivery-fill") is { } fill ? IcRuleBinder.AddressedRange(fill).Range : null,
                SourceEnvelope = IcSourceContracts.Envelope(node),
                SourceChecks = IcSourceContracts.Checks(node),
                MutableSpaceOrder = Strings(node, "mutable-space-order"),
            };
        CheckAbLayout(node, layout);
        return layout;
    }

    private static IcCheck Check(YamlNode node)
    {
        YamlNode covers = Required(node, "covers");
        bool unknown = covers is YamlScalar;
        return new IcCheck(Text(node, "id"), IcRuleBinder.AddressedRange(Required(node, "stored-at")),
            unknown ? [] : [.. Items(covers).Select(IcRuleBinder.AddressedRange)], unknown,
            Text(node, "algorithm"), OptionalText(node, "reason"));
    }

    private static T Find<T>(IReadOnlyDictionary<string, T> index, string id, YamlNode node)
    {
        return index.TryGetValue(id, out T? value) ? value : throw Error(node, IcFileErrorCode.DanglingReference, id);
    }
}
