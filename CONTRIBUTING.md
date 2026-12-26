# Contributing

Thank you for helping. You can report a problem, improve a text or a translation, add a part to the catalog, or change the code. The [code of conduct](CODE_OF_CONDUCT.md) applies everywhere in this project.

## Report or propose something

You have a question or an idea? Write it in the [discussions](https://github.com/GorkemLale/FlyZone-TwinResQ/discussions). For a bug or a proposal open an [issue](https://github.com/GorkemLale/FlyZone-TwinResQ/issues/new/choose) with the bug form or the feature form. Security problems go to us privately, see [SECURITY.md](SECURITY.md).

Never put the name, school number or photo of a learner into an issue, a screenshot or a commit.

## Change something

1. Choose an issue. The [board](https://github.com/users/GorkemLale/projects/3/views/2) shows which ones are free. Those marked [good first issue](https://github.com/GorkemLale/FlyZone-TwinResQ/labels/good%20first%20issue) suit a first visit. For a larger change, open one first and wait for a yes, so that nobody works in vain.
2. Fork the repository and make a branch from `main`: `feat/<issue>-<slug>`, `fix/…` or `docs/…`.
3. Set up the project as the [README](README.md#run-it-yourself) says.
4. Make the change and a test for it.
5. Run the checks:

   | You changed | Run |
   |---|---|
   | `web/` or `data/` | `cd web && npm run typecheck && npm run lint && npm run build && npm test` |
   | `Assets/` or `data/` | `tools/compile-check.sh` and `tools/run-tests.sh`, with the Unity editor closed |

   GitHub runs the first row again on your pull request.

6. Open a pull request. Its title is a [Conventional Commit](https://www.conventionalcommits.org) line, for example `fix(hangar): clamp camera blend time`. Say what changed, why, and how you tested it. Add a screenshot if something looks different.

A maintainer reads or plays the change and merges it.

## Rules that are easy to miss

- **Unity files.** Never edit `.unity`, `.prefab`, `.asset`, `.mat` or `.meta` files by hand. Editor scripts in `Assets/_Project/Scripts/Editor/` create scenes, models and materials.
- **Languages.** Every text a player sees exists in English, Turkish and Arabic. We are glad about native readers who check the Arabic.
- **Parts.** Every value of a part in the catalog is on the page named as its source. What the source does not say stays `null`. See [data/parts/README.md](data/parts/README.md).
- **Two rules engines, one answer.** The website and the game check a build with the same rules in two languages. The shared examples in `data/parts/fixtures/` test both.
- **Work of others.** A new package, font, picture, sound or model needs an issue, an open licence that lets us pass it on, and a line in [docs/ASSETS.md](docs/ASSETS.md).
- **Keys and people.** API keys, passwords and class codes never go into the repository, and nothing about a learner does. Everybody can read your commits: use your GitHub `noreply` address if you want to keep your own one private.
- **Old numbers.** `#203` and the like in the code, the documents and older commits belong to our tracker from before the repository was public. They are not the issues you find here.

All working rules, also for AI coding tools, are in [AGENTS.md](AGENTS.md). You may use such tools; you answer for what you hand in.

## Licence of your contribution

Your contribution is published under the licence of the place it goes to: see the table in the [README](README.md#licences). By opening a pull request you agree to that and say that you have the right to give the work. There is no separate agreement to sign.
