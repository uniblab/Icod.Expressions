#!/bin/sh
set -eu
root=$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)
temporary=$(mktemp -d)
trap 'rm -rf "$temporary"' EXIT HUP INT TERM
validator="$root/.github/scripts/verify-main-jobs.jq"
jq -n '["Linux x64","Linux ARM64","Windows x64","Windows ARM64","macOS x64","macOS ARM64","Pinned Gnulib oracle"]
    | {total_count:length,jobs:map({name:.,status:"completed",conclusion:"success"})}' > "$temporary/valid.json"
jq -e -f "$validator" "$temporary/valid.json" > /dev/null
jq '.jobs |= reverse' "$temporary/valid.json" | jq -e -f "$validator" > /dev/null

checks=0
reject_job_set() {
  jq "$1" "$temporary/valid.json" > "$temporary/invalid.json"
  if jq -e -f "$validator" "$temporary/invalid.json" > /dev/null; then
    echo "Accepted invalid main jobs: $1" >&2
    exit 1
  fi
  checks=$((checks + 1))
}

reject_job_set '.total_count=6'
reject_job_set '.jobs[1].name=.jobs[0].name'
reject_job_set '.jobs[4].name="macOS x64 net10.0"'
reject_job_set '.jobs+=[.jobs[0]]|.total_count+=1'
index=0
while [ "$index" -lt 7 ]; do
  reject_job_set "del(.jobs[$index])|.total_count-=1"
  reject_job_set ".jobs[$index].name=\"unexpected\""
  reject_job_set ".jobs[$index].status=\"in_progress\""
  for state in failure skipped cancelled; do
    reject_job_set ".jobs[$index].conclusion=\"$state\""
  done
  index=$((index + 1))
done
echo "PASS: six native hosts plus Gnulib and $checks rejection cases"
