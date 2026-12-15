// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks declared placement against typed host authority before narrowing.</summary>
public sealed class IcRulePlacedWriteTests
{
    private const string Binding = "nt51929-ctrlram-replace-fw1x-cascade@nt51929-ctrlram-fw1x-cascade-full-flash";

    /// <summary>Valid placed writes keep bounded authority, the mapped prefix and both final-output obligations.</summary>
    [Theory]
    [InlineData("NT51919", "nt51919-ctrlram-replace-fw1x-cascade@nt51929-ctrlram-fw1x-cascade-full-flash", false)]
    [InlineData("NT51929", Binding, false)]
    [InlineData("NT51932", "nt51932-ctrlram-replace-fw200-cascade@nt51932-ctrlram-fw200-cascade-full-flash", false)]
    [InlineData("NT51950", "nt51950-ctrlram-replace-fw1x-cascade@nt51950-ctrlram-fw1x-cascade-full-flash", true)]
    [InlineData("NT51951", "nt51951-ctrlram-replace-fw1x-cascade@nt51951-ctrlram-fw1x-cascade-full-flash", true)]
    public void CanonicalPlacedWriteRetainsNarrowAuthorityAndFinalValidation(string ic, string binding, bool partial)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, ic, binding, 2);
        V2RuntimeReferenceReplacePostbuildPolicy policy = Policy(partial);
        IcRuleCompileRequest request = Request(selection, policy);

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(catalog, selection, request));

        CompositionOperation processor = Assert.Single(compiled.Plan.OrderedOperations,
            static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        // profiles/built-in/*-ctrlram-replace-candidate/profiles/*-cascade.json
        // declares stagedArtifactBindings: [] for these five product profiles.
        // V2 runtime Replace projects DiffDLM from output-image, preserving the
        // reference-owned Diff NF tails without a separate complete-file artifact.
        Assert.Empty(processor.ExternalProcessorInvocation!.StagedArtifactBindings);
        _ = Assert.Single(compiled.Plan.Initializations);
        Assert.DoesNotContain(compiled.Plan.AddressSpaces,
            static space => space.AddressSpaceId == "postbuild-diffdlm");
        ByteRange mapped = request.Mappings[0].TargetRange;
        Assert.Contains(processor.DeclaredWriteRanges, range => range.Contains(policy.ResolvedProcessorAuthority));
        Assert.Contains(processor.DeclaredWriteRanges, range => range.Contains(mapped));
        Assert.DoesNotContain(processor.DeclaredWriteRanges, range => range.Contains(new ByteRange(mapped.EndExclusive, 1)));
        Assert.Collection(compiled.Validations,
            validation =>
            {
                CompiledFirmwareConfigBackupPlacementAuthorityValidation authority =
                    Assert.IsType<CompiledFirmwareConfigBackupPlacementAuthorityValidation>(validation);
                Assert.Equal(policy.ResolvedProcessorAuthority, authority.AuthorityRange);
                Assert.Equal("reference", authority.ReferenceAddressSpaceId);
                Assert.Equal(policy.FirmwareConfigBackupLength, authority.BackupLength);
                Assert.Equal(CompiledValidationSeverity.Error, authority.Severity);
            },
            validation =>
            {
                CompiledFirmwareConfigBackupExpectedAddressValidation expected =
                    Assert.IsType<CompiledFirmwareConfigBackupExpectedAddressValidation>(validation);
                Assert.Equal(policy.ExpectedFirmwareConfigBackupStart, expected.ExpectedStart);
                Assert.Equal(CompiledValidationSeverity.Warning, expected.Severity);
            });
    }

    /// <summary>The last valid Backup ends exactly at the authority's exclusive end.</summary>
    [Fact]
    public void LastCountBackupMayEndExactlyAtAuthorityBoundary()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, "NT51929", Binding, 8);
        V2RuntimeReferenceReplacePostbuildPolicy policy = new("synthetic-placement", null, null, null,
            new ByteRange(0x2F000, 0x8000), new ByteRange(0x35D00, 0x1300), 0x36000, 0x1000,
            "INVALID_PLACEMENT", "INACTIVE_MUTATION", "UNEXPECTED_PLACEMENT");

        IcCompiledRulePlan compiled = IcFileAssertions.Success(IcRuleCompiler.Compile(
            catalog, selection, Request(selection, policy)));

        CompiledFirmwareConfigBackupPlacementAuthorityValidation validation =
            Assert.IsType<CompiledFirmwareConfigBackupPlacementAuthorityValidation>(compiled.Validations[0]);
        Assert.Equal(0x37000, validation.AuthorityRange.EndExclusive);
        Assert.Equal(0x37000, policy.ExpectedFirmwareConfigBackupStart + validation.BackupLength);
    }

    /// <summary>Missing placement resolution cannot reach the authority-changing owner.</summary>
    [Fact]
    public void DeclaredPlacementWithoutHostResolutionFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, "NT51929", Binding, 2);

        IcFileError error = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, null)), IcFileErrorCode.MissingFact);

        Assert.Equal("placed-write", error.Subject);
    }

    /// <summary>A one-byte shift or extension of declared placement fails before authority narrowing.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public void OneBytePlacementDisagreementFailsClosed(long startDelta, long lengthDelta)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, "NT51929", Binding, 2);
        string run = selection.Plan.Steps[0].Run!;
        IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[run]);
        IcPlacement placement = declaration.Placement!;
        IcAddressedRange within = IcRuleRanges.Resolve(selection.Layout, placement.Within);
        catalog = catalog with
        {
            Invocations = catalog.Invocations.SetItem(run, declaration with
            {
                Placement = placement with
                {
                    Within = new IcEndpoint.Absolute("output-image",
                        new ByteRange(within.Range.Start + startDelta, within.Range.Length + lengthDelta), selection.Plan.Mark),
                },
            }),
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, Policy(false))), IcFileErrorCode.InvalidField);
    }

    /// <summary>A stale host expected address is rejected even when its envelope still fits the authority.</summary>
    [Fact]
    public void HostExpectedAddressOneBytePastDeclarationFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, "NT51929", Binding, 2);
        V2RuntimeReferenceReplacePostbuildPolicy policy = new("stale-placement", null, null, null,
            new ByteRange(0x2F000, 0x8000), new ByteRange(0x2F000, 0x8000), 0x2F001, 0x1000,
            "INVALID_PLACEMENT", "INACTIVE_MUTATION", "UNEXPECTED_PLACEMENT");

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, policy)), IcFileErrorCode.InvalidField);
    }

    /// <summary>An undeclared or unsupported marker cannot reuse the canonical Backup validator.</summary>
    [Fact]
    public void UnsupportedMarkerContractFailsClosed()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcRuleSelection selection = IcRuleBankTestSupport.Select(catalog, "NT51929", Binding, 2);
        IcLocatedField field = selection.Layout.Fields.First(static field => field.Id == "nt51929-fwconfig-envelope");
        IcLocator.Marker marker = Assert.IsType<IcLocator.Marker>(field.Resolved.At);
        selection = selection with
        {
            Layout = selection.Layout with
            {
                Fields = selection.Layout.Fields.Replace(field, field with
                {
                    Resolved = field.Resolved with { At = marker with { Bytes = [0x01, 0x02, 0x03, 0x04] } },
                }),
            },
        };

        _ = IcFileAssertions.Failure(IcRuleCompiler.Compile(catalog, selection,
            Request(selection, Policy(false))), IcFileErrorCode.InvalidField);
    }

    private static V2RuntimeReferenceReplacePostbuildPolicy Policy(bool partial)
    {
        ByteRange authority = partial ? new ByteRange(0x36000, 0x780) : new ByteRange(0x2F000, 0x8000);
        return new V2RuntimeReferenceReplacePostbuildPolicy("synthetic-placement", null, null, null,
            authority, authority, authority.Start, partial ? 0x780 : 0x1000,
            "INVALID_PLACEMENT", "INACTIVE_MUTATION", "UNEXPECTED_PLACEMENT");
    }

    private static IcRuleCompileRequest Request(IcRuleSelection selection, V2RuntimeReferenceReplacePostbuildPolicy? policy)
    {
        IcRegion target = selection.Layout.Regions["normal-ctrlram"];
        ExplicitMapping mapping = new("map-normal", 0, ExplicitMappingOperationKind.ReplaceRange,
            "source", new ByteRange(0, 2), "output-image", new ByteRange(target.Range.Start, 2),
            OverlapPolicy.Reject, 1, "Synthetic mapping");
        string run = selection.Plan.Steps[0].Run!;
        IcResolvedProcessor processor = IcRuleBankTestSupport.Processor(policy);
        return new IcRuleCompileRequest(
            [new IcResolvedInput("reference", "reference-base", selection.Layout.Size.Length!.Value),
             new IcResolvedInput("source", "ctrlram-source", 2)], [mapping],
            ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(run, processor));
    }
}
