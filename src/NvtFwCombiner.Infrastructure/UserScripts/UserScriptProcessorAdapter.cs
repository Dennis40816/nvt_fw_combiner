// Copyright (c) 2026. All rights reserved.

using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.Files;

namespace NvtFwCombiner.Infrastructure.UserScripts;

/// <summary>Protocol-only preparation and parsing. The staged host owns processes, custody and mutation facts.</summary>
internal sealed class UserScriptProcessorAdapter(
    UserScriptInterpreterSettings settings,
    UserScriptInterpreterResolver resolver,
    TimeProvider timeProvider)
{
    internal const string ProcessorKind = "user-script";

    internal TimeProvider TimeProvider { get; } = timeProvider;

    internal UserScriptOutcome? Admit(UserScriptRequest request)
    {
        string expectedExtension = request.Language switch
        {
            UserScriptLanguage.Python => ".py",
            UserScriptLanguage.PowerShell => ".ps1",
            _ => string.Empty,
        };
        UserScriptOutcome? refusal = null;
        if (expectedExtension.Length == 0 || !request.Script.Name.EndsWith(expectedExtension, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(request.Script.Name, "nfc_script.py", StringComparison.OrdinalIgnoreCase))
        {
            refusal = UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.UnsupportedScript,
                "Only Python .py and PowerShell .ps1 source is supported.");
        }
        else if (!string.Equals(Hash(request.ScriptBytes.Span), request.Script.Sha256, StringComparison.Ordinal))
        {
            refusal = UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.IdentityMismatch,
                "Script content does not match the declared SHA-256.");
        }
        else if (!request.AllowedScriptHashes.Contains(request.Script.Sha256))
        {
            refusal = UserScriptOutcome.RequireApproval(request.Script);
        }
        else if (!resolver.SupportsStagedFileCustody)
        {
            refusal = UserScriptOutcome.Unusable(request.Script, UserScriptFailureReason.StagingUnavailable,
                "This platform cannot protect staged user-script files through interpreter execution.");
        }

        return refusal;
    }

    internal ResolvedUserScriptInterpreter? Resolve(UserScriptLanguage language)
    {
        return resolver.Resolve(language, settings);
    }

    internal static async ValueTask PrepareAsync(
        UserScriptRequest request, string runDirectory, StagedArtifactFileLease artifacts, CancellationToken cancellationToken)
    {
        _ = Directory.CreateDirectory(Path.Combine(runDirectory, "inputs"));
        _ = Directory.CreateDirectory(Path.Combine(runDirectory, "script"));
        await WriteAsync(Path.Combine(runDirectory, "work.bin"), request.WorkBytes, cancellationToken).ConfigureAwait(false);
        await WriteAsync(Path.Combine(runDirectory, "script", request.Script.Name), request.ScriptBytes, cancellationToken).ConfigureAwait(false);
        if (request.Language == UserScriptLanguage.Python)
        {
            await using Stream helper = typeof(UserScriptProcessorAdapter).Assembly.GetManifestResourceStream(
                "NvtFwCombiner.Infrastructure.UserScripts.nfc_script.py") ?? throw new IOException("Python helper resource is missing.");
            using MemoryStream helperBytes = new();
            await helper.CopyToAsync(helperBytes, cancellationToken).ConfigureAwait(false);
            await WriteAsync(Path.Combine(runDirectory, "script", "nfc_script.py"),
                helperBytes.ToArray(), cancellationToken, artifacts).ConfigureAwait(false);
        }
        foreach (UserScriptInput input in request.Inputs)
        {
            await WriteAsync(Path.Combine(runDirectory, "inputs", input.Slot + ".bin"), input.Bytes, cancellationToken).ConfigureAwait(false);
        }

        UserScriptRequestDocument document = new(
            1, request.Ic, request.Rule,
            new(request.StepNumber, PhaseName(request.Phase), request.Parameters),
            [.. request.Regions.Select(region => new UserScriptRegionDocument(region.Name,
                region.Range.AddressSpace, region.Range.Start, region.Range.End, AccessName(region.Access)))],
            [.. request.Fields],
            [.. request.Inputs.Select(input => new UserScriptInputDocument(input.Slot,
                "inputs/" + input.Slot + ".bin", input.Bytes.Length, Hash(input.Bytes.Span)))],
            [.. request.Writable], UserScriptRequest.OutputKeyword, request.OutputLength);
        await WriteAsync(Path.Combine(runDirectory, "request.json"),
            JsonSerializer.SerializeToUtf8Bytes(document, UserScriptProtocolJson.Default.UserScriptRequestDocument),
            cancellationToken, artifacts).ConfigureAwait(false);
    }

    internal static async ValueTask<(UserScriptWarning[] Warnings, string[] Notes)> ReadResultAsync(
        string runDirectory, UserScriptRequest request, CancellationToken cancellationToken)
    {
        string path = Path.Combine(runDirectory, "result.json");
        FileInfo info = new(path);
        if (!Path.Exists(path) && info.LinkTarget is null)
        {
            return ([], []);
        }

        RejectLink(path);
        RegularFileGuard.RequirePath(path);
        await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous);
        RegularFileGuard.RequireOpenHandle(stream.SafeFileHandle, path);
        if (stream.Length > UserScriptLimits.MaximumResultBytes)
        {
            throw new JsonException("result.json exceeds 64 KB.");
        }

        byte[] buffer = new byte[UserScriptLimits.MaximumResultBytes + 1];
        int length = 0;
        while (length < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(length), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            length += read;
        }

        if (length > UserScriptLimits.MaximumResultBytes)
        {
            throw new JsonException("result.json exceeds 64 KB.");
        }

        UserScriptResultDocument result = JsonSerializer.Deserialize(buffer.AsSpan(0, length),
            UserScriptProtocolJson.Default.UserScriptResultDocument) ?? throw new JsonException("Result must be an object.");
        ValidateResult(result, request);
        return ([.. result.Warnings.Select(warning => new UserScriptWarning(
            UserScriptWarningCode.Script, warning.Message, warning.Region,
            warning.Range is null ? null : new UserScriptRange(warning.Range.AddressSpace, warning.Range.Start, warning.Range.End)))], result.Notes);
    }

    internal static void RejectLink(string path)
    {
        FileInfo info = new(path);
        if (info.LinkTarget is not null || (info.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException("A staged protocol file must not be a link or reparse point.");
        }
    }

    internal static string Hash(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    private static void ValidateResult(UserScriptResultDocument result, UserScriptRequest request)
    {
        if (result.Warnings is null || result.Notes is null || result.Notes.Any(note => note is null))
        {
            throw new JsonException("Warnings and notes must be arrays of the documented types.");
        }

        foreach (UserScriptWarningDocument warning in result.Warnings)
        {
            if (warning is null || string.IsNullOrWhiteSpace(warning.Message) ||
                (warning.Region is not null && warning.Range is not null) ||
                (warning.Region is not null && !request.Regions.Any(region => region.Name == warning.Region)) ||
                (warning.Range is not null && (warning.Range.AddressSpace != "work" ||
                    warning.Range.Start < 0 || warning.Range.End <= warning.Range.Start)))
            {
                throw new JsonException("Warning requires a message and at most one known region or work range.");
            }
        }
    }

    private static async ValueTask WriteAsync(
        string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken, StagedArtifactFileLease? artifacts = null)
    {
        await using (FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous))
        {
            await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        }

        if (artifacts is not null && !await artifacts.ProtectAsync(path, bytes, cancellationToken).ConfigureAwait(false))
        {
            throw new IOException("A staged protocol artifact changed before execution.");
        }
    }

    private static string PhaseName(UserScriptPhase phase)
    {
        return phase switch
        {
            UserScriptPhase.Pre => "pre",
            UserScriptPhase.Post => "post",
            UserScriptPhase.Global => "global",
            _ => throw new ArgumentOutOfRangeException(nameof(phase)),
        };
    }

    private static string AccessName(UserScriptRegionAccess access)
    {
        return access switch
        {
            UserScriptRegionAccess.Write => "write",
            UserScriptRegionAccess.ReadOnly => "read-only",
            UserScriptRegionAccess.Hidden => "hidden",
            _ => throw new ArgumentOutOfRangeException(nameof(access)),
        };
    }
}
