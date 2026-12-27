// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using Nvt.Core.Persistence;
using R = Nvt.Core.Launcher.Repository;
using Recovery = Nvt.Core.Launcher.Recovery;
using T = Nvt.Core.Launcher.Transport;
using A = NvtFwCombiner.Application.VersionManagement;
using C = Nvt.Core.Launcher.Contracts;
using M = Nvt.Core.Launcher.Activation;
using I = Nvt.Core.Launcher.Integration;
using P = Nvt.Core.Launcher.Persistence;
using Q = Nvt.Core.Launcher.Coordination;
using static NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Retains NFC trust and persistence ports while supplying Core-typed dependencies.</summary>
internal static partial class CoreExperienceDependencies
{
    internal static I.VersionManagementExperience CreateExperience(
        C.ManagedAppVersion currentAppVersion, string managedRoot, JsonVersionManagerStateStore stateStore,
        I.IUpdateCatalogSource catalogSource, M.IManagedVersionRepository repository,
        M.ILauncherMutationFence launcherFence, I.IUpdateSourceRegistry? sourceRegistry = null)
    {
        return new(currentAppVersion, managedRoot, stateStore.StatePathIdentity,
            stateStore, catalogSource, repository, launcherFence, Product, Limits, new Retention(), sourceRegistry);
    }

    internal static Recovery.FileSystemManagedSetupRecoveryExecution CreateRecoveryExecution(string statePath)
    {
        return new(new JsonVersionManagerStateStore(statePath), ".launcher-bootstrap.v1.json",
            new JsonLauncherBootstrapStateStore(statePath), SetupLayout, CreateSeedStore, new PackagePolicy(),
            PackageLimits, new AdmissionCodec());
    }

    internal static T.LauncherBootstrapRuntimeServices CreateBootstrapServices(string managedRoot, string statePath)
    {
        string seedPath = Path.Combine(managedRoot, FileSystemManagedFirstInstallationRootMaterializer.SeedFileName);
        return new(new JsonVersionManagerStateStore(statePath), new JsonVersionManagerStateStore(seedPath),
            new JsonLauncherBootstrapStateStore(statePath), CreateVersionRepository(PackageLimits),
            CreateInstalledLauncherRepository());
    }

    internal static R.FileSystemInstalledLauncherRepository CreateInstalledLauncherRepository()
    {
        return new(Product, new PackagePolicy(), PackageLimits, new AdmissionCodec());
    }

    internal static R.FileSystemManagedVersionRepository CreateVersionRepository(C.PackageVerificationLimits limits)
    {
        return new(Product, new PackagePolicy(), limits, new AdmissionCodec());
    }

    internal sealed class PackagePolicy : C.IProductPackagePolicy
    {
        public bool IsSafeRelativePayloadPath(string path)
        {
            return ManagedPathSafety.IsSafeRelativePayloadPath(path);
        }

        public bool TryReadManifest(ReadOnlyMemory<byte> exactBytes, C.ManagedAppVersion expectedVersion,
            IReadOnlyCollection<string>? archivePaths, out C.PackageManifest? manifest)
        {
            bool accepted = ManagedPackageVerifier.TryReadCanonicalManifest(
                exactBytes.ToArray(), expectedVersion, archivePaths, out ReleaseManifestDocument? parsed);
            manifest = accepted ? ToCore(parsed!, expectedVersion) : null;
            return accepted;
        }
    }

    internal sealed class AdmissionCodec : R.IManagedVersionAdmissionCodec
    {
        // Reuse NFC's wire document and generated metadata; generic identity checks remain in Core.
        private static readonly VersionManagementJsonContext JsonContext = new(new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = false,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            WriteIndented = true,
        });

        public ReadOnlyMemory<byte> Encode(C.ManagedVersionAdmission admission)
        {
            ArgumentNullException.ThrowIfNull(admission);
            return JsonSerializer.SerializeToUtf8Bytes(new ManagedVersionAdmissionFileDocument(
                admission.Version.ToString(), admission.AdmissionIdentity, admission.ReleaseManifestSha256),
                JsonContext.ManagedVersionAdmissionFileDocument);
        }

        public bool TryDecode(ReadOnlyMemory<byte> exactBytes, out C.ManagedVersionAdmission? admission)
        {
            ManagedVersionAdmissionFileDocument? document = JsonSerializer.Deserialize(
                exactBytes.Span, JsonContext.ManagedVersionAdmissionFileDocument);
            admission = document is not null && C.ManagedAppVersion.TryParse(document.Version, out C.ManagedAppVersion version)
                ? new C.ManagedVersionAdmission(version, document.AdmissionIdentity, document.ReleaseManifestSha256)
                : null;
            return admission is not null;
        }
    }

    internal sealed class StateStore(
        P.IVersionManagerStateStore source, string statePath,
        Func<TimeSpan, CancellationToken, ValueTask<P.VersionManagerWriteLeaseResult>> acquireWriter)
        : Recovery.IManagedSetupRecoveryStateStore
    {
        public string StatePathIdentity => statePath;

        public ValueTask<P.VersionManagerWriteLeaseResult> TryAcquireWriteLeaseAsync(
            TimeSpan waitTimeout, CancellationToken cancellationToken)
        {
            return acquireWriter(waitTimeout, cancellationToken);
        }

        public ValueTask<M.VersionManagerStateLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            return source.LoadAsync(cancellationToken);
        }

        public ValueTask SaveAsync(M.VersionManagerState state, CancellationToken cancellationToken)
        {
            return source.SaveAsync(state, cancellationToken);
        }

        public ValueTask<M.VersionManagerStateSaveResult> TrySaveAsync(
            M.VersionManagerState state, CancellationToken cancellationToken)
        {
            return source.TrySaveAsync(state, cancellationToken);
        }
    }

    internal sealed class Retention : Q.IManagedRetentionPolicy
    {
        public bool ShouldOfferRetentionReview(M.ManagedVersionInventory inventory, bool updateSucceeded)
        {
            return A.VersionRetentionPolicy.ShouldOfferRetentionReview(inventory, updateSucceeded);
        }

        public bool ShouldClearRetentionReview(M.ManagedVersionInventory inventory)
        {
            return inventory.HealthyCount <= A.VersionRetentionPolicy.DefaultHealthyVersionReminderThreshold;
        }
    }

    internal sealed class SetupMarkerCodec : Recovery.IManagedSetupMarkerCodec
    {
        public ReadOnlyMemory<byte> Encode(Recovery.ManagedSetupMarker marker)
        {
            ArgumentNullException.ThrowIfNull(marker);
            return ManagedSetupTransactionCodec.Serialize(ToNfc(marker));
        }

        public Recovery.ManagedSetupMarker? Decode(ReadOnlyMemory<byte> exactBytes)
        {
            ManagedSetupTransactionDocument? marker = ManagedSetupTransactionCodec.Parse(exactBytes);
            return marker is null ? null : ToCore(marker);
        }
    }

    internal static P.IVersionManagerStateStore CreateSeedStore(string path)
    {
        return new JsonVersionManagerStateStore(path, allowUnboundSeedTemplate: true);
    }

    internal sealed class SetupDescriptorReader : Recovery.IManagedSetupPayloadDescriptorReader
    {
        private static readonly VersionManagementJsonContext JsonContext = new(new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            MaxDepth = 12,
            PropertyNameCaseInsensitive = false,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        });

        public Recovery.ManagedSetupPayloadDescriptor? ReadValidated(ReadOnlyMemory<byte> exactBytes)
        {
            using JsonDocument json = LocalJsonDocument.DeserializeStrict(
                exactBytes, MaximumSetupDescriptorBytes, 12, useOwnedSnapshot: true);
            if (!ManagedSetupPayloadAdmissionSchema.IsValid(json.RootElement))
            {
                return null;
            }
            ManagedSetupPayloadAdmissionDescriptorDocument? document = JsonSerializer.Deserialize(
                json.RootElement, JsonContext.ManagedSetupPayloadAdmissionDescriptorDocument);
            return document is null ? null : new(document.LauncherVersion, document.SourceCommit,
                new(document.Bootstrap.InstalledFileName, document.Bootstrap.Size,
                    document.Bootstrap.Sha256, document.Bootstrap.SourceCommit));
        }
    }
}
