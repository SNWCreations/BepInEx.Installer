# BepInEx Installer

A cross-platform installer for [BepInEx](https://github.com/BepInEx/BepInEx), supporting both BepInEx 5.x (Mono) and 6.x (IL2CPP) Unity games.

Adapted from [MelonLoader.Installer](https://github.com/LavaGang/MelonLoader.Installer) by Lava Gang.

Application background texture is not replaced because there is currently no proper image.

## How does it work?
The installer automatically lists installed Unity games on your machine and detects whether they use Mono or IL2CPP.

### Supported game launchers on Windows
- Steam
- Epic Games Store
- GOG
- Meta Store

### Supported game launchers on Linux
- Steam

### Supported game launchers on MacOS
- Steam

### Games from unsupported launchers
If the game you're trying to mod isn't listed, you can locate it manually by clicking on the `Add Game Manually` button.

### BepInEx Installation
Click on the game you wish to mod, select your preferred version, and hit the `Install` button.

### Bleeding-edge builds
> *We strongly advise against enabling bleeding-edge builds unless you know what you're doing.*

Bleeding-edge builds are development builds from [BepInBuilds](https://builds.bepinex.dev/projects/bepinex_be). They can be enabled with the toggle under the version selection menu.

## Building the Project
Ensure you have the .NET 9.0 SDK installed on your machine.
```bash
dotnet publish
```

### Versioning
This fork uses the tag convention `a.b.c+MLI.x.y.z`, where `a.b.c` is the fork version and `x.y.z` is the upstream MelonLoader.Installer version. For example: `1.0.0+MLI.6.2.2`.

### Pull Requests
All pull requests should be made towards the `fork-dev` branch because we're fork.

## LICENSING & CREDITS

BepInEx.Installer is licensed under the Apache License, Version 2.0. See [LICENSE](LICENSE.md) for the full License.

Based on [MelonLoader.Installer](https://github.com/LavaGang/MelonLoader.Installer) by Lava Gang, licensed under the Apache License, Version 2.0.

### Third-party libraries used:
- [Avalonia](https://avaloniaui.net/) is licensed under the MIT License. See [LICENSE](https://github.com/AvaloniaUI/Avalonia/blob/master/licence.md) for the full License.
- [Gameloop.Vdf](https://github.com/shravan2x/Gameloop.Vdf) is licensed under the MIT License. See [LICENSE](https://github.com/shravan2x/Gameloop.Vdf/blob/master/LICENSE) for the full license.

### External tools downloaded
- [BepInEx](https://github.com/BepInEx/BepInEx) is licensed under the LGPL-2.1 License.
