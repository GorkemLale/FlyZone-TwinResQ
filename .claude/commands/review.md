---
description: Have Codex review the current branch against main and summarise the findings
argument-hint: "[base-branch, default main]"
---

Run an independent Codex review of the current branch and summarise it for me.

1. Base branch = `$ARGUMENTS` if given, otherwise `main`. Refuse if the current branch *is* the base.
2. `git fetch origin` and make sure the local base is current (`git fetch origin <base>:<base>` when not checked out). Show `git diff --stat <base>...HEAD` so we both see the scope.
3. Run Codex read-only (it must not edit or push):
   ```bash
   codex exec review --base <base> -o /tmp/codex-review-$(git rev-parse --short HEAD).md \
     "Review this branch for the FlyZone-TwinResQ Unity project. Apply the rules in AGENTS.md and the scope in docs/PROJECT_BRIEF.md. Check: correctness and physics/maths bugs; assembly boundaries (Hangar/Missions/UI must not reference FlyZone.Drone); hand-edited .unity/.prefab/.asset/.meta YAML; hard-coded flight tunables that belong in DroneConfig; missing or weak EditMode tests; missing docs/ASSETS.md entries; out-of-scope features. For each finding give file:line, severity (blocker/major/minor/nit) and a concrete fix."
   ```
   Run it in the background if it takes long; wait for it to finish. If Codex says it is not logged in, stop and tell me to run `codex login`.
4. Read the output file and **verify each finding against the code yourself** before reporting it. Mark each one as confirmed, doubtful, or wrong.
5. Reply with a short table: severity, file:line, finding, your verdict. Then ask whether I want you to fix the confirmed ones, and whether to post the summary as a PR comment (`gh pr comment`). Do not post or fix anything without my answer.
