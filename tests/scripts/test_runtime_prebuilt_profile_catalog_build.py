"""Offline behavior of the shared materializer task and precompile identity."""
from __future__ import annotations

import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time
import unittest
from unittest.mock import MagicMock, patch
from xml.sax.saxutils import escape

from scripts import verify

ROOT = Path(__file__).resolve().parents[2]
TARGET = ROOT / "eng/profile-bundle-materializer/NvtFwCombiner.ProfileBundleMaterializer.targets"
# The last 10 successful 1.3.0 runs and 10 PR runs expose no per-step SDK/fetch
# timings. Use the 600 s ReadyToRun precedent from PR 861 for both step classes
# until hosted per-step p95 data is available; successful shard totals are not
# per-command measurements.
SDK_STEP_TIMEOUT_SECONDS = 600
CORE_PACKAGE_FETCH_TIMEOUT_SECONDS = 600


def run_command(command: list[str], *, cwd: Path, folder: Path,
                timeout: float) -> subprocess.CompletedProcess[str]:
    """Capture SDK output without pipes and retain the verifier's tree ownership."""
    # Shared compilation stays at the SDK default. A compiler server cannot block a
    # file capture, and disabling it made these builds about 50 percent slower.
    environment = dict(os.environ, MSBUILDDISABLENODEREUSE="1",
                       DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER="1",
                       AVALONIA_TELEMETRY_OPTOUT="1")
    temporary = Path(tempfile.mkdtemp(prefix="command-", dir=folder))
    stdout_path = temporary / "stdout.log"
    stderr_path = temporary / "stderr.log"
    failure = None
    cleanup_errors = []
    cleanup_confirmed = False
    try:
        with stdout_path.open("wb") as stdout, stderr_path.open("wb") as stderr:
            process = verify.start_owned_process(command, cwd=cwd, environment=environment,
                                                 stdout=stdout, stderr=stderr)
            try:
                returncode = process.wait(timeout=timeout)
            except BaseException as error:
                failure = error
                try:
                    verify.terminate_process_tree(process)
                except Exception as error:
                    cleanup_errors.append(error)
            finally:
                try:
                    verify.unregister_active_process(process)
                except Exception as error:
                    cleanup_errors.append(error)
            cleanup_confirmed = not cleanup_errors
        output = stdout_path.read_text(encoding="utf-8", errors="replace")
        errors = stderr_path.read_text(encoding="utf-8", errors="replace")
        if failure is not None or cleanup_errors:
            if isinstance(failure, subprocess.TimeoutExpired):
                summary = f"Command timed out after {timeout}s"
            elif failure is not None:
                summary = f"Command failed: {type(failure).__name__}: {failure}"
            else:
                summary = f"Command cleanup failed after exit code {returncode}"
            detail = "".join(f"\nProcess-tree cleanup failed: {error}" for error in cleanup_errors)
            diagnostics = (
                f"{summary}: {subprocess.list2cmdline(command)}"
                f"{detail}\nstdout:\n{output}\nstderr:\n{errors}"
            )
            if failure is not None and not isinstance(failure, subprocess.TimeoutExpired):
                failure.add_note(diagnostics)
                raise failure
            raise AssertionError(diagnostics) from (failure or cleanup_errors[0])
        return subprocess.CompletedProcess(command, returncode, output, errors)
    finally:
        # An unconfirmed process may still hold the logs. Removing them would replace
        # the error above, which already carries both streams.
        if cleanup_confirmed:
            shutil.rmtree(temporary)


class CatalogCommandTests(unittest.TestCase):
    """Exercise capture and timeout handling without starting the SDK."""

    def test_file_capture_preserves_exit_status_streams_and_isolates_build_servers(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            command = [sys.executable, "-c", (
                "import json, os, sys; "
                "print(json.dumps([os.environ[name] for name in "
                "['MSBUILDDISABLENODEREUSE', 'DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER', "
                "'AVALONIA_TELEMETRY_OPTOUT']])); "
                "print('error stream', file=sys.stderr); sys.exit(17)"
            )]
            with patch.object(verify, "start_owned_process", wraps=verify.start_owned_process) as start:
                result = run_command(command, cwd=root, folder=root, timeout=30)
            self.assertEqual(17, result.returncode)
            self.assertEqual(["1", "1", "1"], json.loads(result.stdout))
            self.assertEqual("error stream\n", result.stderr)
            for stream in ("stdout", "stderr"):
                self.assertTrue(Path(start.call_args.kwargs[stream].name).is_relative_to(root))
            self.assertEqual([], list(root.iterdir()))

    @unittest.skipUnless(sys.platform == "win32", "Windows inherited-handle regression")
    def test_exited_parent_does_not_wait_for_descendant_holding_output_handles(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            command = [sys.executable, "-c", (
                "import subprocess, sys; "
                "subprocess.Popen([sys.executable, '-c', 'import time; time.sleep(120)']); "
                "print('parent finished')"
            )]
            result = run_command(command, cwd=root, folder=root, timeout=30)
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertEqual("parent finished\n", result.stdout)

    @unittest.skipUnless(sys.platform == "win32", "Windows inherited-handle regression")
    def test_timeout_releases_descendant_handles_before_removing_capture_folder(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            ready = root / "child-ready"
            child = (
                "from pathlib import Path; import time; "
                f"Path({str(ready)!r}).touch(); time.sleep(120)"
            )
            command = [sys.executable, "-c", (
                "import subprocess, sys, time; "
                f"subprocess.Popen([sys.executable, '-c', {child!r}]); "
                "print('parent running', flush=True); time.sleep(120)"
            )]
            start_owned_process = verify.start_owned_process

            def start_after_child_is_ready(*args, **options):
                process = start_owned_process(*args, **options)
                try:
                    deadline = time.monotonic() + 30
                    while not ready.exists():
                        if process.poll() is not None or time.monotonic() >= deadline:
                            self.fail("descendant did not become ready")
                        time.sleep(0.01)
                    return process
                except BaseException:
                    try:
                        verify.terminate_process_tree(process)
                    finally:
                        verify.unregister_active_process(process)
                    raise

            with (
                patch.object(verify, "start_owned_process", side_effect=start_after_child_is_ready),
                self.assertRaisesRegex(AssertionError, "Command timed out") as failure,
            ):
                run_command(command, cwd=root, folder=root, timeout=0.01)
            self.assertIn("parent running", str(failure.exception))
            ready.unlink()
            self.assertEqual([], list(root.iterdir()))

    def test_timeout_kills_owned_tree_and_names_command_even_when_cleanup_fails(self):
        for cleanup_error in (None, RuntimeError("tree termination not confirmed")):
            with self.subTest(cleanup_error=cleanup_error), tempfile.TemporaryDirectory() as temporary:
                root = Path(temporary)
                command = ["dotnet", "build", "project with spaces.csproj"]
                process = MagicMock()
                process.wait.side_effect = subprocess.TimeoutExpired(command, 30)

                def start(_command, **options):
                    options["stdout"].write(b"last output")
                    options["stderr"].write(b"last error")
                    return process

                with (
                    patch.object(verify, "start_owned_process", side_effect=start),
                    patch.object(verify, "terminate_process_tree", side_effect=cleanup_error) as terminate,
                    patch.object(verify, "unregister_active_process") as unregister,
                    self.assertRaises(AssertionError) as failure,
                ):
                    run_command(command, cwd=root, folder=root, timeout=30)
                self.assertIn(subprocess.list2cmdline(command), str(failure.exception))
                self.assertIn("Command timed out after 30s", str(failure.exception))
                self.assertIn("last output", str(failure.exception))
                self.assertIn("last error", str(failure.exception))
                if cleanup_error:
                    self.assertIn(str(cleanup_error), str(failure.exception))
                terminate.assert_called_once_with(process)
                unregister.assert_called_once_with(process)
                process.communicate.assert_not_called()

    def test_unconfirmed_job_cleanup_preserves_failure_diagnostics_and_capture_files(self):
        command = ["mock-sdk", "build", "project with spaces.csproj"]
        for wait_error, returncode in (
            (subprocess.TimeoutExpired(command, 30), None),
            (OSError("wait failed"), None),
            (None, 0),
            (None, 17),
        ):
            for query_fails in (False, True):
                with (self.subTest(wait_error=wait_error, returncode=returncode,
                                   query_fails=query_fails),
                      tempfile.TemporaryDirectory() as temporary):
                    root = Path(temporary)
                    process = MagicMock()
                    process.wait.side_effect = wait_error
                    process.wait.return_value = returncode
                    kernel32 = MagicMock()
                    job = verify.WindowsKillOnCloseJob(123)
                    boundary = verify.ProcessTerminationBoundary(windows_job=job)

                    def query(_handle, _kind, information, _size, _returned):
                        if query_fails:
                            raise OSError("job query failed")
                        information._obj.ActiveProcesses = 2
                        return True

                    def start(_command, **options):
                        options["stdout"].write(b"last output")
                        options["stderr"].write(b"last error")
                        return process

                    kernel32.QueryInformationJobObject.side_effect = query
                    expected_error = OSError if isinstance(wait_error, OSError) else AssertionError
                    with (
                        patch.object(verify, "start_owned_process", side_effect=start),
                        patch.object(verify, "terminate_process_tree",
                                     side_effect=RuntimeError("tree termination not confirmed")) as terminate,
                        patch.object(verify, "ACTIVE_PROCESSES", {process}),
                        patch.dict(verify.PROCESS_TERMINATION_BOUNDARIES, {process: boundary}, clear=True),
                        patch.object(job, "_kernel32", return_value=kernel32),
                        patch.object(verify, "monotonic", side_effect=[
                            0, verify.PROCESS_TERMINATION_TIMEOUT_SECONDS,
                        ]),
                        self.assertRaises(expected_error) as failure,
                    ):
                        run_command(command, cwd=root, folder=root, timeout=30)

                    diagnostics = "\n".join([
                        str(failure.exception), *getattr(failure.exception, "__notes__", []),
                    ])
                    self.assertIn(subprocess.list2cmdline(command), diagnostics)
                    self.assertIn("last output", diagnostics)
                    self.assertIn("last error", diagnostics)
                    self.assertIn("job query failed" if query_fails else "2 active process", diagnostics)
                    if wait_error is not None:
                        terminate.assert_called_once_with(process)
                        self.assertIn("tree termination not confirmed", diagnostics)
                        if isinstance(wait_error, subprocess.TimeoutExpired):
                            self.assertIn("Command timed out after 30s", diagnostics)
                            self.assertIs(wait_error, failure.exception.__cause__)
                        else:
                            self.assertIs(wait_error, failure.exception)
                    else:
                        terminate.assert_not_called()
                        self.assertIn(f"exit code {returncode}", diagnostics)
                    kernel32.CloseHandle.assert_called_once()
                    process.communicate.assert_not_called()


class CatalogOutputLifecycleTests(unittest.TestCase):
    """Real SDK graph, offline restored closure, and isolated reviewed inputs."""

    def test_shared_output_overrides_fail_before_destructive_invalidation(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            expected = root / "obj/Debug/net10.0/mp"
            normal_output = root / "bin/Debug/net10.0"
            shared = root / "shared"
            for override in ("OutDir", "BuiltInProfileMaterializedRoot"):
                with self.subTest(override=override):
                    pack = shared / ("profiles/built-in/prebuilt-profile-catalog.pack" if override == "OutDir"
                                     else "prebuilt-profile-catalog.pack")
                    pack.parent.mkdir(parents=True, exist_ok=True)
                    pack.write_bytes(b"other configuration owns this pack")
                    driver = root / "driver.proj"
                    target = ROOT / "eng/prebuilt-profile-catalog/NvtFwCombiner.PrebuiltProfileCatalog.targets"
                    driver.write_text(f'''<Project><PropertyGroup>
<IntermediateOutputPath>{escape(str(root / 'obj'))}/</IntermediateOutputPath>
<_NfcExpectedMaterializedRoot>{escape(str(expected))}</_NfcExpectedMaterializedRoot>
<BuiltInProfileMaterializedRoot>{escape(str(expected))}</BuiltInProfileMaterializedRoot>
<OutputPath>{escape(str(normal_output))}/</OutputPath><OutDir>{escape(str(normal_output))}/</OutDir>
</PropertyGroup><Import Project="{escape(str(target))}" />
<Target Name="PrepareForBuild" /></Project>''', encoding="utf-8")
                    result = run_command(["dotnet", "msbuild", str(driver), "-t:PrepareForBuild", "-nologo",
                                          f"-p:{override}={shared}/"], cwd=ROOT, folder=root, timeout=30)
                    self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
                    self.assertIn("configuration/TFM/RID", result.stdout)
                    self.assertEqual(b"other configuration owns this pack", pack.read_bytes())

    def test_clean_incremental_and_failed_generation_never_copy_a_stale_pack(self):
        # Keep the unique eight-character suffix; the verifier owns the parent.
        with tempfile.TemporaryDirectory(prefix="") as temp:
            root = Path(temp)
            for directory in ("src", "eng", "profiles", "scripts", "docs/contracts", "docs/user-scripts"):
                shutil.copytree(ROOT / directory, root / directory,
                                ignore=shutil.ignore_patterns("bin", "obj", "AGENTS.md"))
            for name in ("Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props",
                         "global.json", "VERSION", ".editorconfig"):
                shutil.copy2(ROOT / name, root / name)
            project = root / "src/NvtFwCombiner.Bootstrap/NvtFwCombiner.Bootstrap.csproj"
            desktop = root / "src/NvtFwCombiner.Desktop/NvtFwCombiner.Desktop.csproj"
            cache = Path(os.environ.get("NUGET_PACKAGES", str(Path.home() / ".nuget/packages")))
            # A CI test job has no package cache; locked restore then uses the configured feeds.
            sources = ["--source", str(cache)] if cache.is_dir() else []

            def run(*args, timeout=SDK_STEP_TIMEOUT_SECONDS):
                return run_command(["dotnet", *map(str, args)], cwd=root, folder=root, timeout=timeout)

            # The copied tree has no NuGet.config, and this job restores nothing first.
            fetched = run_command(
                [sys.executable, "-B", str(ROOT / "scripts/fetch_core_packages.py"),
                 "--manifest", str(ROOT / "core-packages.json")], cwd=ROOT, folder=root,
                timeout=CORE_PACKAGE_FETCH_TIMEOUT_SECONDS)
            self.assertEqual(0, fetched.returncode, fetched.stdout + fetched.stderr)
            core = f"-p:RestoreAdditionalProjectSources={ROOT / 'artifacts/core-packages'}"

            # Restore the tested Desktop graph once, including Bootstrap's build-only tool.
            # Directory.Build.props supplies each project's locked RID projection during restore.
            restored = run("restore", desktop, "--locked-mode", *sources, core, "-p:NuGetAudit=false")
            self.assertEqual(0, restored.returncode, restored.stdout + restored.stderr)
            pack = project.parent / "bin/Debug/net10.0/profiles/built-in/prebuilt-profile-catalog.pack"
            for attempt in range(2):
                built = run("build", project, "--no-restore", "-nologo")
                self.assertEqual(0, built.returncode, built.stdout + built.stderr)
                for dependency in ("Domain", "Platform", "Contracts", "Application", "Profiles", "Infrastructure"):
                    self.assertEqual(1, built.stdout.count(f"NvtFwCombiner.{dependency} -> "),
                                     f"duplicate build instance for {dependency}:\n{built.stdout}")
                self.assertTrue(pack.is_file(), f"attempt {attempt}: missing exact pack Content")
                self.assertEqual(b"NFCPBCAT", pack.read_bytes()[:8])
                if attempt == 0:
                    first = pack.read_bytes()
                    pack.write_bytes(b"stale output must be regenerated")
                else:
                    self.assertEqual(first, pack.read_bytes())
            output = project.parent / "bin/Debug/net10.0"
            self.assertFalse(list(output.glob("*PrebuiltProfileCatalogGenerator*")))
            deps = (output / "NvtFwCombiner.Bootstrap.deps.json").read_text(encoding="utf-8")
            self.assertNotIn("PrebuiltProfileCatalogGenerator", deps)
            tool_output = root / "eng/prebuilt-profile-catalog/bin/Debug/net10.0"
            admission_dll = "NvtFwCombiner.Infrastructure.dll"
            previous_assembly = (tool_output / admission_dll).read_bytes()
            admission_source = root / "src/NvtFwCombiner.Infrastructure/Bundles/PrebuiltProfileCatalogCodec.cs"
            admission_source.write_bytes(admission_source.read_bytes() + b"\n// Build closure invalidation probe.\n")
            # One Desktop build proves both closure invalidation and exact host/tool agreement.
            host_built = run("build", desktop, "--no-restore", "-nologo")
            self.assertEqual(0, host_built.returncode, host_built.stdout + host_built.stderr)
            self.assertNotEqual(previous_assembly, (tool_output / admission_dll).read_bytes())
            host_output = desktop.parent / "bin/Debug/net10.0"
            self.assertFalse(list(host_output.glob("*PrebuiltProfileCatalogGenerator*")))
            for assembly in tool_output.glob("*.dll"):
                if "PrebuiltProfileCatalogGenerator" not in assembly.name:
                    self.assertEqual(assembly.read_bytes(), (host_output / assembly.name).read_bytes(), assembly.name)
            self.assertEqual(first, pack.read_bytes())
            header_length = int.from_bytes(first[8:12], "little")
            header = json.loads(first[12:12 + header_length])
            staged_index = (output / "profiles/built-in/package-trust-index.json").read_bytes()
            self.assertEqual(hashlib.sha256(staged_index).hexdigest(), header["trustIndex"]["sha256"])
            # An unlisted input must rerun actual runtime admission, even after a green build.
            index = json.loads((root / "profiles/built-in/package-trust-index.json").read_bytes())
            extra = root / "profiles/built-in" / index["bundles"][0]["bundleDirectory"] / "extra.json"
            extra.write_text("{}", encoding="utf-8")
            failed = run("build", project, "--no-restore", "-nologo")
            self.assertNotEqual(0, failed.returncode, failed.stdout + failed.stderr)
            self.assertFalse(pack.exists(), "failed admission retained a copyable old pack")
            self.assertFalse(list((project.parent / "obj").rglob("*.pack")))
            extra.unlink()
            schema = root / "docs/contracts" / index["bundles"][0]["materialization"]["compositionProfileSchemaFile"]
            profile = next((root / "profiles/built-in" / index["bundles"][0]["bundleDirectory"] / "profiles").glob("*.json"))
            for changed, delete in ((schema, False), (profile, True)):
                successful = run("build", project, "--no-restore", "-nologo")
                self.assertEqual(0, successful.returncode, successful.stdout + successful.stderr)
                original = changed.read_bytes()
                if delete:
                    changed.unlink()
                else:
                    changed.write_bytes(original + b" ")
                failed = run("build", project, "--no-restore", "-nologo")
                self.assertNotEqual(0, failed.returncode, failed.stdout + failed.stderr)
                self.assertFalse(pack.exists())
                self.assertFalse(list((project.parent / "obj").rglob("*.pack")))
                changed.write_bytes(original)
            # Inject process failure/timeout in the isolated tool, keeping the same production MSBuild task.
            tool_program = root / "eng/prebuilt-profile-catalog/Program.cs"
            original_program = tool_program.read_bytes()
            targets = root / "eng/prebuilt-profile-catalog/NvtFwCombiner.PrebuiltProfileCatalog.targets"
            original_targets = targets.read_bytes()
            for fault in (b"return 17;\n", b"Thread.Sleep(Timeout.Infinite);\n"):
                tool_program.write_bytes(fault)
                targets.write_bytes(original_targets.replace(b'Timeout="60000"', b'Timeout="1000"'))
                failed = run("build", project, "--no-restore", "-nologo")
                self.assertNotEqual(0, failed.returncode, failed.stdout + failed.stderr)
                self.assertIn("MSB", failed.stdout)
                self.assertFalse(pack.exists())
                self.assertFalse(list((project.parent / "obj").rglob("*.pack")))
            tool_program.write_bytes(original_program)
            targets.write_bytes(original_targets)
            # Publish uses the actual Desktop graph and the same executable-only flags as packaging.
            restored = run("restore", desktop, "-r", "win-x64", *sources,
                           "-p:NuGetAudit=false", "-p:PublishReadyToRun=true")
            self.assertEqual(0, restored.returncode, restored.stdout + restored.stderr)
            published = root / "published"
            # The ReadyToRun composite publish is the slowest step; SDK_STEP_TIMEOUT_SECONDS covers a loaded hosted runner.
            result = run("publish", desktop, "-c", "Release", "-r", "win-x64", "--no-restore",
                         "--self-contained", "true", "-o", published,
                         "-p:PublishSingleFile=true", "-p:EnableCompressionInSingleFile=true",
                         "-p:PublishReadyToRun=true", "-p:PublishReadyToRunComposite=true")
            self.assertEqual(0, result.returncode, result.stdout + result.stderr)
            for dependency in ("Domain", "Platform", "Contracts", "Application", "Profiles", "Infrastructure"):
                self.assertEqual(1, result.stdout.count(f"NvtFwCombiner.{dependency} -> "),
                                 f"duplicate publish build instance for {dependency}:\n{result.stdout}")
            packs = list(published.rglob("*.pack"))
            self.assertEqual([published / "profiles/built-in/prebuilt-profile-catalog.pack"], packs)
            self.assertEqual(first, packs[0].read_bytes())
            self.assertEqual(staged_index, (published / "profiles/built-in/package-trust-index.json").read_bytes())
            self.assertFalse(list(published.rglob("*PrebuiltProfileCatalogGenerator*")))
            self.assertTrue((published / "NvtFwCombiner.Desktop.exe").is_file())


class AdmissionBuildTests(unittest.TestCase):
    def invoke_task(self, index: Path, source: Path, identity: bool = False) -> tuple[subprocess.CompletedProcess, list[str]]:
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            driver = root / "driver.proj"
            output = root / "bundles.txt"
            identity_outputs = ('<Output TaskParameter="TrustIndexSha256" PropertyName="IndexHash" />'
                                '<Output TaskParameter="ManifestSetSha256" PropertyName="ManifestHash" />') if identity else ""
            identity_lines = ";$(IndexHash);$(ManifestHash)" if identity else ""
            driver.write_text(f'''<Project>
<Import Project="{escape(str(TARGET))}" />
<Target Name="Probe">
<LoadProfileBundleTrustIndex TrustIndexPath="{escape(str(index))}"
 TrustIndexSchemaPath="{escape(str(ROOT / 'docs/contracts/profile-bundle-package-trust-index-v1.schema.json'))}"
 BuiltInProfileSourceRoot="{escape(str(source))}"
 ProfileContractRoot="{escape(str(ROOT / 'docs/contracts'))}">
<Output TaskParameter="Bundles" ItemName="Bundle" />{identity_outputs}
</LoadProfileBundleTrustIndex>
<WriteLinesToFile File="{escape(str(output))}" Lines="@(Bundle->'%(Identity)|%(HasCompositionProfileSchema)|%(HasFirmwareFamilySchema)|%(CanonicalFirmwareFamilySource)|%(CanonicalFirmwareFamilyDestination)'){identity_lines}" Overwrite="true" />
</Target></Project>''', encoding="utf-8")
            result = run_command(["dotnet", "msbuild", str(driver), "-t:Probe", "-nologo"],
                                 cwd=ROOT, folder=root, timeout=90)
            return result, output.read_text(encoding="utf-8-sig").splitlines() if output.exists() else []

    def test_existing_materializer_enumerates_all_reviewed_bundles_and_metadata(self):
        source = ROOT / "profiles/built-in"
        result, lines = self.invoke_task(source / "package-trust-index.json", source)
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        index = json.loads((source / "package-trust-index.json").read_text(encoding="utf-8"))
        expected = []
        for bundle in index["bundles"]:
            manifest = json.loads((source / bundle["bundleDirectory"] / "profile-bundle.json").read_text(encoding="utf-8"))
            paths = {entry["path"] for entry in manifest["entries"]}
            canonical = bundle["materialization"].get("canonicalFirmwareFamily", {})
            expected.append("|".join([bundle["bundleDirectory"],
                str("schemas/composition-profile-v2.schema.json" in paths).lower(),
                str("schemas/firmware-family-v1.schema.json" in paths).lower(),
                canonical.get("source", ""), canonical.get("destination", "")]))
        self.assertEqual(sorted(expected), sorted(lines))

    def test_existing_materializer_rejects_duplicate_index_property(self):
        with tempfile.TemporaryDirectory() as temp:
            source = ROOT / "profiles/built-in"
            index = Path(temp) / "index.json"
            original = (source / "package-trust-index.json").read_text(encoding="utf-8")
            index.write_text(original.replace("{", '{"schemaVersion":"1.0",', 1), encoding="utf-8")
            result, lines = self.invoke_task(index, source)
            self.assertNotEqual(0, result.returncode)
            self.assertEqual([], lines)
            self.assertIn("schemaVersion", result.stdout)

    def test_build_task_exact_capture_digests_equal_independent_calculation(self):
        source = ROOT / "profiles/built-in"
        result, lines = self.invoke_task(source / "package-trust-index.json", source, identity=True)
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        index = (source / "package-trust-index.json").read_bytes()
        manifests = [{"bundleDirectory": b["bundleDirectory"], "manifestSha256": hashlib.sha256(
            (source / b["bundleDirectory"] / "profile-bundle.json").read_bytes()).hexdigest()}
            for b in sorted(json.loads(index)["bundles"], key=lambda b: b["bundleDirectory"])]
        self.assertEqual([hashlib.sha256(index).hexdigest(), hashlib.sha256(
            json.dumps(manifests, separators=(",", ":")).encode()).hexdigest()], lines[-2:])

    def test_task_identity_detects_exact_bytes_and_sorts_manifest_set(self):
        with tempfile.TemporaryDirectory() as temp:
            source = Path(temp) / "built-in"
            shutil.copytree(ROOT / "profiles/built-in", source)
            index = source / "package-trust-index.json"
            result, baseline = self.invoke_task(index, source, identity=True)
            self.assertEqual(0, result.returncode, result.stdout)
            index.write_bytes(index.read_bytes() + b" ")
            result, whitespace = self.invoke_task(index, source, identity=True)
            self.assertEqual(0, result.returncode, result.stdout)
            self.assertNotEqual(baseline[-2], whitespace[-2])
            self.assertEqual(baseline[-1], whitespace[-1])
            document = json.loads(index.read_bytes())
            document["bundles"].reverse()
            index.write_text(json.dumps(document), encoding="utf-8")
            result, reordered = self.invoke_task(index, source, identity=True)
            self.assertEqual(0, result.returncode, result.stdout)
            self.assertEqual(baseline[-1], reordered[-1])
            manifest = source / document["bundles"][0]["bundleDirectory"] / "profile-bundle.json"
            manifest.write_bytes(manifest.read_bytes() + b" ")
            result, changed = self.invoke_task(index, source, identity=True)
            self.assertEqual(0, result.returncode, result.stdout)
            self.assertEqual(reordered[-2], changed[-2])
            self.assertNotEqual(reordered[-1], changed[-1])
            removed = document["bundles"].pop(0)
            index.write_text(json.dumps(document), encoding="utf-8")
            result, subset = self.invoke_task(index, source, identity=True)
            self.assertEqual(0, result.returncode, result.stdout)
            self.assertNotEqual(changed[-1], subset[-1])
            document["bundles"].append(removed)
            index.write_text(json.dumps(document), encoding="utf-8")
            result, restored = self.invoke_task(index, source, identity=True)
            self.assertEqual(0, result.returncode, result.stdout)
            self.assertEqual(changed[-1], restored[-1])


if __name__ == "__main__":
    unittest.main()
