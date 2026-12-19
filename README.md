# MKW100 Editor

[![Build](https://github.com/TROALINISM/MKW100-Editor/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/TROALINISM/MKW100-Editor/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/TROALINISM/MKW100-Editor)](https://github.com/TROALINISM/MKW100-Editor/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A lighting editor for the **HyperX Alloy MKW100** keyboard on Windows. It talks to the keyboard directly, so you do not need NGENUITY, which no longer supports this keyboard in its current version.

**[Download for Windows](https://github.com/TROALINISM/MKW100-Editor/releases/latest/download/MKW100.Editor.exe)** (one small file, no installation)

![MKW100 Editor with a painted keyboard](docs/screenshot.png)

| Wave | Stacking |
|---|---|
| ![Wave effect](docs/wave.png) | ![Stacking effect](docs/stacking.png) |

## Get it

1. [Download the program](https://github.com/TROALINISM/MKW100-Editor/releases/latest/download/MKW100.Editor.exe), or [build it](#build-it-yourself).
2. Run it.

It is one small file. It needs Windows 10 or 11, and no installation, driver or administrator rights. Windows may warn you the first time, because the file is not signed.

## Use it

1. Choose an effect: **Solid, Breathing, Color cycle, Wave, Stacking** or **Paint**.
2. Change its colors, brightness, speed and direction. The picture shows the result.
3. Press **Apply to keyboard**. The keyboard remembers the lighting, also when you close the editor or use another PC.

### Paint your own lighting

Pick a color and drag over the keys.

| To | Do this |
|---|---|
| Paint keys | Drag over them |
| Paint a box | Hold Shift and drag |
| Turn keys off | Right-click or right-drag |
| Pick up the color of a key | Hold Alt and click it |
| Paint WASD, the numpad, the light bar and so on | Use **Paint a whole group** |
| Brighten, darken, invert, mirror or shuffle everything | Use **Change all keys** |

You can paint with one color, a gradient, a rainbow, stripes, checkers or random colors. A pattern spreads over the keys you paint.

### Shortcuts

| Keys | Action |
|---|---|
| Ctrl+Enter | Apply to keyboard |
| Ctrl+S | Save the profile |
| Ctrl+Z, Ctrl+Y | Undo, redo |
| Esc | Cancel the stroke you are painting |

### Profiles

Open the profile list at the top left to save, open or delete profiles. Deleted profiles go to the Recycle Bin. The files are in `%APPDATA%\MKW100 Editor\profiles`. The first time it starts, the editor copies your profiles from the older MKW100 Programmer.

## Updates

When there is a new version, an **Update** button appears at the top. It downloads the new version from this page, checks that it arrived unchanged, and restarts the editor. Your lighting and profiles stay.

The editor looks for a new version when it starts and every 12 hours. For this it asks GitHub for the latest release, and sends nothing about you or your keyboard. To turn this off, open the menu with the three dots and uncheck **Check automatically**. **Check for updates** in the same menu always works.

## What it cannot do

- **Key assignment, macros, Game Mode settings and firmware updates.** The commands for these are not public, and a wrong guess could damage the keyboard's settings.
- **Read the lighting from the keyboard.** If you change the lighting with the keyboard's own keys, the editor does not notice.

## If something goes wrong

- **The keyboard is not found:** plug it directly into the PC. The editor finds it by itself.
- **Applying fails:** close NGENUITY and try again. Two programs cannot write at the same time.
- **The keyboard stops typing:** unplug it and plug it in again. This can happen if a transfer is cut off, for example if you pull the cable while applying.

Something else? [Report it](https://github.com/TROALINISM/MKW100-Editor/issues/new/choose).

## Build it yourself

You do not need to install anything. The compiler is part of Windows.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

This builds the program, runs the tests and puts `MKW100 Editor.exe` in the `dist` folder. You can also open `MKW100 Editor.sln` in Visual Studio.

| Folder | Contents |
|---|---|
| `src/Mkw100Editor/Model` | Lighting, key layout, effects, painting, undo |
| `src/Mkw100Editor/Device` | USB access and the lighting protocol |
| `src/Mkw100Editor/Storage` | Profiles and settings |
| `src/Mkw100Editor/Updates` | Finding and installing new versions |
| `src/Mkw100Editor/Controls`, `Themes` | The keyboard picture, the color picker and the look |
| `tests/Mkw100Editor.Tests` | Tests, including packets recorded from a version proven on a real keyboard |
| `docs/PROTOCOL.md` | How the keyboard's lighting protocol works |

## Credits

The lighting protocol, the LED positions and the preview formulas come from [MKW100 Studio](https://github.com/Tadakai/MKW100-Studio) by Tadakai, a Linux program under the MIT license.

[Freebuff](https://freebuff.com) built the first version, a PowerShell program, and measured how the keyboard behaves on Windows. [Claude Code](https://claude.com/claude-code) rebuilt it as this program.

MKW100 Editor is under the [MIT license](LICENSE). It is not made or supported by HyperX or HP.
