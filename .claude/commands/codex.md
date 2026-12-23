---
description: Delegate an issue or task to Codex (GPT) in its own branch and worktree
argument-hint: <issue-number | "free-form task">
---

Delegate `$ARGUMENTS` to Codex. Codex works in its own worktree; you supervise.

1. If the argument is an issue number: `gh issue view <N> --json number,title,body,labels`. Stop if it has an `agent:*` label other than `agent:codex`; otherwise add `agent:codex` (`gh issue edit <N> --add-label agent:codex`). Branch: `<type>/<N>-<slug>`. For a free-form task without an issue, ask me whether to open an issue first.
2. Create the worktree from an up-to-date main:
   `git fetch origin && git worktree add ../energco-unicef-oyun-demo.worktrees/<branch> -b <branch> origin/main`
3. Write the brief to a temp file: the issue body (acceptance criteria verbatim), plus
   "Follow AGENTS.md and docs/PROJECT_BRIEF.md. Do not touch .unity/.prefab/.asset/.meta files by hand; use editor scripts. Add EditMode tests. Commit with Conventional Commits. Do not push."
4. Run, in the background:
   `codex exec -C <worktree> -s workspace-write --add-dir "$(git rev-parse --git-common-dir)" -o /tmp/codex-<branch>.md - < <brief-file>`
   (`--add-dir` lets it commit: a worktree's git data lives in the main repo's `.git`. The sandbox blocks network, so `npm ci` must be run by you in the worktree before delegating web tasks.)
   If it reports it is not logged in, stop and tell me to run `codex login`.
5. When it finishes: read its summary, then `git -C <worktree> log --oneline origin/main..` and the diff. Run `tools/compile-check.sh` and `tools/run-tests.sh` **inside the worktree** (first run imports the project and is slow).
6. Report to me: what Codex did, check results, problems you see. Ask before pushing and opening the PR (`gh pr create` with `Closes #N` and a line "Implemented by Codex, supervised by Claude Code").
