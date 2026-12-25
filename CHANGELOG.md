# Changelog

What changed for players, teachers and developers. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), the version numbers [Semantic Versioning](https://semver.org).

## [Unreleased]

## [0.2.0] - 2026-12-26

### Added

- **Choice of the flight:** "Fly now" asks which one, the training flight or search and rescue. Until now the search could only be chosen at the workbench.
- **Registration page** at `/kayit` on the website: learners put themselves on the class's list before the first lesson, from a phone too, and read how to play. They then sign in to the game with the same name, number and class code.
- **Download without an account:** a public [download page](https://github.com/GorkemLale/FlyZone-TwinResQ-indir) with the game, the teacher's guide and all licences. The registration page links to the game, so that learners can play at home too.
- **Licences inside the game:** the download carries the licences of all packages in it.
- **Public repository:** the code and its history are open to everybody, with a [documentation website](https://gorkemlale.github.io/FlyZone-TwinResQ/), a place for questions and a [plan for open data](docs/OPEN_DATA.md).

### Changed

- The AI helper answers players without a class too: all of them together have 100 answers a day. This works in version 0.1.1 as well, because the server decides it.
- After a completed mission the motors stop and stay off, whatever key is pressed. R flies again and H goes back to the workshop; Esc, L, C and F1 work as before.
- The class panel shows who has registered but not played yet. "ayse k" and "Ayşe K." no longer count as two names.

### Fixed

- A drone that stands with its motors off no longer turns slowly in the wind, neither before take-off nor after the landing.
- In Arabic the small lines of the start screen line up with the large ones, and the scroll bar beside the helper's answer no longer touches the words.
- A long answer of the helper starts at its first line, not in the middle.
- The card of a part writes kilograms in Arabic letters too, as the panel does.
- The class code can be typed in Arabic (٠-٩) and Persian (۰-۹) digits, on the registration page and in the game. This works in version 0.1.1 too, because the server reads the code.

## [0.1.1] - 2026-12-25

### Added

- **AI helper, now on:** it answers in the download without any setup. It needs the internet; everything else works without it.
- **Class sign-in:** learners sign in to their class inside the game, without an account or a password. The class's list then shows everybody who played, not only who asked the helper.
- **Survey:** seven questions about the game, answered with buttons and sent without a name. Whoever has played is asked once before leaving. Without the internet the answers wait and go out later.
- **Class panel** at `/panel`, in place of the teacher's page: the learners, their use of the helper, and the survey's results with a table and a file for Excel.
- **Our server** on Cloudflare: website, helper, class and survey at one address. The AI model answers inside the same account, so there is no API key.

### Changed

- The card that asks for a name opens by itself only where a class plays, that is after somebody has signed in on that computer. It says at once when the class code is wrong.

## [0.1.0] - 2026-12-24

The first version for a classroom.

### Added

- **Workshop:** 51 real parts of 13 kinds on labelled shelves; the learner mounts them step by step, with a check of every build and short lessons.
- **Flight:** a drone that flies the way it was built, in angle or acro mode, with wind, a hover assist, crash and landing detection; keyboard, gamepad or RC transmitter.
- **Missions:** a training course with four gates, and a search for three missing people with the drone's camera, both with a score.
- **Quiz:** 28 questions with explanations.
- **Languages:** Turkish, English and Arabic, written from right to left.
- **AI helper (off in the download):** explains the rules' findings, a part or a quiz answer at the press of a button. A class can ask who plays, with a daily share for each learner.
- **Drone Builder:** the parts, the rules and an assistant in the browser. The assistant keeps to drones and asks visitors not to write personal details.
- **Windows:** the whole game in one `.exe` that needs no installer and no internet.
- **Open source:** licences for code (MIT), for content and data (CC BY 4.0) and for hardware documents (CERN-OHL-P-2.0). Guides for contributors, conduct, security and privacy, and a [checklist](docs/OPEN_SOURCE_CHECKLIST.md) of what UNICEF asks of an open source project. The game and the website carry the licences of the work of others inside them.

[0.2.0]: https://github.com/GorkemLale/FlyZone-TwinResQ/releases/tag/v0.2.0
[0.1.1]: https://github.com/GorkemLale/FlyZone-TwinResQ/releases/tag/v0.1.1
[0.1.0]: https://github.com/GorkemLale/FlyZone-TwinResQ/releases/tag/v0.1.0
