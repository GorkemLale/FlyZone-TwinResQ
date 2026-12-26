# Open source checklist

What two programmes ask of an open source project, and where to find it in this repository. We read their pages on 24 and 26 December 2026; the linked pages decide. This is our own check: neither UNICEF nor the Digital Public Goods Alliance has reviewed the project.

## UNICEF Venture Fund

From the fund's page [Apply for funding](https://www.unicefventurefund.org/apply-funding), its [mentoring modules](https://unicef.github.io/inventory/mentoring/modules) for funded projects, and its [guide to documentation](https://unicef.github.io/publicgoods-accelerator-guide/design-structure-support/additional-topics).

| Asked for | State | Where |
|---|---|---|
| A public repository | Done | [This one](https://github.com/GorkemLale/FlyZone-TwinResQ), with its history |
| Software under a licence approved by the Open Source Initiative, for example MIT | Done | [LICENSE](../LICENSE) |
| Design and content under CC BY | Done | [CC BY 4.0](../LICENSES/CC-BY-4.0.txt); the [README](../README.md#licences) says what it covers |
| Hardware under a CERN, MIT or TAPR licence | Licence done, design files open | [CERN-OHL-P-2.0](../LICENSES/CERN-OHL-P-2.0.txt), [CAD.md](hardware/CAD.md) |
| A README in English: what it is, how to set it up, its place in the whole product, the open source software in it | Done | [README](../README.md) |
| A code of conduct, and a way to deal with reports | Done | [CODE_OF_CONDUCT.md](../CODE_OF_CONDUCT.md) |
| A guide for contributors, and forms for issues | Done | [CONTRIBUTING.md](../CONTRIBUTING.md), [forms](https://github.com/GorkemLale/FlyZone-TwinResQ/issues/new/choose) |
| Known faults and planned work in public, some of it for newcomers | Done | [Issues](https://github.com/GorkemLale/FlyZone-TwinResQ/issues), [good first issues](https://github.com/GorkemLale/FlyZone-TwinResQ/labels/good%20first%20issue) |
| A public place to talk | Done | [Discussions](https://github.com/GorkemLale/FlyZone-TwinResQ/discussions) |
| A public board that shows who does what | Done | [Board](https://github.com/users/GorkemLale/projects/3/views/2): the open issues, their state, and who works on them |
| Automatic checks of every change | Partly | GitHub [checks the website, its rules and the parts catalog](https://github.com/GorkemLale/FlyZone-TwinResQ/actions/workflows/checks.yml) on every pull request. The game's tests run on a developer's computer, because Unity needs a licence key on a server ([issue 13](https://github.com/GorkemLale/FlyZone-TwinResQ/issues/13)) |
| Tests that run 80% of the code | Done | Website: 97% of the lines. Game: 84% of the lines. [How to measure it](SETUP.md#test-coverage) |
| A parts list of the hardware | Partly | [BOM.md](hardware/BOM.md): a build from catalog parts is complete, the list of the real aircraft is open |
| Versions with numbers, and a changelog | Done | [CHANGELOG.md](../CHANGELOG.md) and the [releases](https://github.com/GorkemLale/FlyZone-TwinResQ/releases), from 0.1.0 on. The newest game is also on a public [download page](https://github.com/GorkemLale/FlyZone-TwinResQ-indir) |
| A documentation website that updates itself | Done | [gorkemlale.github.io/FlyZone-TwinResQ](https://gorkemlale.github.io/FlyZone-TwinResQ/): GitHub Pages builds it after every change on `main` |
| Live data that everybody can see, or a plan for it | Plan written | [OPEN_DATA.md](OPEN_DATA.md) |

## Digital Public Goods Standard

The nine indicators of the [standard](https://github.com/DPGAlliance/DPG-Standard/blob/main/standard.md).

| Indicator | State | Evidence |
|---|---|---|
| 1. Sustainable Development Goals | Done | 4.4: technical skills for young people. 11.5 and 13.1: fewer people harmed by disasters, which is what the search-and-rescue mission trains for |
| 2. Approved open licences | Done | MIT, CC BY 4.0 and CERN-OHL-P-2.0 are all on the [list of accepted licences](https://github.com/DPGAlliance/dpg-resources/wiki/2.-Open-Licensing) |
| 3. Clear ownership | Partly | The copyright is with the FlyZone-TwinResQ contributors ([LICENSE](../LICENSE)). `TODO(human)`: name the legal owner |
| 4. Platform independence | Partly | [Below](#what-is-not-open-source-and-what-could-replace-it) |
| 5. Documentation | Done | [README](../README.md), [setup](SETUP.md), [project brief](PROJECT_BRIEF.md), [parts catalog](../data/parts/README.md), [teacher's guide](classroom/ogretmen-kilavuzu.pdf) |
| 6. Getting data out | Done | Parts, quiz, survey questions and rule examples are JSON files, listed in [OPEN_DATA.md](OPEN_DATA.md); the catalog has a [JSON schema](../data/parts/catalog.schema.json) |
| 7. Privacy and laws | Partly | [PRIVACY.md](../PRIVACY.md). `TODO(human)`: a legal review (KVKK, GDPR) |
| 8. Standards and good practice | Done | JSON Schema, Semantic Versioning, Conventional Commits; on the website a keyboard way for every drag and drop, and right-to-left layout for Arabic |
| 9a. Personal data | Done | None without a class code: a question to the helper names nobody. With one: name, school number, sign-ins and the kind of each question, for 30 days at most. The survey is kept without names ([PRIVACY.md](../PRIVACY.md)) |
| 9b. Unsuitable content | Done | Users cannot publish anything. In the game the AI helper has buttons only. On the website a visitor may type a question; the assistant is told to stay with drones and can suggest only parts from the catalog. An AI can still be wrong, so the rules decide, not the helper |
| 9c. Protection from harassment | Done | Users have no contact with each other: no chat, no profiles, no shared content |

## What is not open source, and what could replace it

| Closed part | Needed for | Open way |
|---|---|---|
| Unity engine and its packages | The game | Building and checking a drone works without Unity, in the Drone Builder. The game's rules engine is plain C# without Unity, and its flight control uses little more of Unity than the maths types. An open engine with C#, such as Godot, could take them over; scenes, input and screens would have to be made again |
| Cloudflare or Netlify: hosting, functions, storage | The website and the helper's function | The same code already runs on both. The site is static files for any web server, the functions take a standard `Request` and return a `Response`, and storage is behind one small interface, `web/netlify/functions/lib/store.ts` |
| A hosted AI provider | The optional helper | `tools/helper.sh` runs an open model with Ollama on your own computer |
