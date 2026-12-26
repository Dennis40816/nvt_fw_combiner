// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Executes both plans through Composition preview and the real staged host.</summary>
public sealed partial class IcRuleOutputBytesTests
{
    private static async Task<byte[]> ExecuteAsync(PreparedProduct product, CompositionPlan plan)
    {
        CompositionRunResult result = await ExecuteResultAsync(product, plan);
        RequireRunSucceeded(result);
        return result.OutputBytes.ToArray();
    }

    private static async Task<CompositionRunResult> ExecuteResultAsync(PreparedProduct product, CompositionPlan plan,
        string? fixedRunId = null, ICompositionOutputWriter? writer = null, bool changeTp = false)
    {
        // Every execution owns its external staging identity. The product refuses an already owned directory.
        string runId = fixedRunId ?? $"ic-output-bytes-{Guid.NewGuid():N}";
        CompiledComposition composition;
        InputArtifactBinding[] bindings;
        Dictionary<string, byte[]> artifacts;
        AcceptedOutputNamingPublication? naming = null;
        if (product.Session is { } session)
        {
            // Physical plans must retain their exact admission, including checked bank references.
            composition = product.Composition;
            bindings = AcceptedSessionExecutionInputs.CreateBindings(composition, session);
            artifacts = bindings
                .DistinctBy(static binding => binding.ArtifactId, AcceptedSessionExecutionInputs.ArtifactLocatorComparer)
                .ToDictionary(static binding => binding.ArtifactId, static binding => binding.AcceptedBytes!,
                    AcceptedSessionExecutionInputs.ArtifactLocatorComparer);
            naming = AcceptedOutputNamingInspection.TryAcceptForCompiledRenderer(session);
        }
        else
        {
            // General mappings have a compiled contract without a session.
            composition = CompiledComposition.CreateV2(plan, product.Composition.V2Details);
            bindings = [.. product.Paths.Select(pair => AcceptedSessionExecutionInputs.CreateCompiledBinding(
                composition, pair.Key, pair.Value, FileStamp.FromBytes(product.Bytes[pair.Key])))];
            artifacts = product.Paths.ToDictionary(static pair => pair.Value,
                pair => product.Bytes[pair.Key], StringComparer.Ordinal);
        }
        Assert.Empty(NeutralPlanComparison.Compare(plan, composition.Plan));
        if (changeTp)
        {
            // The frozen refusal exercises a reopened artifact against the original accepted stamp.
            int index = Array.FindIndex(bindings, static binding => binding.AddressSpaceId == CompositionAddressSpaceIds.TpInput);
            InputArtifactBinding accepted = bindings[index];
            bindings[index] = AcceptedSessionExecutionInputs.CreateCompiledBinding(
                composition, accepted.AddressSpaceId, accepted.ArtifactId, accepted.AcceptedContentStamp);
            string tp = product.Paths[CompositionAddressSpaceIds.TpInput];
            byte[] changed = [.. artifacts[tp]];
            changed[0] ^= 1;
            artifacts = new Dictionary<string, byte[]>(artifacts, StringComparer.Ordinal) { [tp] = changed };
        }
        CompositionRunRequest request = new(runId, composition, bindings,
            composition.V2Details.OutputNamingRequirement.FileNameTemplate,
            icNumberSelection: product.Number is { } number ? IcNumberSelection.FromToken(number) : null,
            abMergeTopologySelection: product.Topology,
            outputNamingInspection: naming?.Inspection, outputNamingAdmission: naming?.Admission,
            resolvedCapability: product.Session?.ExactCapability);
        bool external = composition.Plan.OrderedOperations.Any(static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        ExternalProcessorEnvironmentLease? lease = external ? ExternalProcessorEnvironmentTestSupport.AcquireCurrent() : null;
        IExternalProcessor? processor = lease?.Processor;
        if (external && processor is null)
        {
            throw new OutputBytesUnavailableException(NotRunReason.ExecutionFailed, "Real external processor is unavailable.");
        }
        CompositionRunService service = new(new FakeArtifactReader(artifacts),
            new FakeClock([DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch]), writer, processor);
        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await service.PreviewOrBuildAsync(request, build: writer is not null, TestContext.Current.CancellationToken));
        Assert.All(product.Bytes, pair => Assert.Equal(Hash(pair.Value), Hash(ReadFile(product.Paths[pair.Key]))));
        if (result.Succeeded && lease is not null)
        {
            Assert.True(ExternalProcessorEnvironmentTestSupport.IsCurrent(lease.Generation));
            foreach (CompositionOperation operation in composition.Plan.OrderedOperations.Where(static operation =>
                operation.Kind == CompositionOperationKind.RunExternalProcessor))
            {
                Assert.NotEmpty(Assert.Single(result.Report.Operations, row => row.OperationId == operation.OperationId).ExecutedCommands);
            }
        }
        return result;
    }
}
