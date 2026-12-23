# ADR-0244: CI restarts a job GitHub dropped, and a bot's Build starts what follows it

**Status:** Accepted · 2026-12-23 · *user-directed* · builds on
[0212](0212-macos-runs-on-every-push-the-device-and-measuring-runs-daily.md), corrects
[0197](0197-dependabot-updates-arrive-as-one-pull-request-and-merge-when-build-passes.md)

## Context

GitHub cancels a job no machine has picked up in about fifteen minutes. On macOS that is common,
and most of December's red Builds were that: nothing had failed, and nothing would go green until
somebody restarted the job by hand.

ADR-0197 has Android, Worker and the Dependabot merge follow a Build started by hand. They follow
one a person started. GitHub sends no `workflow_run` for a run started with `GITHUB_TOKEN`, so a
NuGet pull request never merged after its lock files were pushed, and a commit the workflow merged
never had its APK built or its site deployed.

## Decision

**A dropped job is restarted, up to three times.** `restart.yml` runs after a Build that did not
pass, and `scripts/restart-dropped.sh` restarts it when every job that did not pass carries
GitHub's own note that no runner took it. A run with any other failure is left alone: a test that
failed is never run again to see whether it passes.

**A Build a bot started or restarted starts what follows it itself.** Its last job, `follow`,
dispatches Android and Worker on `main`, the merge on a Dependabot branch, or Restart when it did
not pass. A Build a person started is still followed by `workflow_run`, so an ordinary pull request
never needs a token that can start workflows.

**Worker deploys the newest commit on `main` that Build has passed on.** A Build restarted late
finishes after its successors, and its own commit would put an older site over a newer one.

## Consequences

- A `main` that is red has something wrong with it, or was dropped four times running.
- What waits on Build is named in two places, its `workflow_run` trigger and `follow`;
  `WorkflowTests` fails when they disagree.
- The two may both fire for one Build. Each follower can run twice on a commit: the second APK
  replaces the first, the second merge finds no pull request, and the second deploy changes nothing.
- A dropped job in any other workflow is still restarted by hand, with the same script.
