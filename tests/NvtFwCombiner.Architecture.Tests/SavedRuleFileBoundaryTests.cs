using System.Text.RegularExpressions;

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Protects the single staged file service, storage writer and lack of production registration.</summary>
public sealed class SavedRuleFileBoundaryTests
{
    // Remove the staging registration guard only at the approved v1 switch,
    // replaced by real GUI/CLI single-service route tests. Keep the owner and IO guards.
    private static readonly Regex ServiceImplementation = new(@"\bclass\s+(\w+)[^{]*:\s*ISavedRuleFileService\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex StorageImplementation = new(@"\bclass\s+(\w+)[^{]*:\s*ISavedRuleFileStorage\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex FileSymbols = new(@"\b(?:ISavedRuleFileService|ISavedRuleFileStorage|ISavedRuleFileCodec|SavedRuleFileCodec|ISavedRuleStepCodec|SavedRuleStepCodec|SavedRuleFileSession)\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex DirectIo = new(@"\b(?:File\.(?:Write\w*|Move|Replace|Copy)|FileStream|StreamWriter|AtomicFileWriteScope)\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    /// <summary>A second service or storage implementation is a forbidden duplicate owner.</summary>
    [Fact]
    public void ExactlyOneV1FileServiceAndAdapterOwnThePorts()
    {
        string source = string.Join('\n', Sources("src").Select(ReadSource));

        Assert.Equal("SavedRuleDocumentLifecycleUseCase", Assert.Single(ServiceImplementation.Matches(source)).Groups[1].Value);
        Assert.Equal("SavedRuleDocumentStorage", Assert.Single(StorageImplementation.Matches(source)).Groups[1].Value);
    }

    /// <summary>The owner census detects an accidentally introduced parallel service.</summary>
    [Fact]
    public void CensusRejectsADuplicateService()
    {
        const string source = "class First : ISavedRuleFileService {} class Second : ISavedRuleFileService {}";

        Assert.Equal(2, ServiceImplementation.Count(source));
    }

    /// <summary>The owner census also detects a duplicate adapter.</summary>
    [Fact]
    public void CensusRejectsADuplicateStorageAdapter()
    {
        const string source = "class First : ISavedRuleFileStorage {} class Second : ISavedRuleFileStorage {}";

        Assert.Equal(2, StorageImplementation.Count(source));
    }

    /// <summary>No Bootstrap, CLI, UI or desktop root registers or uses the staged v1 route.</summary>
    [Fact]
    public void ProductionCompositionRootsDoNotSelectV1FileService()
    {
        string[] roots = ["src/NvtFwCombiner.Bootstrap", "src/NvtFwCombiner.Cli", "src/NvtFwCombiner.Presentation.Avalonia", "src/NvtFwCombiner.Desktop"];
        string[] sources = [.. roots.SelectMany(Sources)];

        Assert.NotEmpty(sources);
        Assert.DoesNotContain(sources, path => FileSymbols.IsMatch(ReadSource(path)));
    }

    /// <summary>The registration guard detects qualified and unqualified route references.</summary>
    [Theory]
    [InlineData("services.AddSingleton<ISavedRuleFileService, SavedRuleDocumentLifecycleUseCase>();")]
    [InlineData("new SavedRuleFileCodec();")]
    public void GuardDetectsPrematureRegistration(string source)
    {
        Assert.Matches(FileSymbols, source);
    }

    /// <summary>Application file semantics cannot directly open or write filesystem objects.</summary>
    [Fact]
    public void ApplicationFileServiceCannotWriteFiles()
    {
        string source = ReadText("src/NvtFwCombiner.Application/Authoring/SavedRuleDocumentLifecycleUseCase.File.cs") +
            ReadText("src/NvtFwCombiner.Application/Authoring/SavedRuleDocumentLifecycleUseCase.Steps.cs");

        Assert.DoesNotMatch(DirectIo, source);
    }

    /// <summary>The IO guard catches a bypass of the storage adapter.</summary>
    [Theory]
    [InlineData("File.WriteAllText(path, text);")]
    [InlineData("new FileStream(path, FileMode.Create);")]
    [InlineData("AtomicFileWriteScope.Open(path);")]
    public void GuardDetectsDirectIo(string source)
    {
        Assert.Matches(DirectIo, source);
    }

    /// <summary>The codec cannot bypass the sole storage writer.</summary>
    [Theory]
    [InlineData("SavedRuleFileCodec.cs")]
    [InlineData("SavedRuleStepCodec.cs")]
    [InlineData("SavedRuleStepCodec.Edit.cs")]
    [InlineData("SavedRuleStepCodec.Scripts.cs")]
    [InlineData("SavedRuleStepCodec.Validation.cs")]
    public void CodecCannotWriteFiles(string file)
    {
        string source = ReadText("src/NvtFwCombiner.Infrastructure/Files/" + file);

        Assert.DoesNotMatch(DirectIo, source);
    }

    private static string[] Sources(string relativeRoot)
    {
        string root = Path.Combine(Root.FullName, relativeRoot.Replace('/', Path.DirectorySeparatorChar));
        return Directory.Exists(root)
            ? [.. Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                .Where(static path => !HasPathSegment(path, "bin") && !HasPathSegment(path, "obj"))] : [];
    }

    private static string ReadSource(string path)
    {
        return ReadText(Path.GetRelativePath(Root.FullName, path));
    }
}
