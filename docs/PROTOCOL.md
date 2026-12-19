# HyperX Alloy MKW100 lighting protocol

What is known about controlling the lighting of the HyperX Alloy MKW100 (model MK001, USB ID `03F0:0B8F`). Measured on Windows 11 with device version `0x2102`.

The packet layout comes from [MKW100 Studio](https://github.com/Tadakai/MKW100-Studio) (MIT), whose author captured it from NGENUITY.

## USB layout

| Windows device path | Usage page / usage | Feature report | Purpose |
|---|---|---|---|
| `MI_00` | `0001` / `0006` | **65 bytes** | Keyboard, and the **lighting channel** |
| `MI_01&Col01` | `0001` / `0002` | none | Mouse |
| `MI_01&Col02` | `0001` / `0080` | none | System control |
| `MI_01&Col03` | `000C` / `0001` | none | Media keys |
| `MI_01&Col04` | `FFA0` / `0001` | 128 bytes, ID `04` | Vendor channel, commands unknown |
| `MI_01&Col05` | `FFFF` / `0001` | none | Vendor defined |
| `MI_02` | `0001` / `0006` | none | Second keyboard |

## Access on Windows

1. Find the HID device interface whose path contains `vid_03f0&pid_0b8f&mi_00`.
2. Open it with `CreateFile` and **desired access 0**, sharing read and write. Windows keeps read and write access to keyboards for itself: asking for both fails with error 5, also as administrator.
3. Send with `HidD_SetFeature` and read replies with `HidD_GetFeature`. Both work on this handle. `IOCTL_HID_SET_FEATURE` through `DeviceIoControl` fails with error 1.

A report has 65 bytes: the report ID `0`, then the 64-byte packet. Byte positions below are positions in the packet.

## The transfer

Every change sends all 17 packets and stores the result in the keyboard's memory. Wait 16 ms after each packet.

| Packet | Content |
|---|---|
| 1 | Start: `[0]=04 [1]=0A [8]=0F`. Wait 9 ms more, read the reply, then wait 24 ms. |
| 2 to 6 | Setup of Breathing, Cycle, Solid, Wave and Stacking, in this order |
| 7 to 15 | Color table, 16 entries in each packet |
| 16 | Effect choice: `[0]=effect [1]=brightness [62]=AA [63]=55` |
| 17 | Save: `[0]=04 [1]=02`. Read the reply. |

A good reply is `04 <command> 00 01`, so `04 0A 00 01` after packet 1 and `04 02 00 01` after packet 17.

**Always finish the transfer once it has started**, even if a packet fails. A partial transfer can stop the keyboard from typing until it is unplugged and plugged in again.

### Effect setup (packets 2 to 6)

| Effect | Number | First bytes as captured | Bytes 60 to 63 as captured |
|---|---|---|---|
| Breathing | `01` | `01 FF 00 9E` | `00 00 05 04` |
| Cycle | `03` | `03` | `00 00 05 03` |
| Solid | `04` | `04 00 FF FF` | `00 00 05 00` |
| Wave | `05` | `05` | `00 00 05 03` |
| Stacking | `08` | `08 FF9700 0068FF 0068FF FF009E 00FF67` | `01 01 05 05` |
| Paint | `80` | no setup packet, uses the color table | |

Send the captured values for the effects that are not chosen. The packet of the chosen effect gets the user's settings:

| Byte | Setting |
|---|---|
| 1 and up | Colors, 3 bytes each: 1 for Solid and Breathing, 5 for Stacking |
| 61 | Direction: `0` right, `1` left, `2` up, `3` down. Wave has all four, Stacking has right and left. |
| 62 | Brightness, 1 to 5 |
| 63 | Speed, 1 to 5 (not for Solid) |

### Color table (packets 7 to 15)

144 entries of 4 bytes: `80 R G B`. The table is always sent, but only Paint shows it.

| Keys | Table positions |
|---|---|
| Esc, F1 to F12 | 1, 2 to 13 |
| PrtSc, ScrLk, Pause | 112, 113, 115 |
| `` ` ``, 1 to 0, `-`, `=`, Backspace | 19, 20 to 29, 30, 31, 103 |
| Tab, Q to `]`, `\` | 37, 38 to 49, 67 |
| Caps, A to `'`, Enter | 55, 56 to 66, 85 |
| Left Shift, Z to `/`, right Shift | 73, 74 to 83, 84 |
| Ctrl, Win, Alt, Space, Alt, Fn, Menu, Ctrl | 91 to 98 |
| Left, Down, Up, Right | 99, 100, 101, 102 |
| Ins, Home, PgUp, Del, End, PgDn | 116 to 121 |
| Numpad: Num, `/`, `*`, `-`, `+`, Enter | 32, 33, 34, 122, 123, 106 |
| Numpad: 7 8 9, 4 5 6, 1 2 3, 0, `.` | 50 to 52, 68 to 70, 140 to 142, 104, 105 |
| Light bar, left to right | 0, 18, 36, 54, 17, 72, 90, 108, 126, 35, 53, 71, 89, 107, 125 |

Positions 14 to 16, 87, 88, 114 and the others not listed have no LED in this layout.

## What was checked on a real keyboard

| Check | Result |
|---|---|
| Solid red, Breathing green | Seen on the keyboard |
| Paint, Wave | The keyboard confirmed the transfer. Nobody has compared the result with the screen yet. |
| Stacking, Cycle and the directions | Not tried. The packets follow MKW100 Studio. |

## Not known

Key assignment, macros, Game Mode settings and firmware updates. They probably use the vendor channel `MI_01&Col04`. No capture of these commands is public. Do not send guesses, because a wrong write can change the keyboard's memory.
