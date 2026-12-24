# Third-party assets and packages

Every third-party asset, package or tool that ships in this repo or is needed to open it goes here. Closed-source or non-redistributable items are not allowed (brief §8).

| Name | Where | Source | Author | Licence | Redistributable | Notes |
|---|---|---|---|---|---|---|
| MCP for Unity v10.3.0 | `Packages/manifest.json` (`com.coplaydev.unity-mcp`) | https://github.com/CoplayDev/unity-mcp | CoplayDev | MIT | Yes | Editor-only tooling for AI agents; not in player builds |
| Cinemachine 3.1.8 | `Packages/manifest.json` (`com.unity.cinemachine`) | https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/index.html | Unity Technologies | Unity Companion License | With the Unity project | Camera blends (hangar), FPV and chase cameras |
| ProBuilder 6.1.4 | `Packages/manifest.json` (`com.unity.probuilder`) | https://docs.unity3d.com/Packages/com.unity.probuilder@6.1/manual/index.html | Unity Technologies | Unity Companion License | With the Unity project | Greybox geometry for hangar and training field |
| Splines 2.9.2 (dependency of Cinemachine) | `Packages/packages-lock.json` (`com.unity.splines`) | https://docs.unity3d.com/Packages/com.unity.splines@2.9/manual/index.html | Unity Technologies | Unity Companion License | With the Unity project | Pulled in by Cinemachine; not referenced directly |
| Settings Manager 2.1.2 (dependency of ProBuilder) | `Packages/packages-lock.json` (`com.unity.settings-manager`) | https://docs.unity3d.com/Packages/com.unity.settings-manager@2.1/manual/index.html | Unity Technologies | Unity Companion License | With the Unity project | Pulled in by ProBuilder; not referenced directly |
| Netlify Blobs 11.1.15 | `web/package.json` (`@netlify/blobs`) | https://github.com/netlify/primitives | Netlify | MIT | Yes | Keeps the count of questions to the in-game helper (#213); runs only in the serverless functions, not in the browser |
| NSIS 3 (build tool) | its small unpacker is part of `Builds/School/FlyZone-TwinResQ.exe` (`tools/windows-one-file.nsi`) | https://nsis.sourceforge.io | NSIS contributors | zlib/libpng; LZMA module CPL 1.0 with an exception for installers | Yes | Packs the Windows game into one .exe; not in the repo |
| Unity Universal 3D template 17.0.14 | `Assets/Settings/`, `Assets/InputSystem_Actions.inputactions` | Unity Hub | Unity Technologies | Unity Companion License | With the Unity project | Template defaults; tutorial content (`TutorialInfo`, `Readme.asset`) removed in #1 |
| Noto Sans Arabic (Regular, Bold; Debian `fonts-noto-core` 20201225-2) | `Assets/ThirdParty/NotoSansArabic/` | https://github.com/googlei18n/noto-fonts | Google | SIL OFL 1.1 | Yes | Letters of the game's Arabic texts (#145); licence text in `OFL.txt` next to the fonts |
