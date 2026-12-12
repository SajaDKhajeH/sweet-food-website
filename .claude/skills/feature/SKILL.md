---
name: feature
description: Deliver one ORAK feature end to end with the planner, implementer, tester and reviewer subagents, then open a PR. Use when asked to build a feature id, or "the next feature".
argument-hint: "[F-XXX-NN | next]"
disable-model-invocation: true
---

Deliver feature **$ARGUMENTS** (empty or `next` means: let the planner pick the next feature) using the project subagents in `.claude/agents/`. You are the orchestrator: you pass context between agents, you do not skip steps, and you keep each agent's role.

## 1. Plan

Run the `planner` subagent with the feature id (or none).

- `BLOCKED(Q-xx)`: stop. Tell the user which open question blocks it and what they must decide. Do not continue.
- `ALREADY-DONE`: tell the user and stop.
- `READY`: show the user the plan summary (feature, ACs, branch, files) and continue.

## 2. Implement

Run the `implementer` subagent with the full plan text. It works on the plan's branch.

## 3. Test

Run the `tester` subagent with the plan and the implementer's report.

- `FAIL`: send the failures to the `implementer`, then run the `tester` again. At most **3 rounds**; after that stop and report what still fails.
- `PARTIAL` because Docker is missing: continue, and say in the PR that integration and isolation tests run in CI.

## 4. Review

Run the `reviewer` subagent on the branch.

- `CHANGES REQUIRED`: send the blocking findings to the `implementer`, then run `tester` and `reviewer` again. At most **2 rounds**.
- Non-blocking findings go into the PR description.

## 5. Open the PR

- Push the branch and open a PR against `main`. Title in Conventional Commits form: `feat(<module>): F-XXX-NN <title>`.
- Fill `.github/pull_request_template.md`: summary, ACs with their tests, test results (say honestly what ran locally and what only CI runs), Definition of Done ticks, docs updated, assumptions.
- Never merge. The product owner reviews and merges.

## 6. Report to the user

One short message: PR link, what was built, test results, anything blocked or assumed, and the next feature the planner would pick.
