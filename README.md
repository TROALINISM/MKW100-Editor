# MKW100 Editor

[![Build](https://github.com/TROALINISM/MKW100-Editor/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/TROALINISM/MKW100-Editor/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/TROALINISM/MKW100-Editor)](https://github.com/TROALINISM/MKW100-Editor/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/TROALINISM/MKW100-Editor/total?label=downloads)](https://github.com/TROALINISM/MKW100-Editor/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![Open issues](https://img.shields.io/github/issues/TROALINISM/MKW100-Editor)](https://github.com/TROALINISM/MKW100-Editor/issues)

![Keyboard: HyperX Alloy MKW100](https://img.shields.io/badge/keyboard-HyperX%20Alloy%20MKW100-E0233A.svg)
![Windows 10 and 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4.svg)
![.NET Framework 4.8](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4.svg)

A lighting and key editor for the **HyperX Alloy MKW100** keyboard on Windows. It talks to the keyboard directly, so you do not need NGENUITY, which no longer supports this keyboard in its current version.

**[Download for Windows](https://github.com/TROALINISM/MKW100-Editor/releases/latest/download/MKW100.Editor.exe)** (one small file, no installation)

- **Lighting:** six kinds, from a simple color to a keyboard you paint key by key
- **Keys:** turn any key except Fn into another key, a shortcut, a mouse button or a media key, or switch it off
- **Macros:** record what you type and play it with one key
- **Game Mode:** choose the key that turns it on and off
- **Read from the keyboard:** see the lighting, keys and macros that are stored in it
- **Stays in the keyboard:** everything works without the editor, also on another PC

![MKW100 Editor with a painted keyboard](docs/screenshot.png)

| Wave | Stacking |
|---|---|
| ![Wave effect](docs/wave.png) | ![Stacking effect](docs/stacking.png) |

| Keys | Macros |
|---|---|
| ![Choosing a shortcut for a key](docs/keys.png) | ![Editing a macro](docs/macros.png) |

## Get it

1. [Download the program](https://github.com/TROALINISM/MKW100-Editor/releases/latest/download/MKW100.Editor.exe), or [build it](#build-it-yourself).
2. Run it.

It is one small file. It needs Windows 10 or 11, and no installation, driver or administrator rights. Windows may warn you the first time, because the file is not signed.

### Check the download

You do not have to do this; updates inside the editor are checked automatically. GitHub shows the SHA-256 checksum of the program on the [release page](https://github.com/TROALINISM/MKW100-Editor/releases/latest). Compare it with the one of your file:

```powershell
Get-FileHash "MKW100.Editor.exe"
```

The same checksum means that the file arrived unchanged. Versions after 1.2.0 also have a signed record that GitHub built them from the code on this page. With the [GitHub command line](https://cli.github.com) you can check it:

```powershell
gh attestation verify "MKW100.Editor.exe" --repo TROALINISM/MKW100-Editor
```

Neither of these is a Windows signature, so the warning stays.

### Tested with

| | Tested | Not tested |
|---|---|---|
| Keyboard | One HyperX Alloy MKW100 with device version 2102 | Other versions |
| Layout | US, as the editor shows it | Other layouts |
| Windows | Windows 11 | Windows 10 |

To see the version of yours, hold the pointer over **Keyboard connected** at the top right. If you have another one, please [tell us](https://github.com/TROALINISM/MKW100-Editor/issues/new/choose) how it works.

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

### Change what keys do

Press **Keys** at the top, click a key on the picture, and choose what it does:

| Choice | The key |
|---|---|
| **Normal** | Does what is printed on it |
| **Key** | Acts as another key or a shortcut. Click the box and press it, or pick a common one |
| **Mouse** | Clicks or turns the wheel |
| **Media** | Changes the volume, controls music, opens the calculator and more |
| **Macro** | Plays a series of keys and clicks: once, repeated, or while you hold it |
| **Game Mode** | Turns Game Mode on and off. While it is on, the keyboard ignores both Windows keys. Fn+F12 does the same |
| **Off** | Does nothing |

To make a macro, press **New macro**, then **Record**, and type. Afterwards you can add clicks, remove steps and change the waiting times.

**Apply to keyboard** replaces all key assignments and macros in the keyboard, including ones made with NGENUITY. To go back, choose **Reset all keys** in the menu with the three dots. The Fn key cannot be changed.

Every choice in this table was tested on a real keyboard, with macros that play once and that repeat. Macros that play while held and clicks inside macros use the same format as HyperX's own program, but are not confirmed yet. Please [report](https://github.com/TROALINISM/MKW100-Editor/issues/new/choose) what does not work.

### Read from the keyboard

**Read from keyboard** shows what is stored in the keyboard: the lighting, or the keys and macros when **Keys** is open. It replaces what is on screen; **Undo** brings that back. The keyboard does not store macro names, so macros that the editor does not know get names such as "From keyboard 1".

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

- **Change what Game Mode blocks.** The keyboard blocks the two Windows keys and has no setting for more. Blocking shortcuts such as Alt+Tab would only work while the editor is running. You can still set single keys to **Off**, with or without Game Mode.
- **Update the firmware.** This is left out on purpose, because a failed update can make the keyboard unusable.
- **Notice changes by itself.** It does not see lighting changed with the keyboard's own keys, or keys changed by another program, until you press **Read from keyboard**.

## Linux

The editor runs only on Windows. The keyboard remembers everything, so you can set it up on a Windows PC and then use it on Linux. To change the lighting on Linux itself, try [MKW100 Studio](https://github.com/Tadakai/MKW100-Studio).

A Linux version is possible, but needs someone to test it on a real keyboard. If you have an MKW100 and use Linux, please [open an issue](https://github.com/TROALINISM/MKW100-Editor/issues/new/choose) and name your distribution.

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
| `src/Mkw100Editor/Model` | Lighting, key layout, effects, painting, key actions, macros, undo |
| `src/Mkw100Editor/Device` | USB access and the protocols for lighting and keys |
| `src/Mkw100Editor/Storage` | Profiles and settings |
| `src/Mkw100Editor/Updates` | Finding and installing new versions |
| `src/Mkw100Editor/Controls`, `Themes` | The keyboard picture, the color picker, the key panel and the look |
| `tests/Mkw100Editor.Tests` | Tests, including packets recorded from a version proven on a real keyboard |
| `docs/PROTOCOL.md` | How to talk to the keyboard |

## Credits

The lighting protocol, the LED positions and the preview formulas come from [MKW100 Studio](https://github.com/Tadakai/MKW100-Studio) by Tadakai, a Linux program under the MIT license. The key and macro protocol was worked out from HyperX's NGENUITY 2.39, and reading and the Game Mode key from the keyboard firmware that comes with it; none of their code is in here.

[Freebuff](https://freebuff.com) built the first version, a PowerShell program, and measured how the keyboard behaves on Windows. [Claude Code](https://claude.com/claude-code) rebuilt it as this program.

MKW100 Editor is under the [MIT license](LICENSE). It is not made or supported by HyperX or HP.
