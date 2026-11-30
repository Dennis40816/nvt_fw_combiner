// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Protects null-payload admission with independent resolution and exact staged authority.</summary>
public sealed partial class IcRuleBankCombinerTests
{
    /// <summary>A null manifest payload without the closed-command resolution is not executable.</summary>
    [Fact]
    public void NullManifestPayloadRequiresResolution()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request, IcExternalInvocation declaration) = ManifestCase();
        request = request with { Processors = request.Processors.SetItem(declaration.Id, request.Processors[declaration.Id] with { ManifestInvocation = null }) };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.MissingFact);

        Assert.Equal("resolved manifest invocation", error.Subject);
    }

    /// <summary>Each mutated command or authority field is refused with its own typed reason.</summary>
    [Theory]
    [InlineData("identity", "manifest.processor")]
    [InlineData("invocation", "manifest.processor")]
    [InlineData("binding", "manifest.tool-binding")]
    [InlineData("tool", "manifest.tool-binding")]
    [InlineData("version", "manifest.tool-binding")]
    [InlineData("platform", "manifest.tool-binding")]
    [InlineData("mode", "manifest.command.mode")]
    [InlineData("crc", "manifest.command.crc")]
    [InlineData("order", "manifest.command.artifact-order")]
    [InlineData("offset", "manifest.command.b-offset")]
    [InlineData("artifact", "manifest.artifacts")]
    [InlineData("artifact-range", "manifest.artifacts")]
    [InlineData("write", "manifest.write-ranges")]
    [InlineData("read", "manifest.read-range")]
    [InlineData("stage", "manifest.stage")]
    [InlineData("space", "manifest.stage")]
    [InlineData("blocks", "manifest.firmware-blocks")]
    [InlineData("postbuild", "manifest.command-family")]
    [InlineData("payload", "manifest.protocol")]
    public void MutatedManifestContractFailsClosed(string mutation, string subject)
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request, IcExternalInvocation declaration) = ManifestCase();
        IcResolvedProcessor processor = request.Processors[declaration.Id];
        IcExternalInvocation changed = ChangeManifestDeclaration(selection, declaration, mutation);
        processor = mutation switch
        {
            "identity" => processor with { ProcessorId = "unknown-invocation" },
            "binding" => processor with { ToolBindingId = "wrong-binding" },
            "payload" => processor with { Protocol = IcRuleBankTestSupport.Processor().Protocol },
            _ => processor,
        };
        catalog = catalog with { Invocations = catalog.Invocations.SetItem(declaration.Id, changed) };
        request = request with { Processors = request.Processors.SetItem(declaration.Id, processor) };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.InvalidField);

        Assert.Equal(subject, error.Subject);
    }

    /// <summary>A postbuild command cannot borrow the manifest null-payload exception.</summary>
    [Fact]
    public void PostbuildNullPayloadFailsClosed()
    {
        (IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request, IcExternalInvocation declaration) = ManifestCase();
        IcExternalInvocation postbuild = ChangeManifestDeclaration(selection, declaration, "postbuild");
        catalog = catalog with { Invocations = catalog.Invocations.SetItem(declaration.Id, postbuild) };
        request = request with { Processors = request.Processors.SetItem(declaration.Id, request.Processors[declaration.Id] with { ManifestInvocation = null }) };

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection, request), IcFileErrorCode.MissingFact);

        Assert.Equal("resolved postbuild protocol", error.Subject);
    }

    /// <summary>Caller-owned argument arrays cannot mutate an admitted resolution snapshot.</summary>
    [Fact]
    public void ManifestResolutionOwnsArgumentSnapshot()
    {
        IcResolvedProcessor processor = ManifestCase().Request.Processors.Values.First();
        IcResolvedManifestInvocation original = Assert.IsType<IcResolvedManifestInvocation>(processor.ManifestInvocation);
        string[] arguments = [.. original.Arguments];
        IcResolvedManifestInvocation snapshot = new(original.ProcessorId, original.ToolBindingId, original.ToolId,
            original.Tool, original.InputMode, arguments);

        arguments[0] = "changed";

        Assert.Equal<string>(original.Arguments, snapshot.Arguments);
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Selection, IcRuleCompileRequest Request, IcExternalInvocation Declaration) ManifestCase()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, "NT51950", "nt51950-ab-merge@nt51950-ab-merge-512k");
        IcRuleCompileRequest request = IcRuleBankTestSupport.MergeRequest(selection, catalog);
        IcStep step = Assert.Single(selection.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        return (catalog, selection, request, Assert.IsType<IcExternalInvocation>(catalog.Invocations[step.Run!]));
    }

    private static IcExternalInvocation ChangeManifestDeclaration(IcRuleSelection selection, IcExternalInvocation declaration, string mutation)
    {
        IcToolCommand command = declaration.Commands[0];
        IcToolParameters parameters = command.Parameters;
        IcAddressedRange write = IcRuleRanges.Resolve(selection.Layout, declaration.MayWrite[0]);
        IcAddressedRange read = IcRuleRanges.Resolve(selection.Layout, declaration.MayRead[0]);
        IcAddressedRange stage = IcRuleRanges.Resolve(selection.Layout, declaration.Stage);
        SourceMark mark = declaration.Stage.Mark;
        return mutation switch
        {
            "invocation" => declaration with { InvocationId = "unknown-invocation" },
            "tool" => declaration with { ToolId = "unknown-tool" },
            "version" => declaration with { Tool = declaration.Tool with { Version = "0.0" } },
            "platform" => declaration with { Tool = declaration.Tool with { Platform = "unknown-platform" } },
            "mode" => declaration with { Commands = [command with { Parameters = parameters with { Mode = "changed" } }] },
            "crc" => declaration with { Commands = [command with { Parameters = parameters with { Crc = "changed" } }] },
            "order" => declaration with { Commands = [command with { Parameters = parameters with { ArtifactOrder = ["b-bank", "a-bank"] } }] },
            "offset" => declaration with { Commands = [command with { Parameters = parameters with { BOffset = parameters.BOffset + 1 } }] },
            "artifact" => declaration with { Artifacts = [declaration.Artifacts[0]] },
            "artifact-range" => declaration with { Artifacts = [declaration.Artifacts[0], declaration.Artifacts[1] with { From = new IcEndpoint.Absolute("output-image", new ByteRange(0, 0x40000), mark) }] },
            "write" => declaration with { MayWrite = [new IcEndpoint.Absolute(write.Space, new ByteRange(write.Range.Start, write.Range.Length + 1), mark), .. declaration.MayWrite.Skip(1)] },
            "read" => declaration with { MayRead = [new IcEndpoint.Absolute(read.Space, new ByteRange(1, read.Range.Length - 1), mark)] },
            "stage" => declaration with { Stage = new IcEndpoint.Absolute(stage.Space, new ByteRange(1, stage.Range.Length - 1), mark) },
            "space" => declaration with { Stage = new IcEndpoint.Absolute("output-image", stage.Range, mark) },
            "blocks" => declaration with { Commands = [command with { Blocks = [selection.Plan.Steps[0]] }] },
            "postbuild" => declaration with { Commands = [command with { Parameters = parameters with { Family = "normal-mode" } }] },
            _ => declaration,
        };
    }
}
