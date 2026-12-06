// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Diagnostics;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Preserves complete catalog values and first refusals while reusing call-local schemas.</summary>
public sealed partial class IcFileSchemaReuseTests
{
    /// <summary>Independent embedded re-reads preserve every typed fact, including internal properties.</summary>
    [Fact]
    public void CompleteEmbeddedCatalogEqualsIndependentPerFileSchemaReads()
    {
        IcRuleCatalog expected = Success(ReadLegacy(ReadEmbedded()));
        IcRuleCatalog actual = Success(IcFileTreeLoader.Load(ReadEmbedded()));

        AssertCompleteValue(expected, actual);
        Assert.NotEmpty(expected.PublishedRoutes);
        _ = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AssertCompleteValue(expected, actual with { PublishedRoutes = [] }));
    }

    /// <summary>Every used schema text is built once, and a second load builds its own schemas.</summary>
    [Fact]
    public void EachDistinctSchemaTextIsBuiltOnceInEachLoaderCall()
    {
        IcFileSource[] sources = ReadEmbedded();
        string[] expected = UsedSchemaTexts(sources);
        List<string> first = [];
        List<string> second = [];

        _ = Success(IcFileTreeLoader.Load(sources, first.Add));
        _ = Success(IcFileTreeLoader.Load(sources, second.Add));

        Assert.Equal(expected, first.Order(StringComparer.Ordinal));
        Assert.Equal(expected, second.Order(StringComparer.Ordinal));
    }

    /// <summary>Different schema paths with identical text share one parsed schema.</summary>
    [Fact]
    public void IdenticalSchemaTextAcrossKindsSharesOneBuild()
    {
        const string permissive = "{\"type\":\"object\",\"additionalProperties\":true}";
        IcFileSource[] sources = [.. ReadEmbedded().Select(source =>
            source.Path is "schema/definition.schema.json" or "schema/tool.schema.json"
                ? source with { Text = permissive } : source)];
        List<string> built = [];

        IcRuleCatalog actual = Success(IcFileTreeLoader.Load(sources, built.Add));

        AssertCompleteValue(Success(ReadLegacy(sources)), actual);
        Assert.Equal(UsedSchemaTexts(sources), built.Order(StringComparer.Ordinal));
        _ = Assert.Single(built, static text => text == permissive);
    }

    /// <summary>Unknown fields, broken schemas and YAML failures retain the old first error and mark.</summary>
    [Theory]
    [InlineData("unknown", (int)IcFileErrorCode.UnknownField)]
    [InlineData("schema", (int)IcFileErrorCode.InvalidDocument)]
    [InlineData("unknown-before-schema", (int)IcFileErrorCode.UnknownField)]
    [InlineData("yaml-before-schema", (int)IcFileErrorCode.DuplicateKey)]
    public void FirstRefusalAndSourceMarkEqualPerFileReads(string fault, int code)
    {
        ArgumentNullException.ThrowIfNull(fault);
        IcFileSource[] sources = Mutate(ReadEmbedded(), fault);
        IcFileError expected = Assert.IsType<IcFileResult<IcRuleCatalog>.Failure>(ReadLegacy(sources)).Error;

        IcFileError actual = Assert.IsType<IcFileResult<IcRuleCatalog>.Failure>(IcFileTreeLoader.Load(sources)).Error;

        Assert.Equal((IcFileErrorCode)code, actual.Code);
        Assert.Equal(expected, actual);
        Assert.Equal(expected.Mark, actual.Mark);
    }

    /// <summary>Unused malformed schema text is never eagerly parsed.</summary>
    [Fact]
    public void UnusedBrokenSchemaDoesNotChangeCatalog()
    {
        IcFileSource[] sources = [.. ReadEmbedded(), new IcFileSource("schema/unused.schema.json", "{")];

        AssertCompleteValue(Success(ReadLegacy(sources)), Success(IcFileTreeLoader.Load(sources)));
    }

    /// <summary>Logs one warmed oracle/cache sample without an absolute timing assertion.</summary>
    [Fact]
    public void LogLoaderOnlyBeforeAndAfterSample()
    {
        IcFileSource[] beforeSources = ReadEmbedded();
        IcFileSource[] afterSources = ReadEmbedded();
        _ = Success(ReadLegacy(beforeSources));
        _ = Success(IcFileTreeLoader.Load(afterSources));
        Stopwatch timer = Stopwatch.StartNew();
        IcRuleCatalog before = Success(ReadLegacy(beforeSources));
        timer.Stop();
        double beforeMilliseconds = timer.Elapsed.TotalMilliseconds;
        timer.Restart();
        IcRuleCatalog after = Success(IcFileTreeLoader.Load(afterSources));
        timer.Stop();

        TestContext.Current.TestOutputHelper?.WriteLine(FormattableString.Invariant(
            $"Per-file schema oracle / cached loader, warmed single sample: before={beforeMilliseconds:F3} ms after={timer.Elapsed.TotalMilliseconds:F3} ms. The oracle uses BindSnapshotChanges; concurrent machine load is uncontrolled."));
        AssertCompleteValue(before, after);
    }

    private static IcRuleCatalog Success(IcFileResult<IcRuleCatalog> result)
    {
        return Assert.IsType<IcFileResult<IcRuleCatalog>.Success>(result).Value;
    }

    private static string[] UsedSchemaTexts(IcFileSource[] sources)
    {
        Dictionary<string, string> text = sources.ToDictionary(static source => source.Path, static source => source.Text, StringComparer.Ordinal);
        return [.. sources.Where(static source => !source.Path.StartsWith("schema/", StringComparison.Ordinal))
            .Select(source => text[$"schema/{SchemaKind(source.Path)}.schema.json"])
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    private static IcFileSource[] Mutate(IcFileSource[] sources, string fault)
    {
        return [.. sources.Select(source => source.Path switch
        {
            "rules/general-merge.yaml" when fault is "unknown" or "unknown-before-schema" =>
                source with { Text = "unknown-field: true\n" + source.Text },
            "catalog/routes-nt51917-part1.yaml" when fault == "yaml-before-schema" =>
                source with { Text = "duplicate: true\nduplicate: true\n" + source.Text },
            "schema/routes.schema.json" when fault == "yaml-before-schema" => source with { Text = "{" },
            "schema/tool.schema.json" when fault is "schema" or "unknown-before-schema" => source with { Text = "{" },
            _ => source,
        })];
    }
}
