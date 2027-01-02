#!/usr/bin/env python3
"""Check built Agents packages with fully explicit, scan-discoverable compiler commands."""
from __future__ import annotations

from concurrent.futures import ThreadPoolExecutor
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys

from consumer_package_validation import (consumer_receipt, enforce_asset_policy, prepare_consumer,
    validate_consumer_assets, check_hook_prerequisites, prepare_hook_observer,
    hook_observation_env, immutable_package_inputs, hook_observation)
from nuget_package_validation import validate_directory
from release_package_integrity import expected_archives
from release_package_inventory import load_packages

ROOT = Path(__file__).resolve().parents[1]
SCRATCH = ROOT / "artifacts/cicd-agents-package-check"
EXPECTED_PROJECTS = {
    "Hexalith.Agents": "src/Hexalith.Agents/Hexalith.Agents.csproj",
    "Hexalith.Agents.Client": "src/Hexalith.Agents.Client/Hexalith.Agents.Client.csproj",
    "Hexalith.Agents.Contracts": "src/Hexalith.Agents.Contracts/Hexalith.Agents.Contracts.csproj",
    "Hexalith.Agents.EventStore": "src/Hexalith.Agents.EventStore/Hexalith.Agents.EventStore.csproj",
    "Hexalith.Agents.Testing": "src/Hexalith.Agents.Testing/Hexalith.Agents.Testing.csproj",
    "Hexalith.Agents.UI": "src/Hexalith.Agents.UI/Hexalith.Agents.UI.csproj",
}


def _max_workers(tasks: int = 7) -> int:
    return min(tasks, os.cpu_count() or 4)


def pack_built_packages() -> None:
    """Pack the fixed public inventory once, with no module restore or compilation."""
    commands = [
        [
            "dotnet", "pack", "src/Hexalith.Agents/Hexalith.Agents.csproj", "--no-build", "--no-restore", "--configuration", "Release",
            "--output", "artifacts/cicd-agents-package-check/packages", "-p:Version=0.0.0-ci-check",
            "-p:PackageVersion=0.0.0-ci-check", "-p:UseHexalithProjectReferences=false", "/m:1", "/nr:false",
        ],
        [
            "dotnet", "pack", "src/Hexalith.Agents.Client/Hexalith.Agents.Client.csproj", "--no-build", "--no-restore", "--configuration", "Release",
            "--output", "artifacts/cicd-agents-package-check/packages", "-p:Version=0.0.0-ci-check",
            "-p:PackageVersion=0.0.0-ci-check", "-p:UseHexalithProjectReferences=false", "/m:1", "/nr:false",
        ],
        [
            "dotnet", "pack", "src/Hexalith.Agents.Contracts/Hexalith.Agents.Contracts.csproj", "--no-build", "--no-restore", "--configuration", "Release",
            "--output", "artifacts/cicd-agents-package-check/packages", "-p:Version=0.0.0-ci-check",
            "-p:PackageVersion=0.0.0-ci-check", "-p:UseHexalithProjectReferences=false", "/m:1", "/nr:false",
        ],
        [
            "dotnet", "pack", "src/Hexalith.Agents.EventStore/Hexalith.Agents.EventStore.csproj", "--no-build", "--no-restore", "--configuration", "Release",
            "--output", "artifacts/cicd-agents-package-check/packages", "-p:Version=0.0.0-ci-check",
            "-p:PackageVersion=0.0.0-ci-check", "-p:UseHexalithProjectReferences=false", "/m:1", "/nr:false",
        ],
        [
            "dotnet", "pack", "src/Hexalith.Agents.Testing/Hexalith.Agents.Testing.csproj", "--no-build", "--no-restore", "--configuration", "Release",
            "--output", "artifacts/cicd-agents-package-check/packages", "-p:Version=0.0.0-ci-check",
            "-p:PackageVersion=0.0.0-ci-check", "-p:UseHexalithProjectReferences=false", "/m:1", "/nr:false",
        ],
        [
            "dotnet", "pack", "src/Hexalith.Agents.UI/Hexalith.Agents.UI.csproj", "--no-build", "--no-restore", "--configuration", "Release",
            "--output", "artifacts/cicd-agents-package-check/packages", "-p:Version=0.0.0-ci-check",
            "-p:PackageVersion=0.0.0-ci-check", "-p:UseHexalithProjectReferences=false", "/m:1", "/nr:false",
        ],
    ]
    with ThreadPoolExecutor(max_workers=_max_workers(len(commands))) as executor:
        futures = [executor.submit(subprocess.run, command, cwd=".", check=True) for command in commands]
        for future in futures:
            future.result()


def check_consumer(
    consumer: Path | None = None,
    *,
    prebuilt_observer: Path | None = None,
    nuget_http_cache: Path | None = None,
    probe_ptrace: bool = True,
) -> dict:
    """Observe the scratch consumer with literal, scan-discoverable compiler/tool commands."""
    target = consumer or (SCRATCH / "consumer")
    if probe_ptrace:
        (target / "obj").mkdir(parents=True, exist_ok=True)
        subprocess.run([
            "strace", "--kill-on-exit", "-f", "-q", "-e", "trace=process",
            "-o", str(target / "obj/ptrace-probe.log"), "/bin/true",
        ], cwd=".", check=True)
    if prebuilt_observer is None:
        prepare_hook_observer(target)
        subprocess.run([
            "dotnet", "build", str(target / "obj/load-observer/Observer.csproj"),
            "-c", "Release", "-p:UseSharedCompilation=false", "/m:1", "/nr:false",
        ], cwd=".", check=True)
        observer_dll = target / "obj/load-observer/bin/Release/net11.0/Observer.dll"
    else:
        observer_dll = target / "obj/load-observer/bin/Release/net11.0/Observer.dll"
        observer_dll.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(prebuilt_observer, observer_dll)
    restore_command = [
        "dotnet", "restore", str(target / "PackageConsumer.csproj"),
        "--configfile", str(target / "NuGet.config"),
        "--packages", str(target / "packages"),
    ]
    restore_env = dict(os.environ)
    if nuget_http_cache is not None:
        # Run-scoped empty HTTP cache created and deleted by main(): avoids host
        # cache leakage while sharing fresh nuget.org responses across the 7 consumers.
        restore_env["NUGET_HTTP_CACHE_PATH"] = str(nuget_http_cache.resolve())
    else:
        restore_command.append("--no-cache")
    restore_command.extend(["--force-evaluate", "/m:1", "/nr:false"])
    subprocess.run(restore_command, cwd=".", env=restore_env, check=True)
    env = hook_observation_env(target, observer_dll)
    with immutable_package_inputs(target / "packages"):
        subprocess.run([
            "strace", "--kill-on-exit", "-ff", "-q", "-e", "trace=process",
            "-o", str(target / "obj/assembly-loads/process-preprocess"),
            "-E", "LD_DEBUG=files",
            "dotnet", "msbuild", str(target / "PackageConsumer.csproj"),
            "-nologo", f"-preprocess:{target / 'imports.xml'}",
            "-p:Configuration=Release", "-p:UseSharedCompilation=false", "/m:1", "/nr:false",
        ], cwd=".", env=env, check=True)
        evaluated = subprocess.run([
            "strace", "--kill-on-exit", "-ff", "-q", "-e", "trace=process",
            "-o", str(target / "obj/assembly-loads/process-build"),
            "-E", "LD_DEBUG=files",
            "dotnet", "msbuild", str(target / "PackageConsumer.csproj"),
            "-nologo", "-target:Build", "-verbosity:quiet", "-getItem:Analyzer",
            "-p:Configuration=Release", "-p:UseSharedCompilation=false", "/m:1", "/nr:false",
        ], cwd=".", env=env, check=True, capture_output=True, text=True)
    return hook_observation(target, evaluated.stdout, observer_dll)


def main() -> int:
    if Path.cwd().resolve() != ROOT:
        raise ValueError("Run the package hook from the Agents repository root.")
    actual = {package.package_id: package.project.relative_to(ROOT).as_posix() for package in load_packages()}
    if actual != EXPECTED_PROJECTS:
        raise ValueError("release manifest disagrees with the six supported package commands")
    if SCRATCH.is_symlink() or not SCRATCH.resolve().is_relative_to(ROOT):
        raise ValueError("refusing a symlink or escaping package-check scratch directory")
    # This reserved ignored directory belongs exclusively to this checker. Both
    # stale scratch and every successful/failing invocation are cleaned here.
    if SCRATCH.exists():
        shutil.rmtree(SCRATCH)
    SCRATCH.mkdir(parents=True)
    try:
        check_hook_prerequisites()
        feed = SCRATCH / "packages"
        feed.mkdir()
        pack_built_packages()
        metadata, version = validate_directory(feed)
        if version != "0.0.0-ci-check":
            raise ValueError("unexpected check-package version")
        identities = sorted((package.package_id, package.version) for package in metadata)
        expected_archives(feed, tuple(identity for identity, _ in identities), version)
        # Probe ptrace and compile the managed load observer once per run instead of
        # repeating identical setup across all seven isolated consumers.
        subprocess.run([
            "strace", "--kill-on-exit", "-f", "-q", "-e", "trace=process",
            "-o", str(SCRATCH / "ptrace-probe.log"), "/bin/true",
        ], cwd=".", check=True)
        observer_host = SCRATCH / "observer-host"
        observer_host.mkdir(parents=True, exist_ok=True)
        (observer_host / "Directory.Build.props").write_text("<Project />\n", encoding="utf-8")
        (observer_host / "Directory.Build.targets").write_text("<Project />\n", encoding="utf-8")
        (observer_host / "Directory.Packages.props").write_text("<Project />\n", encoding="utf-8")
        (observer_host / ".editorconfig").write_text("root = true\n", encoding="utf-8")
        shutil.copyfile(ROOT / "global.json", observer_host / "global.json")
        prepare_hook_observer(observer_host)
        subprocess.run([
            "dotnet", "build", str(observer_host / "obj/load-observer/Observer.csproj"),
            "-c", "Release", "-p:UseSharedCompilation=false", "/m:1", "/nr:false",
        ], cwd=".", check=True)
        prebuilt_observer = (observer_host / "obj/load-observer/bin/Release/net11.0/Observer.dll").resolve()
        http_cache = SCRATCH / "http-cache"
        http_cache.mkdir()
        selections = [(identity[0], [identity]) for identity in identities] + [("combined", identities)]
        # Schedule the heaviest consumers (combined, UI, EventStore, Testing) first so
        # long tails overlap with the lighter packages on 4-vCPU CI runners while
        # preserving deterministic receipt order.
        priority = {
            "combined": 0,
            "Hexalith.Agents.UI": 1,
            "Hexalith.Agents.EventStore": 2,
            "Hexalith.Agents.Testing": 3,
            "Hexalith.Agents": 4,
            "Hexalith.Agents.Client": 5,
            "Hexalith.Agents.Contracts": 6,
        }
        scheduled = sorted(enumerate(selections), key=lambda item: (priority.get(item[1][0], 99), item[0]))

        def run_isolated_consumer(label: str, selection: list[tuple[str, str]]) -> dict:
            consumer = SCRATCH / "consumers" / label
            prepare_consumer(consumer, feed, selection, identities)
            observation = check_consumer(
                consumer,
                prebuilt_observer=prebuilt_observer,
                nuget_http_cache=http_cache,
                probe_ptrace=False,
            )
            validate_consumer_assets(consumer, feed, selection, identities)
            return consumer_receipt(consumer, label, observation, include_available=False)

        receipts: list[dict | None] = [None] * len(selections)
        with ThreadPoolExecutor(max_workers=_max_workers(len(selections))) as executor:
            futures = [
                (index, executor.submit(run_isolated_consumer, label, selection))
                for index, (label, selection) in scheduled
            ]
            for index, future in futures:
                receipts[index] = future.result()
        enforce_asset_policy(receipts, json.loads((ROOT / "eng/consumer-executable-assets.json").read_text()), version)
        print("Validated six built packages and seven isolated package consumers.")
        return 0
    finally:
        shutil.rmtree(SCRATCH)


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        print(f"check-built-packages: {error}", file=sys.stderr)
        raise SystemExit(1)
