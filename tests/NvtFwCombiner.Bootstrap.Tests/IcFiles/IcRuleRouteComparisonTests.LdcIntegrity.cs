// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Audits display write authority and optional contracts independently of firmware samples.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs comparison cases through the existing shared helper owner.</summary>
    public sealed partial class Group06
    {
        /// <summary>Standard display coverage belongs to bounded copies after one overlay, with no new scalar or processor writes.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout, true)]
        [InlineData(LdcStandard1024Layout, true)]
        [InlineData(LdcAbLayout, true)]
        [InlineData(LdcAbLayout, false)]
        public void LdcRangesHaveOnlyDeclaredPasteWriters(string layout, bool includeDp)
        {
            if (Comparison.AssertUnpublishedAbLdcRefusal(layout, true, includeDp))
            {
                return;
            }

            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, true, includeDp);
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);
            CompositionOperation overlay = compiled.Plan.OrderedOperations[0];
            Assert.Equal(CompositionOperationKind.ExclusiveMerge, overlay.Kind);
            Assert.Equal([new ByteRange(0, compiled.Plan.OutputInitialization.Capacity)], overlay.DeclaredWriteRanges);
            Assert.Equal([new ByteRange(0x41000, 0x1000), new ByteRange(0x43000, 0x1B000)],
                compiled.Plan.OrderedOperations.Skip(1).Select(static operation => operation.TargetRange));
            Assert.All(compiled.Plan.OrderedOperations.Skip(1), static operation =>
            {
                Assert.Equal(CompositionOperationKind.CopyRange, operation.Kind);
                Assert.Equal("ldc-input", operation.SourceSpaceId);
                Assert.Equal(operation.SourceRange, operation.TargetRange);
                Assert.Equal(OverlapPolicy.ReplaceExisting, operation.OverlapPolicy);
            });
            Assert.DoesNotContain(compiled.Plan.OrderedOperations, static operation =>
                operation.Kind == CompositionOperationKind.RunExternalProcessor);
        }

        /// <summary>The AB processor may read both display ranges but can write only the three existing checksum words.</summary>
        [Fact]
        public void LdcAbIntegrityReadsDisplayWithoutWritePermission()
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(LdcAbLayout, false);
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);
            CompositionOperation operation = Assert.Single(compiled.Plan.OrderedOperations,
                static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
            ExternalProcessorInvocation invocation = Assert.IsType<ExternalProcessorInvocation>(operation.ExternalProcessorInvocation);

            Assert.Equal("ab-combiner-work", operation.TargetSpaceId);
            Assert.Equal(new ByteRange(0, 0x100000), Assert.Single(invocation.AllowedReadRanges));
            ByteRange[] expectedWrites = [new ByteRange(0x8A100, 4), new ByteRange(0x8A110, 4), new ByteRange(0x8A130, 4)];
            Assert.Equal(expectedWrites, operation.DeclaredWriteRanges);
            CompositionOperation[] imports = [.. compiled.Plan.OrderedOperations.Where(static operation =>
                operation.SourceSpaceId == "ab-combiner-work" && operation.TargetSpaceId == "output-image")];
            Assert.Equal(expectedWrites, imports.Select(static operation => operation.TargetRange));
            Assert.All(imports, static operation => Assert.Equal(operation.SourceRange, operation.TargetRange));
        }

        /// <summary>A widened processor permission fails the audit even when its transport envelope stays unchanged.</summary>
        [Fact]
        public void LdcWriteAuditDetectsPermissionInsideDisplay()
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(LdcAbLayout, false);
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);
            CompositionOperation original = Assert.Single(compiled.Plan.OrderedOperations,
                static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
            ExternalProcessorInvocation source = Assert.IsType<ExternalProcessorInvocation>(original.ExternalProcessorInvocation);
            ExternalProcessorInvocation widened = new(source.ProcessorId, source.ToolBindingId, source.AllowedReadRanges,
                [.. source.AllowedWriteRanges, new ByteRange(0x41000, 1)]);
            CompositionOperation changed = CompositionOperation.RunExternalProcessor(original.OperationId, original.Sequence,
                original.TargetSpaceId, original.TargetRange, widened, original.OverlapPolicy, original.Reason);

            _ = Assert.ThrowsAny<XunitException>(() => AssertLdcWriteAuthority([changed], [new ByteRange(0x41000, 0x1C000)]));
        }

        /// <summary>The unpublished AB LDC selection retains its separate declaration and public route refusals.</summary>
        [Fact]
        public void UnpublishedAbLdcSelectionRetainsV2Refusal()
        {
            Assert.True(Comparison.AssertUnpublishedAbLdcRefusal(LdcAbLayout, true));
        }

        /// <summary>Optional LDC keeps the same zero-or-one group shape as NT51928 with no invented metadata field.</summary>
        [Theory]
        [InlineData(LdcStandard256Layout, false)]
        [InlineData(LdcStandard256Layout, true)]
        [InlineData(LdcStandard512Layout, false)]
        [InlineData(LdcStandard512Layout, true)]
        [InlineData(LdcStandard1024Layout, false)]
        [InlineData(LdcStandard1024Layout, true)]
        [InlineData(LdcAbLayout, false)]
        [InlineData(LdcAbLayout, true)]
        public void LdcContractProjectsOnlyTheSelectedOptionalInput(string layout, bool includeLdc)
        {
            if (Comparison.AssertUnpublishedAbLdcRefusal(layout, includeLdc))
            {
                return;
            }

            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, includeLdc);
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);
            CompiledInputContract contract = Assert.IsType<IcFileResult<CompiledInputContract>.Success>(
                IcContractProjector.Project(rule, compiled, request.Inputs).InputContract).Value;
            CompiledInputSelectionGroup group = Assert.Single(contract.SelectionGroups,
                static group => group.GroupId == "ldc-selection");

            Assert.Equal("ldc-input", Assert.Single(group.MemberSlotIds));
            Assert.Equal("ldc-input", Assert.Single(group.ApplicableMemberSlotIds));
            Assert.Equal(0, group.MinimumSelected);
            Assert.Equal(1, group.MaximumSelected);
            string[] expectedSelection = includeLdc ? ["ldc-input"] : [];
            Assert.Equal(expectedSelection, group.SelectedSlotIds);
            Assert.Empty(group.NotApplicableReasons);
            Assert.Equal(includeLdc, compiled.Plan.AddressSpaces.Any(static space => space.AddressSpaceId == "ldc-input"));
        }

        /// <summary>A source-only LDC view is excluded from physical authority but still rejects input-bound violations.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LdcSourceOnlyViewRetainsInputBounds(bool outsideInput)
        {
            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(LdcStandard256Layout, true);
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);
            CompiledRegionAccessContract access = Assert.IsType<IcFileResult<CompiledRegionAccessContract>.Success>(
                IcContractProjector.Project(rule, compiled, request.Inputs).RegionAccessContract).Value;
            Assert.DoesNotContain(access.ResolvedViews, static view => view.ViewId == "ldc-source");
            IcRegion source = rule.Layout.Regions["ldc-code"];
            IcRuleSelection changed = rule with
            {
                Layout = rule.Layout with
                {
                    Regions = rule.Layout.Regions.SetItem(source.Id, source with
                    {
                        Range = new ByteRange(outsideInput ? 0x41000 : 0x5D000, 0x1C001),
                    }),
                },
            };

            IcFileError error = Assert.IsType<IcFileResult<CompiledRegionAccessContract>.Failure>(
                IcContractProjector.Project(changed, compiled, request.Inputs).RegionAccessContract).Error;

            Assert.Equal(IcFileErrorCode.RegionOutsideLayout, error.Code);
            Assert.Equal("ldc-source", error.Subject);
        }

        /// <summary>Each published template admits exactly its declared optional contributor selection.</summary>
        [Theory]
        [InlineData(LdcStandard512Layout, false)]
        [InlineData(LdcStandard512Layout, true)]
        [InlineData(LdcStandard1024Layout, false)]
        [InlineData(LdcStandard1024Layout, true)]
        [InlineData(LdcAbLayout, false)]
        [InlineData(LdcAbLayout, true)]
        public void LdcPublicationRetainsTheExistingFingerprintBoundary(string layout, bool includeLdc)
        {
            if (Comparison.AssertUnpublishedAbLdcRefusal(layout, includeLdc))
            {
                return;
            }

            (IcRuleSelection rule, IcRuleCompileRequest request) = Comparison.LdcCase(layout, includeLdc);
            (IcRuleInventoryRoute inventory, IcRuleInventorySelection _) = InventorySelection("NT51951", layout);
            IcPublishedRoute route = Assert.Single(Comparison.Products.Catalog.PublishedRoutes, row => row.RouteId == inventory.RouteId);
            IcCatalogSelectionDeclaration selection = Assert.Single(route.Publication.Selections, row =>
                IcRuleRouteComparisonFixture.MatchesSelection(row, rule.Binding.Id, rule.Layout.Id, rule.Plan.Id, rule.Facts));
            IcCompiledRulePlan compiled = Comparison.CompileLdcCase(rule, request);

            IcPublishedPlanAdmission admission = IcPublishedPlanBinding.Admit(route, selection, compiled.Plan, rule.Facts, Comparison.Products.Catalog);

            Assert.Null(admission.Refusal);
            Assert.NotNull(admission.Binding);
        }
    }

    private static void AssertLdcWriteAuthority(IReadOnlyList<CompositionOperation> operations, ByteRange[] displayRanges)
    {
        foreach (CompositionOperation operation in operations.Where(static operation =>
            operation.TargetSpaceId is "output-image" or "ab-combiner-work"))
        {
            if (!operation.DeclaredWriteRanges.Any(write => displayRanges.Any(write.Overlaps)))
            {
                continue;
            }
            Assert.Equal(CompositionOperationKind.CopyRange, operation.Kind);
            if (operation.TargetSpaceId == "ab-combiner-work")
            {
                Assert.Equal("output-image", operation.SourceSpaceId);
                Assert.Equal(operation.SourceRange, operation.TargetRange);
            }
            else if (operation.SourceSpaceId == "ldc-input")
            {
                Assert.Equal(new ByteRange(0x41000, 0x1C000), operation.SourceRange);
                Assert.Contains(operation.TargetRange, displayRanges);
            }
            else
            {
                string[] seedSpaces = ["dp-input", "dp-ab-input"];
                Assert.Contains(operation.SourceSpaceId, seedSpaces);
                Assert.Equal(operation.SourceRange, operation.TargetRange);
            }
        }
    }
}
