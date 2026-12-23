#!/usr/bin/env bash
# Restarts a workflow run's jobs that GitHub dropped before they started: it cancels
# a job no machine picked up for about fifteen minutes, as macOS's often are.
#
# A run with any other failure is left alone, since restarting that would be
# rerunning a test until it passes. So is one restarted three times already.
#
#   scripts/restart-dropped.sh [--dry-run] <run id>
set -euo pipefail
dry=
if [ "${1:-}" = --dry-run ]; then
  dry=1
  shift
fi
run="${1:?usage: restart-dropped.sh [--dry-run] <run id>}"
repo="repos/${GITHUB_REPOSITORY:-markovcd/Flyback}"
restarts=3

# A run restarts only once it is over, and the Build job that asks for this is its last.
for _ in $(seq 30); do
  read -r status attempt < <(gh api "$repo/actions/runs/$run" --jq '"\(.status) \(.run_attempt)"')
  [ "$status" = completed ] && break
  [ -n "$dry" ] && break
  sleep 10
done
if [ "$status" != completed ]; then
  echo "Run $run is $status: nothing to restart."
  exit 0
fi

dropped=0
while IFS=$'\t' read -r job name; do
  [ -n "$job" ] || continue
  if [ "$(gh api "$repo/check-runs/$job/annotations" --jq 'any(.[]; .message | contains("was not acquired by Runner"))')" = true ]; then
    echo "Dropped: $name"
    dropped=$((dropped + 1))
  else
    echo "Run $run is left alone: $name failed or was cancelled, not dropped."
    exit 0
  fi
done < <(gh api "$repo/actions/runs/$run/jobs?per_page=100" \
  --jq '.jobs[] | select(.conclusion != "success" and .conclusion != "skipped") | [.id, .name] | @tsv')

if [ "$dropped" -eq 0 ]; then
  echo "Run $run dropped no job."
elif [ "$attempt" -gt "$restarts" ]; then
  echo "::warning::Run $run was dropped on attempt $attempt, after $restarts restarts. Restart it by hand."
elif [ -n "$dry" ]; then
  echo "Would restart run $run, on attempt $attempt."
else
  gh api -X POST "$repo/actions/runs/$run/rerun-failed-jobs" --silent
  echo "Restarted run $run, after attempt $attempt."
fi
