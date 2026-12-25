# Third-party assets and packages

Every third-party asset, package or tool that ships in this repo or is needed to open it goes here. Closed-source or non-redistributable items are not allowed (brief §8). What is not listed here (textures, models, sounds, icons, pictures) is our own work; its licences are in the [README](../README.md#licences).

The Windows build carries the licences of the packages inside it in `THIRD-PARTY-NOTICES.txt`. `tools/third-party-notices.sh` writes that file and stops the build when a library has no licence text.

## Added by us

| Name | Where | Source | Author | Licence | Redistributable | Notes |
|---|---|---|---|---|---|---|
| MCP for Unity v10.3.0 | `Packages/manifest.json` (`com.coplaydev.unity-mcp`) | https://github.com/CoplayDev/unity-mcp | CoplayDev | MIT | Yes | Tooling for AI agents in the editor. Unity also puts its small runtime library into the player, where our code does not use it. Licence text: `LICENSES/com.coplaydev.unity-mcp.txt` |
| Cinemachine 3.1.8 | `Packages/manifest.json` (`com.unity.cinemachine`) | https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/index.html | Unity Technologies | Unity Companion License | With the Unity project | Camera blends (hangar), FPV and chase cameras |
| ProBuilder 6.1.4 | `Packages/manifest.json` (`com.unity.probuilder`) | https://docs.unity3d.com/Packages/com.unity.probuilder@6.1/manual/index.html | Unity Technologies | Unity Companion License | With the Unity project | Greybox geometry for hangar and training field |
| Splines 2.9.2 (dependency of Cinemachine) | `Packages/packages-lock.json` (`com.unity.splines`) | https://docs.unity3d.com/Packages/com.unity.splines@2.9/manual/index.html | Unity Technologies | Unity Companion License | With the Unity project | Pulled in by Cinemachine; not referenced directly |
| Settings Manager 2.1.2 (dependency of ProBuilder) | `Packages/packages-lock.json` (`com.unity.settings-manager`) | https://docs.unity3d.com/Packages/com.unity.settings-manager@2.1/manual/index.html | Unity Technologies | Unity Companion License | With the Unity project | Pulled in by ProBuilder; not referenced directly |
| Netlify Blobs 11.1.15 | `web/package.json` (`@netlify/blobs`) | https://github.com/netlify/primitives | Netlify | MIT | Yes | Keeps the count of questions to the in-game helper (#213); runs only in the serverless functions, not in the browser |
| NSIS 3 (build tool) | its small unpacker is part of `Builds/School/FlyZone-TwinResQ.exe` (`tools/windows-one-file.nsi`) | https://nsis.sourceforge.io | NSIS contributors | zlib/libpng; LZMA module CPL 1.0 with an exception for installers | Yes | Packs the Windows game into one .exe; not in the repo |
| Wrangler 4 (deploy tool) | `wrangler.jsonc` | https://github.com/cloudflare/workers-sdk | Cloudflare | MIT or Apache-2.0 | Yes | Puts the website and its functions on Cloudflare; Cloudflare's build fetches it, it is not in the repo |
| Unity Universal 3D template 17.0.14 | `Assets/Settings/`, `Assets/InputSystem_Actions.inputactions` | Unity Hub | Unity Technologies | Unity Companion License | With the Unity project | Template defaults; tutorial content (`TutorialInfo`, `Readme.asset`) removed in #1 |
| Noto Sans Arabic (Regular, Bold; Debian `fonts-noto-core` 20201225-2) | `Assets/ThirdParty/NotoSansArabic/` | https://github.com/googlei18n/noto-fonts | Google | SIL OFL 1.1 | Yes | Letters of the game's Arabic texts (#145); licence text in `OFL.txt` next to the fonts |
| Contributor Covenant 2.1 | `CODE_OF_CONDUCT.md` | https://www.contributor-covenant.org/version/2/1/code_of_conduct/ | Coraline Ada Ehmke and contributors | CC BY 4.0 | Yes | With our own contact and a section for maintainers |

## Unity packages from the template

`Packages/manifest.json` names them and `Packages/packages-lock.json` holds the versions. Unity downloads them; they are not in this repository. Author: Unity Technologies.

| Package | Licence |
|---|---|
| Universal Render Pipeline 17.3.0, Input System 1.20.1, uGUI 2.0.0, Test Framework 1.6.0, Timeline 1.8.13, AI Navigation 2.0.17 | Unity Companion License |
| Version Control 2.14.0, Multiplayer Center 1.0.1, Visual Scripting 1.9.13 (our code uses none of them) | Unity Package Distribution License |
| JetBrains Rider Editor 3.1.0, Visual Studio Editor 2.0.26 | MIT |

The packages these pull in come from Unity as well, under one of its two licences.

## Website packages

`web/package.json` names them and `web/package-lock.json` holds the versions. npm downloads them; they are not in this repository.

| Package | Used for | Licence |
|---|---|---|
| React and React DOM 19.3.1 | In the browser | MIT |
| Netlify Blobs 11.1.15 (above) | In the server functions | MIT |
| Vite 8.4.4 with its React plugin 6.3.1 | Building the website | MIT |
| TypeScript 7.0.2 | Checking the types | Apache-2.0 |
| Oxlint 1.98.0 | Checking the code | MIT |
| Vitest 5.1.2, Testing Library (React 16.3.3, user-event 14.6.15, jest-dom 8.0.0), jsdom 31.3.0, Ajv 8.20.0, ajv-formats 3.0.1 | Tests | MIT |
| `@types/node` 26.6.12, `@types/react` 19.3.4, `@types/react-dom` 19.3.0 | Type definitions | MIT |

With everything they pull in, the lock file lists 230 packages (24 December 2026): 170 MIT, 36 Apache-2.0, 12 MPL-2.0, 5 BSD, 4 ISC, and one each under BlueOak-1.0.0, 0BSD and "MIT or CC0-1.0". The 12 under MPL-2.0 are `lightningcss` for the different systems; Vite uses it only while building. The built website carries the notices of the packages inside it in `licences.txt`.
