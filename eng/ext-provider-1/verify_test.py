"""Offline gate regressions. None connects to Inference Bureau."""
import argparse
from copy import deepcopy
import datetime as dt
import hashlib
import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

import verify


def z(value):
    return value.isoformat().replace("+00:00", "Z")


def tenant(name):
    return {
        "tenantId": f"tenant-{name}", "teamId": f"team-{name}", "projectId": f"project-{name}",
        "environmentId": f"env-{name}", "submissionKeyId": f"key-{name}",
        "pricePlan": "fixture", "catalogVersion": 1, "organizationDirectiveVersion": 2,
        "projectDirectiveVersion": 3, "environmentDirectiveVersion": None, "keyDirectiveVersion": 4,
        "acceptedDataHandlingVersion": 2,
        "submissionCredentialEnv": f"EXT_PROVIDER_SUBMIT_{name.upper()}",
        "observerCredentialEnv": f"EXT_PROVIDER_OBSERVE_{name.upper()}",
    }


TENANTS = [tenant("a"), tenant("b")]
ROUTE = {
    "model": "model/fixture", "upstreamProvider": "fixture", "endpoint": "https://api.inferencebureau.com/v1/chat/completions",
    "maxApplicationAttempts": 1, "allowModelFallback": False, "mixedModel": False, "logContent": False,
    "requireZdr": True, "requireNoTraining": True, "retentionDays": 0, "processingRegions": ["fixture"],
    "contractReferenceSha256": "c" * 64, "capabilityVersion": 2, "pricingVersion": 1, "dataHandlingVersion": 2,
    "contextLimit": 100, "maxOutputTokens": 25, "requestByteLimit": 4096, "timeoutMilliseconds": 5000,
    "maxChargeUsd": "0.10",
}
NONCE = "fixture-nonce"
START = dt.datetime(2026, 12, 3, tzinfo=dt.timezone.utc)
EVALUATED = START + dt.timedelta(seconds=1)
END = EVALUATED + dt.timedelta(seconds=1)
TRANSIENT_KEYS = {
    account[field]: "offline-fake-" + account[field] for account in TENANTS
    for field in ("submissionCredentialEnv", "observerCredentialEnv")
}


def payloads(start=START, evaluated=EVALUATED):
    readiness = {}
    for case, (state, callability, reason) in verify.READINESS.items():
        absent = case in ("missing", "tenant")
        observed_at = evaluated + dt.timedelta(seconds=1 if case == "future" else -2)
        valid_until = evaluated if case == "stale" else observed_at + dt.timedelta(seconds=4)
        window = None if absent else z(valid_until)
        readiness[case] = {
            "operationalState": state, "callability": callability, "reasonCode": reason,
            "capabilityVersion": None if absent else 1 if case == "version" else 2,
            "currentDataHandlingVersion": None if absent else 2,
            "inForceDataHandlingVersion": None if absent or case in ("expired-grace", "declined") else 2,
            "graceExpiresAt": None, "observedAt": None if absent else z(observed_at), "validUntil": window,
            "freshness": {"basis": "ValidityWindow", "evaluatedAt": z(evaluated), "validUntil": window,
                          "expectedRevision": None, "observedRevision": None},
        }
    runner = {
        "runNonce": NONCE, "readiness": readiness,
        "attempts": {key: dict(zip(("posts", "outcome", "output", "usage", "capacity"), value))
                     for key, value in verify.LIVE_ATTEMPTS.items()},
    }
    observer = {"runNonce": NONCE}
    for name, account, attempt_id in zip(("lostAttempt", "freshAttempt"), TENANTS, ("a" * 64, "b" * 64)):
        runner[name] = {
            "attemptId": attempt_id, "receiptId": "req_" + name, "meteringDigest": "a" * 64,
            "wireIdempotencyKey": attempt_id, "wireSession": attempt_id, "adapterInstances": 2,
        }
        observer[name] = {
            "session": attempt_id, "receiptId": "req_" + name, "meteringDigest": "a" * 64, "teamId": account["teamId"],
            "executions": 1, "usageRows": 1, "receiptAttempts": 1, "settled": True,
            "route": verify.receipt_route(ROUTE, account), "scope": {key: account[key] for key in verify.RECEIPT_SCOPE},
            "createdAt": z(start), "completedAt": z(evaluated),
        }
    observer["foreignTeamDenial"] = {
        "usageRows": 0, "receiptDenied": True, "teamId": TENANTS[1]["teamId"],
        "session": runner["lostAttempt"]["attemptId"], "receiptId": runner["lostAttempt"]["receiptId"],
    }
    return runner, observer


class QualificationGateTests(unittest.TestCase):
    def test_missing_acceptance_cannot_start_harness(self):
        with tempfile.TemporaryDirectory() as directory:
            args = argparse.Namespace(manifest=None, accepted_sha256=None)
            with patch.object(verify, "child") as process:
                with self.assertRaisesRegex(verify.Refused, "before transport"):
                    verify.live(args, Path(directory))
                process.assert_not_called()

    def test_manifest_digest_mismatch_cannot_start_harness(self):
        with tempfile.TemporaryDirectory() as directory:
            manifest = Path(directory) / "manifest.json"
            manifest.write_text("{}", encoding="utf-8")
            args = argparse.Namespace(manifest=manifest, accepted_sha256="b" * 64)
            with patch.object(verify, "child") as process:
                with self.assertRaisesRegex(verify.Refused, "not the accepted"):
                    verify.live(args, Path(directory))
                process.assert_not_called()

    def test_duplicate_json_is_not_an_observation(self):
        with self.assertRaisesRegex(verify.Refused, "Duplicate"):
            verify.strict_json(b'{"settled": false, "settled": true}')

    def test_exact_independent_observation_is_required(self):
        runner, observer = payloads()
        verify.validate_live(runner, observer, NONCE, TENANTS, ROUTE, START, END)
        for key, invalid in (("receiptAttempts", 2), ("receiptId", "req_wrong"), ("session", "wrong"),
                             ("meteringDigest", "b" * 64), ("settled", False), ("usageRows", 0), ("teamId", "team-b"),
                             ("createdAt", z(START - dt.timedelta(seconds=1))), ("completedAt", z(END + dt.timedelta(seconds=1)))):
            with self.subTest(key=key):
                modified = deepcopy(observer)
                modified["lostAttempt"][key] = invalid
                with self.assertRaisesRegex(verify.Refused, "Independent receipt"):
                    verify.validate_live(runner, modified, NONCE, TENANTS, ROUTE, START, END)
        for key in verify.RECEIPT_SCOPE:
            modified = deepcopy(observer)
            modified["freshAttempt"]["scope"][key] = "foreign"
            with self.assertRaisesRegex(verify.Refused, "Independent receipt"):
                verify.validate_live(runner, modified, NONCE, TENANTS, ROUTE, START, END)
        for key in ("session", "receiptId"):
            modified = deepcopy(observer)
            modified["foreignTeamDenial"][key] = "foreign"
            with self.assertRaisesRegex(verify.Refused, "original session and receipt"):
                verify.validate_live(runner, modified, NONCE, TENANTS, ROUTE, START, END)
        wrong_route = deepcopy(observer)
        wrong_route["freshAttempt"]["route"]["key"] = 5
        with self.assertRaisesRegex(verify.Refused, "Independent receipt"):
            verify.validate_live(runner, wrong_route, NONCE, TENANTS, ROUTE, START, END)

        del runner["attempts"]["restart-recovery"]
        with self.assertRaisesRegex(verify.Refused, "coverage"):
            verify.validate_live(runner, observer, NONCE, TENANTS, ROUTE, START, END)

    def test_readiness_requires_scoped_actual_freshness_and_versions(self):
        runner, observer = payloads()
        for case, key, wrong in (
            ("ready", "capabilityVersion", 1), ("degraded", "inForceDataHandlingVersion", 1),
            ("tenant", "capabilityVersion", 3), ("ready", "validUntil", None),
            ("ready", "freshness", True), ("ready", "privateVendorDetail", "private"),
        ):
            with self.subTest(case=case, key=key):
                changed = deepcopy(runner)
                changed["readiness"][case][key] = wrong
                with self.assertRaises(verify.Refused):
                    verify.validate_live(changed, observer, NONCE, TENANTS, ROUTE, START, END)

    def test_hidden_index_flags_refuse_in_root_and_direct_dependency(self):
        def git(root, *args):
            return subprocess.check_output(["git", "-C", str(root), "-c", "user.name=Gate Fixture",
                                            "-c", "user.email=fixture@example.invalid", *args],
                                           stderr=subprocess.DEVNULL).strip().decode()

        with tempfile.TemporaryDirectory() as directory:
            base = Path(directory)
            repo, origin = base / "target", base / "direct-origin"
            for checkout in (repo, origin):
                checkout.mkdir()
                git(checkout, "init")
                (checkout / "input.txt").write_text("exact", encoding="utf-8")
                git(checkout, "add", "input.txt")
                git(checkout, "commit", "-m", "fixture")
            git(repo, "-c", "protocol.file.allow=always", "submodule", "add", str(origin), "references/Direct")
            git(repo, "commit", "-m", "pin dependency")
            head = git(repo, "rev-parse", "HEAD")
            with patch.object(verify, "ROOT", repo):
                verify.require_clean(head)
                for checkout, flag, unflag in ((repo, "--skip-worktree", "--no-skip-worktree"),
                                                (repo / "references/Direct", "--assume-unchanged", "--no-assume-unchanged")):
                    git(checkout, "update-index", flag, "input.txt")
                    (checkout / "input.txt").write_text("hidden change", encoding="utf-8")
                    with self.assertRaisesRegex(verify.Refused, "Hidden tracked index flags"):
                        verify.require_clean(head)
                    (checkout / "input.txt").write_text("exact", encoding="utf-8")
                    git(checkout, "update-index", unflag, "input.txt")

    def test_manifest_route_matches_adapter_limits(self):
        with patch.dict(os.environ, TRANSIENT_KEYS):
            verify.check_route(ROUTE, TENANTS)
            verify.check_route(ROUTE | {"requireZdr": False, "retentionDays": 366}, TENANTS)
            for key, wrong in (("contextLimit", 2**31), ("maxOutputTokens", 100), ("requestByteLimit", 1_048_577),
                               ("timeoutMilliseconds", 240_001), ("retentionDays", 2**31), ("model", "ORG/alias")):
                with self.subTest(key=key), self.assertRaises(verify.Refused):
                    verify.check_route(ROUTE | {key: wrong}, TENANTS)

    def test_child_processes_have_separate_evidence_and_credentials(self):
        with tempfile.TemporaryDirectory() as directory, patch.dict(os.environ, TRANSIENT_KEYS | {"IB_API_KEY": "not-for-children"}):
            owner = Path(directory)
            args = self.owner_bundle(owner)
            scratch = owner / "scratch"
            scratch.mkdir()
            with patch.object(verify, "require_clean"), patch.object(verify, "child", wraps=verify.child) as child:
                result = verify.live(args, scratch)
                self.assertEqual(len(child.call_args_list), 2)
                for run in child.call_args_list:
                    self.assertLessEqual(run.kwargs["timeout"], 60)
            self.assertEqual(result["independentlyMatchedExecutions"], 2)
            self.assertEqual(result["syntheticCases"], ["post-idempotency-window-synthetic-policy-clock"])
            self.assertNotIn("receiptId", json.dumps(result))
            self.assertFalse(any(path.is_dir() for path in scratch.iterdir()))

    def test_unfrozen_or_drifted_route_cannot_launch_submitter(self):
        for drift in (False, True):
            with self.subTest(drift=drift), tempfile.TemporaryDirectory() as directory, patch.dict(os.environ, TRANSIENT_KEYS):
                owner = Path(directory)
                args = self.owner_bundle(owner, drift=drift, freeze=drift)
                scratch = owner / "scratch"
                scratch.mkdir()
                with patch.object(verify, "require_clean"), patch.object(verify, "child") as child:
                    with self.assertRaisesRegex(verify.Refused, "Independent"):
                        verify.live(args, scratch)
                    child.assert_not_called()

    def test_precreated_observer_file_is_not_evidence(self):
        with tempfile.TemporaryDirectory() as directory, patch.dict(os.environ, TRANSIENT_KEYS):
            owner = Path(directory)
            args = self.owner_bundle(owner, observer_output=False)
            scratch = owner / "scratch"
            scratch.mkdir()
            with patch.object(verify, "require_clean"):
                with self.assertRaisesRegex(verify.Refused, "did not emit"):
                    verify.live(args, scratch)

    @staticmethod
    def owner_bundle(owner, *, drift=False, freeze=True, observer_output=True):
        def pin(name, content):
            path = owner / name
            data = (content if type(content) is str else json.dumps(content)).encode("utf-8")
            path.write_bytes(data)
            return {"path": name, "sha256": hashlib.sha256(data).hexdigest()}

        now = verify.utcnow()
        issued, expires = now - dt.timedelta(seconds=1), now + dt.timedelta(seconds=59)
        phases = ("runner", "observer")
        observations = payloads()
        manifest = {
            "schema": 1, "dependency": "EXT-PROVIDER-1", "purpose": "AcceptedLiveQualification",
            "repository": "Hexalith/Hexalith.Agents", "agentsCommit": "d" * 40,
            "issuedAt": z(issued), "expiresAt": z(expires), "route": ROUTE, "tenants": TENANTS,
            "contract": {"repository": "owner/public-contracts", "commit": "e" * 40},
        }
        manifest["contract"]["artifact"] = pin("contract.json", {
            "kind": "AuthoritativeAgentsPublicContract", "repository": "owner/public-contracts", "commit": "e" * 40,
            "readinessSchema": {"properties": {key: {} for key in verify.READINESS_FIELDS}}, "preparedAttemptSchema": {"fixture": True},
        })
        proof = {
            "kind": "IndependentEffectiveDirectivesWithControlledFreeze",
            "observedAt": z(issued), "freezeStartsAt": z(issued),
            "freezeExpiresAt": z(expires if freeze else now), "freezeId": "owner-fixture-freeze", "teams": {},
        }
        for account in TENANTS:
            proof["teams"][account["teamId"]] = {
                "scope": {key: account[key] for key in verify.RECEIPT_SCOPE},
                "receiptRoute": verify.receipt_route(ROUTE, account),
                "allowedModels": [ROUTE["model"]], "allowedProviders": [ROUTE["upstreamProvider"]],
                "maxApplicationAttempts": 2 if drift else 1,
                **{key: ROUTE[key] for key in ("allowModelFallback", "mixedModel", "logContent", "contextLimit",
                   "maxOutputTokens", "maxChargeUsd", "contractReferenceSha256", "retentionDays", "processingRegions")},
            }
        manifest["preflight"] = pin("preflight.json", proof)
        for phase, observation in zip(phases, observations):
            credentials = {key: value for key, value in TRANSIENT_KEYS.items() if ("_SUBMIT_" if phase == "runner" else "_OBSERVE_") in key}
            script = (
                "import datetime as dt, json, os, sys\n"
                "from pathlib import Path\n"
                "args = dict(zip(sys.argv[1::2], sys.argv[2::2]))\n"
                f"assert {{key: value for key, value in os.environ.items() if key.startswith('EXT_PROVIDER_')}} == {credentials!r}\n"
                "assert 'IB_API_KEY' not in os.environ and Path.cwd() == Path(os.environ['TMPDIR'])\n"
                f"assert Path.cwd().name.startswith({phase + '-'!r}) and Path.cwd().stat().st_mode & 0o077 == 0\n"
                "assert all(Path(args[key]).is_file() for key in ('--accepted-manifest', '--public-baseline', '--independent-preflight'))\n"
                f"result = {observation!r}\n"
                "result['runNonce'] = args['--run-nonce']\n"
                "start = dt.datetime.fromisoformat(args['--run-started-at'])\n"
                f"shift = start - dt.datetime.fromisoformat({z(EVALUATED)!r})\n"
                "def temporalize(value):\n"
                "    if isinstance(value, dict): return {k: temporalize(v) for k, v in value.items()}\n"
                "    if isinstance(value, str) and value.startswith('2026-12-03T'):\n"
                "        return (dt.datetime.fromisoformat(value) + shift).isoformat().replace('+00:00','Z')\n"
                "    return value\n"
                "result = temporalize(result)\n"
            )
            if phase == "runner":
                script += (
                    "assert not sys.stdin.read()\n"
                    "(Path.cwd().parent / 'observer-evidence.json').write_text('{}')\n"
                    "for row in result['readiness'].values(): row['freshness']['evaluatedAt'] = args['--run-started-at']\n"
                )
            else:
                script += (
                    "locators = json.load(sys.stdin)\n"
                    "assert set(locators) == {'lostAttempt', 'freshAttempt'}\n"
                    "for name in locators:\n"
                    "    assert locators[name] == {'attemptId': result[name]['session'], 'receiptId': result[name]['receiptId']}\n"
                    "    result[name]['createdAt'] = args['--run-started-at']\n"
                    "    result[name]['completedAt'] = args['--run-started-at']\n"
                )
            if phase == "runner" or observer_output:
                script += "print(json.dumps(result))\n"
            manifest[phase] = pin(f"{phase}.py", script)
        manifest_pin = pin("manifest.json", manifest)
        return argparse.Namespace(manifest=owner / manifest_pin["path"], accepted_sha256=manifest_pin["sha256"],
                                  artifacts=owner / "retained")


if __name__ == "__main__":
    unittest.main()
