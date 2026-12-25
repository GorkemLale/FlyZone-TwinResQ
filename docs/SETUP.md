# Developer setup

For the two developers (Ubuntu 24.04 or Windows). Rules for working in the repo are in `AGENTS.md`. Moving to another laptop: `docs/NEW_LAPTOP.md`.

1. Install Unity Hub and editor **6000.3.30f1** (see `ProjectSettings/ProjectVersion.txt`) with the Windows Build Support (Mono) module.
2. Clone the repo, then once: `tools/setup-git.sh` (registers UnityYAMLMerge for scenes and prefabs; on Windows run it from Git Bash).
3. Open the project from Unity Hub. The first import takes several minutes.
4. MCP for Unity (lets Claude Code and Codex drive the open editor):
   - Install `uv` (https://docs.astral.sh/uv/) so the Python server can start.
   - In Unity: `Window → MCP for Unity`, start the server (HTTP, default `http://localhost:8080/mcp`), then `Configure All Detected Clients` (Claude Code, Codex).
   - Restart Claude Code; `/mcp` should list the Unity server.
5. Check everything works: `tools/compile-check.sh` (editor closed) and `tools/run-tests.sh`.

Agents: Claude Code (`claude`), Codex (`npm i -g @openai/codex`, then `codex login`), Antigravity (`agy login`). GitHub CLI: `gh auth login`.

## Playing without Unity (Windows build)

1. Close the editor and run `tools/build-player.sh` (on Windows from Git Bash), or use **FlyZone → Build → Player (Windows x64)** in the open editor. The first build compiles every shader for Windows and can take half an hour; later ones are much faster.
2. The script leaves `Builds/School/` with everything a class needs: `FlyZone-TwinResQ.exe`, the whole game in one file, and a one-page teacher's guide in Turkish (source: `docs/classroom/ogretmen-kilavuzu.html`, printed to PDF with Chrome). Packing needs [NSIS](https://nsis.sourceforge.io) (`makensis`) or Docker. `Builds/` is not committed.
3. On the Windows laptop: copy the .exe to the desktop and double-click it. The first start unpacks the game into `%LOCALAPPDATA%\FlyZone TwinResQ` (about 280 MB, no administrator needed) and opens it; later starts open it at once, and a newer .exe replaces it. To remove the game, delete that folder. Where that does not work, unpack `Builds/FlyZone-TwinResQ-windows.zip` and start `FlyZone-TwinResQ.exe` in its folder; that one does not run without the files next to it.
4. The game is not signed, so Windows may warn about an unknown publisher: **More info → Run anyway**.
5. To leave: **Quit game** in the Hangar overview, or Esc → **Quit game** in flight.

`tools/build-player.sh linux` makes the same game for Linux (`Builds/Linux/FlyZone-TwinResQ.x86_64`).

If the game fails to start, its log is in `%USERPROFILE%\AppData\LocalLow\FlyZone\FlyZone TwinResQ\Player.log`.

## Test coverage

How many of the code's lines run while the tests run. Both ways need nothing that stays in the project.

- **Website:** in `web/`, `npm install --no-save @vitest/coverage-v8`, then `npx vitest run --coverage`. `npm ci` takes the tool away again.
- **Game:** close the editor and run `tools/coverage.sh`. It adds Unity's coverage package for this one run and puts `Packages/` back afterwards. The report is `TestResults/coverage/Report/index.html`. Editor scripts, which build scenes and models, are not counted.

Measured on 26 December 2026: 97% of the website's lines (1,210 of 1,242) and 84% of the game's (8,545 of 10,153).

## Documentation website (maintainers)

GitHub Pages turns the Markdown files into <https://gorkemlale.github.io/FlyZone-TwinResQ/> after every change on `main`; `_config.yml` says what is left out. The setting is **Settings → Pages → Deploy from a branch → main, / (root)**.

## Publishing a version (maintainers)

Learners get the game from [`GorkemLale/FlyZone-TwinResQ-indir`](https://github.com/GorkemLale/FlyZone-TwinResQ-indir), a public repository with nothing but the download: the game, the teacher's guide and the licences. The registration page and the README link to its newest release.

1. `PlayerBuilder.Version` and the newest version in `CHANGELOG.md` are the same (a test checks it). Build with `tools/build-player.sh` and play the .exe on a real Windows computer.
2. Make the release here: `gh release create v<version> Builds/School/FlyZone-TwinResQ.exe Builds/School/ogretmen-kilavuzu.pdf`.
3. Make a release with the same tag and the same .exe in the download repository, with the guide and `Builds/Windows/THIRD-PARTY-NOTICES.txt`. Keep the names of the files: the links depend on them. Update the guide and the licences that lie in that repository too.

Everybody can read that repository and its history. Commit there with your GitHub `noreply` address, and put no names of learners, class codes or keys into it.

## Website and helper on Cloudflare (one-time, human)

This is the way for the helper: our function and the AI model run in the same Cloudflare account, so there is no key to keep, and once deployed the helper is always on. Everything is set in `wrangler.jsonc`.

1. Make a free account at [dash.cloudflare.com](https://dash.cloudflare.com) and stay on the Workers Free plan.
2. Open **Workers & Pages → Create application → GitHub**, sign in to GitHub if asked, and choose `GorkemLale/FlyZone-TwinResQ`. Leave the settings as they are (name `flyzone-twinresq`, deploy command `npx wrangler deploy`) and choose **Save and Deploy**.
3. After a minute or two the address is ready: `https://flyzone-twinresq.<your account>.workers.dev`. It stands on the Worker's page under **Settings → Domains & Routes**. It holds the website, the helper at `/api/assistant`, the learners' registration at `/kayit` and the class panel at `/panel`. Every change on `main` is deployed by itself. Ours is `https://flyzone-twinresq.energco-drone-2.workers.dev`.
4. Put the helper's address into the game, see [In-game helper](#in-game-helper-203).

What it costs: nothing. The free plan has 100,000 requests and 10,000 "neurons" of AI a day, about 1,200 questions for everybody together ([measured](#free-of-charge-cloudflare)). When they are used up, the helper says that it cannot answer until 00:00 UTC (03:00 in Türkiye); nobody gets a bill. Whoever knows the address can ask, 100 times a minute at most from one internet address (`LLM_PER_MINUTE`).

For a class, add `CLASS_CODE`, `CLASS_QUESTIONS_PER_DAY` and `CLASS_TEACHER_PASSWORD` ([below](#for-a-class-sign-in-survey-and-panel-213)) on the Worker's page under **Settings**, in the box **Runtime variables and secrets** at the top: choose **Production**, then **Add variable** with the type **Secret**, and **Deploy** at the end. The records then lie in the Worker's own database. The box **Variables and secrets** under **Build** looks much the same, but only the build reads it, not the running server. To check, open `/panel` and type the password: the panel opens once the values have arrived.

Logs are switched off in `wrangler.jsonc`, because Cloudflare would keep the internet address of everybody who asks. To look for a fault, open the Worker's live logs in the dashboard; they are not stored.

With **Settings → Build → Branch control → Enable Preview Builds** on, a pull request gets a copy at an address of its own, which Cloudflare writes under the pull request. The copy has its own records and no class, but its helper uses the same daily allowance.

School networks sometimes block addresses. Open the website there once before the lesson.

## Web Drone Builder on Netlify (one-time, human)

The same website and functions also run on Netlify, with an AI provider and key of your choice.

1. In Netlify: **Add new site → Import an existing project → GitHub →** `GorkemLale/FlyZone-TwinResQ`. Netlify reads `netlify.toml` (base `web/`); leave the build settings as detected.
2. Grant the Netlify GitHub app access to this repository.
3. Deploy previews are on by default: every PR touching `web/` or `data/` gets a preview URL in its checks.
4. Assistant variables, under **Site configuration → Environment variables**, scope "Functions":
   - `LLM_PROVIDER`: `gemini`, `openai`, `anthropic` or `cloudflare`
   - `LLM_API_KEY`: the provider key (never commit it)
   - `LLM_MODEL`: the model id
   - `LLM_ACCOUNT_ID`: only for `cloudflare`, see [Free of charge: Cloudflare](#free-of-charge-cloudflare)
   - `LLM_PER_MINUTE`: how many questions one internet address may ask in a minute; 10 when empty. A school often has one address for everybody, so set it for the class, for example `100` for 100 learners

   Read the provider's rules about children first. The [Gemini API terms](https://aistudio.google.com/docs/terms) (March 23, 2026) do not allow apps that people under 18 are likely to use, so do not use `gemini` for a class.
5. The website's address stands in `README.md`; change it there when it changes.
6. When the repository is public, anybody can open a pull request from a fork, and its deploy preview runs code that nobody has read and that could reach the keys. Keep Netlify's [untrusted deploys policy](https://docs.netlify.com/deploy/deploy-overview/#untrusted-deploys-policy) on **Require approval**, which is the default, and approve a preview only after reading the change.

## In-game helper (#203)

The game's helper (bench panel, part card, quiz) asks the same function, `https://<site>/api/assistant`. The game holds no key; it only needs the address:

- for everyone: it stands in `AssistantSettings.DefaultEndpoint` (`Assets/_Project/Scripts/Core/Assistant/AssistantService.cs`). After a change build the player again;
- for one run: `FlyZone-TwinResQ.exe -assistant-url https://<site>/api/assistant`, or the environment variable `FLYZONE_ASSISTANT_URL`.

Only `https://` addresses are used (plain `http://` only to this computer, for testing). The Unity editor does not use our server: it looks for a helper on your own computer ([below](#without-an-account-a-model-on-this-computer)). Without an address the game does not show the helper; offline the helper says so. Everything else works.

### For a class: sign-in, survey and panel (#213)

With a class code set, learners register on the website or sign in to their class inside the game, both times with the same three things: name (with the first letter of the surname), school number and that code. There is no account and no password. Each learner who has signed in has a daily share of the helper's answers. Whoever has not shares 100 answers a day with all other visitors, so that anybody can try the helper. Enter these as secrets on Cloudflare, or on Netlify beside the `LLM_*` values (scope "Functions"; then deploy again):

- `CLASS_CODE`: a word for the class, for example `TURNA-482`. Capitals, spaces and the dash do not matter, and Arabic digits count like the others. Do not take a short number: whoever finds the code by trying can put names on the list, send surveys and use up the day's answers (but not see the panel). A number of six digits is long enough and is typed the same way on every keyboard, an Arabic one too. Empty: there is no class, no survey, and learners ask without a name
- `CLASS_QUESTIONS_PER_DAY`: answers a day for one learner; 12 when empty. The day starts at 00:00 UTC (03:00 in Türkiye), like the free allowance below
- `CLASS_TEACHER_PASSWORD`: eight characters or more; opens the class panel. Without it the panel stays closed

**Registration.** `https://<site>/kayit` (`/katil` and `/join` open it too) puts a learner on the class's list before the first lesson, from a phone as well. Give the learners this address and the class code. The page then tells them how to open the game and sign in. It is not a must: whoever has not registered comes onto the list with the first sign-in in the game.

**Sign-in.** The start screen has the button **Class sign-in (N)** as soon as the game knows the server's address. The first learner on a computer presses it and types the class code too. From then on the computer knows the code, and the card opens by itself whenever the game starts. **N** opens it for the next learner, **Esc** plays without a name. The game says at once when the code is wrong. Without the internet the learner plays all the same, and the game signs them in later. Only the class code stays on the computer; name and number are gone when the game closes.

**Survey.** Once somebody has signed in on a computer, the start screen has **Survey (A)**: five sentences rated with a face, from "not at all" to "yes, a lot", and two questions with a choice, in the game's three languages. Whoever has played and not answered is asked once before the game closes, also when they quit in the middle of a flight. The answers go out without a name. What cannot be sent waits on the computer, 40 surveys at most, and goes out when the garage opens the next time. The questions are in `Assets/_Project/Scripts/UI/SurveyBank.cs`. After a change run the EditMode tests with `UPDATE_ASSISTANT=1`, which writes `data/survey/questions.json` for the server and the panel, then the web tests. An id that has answers must keep its meaning.

**Class panel.** `https://<site>/panel` (`/ogretmen` and `/teacher` open it too) asks for the password and shows, up to date to the minute:

- the learners: number, name, whether they have played or only registered, last seen, answers of the helper today and in 30 days, questions without an answer, and what they ask most;
- the survey: a bar for each question, for all days or one, the numbers as a table, and a file for Excel.

What to know about it:

- A number and a name are only what somebody typed. A learner can type those of another, so the table is not for marks. Two names in one row mean that both were typed with the same number. "ayse k" and "Ayşe K." count as one name.
- A question that gets no answer does not count. If the records cannot be reached, the helper still answers, without counting.
- The survey has no names, so nobody can check whether a learner answered it twice, for example after signing in again.
- Questions without a sign-in, on the website and in the game, are counted together and without a name. After 100 answers a day the website asks visitors to come back later, and the game asks for the sign-in.
- The records are on the servers of the host (Cloudflare, or Netlify Blobs on Netlify). Names, sign-ins and questions are deleted after 30 days by a daily job, the survey only by hand on the panel. Name and number do not go to the AI provider or into our logs. [PRIVACY.md](../PRIVACY.md) lists everything that is kept.
- Get the permission of the school and the parents before you set a class code: these are personal data of children.

To try it on one computer, write the same lines into `web/.env` and run `npm run dev`; the records are then only in memory and are gone when it stops.

### Free of charge: Cloudflare

Cloudflare Workers AI runs open models and gives 10,000 "neurons" a day for free. On its free plan a question beyond that fails and costs nothing; the count starts again at 00:00 UTC. With the model below a question costs about 8 neurons (measured on 2026-12-23 over all the game's buttons in three languages), so the free allowance is about 1,200 questions a day for everybody together: 12 each for 100 learners.

With the website on Cloudflare ([above](#website-and-helper-on-cloudflare-one-time-human)) there is nothing more to do. To use it from Netlify or from one computer you need a token:

1. Make a free account at [dash.cloudflare.com](https://dash.cloudflare.com) and stay on the Workers Free plan.
2. Open **Workers AI → Use REST API → Create a Workers AI API Token**, create the token and copy it. Copy the **Account ID** on the same page.
3. Enter these on Netlify, then deploy again:
   - `LLM_PROVIDER`: `cloudflare`
   - `LLM_API_KEY`: the token
   - `LLM_ACCOUNT_ID`: the account ID
   - `LLM_MODEL`: `@cf/google/gemma-4-26b-a4b-it`
   - `LLM_PER_MINUTE`: for the class, for example `100`

To try it on one computer first, write the same lines into `web/.env` (git ignores it), run `npm run dev` in `web/` and start the game with `-assistant-url http://127.0.0.1:5173/api/assistant`.

Cloudflare says that it [does not train models with the questions and does not keep them](https://developers.cloudflare.com/workers-ai/platform/data-usage/). It gets only a build, a part or a quiz answer and the language: no names and no text of the learner. With a class code set, the game also sends name and number to our own function, which takes them off first (see above).

### Without an account: a model on this computer

For development and demos the helper can use a small open model on your own computer. No key, no cost, and it works without internet once the model is there. The game still asks the same function, with the same rules and the same name filter; only the model behind it is local.

1. Install [Ollama](https://ollama.com/download) (0.30.9 or newer).
2. Run `tools/helper.sh` (on Windows from Git Bash) and leave it open. The first run downloads the model, `gemma4:e4b` (Apache 2.0, 6.6 GB). It needs about 5 GB of graphics memory; without that it runs on the processor and answers slowly. `tools/helper.sh <model>` tries another one.
3. Press Play in Unity: the editor asks `http://127.0.0.1:5173/api/assistant` when no other address is set. For a built player add `-assistant-url http://127.0.0.1:5173/api/assistant`.

The web Drone Builder runs at `http://127.0.0.1:5173` at the same time, with the same helper. Players on other computers need the address on the internet.
