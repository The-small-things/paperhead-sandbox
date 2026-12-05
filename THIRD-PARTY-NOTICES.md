# Third-party software

The "with-BepInEx" release zip bundles an unmodified copy of
[BepInEx 5.4.23.6](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) (win x64),
taken from its official release, so the mod can be installed in one step.
Its source code is available from that link.

| Component | Files | License |
|---|---|---|
| BepInEx | `BepInEx/core/BepInEx*.dll`, `HarmonyXInterop.dll` | LGPL-2.1 (`licenses/BepInEx-LICENSE.txt`) |
| UnityDoorstop | `winhttp.dll`, `doorstop_config.ini` | LGPL-2.1 (`licenses/UnityDoorstop-LICENSE.txt`) |
| HarmonyX | `BepInEx/core/0Harmony*.dll` | MIT (`licenses/HarmonyX-LICENSE.txt`) |
| MonoMod | `BepInEx/core/MonoMod.*.dll` | MIT (`licenses/MonoMod-LICENSE.txt`) |
| Mono.Cecil | `BepInEx/core/Mono.Cecil*.dll` | MIT (`licenses/Mono.Cecil-LICENSE.txt`) |

No files from PAPERHEAD itself are included in this repository or its releases.
