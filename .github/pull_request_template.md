<!-- PR title must be a Conventional Commit line (it becomes the squash commit), e.g. feat(drone): add first-order motor lag -->

Closes #

## What
<!-- Brief summary of the change. -->

## Why
<!-- Motivation, context, or design choices behind this change. -->

## How it was tested
<!-- Commands run (e.g. `tools/run-tests.sh`, `tools/compile-check.sh`), MCP checks, or manual play-testing steps. -->

## Screenshot / GIF
<!-- Required for visual changes. Remove or mark N/A for non-visual changes. -->

## Definition of done
<!-- From AGENTS.md §7. Check every item (note N/A if a check does not apply). -->
- [ ] The project compiles with no Console errors (`error CS…` none in the log).
- [ ] EditMode tests pass.
- [ ] The PR describes the change, with a screenshot or GIF for visual work.
- [ ] No `.unity` or `.prefab` file was edited by hand; scenes and prefabs come from editor scripts.
- [ ] New `.meta` files are committed after Unity imported them.
- [ ] New third-party assets are listed in `docs/ASSETS.md`.

## Needs a human
<!-- Call out anything a human needs to play-test or decide (feel, visual quality, priorities, new dependencies, real-flight or regulation impact, or open questions in docs/PROJECT_BRIEF.md §10). Agents never merge. -->
- [ ] Play-test / review notes:
