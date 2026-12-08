---
name: develop-feature
description: The plan-first flow for any task that changes code (feature, fix, endpoint, data change) - plan, implement, test, review, PR. Use whenever the user describes work to do in this repo.
---

# Develop a feature

Follow the steps in order. Never say the work is done without a green `dotnet test --solution EorProvider.slnx` from this session.

## 1. Plan (main session)
- Restate the task. Read `CLAUDE.md` and the closest existing slice.
- Public pages (Razor pages, layout, robots/sitemap/llms.txt): follow the `geo-seo` and `directory-site-structure` skills.
- Research only if needed: `microsoft-docs` / `context7` for APIs, web search for facts that change (EOR pricing, coverage).
- Write the plan:
  ```markdown
  # Plan: <title>
  ## Context   why, 2–3 sentences
  ## Scope     in / out
  ## Changes   files by path (slice, Infrastructure, wwwroot)
  ## Tests     unit / integration / arch cases
  ## Risks     only real ones; open questions for the user
  ```
- Get the user's approval (exit plan mode). Ask about anything that changes the design.
- Create a branch from `main`: `git switch -c feat/<short-name>` (or `fix/…`).

## 2. Implement
Delegate to the `implementer` subagent with the full approved plan. Read its report.

## 3. Tests
Delegate to the `test-writer` subagent with the plan and changed files. It writes tests and runs all of them. If it reports a production bug, send it back to `implementer`, then re-run `test-writer`.

## 4. Review
Delegate to the `code-reviewer` subagent. Fix Critical findings via `implementer`, then repeat step 3.

## 5. PR
- `dotnet format EorProvider.slnx --verify-no-changes` and the full test run are green.
- Conventional commit, push the branch, open a PR to `main` with: the plan, what changed, and the real test summary (total / failed / succeeded).
- Stop. The user reviews and merges; never merge yourself.

## 6. Memory
If the user confirmed or changed a convention, add one line to `.claude/memory/MEMORY.md` (and update `CLAUDE.md` / arch tests if it is a rule).
