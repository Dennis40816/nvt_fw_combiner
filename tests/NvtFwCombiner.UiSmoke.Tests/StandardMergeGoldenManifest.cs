using System.Text.Json;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Loads the owner-approved Standard Merge golden manifest for UI smoke tests.</summary>
internal sealed class StandardMergeGoldenManifest : IDisposable
{
    private readonly JsonDocument _document;

    private StandardMergeGoldenManifest(string root, JsonDocument document)
    {
        Root = root;
        _document = document;
    }

    public string Root { get; }

    public static StandardMergeGoldenManifest Load()
    {
        return new StandardMergeGoldenManifest(
            CanonicalGoldenTestData.Root,
            CanonicalGoldenTestData.LoadDirectWorkflowManifest("standard-merge",
                caseIds: CanonicalGoldenTestData.StandardMergeFingerprintCaseIds));
    }

    public string[] CaseIds()
    {
        return [.. _document.RootElement.GetProperty("cases").EnumerateArray()
            .Select(static goldenCase => goldenCase.GetProperty("caseId").GetString()!)];
    }

    public JsonElement CaseByIc(string ic, string? caseId = null)
    {
        return CanonicalGoldenTestData.SelectCase(_document.RootElement.GetProperty("cases"), ic, caseId);
    }

    public string PathFromRelative(string relativePath)
    {
        return RepositoryPaths.PathFromRelative(Root, relativePath);
    }

    public string ManifestPath(JsonElement manifestFile)
    {
        return RepositoryPaths.ManifestPath(Root, manifestFile);
    }

    public string ExpectedOutputPath(JsonElement goldenCase)
    {
        return ManifestPath(goldenCase.GetProperty("expectedOutput"));
    }

    public byte[] ReadExpectedOutput(JsonElement goldenCase)
    {
        return File.ReadAllBytes(ExpectedOutputPath(goldenCase));
    }

    public void CopyInputFilesToMergeSlots(
        MainWindowViewModel viewModel,
        TempWorkspace workspace,
        JsonElement goldenCase)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(workspace);

        foreach (JsonProperty input in goldenCase.GetProperty("inputs").EnumerateObject())
        {
            string sourcePath = ManifestPath(input.Value);
            string copiedPath = workspace.PathFor($"{input.Name}.bin");
            File.Copy(sourcePath, copiedPath);
            viewModel.SetSlotFile(SlotIdForAddressSpace(input.Name), copiedPath);
        }
    }

    public void Dispose()
    {
        _document.Dispose();
    }

    public static string SlotIdForAddressSpace(string addressSpaceId)
    {
        return addressSpaceId switch
        {
            "dp-input" => "merge-dp",
            "tp-input" => "merge-tp",
            "ldc-input" => "merge-ldc",
            _ => throw new InvalidOperationException($"Unknown address space '{addressSpaceId}'."),
        };
    }
}
