---
description: Delegate an issue or task to Antigravity (Gemini) via the agy CLI, in its own branch and worktree
argument-hint: <issue-number | "free-form task">
---

Delegate `$ARGUMENTS` to Antigravity (Gemini) through the `agy` CLI (`~/.gemini/bin/agy`). Antigravity works in its own worktree; you supervise.

1. If the argument is an issue number: `gh issue view <N> --json number,title,body,labels`. Stop if it has an `agent:*` label other than `agent:antigravity`; otherwise add `agent:antigravity`. Branch: `<type>/<N>-<slug>`.
   For a free-form task that does not change code (research, concept-art prompts, texture/icon briefs, doc drafts), skip the worktree and run in a scratch directory instead; ask me where the output should go.
2. Create the worktree from an up-to-date main:
   `git fetch origin && git worktree add ../energco-unicef-oyun-demo.worktrees/<branch> -b <branch> origin/main`
3. Write the brief to a temp file: the issue body (acceptance criteria verbatim), plus
   "Follow AGENTS.md and docs/PROJECT_BRIEF.md. Do not touch .unity/.prefab/.asset/.meta files by hand; use editor scripts. Add EditMode tests. Commit with Conventional Commits. Do not push."
4. Run, in the background, from inside the worktree:
   `cd <worktree> && ~/.gemini/bin/agy -p "$(cat <brief-file>)" --mode accept-edits --settings "$(git rev-parse --show-toplevel)/.claude/agy-settings.json" --output-format text --print-timeout 45m > /tmp/agy-<branch>.md 2>&1`
   Headless mode auto-denies any command not in `.claude/agy-settings.json` ("jetski: no output produced"). Widen that allowlist narrowly if needed; never use `--dangerously-skip-permissions`. Never allow `git push`.
   Use `--model gemini-4-neon-high` unless I name another (`agy models` lists them). If it reports a login problem, stop and tell me to run `agy login`.
5. When it finishes: read its output, then `git -C <worktree> status` and `git -C <worktree> log --oneline origin/main..`. If it left uncommitted changes, show them to me rather than committing them yourself. Run `tools/compile-check.sh` and `tools/run-tests.sh` inside the worktree.
6. Report what Antigravity did, check results and problems. Ask before pushing and opening the PR (`Closes #N`, plus "Implemented by Antigravity (Gemini), supervised by Claude Code").
