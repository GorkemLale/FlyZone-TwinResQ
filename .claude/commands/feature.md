---
description: Implement a GitHub issue end to end: branch, code, EditMode test, checks, PR (Closes #N)
argument-hint: <issue-number>
---

Implement GitHub issue #$ARGUMENTS following `AGENTS.md`. Read `docs/PROJECT_BRIEF.md` first.

1. **Read the issue.** `gh issue view $ARGUMENTS --json number,title,body,labels,milestone`.
   - If it has an `agent:*` label other than `agent:claude`, stop and tell me who owns it.
   - If the acceptance criteria are missing or the task is out of scope (brief §8), stop and ask.
2. **Branch.** Working tree must be clean (`git status --porcelain` empty); if not, stop and ask.
   `git switch main && git pull --ff-only`, then `git switch -c <type>/$ARGUMENTS-<slug>`:
   type from the `type:*` label (`feat`, `fix`, `chore`, `docs`, `test`), slug = 2–5 kebab-case words from the title.
3. **Plan.** List the files you will add or change and which assembly each belongs to. Keep to the issue; no extras.
4. **Implement.**
   - Respect assembly boundaries (Hangar/Missions/UI never reference `FlyZone.Drone`).
   - Scenes, prefabs and ScriptableObject assets come only from editor scripts under `Assets/_Project/Scripts/Editor/` (menu `FlyZone/...`). Never write `.unity`, `.prefab`, `.asset` or `.meta` YAML yourself.
   - Delegate when useful: `unity-coder` for engine code, `test-writer` for tests, `docs-writer` for docs.
5. **Test.** Add or extend EditMode tests in `Assets/_Project/Scripts/Tests/EditMode/` covering each acceptance criterion that can be tested without Play mode.
6. **Check.** Run `/compile-check` logic: `tools/compile-check.sh` (or the editor log / MCP `read_console` if the editor is open) until there are zero `error CS`. Then `tools/run-tests.sh`; all must pass. If an editor builder must run to generate assets, run it via MCP for Unity or `-executeMethod` in batch mode, and let Unity create the `.meta` files.
7. **Commit.** Stage only files for this issue, including Unity-generated `.meta` files. Conventional Commits with scope (`feat(drone): ...`). Several small commits are fine.
8. **PR.** `git push -u origin HEAD`, then
   `gh pr create --base main --title "<type>(<scope>): <summary>" --body-file <tmpfile>` with:
   ```
   Closes #$ARGUMENTS

   ## What
   <2-5 bullets>

   ## Acceptance criteria
   - [x] <each criterion from the issue, checked only if met>

   ## How it was tested
   <EditMode tests added; commands run and results>

   ## Needs a human
   <play-test steps; screenshot/GIF still needed for visual changes; anything you were unsure of>
   ```
   Add the issue's `area:*` and `type:*` labels to the PR.
9. **Report** the PR URL and suggest `/review`. Never merge.
