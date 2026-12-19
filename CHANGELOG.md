# Changelog

## 1.2.1 (2026-12-20)

- Applying keys and macros is more robust: the editor uses the correct report number for the keyboard's handshake, and stops before storing anything if the handshake fails
- GitHub signs a record of how the program was built. See "Check the download" on the front page

## 1.2.0 (2026-12-20)

- **Read from keyboard** shows the lighting, keys and macros that are stored in the keyboard. **Undo** brings back what was on screen
- **Game Mode** is a new choice in **Keys**: any key can turn the keyboard's Game Mode on and off. While it is on, the keyboard ignores both Windows keys. It works without the editor
- Macros can no longer be larger than the keyboard's memory for them, about 970 steps in total. Larger ones could have damaged the stored keys and lighting

## 1.1.0 (2026-12-20)

- **Keys** at the top changes what a key does: another key or shortcut, a mouse button, a media key, a macro, or nothing
- Macros: record what you type, add clicks, change the waiting times, and play them once, repeated or while held
- **Reset all keys** in the menu with the three dots makes every key normal again
- **About MKW100 Editor** in the same menu shows the version, the authors and the license
- The editor finds new versions. Press **Update** at the top to install one; the editor then restarts with your lighting and profiles
- It checks when it starts and every 12 hours. Turn this off with **Check automatically** in the menu with the three dots
- **Check for updates** in the same menu looks right away

Version 1.0.0 cannot update itself, so download this version once by hand.

## 1.0.0

The first release. Download `MKW100.Editor.exe` and run it. It needs Windows 10 or 11 and no installation. Windows may warn you the first time, because the file is not signed.

- Six kinds of lighting: Solid, Breathing, Color cycle, Wave, Stacking and Paint
- Paint single keys, boxes or groups with colors, gradients, rainbows and patterns
- Live picture of the keyboard, with undo and redo
- Profiles that you can save and open
- The keyboard remembers the lighting without the editor

Not possible: key assignment, macros, Game Mode settings and firmware updates.

Please [report](https://github.com/TROALINISM/MKW100-Editor/issues) any effect that looks different on your keyboard than in the editor.
