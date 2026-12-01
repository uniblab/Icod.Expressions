#!/bin/sh
set -eu
root=$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)
temporary=$(mktemp -d)
trap 'rm -rf "$temporary"' EXIT HUP INT TERM
checks=0
for kind in compatibility release-validation; do
  validator="$root/.github/scripts/verify-$kind-jobs.jq"
  if [ "$kind" = compatibility ]; then
    jq -n '{total_count:3,jobs:(["Compatibility Linux x64","Compatibility Windows x64","Compatibility macOS x64"]|map({name:.,status:"completed",conclusion:"success"}))}' > "$temporary/valid.json"
  else
    jq -n '{total_count:11,jobs:((["metadata","Linux x64","Linux ARM64","Windows x64","Windows ARM64","macOS x64","macOS ARM64","package"]|map({name:.,status:"completed",conclusion:"success"})) + (["publish-nuget","publish-github-packages","github-release"]|map({name:.,status:"completed",conclusion:"skipped"})))}' > "$temporary/valid.json"
  fi
  jq -e -f "$validator" "$temporary/valid.json" > /dev/null
  jq '.jobs|=reverse' "$temporary/valid.json" | jq -e -f "$validator" > /dev/null
  checks=$((checks + 2))
  for mutation in '.total_count=0' '.jobs=[]' '.jobs[1].name=.jobs[0].name' '.jobs[0].name="unknown"'; do
    jq "$mutation" "$temporary/valid.json" > "$temporary/invalid.json"
    if jq -e -f "$validator" "$temporary/invalid.json" > /dev/null; then
      echo "Accepted invalid $kind jobs: $mutation" >&2; exit 1
    fi
    checks=$((checks + 1))
  done
  count=$(jq '.jobs|length' "$temporary/valid.json")
  index=0
  while [ "$index" -lt "$count" ]; do
    for mutation in "del(.jobs[$index])|.total_count-=1" ".jobs[$index].status=\"in_progress\"" ".jobs[$index].conclusion=\"failure\"" ".jobs[$index].conclusion=\"cancelled\"" ".jobs[$index].conclusion=null"; do
      jq "$mutation" "$temporary/valid.json" > "$temporary/invalid.json"
      if jq -e -f "$validator" "$temporary/invalid.json" > /dev/null; then
        echo "Accepted invalid $kind job $index: $mutation" >&2; exit 1
      fi
      checks=$((checks + 1))
    done
    if [ "$(jq -r ".jobs[$index].conclusion" "$temporary/valid.json")" = success ]; then
      replacement=skipped
    else
      replacement=success
    fi
    jq ".jobs[$index].conclusion=\"$replacement\"" "$temporary/valid.json" > "$temporary/invalid.json"
    if jq -e -f "$validator" "$temporary/invalid.json" > /dev/null; then
      echo "Accepted wrong publication state for $kind job $index" >&2; exit 1
    fi
    checks=$((checks + 1)); index=$((index + 1))
  done
done
jq -n '{workflow_runs:[{id:42,head_sha:"candidate",head_branch:"main",event:"push",status:"completed",conclusion:"success"}]}' > "$temporary/run.json"
selected=$(jq -r --arg sha candidate -f "$root/.github/scripts/find-release-prerequisite.jq" "$temporary/run.json")
test "$selected" = 42
checks=$((checks + 1))
for mutation in '.workflow_runs=[]' '.workflow_runs[0].head_sha="earlier"' '.workflow_runs[0].head_branch="topic"' '.workflow_runs[0].event="pull_request"' '.workflow_runs[0].event="workflow_dispatch"' '.workflow_runs[0].status="in_progress"' '.workflow_runs[0].conclusion="failure"' '.workflow_runs[0].conclusion="cancelled"'; do
  jq "$mutation" "$temporary/run.json" > "$temporary/invalid.json"
  selected=$(jq -r --arg sha candidate -f "$root/.github/scripts/find-release-prerequisite.jq" "$temporary/invalid.json")
  test -z "$selected"
  checks=$((checks + 1))
done
echo "PASS: $checks exact-commit, compatibility and non-publishing release job checks"
