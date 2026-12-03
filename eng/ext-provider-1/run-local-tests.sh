#!/usr/bin/env bash
# Run in a private environment from run-with-temp, from the Agents root.
set -euo pipefail
export MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=0

source_run_dir="$(mktemp -d "${TMPDIR:?run with run-with-temp}/ext-provider-source.XXXXXX")"
builds_tag=$(git show HEAD:.github/hexalith-ci.json | python3 -c 'import json, sys; print(json.load(sys.stdin)["buildsTag"])')
git -C references/Hexalith.Builds show-ref --verify --quiet "refs/tags/$builds_tag"
dotnet tool install Hexalith.Builds.Module.Cli --version "${builds_tag#v}" \
    --configfile NuGet.config --tool-path "$source_run_dir/tools"
"$source_run_dir/tools/hexalith-module" \
    prepare-build --manifest module/hexalith.module-manifest.v2.json --mode source \
    --workspace "$source_run_dir/prepared" --output json > "$source_run_dir/receipt.json"

source_dotnet() {
    python3 - "$source_run_dir/receipt.json" "$@" <<'PYTHON'
import json
import os
import sys

with open(sys.argv[1], encoding="utf-8") as receipt:
    preparation = json.load(receipt)["buildPreparation"]
environment = os.environ.copy()
environment.update(preparation["environment"])
os.execvpe("dotnet", ["dotnet", *sys.argv[2:]], environment)
PYTHON
}

server_test_project=test/Hexalith.Agents.Server.Tests/Hexalith.Agents.Server.Tests.csproj
source_dotnet build "$server_test_project" -c Debug -m:1 -p:UseSharedCompilation=false --artifacts-path "$source_run_dir/build"
source_dotnet test --project "$server_test_project" \
    -c Debug --no-build --artifacts-path "$source_run_dir/build" --fail-skips on \
    --report-xunit-trx --results-directory "${1:?missing result directory}" "${@:2}"
