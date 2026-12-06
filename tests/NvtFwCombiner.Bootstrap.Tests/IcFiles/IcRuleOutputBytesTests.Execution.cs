// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Executes both plans through the Application RuleRun bridge and real staged host.</summary>
public sealed partial class IcRuleOutputBytesTests
{
    private static async Task<byte[]> ExecuteAsync(PreparedProduct product, CompositionPlan plan)
    {
        CompositionExecutionResult result = await ExecuteResultAsync(product, plan);
        RequireNoIssues(result.Issues, NotRunReason.ExecutionFailed);
        return result.Status == CompositionExecutionStatus.Succeeded
            ? result.OutputBytes.ToArray()
            : throw new OutputBytesUnavailableException(NotRunReason.ExecutionFailed, result.Status.ToString());
    }

    private static async Task<CompositionExecutionResult> ExecuteResultAsync(PreparedProduct product, CompositionPlan plan)
    {
        // Every execution owns its external staging identity. The product refuses an already owned directory.
        string runId = $"ic-output-bytes-{Guid.NewGuid():N}";
        CompiledComposition composition = product.Composition;
        InputArtifactBinding[] bindings = [.. composition.V2Details.InputContract.SpaceBindings
            .Where(binding => product.Paths.ContainsKey(binding.AddressSpaceId)).Select(binding =>
                new InputArtifactBinding(binding.AddressSpaceId, binding.AddressSpaceId, product.Paths[binding.AddressSpaceId],
                    Path.GetFileName(product.Paths[binding.AddressSpaceId]),
                    Assert.Single(composition.V2Details.InputContract.Slots, slot => slot.SlotId == binding.SlotId).ArtifactClass,
                    acceptedContentStamp: FileStamp.FromBytes(product.Bytes[binding.AddressSpaceId])))];
        AcceptedOutputNamingPublication? naming = product.Session is { } session
            ? AcceptedOutputNamingInspection.TryAcceptForCompiledRenderer(session) : null;
        CompositionRunRequest request = new(runId, composition, bindings,
            composition.V2Details.OutputNamingRequirement.FileNameTemplate,
            icNumberSelection: product.Number is { } number ? IcNumberSelection.FromToken(number) : null,
            abMergeTopologySelection: product.Topology,
            outputNamingInspection: naming?.Inspection, outputNamingAdmission: naming?.Admission,
            resolvedCapability: product.Session?.ExactCapability);
        Dictionary<string, byte[]> artifacts = product.Paths.ToDictionary(static pair => pair.Value,
            pair => product.Bytes[pair.Key], StringComparer.Ordinal);
        bool external = plan.OrderedOperations.Any(static operation => operation.Kind == CompositionOperationKind.RunExternalProcessor);
        ExternalProcessorEnvironmentLease? lease = external ? ExternalProcessorEnvironmentTestSupport.AcquireCurrent() : null;
        IExternalProcessor? processor = lease?.Processor;
        if (external && processor is null)
        {
            throw new OutputBytesUnavailableException(NotRunReason.ExecutionFailed, "Real external processor is unavailable.");
        }
        CompositionRunService service = new(AcceptedSessionCompositionExecution.CreateRuleSnapshotReader(artifacts),
            new FakeClock([DateTimeOffset.UnixEpoch]), null, processor);
        CompositionRuleRunBridge runner = service.ForRuleRun();
        BoundInputs inputs = await runner.ReadInputs(request, TestContext.Current.CancellationToken);
        RequireNoIssues(inputs.Issues, NotRunReason.ExecutionFailed);
        Dictionary<string, IReadOnlyList<ExternalProcessInvocation>> commands = new(StringComparer.Ordinal);
        // This is the Application RuleRun execution seam, with the same host request,
        // input loading, bank references, process limits and staging as the product.
        CompositionExecutionResult result = await runner.Execute(request, inputs, commands,
            new CompositionRunProgressPublisher(request, false, null), TestContext.Current.CancellationToken, plan);
        Assert.All(product.Bytes, pair => Assert.Equal(Hash(pair.Value), Hash(ReadFile(product.Paths[pair.Key]))));
        if (result.Status != CompositionExecutionStatus.Succeeded)
        {
            return result;
        }
        RequireNoIssues(result.Issues, NotRunReason.ExecutionFailed);
        if (lease is not null)
        {
            Assert.True(ExternalProcessorEnvironmentTestSupport.IsCurrent(lease.Generation));
            foreach (CompositionOperation operation in plan.OrderedOperations.Where(static operation =>
                operation.Kind == CompositionOperationKind.RunExternalProcessor))
            {
                Assert.True(commands.TryGetValue(operation.OperationId, out IReadOnlyList<ExternalProcessInvocation>? executed) && executed.Count > 0,
                    $"Real processor command was not recorded: {operation.OperationId}");
            }
        }
        RequireNoIssues(runner.EvaluateFinal(composition, inputs.InputBytes, result.OutputBytes)
            .Where(static evaluation => evaluation.Issue is not null).Select(static evaluation => evaluation.Issue!), NotRunReason.ExecutionFailed);
        return result;
    }
}
