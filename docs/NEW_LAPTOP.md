# Moving to a new laptop

For a developer who moves this project, and the Claude Code workflow, to another Ubuntu 24.04 laptop. The working rules are in `AGENTS.md`; `docs/SETUP.md` explains each tool in more detail.

## 1. What GitHub holds, and what it does not

| What | Where it lives | On the new laptop |
|---|---|---|
| Code, scenes, prefabs, assets with their `.meta` files, the parts catalog, docs | GitHub, `GorkemLale/FlyZone-TwinResQ` (private) | clone it (section 4) |
| Claude Code's project rules: `CLAUDE.md`, `AGENTS.md`, `.claude/agents/`, `.claude/commands/`, `.claude/agy-settings.json` | GitHub | they come with the clone |
| Branches with work on them | GitHub, **only once pushed** | `git fetch` (section 2 first) |
| `Library/`, `Temp/`, `Logs/`, `Builds/`, `TestResults/`, `web/node_modules/` | not committed | Unity and `npm ci` make them again |
| Unity Hub, the editor, Node, the command-line tools | not in the repo | install them (section 3) |
| Logins: GitHub, Unity, Claude, Codex, Antigravity | this laptop only | log in again; never copy tokens or key files |
| LLM keys for the assistant | the Netlify environment only | nothing to do on a laptop |
| Claude Code's memory and chat history | this laptop only (`~/.claude/projects/…`) | copy by hand (section 2) |
| Your Claude Code permissions (`~/.claude/settings.json`) | this laptop only | copy by hand if you want them (optional) |
| Helper scripts you keep outside the repo | this laptop only | copy by hand (optional) |

## 2. On the old laptop, before you switch

1. **Push every branch with work on it.** This lists each local branch with its upstream:

   ```bash
   cd ~/enegrco-unicef-oyun-demo
   git fetch origin
   git for-each-ref --format='%(refname:short)  %(upstream:short)  %(upstream:track)' refs/heads
   ```

   - A branch with no upstream, or marked `[ahead N]`, is not on GitHub: `git push -u origin <branch>`.
   - A branch that only shows `-` lines in `git cherry origin/main <branch>` is already in main under other commits. It needs no push.
   - Run `git status` in every working copy that `git worktree list` shows. Commit and push what you want to keep.

2. **Copy Claude Code's memory**, so that Claude on the new laptop knows how you work and what was decided.
   - It is in `~/.claude/projects/<folder>/memory/`. `<folder>` is the repo's full path with every `/` turned into `-`, for example `-home-<user>-enegrco-unicef-oyun-demo`.
   - Clone to the same path on the new laptop (same user name, same folder name), then copy `memory/` into the same place there.
   - The `.jsonl` files next to `memory/` are old chat transcripts. They are large; copy them only if you want `claude --resume` to find old conversations.
   - Use a USB stick or `scp`. Never commit these files: they are personal.

3. **Optional:** copy `~/.claude/settings.json` (your allowed commands) and any helper folder of your own that lives outside the repo.

## 3. On the new laptop: install

You need Ubuntu 24.04 (x86_64) with about 60 GB free. The editor takes about 10 GB, and each working copy of the project builds a `Library/` of about 2 GB.

```bash
sudo apt update
sudo apt install -y git curl zip ffmpeg python3-pil build-essential
```

- **GitHub CLI:** `sudo apt install gh` (or the repository from https://cli.github.com). Then run `gh auth login`, choose HTTPS and log in in the browser.
- **Node 22:** install nvm (https://github.com/nvm-sh/nvm, its README has the installer), then `nvm install 22`.
- **uv**, which runs MCP for Unity's server: `curl -LsSf https://astral.sh/uv/install.sh | sh`.
- **Unity Hub:**

  ```bash
  wget -qO - https://hub.unity3d.com/linux/keys/public | gpg --dearmor | sudo tee /usr/share/keyrings/Unity_Technologies_ApS.gpg > /dev/null
  sudo sh -c 'echo "deb [signed-by=/usr/share/keyrings/Unity_Technologies_ApS.gpg] https://hub.unity3d.com/linux/repos/deb stable main" > /etc/apt/sources.list.d/unityhub.list'
  sudo apt update && sudo apt install -y unityhub
  ```

  Then set up the editor:
  1. Sign in to the Hub and activate a Personal licence.
  2. Install editor **6000.3.30f1** (changeset `2fdaaa454674`, as in `ProjectSettings/ProjectVersion.txt`): go to **Installs → Install Editor → Archive**, or open `unityhub://6000.3.30f1/2fdaaa454674`.
  3. Add the **Windows Build Support (Mono)** module. Linux support comes with the editor.
  4. Keep the default folder `~/Unity/Hub/Editor/`: the scripts in `tools/` look for the editor there.
- **Claude Code:** `curl -fsSL https://claude.ai/install.sh | bash`, then start `claude` and log in.
- **Codex:** `npm i -g @openai/codex`, then `codex login`.
- **Antigravity:** install it as on the old laptop, then `agy login`. The `/gemini` command expects the CLI at `~/.gemini/bin/agy`.

## 4. Get the project

```bash
cd ~
gh repo clone GorkemLale/FlyZone-TwinResQ enegrco-unicef-oyun-demo
cd enegrco-unicef-oyun-demo
tools/setup-git.sh     # once per clone, after the editor is installed: UnityYAMLMerge for scenes and prefabs
git fetch --all
```

Keep the folder name `enegrco-unicef-oyun-demo`. Claude Code's memory folder is named after it (section 2), and so is the folder that `AGENTS.md` uses for extra working copies.

To work on a branch other than main, give it its own working copy, as on the old laptop:

```bash
git worktree add ../enegrco-unicef-oyun-demo.worktrees/<branch> <branch>
```

`gh pr list` shows the open pull requests and their branches.

## 5. First run

1. **Import the project.** Open it from Unity Hub (**Add → the folder**), or run `tools/compile-check.sh` with the editor closed. The first import takes several minutes for each working copy.
2. **Run the tests.** `tools/run-tests.sh` writes `TestResults/editmode.xml`; everything should pass.
3. **Check the web builder:**

   ```bash
   cd web && npm ci && npm test && npm run typecheck && npm run lint && npm run build
   ```

4. **Build the game.** `tools/build-player.sh linux` writes `Builds/Linux/FlyZone-TwinResQ.x86_64`. The first build compiles every shader and takes 10–30 minutes.
5. **Optional, MCP for Unity:** if Claude should drive the open editor, follow `docs/SETUP.md` step 4.

## 6. Continue with Claude Code

Start `claude` in the repo, or in the working copy of the branch. It reads `CLAUDE.md`, which points to `AGENTS.md`, and the memory folder if you copied it.

A good first message is: "Read docs/PROJECT_BRIEF.md, list the open pull requests and tell me where we stopped." The commands `/feature`, `/codex`, `/gemini`, `/review` and `/compile-check` come with the clone (`.claude/commands/`).

## Checklist

- [ ] `gh auth status` shows your GitHub account.
- [ ] `git branch -a` lists the branches you pushed from the old laptop.
- [ ] `tools/compile-check.sh` says the project compiles clean.
- [ ] `tools/run-tests.sh` passes.
- [ ] The web checks pass.
- [ ] `claude`, `codex` and `agy` are logged in.
- [ ] The game starts from `Builds/Linux/`.
