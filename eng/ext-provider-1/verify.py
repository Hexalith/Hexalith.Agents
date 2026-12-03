"""Fail-closed EXT-PROVIDER-1 owner qualification runner."""
from __future__ import annotations

import argparse
import datetime as dt
from decimal import Decimal
import hashlib
import json
import os
from pathlib import Path
import re
import secrets
import signal
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
SERVER_CLASS = "InferenceBureauHttpAdapterTests"
READINESS_CLASS = "InferenceBureauLocalReadinessFixtureTests"
READINESS = {
    "ready": ("Ready", "Callable", "None"),
    "degraded": ("Degraded", "Callable", "NonBlockingOperationalWarning"),
    "unknown": ("Blocked", "Blocked", "Indeterminate"),
    "missing": ("Blocked", "Blocked", "EntryMissing"),
    "stale": ("Blocked", "Blocked", "Stale"),
    "future": ("Blocked", "Blocked", "Stale"),
    "version": ("Blocked", "Blocked", "CapabilityVersionRegressed"),
    "disabled": ("Blocked", "Blocked", "Disabled"),
    "tenant": ("Blocked", "Blocked", "EntryMissing"),
    "secret": ("Blocked", "Blocked", "PlatformNotReady"),
    "pricing": ("Blocked", "Blocked", "PlatformNotReady"),
    "limits": ("Blocked", "Blocked", "PlatformNotReady"),
    "expired-grace": ("Blocked", "Blocked", "DataHandlingAcceptanceLapsed"),
    "declined": ("Blocked", "Blocked", "DataHandlingAcceptanceLapsed"),
    "currency": ("Blocked", "Blocked", "CurrencyMismatch"),
    "degraded-with-hard-failure": ("Blocked", "Blocked", "PlatformNotReady"),
}
LIVE_ATTEMPTS = {
    "fresh-first-dispatch": (1, "VerifiedSuccess", "FreshOutput", "Confirmed", "NoDecision"),
    "unchanged-replay": (0, "NotDispatched", "NoOutput", "Absent", "NoDecision"),
    "changed-descriptor": (0, "NotDispatched", "NoOutput", "Absent", "NoDecision"),
    "stale-dispatch": (0, "NotDispatched", "NoOutput", "Absent", "NoDecision"),
    "unauthorized-dispatch": (0, "NotDispatched", "NoOutput", "Absent", "NoDecision"),
    "cross-tenant-dispatch": (0, "NotDispatched", "NoOutput", "Absent", "NoDecision"),
    "lost-response": (1, "Indeterminate", "NoOutput", "Absent", "NoDecision"),
    "restart-recovery": (0, "VerifiedSuccess", "OutputUnavailable", "Confirmed", "NoDecision"),
    "concurrent-recovery": (0, "VerifiedSuccess", "OutputUnavailable", "Confirmed", "NoDecision"),
    "missing-lookup": (0, "Indeterminate", "NoOutput", "Absent", "NoDecision"),
    "ambiguous-lookup": (0, "Indeterminate", "NoOutput", "Absent", "NoDecision"),
    "malformed-lookup": (0, "Indeterminate", "NoOutput", "Absent", "NoDecision"),
    "in-progress-deadline": (0, "Indeterminate", "NoOutput", "Absent", "NoDecision"),
    "mismatched-receipt": (0, "Indeterminate", "NoOutput", "Absent", "NoDecision"),
    "foreign-tenant-lookup": (0, "Indeterminate", "NoOutput", "Absent", "NoDecision"),
    "post-idempotency-window-synthetic-policy-clock": (0, "Indeterminate", "NoOutput", "Absent", "NoDecision"),
}
HEX64 = r"[0-9a-f]{64}"
SAFE_ID = r"[a-zA-Z0-9][a-zA-Z0-9_.:-]{0,127}"
MAX_JSON = 1_048_576
UINT64_MAX = 2**64 - 1
INT32_MAX = 2**31 - 1
READINESS_FIELDS = (
    "operationalState", "callability", "reasonCode", "capabilityVersion", "currentDataHandlingVersion",
    "inForceDataHandlingVersion", "graceExpiresAt", "observedAt", "validUntil", "freshness",
)
RECEIPT_SCOPE = ("projectId", "environmentId", "submissionKeyId")


class Refused(Exception):
    """Contains a constant, non-sensitive reason safe for the owner console."""


def demand(condition, reason):
    if not condition:
        raise Refused(reason)


def is_text(value, pattern):
    return type(value) is str and re.fullmatch(pattern, value) is not None


def exact(value, *fields):
    return type(value) is dict and set(value) == set(fields)


def strict_json(data):
    def pairs(fields):
        value = dict(fields)
        demand(len(value) == len(fields), "Duplicate JSON fields.")
        return value

    def reject_constant(_):
        raise Refused("Non-finite JSON value.")

    return json.loads(data, object_pairs_hook=pairs, parse_constant=reject_constant)


def read_bounded(path, limit=MAX_JSON):
    demand(path.is_file(), "Missing required file.")
    with path.open("rb") as stream:
        data = stream.read(limit + 1)
    demand(0 < len(data) <= limit, "Required file is empty or too large.")
    return data


def git(*parameters, root=None):
    return subprocess.check_output(["git", "-C", str(ROOT if root is None else root), "-c", "core.fsmonitor=false", *parameters],
                                   stderr=subprocess.DEVNULL, timeout=30)


def require_clean(commit):
    def exact_checkout(path, expected):
        demand(git("rev-parse", "HEAD", root=path).decode("ascii").strip() == expected,
               "Agents or a direct dependency is not at the accepted revision.")
        entries = git("ls-files", "-v", "-z", root=path).split(b"\0")
        # H is an ordinary tracked entry. Skip-worktree (S) and assume-unchanged (lowercase) hide edits.
        demand(all(entry.startswith(b"H ") for entry in entries if entry), "Hidden tracked index flags invalidate the exact target.")
        demand(not git("status", "--porcelain=v1", "--untracked-files=all", "--ignore-submodules=none",
                       "--ignored=matching", root=path), "Live qualification requires a clean checkout without local build inputs.")

    exact_checkout(ROOT, commit)
    submodules = git("-c", "submodule.recurse=false", "submodule", "status").splitlines()
    demand(submodules and all(line.startswith(b" ") for line in submodules), "Agents direct dependency pins are not exact.")
    gitlinks = []
    for line in git("ls-tree", "-z", "HEAD", "references/").split(b"\0"):
        if line.startswith(b"160000 commit "):
            header, relative = line.split(b"\t", 1)
            path = ROOT / os.fsdecode(relative)
            demand(path.resolve() == path and path.is_relative_to(ROOT / "references"),
                   "A direct dependency path is not a clean local checkout.")
            gitlinks.append((path, header.split()[2].decode("ascii")))
    demand(len(gitlinks) == len(submodules), "Every root-declared direct dependency must be pinned.")
    for path, pin in gitlinks:
        exact_checkout(path, pin)


def utcnow():
    return dt.datetime.now(dt.timezone.utc)


def timestamp(value):
    demand(is_text(value, r"\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d{1,6})?Z"), "Invalid UTC evidence timestamp.")
    return dt.datetime.fromisoformat(value)


def snapshot(spec, manifest_path, scratch, name, limit):
    demand(exact(spec, "path", "sha256") and is_text(spec["sha256"], HEX64) and type(spec["path"]) is str,
           "Missing exact independently supplied artifact pin.")
    demand(not Path(spec["path"]).is_absolute(), "Pinned artifact paths must be relative to the manifest.")
    artifact = (manifest_path.parent / spec["path"]).resolve()
    demand(artifact.is_relative_to(manifest_path.parent) and not artifact.is_relative_to(ROOT),
           "Pinned owner inputs must be outside Agents and inside the manifest directory.")
    data = read_bounded(artifact, limit)
    demand(hashlib.sha256(data).hexdigest() == spec["sha256"], "Pinned owner artifact digest mismatch.")
    target = scratch / name
    target.write_bytes(data)
    return target


def check_manifest(args, scratch):
    # The acceptance digest is supplied independently by the Agents Runtime Maintainer, not read from this manifest.
    demand(args.manifest and is_text(args.accepted_sha256, HEX64), "Live refused before transport. Missing owner acceptance or manifest.")
    path = args.manifest.resolve()
    demand(not path.is_relative_to(ROOT), "Live owner manifest must be independent of the target checkout.")
    data = read_bounded(path)
    demand(hashlib.sha256(data).hexdigest() == args.accepted_sha256, "Live manifest is not the accepted owner artifact.")
    manifest = strict_json(data)
    demand(exact(manifest, "schema", "dependency", "purpose", "repository", "agentsCommit", "issuedAt", "expiresAt",
                 "contract", "runner", "observer", "preflight", "route", "tenants"),
           "Incomplete or unknown Live manifest fields.")
    demand(type(manifest["schema"]) is int and manifest["schema"] == 1 and manifest["dependency"] == "EXT-PROVIDER-1"
           and manifest["purpose"] == "AcceptedLiveQualification"
           and manifest["repository"] == "Hexalith/Hexalith.Agents"
           and is_text(manifest["agentsCommit"], r"[0-9a-f]{40}"), "Live target has not been accepted.")
    issued = timestamp(manifest["issuedAt"])
    expires = timestamp(manifest["expiresAt"])
    demand(issued <= utcnow() < expires, "Live acceptance is stale or outside its explicit validity window.")
    require_clean(manifest["agentsCommit"])

    contract = manifest["contract"]
    demand(exact(contract, "repository", "commit", "artifact")
           and is_text(contract["repository"], r"[a-zA-Z0-9_.-]+/[a-zA-Z0-9_.-]+")
           and is_text(contract["commit"], r"[0-9a-f]{40}"),
           "Missing the independently supplied public contract identity.")
    base_path = snapshot(contract["artifact"], path, scratch, "public-contract-baseline.json", MAX_JSON)
    baseline = strict_json(read_bounded(base_path))
    demand(exact(baseline, "kind", "repository", "commit", "readinessSchema", "preparedAttemptSchema")
           and baseline["kind"] == "AuthoritativeAgentsPublicContract"
           and baseline["repository"] == contract["repository"] and baseline["commit"] == contract["commit"]
           and type(baseline["readinessSchema"]) is dict
           and exact(baseline["readinessSchema"].get("properties"), *READINESS_FIELDS)
           and type(baseline["preparedAttemptSchema"]) is dict and bool(baseline["preparedAttemptSchema"]),
           "Pinned public baseline is missing, mismatched, or local-only.")
    runner = snapshot(manifest["runner"], path, scratch, "contract-runner.py", MAX_JSON)
    observer = snapshot(manifest["observer"], path, scratch, "independent-observer.py", MAX_JSON)
    demand(manifest["runner"]["sha256"] != manifest["observer"]["sha256"], "The receipt observer must be independent.")
    check_route(manifest["route"], manifest["tenants"])
    preflight = snapshot(manifest["preflight"], path, scratch, "independent-preflight.json", MAX_JSON)
    check_preflight(strict_json(read_bounded(preflight)), manifest["route"], manifest["tenants"], issued, expires)
    manifest_snapshot = scratch / "accepted-manifest.json"
    manifest_snapshot.write_bytes(data)
    return manifest, manifest_snapshot, base_path, preflight, runner, observer


def positive(value, ceiling=UINT64_MAX):
    return type(value) is int and 0 < value <= ceiling


def check_route(route, tenants):
    demand(exact(route, "model", "upstreamProvider", "endpoint", "maxApplicationAttempts", "allowModelFallback",
                 "mixedModel", "logContent", "requireZdr", "requireNoTraining", "retentionDays", "processingRegions",
                 "contractReferenceSha256", "capabilityVersion", "pricingVersion", "dataHandlingVersion",
                 "contextLimit", "maxOutputTokens", "requestByteLimit", "timeoutMilliseconds", "maxChargeUsd"),
           "Missing exact route, versions, limits, or data-handling setup.")
    demand(is_text(route["model"], SAFE_ID + "/" + SAFE_ID) and len(route["model"]) <= 128
           and not route["model"].lower().startswith("org/")
           and is_text(route["upstreamProvider"], SAFE_ID)
           and route["endpoint"] == "https://api.inferencebureau.com/v1/chat/completions"
           and type(route["maxApplicationAttempts"]) is int and route["maxApplicationAttempts"] == 1
           and all(route[k] is False for k in ("allowModelFallback", "mixedModel", "logContent"))
           and type(route["requireZdr"]) is bool and type(route["requireNoTraining"]) is bool
           and type(route["retentionDays"]) is int and 0 <= route["retentionDays"] <= INT32_MAX
           and (not route["requireZdr"] or route["retentionDays"] == 0)
           and type(route["processingRegions"]) is list and route["processingRegions"]
           and all(is_text(region, SAFE_ID) for region in route["processingRegions"])
           and is_text(route["contractReferenceSha256"], HEX64)
           and all(positive(route[k]) for k in ("capabilityVersion", "pricingVersion", "dataHandlingVersion"))
           and positive(route["contextLimit"], INT32_MAX)
           and positive(route["maxOutputTokens"], route["contextLimit"] - 1)
           and positive(route["requestByteLimit"], 1_048_576) and positive(route["timeoutMilliseconds"], 240_000)
           and is_text(route["maxChargeUsd"], r"(?:0|[1-9]\d*)(?:\.\d+)?") and len(route["maxChargeUsd"]) <= 25
           and Decimal(route["maxChargeUsd"]) > 0,
           "Live route does not enforce the pinned single-attempt, bounded configuration.")
    demand(type(tenants) is list and len(tenants) == 2, "Two independently isolated vendor teams are required.")
    for tenant in tenants:
        demand(exact(tenant, "tenantId", "teamId", "projectId", "environmentId", "submissionKeyId", "pricePlan",
                     "catalogVersion", "organizationDirectiveVersion", "projectDirectiveVersion",
                     "environmentDirectiveVersion", "keyDirectiveVersion", "acceptedDataHandlingVersion",
                     "submissionCredentialEnv", "observerCredentialEnv")
               and all(is_text(tenant[key], SAFE_ID) for key in
                       ("tenantId", "teamId", "projectId", "environmentId", "submissionKeyId", "pricePlan"))
               and all(positive(tenant[key]) for key in
                       ("catalogVersion", "organizationDirectiveVersion", "projectDirectiveVersion"))
               and all(tenant[key] is None or positive(tenant[key]) for key in
                       ("environmentDirectiveVersion", "keyDirectiveVersion"))
               and positive(tenant["acceptedDataHandlingVersion"])
               and tenant["acceptedDataHandlingVersion"] == route["dataHandlingVersion"],
               "Missing or mismatched tenant scope, acceptance or vendor version pins.")
        for key in ("submissionCredentialEnv", "observerCredentialEnv"):
            demand(is_text(tenant[key], r"EXT_PROVIDER_[A-Z0-9_]+") and bool(os.environ.get(tenant[key])),
                   "Live tenant credential provisioning is missing.")
    demand(all(tenants[0][key] != tenants[1][key] for key in ("tenantId", "teamId", "projectId", "submissionKeyId")),
           "Tenant fixtures must not share a vendor team or submission scope.")
    names = [tenant[key] for tenant in tenants for key in ("submissionCredentialEnv", "observerCredentialEnv")]
    demand(len(set(names)) == len({os.environ[name] for name in names}) == 4,
           "Each vendor tenant and receipt observer needs separate credentials.")


def receipt_route(route, tenant):
    return {
        "endpoint": "chat.completions", "model": route["model"], "provider": route["upstreamProvider"],
        "routingMode": "explicit", "pricePlan": tenant["pricePlan"], "catalogVersion": tenant["catalogVersion"],
        "requireZdr": route["requireZdr"], "requireNoTraining": route["requireNoTraining"],
        "organization": tenant["organizationDirectiveVersion"], "project": tenant["projectDirectiveVersion"],
        "environment": tenant["environmentDirectiveVersion"], "key": tenant["keyDirectiveVersion"],
    }


def check_preflight(proof, route, tenants, issued, expires):
    demand(exact(proof, "kind", "observedAt", "freezeStartsAt", "freezeExpiresAt", "freezeId", "teams")
           and proof["kind"] == "IndependentEffectiveDirectivesWithControlledFreeze"
           and is_text(proof["freezeId"], SAFE_ID) and exact(proof["teams"], *(tenant["teamId"] for tenant in tenants)),
           "Accepted independent route observation and controlled policy freeze are required.")
    demand(timestamp(proof["freezeStartsAt"]) <= timestamp(proof["observedAt"]) <= issued < expires
           <= timestamp(proof["freezeExpiresAt"]), "Independent route observation is not protected for the approval window.")
    for tenant in tenants:
        expected = {
            "scope": {key: tenant[key] for key in RECEIPT_SCOPE},
            "receiptRoute": receipt_route(route, tenant),
            "allowedModels": [route["model"]], "allowedProviders": [route["upstreamProvider"]],
            "maxApplicationAttempts": 1, "allowModelFallback": False, "mixedModel": False, "logContent": False,
            "contextLimit": route["contextLimit"], "maxOutputTokens": route["maxOutputTokens"],
            "maxChargeUsd": route["maxChargeUsd"], "contractReferenceSha256": route["contractReferenceSha256"],
            "retentionDays": route["retentionDays"], "processingRegions": route["processingRegions"],
        }
        demand(strict_equal(proof["teams"][tenant["teamId"]], expected),
               "Independent effective Directives or frozen data terms do not match the accepted route.")


def child(command, *, timeout, env=None, cwd=None, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL):
    with subprocess.Popen(command, cwd=ROOT if cwd is None else cwd, stdin=stdin, stdout=stdout,
                          stderr=subprocess.DEVNULL, start_new_session=True, env=env) as process:
        try:
            status = process.wait(timeout=timeout)
        except (subprocess.TimeoutExpired, KeyboardInterrupt) as failure:
            try:
                os.killpg(process.pid, signal.SIGKILL)
            except ProcessLookupError:
                pass
            process.wait()
            if isinstance(failure, KeyboardInterrupt):
                raise
            raise Refused("A required qualification process exceeded its bound.") from None
        # Owned runner jobs must have completed their children before handing back an observation.
        try:
            os.killpg(process.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass
        else:
            raise Refused("A required qualification process left unfinished child work.")
    demand(status == 0, "A required qualification process failed. No success evidence was retained.")


def unique_live_result(results, nonce, keys, label):
    demand(exact(results, "runNonce", *keys) and results["runNonce"] == nonce, label)
    return results


def validate_readiness(case, observed, expected, route, run_start, check_time):
    demand(exact(observed, *READINESS_FIELDS)
           and tuple(observed[k] for k in ("operationalState", "callability", "reasonCode")) == expected,
           "A public readiness case is missing, unredacted, or does not match the required outcome.")
    evidence = observed["freshness"]
    demand(exact(evidence, "basis", "evaluatedAt", "validUntil", "expectedRevision", "observedRevision")
           and evidence["basis"] == "ValidityWindow" and evidence["validUntil"] == observed["validUntil"]
           and evidence["expectedRevision"] is None and evidence["observedRevision"] is None,
           "Missing or mismatched public readiness freshness.")
    evaluated = timestamp(evidence["evaluatedAt"])
    demand(run_start <= evaluated <= check_time, "Readiness evidence was not evaluated in this run.")
    versions = tuple(observed[k] for k in ("capabilityVersion", "currentDataHandlingVersion", "inForceDataHandlingVersion"))
    if case in ("missing", "tenant"):
        demand(all(value is None for value in (*versions, observed["graceExpiresAt"], observed["observedAt"], observed["validUntil"])),
               "A missing or foreign readiness result disclosed scoped evidence.")
        return

    observed_at = timestamp(observed["observedAt"])
    valid_until = timestamp(observed["validUntil"])
    demand(observed_at < valid_until, "Malformed public readiness validity window.")
    if case == "stale":
        demand(valid_until <= evaluated, "The stale readiness case did not observe expired evidence.")
    elif case == "future":
        demand(evaluated < observed_at, "The future readiness case did not observe evidence dated after evaluation.")
    else:
        demand(observed_at <= evaluated < valid_until, "A readiness case outside the freshness scenarios was not fresh.")

    capability, current, in_force = versions
    expected_capability = route["capabilityVersion"]
    demand(positive(capability) and (capability < expected_capability if case == "version" else capability == expected_capability)
           and positive(current) and current == route["dataHandlingVersion"],
           "Readiness capability or current data-handling version did not match its case.")
    grace = observed["graceExpiresAt"]
    if case in ("expired-grace", "declined"):
        demand((in_force is None or positive(in_force, current - 1)) and grace is None,
               "Lapsed data-handling acceptance still claims an effective grace.")
    elif grace is not None:
        demand(positive(in_force, current - 1) and evaluated < timestamp(grace)
               <= evaluated + dt.timedelta(days=30), "The live data-handling grace or in-force version is invalid.")
    else:
        demand(positive(in_force) and in_force == current, "Readiness did not establish the in-force handling version.")


def validate_live(result, independent, nonce, tenants, route, run_start, check_time):
    result = unique_live_result(result, nonce, ("readiness", "attempts", "lostAttempt", "freshAttempt"), "Live harness output is missing or stale.")
    demand(type(result["readiness"]) is dict and set(result["readiness"]) == set(READINESS), "Readiness case coverage is incomplete.")
    demand(type(result["attempts"]) is dict and set(result["attempts"]) == set(LIVE_ATTEMPTS), "Prepared-attempt or recovery case coverage is incomplete.")
    for case, expected in READINESS.items():
        validate_readiness(case, result["readiness"][case], expected, route, run_start, check_time)
    for case, expected in LIVE_ATTEMPTS.items():
        observed = result["attempts"][case]
        demand(exact(observed, "posts", "outcome", "output", "usage", "capacity")
               and type(observed["posts"]) is int
               and (observed["posts"], observed["outcome"], observed["output"], observed["usage"], observed["capacity"]) == expected,
               "A prepared-attempt or recovery case failed or skipped.")
    independent = unique_live_result(independent, nonce, ("lostAttempt", "freshAttempt", "foreignTeamDenial"),
                                     "Independent receipt evidence is missing or stale.")
    receipt_ids = set()
    attempt_ids = set()
    for name in ("lostAttempt", "freshAttempt"):
        tenant = tenants[0 if name == "lostAttempt" else 1]
        trace = result[name]
        evidence = independent[name]
        demand(exact(trace, "attemptId", "receiptId", "meteringDigest", "wireIdempotencyKey", "wireSession", "adapterInstances")
               and is_text(trace["attemptId"], HEX64) and is_text(trace["receiptId"], r"req_[a-zA-Z0-9_-]{1,124}")
               and is_text(trace["meteringDigest"], HEX64)
               and trace["wireIdempotencyKey"] == trace["wireSession"] == trace["attemptId"]
               and positive(trace["adapterInstances"], 100) and (name != "lostAttempt" or trace["adapterInstances"] >= 2),
               "The wire identities or adapter restart are not independently correlatable.")
        demand(exact(evidence, "session", "receiptId", "meteringDigest", "teamId", "executions", "usageRows", "receiptAttempts",
                     "settled", "route", "scope", "createdAt", "completedAt")
               and evidence["session"] == trace["attemptId"] and evidence["receiptId"] == trace["receiptId"]
               and evidence["meteringDigest"] == trace["meteringDigest"] and evidence["teamId"] == tenant["teamId"]
               and all(type(evidence[key]) is int and evidence[key] == 1 for key in ("executions", "usageRows", "receiptAttempts"))
               and evidence["settled"] is True
               and strict_equal(evidence["scope"], {key: tenant[key] for key in RECEIPT_SCOPE})
               and strict_equal(evidence["route"], receipt_route(route, tenant))
               and run_start <= timestamp(evidence["createdAt"]) <= timestamp(evidence["completedAt"]) <= check_time,
               "Independent receipt does not corroborate exactly one execution and usage record for this run and account.")
        receipt_ids.add(trace["receiptId"])
        attempt_ids.add(trace["attemptId"])
    demand(len(receipt_ids) == len(attempt_ids) == 2, "Fresh and lost-response controls must be different executions.")
    denial = {
        "usageRows": 0, "receiptDenied": True, "teamId": tenants[1]["teamId"],
        "session": result["lostAttempt"]["attemptId"], "receiptId": result["lostAttempt"]["receiptId"],
    }
    demand(strict_equal(independent["foreignTeamDenial"], denial),
           "Independent vendor-team denial does not prove isolation for the original session and receipt.")
def strict_equal(actual, expected):
    return json.dumps(actual, sort_keys=True) == json.dumps(expected, sort_keys=True)


def live(args, scratch):
    manifest, snapshot_path, baseline, preflight, runner, observer = check_manifest(args, scratch)
    demand(not args.artifacts.resolve().is_relative_to(ROOT), "Live evidence destination must be outside the accepted checkout.")
    expires = timestamp(manifest["expiresAt"])
    nonce = secrets.token_hex(32)
    base_env = {name: os.environ[name] for name in (
        "PATH", "HOME", "LANG", "LC_ALL", "DOTNET_ROOT", "DOTNET_ROOT_X64", "DOTNET_CLI_HOME", "NUGET_PACKAGES",
        "SSL_CERT_FILE", "SSL_CERT_DIR", "XDG_CACHE_HOME",
    ) if name in os.environ}

    def recheck_inputs(executable, artifact):
        for path, digest in ((snapshot_path, args.accepted_sha256), (baseline, manifest["contract"]["artifact"]["sha256"]),
                             (preflight, manifest["preflight"]["sha256"]), (executable, manifest[artifact]["sha256"])):
            demand(not path.is_symlink() and hashlib.sha256(read_bounded(path)).hexdigest() == digest,
                   "A pinned owner input changed before execution.")
        require_clean(manifest["agentsCommit"])
        demand(utcnow() < expires, "Live acceptance expired before execution.")

    def invoke(executable, artifact, credential_field, limit, run_start, locators=None):
        with tempfile.TemporaryDirectory(prefix=artifact + "-", dir=scratch) as work:
            recheck_inputs(executable, artifact)
            env = base_env | {tenant[credential_field]: os.environ[tenant[credential_field]] for tenant in manifest["tenants"]}
            env |= {key: work for key in ("TMPDIR", "TMP", "TEMP")}
            common = ["--agents-root", str(ROOT), "--accepted-manifest", str(snapshot_path),
                      "--public-baseline", str(baseline), "--independent-preflight", str(preflight),
                      "--run-nonce", nonce, "--run-started-at", run_start.isoformat().replace("+00:00", "Z")]
            # Anonymous handles prevent a runner from precreating an observer result or sharing its own observation file.
            with tempfile.TemporaryFile(dir=work) as output, tempfile.TemporaryFile(dir=work) as input_file:
                if locators is not None:
                    input_file.write(json.dumps(locators).encode("utf-8"))
                    input_file.seek(0)
                remaining = (expires - utcnow()).total_seconds()
                demand(remaining > 0, "Live acceptance expired before execution.")
                child([sys.executable, "-I", str(executable), *common], timeout=min(limit, remaining),
                      env=env, cwd=work, stdin=input_file, stdout=output)
                output.seek(0)
                data = output.read(MAX_JSON + 1)
                demand(0 < len(data) <= MAX_JSON, "Owner process did not emit exactly one bounded evidence record.")
                return data

    run_start = utcnow()
    result = strict_json(invoke(runner, "runner", "submissionCredentialEnv", 900, run_start))
    # The observer gets only safe lookup locators, not the runner's verdict, metering digest or submission keys.
    lookups = {}
    for name in ("lostAttempt", "freshAttempt"):
        trace = result.get(name) if type(result) is dict else None
        demand(type(trace) is dict and is_text(trace.get("attemptId"), HEX64)
               and is_text(trace.get("receiptId"), r"req_[a-zA-Z0-9_-]{1,124}"), "Receipt lookup locators are missing.")
        lookups[name] = {key: trace[key] for key in ("attemptId", "receiptId")}

    observer_bytes = invoke(observer, "observer", "observerCredentialEnv", 300, run_start, lookups)
    validate_live(result, strict_json(observer_bytes), nonce, manifest["tenants"], manifest["route"], run_start, utcnow())
    require_clean(manifest["agentsCommit"])
    demand(utcnow() < expires, "Live acceptance expired before completion.")
    return {
        "agentsCommit": manifest["agentsCommit"], "acceptedManifestSha256": args.accepted_sha256,
        "publicBaselineSha256": manifest["contract"]["artifact"]["sha256"],
        "contractRunnerSha256": manifest["runner"]["sha256"], "independentObserverSha256": manifest["observer"]["sha256"],
        "independentPreflightSha256": manifest["preflight"]["sha256"],
        "readinessCases": sorted(READINESS), "preparedAttemptCases": sorted(LIVE_ATTEMPTS),
        "syntheticCases": ["post-idempotency-window-synthetic-policy-clock"],
        "independentlyMatchedExecutions": 2, "independentEvidenceSha256": hashlib.sha256(observer_bytes).hexdigest(),
    }


def local(args, scratch):
    demand(args.manifest is None and args.accepted_sha256 is None, "Local mode cannot accept Live inputs.")
    native = scratch / "native"
    native.mkdir()
    env = {key: value for key, value in os.environ.items() if not key.startswith("EXT_PROVIDER_")}
    child([sys.executable, "-B", str(HERE / "verify_test.py")], timeout=30, env=env)
    child(["bash", str(HERE / "run-local-tests.sh"), str(native),
           "--filter-namespace", "Hexalith.Agents.Server.Tests.InferenceBureau"], timeout=900, env=env)
    reports = list(native.glob("*.trx"))
    demand(len(reports) == 1, "Expected exactly one fresh native Server test report.")
    root = ET.parse(reports[0]).getroot()
    tests = root.findall(".//{*}UnitTestResult")
    demand(tests and all(test.get("outcome") == "Passed" for test in tests),
           "Native Server report contains missing, skipped or failed tests.")
    adapter_counts = {
        "LostResponseRestartReturnsExactUsageAndNeverPostsAgain": 1,
        "FreshCompletionHandsOffOutputOnlyToLocalConsumer": 1,
        "UncorrelatedCompletionPreservesMeteringWithoutHandoff": 2,
        "PendingLookupSettlesWithoutAnotherPost": 1,
        "AbandonedCredentialResolutionWipesLateKey": 1,
        "ConcurrentFirstDispatchConsumesOnlyOneGrant": 1,
        "ClaimAcknowledgementAtExpiryDoesNotStartTransport": 1,
        "ResponseIdentityMismatchDoesNotHandOffOutput": 1,
        "ExpiredVendorIdempotencyWindowDoesNotPermitAnotherPost": 1,
        "ChangedStaleOrForeignInputsRefuseWithoutProviderIo": 28,
        "UnprovenReceiptReturnsIndeterminateWithoutBillingOrRedispatch": 15,
        "RecoveryRefusesCrossTenantAndExpiredRequestBeforeTransport": 1,
        "ConfirmedFailurePreservesUsageWithoutLeakingError": 1,
    }
    names = [test.get("testName", "").replace(chr(92), "") for test in tests]
    for method, count in adapter_counts.items():
        demand(sum(f"{SERVER_CLASS}.{method}" in name for name in names) == count,
               "A required local adapter case is missing or duplicated.")
    demand(len(names) == len(set(names)) == len(READINESS) + sum(adapter_counts.values()),
           "The local qualification case inventory is incomplete or duplicated.")
    readiness_names = [name for name in names if f"{READINESS_CLASS}.SyntheticReadinessTripleAndRedactionAreFailClosed" in name]
    demand(len(readiness_names) == len(READINESS)
           and all(sum(f'scenario: "{case}"' in name for name in readiness_names) == 1 for case in READINESS),
           "A required synthetic readiness case is missing or duplicated.")
    return {"evidenceKind": "SyntheticLocalFixtures", "readinessCases": sorted(READINESS),
            "adapterCaseCounts": adapter_counts, "serverTestsPassed": len(tests), "ownerGateRegressions": "Passed"}


def interrupted(_signum, _frame):
    raise KeyboardInterrupt


def main():
    signal.signal(signal.SIGTERM, interrupted)
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mode", choices=("Local", "Live"), required=True)
    parser.add_argument("--artifacts", type=Path, required=True)
    parser.add_argument("--manifest", type=Path)
    parser.add_argument("--accepted-sha256")
    args = parser.parse_args()
    artifacts = args.artifacts.absolute()
    owned_artifacts = False
    try:
        # Keep the retained result outside disposable scratch and reserve a fresh destination before any transport.
        demand(not artifacts.resolve().is_relative_to(Path(tempfile.gettempdir()).resolve()),
               "The evidence destination must outlive the private job workspace.")
        artifacts.mkdir(mode=0o700)
        owned_artifacts = True
        with tempfile.TemporaryDirectory(prefix="ext-provider-1-") as directory:
            scratch = Path(directory)
            result = live(args, scratch) if args.mode == "Live" else local(args, scratch)
        with (artifacts / "ext-provider-1-result.json").open("x", encoding="utf-8") as file:
            json.dump({"schema": 1, "mode": args.mode, "completedAt": utcnow().isoformat(),
                       "status": "Passed", **result}, file, indent=2)
            file.write("\n")
        print(f"EXT-PROVIDER-1 {args.mode} verification passed.")
        return 0
    except (Refused, OSError, ValueError, ET.ParseError, subprocess.SubprocessError, KeyboardInterrupt) as failure:
        if owned_artifacts:
            (artifacts / "ext-provider-1-result.json").unlink(missing_ok=True)
            artifacts.rmdir()
        print(str(failure) if isinstance(failure, Refused) else "Qualification refused due to invalid or unavailable inputs.", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
