using Nvt.Core.Launcher.Setup;
using System.Security.Cryptography;
using System.Text.Json;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using IManagedDistributionPayloadCapture = Nvt.Core.Launcher.Setup.IManagedDistributionPayloadCapture;
using ManagedDistributionPayloadCaptureResult = Nvt.Core.Launcher.Setup.ManagedDistributionPayloadCaptureResult;
using ManagedDistributionPayloadIdentity = Nvt.Core.Launcher.Setup.ManagedDistributionPayloadIdentity;
using ManagedDistributionPayloadInspectionResult = Nvt.Core.Launcher.Setup.ManagedDistributionPayloadInspectionResult;
using ManagedDistributionPayloadIssue = Nvt.Core.Launcher.Setup.ManagedDistributionPayloadIssue;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

public sealed partial class ManagedDistributionLauncherRuntimeTests
{
    private static async Task<(ManagedFirstInstallationMaterializationResult Result, string Marker)>
        MaterializePromotedInstallationAsync(string parent)
    {
        string root = Path.Combine(parent, "NvtFwCombiner");
        FreshInstallationCandidate candidate = RealPackageCandidate(parent);
        ManagedVersionAdmission admission = Admission(candidate);
        var materializer = new FileSystemManagedFirstInstallationRootMaterializer();
        using IManagedDistributionPayloadCapture payload = await CapturePayloadAsync(parent);
        ManagedFirstInstallationMaterializationResult result = await materializer.MaterializeAsync(
            root,
            Path.Combine(parent, "state", "version-manager.v1.json"),
            payload,
            candidate,
            ManagedVersionSeedPolicy.CreateCanonicalFirstRunSeed(admission),
            TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess, result.Issue.ToString());
        return (result, ManagedSetupPaths.GetTransactionMarkerPath(root));
    }

    internal static async Task<IManagedDistributionPayloadCapture> CapturePayloadAsync(string parent, string? bootstrapSource = null)
    {
        string probe = Path.Combine(AppContext.BaseDirectory, "ready-probe", "NvtFwCombiner.ReadyProbe.exe");
        string launcher = Path.Combine(parent, "distribution.exe");
        File.Copy(probe, launcher);
        byte[] bootstrap = await File.ReadAllBytesAsync(bootstrapSource ?? probe, TestContext.Current.CancellationToken);
        var source = new EmbeddedManagedDistributionPayloadSource(launcher, PayloadDescriptor(bootstrap), bootstrap);
        ManagedDistributionPayloadInspectionResult inspected = await source.InspectAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ManagedDistributionPayloadIssue.None, inspected.Issue);
        ManagedDistributionPayloadCaptureResult captured = await source.CaptureExactAsync(
            Assert.IsType<ManagedDistributionPayloadIdentity>(inspected.Identity), TestContext.Current.CancellationToken);
        Assert.Equal(ManagedDistributionPayloadIssue.None, captured.Issue);
        return Assert.IsType<IManagedDistributionPayloadCapture>(captured.Capture, exactMatch: false);
    }

    private static byte[] PayloadDescriptor(byte[] bootstrap)
    {
        return PayloadDescriptor(bootstrap.LongLength, Hash(bootstrap));
    }

    private static byte[] PayloadDescriptor(
        long bootstrapSize,
        string bootstrapSha256,
        string? sourceCommit = null)
    {
        sourceCommit ??= new string('c', 40);
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = "1.0",
            product = "NVT FW Combiner",
            payloadKind = "distribution-launcher-bootstrap",
            launcherSetupProtocolVersion = 1,
            launcherVersion = "1.0.4",
            runtimeIdentifier = "win-x64",
            sourceCommit,
            bootstrap = new
            {
                resourceName = "NvtFwCombiner.DistributionLauncher.Payload.NvtFwCombiner.Bootstrap.exe",
                installedFileName = "NvtFwCombiner.Bootstrap.exe",
                size = bootstrapSize,
                sha256 = bootstrapSha256,
                versionManagementProtocolVersion = 1,
                sourceCommit,
            },
        });
    }

    internal static FreshInstallationCandidate RealPackageCandidate(
        string parent,
        bool useStandaloneLauncherProbe = false)
    {
        string sourceRoot = Path.Combine(parent, "source-real");
        _ = Directory.CreateDirectory(sourceRoot);
        UpdateCatalogVersionSnapshot package = FileSystemManagedVersionRepositoryTests.CreatePackageForManagedSetup(
            sourceRoot,
            "1.0.4",
            includeManagedLauncher: true,
            useStandaloneLauncherProbe: useStandaloneLauncherProbe);
        FreshInstallationCandidateIdentity identity = new(
            VersionManagementCoreLimits.Value.MaximumRegistryIdCharacters,
            "nvt-fw-combiner-production",
            1,
            HashA,
            1,
            package.Version,
            HashB,
            Path.Combine(sourceRoot, "update-catalog.v1.json"),
            sourceRoot,
            FreshInstallationSourceStatus.Latest,
            package.PackagePath.Value!,
            package.PackageSize,
            package.PackageSha256,
            package.ReleaseManifestSha256);
        return new(
            identity,
            package,
            new VerifiedUpdateCandidate(package.Version, package.Identity, package.ReleaseNotes));
    }

    private static ManagedVersionAdmission Admission(FreshInstallationCandidate candidate)
    {
        return new(
            candidate.Package.Version,
            candidate.Package.Identity,
            candidate.Package.ReleaseManifestSha256);
    }

    private static string Hash(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    private sealed class TrackingResource(byte[]? bytes)
    {
        internal bool CanRead { get; init; } = true;
        internal bool CanSeek { get; init; } = true;
        internal int BytesRead { get; private set; }
        internal int LengthReadCount { get; private set; }
        internal int MaximumReadChunk { get; init; } = int.MaxValue;
        internal int OpenCount { get; private set; }
        internal Func<Exception>? OpenException { get; init; }
        internal Func<Exception>? LengthException { get; init; }
        internal Func<Exception>? ReadException { get; init; }
        internal long? ReportedLength { get; init; }

        internal TrackingResourceStream? Open()
        {
            OpenCount++;
            return OpenException is not null
                ? throw OpenException()
                : bytes is null
                    ? null
                    : new TrackingResourceStream(this, bytes);
        }

        internal long ObserveLength(long actual)
        {
            LengthReadCount++;
            return LengthException is not null
                ? throw LengthException()
                : ReportedLength ?? actual;
        }

        internal int Read(Memory<byte> destination, MemoryStream source)
        {
            if (ReadException is not null)
            {
                throw ReadException();
            }
            int requested = Math.Min(destination.Length, MaximumReadChunk);
            int read = source.Read(destination.Span[..requested]);
            BytesRead += read;
            return read;
        }
    }

    private sealed class TrackingResourceStream : Stream
    {
        private readonly TrackingResource _owner;
        private readonly MemoryStream _source;

        internal TrackingResourceStream(TrackingResource owner, byte[] bytes)
        {
            _owner = owner;
            _source = new MemoryStream(bytes, writable: false);
        }

        public override bool CanRead => _owner.CanRead;
        public override bool CanSeek => _owner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => _owner.ObserveLength(_source.Length);
        public override long Position
        {
            get => _source.Position;
            set => _source.Position = value;
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return _owner.Read(buffer.AsMemory(offset, count), _source);
        }

        public override int Read(Span<byte> buffer)
        {
            var temporary = new byte[buffer.Length];
            int read = _owner.Read(temporary, _source);
            temporary.AsSpan(0, read).CopyTo(buffer);
            return read;
        }

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(_owner.Read(buffer, _source));
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            return _owner.CanSeek
                ? _source.Seek(offset, origin)
                : throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _source.Dispose();
            }
            base.Dispose(disposing);
        }

        public override async ValueTask DisposeAsync()
        {
            await _source.DisposeAsync();
            await base.DisposeAsync();
        }
    }

    private sealed class TemporaryRoot : IAsyncDisposable
    {
        internal TemporaryRoot()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"nfc-distribution-runtime-{Guid.NewGuid():N}");
            _ = Directory.CreateDirectory(Path);
        }

        internal string Path { get; }

        public ValueTask DisposeAsync()
        {
            Directory.Delete(Path, recursive: true);
            return ValueTask.CompletedTask;
        }
    }

}
