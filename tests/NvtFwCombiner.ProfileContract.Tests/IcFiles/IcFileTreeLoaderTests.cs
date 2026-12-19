// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks source-tree loading and strict rejection against one in-memory snapshot.</summary>
public sealed class IcFileTreeLoaderTests
{
    private static readonly Lazy<ImmutableArray<IcFileSource>> SharedSources = new(ReadSources);

    /// <summary>Verifies the complete source tree loads declared ICs, rules, regions, naming and tool metadata.</summary>
    [Fact]
    public void CompleteSourceTreeLoadsTypedIcRuleAndInvocationFacts()
    {
        IcFileSource[] sources = Snapshot();

        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(sources));

        Assert.Equal(69, sources.Length);
        Assert.Equal(10, catalog.Ics.Count);
        Assert.Equal("ic/nt51950.yaml", catalog.Ics["ic/nt51950.yaml"].SourcePath);
        Assert.Contains("NT51950", catalog.Ics["ic/nt51950.yaml"].IcIds);
        Assert.Equal("{ic}-customized-merge.bin", catalog.Rules["customized-merge"].Naming["logical-output"].Template);
        Assert.Contains(catalog.Ics["ic/nt51950.yaml"].Layouts.Values.SelectMany(static layout => layout.Regions.Values),
            static region => region.Access == "explicit");
        Assert.Contains(catalog.Invocations.Values.OfType<IcExternalInvocation>(),
            static invocation => invocation.Tool.Architecture == "x64" && invocation.Tool.Platform == "win-x64");
    }

    /// <summary>Verifies a shared rule retains its explicitly declared IC references.</summary>
    [Fact]
    public void SharedRuleRetainsExplicitMultiIcReferences()
    {
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(Snapshot()));

        Assert.Contains("NT51917", catalog.Rules["customized-merge"].IcRefs);
        Assert.Contains("NT51950", catalog.Rules["customized-merge"].IcRefs);
        Assert.Contains("NT51951", catalog.Rules["customized-merge"].IcRefs);
        Assert.True(catalog.Rules["customized-merge"].IcRefs.Length > 3);
    }

    /// <summary>Verifies schema admission rejects an unknown nested field and identifies its source.</summary>
    [Fact]
    public void UnknownNestedFieldFailsSchemaAdmission()
    {
        IcFileSource[] sources = ReplaceOnce("rules/customized-merge.yaml", "fill: \"0xFF\"",
            "fill: \"0xFF\"\n      unknown-nested-field: true");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.UnknownField);

        Assert.True(error.Mark.Line > 0);
        Assert.Equal("rules/customized-merge.yaml", error.SourcePath);
        Assert.Contains("unknown-nested-field", error.Subject ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>Verifies source admission rejects duplicate YAML keys.</summary>
    [Fact]
    public void DuplicateYamlKeyFailsAdmission()
    {
        IcFileSource[] sources = ReplaceOnce("rules/customized-merge.yaml", "schema-version: 1",
            "schema-version: 1\nschema-version: 1");

        _ = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.DuplicateKey);
    }

    /// <summary>Verifies source admission rejects duplicate rule identifiers.</summary>
    [Fact]
    public void DuplicateRuleIdFailsAdmission()
    {
        IcFileSource[] sources = ReplaceOnce("rules/customized-merge.yaml", "rule: \"customized-merge\"",
            "rule: \"standard-merge\"");

        _ = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.DuplicateId);
    }

    /// <summary>Verifies source admission rejects a missing included file and names its path.</summary>
    [Fact]
    public void MissingIncludedFileFailsAdmission()
    {
        IcFileSource[] sources = ReplaceOnce("ic/nt51917.yaml", "file: \"parts/nt51917.facts.yaml\"",
            "file: \"parts/missing.facts.yaml\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources),
            IcFileErrorCode.DanglingReference);

        Assert.Equal("parts/missing.facts.yaml", error.Subject);
    }

    /// <summary>Verifies source admission rejects an unknown included fact set.</summary>
    [Fact]
    public void MissingIncludedFactSetFailsAdmission()
    {
        IcFileSource[] sources = ReplaceOnce("ic/nt51917.yaml",
            "fact-set: \"shared-regions-and-fields-mp-master\"", "fact-set: \"missing-fact-set\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources),
            IcFileErrorCode.DanglingReference);

        Assert.Equal("missing-fact-set", error.Subject);
    }

    /// <summary>Verifies source admission rejects an unknown rule reference.</summary>
    [Fact]
    public void MissingReferencedRuleFailsAdmission()
    {
        IcFileSource[] sources = ReplaceOnce("ic/nt51950.yaml", "rule: \"ab-merge.nt51950\"",
            "rule: \"missing-rule\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources),
            IcFileErrorCode.DanglingReference);

        Assert.Equal("missing-rule", error.Subject);
    }

    /// <summary>Verifies source admission rejects an unknown plan binding.</summary>
    [Fact]
    public void MissingPlanBindingFailsAdmission()
    {
        IcFileSource[] sources = ReplaceOnce("ic/nt51950.yaml",
            "plan: \"ab-merge-for-nt51950-ab-merge-1024k-ab-merge-banks\"", "plan: \"missing-plan\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources),
            IcFileErrorCode.DanglingReference);

        Assert.Equal("missing-plan", error.Subject);
    }

    /// <summary>Verifies source admission rejects an unknown output naming binding.</summary>
    [Fact]
    public void MissingNamingBindingFailsAdmission()
    {
        IcFileSource[] sources = ReplaceOnce("ic/nt51950.yaml", "naming-ref: \"nt51950-ab-merge\"",
            "naming-ref: \"missing-naming\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources),
            IcFileErrorCode.DanglingReference);

        Assert.Equal("missing-naming", error.Subject);
    }

    /// <summary>Verifies source admission rejects an unknown tool parameter reference.</summary>
    [Fact]
    public void MissingToolParameterFailsAdmission()
    {
        IcFileSource[] sources = ReplaceOnce("tools/legacy-combiner.yaml", "family: \"family-merge-mode\"",
            "family: \"missing-family-parameter\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources),
            IcFileErrorCode.DanglingReference);

        Assert.Equal("missing-family-parameter", error.Subject);
    }

    /// <summary>Verifies source admission rejects an unknown endpoint region.</summary>
    [Fact]
    public void MissingEndpointRegionFailsAdmission()
    {
        IcFileSource[] sources = ReplaceOnce("rules/ab-merge.nt51950.yaml",
            "region: \"slice-steps-overlay-tpa-into-output-from-tp-a-input\"", "region: \"missing-region\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources),
            IcFileErrorCode.DanglingReference);

        Assert.Equal("missing-region", error.Subject);
    }

    /// <summary>Verifies source admission rejects an unknown extent reference.</summary>
    [Fact]
    public void MissingExtentReferenceFailsAdmission()
    {
        IcFileSource[] sources = ReplaceOnce("rules/ab-merge.nt51950.yaml",
            "extent: \"ab-combiner-work-length\"", "extent: \"missing-extent\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources),
            IcFileErrorCode.DanglingReference);

        Assert.Equal("missing-extent", error.Subject);
    }

    /// <summary>Verifies source admission rejects a malformed hexadecimal size and identifies its source.</summary>
    [Fact]
    public void InvalidHexLengthFailsAdmission()
    {
        IcFileSource[] sources = ReplaceOnce("ic/nt51917.yaml", "size: \"0x35000\"",
            "size: \"0xG5000\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("ic/nt51917.yaml", error.SourcePath);
        Assert.Contains("size", error.Subject ?? string.Empty, StringComparison.Ordinal);
    }

    /// <summary>Verifies source admission rejects an empty region range.</summary>
    [Fact]
    public void EmptyRegionRangeFailsAdmission()
    {
        IcFileSource[] sources = ReplaceOnce("parts/nt51950.facts.yaml", "end: \"0x100000\"",
            "end: \"0x0\"");

        _ = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.EmptyRange);
    }

    internal static IcFileSource[] Snapshot()
    {
        return [.. SharedSources.Value];
    }

    private static ImmutableArray<IcFileSource> ReadSources()
    {
        string root = RepositoryPaths.ExpandedIcTree;
        string[] folders = ["ic", "parts", "definitions", "rules", "tools"];
        string[] paths = [.. Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(path => (Path.GetDirectoryName(Path.GetRelativePath(root, path)) == "schema" &&
                Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase) &&
                !Path.GetFileName(path).Equals("override.schema.json", StringComparison.Ordinal) &&
                !Path.GetFileName(path).Equals("routes.schema.json", StringComparison.Ordinal)) ||
                (folders.Contains(Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar)[0],
                    StringComparer.Ordinal) &&
                (Path.GetExtension(path).Equals(".yaml", StringComparison.OrdinalIgnoreCase) ||
                 Path.GetExtension(path).Equals(".yml", StringComparison.OrdinalIgnoreCase))))
            .Order(StringComparer.Ordinal)];
        List<IcFileSource> sources = [];
        foreach (string path in paths)
        {
            using StreamReader reader = File.OpenText(path);
            sources.Add(new IcFileSource(Path.GetRelativePath(root, path).Replace('\\', '/'), reader.ReadToEnd()));
        }

        return [.. sources];
    }

    internal static IcFileSource[] ReplaceOnce(string path, string before, string after)
    {
        IcFileSource[] sources = Snapshot();
        IcFileSource source = Assert.Single(sources, item => item.Path == path);
        int index = source.Text.IndexOf(before, StringComparison.Ordinal);
        Assert.True(index >= 0, $"Expected source text was absent in {path}.");
        string changed = source.Text[..index] + after + source.Text[(index + before.Length)..];
        sources[Array.IndexOf(sources, source)] = source with { Text = changed };
        return sources;
    }
}
