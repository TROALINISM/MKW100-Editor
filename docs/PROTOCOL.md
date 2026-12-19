# HyperX Alloy MKW100 protocol

What is known about controlling the HyperX Alloy MKW100 (model MK001, USB ID `03F0:0B8F`). Measured on Windows 11 with device version `0x2102`.

The packet layout comes from [MKW100 Studio](https://github.com/Tadakai/MKW100-Studio) (MIT), whose author captured it from NGENUITY.

## USB layout

| Windows device path | Usage page / usage | Feature report | Purpose |
|---|---|---|---|
| `MI_00` | `0001` / `0006` | **65 bytes** | Keyboard, and the channel for **all commands below** |
| `MI_01&Col01` | `0001` / `0002` | none | Mouse |
| `MI_01&Col02` | `0001` / `0080` | none | System control |
| `MI_01&Col03` | `000C` / `0001` | none | Media keys |
| `MI_01&Col04` | `FFA0` / `0001` | 128 bytes, ID `04` | Vendor channel, purpose unknown |
| `MI_01&Col05` | `FFFF` / `0001` | none | Vendor defined |
| `MI_02` | `0001` / `0006` | none | Second keyboard |

## Access on Windows

1. Find the HID device interface whose path contains `vid_03f0&pid_0b8f&mi_00`.
2. Open it with `CreateFile` and **desired access 0**, sharing read and write. Windows keeps read and write access to keyboards for itself: asking for both fails with error 5, also as administrator.
3. Send with `HidD_SetFeature` and read replies with `HidD_GetFeature`. Both work on this handle. `IOCTL_HID_SET_FEATURE` through `DeviceIoControl` fails with error 1.

A report has 65 bytes: the report ID `0`, then the 64-byte packet. Byte positions below are positions in the packet.

## The transfer

Every change sends all 17 packets and stores the result in the keyboard's memory. Wait 16 ms after each packet.

According to the firmware, each transfer erases the keyboard's flash memory for the lighting and writes it again. The keyboard also does this when its own keys change the lighting. How many times the memory can be written is not known. Send a transfer when the user asks for it, not for every step of a preview.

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

## Key assignment and macros

**Tried on a real keyboard (device version `0x2102`):** an empty table, a key that acts as another key, a shortcut, a mouse button, a media key, a disabled key, and macros that play once and that repeat. The mode "repeat while held", the wheel, and mouse events in macros are not confirmed yet. The commands were read from the program code of HyperX's own NGENUITY 2.39 (`NGenuity2Helper.exe`, the classes `CMDKBAlloyMKW100SetKeyMatrix` and `CMDKBAlloyMKW100SetMacro`). Three things support the reading: the same code holds the lighting transfer above, which works; its 119 key positions are exactly the table positions above; and this project's packets equal the ones that NGENUITY's code makes for the same setup, apart from the random one (`tests/Mkw100Editor.Tests/Golden/keys.txt`).

They use the same channel as the lighting, `MI_00` with 65-byte reports. Byte positions are positions in the 64-byte packet. "Check" means: wait 7 ms, read the reply, and expect `04 <command> 00 01`.

### Key assignment

The whole table is sent each time. NGENUITY never reads it back, but the keyboard can: see "Reading".

| Step | Packet | Then |
|---|---|---|
| 1 | `04 AB` | Check; stop if it fails |
| 2 | Challenge: 64 random bytes, see below | Stop if it cannot be sent. Wait 5 ms |
| 3 | `04 02` | Check; stop if it fails. Wait 10 ms. |
| 4 | `04 08`, `[8]=0A` (number of packets that follow) | Wait 20 ms, check; stop if it fails |
| 5 | 9 packets with the table, 16 entries of 4 bytes in each | Wait 5 ms before each, 10 ms after the last |
| 6 | Zeros, `[62]=AA [63]=55` | Wait 10 ms |
| 7 | `04 02` | Check twice; only the second one counts. Wait 10 ms. |
| 8 | `04 12` | Check |

An entry is at the table position of its key:

| Assignment | Entry |
|---|---|
| The key's own function | `00 00 00 00` |
| Keyboard key | `02 <modifiers> <key> 00`, with the USB HID key number |
| Modifier key | `02 <modifiers> 00 00` |
| Mouse button | `01 01 <button> 00`: left `01`, right `02`, middle `04`, back `08`, forward `10` |
| Double click | `01 02 01 00` |
| Mouse wheel | `01 03 <step> 00`: up `01`, down `FF` |
| Media key | `03 <low> <high> 00`, with the USB HID consumer number, such as `E9 00` for volume up |
| Macro | `06 <number> <mode> 00`: the macro's place in the macro table from 0; mode `00` once, `02` repeat, `03` repeat while held |
| Disabled | `05 00 00 00` |
| Game Mode on or off | `02 00 AE 00`. Found in the firmware, not used by NGENUITY, works on a real keyboard (device version `0x2102`) |

Modifiers are added together: left Ctrl `01`, Shift `02`, Alt `04`, Win `08`, and right Ctrl `10`, Shift `20`, Alt `40`, Win `80`. Windows shortcuts are keyboard keys with modifiers, such as `02 01 06 00` for Ctrl+C.

#### The challenge

Steps 1 to 3 are a challenge and an answer. They store nothing.

| What | How it is known |
|---|---|
| NGENUITY sends `04 AB`, a random packet and `04 02`, and only checks that the replies are good. It does not look at the answer | NGENUITY's code |
| After `04 AB` the keyboard takes the next packet as the challenge, whatever it contains. It does not run or store it | Firmware |
| The keyboard mixes 6 bytes of the challenge with a value stored in its chip. The result is in `[4]` to `[7]` of the reply to `04 02` | Firmware. On a real keyboard, the answer changed with the challenge |
| It is there to check that the keyboard is genuine | **A guess.** Nothing seen so far uses the answer |

NGENUITY fills all 65 bytes of the report at random, also the report ID. The keyboard has no numbered reports here, so the correct ID is `0`. Windows 11 accepted random IDs and the keyboard answered, but this project always sends `0` and does not depend on that.

If the challenge cannot be sent, the keyboard still waits for it and would take the next command for it. This project then sends `04 02` twice, the first as the challenge and the second to end it, and stops before anything is stored.

### Macros

NGENUITY sends all macros first and the key table after them.

| Step | Packet | Then |
|---|---|---|
| 1 | `04 AB` | Check; stop if it fails |
| 2 | Challenge, as above | Stop if it cannot be sent. Wait 10 ms |
| 3 | `04 02` | Check, but go on either way. Wait 10 ms. |
| 4 | `04 0C`, `[8]` and `[9]` = number of data packets + 1, low byte first | Wait 2 ms for each of these packets, check; stop if it fails |
| 5 | The data packets | Wait 5 ms after each, 10 ms more after the last |
| 6 | Zeros, `[62]=AA [63]=55` | Wait 10 ms |
| 7 | `04 02` | Check twice; only the second one counts. Wait 10 ms. |
| 8 | `04 E0`, then `04 13`, then `04 E0`, then `04 12` | Check each, 10 ms between them |

The data is one block, cut into pieces of 64 bytes. All numbers have the low byte first.

- **Bytes 0 to 399:** where each of up to 100 macros starts in the block, 4 bytes each. The first one starts at 400.
- **Each macro:** 4 bytes with the number of its events times 2, 4 zero bytes, and then its events.
- **Each event, 8 bytes:** `00 00 <code> <flags>`, then `<delay, 2 bytes> 00 50`. The delay is the time in milliseconds until the next event.

| Event | Code | Flags down | Flags up |
|---|---|---|---|
| Keyboard key | USB HID key number | `B0` | `30` |
| Mouse button | `01` left, `02` right, `04` middle, `08` back, `10` forward | `90` | `10` |
| Mouse wheel | `01` up, `FF` down | `A0` | |

NGENUITY replaces the low byte of a delay with `64` (100 ms) when that byte is 0. It keeps the number of data packets in one byte, so it cannot send more than 255 of them.

**The keyboard has room for only 128 data packets (8192 bytes).** The macros are followed by the key table and the lighting. According to the firmware, it erases memory for the announced number of packets before it checks that number, so this project never announces more than 128 and the end packet.

## Reading

NGENUITY does not do this. The commands were found in the firmware that comes with it, and work on a real keyboard (device version `0x2102`). They copy stored data into the replies and change nothing.

| Command | Reads | Packets |
|---|---|---|
| `04 07` | Key table | 9 |
| `04 09` | Lighting, in the layout in which it is sent | 15 |
| `04 0B` | Macros | 128 |

1. Send the command with the number of packets in `[8]`. Wait 20 ms and read the reply: `04 <command> 00 01`.
2. Read that many packets, 8 ms apart. They are plain data without a header.
3. Send `04 02`, wait 20 ms and read the reply. `[4]` to `[7]` hold the sum of all bytes that were read, low byte first.

Memory that was never written can be `FF`.

### Other commands in the same code

| Command | Purpose |
|---|---|
| `04 05`, `[8]=02` | Device information. The reply has the layout in `[20]` and the country in `[24]`. NGENUITY sends `04 02` after it. |
| `04 E0` | Keep alive, sent once when the keyboard is found |

## Not possible or not known

- **Game Mode settings:** none were found. NGENUITY's function for them is empty. In the firmware, Game Mode is one switch in working memory, and while it is on, the code skips the two Windows keys (`E3` and `E7`). There is no list of blocked keys. Fn+F12 is the built-in shortcut for it. NGENUITY expects the input report `05 07 xx 01` or `05 07 xx 00` when it changes; where the firmware would send it was not found.
- **Firmware updates:** left out on purpose. A failed update can make the keyboard unusable.
- **The vendor channel `MI_01&Col04`:** the commands above do not use it.

Do not send guesses, because a wrong write can change the keyboard's memory.
