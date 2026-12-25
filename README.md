# FlyZone-TwinResQ

[![Checks of the main branch](https://github.com/GorkemLale/FlyZone-TwinResQ/actions/workflows/checks.yml/badge.svg?branch=main)](https://github.com/GorkemLale/FlyZone-TwinResQ/actions/workflows/checks.yml)

FlyZone-TwinResQ teaches young people how a drone works: they build one from real parts, check it, and fly it on a search-and-rescue mission. It is free and open source, runs offline on a Windows laptop, and speaks Turkish, English and Arabic.

![The start screen: build your drone, fly now, quiz, settings](docs/screenshots/readme-start.jpg)

## Try it

- **Game (Windows 10 or 11):** [download FlyZone-TwinResQ.exe](https://github.com/GorkemLale/FlyZone-TwinResQ-indir/releases/latest/download/FlyZone-TwinResQ.exe) and double-click it. No installer and no account. The game runs without the internet; only the AI helper, the class sign-in and the survey need it. The [download page](https://github.com/GorkemLale/FlyZone-TwinResQ-indir) is a public repository of its own, with the teacher's guide and all licences.
- **Drone Builder (any browser):** <https://flyzone-twinresq.energco-drone-2.workers.dev>
- **For a class:** a one-page [teacher's guide](docs/classroom/ogretmen-kilavuzu.pdf) in Turkish, and a page where [learners register](https://flyzone-twinresq.energco-drone-2.workers.dev/kayit) with their class code.

## What a learner does

1. **Build.** 51 real parts of 13 kinds lie on the shelves of a garage workshop, each with its values and short lessons. The learner mounts them by hand: motors, speed controllers (ESCs), propellers that must turn the right way, battery, flight controller.
2. **Check.** A rules engine looks at every change: battery against motor and ESC, currents, propeller size, connections, thrust, flight time. It says what does not fit and why.
3. **Fly.** After a pre-flight check comes a training course, or the search for three missing people with the drone's camera. The drone flies the way it was built: weight, thrust and battery come from the chosen parts. It takes a keyboard, a gamepad or an RC transmitter.
4. **Answer.** A quiz of 28 questions goes with the lessons.

An optional AI helper explains in simple words what the rules found. It never decides, and everything else works without it.

| Workshop | Search and rescue | Drone Builder in the browser |
|---|---|---|
| ![A frame on the workbench in front of shelves full of parts](docs/screenshots/readme-workshop.jpg) | ![The drone over the training field, with its camera picture](docs/screenshots/readme-flight.jpg) | ![A build with its weight, thrust, flight time and one warning](docs/screenshots/readme-web-builder.jpg) |

## What is in this repository

| Folder | What |
|---|---|
| `Assets/_Project/` | The game: C# scripts by area (`Core`, `Drone`, `Hangar`, `Missions`, `UI`), their tests, scenes, textures and models |
| `web/` | The Drone Builder, the registration page and the class panel (React, TypeScript), and the server functions behind the AI helper, the class sign-in and the survey |
| `data/parts/` | The [parts catalog](data/parts/README.md), a JSON file with a schema, shared by the game and the website. Every part names its source |
| `data/quiz/`, `data/survey/` | Quiz questions, lessons and the survey for learners, in three languages |
| `docs/` | [Project brief](docs/PROJECT_BRIEF.md), [setup](docs/SETUP.md), [hardware](docs/hardware/BOM.md), [open data](docs/OPEN_DATA.md), [open source checklist](docs/OPEN_SOURCE_CHECKLIST.md), teacher's guide. All of it is also a [website](https://gorkemlale.github.io/FlyZone-TwinResQ/) |
| `tools/` | Scripts that test, check and build |

## How it fits into the whole project

| Part | What | State |
|---|---|---|
| Drone Builder | The website above | Live |
| Learner app | The Windows game above | Trial version |
| Engineering simulation | PX4, Gazebo and QGroundControl with a model of the real aircraft | Separate workspace |
| Digital twin | Unity draws, PX4 flies | Not started |

The [project brief](docs/PROJECT_BRIEF.md) describes all four, and the reference aircraft: a quadcopter of the 550 mm class with a weight of about 3 kg.

## Run it yourself

### Website

You need Node.js 22 or newer.

```bash
cd web
npm ci
npm run dev       # http://localhost:5173
npm run typecheck && npm run lint && npm run build && npm test
```

### Game

1. Install Unity **6000.3.30f1** with the module **Windows Build Support (Mono)**.
2. Run `tools/setup-git.sh` once in your clone (on Windows from Git Bash).
3. Open the folder in Unity Hub. The first import takes several minutes.
4. With the editor closed:

   ```bash
   tools/compile-check.sh
   tools/run-tests.sh          # all EditMode tests
   tools/build-player.sh       # Windows .exe in Builds/School; "linux" for Linux
   ```

[docs/SETUP.md](docs/SETUP.md) has the details, also for the AI helper.

On 26 December 2026 all 1,093 EditMode tests of the game and all 320 tests of the website passed. They run 84% of the game's lines of code and 97% of the website's ([how to measure it](docs/SETUP.md#test-coverage)). GitHub runs the website's checks on every pull request. The game's tests run on a developer's computer, because Unity needs a licence key on a server ([issue 13](https://github.com/GorkemLale/FlyZone-TwinResQ/issues/13)).

## Built with

Open source: [React](https://react.dev), [Vite](https://vite.dev), [TypeScript](https://www.typescriptlang.org), [Vitest](https://vitest.dev), [Testing Library](https://testing-library.com), [Oxlint](https://oxc.rs), [Ajv](https://ajv.js.org), [NSIS](https://nsis.sourceforge.io), [Noto Sans Arabic](https://github.com/googlei18n/noto-fonts), [MCP for Unity](https://github.com/CoplayDev/unity-mcp), and [Ollama](https://ollama.com) for a helper on your own computer.

Not open source: the Unity engine with its packages, and Cloudflare and Netlify, which host the website. The checklist says [what could replace them](docs/OPEN_SOURCE_CHECKLIST.md#what-is-not-open-source-and-what-could-replace-it). Versions and licences are in [docs/ASSETS.md](docs/ASSETS.md).

## Safety and privacy

- Nothing in this repository flies a real aircraft.
- The game has no account, no advertising and no statistics. It connects to our server only when a learner asks the AI helper, signs in to a class or answers the survey. [PRIVACY.md](PRIVACY.md) says what is sent then.

## Take part

Ask and suggest in the [discussions](https://github.com/GorkemLale/FlyZone-TwinResQ/discussions), or choose a [good first issue](https://github.com/GorkemLale/FlyZone-TwinResQ/labels/good%20first%20issue). Read [how to contribute](CONTRIBUTING.md) and the [code of conduct](CODE_OF_CONDUCT.md). Report security problems [privately](SECURITY.md), not in a public issue. The [changelog](CHANGELOG.md) says what is new.

## Licences

| What | Licence |
|---|---|
| Code: the game's scripts, the website, the server functions, the tools | [MIT](LICENSE) |
| Content and data: texts, lessons, pictures, models, sounds, documents, `data/` | [CC BY 4.0](LICENSES/CC-BY-4.0.txt) |
| Hardware documents and design files in `docs/hardware/` | [CERN-OHL-P-2.0](LICENSES/CERN-OHL-P-2.0.txt) |
| Packages, fonts and Unity's own files | Their own, see [docs/ASSETS.md](docs/ASSETS.md) |

When you use our content or data, name "FlyZone-TwinResQ contributors" and link to this repository. Product names in the catalog belong to their owners and only say which part is meant.

## UNICEF

We are preparing this repository for an application to the UNICEF Venture Fund. UNICEF has not funded, reviewed or endorsed the project. The [open source checklist](docs/OPEN_SOURCE_CHECKLIST.md) shows what the fund asks of an open source project and where to find it here.
